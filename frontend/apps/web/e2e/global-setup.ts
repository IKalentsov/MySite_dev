import { execFileSync } from "node:child_process";
import path from "node:path";

/**
 * Seeds the extra projects the pagination spec needs. The documented local run only starts
 * the stack and runs Playwright, so the fixture seed happens here instead of becoming another
 * manual prerequisite; in CI the same command runs again and converges to the same rows.
 * Setting E2E_SKIP_DATA_PATH=1 skips both the fixture seed and the data-path specs.
 */
export default function globalSetup(): void {
  if (process.env.E2E_SKIP_DATA_PATH === "1") {
    return;
  }

  const repoRoot = path.resolve(__dirname, "../../../..");
  const backend = path.join(repoRoot, "backend");
  const fixture = path.join(repoRoot, "frontend", "apps", "web", "e2e", "fixtures", "many-projects.json");

  execFileSync(
    "dotnet",
    [
      "run",
      "--project",
      path.join(backend, "src", "MySite.Web"),
      "--no-build",
      "--",
      "seed",
      "--file",
      fixture,
    ],
    { cwd: backend, stdio: "pipe" },
  );
}
