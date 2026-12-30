"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { useForm, useWatch, type FieldPath } from "react-hook-form";

import type { AdminProfileResponse } from "@mysite/api-client";
import { Button } from "@mysite/ui";

import { profileFormSchema, type AdminProfileValues } from "../model/schemas";
import type { ActionResult, FieldErrors } from "../model/types";
import { FieldError, inputClassName, labelClassName } from "./field-error";
import { CancelEditing } from "./unsaved-changes";

function toProfileValues(profile: AdminProfileResponse): AdminProfileValues {
  const ru = profile.translations.ru;
  const en = profile.translations.en;

  return {
    ru: { headline: ru?.headline ?? "", about: ru?.about ?? "" },
    en: en ? { headline: en.headline, about: en.about } : null,
  };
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
  const [formError, setFormError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  const {
    register,
    handleSubmit,
    setError,
    setValue,
    clearErrors,
    reset,
    control,
    formState: { errors, isDirty, isSubmitting },
  } = useForm<AdminProfileValues>({
    resolver: zodResolver(profileFormSchema),
    defaultValues: initialProfile,
  });

  const english = useWatch({ control, name: "en" });

  function applyServerErrors(fieldErrors: FieldErrors) {
    for (const [path, messages] of Object.entries(fieldErrors)) {
      const message = messages[0];

      if (message && path !== "root") {
        setError(path as FieldPath<AdminProfileValues>, { type: "server", message });
      }
    }
  }

  async function submit(values: AdminProfileValues) {
    setSaved(false);
    setFormError(null);

    const result = await saveAction(values);

    if (result.ok) {
      reset(toProfileValues(result.value));
      setSaved(true);
      router.refresh();
      return;
    }

    applyServerErrors(result.fieldErrors);
    setFormError(
      result.formError ??
        (Object.keys(result.fieldErrors).length > 0
          ? "Проверьте выделенные поля."
          : "Не удалось сохранить профиль."),
    );
  }

  const ruHeadlineError = errors.ru?.headline?.message;
  const ruAboutError = errors.ru?.about?.message;
  const enHeadlineError = errors.en?.headline?.message;
  const enAboutError = errors.en?.about?.message;

  return (
    <form
      onSubmit={(event) => {
        void handleSubmit(submit)(event);
      }}
      noValidate
      className="mt-6 flex max-w-2xl flex-col gap-6"
    >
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

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-1 text-base font-semibold">Русский</legend>
        <div>
          <label htmlFor="ru-headline" className={labelClassName}>
            Заголовок на русском
          </label>
          <input
            id="ru-headline"
            type="text"
            aria-invalid={ruHeadlineError ? true : undefined}
            aria-describedby={ruHeadlineError ? "ru-headline-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={isSubmitting}
            {...register("ru.headline")}
          />
          <FieldError id="ru-headline-error" message={ruHeadlineError} />
        </div>
        <div>
          <label htmlFor="ru-about" className={labelClassName}>
            Текст «обо мне» на русском
          </label>
          <textarea
            id="ru-about"
            rows={6}
            aria-invalid={ruAboutError ? true : undefined}
            aria-describedby={ruAboutError ? "ru-about-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={isSubmitting}
            {...register("ru.about")}
          />
          <FieldError id="ru-about-error" message={ruAboutError} />
        </div>
      </fieldset>

      <section aria-labelledby="english-heading" className="flex flex-col gap-4 border-t border-border pt-6">
        <h2 id="english-heading" className="text-base font-semibold">
          Английский
        </h2>

        {english === null || english === undefined ? (
          <>
            <p className="text-sm text-muted-foreground">
              Английский перевод отсутствует. На английской странице посетитель увидит русский текст.
            </p>
            <div>
              <Button
                type="button"
                variant="outline"
                disabled={isSubmitting}
                onClick={() => {
                  clearErrors("en");
                  setValue("en", { headline: "", about: "" }, { shouldDirty: true });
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
                type="text"
                aria-invalid={enHeadlineError ? true : undefined}
                aria-describedby={enHeadlineError ? "en-headline-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={isSubmitting}
                {...register("en.headline")}
              />
              <FieldError id="en-headline-error" message={enHeadlineError} />
            </div>
            <div>
              <label htmlFor="en-about" className={labelClassName}>
                Текст «обо мне» на английском
              </label>
              <textarea
                id="en-about"
                rows={6}
                aria-invalid={enAboutError ? true : undefined}
                aria-describedby={enAboutError ? "en-about-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={isSubmitting}
                {...register("en.about")}
              />
              <FieldError id="en-about-error" message={enAboutError} />
            </div>
            <div>
              <Button
                type="button"
                variant="outline"
                disabled={isSubmitting}
                onClick={() => {
                  clearErrors("en");
                  setValue("en", null, { shouldDirty: true });
                  setSaved(false);
                }}
              >
                Убрать английский перевод
              </Button>
            </div>
          </>
        )}
      </section>

      <div className="flex flex-wrap gap-3">
        <Button type="submit" disabled={isSubmitting} aria-busy={isSubmitting}>
          {isSubmitting ? "Сохранение…" : "Сохранить профиль"}
        </Button>
        <CancelEditing isDirty={isDirty} disabled={isSubmitting} />
      </div>
    </form>
  );
}
