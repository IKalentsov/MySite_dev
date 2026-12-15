import { readFileSync } from "node:fs";

import { expect, request, test, type APIRequestContext, type Page } from "@playwright/test";

import { adminCredentialsPath } from "./admin-credentials";

/**
 * The full owner path against the real Next.js, API and PostgreSQL stack: sign-in, session
 * cookie, draft/publish/unpublish/delete with the public page reflecting every saved state, the
 * Russian fallback, profile editing and server-side sign-out. The ephemeral password comes from
 * global setup; the original profile and every project created here are restored in afterAll.
 */
const apiBase = process.env.API_BASE_URL ?? "http://localhost:5054";
const webBase = "http://127.0.0.1:3100";
const createdLink = "https://example.com/e2e-admin-project";
const projectTitleRu = "E2E админский проект";
const projectTitleEn = "E2E admin project";

const skipWithoutLocalStack = () =>
  test.skip(
    process.env.E2E_SKIP_DATA_PATH === "1",
    "The admin path needs the API and database: see WORKFLOW.md, End-to-end tests.",
  );

test.describe("administration panel", () => {
  test.describe.configure({ mode: "serial" });

  let password = "";
  let api: APIRequestContext;
  let token = "";
  let originalProfile: { translations: Record<string, { headline: string; about: string }> } | null =
    null;

  test.beforeAll(async () => {
    const credentials = JSON.parse(readFileSync(adminCredentialsPath(), "utf8")) as {
      password?: string;
    };
    password = credentials.password ?? process.env.E2E_ADMIN_PASSWORD ?? "";

    if (!password) {
      throw new Error("The ephemeral owner password was not prepared by global setup.");
    }

    api = await request.newContext({ baseURL: apiBase });
    const login = await api.post("/api/v1/admin/session", { data: { password } });
    expect(login.status()).toBe(200);
    token = ((await login.json()) as { token: string }).token;

    const profile = await api.get("/api/v1/admin/profile", {
      headers: { Authorization: `Bearer ${token}` },
    });

    if (profile.status() === 200) {
      originalProfile = (await profile.json()) as {
        translations: Record<string, { headline: string; about: string }>;
      };
    }
  });

  test.afterAll(async () => {
    if (!api || !token) {
      return;
    }

    // The sign-out test revokes the token created in beforeAll, so obtain a fresh one for cleanup.
    const freshLogin = await api.post("/api/v1/admin/session", { data: { password } });

    if (freshLogin.status() === 200) {
      token = ((await freshLogin.json()) as { token: string }).token;
    }

    const headers = { Authorization: `Bearer ${token}` };

    if (originalProfile) {
      const restore = await api.put("/api/v1/admin/profile", {
        headers,
        data: { translations: originalProfile.translations },
      });
      expect(restore.status()).toBe(200);
    }

    const list = await api.get("/api/v1/admin/projects", { headers });
    expect(list.status()).toBe(200);
    const projects = ((await list.json()) as { items: { id: string; link: string }[] }).items;

    for (const project of projects.filter((item) => item.link === createdLink)) {
      const deleted = await api.delete(`/api/v1/admin/projects/${project.id}`, { headers });
      expect([204, 404]).toContain(deleted.status());
    }

    await api.dispose();
  });

  async function signInWithSession(page: Page): Promise<void> {
    await page.context().addCookies([
      {
        name: "admin_session",
        value: token,
        url: `${webBase}/admin`,
        httpOnly: true,
        sameSite: "Lax",
      },
    ]);
  }

  test("anonymous visitors see the login, a wrong password is rejected and the right one opens the list", async ({
    page,
  }) => {
    skipWithoutLocalStack();

    const anonymousAdmin = await api.get("/api/v1/admin/projects");
    expect(anonymousAdmin.status()).toBe(401);
    expect(anonymousAdmin.headers()["content-type"]).toContain("application/problem+json");

    await page.goto("/admin");
    await expect(page).toHaveURL(/\/admin\/login\?next=%2Fadmin/);
    await expect(page.getByRole("heading", { name: "Вход в админку" })).toBeVisible();

    await page.getByLabel("Пароль").fill("wrong-password-for-e2e");
    await page.getByRole("button", { name: "Войти" }).click();
    await expect(page.locator("#admin-login-error")).toContainText("Неверный пароль");
    await expect(page).toHaveURL(/\/admin\/login/);

    await page.getByLabel("Пароль").fill(password);
    await page.getByRole("button", { name: "Войти" }).click();

    await expect(page).toHaveURL(/\/admin$/);
    await expect(page.getByRole("heading", { name: "Портфолио-проекты" })).toBeVisible();
    await expect(page.getByRole("button", { name: "Выйти" })).toBeVisible();

    const cookies = await page.context().cookies();
    const session = cookies.find((cookie) => cookie.name === "admin_session");
    expect(session?.httpOnly).toBe(true);
    expect(session?.path).toBe("/admin");

    const documentCookie = await page.evaluate(() => document.cookie);
    expect(documentCookie).not.toContain("admin_session");
    expect(page.url()).not.toContain(token);

    // The session carries across admin screens.
    await page.getByRole("link", { name: "Профиль" }).click();
    await expect(page).toHaveURL(/\/admin\/profile$/);
    await expect(page.getByRole("heading", { name: "Профиль", exact: true })).toBeVisible();
  });

  test("a new draft stays hidden, publishing shows both languages, removing English falls back, unpublishing hides, deletion removes it", async ({
    page,
  }) => {
    skipWithoutLocalStack();
    await signInWithSession(page);
    await page.goto("/admin");

    await page.getByRole("link", { name: "Новый проект" }).click();
    await expect(page).toHaveURL(/\/admin\/projects\/new$/);
    await expect(page.getByText(/Новый проект сохраняется как черновик/)).toBeVisible();

    await page.getByLabel("Ссылка").fill(createdLink);
    await page.getByLabel("Год", { exact: true }).fill("2026");
    await page.getByLabel("Порядок в году", { exact: true }).fill("0");
    await page.getByRole("button", { name: "Добавить технологию" }).click();
    await page.getByLabel("Технология 1").fill("C#");
    await page.getByRole("button", { name: "Добавить технологию" }).click();
    await page.getByLabel("Технология 2").fill("PostgreSQL");
    await page.getByLabel("Название на русском").fill(projectTitleRu);
    await page.getByLabel("Краткое описание на русском").fill("Описание e2e проекта");
    await page.getByRole("button", { name: "Добавить английский перевод" }).click();
    await page.getByLabel("Название на английском").fill(projectTitleEn);
    await page.getByLabel("Краткое описание на английском").fill("E2E admin summary");

    await page.getByRole("button", { name: "Создать проект" }).click();
    await expect(page).toHaveURL(/\/admin\/projects\/[0-9a-f-]+\?created=1$/);
    await expect(page.getByRole("status")).toContainText("Проект создан как черновик");
    const editorUrl = page.url();

    await page.goto("/ru");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toHaveCount(0);

    await page.goto(editorUrl);
    await page.getByLabel("Опубликован — виден посетителям").check();
    await page.getByRole("button", { name: "Сохранить изменения" }).click();
    await expect(page.getByText("Изменения сохранены.")).toBeVisible();

    await page.goto("/ru");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toBeVisible();
    await page.goto("/en");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleEn })).toBeVisible();

    await page.goto(editorUrl);
    await page.getByRole("button", { name: "Убрать английский перевод" }).click();
    await page.getByRole("button", { name: "Сохранить изменения" }).click();
    await expect(page.getByText("Изменения сохранены.")).toBeVisible();

    await page.goto("/en");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toBeVisible();
    await expect(page.getByRole("heading", { level: 3, name: projectTitleEn })).toHaveCount(0);

    await page.goto(editorUrl);
    await page.getByLabel("Опубликован — виден посетителям").uncheck();
    await page.getByRole("button", { name: "Сохранить изменения" }).click();
    await expect(page.getByText("Изменения сохранены.")).toBeVisible();

    await page.goto("/ru");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toHaveCount(0);

    await page.goto("/admin");
    const card = page.getByRole("article").filter({ hasText: projectTitleRu });
    await expect(card.getByText("Черновик")).toBeVisible();
    await card.getByRole("button", { name: `Удалить проект: ${projectTitleRu}` }).click();
    const confirmation = page.getByRole("group", {
      name: `Подтверждение удаления: ${projectTitleRu}`,
    });
    await expect(confirmation).toContainText("безвозвратно");
    await confirmation.getByRole("button", { name: "Да, удалить" }).click();

    await expect(page).toHaveURL(/\/admin$/);
    await expect(page.getByRole("heading", { level: 2, name: projectTitleRu })).toHaveCount(0);

    await page.goto("/ru");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toHaveCount(0);
    await page.goto("/en");
    await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toHaveCount(0);
  });

  test("a saved profile is visible on the public page after a refresh", async ({ page }) => {
    skipWithoutLocalStack();
    await signInWithSession(page);
    await page.goto("/admin/profile");

    await page.getByLabel("Заголовок на русском").fill("E2E заголовок профиля");
    await page.getByLabel("Текст «обо мне» на русском").fill("E2E текст профиля обо мне");
    await page.getByRole("button", { name: "Сохранить профиль" }).click();
    await expect(page.getByRole("status")).toContainText("Профиль сохранён");

    await page.goto("/ru");
    await expect(page.getByText("E2E заголовок профиля")).toBeVisible();
    await expect(page.getByText("E2E текст профиля обо мне")).toBeVisible();
  });

  test("signing out revokes the session on the server and another visit asks for the password again", async ({
    page,
  }) => {
    skipWithoutLocalStack();
    await signInWithSession(page);
    await page.goto("/admin");
    await expect(page.getByRole("heading", { name: "Портфолио-проекты" })).toBeVisible();

    const response = await api.get("/api/v1/admin/session", {
      headers: { Authorization: `Bearer ${token}` },
    });
    expect(response.status()).toBe(200);

    await page.getByRole("button", { name: "Выйти" }).click();
    await expect(page).toHaveURL(/\/admin\/login/);
    await expect(page.getByText("Вы вышли из админки.")).toBeVisible();

    const revoked = await api.get("/api/v1/admin/session", {
      headers: { Authorization: `Bearer ${token}` },
    });
    expect(revoked.status()).toBe(401);

    await page.goto("/admin");
    await expect(page).toHaveURL(/\/admin\/login\?next=%2Fadmin/);
    await expect(page.getByRole("heading", { name: "Вход в админку" })).toBeVisible();
    await expect(page.getByLabel("Пароль")).toBeVisible();
  });
});