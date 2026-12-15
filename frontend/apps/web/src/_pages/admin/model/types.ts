import type { AdminProfileValues, AdminProjectValues, LoginValues } from "./schemas";

export type { AdminProfileValues, AdminProjectValues, LoginValues };

export type FieldErrors = Record<string, string[]>;

export type ActionResult<T> =
  | { ok: true; value: T }
  | { ok: false; fieldErrors: FieldErrors; formError?: string };

export type SaveOutcome<T> =
  | { ok: true; value: T }
  | { ok: false; unauthorized?: boolean; fieldErrors?: FieldErrors; formError?: string };
