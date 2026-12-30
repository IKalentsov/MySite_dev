import { randomUUID } from "node:crypto";

import { expect, request, test, type APIRequestContext, type Page } from "@playwright/test";

const adminApiBase = process.env.E2E_ADMIN_API;
const adminWebBase = process.env.E2E_ADMIN;
const password = process.env.E2E_PASSWORD ?? "";

test.describe("administration panel", () => {
  let api: APIRequestContext;

  test.beforeAll(async () => {
    if (!password || !adminApiBase || !adminWebBase) {
      throw new Error("Missing isolated admin environment.");
    }

    api = await request.newContext({ baseURL: adminApiBase });
  });

  test.afterAll(async () => {
    await api.dispose();
  });

  /** Creates a fresh isolated session for this test so no test depends on another test's token. */
  async function signInWithSession(page: Page): Promise<string> {
    const login = await api.post("/api/v1/admin/session", { data: { password } });
    expect(login.status()).toBe(200);
    const sessionToken = ((await login.json()) as { token: string }).token;

    await page.context().addCookies([
      {
        name: "admin_session",
        value: sessionToken,
        url: `${adminWebBase}/admin`,
        httpOnly: true,
        sameSite: "Lax",
      },
    ]);

    return sessionToken;
  }

  test("anonymous visitors see the login, a wrong password is rejected and the right one opens the list", async ({
    page,
  }) => {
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
    expect(page.url()).not.toContain(session?.value ?? "admin_session");

    // The session carries across admin screens.
    await page.getByRole("link", { name: "Профиль" }).click();
    await expect(page).toHaveURL(/\/admin\/profile$/);
    await expect(page.getByRole("heading", { name: "Профиль", exact: true })).toBeVisible();
  });

  test("a new draft stays hidden, publishing shows both languages, removing English falls back, unpublishing hides, deletion removes it", async ({
    page,
  }) => {
    const createdLink = `https://example.com/e2e-admin-project-${"a".repeat(8192)}-${randomUUID()}`;
    const projectTitleRu = "E2E админский проект";
    const projectTitleEn = "E2E admin project";
    const sessionToken = await signInWithSession(page);

    try {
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
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);

      await page.goto("/ru");
      await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toHaveCount(0);

      await page.goto(editorUrl);
      await page.getByLabel("Опубликован — виден посетителям").check();
      await page.getByRole("button", { name: "Сохранить изменения" }).click();
      await expect(page.getByText("Изменения сохранены.")).toBeVisible();

      await page.goto("/ru");
      await expect(page.getByRole("heading", { level: 3, name: projectTitleRu })).toBeVisible();
      await expect(page.getByRole("link", { name: `Открыть проект: ${projectTitleRu}` })).toHaveAttribute(
        "href",
        createdLink,
      );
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
      await page.waitForLoadState("networkidle");
      await page.getByLabel("Опубликован — виден посетителям").uncheck();
      await page.getByRole("button", { name: "Сохранить изменения" }).click();
      await expect(page.getByText("Изменения сохранены.")).toBeVisible();

      const afterUnpublish = await api.get("/api/v1/admin/projects", {
        headers: { Authorization: `Bearer ${sessionToken}` },
      });
      const storedAfterUnpublish = (
        (await afterUnpublish.json()) as { items: { link: string; isPublished: boolean }[] }
      ).items.find((item) => item.link === createdLink);
      expect(storedAfterUnpublish?.isPublished).toBe(false);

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
    } finally {
      const headers = { Authorization: `Bearer ${sessionToken}` };
      const list = await api.get("/api/v1/admin/projects", { headers });

      if (list.status() === 200) {
        const projects = ((await list.json()) as { items: { id: string; link: string }[] }).items;

        for (const project of projects.filter((item) => item.link === createdLink)) {
          await api.delete(`/api/v1/admin/projects/${project.id}`, { headers });
        }
      }
    }
  });

  test("a saved profile is visible on the public page after a refresh", async ({ page }) => {
    await signInWithSession(page);
    await page.goto("/admin/profile");

    await page.getByLabel("Заголовок на русском").fill("E2E заголовок профиля");
    await page.getByLabel("Текст «обо мне» на русском").fill("E2E текст профиля обо мне");
    await page.getByRole("button", { name: "Сохранить профиль" }).click();
    await expect(page.getByRole("status")).toContainText("Профиль сохранён");

    await page.goto("/ru");
    await expect(page.getByText("E2E заголовок профиля")).toBeVisible();
    await expect(page.getByText("E2E текст профиля обо мне")).toBeVisible();
    await expect(page.getByRole("article")).toHaveCount(3);

    // The public suite has its own pagination fixture and keeps the original profile.
    await page.goto(`${process.env.E2E_PUBLIC}/ru`);
    await expect(page.getByRole("article")).toHaveCount(22);
    await expect(page.getByText("E2E заголовок профиля")).toHaveCount(0);
    await expect(
      page.getByText("Заглушка: .NET-разработчик, восемь лет в промышленной разработке"),
    ).toBeVisible();
  });

  test("unsaved edits guard admin navigation, sign-out, reload and cancellation", async ({ page }) => {
    await signInWithSession(page);
    await page.goto("/admin/profile");
    const headline = page.getByLabel("Заголовок на русском");
    const projects = page.getByRole("link", { name: "Проекты", exact: true });
    const prompts: string[] = [];
    let leave = false;
    page.on("dialog", async (dialog) => {
      prompts.push(dialog.type());
      if (leave) await dialog.accept();
      else await dialog.dismiss();
    });

    await headline.press("End");
    await headline.press("x");
    const draft = await headline.inputValue();
      await page.getByRole("combobox", { name: "Тема" }).selectOption("dark");
      await expect(headline).toHaveValue(draft);
      expect(prompts).toEqual([]);
    await projects.click();
    await page.getByRole("button", { name: "Выйти" }).click();
    await expect(headline).toHaveValue(draft);
    expect(prompts).toEqual(["confirm", "confirm"]);

    leave = true;
    await page.reload();
    await expect(headline).not.toHaveValue(draft);
    expect(prompts).toEqual(["confirm", "confirm", "beforeunload"]);
    prompts.length = 0;
    await projects.click();
    await page.getByRole("link", { name: "Новый проект" }).click();
    const title = page.getByLabel("Название на русском");
    await title.fill("Черновик");
    await title.fill("");
    await page.reload();
    expect(prompts).toEqual([]);
    await title.fill("Снова черновик");
    await page.getByRole("link", { name: "Профиль" }).click();
    await expect(headline).toBeVisible();
    expect(prompts).toEqual(["confirm"]);
    prompts.length = 0;

    leave = false;
    await headline.fill("Новый заголовок");
    const cancel = page.getByRole("button", { name: "Отменить редактирование" });
    await cancel.click();
    await expect(headline).toHaveValue("Новый заголовок");
    leave = true;
    await cancel.click();
    await expect(page).toHaveURL(/\/admin$/);
    expect(prompts).toEqual(["confirm", "confirm"]);
  });

  test("signing out revokes the session on the server and another visit asks for the password again", async ({
    page,
  }) => {
    const sessionToken = await signInWithSession(page);
    await page.goto("/admin");
    await expect(page.getByRole("heading", { name: "Портфолио-проекты" })).toBeVisible();

    const response = await api.get("/api/v1/admin/session", {
      headers: { Authorization: `Bearer ${sessionToken}` },
    });
    expect(response.status()).toBe(200);

    await page.getByRole("button", { name: "Выйти" }).click();
    await expect(page).toHaveURL(/\/admin\/login/);
    await expect(page.getByText("Вы вышли из админки.")).toBeVisible();

    const revoked = await api.get("/api/v1/admin/session", {
      headers: { Authorization: `Bearer ${sessionToken}` },
    });
    expect(revoked.status()).toBe(401);

    await page.goto("/admin");
    await expect(page).toHaveURL(/\/admin\/login\?next=%2Fadmin/);
    await expect(page.getByRole("heading", { name: "Вход в админку" })).toBeVisible();
    await expect(page.getByLabel("Пароль")).toBeVisible();
  });
});
