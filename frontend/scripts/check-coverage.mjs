import { spawnSync } from "node:child_process";
import { appendFileSync, globSync, readFileSync, statSync } from "node:fs";
import { join, resolve } from "node:path";
import config from "../apps/web/vitest.config.mts";

// Vitest exits nonzero below the threshold. Still publish the report and preserve failures.
if (process.argv.includes("--run")) {
  const result = spawnSync("pnpm --filter @mysite/web test --coverage", {
    shell: true,
    stdio: "inherit",
  });
  if (result.error) throw result.error;
  process.exitCode = result.status ?? 1;
}

const threshold = config.test.coverage.thresholds.lines;

const directory = "apps/web/coverage";
const { total, ...files } = JSON.parse(readFileSync(join(directory, "coverage-summary.json"), "utf8"));

// Check the source tree independently of Vitest's list of loaded modules.
const sources = globSync(["apps/web/src/**/*.{ts,tsx}", "packages/*/src/**/*.{ts,tsx}"], {
  exclude: [
    "**/*.d.ts",
    "**/*.{test,spec,config,setup}.{ts,tsx}",
    "**/{__tests__,testing,__mocks__,fixtures,mocks}/**",
  ],
});

function checkHtml(name) {
  const file = statSync(join(directory, name));
  if (!file.isFile() || !file.size) throw new Error(`Missing HTML coverage for ${name}`);
}

checkHtml("index.html");
let covered = 0;
let lines = 0;
for (const source of sources) {
  const counts = files[resolve(source)]?.lines;
  if (
    !Number.isSafeInteger(counts?.total) ||
    !Number.isSafeInteger(counts.covered) ||
    counts.covered < 0 ||
    counts.covered > counts.total
  ) {
    throw new Error(`Missing or invalid line coverage for ${source}`);
  }
  checkHtml(`${source}.html`);
  covered += counts.covered;
  lines += counts.total;
}

if (
  !lines ||
  sources.length !== Object.keys(files).length ||
  total.lines.total !== lines ||
  total.lines.covered !== covered ||
  !Number.isFinite(total.lines.pct) ||
  Math.abs(total.lines.pct - (100 * covered) / lines) >= 0.01
) {
  throw new Error("Empty or inconsistent frontend coverage report");
}

const passed = covered * 100 >= lines * threshold;
if (!passed) process.exitCode = 1;
const percent = (Math.floor((covered * 10000) / lines) / 100).toFixed(2);
const summary = `Vitest line coverage: ${covered}/${lines} (${percent}%). Minimum: ${threshold}%. ${passed ? "PASS" : "FAIL"}.`;
console.log(summary);
if (process.env.GITHUB_STEP_SUMMARY) appendFileSync(process.env.GITHUB_STEP_SUMMARY, summary + "\n");
