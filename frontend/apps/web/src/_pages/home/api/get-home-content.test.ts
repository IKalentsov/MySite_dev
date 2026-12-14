import { expect, test } from "vitest";
import { http, HttpResponse } from "msw";
import type { HomeResponse, OwnerProfile, Project } from "@mysite/api-client";

import { getHomeContent } from "./get-home-content";
import { server } from "./testing/vitest.setup";

const profile: OwnerProfile = {
  locale: "ru",
  headline: "Full-stack .NET-разработчик",
  about: "Разрабатываю веб-приложения на .NET и React.",
};

function project(index: number): Project {
  return {
    title: `Project ${String(index)}`,
    summary: `Summary ${String(index)}`,
    stack: [".NET"],
    link: `https://example.com/projects/${String(index)}`,
    year: 2026,
  };
}

function projects(from: number, count: number): Project[] {
  return Array.from({ length: count }, (_, offset) => project(from + offset));
}

function page(
  items: Project[],
  nextCursor: string | null,
  hasMore: boolean,
): HomeResponse {
  return { profile, projects: { items, nextCursor, hasMore } };
}

function servePages(pages: ReadonlyMap<string, HomeResponse>): string[] {
  const requestedCursors: string[] = [];

  server.use(
    http.get("http://localhost:5054/api/v1/home", ({ request }) => {
      const cursor = new URL(request.url).searchParams.get("cursor");
      const key = cursor ?? "";
      requestedCursors.push(key);
      const response = pages.get(key);

      if (!response) {
        return HttpResponse.json({ detail: `Unexpected cursor '${key}'` }, { status: 400 });
      }

      return HttpResponse.json(response);
    }),
  );

  return requestedCursors;
}

test("walks 20 + 1 projects by cursor and keeps every item once", async () => {
  const first = projects(0, 20);
  const second = projects(20, 1);
  const requested = servePages(
    new Map([
      ["", page(first, "cursor-2", true)],
      ["cursor-2", page(second, null, false)],
    ]),
  );

  const content = await getHomeContent("ru");

  expect(content.profile).toEqual(profile);
  expect(content.projects).toEqual([...first, ...second]);
  expect(content.projects).toHaveLength(21);
  expect(new Set(content.projects.map((item) => item.link)).size).toBe(21);
  expect(requested).toEqual(["", "cursor-2"]);
});

test("walks 20 + 20 + 1 projects through both cursors without duplicates", async () => {
  const first = projects(0, 20);
  const second = projects(20, 20);
  const third = projects(40, 1);
  const requested = servePages(
    new Map([
      ["", page(first, "page-2", true)],
      ["page-2", page(second, "page-3", true)],
      ["page-3", page(third, null, false)],
    ]),
  );

  const content = await getHomeContent("en");

  const expected = [...first, ...second, ...third];
  expect(content.projects).toEqual(expected);
  expect(content.projects).toHaveLength(41);
  expect(new Set(content.projects.map((item) => item.link)).size).toBe(41);
  expect(requested).toEqual(["", "page-2", "page-3"]);
});

test("does not request another page when the first page is complete", async () => {
  const first = projects(0, 1);
  const requested = servePages(new Map([["", page(first, null, false)]]));

  const content = await getHomeContent("ru");

  expect(content.projects).toEqual(first);
  expect(requested).toEqual([""]);
});

test("fails instead of silently truncating when hasMore has no next cursor", async () => {
  servePages(
    new Map([["", page(projects(0, 20), null, true)]]),
  );

  await expect(getHomeContent("ru")).rejects.toThrow(/next cursor/i);
});

test("fails instead of looping forever when the cursor repeats", async () => {
  servePages(
    new Map([
      ["", page(projects(0, 20), "same-cursor", true)],
      ["same-cursor", page(projects(20, 20), "same-cursor", true)],
    ]),
  );

  await expect(getHomeContent("ru")).rejects.toThrow(/repeated/i);
});
