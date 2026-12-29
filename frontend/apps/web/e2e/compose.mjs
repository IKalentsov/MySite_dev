import assert from "node:assert/strict";
import { execFileSync, spawnSync } from "node:child_process";
import { randomUUID } from "node:crypto";

import { chromium, expect } from "@playwright/test";

const project = "smoke-" + randomUUID();
const env = {
  ...process.env,
  POSTGRES_DB: "smoke",
  POSTGRES_USER: "postgres",
  POSTGRES_PASSWORD: randomUUID(),
  DB_PORT: "0",
  WEB_PORT: "0",
  API_PORT: "0",
};

function compose(args, input) {
  return execFileSync(
    "docker",
    ["compose", "-f", "compose.yaml", "--env-file", ".env.example", "-p", project, ...args],
    { env, input, encoding: "utf8", stdio: ["pipe", "pipe", "inherit"] },
  ).trim();
}

function url(service, port) {
  return "http://" + compose(["port", service, port]);
}

function password() {
  const value = randomUUID();
  compose(["exec", "-T", "api", "dotnet", "MySite.Web.dll", "password"], value + "\n");
  return value;
}

async function check(browser) {
  const api = url("api", "5054");
  const web = url("web", "3000");
  const page = await browser.newPage();
  for (const path of ["/health/live", "/health/ready"]) {
    assert.equal((await fetch(api + path)).status, 200);
  }
  await page.goto(web);
  await expect(page.getByRole("heading", { name: "Пока ничего нет" })).toBeVisible();

  const seed = [
    "exec",
    "-T",
    "api",
    "dotnet",
    "MySite.Web.dll",
    "seed",
    "--file",
    "content/site-content.json",
  ];
  compose([...seed, "--preview"]);
  compose(seed);
  assert.match(await (await fetch(api + "/api/v1/home")).text(), /DirectoryService/);
  await page.reload();
  await expect(page.getByText(/восемь лет в промышленной разработке/)).toBeVisible();
  await expect(page.getByRole("heading", { name: /DirectoryService/ })).toBeVisible();
  await page.goto(web + "/en");
  await expect(page.getByRole("heading", { name: /Harness — база/ })).toBeVisible();
  await expect(page.locator("body")).not.toContainText("Keycloak");

  const first = password();
  await page.goto(web + "/admin");
  await page.getByLabel("Пароль").fill(first);
  await page.getByRole("button", { name: "Войти" }).click();
  await page.getByRole("link", { name: /Редактировать проект: .*DirectoryService/ }).click();
  const title = "Compose " + randomUUID();
  await page.getByLabel("Название на русском").fill(title);
  await page.getByRole("button", { name: "Сохранить изменения" }).click();
  await expect(page.getByText("Изменения сохранены.")).toBeVisible();

  compose(["down"]);
  compose(["up", "-d", "--wait", "--wait-timeout", "120"]);
  const restarted = url("web", "3000");
  await page.goto(restarted);
  await expect(page.getByRole("heading", { name: title })).toBeVisible();
  await page.goto(restarted + "/admin");
  await expect(page.getByRole("button", { name: "Выйти" })).toBeVisible();
  password();
  await page.reload();
  await expect(page.getByLabel("Пароль")).toBeVisible();
}

console.log("Isolated Compose project", project);
try {
  compose(["up", "--build", "-d", "--wait", "--wait-timeout", "120"]);
  const browser = await chromium.launch();
  try {
    await check(browser);
  } finally {
    await browser.close();
  }
} finally {
  compose(["down", "-v"]);
  for (const service of ["api", "web"]) {
    spawnSync("docker", ["image", "rm", project + "-" + service + ":local"]);
  }
}
