import { fileURLToPath } from "node:url";
import { defineConfig } from "vitest/config";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  resolve: {
    tsconfigPaths: true,
    // Vitest runs loader tests outside Next's server compiler.
    alias: {
      "server-only": fileURLToPath(import.meta.resolve("next/dist/compiled/server-only/empty.js")),
    },
  },
  test: {
    environment: "jsdom",
    globals: true,
    coverage: {
      provider: "v8",
      thresholds: { lines: 70 },
      allowExternal: true,
      include: ["src/**/*.{ts,tsx}", "../../packages/*/src/**/*.{ts,tsx}"],
      exclude: [
        "**/*.d.ts",
        "**/*.{test,spec,config,setup}.{ts,tsx}",
        "**/{__tests__,testing,__mocks__,fixtures,mocks}/**",
      ],
      reporter: ["html", "json-summary", "text-summary"],
    },
    setupFiles: ["./src/_pages/home/api/testing/vitest.setup.ts"],
    exclude: ["**/node_modules/**", "**/e2e/**"],
  },
});
