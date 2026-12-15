"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";

import type { AdminProfileResponse } from "@mysite/api-client";
import { Button } from "@mysite/ui";

import type { ActionResult, AdminProfileValues, FieldErrors } from "../model/types";
import { fieldId, validateProfileValues } from "../model/validation";
import { FieldError, inputClassName, labelClassName } from "./field-error";

function toProfileValues(profile: AdminProfileResponse): AdminProfileValues {
  const ru = profile.translations.ru;
  const en = profile.translations.en;

  return {
    ru: { headline: ru?.headline ?? "", about: ru?.about ?? "" },
    en: en ? { headline: en.headline, about: en.about } : null,
  };
}

function focusFirstError(errors: FieldErrors): void {
  const first = Object.keys(errors)[0];

  if (!first) {
    return;
  }

  const id = fieldId(first);

  if (id) {
    document.getElementById(id)?.focus();
  }
}

export function ProfileEditor({
  initialProfile,
  isNew,
  saveAction,
}: {
  initialProfile: AdminProfileValues;
  isNew: boolean;
  saveAction: (values: AdminProfileValues) => Promise<ActionResult<AdminProfileResponse>>;
}) {
  const router = useRouter();
  const [values, setValues] = useState(initialProfile);
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [pending, setPending] = useState(false);

  function setRu(field: "headline" | "about", value: string) {
    setValues((current) => ({ ...current, ru: { ...current.ru, [field]: value } }));
    clearError(`translations.ru.${field}`);
    setSaved(false);
  }

  function setEn(field: "headline" | "about", value: string) {
    setValues((current) =>
      current.en ? { ...current, en: { ...current.en, [field]: value } } : current,
    );
    clearError(`translations.en.${field}`);
    setSaved(false);
  }

  function clearError(key: string) {
    setErrors((current) => {
      if (!(key in current)) {
        return current;
      }

      const next = { ...current };
      delete next[key];
      return next;
    });
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (pending) {
      return;
    }

    setSaved(false);
    setFormError(null);

    const found = validateProfileValues(values);
    setErrors(found);

    if (Object.keys(found).length > 0) {
      focusFirstError(found);
      return;
    }

    setPending(true);

    try {
      const result = await saveAction(values);

      if (result.ok) {
        setValues(toProfileValues(result.value));
        setErrors({});
        setSaved(true);
        router.refresh();
      } else {
        setErrors(result.fieldErrors);
        setFormError(
          result.formError ??
            (Object.keys(result.fieldErrors).length > 0
              ? "Проверьте выделенные поля."
              : "Не удалось сохранить профиль."),
        );
        focusFirstError(result.fieldErrors);
      }
    } finally {
      setPending(false);
    }
  }

  const ruHeadlineError = errors["translations.ru.headline"]?.[0];
  const ruAboutError = errors["translations.ru.about"]?.[0];
  const enHeadlineError = errors["translations.en.headline"]?.[0];
  const enAboutError = errors["translations.en.about"]?.[0];
  const generalErrors = Object.entries(errors)
    .filter(([key]) => fieldId(key) === null)
    .flatMap(([, messages]) => messages);

  return (
    <form onSubmit={(event) => {
        void handleSubmit(event);
      }} noValidate className="mt-6 flex max-w-2xl flex-col gap-6">
      {isNew ? (
        <p className="rounded-md border border-border bg-muted px-3 py-2 text-sm text-muted-foreground">
          Профиль ещё не создан. Заполните поля и сохраните — первая сохранение создаст профиль.
        </p>
      ) : null}

      {saved ? (
        <p role="status" className="rounded-md border border-border bg-muted px-3 py-2 text-sm">
          Профиль сохранён.
        </p>
      ) : null}

      {formError ? (
        <p role="alert" className="rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          {formError}
        </p>
      ) : null}

      {generalErrors.length > 0 ? (
        <p role="alert" className="rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          {generalErrors.join(" ")}
        </p>
      ) : null}

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-1 text-base font-semibold">Русский</legend>
        <div>
          <label htmlFor="ru-headline" className={labelClassName}>
            Заголовок на русском
          </label>
          <input
            id="ru-headline"
            name="ru-headline"
            type="text"
            value={values.ru.headline}
            onChange={(event) => {
              setRu("headline", event.target.value);
            }}
            aria-invalid={ruHeadlineError ? true : undefined}
            aria-describedby={ruHeadlineError ? "ru-headline-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={pending}
          />
          <FieldError id="ru-headline-error" message={ruHeadlineError} />
        </div>
        <div>
          <label htmlFor="ru-about" className={labelClassName}>
            Текст «обо мне» на русском
          </label>
          <textarea
            id="ru-about"
            name="ru-about"
            rows={6}
            value={values.ru.about}
            onChange={(event) => {
              setRu("about", event.target.value);
            }}
            aria-invalid={ruAboutError ? true : undefined}
            aria-describedby={ruAboutError ? "ru-about-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={pending}
          />
          <FieldError id="ru-about-error" message={ruAboutError} />
        </div>
      </fieldset>

      <section aria-labelledby="english-heading" className="flex flex-col gap-4 border-t border-border pt-6">
        <h2 id="english-heading" className="text-base font-semibold">
          Английский
        </h2>

        {values.en === null ? (
          <>
            <p className="text-sm text-muted-foreground">
              Английский перевод отсутствует. На английской странице посетитель увидит русский текст.
            </p>
            <div>
              <Button
                type="button"
                variant="outline"
                disabled={pending}
                onClick={() => {
                  setValues((current) => ({ ...current, en: { headline: "", about: "" } }));
                  setSaved(false);
                }}
              >
                Добавить английский перевод
              </Button>
            </div>
          </>
        ) : (
          <>
            <div>
              <label htmlFor="en-headline" className={labelClassName}>
                Заголовок на английском
              </label>
              <input
                id="en-headline"
                name="en-headline"
                type="text"
                value={values.en.headline}
                onChange={(event) => {
                  setEn("headline", event.target.value);
                }}
                aria-invalid={enHeadlineError ? true : undefined}
                aria-describedby={enHeadlineError ? "en-headline-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={pending}
              />
              <FieldError id="en-headline-error" message={enHeadlineError} />
            </div>
            <div>
              <label htmlFor="en-about" className={labelClassName}>
                Текст «обо мне» на английском
              </label>
              <textarea
                id="en-about"
                name="en-about"
                rows={6}
                value={values.en.about}
                onChange={(event) => {
                  setEn("about", event.target.value);
                }}
                aria-invalid={enAboutError ? true : undefined}
                aria-describedby={enAboutError ? "en-about-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={pending}
              />
              <FieldError id="en-about-error" message={enAboutError} />
            </div>
            <div>
              <Button
                type="button"
                variant="outline"
                disabled={pending}
                onClick={() => {
                  setValues((current) => ({ ...current, en: null }));
                  setErrors((current) =>
                    Object.fromEntries(
                      Object.entries(current).filter(([key]) => !key.startsWith("translations.en")),
                    ),
                  );
                  setSaved(false);
                }}
              >
                Убрать английский перевод
              </Button>
            </div>
          </>
        )}
      </section>

      <div>
        <Button type="submit" disabled={pending} aria-busy={pending}>
          {pending ? "Сохранение…" : "Сохранить профиль"}
        </Button>
      </div>
    </form>
  );
}