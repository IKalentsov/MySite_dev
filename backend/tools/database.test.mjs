import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { createHash, randomBytes } from "node:crypto";
import { once } from "node:events";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { createInterface } from "node:readline";
import test from "node:test";
import { backup, restore, startDatabase } from "./database.mjs";

const tool = join(import.meta.dirname, "database.mjs");
const backend = join(import.meta.dirname, "..");
const dll = "src/MySite.Web/bin/Debug/net11.0/MySite.Web.dll";

function workspace(t) {
  const backups = join(backend, "..", "backups");
  mkdirSync(backups, { recursive: true });
  const dir = mkdtempSync(join(backups, "test-"));
  t.after(() => rmSync(dir, { recursive: true }));
  return dir;
}

test("restore requires an explicit test database", () => {
  for (const name of [[], ["MySite"], ["mysite_postgres"], ["mysite_restore_x;"]]) {
    const result = spawnSync(process.execPath, [tool, "restore", "test.dump", ...name]);
    assert.equal(result.status, 1);
    assert.match(result.stderr.toString(), /mysite_restore_/);
  }
});

test("a missing source leaves no archive", async (t) => {
  const file = join(workspace(t), "test.dump");
  await assert.rejects(backup(file, "missing_" + randomBytes(12).toString("hex")), /Source inspection/);
  assert.equal(existsSync(file), false);
});

test("restore rejects a damaged archive before starting Docker", (t) => {
  const file = join(workspace(t), "bad.dump");
  writeFileSync(file, "bad");
  writeFileSync(file + ".sha256", "0".repeat(64));
  const result = spawnSync(process.execPath, [tool, "restore", file, "mysite_restore_bad"]);
  assert.equal(result.status, 1);
  assert.match(result.stderr.toString(), /checksum/);
});

function run(command, args, options) {
  const result = spawnSync(command, args, { cwd: backend, timeout: 90000, ...options });
  assert.equal(result.status, 0, `${command} ${args[0]} failed`);
  return result.stdout.toString().trim();
}

function settings(container, database, password) {
  const binding = run("docker", ["port", container, "5432/tcp"]);
  const [, port] = /^127\.0\.0\.1:(\d+)$/.exec(binding);
  const env = Object.fromEntries(Object.entries(process.env).filter(([key]) =>
    /^(PATH|PATHEXT|HOME|USERPROFILE|APPDATA|LOCALAPPDATA|SYSTEMROOT|WINDIR|COMSPEC|TEMP|TMP|LANG|DOTNET_ROOT|NUGET_PACKAGES)$/i.test(key)));
  return {
    ...env,
    DOTNET_ENVIRONMENT: "BackupTest",
    ASPNETCORE_ENVIRONMENT: "BackupTest",
    ASPNETCORE_URLS: "http://127.0.0.1:0",
    ConnectionStrings__DefaultConnection: `Host=127.0.0.1;Port=${port};Database=${database};Username=postgres;Password=${password}`,
  };
}

function snapshot(container, database) {
  const tables = ['"__EFMigrationsHistory"', "owner_profiles", "owner_profile_translations",
    "projects", "project_translations", "project_stack_items", "owner_accounts", "admin_sessions"];
  const query = tables.map(table => `SELECT to_jsonb(t) FROM ${table} t ORDER BY 1;`).join("\n");
  const data = run("docker", ["exec", container, "psql", "-XAt", "-v", "ON_ERROR_STOP=1",
    "-U", "postgres", "-d", database, "-c", query]);
  return createHash("sha256").update(data).digest("hex");
}

async function readApi(env, password) {
  const api = spawn("dotnet", [dll], { cwd: backend, env, stdio: ["ignore", "pipe", "ignore"] });
  const closed = once(api, "close");
  const timeout = setTimeout(() => api.kill(), 30000);
  try {
    const lines = createInterface({ input: api.stdout });
    for await (const line of lines) {
      const url = line.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)?.[1];
      if (!url) continue;
      async function request(path, options) {
        const result = await fetch(url + "/api/v1/" + path, { ...options, signal: AbortSignal.timeout(5000) });
        assert.equal(result.status, 200, path);
        return result.json();
      }
      const { token } = await request("admin/session", {
        method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ password }),
      });
      const { items } = await request("admin/projects", { headers: { Authorization: "Bearer " + token } });
      const ru = await request("home?locale=ru");
      const en = await request("home?locale=en");
      assert.notEqual(ru.profile.headline, en.profile.headline);
      assert.deepEqual(items.map(item => item.sortOrder), [1, 2, 3]);
      assert.equal(items[2].isPublished, false);
      assert.deepEqual(items[0].stack, ["PostgreSQL", "C#"]);
      assert.notEqual(ru.projects.items[0].title, en.projects.items[0].title);
      for (const home of [ru, en]) {
        assert.deepEqual(home.projects.items.map(p => p.link), items.filter(p => p.isPublished).map(p => p.link));
      }
      return { ru, en, items };
    }
    assert.fail("API did not start");
  } finally {
    clearTimeout(timeout);
    api.kill();
    await closed;
  }
}

test("full backup preserves all tables, API reads and owner login", async t => {
  const dir = workspace(t);
  const file = join(dir, "test.dump");
  const id = randomBytes(8).toString("hex");
  const source = "mysite_source_" + id;
  const target = "mysite_restore_" + id;
  const password = randomBytes(24).toString("hex");
  const owner = randomBytes(24).toString("hex");
  const original = await startDatabase(source, password);
  t.after(() => run("docker", ["rm", "-fv", original]));
  const env = settings(original, source, password);
  run("dotnet", ["ef", "database", "update", "--no-build", "-p", "src/MySite.Infrastructure.Postgres",
    "-s", "src/MySite.Web"], { env });
  const fixture = join(dir, "seed.json");
  writeFileSync(fixture, JSON.stringify({
    profile: { translations: {
      ru: { headline: "Профиль", about: "О себе" },
      en: { headline: "Profile", about: "About me" },
    } },
    projects: [2, 3, 1].map(sortOrder => ({
      link: "https://example.org/" + sortOrder, year: 2026, sortOrder, isPublished: sortOrder !== 3,
      stack: ["PostgreSQL", "C#"],
      translations: {
        ru: { title: "Проект " + sortOrder, summary: "Описание" },
        en: { title: "Project " + sortOrder, summary: "Summary" },
      },
    })),
  }));
  run("dotnet", [dll, "seed", "--file", fixture], { env });
  run("dotnet", [dll, "password"], { env, input: owner });
  const before = await readApi(env, owner);
  const expected = snapshot(original, source);
  await backup(file, original);
  await assert.rejects(backup(file, original), { code: "EEXIST" });
  const copy = await restore(file, target, password);
  t.after(() => run("docker", ["rm", "-fv", copy]));
  assert.equal(snapshot(copy, target), expected);
  await assert.rejects(restore(file, target), /new container/);
  assert.equal(snapshot(copy, target), expected);
  assert.deepEqual(await readApi(settings(copy, target, password), owner), before);

  const truncated = readFileSync(file).subarray(0, 100);
  writeFileSync(file, truncated);
  await assert.rejects(restore(file, target + "_bad"), /checksum/);
  writeFileSync(file + ".sha256", createHash("sha256").update(truncated).digest("hex"));
  const failed = spawnSync(process.execPath, [tool, "restore", file, target + "_bad"]);
  assert.equal(failed.status, 1);
  assert.match(failed.stderr.toString(), /pg_restore failed/);
  assert.equal(run("docker", ["ps", "-aq", "--filter", "name=" + target + "_bad"]), "");
  assert.equal(snapshot(original, source), expected);
});
