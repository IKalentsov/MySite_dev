import { execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { writeFileSync } from "node:fs";
import path from "node:path";

import { adminCredentialsPath } from "./admin-credentials";
import { adminConnectionString, repositoryRoot } from "./admin-stack";

/**
 * Seeds the extra projects the pagination spec needs in the main local database, then prepares
 * the isolated admin stack: its own database, migrated and seeded from the content file, with an
 * ephemeral owner password set through the supported password command. The owner's local account
 * in the main database is never touched. Setting E2E_SKIP_DATA_PATH=1 skips all preparation.
 */
export default function globalSetup(): void {
  if (process.env.E2E_SKIP_DATA_PATH === "1") {
    return;
  }

  const repoRoot = repositoryRoot();
  const backend = path.join(repoRoot, "backend");
  const project = path.join(backend, "src", "MySite.Web");
  const fixture = path.join(repoRoot, "frontend", "apps", "web", "e2e", "fixtures", "many-projects.json");

  execFileSync("dotnet", ["run", "--project", project, "--no-build", "--", "seed", "--file", fixture], {
    cwd: backend,
    stdio: "pipe",
  });

  const adminEnvironment = {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: "Development",
    ConnectionStrings__DefaultConnection: adminConnectionString(),
  };

  execFileSync(
    "dotnet",
    ["ef", "database", "update", "-p", "src/MySite.Infrastructure.Postgres", "-s", "src/MySite.Web"],
    { cwd: backend, env: adminEnvironment, stdio: "pipe" },
  );

  execFileSync(
    "dotnet",
    [
      "run",
      "--project",
      project,
      "--no-build",
      "--",
      "seed",
      "--file",
      path.join(backend, "content", "site-content.json"),
    ],
    { cwd: backend, env: adminEnvironment, stdio: "pipe" },
  );

  const password = process.env.E2E_ADMIN_PASSWORD ?? randomBytes(24).toString("base64url");

  execFileSync("dotnet", ["run", "--project", project, "--no-build", "--", "password"], {
    cwd: backend,
    env: adminEnvironment,
    input: password,
    stdio: ["pipe", "pipe", "pipe"],
  });

  writeFileSync(adminCredentialsPath(), JSON.stringify({ password }), {
    encoding: "utf8",
    mode: 0o600,
  });
}
