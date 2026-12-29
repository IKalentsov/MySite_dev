import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import { mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { test } from "node:test";

test("Next rejects a home loader imported by a Client Component", (t) => {
  const route = mkdtempSync("src/app/[lang]/boundary-check-");
  t.after(() => rmSync(route, { recursive: true }));
  writeFileSync(
    join(route, "page.tsx"),
    `"use client";
import { getHomeContent } from "@/_pages/home/api/get-home-content";

export default function Page() {
  return <button onClick={() => void getHomeContent("ru")}>Load</button>;
}
`,
  );

  const build = spawnSync(
    process.execPath,
    [fileURLToPath(import.meta.resolve("next/dist/bin/next")), "build"],
    {
      encoding: "utf8",
    },
  );
  if (build.error) throw build.error;
  const output = build.stdout + build.stderr;
  assert.equal(build.status, 1, output);
  assert.match(output, /get-home-content\.ts/);
  assert.match(output, /server-only/);
  assert.match(output, /Client Component/);
});
