import { http, HttpResponse } from "msw";
import { afterEach, expect, test, vi } from "vitest";

import { server } from "../_pages/home/api/testing/vitest.setup";
import {
  createProjectAction,
  deleteProjectAction,
  loginAction,
  logoutAction,
  saveProfileAction,
  updateProjectAction,
} from "../app/admin/actions";

const { setCookie, revalidate } = vi.hoisted(() => ({ setCookie: vi.fn(), revalidate: vi.fn() }));

vi.mock("next/headers", () => ({
  cookies: () => ({
    get: (name: string) => (name === "admin_session" ? { value: "owner" } : undefined),
    set: setCookie,
  }),
  headers: () => new Headers({ host: "example.com" }),
}));
vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(url);
  },
}));
vi.mock("next/cache", () => ({ revalidatePath: revalidate }));

afterEach(() => {
  vi.clearAllMocks();
  vi.unstubAllEnvs();
});

const api = "http://localhost:5054/api/v1/admin";
const session = api + "/session";

test.each([
  [401, "Неверный пароль."],
  [429, "Слишком много попыток входа. Попробуйте ещё раз через минуту."],
  [503, "Не удалось войти. Попробуйте ещё раз позже."],
] as const)("login explains HTTP %i without setting a session", async (status, error) => {
  server.use(http.post(session, () => new HttpResponse(null, { status })));
  await expect(loginAction({ password: "wrong", next: "/admin" })).resolves.toEqual({ error });
  expect(setCookie).not.toHaveBeenCalled();
});

test.each([
  ["/admin/profile", "/admin/profile"],
  ["https://example.org", "/admin"],
])("login sets a scoped cookie and checks the return path %s", async (next, destination) => {
  vi.stubEnv("NODE_ENV", "production");
  const expiresAtUtc = "2030-01-01T00:00:00Z";
  server.use(http.post(session, () => HttpResponse.json({ token: "new", expiresAtUtc })));
  await expect(loginAction({ password: "secret", next })).rejects.toThrow(new Error(destination));
  expect(setCookie).toHaveBeenCalledWith({
    name: "admin_session",
    value: "new",
    httpOnly: true,
    secure: true,
    sameSite: "lax",
    path: "/admin",
    expires: new Date(expiresAtUtc),
  });
});

test.each([204, 401])("logout clears a revoked or expired session (%i)", async (status) => {
  server.use(http.delete(session, () => new HttpResponse(null, { status })));
  await expect(logoutAction()).rejects.toThrow("/admin/login?next=%2Fadmin&reason=logged-out");
  expect(setCookie).toHaveBeenCalledWith(
    expect.objectContaining({ name: "admin_session", maxAge: 0, path: "/admin" }),
  );
});

test("logout preserves the cookie when revocation fails", async () => {
  server.use(http.delete(session, () => HttpResponse.error()));
  await expect(logoutAction()).rejects.toThrow("/admin?logout=failed");
  expect(setCookie).not.toHaveBeenCalled();
});

const profile = { ru: { headline: "Инженер", about: "Разработка" }, en: null };
const project = {
  link: "https://example.com/demo",
  year: "2026",
  sortOrder: "2",
  stack: [" C# "],
  ru: { title: "Проект", summary: "Описание" },
  en: { title: "Project", summary: "Summary" },
  isPublished: true,
};
const projects = api + "/projects";

test("creation sends an authenticated draft with normalized fields and both translations", async () => {
  let body: unknown;
  let authorization: string | null = null;
  server.use(
    http.post(projects, async ({ request }) => {
      body = await request.json();
      authorization = request.headers.get("authorization");
      return HttpResponse.json({ id: "demo", isPublished: false }, { status: 201 });
    }),
  );

  await expect(createProjectAction(project)).resolves.toEqual({
    ok: true,
    value: { id: "demo", isPublished: false },
  });
  expect(authorization).toBe("Bearer owner");
  expect(body).toEqual({
    link: project.link,
    year: 2026,
    sortOrder: 2,
    stack: ["C#"],
    translations: { ru: project.ru, en: project.en },
  });
  expect(revalidate).toHaveBeenCalledWith("/admin");
});

test("updating a project can publish it and remove the English translation", async () => {
  let body: unknown;
  server.use(
    http.put(projects + "/demo", async ({ request }) => {
      body = await request.json();
      return HttpResponse.json({ id: "demo", isPublished: true });
    }),
  );
  await expect(updateProjectAction("demo", { ...project, en: null })).resolves.toEqual({
    ok: true,
    value: { id: "demo", isPublished: true },
  });
  expect(body).toMatchObject({ isPublished: true });
  expect(body).toHaveProperty("translations", { ru: project.ru });
  expect(revalidate).toHaveBeenCalledWith("/admin/projects/demo");
  expect(revalidate).toHaveBeenCalledWith("/admin");
});

test("invalid draft returns nested field errors before saving", async () => {
  const request = vi.fn();
  server.use(http.post(projects, request));
  await expect(createProjectAction({ ...project, stack: [""], year: "1.5" })).resolves.toEqual({
    ok: false,
    fieldErrors: {
      "stack.0": ["Название технологии обязательно и не длиннее 100 символов."],
      year: ["Укажите год целым числом."],
    },
  });
  expect(request).not.toHaveBeenCalled();
});

test("a conflicting project link is reported on the link field", async () => {
  server.use(http.post(projects, () => HttpResponse.json({}, { status: 409 })));
  await expect(createProjectAction(project)).resolves.toMatchObject({
    ok: false,
    fieldErrors: { link: ["Эта ссылка уже используется другим проектом."] },
  });
  expect(revalidate).not.toHaveBeenCalled();
});

test("server validation maps link, translation and stack errors to the editor fields", async () => {
  const errors = {
    link: ["Invalid URI"],
    "translations.en.summary": ["Required"],
    "stack[0]": ["Too long"],
    year: ["Уточните год"],
    malformed: [1],
  };
  server.use(http.put(projects + "/demo", () => HttpResponse.json({ errors }, { status: 400 })));
  await expect(updateProjectAction("demo", project)).resolves.toMatchObject({
    ok: false,
    fieldErrors: {
      link: ["Укажите абсолютную ссылку на проект с http:// или https://."],
      "en.summary": ["Заполните описание на английском целиком или уберите английский перевод."],
      "stack.0": ["Название технологии обязательно и не длиннее 100 символов."],
      year: ["Уточните год"],
    },
  });
  expect(revalidate).not.toHaveBeenCalled();
});

test("session expiry on save clears the cookie and preserves the editor path", async () => {
  server.use(http.put(projects + "/demo", () => new HttpResponse(null, { status: 401 })));
  await expect(updateProjectAction("demo", project)).rejects.toThrow(
    "/admin/login?next=%2Fadmin%2Fprojects%2Fdemo&reason=expired",
  );
  expect(setCookie).toHaveBeenCalledWith(expect.objectContaining({ maxAge: 0, path: "/admin" }));
  expect(revalidate).not.toHaveBeenCalled();
});

test("successful deletion refreshes the list and redirects there", async () => {
  server.use(http.delete(projects + "/demo", () => new HttpResponse(null, { status: 204 })));
  await expect(deleteProjectAction("demo")).rejects.toThrow(new Error("/admin"));
  expect(revalidate).toHaveBeenCalledWith("/admin");
});

test("deleting an already removed project explains the failure", async () => {
  server.use(http.delete(projects + "/demo", () => new HttpResponse(null, { status: 404 })));
  await expect(deleteProjectAction("demo")).resolves.toEqual({
    error: "Проект не найден. Возможно, он уже удалён.",
  });
  expect(revalidate).not.toHaveBeenCalled();
});

test("a profile can be saved again after a network failure", async () => {
  const url = api + "/profile";
  server.use(http.put(url, () => HttpResponse.error()));
  await expect(saveProfileAction(profile)).resolves.toMatchObject({
    ok: false,
    formError: "Не удалось связаться с сервером. Попробуйте ещё раз.",
  });
  expect(revalidate).not.toHaveBeenCalled();

  server.use(http.put(url, async ({ request }) => HttpResponse.json(await request.json())));
  await expect(saveProfileAction(profile)).resolves.toEqual({
    ok: true,
    value: { translations: { ru: profile.ru } },
  });
  expect(revalidate).toHaveBeenCalledWith("/admin/profile");
});
