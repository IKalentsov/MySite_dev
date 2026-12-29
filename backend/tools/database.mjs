import { spawnSync } from "node:child_process";
import { createHash, randomBytes } from "node:crypto";
import { closeSync, createReadStream, openSync, readFileSync, unlinkSync, writeFileSync } from "node:fs";
import { setTimeout as delay } from "node:timers/promises";

const image = "postgres:18.6-alpine";

function docker(step, args, options = {}) {
  const result = spawnSync("docker", args, { stdio: ["ignore", "pipe", "ignore"], ...options });
  if (result.status !== 0) throw new Error(`${step} failed (docker exit ${result.status ?? "unknown"}).`);
  return result.stdout?.toString().trim();
}

async function checksum(file) {
  const hash = createHash("sha256");
  for await (const chunk of createReadStream(file)) hash.update(chunk);
  return hash.digest("hex");
}

export async function backup(file, source) {
  source ??= docker("Find local database", ["ps", "-q",
    "--filter", "label=com.docker.compose.project=backend",
    "--filter", "label=com.docker.compose.service=postgres"]);

  const actual = docker("Source inspection", ["inspect", "--type=container", "-f", "{{.Config.Image}}", source]);
  if (actual !== image) throw new Error(`Expected ${image}.`);

  const fd = openSync(file, "wx", 0o600);
  try {
    try {
      docker("pg_dump", ["exec", source, "sh", "-ec",
        'exec pg_dump -Fc -w -U "${POSTGRES_USER:-postgres}" -d "${POSTGRES_DB:?}"'],
        { stdio: ["ignore", fd, "ignore"] });
    } finally {
      closeSync(fd);
    }
    writeFileSync(file + ".sha256", await checksum(file), { flag: "wx", mode: 0o600 });
  } catch (error) {
    unlinkSync(file);
    throw error;
  }
}

// Only the synthetic API test needs a host port. The CLI never supplies a password.
export async function startDatabase(name, loopbackPassword) {
  const network = loopbackPassword ? ["-p", "127.0.0.1::5432"] : ["--network", "none"];
  const id = docker("Creating a new container", [
    "run", "--rm", "-d", "--name", name, ...network, "--log-driver", "none",
    "-e", "POSTGRES_DB=" + name, "-e", "POSTGRES_PASSWORD", image,
  ], { env: { ...process.env, POSTGRES_PASSWORD: loopbackPassword ?? randomBytes(32).toString("hex") } });

  // The image starts a socket-only server during init. Wait for the final TCP listener.
  for (let attempt = 0; attempt < 60; attempt++) {
    const probe = spawnSync("docker", ["exec", id, "pg_isready", "-h", "127.0.0.1",
      "-U", "postgres", "-d", name], { stdio: "ignore" });
    if (probe.status === 0) return id;
    await delay(500);
  }
  docker("Cleanup", ["rm", "-fv", id]);
  throw new Error("PostgreSQL readiness timeout.");
}

export async function restore(file, name, loopbackPassword) {
  if (!/^mysite_restore_[a-z0-9_]{1,48}$/.test(name)) {
    throw new Error("Specify a new test database named mysite_restore_<suffix>.");
  }
  if (readFileSync(file + ".sha256", "utf8") !== await checksum(file)) {
    throw new Error("Archive checksum mismatch.");
  }
  const id = await startDatabase(name, loopbackPassword);
  try {
    const fd = openSync(file, "r");
    try {
      docker("pg_restore", ["exec", "-i", id, "pg_restore", "-w", "-U", "postgres",
        "-d", name, "--format=custom", "--single-transaction", "--no-owner", "--no-acl"],
        { stdio: [fd, "ignore", "ignore"] });
    } finally {
      closeSync(fd);
    }
    return id;
  } catch (error) {
    docker("Cleanup", ["rm", "-fv", id]);
    throw error;
  }
}

if (import.meta.main) {
  const [action, file, name, extra] = process.argv.slice(2);
  try {
    if (!file?.endsWith(".dump") || extra !== undefined) throw new Error("Expected a .dump path.");
    if (action === "backup" && name === undefined) {
      await backup(file);
      console.log("Backup complete.");
    } else if (action === "restore") {
      const id = await restore(file, name);
      console.log("Restored into isolated container " + id);
    } else {
      throw new Error("Use backup <file.dump> or restore <file.dump> mysite_restore_<suffix>.");
    }
  } catch (error) {
    console.error(error.code ? `File operation failed (${error.code}).` : error.message);
    process.exitCode = 1;
  }
}
