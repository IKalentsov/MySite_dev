import { spawn, execFileSync } from "node:child_process";
import { randomBytes } from "node:crypto";
import { cp, mkdir, readFile, rm } from "node:fs/promises";
import { createRequire } from "node:module";
import { createServer } from "node:net";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { setTimeout as delay } from "node:timers/promises";

import { connection } from "./database.mjs";

const require = createRequire(import.meta.url);
const web = resolve(import.meta.dirname, "..");
const backend = resolve(web, "../../../backend");
const dll = join(backend, "src/MySite.Web/bin/Debug/net11.0/MySite.Web.dll");
const id = randomBytes(12).toString("hex");
const work = join(web, "test-results", id);
const cidFile = join(work, "container.id");
const skip = process.env.E2E_SKIP_DATA_PATH === "1";
if (skip && process.env.CI) throw new Error("CI requires the complete E2E suite");

const env = Object.fromEntries(
  Object.entries(process.env).filter(([key]) =>
    /^(PATH|PATHEXT|HOME|USERPROFILE|APPDATA|LOCALAPPDATA|SYSTEMROOT|WINDIR|COMSPEC|TEMP|TMP|TMPDIR|LANG|CI|DOTNET_ROOT|NUGET_PACKAGES|PLAYWRIGHT_BROWSERS_PATH)$/i.test(
      key,
    ),
  ),
);
const children = new Set();
const abort = new AbortController();
const { signal } = abort;
let container;

function stop(reason) {
  if (signal.aborted) return;
  abort.abort(reason);
  for (const child of children) {
    if (child.exitCode !== null || !child.pid || child.killed) continue;
    if (process.platform === "win32") {
      try {
        execFileSync("taskkill", ["/PID", String(child.pid), "/T", "/F"], { stdio: "ignore" });
      } catch {
        child.kill();
      }
    } else {
      try {
        process.kill(-child.pid, "SIGKILL");
      } catch (error) {
        if (error.code !== "ESRCH") throw error;
      }
    }
  }
}
for (const name of ["SIGINT", "SIGTERM"]) {
  process.on(name, () => stop(new Error(name)));
}

function start(command, args, cwd, environment, input) {
  signal.throwIfAborted();
  const child = spawn(command, args, {
    cwd,
    env: environment,
    detached: process.platform !== "win32",
    stdio: [input ? "pipe" : "ignore", "inherit", "inherit"],
  });
  children.add(child);
  return new Promise((done, fail) => {
    child.stdin?.on("error", fail).end(input);
    child.once("error", fail);
    child.once("close", (code) => {
      children.delete(child);
      if (signal.aborted) fail(signal.reason);
      else if (code === 0) done();
      else fail(new Error(`${command} ${args[0]} exited with ${code}`));
    });
  });
}

async function ready(description, probe) {
  for (let attempt = 0; attempt < 120; attempt++) {
    signal.throwIfAborted();
    try {
      if (await probe()) return;
    } catch {
      // The service may still be binding its socket.
    }
    await delay(500, undefined, { signal });
  }
  throw new Error(`Timed out waiting for ${description}`);
}

function docker(args, extra = {}) {
  return execFileSync("docker", args, {
    env: {
      ...env,
      DOCKER_HOST: process.env.DOCKER_HOST,
      DOCKER_CONTEXT: process.env.DOCKER_CONTEXT,
      ...extra,
    },
    encoding: "utf8",
    stdio: "pipe",
    timeout: 120000,
  }).trim();
}

async function postgres() {
  const password = randomBytes(24).toString("hex");
  container = docker(
    [
      "create",
      "--cidfile",
      cidFile,
      "--name",
      `mysite-e2e-${id}`,
      "--label",
      `mysite.e2e=${id}`,
      "-p",
      "127.0.0.1::5432",
      "-e",
      "POSTGRES_PASSWORD",
      "postgres:18.6-alpine",
    ],
    { POSTGRES_PASSWORD: password },
  );
  docker(["start", container]);
  const binding = docker(["port", container, "5432/tcp"]);
  console.log(`PostgreSQL ${container} at ${binding}`);
  await ready("PostgreSQL", () =>
    docker(["exec", container, "pg_isready", "-h", "127.0.0.1", "-U", "postgres"]),
  );
  return { binding, password };
}

async function port() {
  const server = createServer();
  await new Promise((done, fail) => server.once("error", fail).listen(0, "127.0.0.1", done));
  const { port } = server.address();
  await new Promise((done) => server.close(done));
  return port;
}

async function serve(command, args, cwd, environment, url) {
  start(command, args, cwd, environment).then(
    () => stop(new Error(`Server stopped: ${url}`)),
    stop,
  );
  await ready(url, async () => {
    const response = await fetch(url, { signal: AbortSignal.timeout(3000) });
    await response.body?.cancel();
    return response.ok;
  });
}

async function stack(suite, db, ownerPassword) {
  const dir = join(work, suite);
  await mkdir(dir, { recursive: true });
  for (const file of ["package.json", "next.config.ts", ".next"]) {
    await cp(join(web, file), join(dir, file), {
      recursive: true,
      filter: (path) =>
        !["dev", "cache", "types"].some((part) => path === join(web, ".next", part)),
    });
  }
  let api = "http://127.0.0.1:1";
  if (db) {
    const settings = {
      ...env,
      DOTNET_ENVIRONMENT: "E2E",
      ASPNETCORE_ENVIRONMENT: "E2E",
      ConnectionStrings__DefaultConnection: connection(db.binding, suite, id, db.password),
      Logging__LogLevel__Default: "Error",
      Admin__LoginAttemptsPerMinute: "1000",
    };
    await start(
      "dotnet",
      [
        "ef",
        "database",
        "update",
        "--no-build",
        "-p",
        "src/MySite.Infrastructure.Postgres",
        "-s",
        "src/MySite.Web",
      ],
      backend,
      settings,
    );
    const seed = (file) => start("dotnet", [dll, "seed", "--file", file, "--confirm"], backend, settings);
    await seed(join(backend, "content/site-content.json"));
    if (suite === "public") await seed(join(import.meta.dirname, "fixtures/many-projects.json"));
    else await start("dotnet", [dll, "password"], backend, settings, ownerPassword);

    api = `http://127.0.0.1:${await port()}`;
    await serve(
      "dotnet",
      [dll],
      backend,
      { ...settings, ASPNETCORE_URLS: api },
      api + "/health/ready",
    );
  }
  const nextPort = await port();
  const base = `http://127.0.0.1:${nextPort}`;
  await serve(
    process.execPath,
    [require.resolve("next/dist/bin/next"), "start", "-H", "127.0.0.1", "-p", String(nextPort)],
    dir,
    { ...env, API_BASE_URL: api },
    base + "/ru",
  );
  console.log(`${suite}: ${base} -> ${api}`);
  return { base, api };
}

const temp = join(tmpdir(), `mysite-${id}`);
console.log(`E2E ${id} in ${work}, temp ${temp}`);
await mkdir(join(web, "test-results"), { recursive: true });
await mkdir(work);
const dirs = [work];
try {
  await mkdir(temp, { mode: 0o700 });
  dirs.push(temp);
  Object.assign(env, { TMP: temp, TEMP: temp, TMPDIR: temp });
  const db = skip ? undefined : await postgres();
  const site = await stack("public", db);
  const tests = { ...env, E2E_ID: id, E2E_PUBLIC: site.base };
  if (skip) tests.E2E_SKIP_DATA_PATH = "1";
  else {
    const password = randomBytes(24).toString("base64url");
    const admin = await stack("admin", db, password);
    Object.assign(tests, {
      E2E_ADMIN: admin.base,
      E2E_ADMIN_API: admin.api,
      E2E_PASSWORD: password,
    });
  }
  await start(
    process.execPath,
    [require.resolve("@playwright/test/cli"), "test", ...process.argv.slice(2)],
    web,
    tests,
  );
  signal.throwIfAborted();
} finally {
  const closed = [...children].map((child) => new Promise((done) => child.once("close", done)));
  stop();
  try {
    // Docker can write the ID before its CLI is interrupted.
    if (!skip) {
      const owned = container || (await readFile(cidFile, "utf8").catch(() => "")).trim();
      if (/^[0-9a-f]{64}$/.test(owned)) docker(["rm", "-f", "-v", owned]);
    }
  } finally {
    await Promise.all(closed);
    await Promise.all(dirs.map((dir) => rm(dir, { recursive: true, force: true, maxRetries: 5 })));
  }
}
