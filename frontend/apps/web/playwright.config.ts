import path from "node:path";

import { defineConfig, devices } from "@playwright/test";

import {
  adminApiBase,
  adminConnectionString,
  adminWebBase,
  repositoryRoot,
} from "./e2e/admin-stack";

/**
 * Playwright configuration for the MySite web app.
 * The public specs run against `next start` on port 3100 and the main local API. The admin spec
 * runs against its own Next server (3101) and API (5055) over a dedicated e2e database, so its
 * mutable content cannot collide with public page checks and the owner's local account is not
 * touched. Both servers use the built application.
 */
const repoRoot = repositoryRoot();
const inheritedEnvironment = Object.fromEntries(
  Object.entries(process.env).filter((entry): entry is [string, string] => entry[1] !== undefined),
);

export default defineConfig({
  testDir: "./e2e",
  globalSetup: "./e2e/global-setup.ts",
  globalTeardown: "./e2e/global-teardown.ts",
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: "html",
  use: {
    baseURL: "http://127.0.0.1:3100",
    trace: "on-first-retry",
  },
  projects: [
    {
      name: "chromium",
      testIgnore: /admin\.spec\.ts/,
      use: { ...devices["Desktop Chrome"] },
    },
    {
      name: "admin",
      testMatch: /admin\.spec\.ts/,
      use: { ...devices["Desktop Chrome"], baseURL: adminWebBase },
    },
  ],
  webServer: [
    {
      command: "pnpm exec next start -p 3100",
      port: 3100,
      reuseExistingServer: !process.env.CI,
    },
    {
      command: "pnpm exec next start -p 3101",
      port: 3101,
      reuseExistingServer: !process.env.CI,
      env: { ...inheritedEnvironment, API_BASE_URL: adminApiBase },
    },
    {
      command: "dotnet run --project src/MySite.Web --no-build --no-launch-profile",
      cwd: path.join(repoRoot, "backend"),
      url: `${adminApiBase}/health/live`,
      reuseExistingServer: !process.env.CI,
      timeout: 120_000,
      env: {
        ...inheritedEnvironment,
        ASPNETCORE_ENVIRONMENT: "Development",
        ASPNETCORE_URLS: adminApiBase,
        ConnectionStrings__DefaultConnection: adminConnectionString(),
        Admin__LoginAttemptsPerMinute: "1000",
      },
    },
  ],
});
