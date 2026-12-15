import type { AdminProjectResponse } from "@mysite/api-client";

import type { AdminProjectValues } from "./types";

/** Turns the API's stored project into the editable form values (numbers as input strings). */
export function toProjectValues(project: AdminProjectResponse): AdminProjectValues {
  const ru = project.translations.ru;
  const en = project.translations.en;

  return {
    link: project.link,
    year: String(project.year),
    sortOrder: String(project.sortOrder),
    isPublished: project.isPublished,
    stack: [...project.stack],
    ru: { title: ru?.title ?? "", summary: ru?.summary ?? "" },
    en: en ? { title: en.title, summary: en.summary } : null,
  };
}
