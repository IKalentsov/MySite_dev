import { appendFileSync, globSync, readFileSync, statSync } from "node:fs";
import { join, resolve } from "node:path";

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

const summary = `Vitest line coverage: ${covered}/${lines} (${total.lines.pct}%). Target: 70% (informational).`;
console.log(summary);
if (process.env.GITHUB_STEP_SUMMARY) appendFileSync(process.env.GITHUB_STEP_SUMMARY, summary + "\n");
