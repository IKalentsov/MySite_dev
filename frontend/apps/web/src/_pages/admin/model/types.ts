export type AdminProfileTranslationValues = {
  headline: string;
  about: string;
};

export type AdminProfileValues = {
  ru: AdminProfileTranslationValues;
  en: AdminProfileTranslationValues | null;
};

export type AdminProjectTranslationValues = {
  title: string;
  summary: string;
};

export type AdminProjectValues = {
  link: string;
  year: string;
  sortOrder: string;
  isPublished: boolean;
  stack: string[];
  ru: AdminProjectTranslationValues;
  en: AdminProjectTranslationValues | null;
};

export type FieldErrors = Record<string, string[]>;

export type ActionResult<T> =
  | { ok: true; value: T }
  | { ok: false; fieldErrors: FieldErrors; formError?: string };

export type SaveOutcome<T> =
  | { ok: true; value: T }
  | { ok: false; unauthorized?: boolean; fieldErrors?: FieldErrors; formError?: string };
