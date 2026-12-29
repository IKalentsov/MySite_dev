import { defineConfig, devices } from "@playwright/test";

const { E2E_ID: id, E2E_PUBLIC: baseURL, E2E_ADMIN: admin } = process.env;
const skip = process.env.E2E_SKIP_DATA_PATH === "1";
if (!id || !/^[a-f0-9]{24}$/.test(id) || !baseURL || (skip ? process.env.CI : !admin)) {
  throw new Error("Run the isolated suite through pnpm --filter @mysite/web test:e2e");
}

export default defineConfig({
  testDir: "./e2e",
  testMatch: /\.spec\.ts$/,
  outputDir: `test-results/output-${id}`,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: [["list"], ["html", { outputFolder: `playwright-report/${id}`, open: "never" }]],
  use: { ...devices["Desktop Chrome"], baseURL, trace: "on-first-retry" },
  projects: [
    { name: "chromium", testIgnore: /admin\.spec\.ts/, fullyParallel: true },
    ...(skip
      ? []
      : [
          {
            name: "admin",
            testMatch: /admin\.spec\.ts/,
            workers: 1,
            use: { baseURL: admin, trace: "off" as const },
          },
        ]),
  ],
});
