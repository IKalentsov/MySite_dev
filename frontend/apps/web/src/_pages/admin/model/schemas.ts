import { z } from "zod";

const MAX_HEADLINE = 200;
const MAX_TITLE = 200;
const MAX_SUMMARY = 500;
const MAX_LINK = 500;
const MAX_STACK_ITEM = 100;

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

function requiredText(requiredMessage: string, maxLength: number, maxMessage: string) {
  return z
    .string()
    .refine((value) => value.trim().length > 0, { message: requiredMessage })
    .refine((value) => value.length <= maxLength, { message: maxMessage });
}

const profileTranslationSchema = z.object({
  headline: requiredText(
    `Укажите заголовок на русском (не длиннее ${String(MAX_HEADLINE)} символов).`,
    MAX_HEADLINE,
    `Заголовок не должен быть длиннее ${String(MAX_HEADLINE)} символов.`,
  ),
  about: z.string().refine((value) => value.trim().length > 0, {
    message: "Укажите текст «обо мне» на русском.",
  }),
});

const profileEnglishSchema = z.object({
  headline: requiredText(
    "Заполните заголовок на английском целиком или уберите английский перевод.",
    MAX_HEADLINE,
    `Заголовок не должен быть длиннее ${String(MAX_HEADLINE)} символов.`,
  ),
  about: z.string().refine((value) => value.trim().length > 0, {
    message: "Заполните текст на английском целиком или уберите английский перевод.",
  }),
});

export const profileFormSchema = z.object({
  ru: profileTranslationSchema,
  en: profileEnglishSchema.nullable(),
});

const linkSchema = z.string().superRefine((value, context) => {
  const trimmed = value.trim();

  if (trimmed.length === 0) {
    context.addIssue({ code: "custom", message: "Укажите ссылку на проект." });
    return;
  }

  if (trimmed.length > MAX_LINK) {
    context.addIssue({
      code: "custom",
      message: `Ссылка не должна быть длиннее ${String(MAX_LINK)} символов.`,
    });
    return;
  }

  if (!isHttpUrl(trimmed)) {
    context.addIssue({
      code: "custom",
      message: "Ссылка должна быть абсолютным адресом http:// или https://.",
    });
  }
});

const stackSchema = z.array(z.string()).superRefine((items, context) => {
  items.forEach((item, index) => {
    if (item.trim().length === 0 || item.length > MAX_STACK_ITEM) {
      context.addIssue({
        code: "custom",
        path: [index],
        message: `Название технологии обязательно и не длиннее ${String(MAX_STACK_ITEM)} символов.`,
      });
    }
  });
});

const projectRussianSchema = z.object({
  title: requiredText(
    `Укажите название на русском (не длиннее ${String(MAX_TITLE)} символов).`,
    MAX_TITLE,
    `Название не должно быть длиннее ${String(MAX_TITLE)} символов.`,
  ),
  summary: requiredText(
    `Укажите краткое описание на русском (не длиннее ${String(MAX_SUMMARY)} символов).`,
    MAX_SUMMARY,
    `Описание не должно быть длиннее ${String(MAX_SUMMARY)} символов.`,
  ),
});

const projectEnglishSchema = z.object({
  title: requiredText(
    "Заполните название на английском целиком или уберите английский перевод.",
    MAX_TITLE,
    `Название не должно быть длиннее ${String(MAX_TITLE)} символов.`,
  ),
  summary: requiredText(
    "Заполните описание на английском целиком или уберите английский перевод.",
    MAX_SUMMARY,
    `Описание не должно быть длиннее ${String(MAX_SUMMARY)} символов.`,
  ),
});

export const projectFormSchema = z.object({
  link: linkSchema,
  year: z.string().refine(isInteger, { message: "Укажите год целым числом." }),
  sortOrder: z.string().refine(isInteger, { message: "Укажите порядок целым числом." }),
  isPublished: z.boolean(),
  stack: stackSchema,
  ru: projectRussianSchema,
  en: projectEnglishSchema.nullable(),
});

export const loginFormSchema = z.object({
  password: z.string().min(1, "Введите пароль."),
});

export type AdminProfileValues = z.infer<typeof profileFormSchema>;
export type AdminProjectValues = z.infer<typeof projectFormSchema>;
export type LoginValues = z.infer<typeof loginFormSchema>;
