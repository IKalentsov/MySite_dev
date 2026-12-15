import type { AdminProfileValues, AdminProjectValues, FieldErrors } from "./types";

const MAX_HEADLINE = 200;
const MAX_TITLE = 200;
const MAX_SUMMARY = 500;
const MAX_LINK = 500;
const MAX_STACK_ITEM = 100;

function required(
  errors: FieldErrors,
  key: string,
  value: string,
  message: string,
  maxLength?: number,
): void {
  const trimmed = value.trim();

  if (trimmed.length === 0 || (maxLength !== undefined && value.length > maxLength)) {
    errors[key] = [message];
  }
}

function isHttpUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return url.protocol === "http:" || url.protocol === "https:";
  } catch {
    return false;
  }
}

function isInteger(value: string): boolean {
  if (!/^-?\d+$/.test(value.trim())) {
    return false;
  }

  return Number.isSafeInteger(Number(value.trim()));
}

export function validateProfileValues(values: AdminProfileValues): FieldErrors {
  const errors: FieldErrors = {};

  required(
    errors,
    "translations.ru.headline",
    values.ru.headline,
    `Укажите заголовок на русском (не длиннее ${String(MAX_HEADLINE)} символов).`,
    MAX_HEADLINE,
  );
  required(errors, "translations.ru.about", values.ru.about, "Укажите текст «обо мне» на русском.");

  if (values.en !== null) {
    required(
      errors,
      "translations.en.headline",
      values.en.headline,
      `Укажите заголовок на английском или уберите английский перевод (не длиннее ${String(MAX_HEADLINE)} символов).`,
      MAX_HEADLINE,
    );
    required(
      errors,
      "translations.en.about",
      values.en.about,
      "Укажите текст «обо мне» на английском или уберите английский перевод.",
    );
  }

  return errors;
}

export function validateProjectValues(values: AdminProjectValues): FieldErrors {
  const errors: FieldErrors = {};
  const link = values.link.trim();

  if (link.length === 0) {
    errors.link = ["Укажите ссылку на проект."];
  } else if (link.length > MAX_LINK) {
    errors.link = [`Ссылка не должна быть длиннее ${String(MAX_LINK)} символов.`];
  } else if (!isHttpUrl(link)) {
    errors.link = ["Ссылка должна быть абсолютным адресом http:// или https://."];
  }

  if (!isInteger(values.year)) {
    errors.year = ["Укажите год целым числом."];
  }

  if (!isInteger(values.sortOrder)) {
    errors.sortOrder = ["Укажите порядок целым числом."];
  }

  values.stack.forEach((item, index) => {
    if (item.trim().length === 0 || item.length > MAX_STACK_ITEM) {
      errors[`stack[${String(index)}]`] = [
        `Название технологии обязательно и не длиннее ${String(MAX_STACK_ITEM)} символов.`,
      ];
    }
  });

  required(
    errors,
    "translations.ru.title",
    values.ru.title,
    `Укажите название на русском (не длиннее ${String(MAX_TITLE)} символов).`,
    MAX_TITLE,
  );
  required(
    errors,
    "translations.ru.summary",
    values.ru.summary,
    `Укажите краткое описание на русском (не длиннее ${String(MAX_SUMMARY)} символов).`,
    MAX_SUMMARY,
  );

  if (values.en !== null) {
    required(
      errors,
      "translations.en.title",
      values.en.title,
      "Укажите название на английском или уберите английский перевод.",
      MAX_TITLE,
    );
    required(
      errors,
      "translations.en.summary",
      values.en.summary,
      "Укажите краткое описание на английском или уберите английский перевод.",
      MAX_SUMMARY,
    );
  }

  return errors;
}

/** Maps a validation key from the API to the id of the field that shows it. */
export function fieldId(key: string): string | null {
  const translation = /^translations\.(ru|en)\.(headline|about|title|summary)$/.exec(key);

  if (translation) {
    return `${translation[1]}-${translation[2]}`;
  }

  const stack = /^stack\[(\d+)\]$/.exec(key);

  if (stack) {
    return `stack-${stack[1]}`;
  }

  if (key === "link" || key === "year" || key === "sortOrder") {
    return key;
  }

  return null;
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
  "translations": "Заполните хотя бы один перевод.",
};

/** Turns the server's English field errors into short Russian messages the owner can act on. */
export function localizeServerErrors(errors: FieldErrors | undefined): FieldErrors {
  if (!errors) {
    return {};
  }

  const localized: FieldErrors = {};

  for (const [key, messages] of Object.entries(errors)) {
    if (knownMessages[key]) {
      localized[key] = [knownMessages[key]];
    } else if (key.startsWith("stack[")) {
      localized[key] = [`Название технологии обязательно и не длиннее ${String(MAX_STACK_ITEM)} символов.`];
    } else if (messages.length > 0) {
      localized[key] = messages;
    }
  }

  return localized;
}
