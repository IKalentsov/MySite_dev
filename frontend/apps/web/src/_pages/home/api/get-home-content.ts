import "server-only";

import { getHome, type OwnerProfile, type Project } from "@mysite/api-client";

export type { OwnerProfile, Project };

export type HomeContent = {
  profile: OwnerProfile | null;
  projects: Project[];
};

/**
 * The page's data boundary: the only place in the app that calls the API client.
 * The API pages projects by cursor, so this walks every page until the last one and gives the
 * view the complete list. A failed request throws `ApiError`, which the route's `error.tsx`
 * handles.
 */
export async function getHomeContent(lang: string): Promise<HomeContent> {
  const first = await getHome(lang);
  const projects: Project[] = [...first.projects.items];
  let nextCursor = first.projects.nextCursor;
  let hasMore = first.projects.hasMore;
  const seenCursors = new Set<string>();

  while (hasMore) {
    if (nextCursor === null) {
      throw new Error("The API reported more projects but returned no next cursor.");
    }

    if (seenCursors.has(nextCursor)) {
      throw new Error(`The API repeated the projects cursor '${nextCursor}'.`);
    }

    seenCursors.add(nextCursor);
    const page = await getHome(lang, { cursor: nextCursor });
    projects.push(...page.projects.items);
    nextCursor = page.projects.nextCursor;
    hasMore = page.projects.hasMore;
  }

  return { profile: first.profile, projects };
}
