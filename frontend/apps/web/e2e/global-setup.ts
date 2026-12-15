import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { writeFileSync } from "node:fs";
import path from "node:path";

import { adminCredentialsPath } from "./admin-credentials";

/**
 * Seeds the extra projects the pagination spec needs and sets an ephemeral owner password with
 * the supported password command (through redirected stdin). The password is generated for this
 * run, never committed, and written to a temporary file outside the repository for the admin
 * spec. Setting E2E_SKIP_DATA_PATH=1 skips both the fixture seed and the admin preparation.
 */
export default function globalSetup(): void {
  if (process.env.E2E_SKIP_DATA_PATH === "1") {
    return;
  }

  const repoRoot = path.resolve(__dirname, "../../../..");
  const backend = path.join(repoRoot, "backend");
  const project = path.join(backend, "src", "MySite.Web");
  const fixture = path.join(repoRoot, "frontend", "apps", "web", "e2e", "fixtures", "many-projects.json");

  execFileSync("dotnet", ["run", "--project", project, "--no-build", "--", "seed", "--file", fixture], {
    cwd: backend,
    stdio: "pipe",
  });

  const password = process.env.E2E_ADMIN_PASSWORD ?? randomBytes(24).toString("base64url");

  execFileSync("dotnet", ["run", "--project", project, "--no-build", "--", "password"], {
    cwd: backend,
    input: password,
    stdio: ["pipe", "pipe", "pipe"],
  });

  writeFileSync(adminCredentialsPath(), JSON.stringify({ password }), {
    encoding: "utf8",
    mode: 0o600,
  });
}
