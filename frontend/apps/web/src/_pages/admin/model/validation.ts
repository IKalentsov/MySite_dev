import type { z } from "zod";

import type { FieldErrors } from "./types";

const MAX_HEADLINE = 200;
const MAX_TITLE = 200;
const MAX_SUMMARY = 500;
const MAX_STACK_ITEM = 100;

/** Turns a zod parse error into the form's field-keyed error shape (paths such as "en.summary"). */
export function toFieldErrors(error: z.ZodError): FieldErrors {
  const fieldErrors: FieldErrors = {};

  for (const issue of error.issues) {
    const key = issue.path.length === 0 ? "root" : issue.path.map(String).join(".");
    fieldErrors[key] = [...(fieldErrors[key] ?? []), issue.message];
  }

  return fieldErrors;
}

const knownMessages: Record<string, string> = {
  link: "Ссылка обязательна, должна начинаться с http:// или https:// и быть не длиннее 500 символов.",
  "translations.ru": "Русский перевод обязателен.",
  "translations.en": "Английский перевод заполните целиком или уберите его.",
  "translations.ru.headline": `Укажите заголовок на русском (не длиннее ${String(MAX_HEADLINE)} символов).`,
  "translations.en.headline": "Заполните заголовок на английском целиком или уберите английский перевод.",
  "translations.ru.about": "Укажите текст «обо мне» на русском.",
  "translations.en.about": "Заполните текст на английском целиком или уберите английский перевод.",
  "translations.ru.title": `Укажите название на русском (не длиннее ${String(MAX_TITLE)} символов).`,
  "translations.en.title": "Заполните название на английском целиком или уберите английский перевод.",
  "translations.ru.summary": `Укажите краткое описание на русском (не длиннее ${String(MAX_SUMMARY)} символов).`,
  "translations.en.summary": "Заполните описание на английском целиком или уберите английский перевод.",
  translations: "Заполните хотя бы один перевод.",
};

/** Converts a server JSON path ("translations.en.summary", "stack[1]") to the form path and Russian message. */
function serverKeyToFormPath(key: string): string {
  if (key.startsWith("translations.")) {
    return key.slice("translations.".length);
  }

  const stack = /^stack\[(\d+)\]$/.exec(key);

  if (stack) {
    return `stack.${stack[1] ?? ""}`;
  }

  if (key === "translations") {
    return "root";
  }

  return key;
}

/** Turns the server's English field errors into short Russian messages keyed by the form path. */
export function localizeServerErrors(errors: FieldErrors | undefined): FieldErrors {
  if (!errors) {
    return {};
  }

  const localized: FieldErrors = {};

  for (const [key, messages] of Object.entries(errors)) {
    const path = serverKeyToFormPath(key);

    if (knownMessages[key]) {
      localized[path] = [knownMessages[key]];
    } else if (key.startsWith("stack[")) {
      localized[path] = [`Название технологии обязательно и не длиннее ${String(MAX_STACK_ITEM)} символов.`];
    } else if (key === "stack") {
      localized[path] = ["Стек обязателен: отправьте пустой список, чтобы очистить его."];
    } else if (messages.length > 0) {
      localized[path] = messages;
    }
  }

  return localized;
}