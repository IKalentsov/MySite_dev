"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { useForm, useWatch, type FieldPath } from "react-hook-form";

import type { AdminProjectResponse } from "@mysite/api-client";
import { Button } from "@mysite/ui";

import { toProjectValues } from "../model/mapping";
import { projectFormSchema, type AdminProjectValues } from "../model/schemas";
import type { ActionResult, FieldErrors } from "../model/types";
import { FieldError, inputClassName, labelClassName } from "./field-error";
import { CancelEditing } from "./unsaved-changes";

export function ProjectEditor({
  mode,
  initialValues,
  saveAction,
}: {
  mode: "create" | "edit";
  initialValues: AdminProjectValues;
  saveAction: (values: AdminProjectValues) => Promise<ActionResult<AdminProjectResponse>>;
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
  } = useForm<AdminProjectValues>({
    resolver: zodResolver(projectFormSchema),
    defaultValues: initialValues,
  });

  const stack = useWatch({ control, name: "stack" });
  const english = useWatch({ control, name: "en" });
  const stackItems = stack ?? [];

  function applyServerErrors(fieldErrors: FieldErrors) {
    for (const [path, messages] of Object.entries(fieldErrors)) {
      const message = messages[0];

      if (message && path !== "root") {
        setError(path as FieldPath<AdminProjectValues>, { type: "server", message });
      }
    }
  }

  function setStack(next: string[]) {
    clearErrors("stack");
    setValue("stack", next, { shouldDirty: true });
    setSaved(false);
  }

  async function submit(values: AdminProjectValues) {
    setSaved(false);
    setFormError(null);

    const result = await saveAction(values);

    if (result.ok) {
      reset(toProjectValues(result.value));
      if (mode === "create") {
        router.push(`/admin/projects/${result.value.id}?created=1`);
        router.refresh();
        return;
      }

      setSaved(true);
      router.refresh();
      return;
    }

    applyServerErrors(result.fieldErrors);
    setFormError(
      result.formError ??
        (Object.keys(result.fieldErrors).length > 0
          ? "Проверьте выделенные поля."
          : "Не удалось сохранить проект."),
    );
  }

  const linkError = errors.link?.message;
  const yearError = errors.year?.message;
  const sortOrderError = errors.sortOrder?.message;
  const ruTitleError = errors.ru?.title?.message;
  const ruSummaryError = errors.ru?.summary?.message;
  const enTitleError = errors.en?.title?.message;
  const enSummaryError = errors.en?.summary?.message;

  return (
    <form
      onSubmit={(event) => {
        void handleSubmit(submit)(event);
      }}
      noValidate
      className="mt-6 flex max-w-2xl flex-col gap-6"
    >
      {saved ? (
        <p role="status" className="rounded-md border border-border bg-muted px-3 py-2 text-sm">
          Изменения сохранены.
        </p>
      ) : null}

      {formError ? (
        <p role="alert" className="rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          {formError}
        </p>
      ) : null}

      <fieldset className="flex flex-col gap-4">
        <legend className="mb-1 text-base font-semibold">Карточка проекта</legend>
        <div>
          <label htmlFor="link" className={labelClassName}>
            Ссылка
          </label>
          <input
            id="link"
            type="url"
            placeholder="https://github.com/…"
            aria-invalid={linkError ? true : undefined}
            aria-describedby={linkError ? "link-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={isSubmitting}
            {...register("link")}
          />
          <FieldError id="link-error" message={linkError} />
        </div>

        <div className="grid gap-4 sm:grid-cols-2">
          <div>
            <label htmlFor="year" className={labelClassName}>
              Год
            </label>
            <input
              id="year"
              type="text"
              inputMode="numeric"
              aria-invalid={yearError ? true : undefined}
              aria-describedby={yearError ? "year-error" : undefined}
              className={`${inputClassName} mt-1`}
              disabled={isSubmitting}
              {...register("year")}
            />
            <FieldError id="year-error" message={yearError} />
          </div>
          <div>
            <label htmlFor="sortOrder" className={labelClassName}>
              Порядок в году
            </label>
            <input
              id="sortOrder"
              type="text"
              inputMode="numeric"
              aria-invalid={sortOrderError ? true : undefined}
              aria-describedby={sortOrderError ? "sortOrder-error" : undefined}
              className={`${inputClassName} mt-1`}
              disabled={isSubmitting}
              {...register("sortOrder")}
            />
            <FieldError id="sortOrder-error" message={sortOrderError} />
          </div>
        </div>

        {mode === "create" ? (
          <p className="text-sm text-muted-foreground">
            Новый проект сохраняется как черновик. Опубликовать его можно после создания в редакторе.
          </p>
        ) : (
          <div className="flex items-center gap-2">
            <input
              id="isPublished"
              type="checkbox"
              className="size-4"
              disabled={isSubmitting}
              {...register("isPublished")}
            />
            <label htmlFor="isPublished" className="text-sm font-medium">
              Опубликован — виден посетителям
            </label>
          </div>
        )}
      </fieldset>

      <fieldset className="flex flex-col gap-2 border-t border-border pt-6">
        <legend className="mb-1 text-base font-semibold">Стек технологий</legend>
        {stackItems.length === 0 ? (
          <p className="text-sm text-muted-foreground">Список технологий пуст.</p>
        ) : null}
        <ul className="flex flex-col gap-3">
          {stackItems.map((_, index) => {
            const itemError = errors.stack?.[index]?.message;
            const inputId = `stack-${String(index)}`;
            const errorId = `${inputId}-error`;
            const fieldName = `stack.${String(index)}` as FieldPath<AdminProjectValues>;

            return (
              <li key={inputId}>
                <div className="flex flex-wrap items-center gap-2">
                  <label htmlFor={inputId} className="sr-only">
                    Технология {String(index + 1)}
                  </label>
                  <input
                    id={inputId}
                    type="text"
                    aria-invalid={itemError ? true : undefined}
                    aria-describedby={itemError ? errorId : undefined}
                    className={`${inputClassName} min-w-0 flex-1`}
                    disabled={isSubmitting}
                    {...register(fieldName)}
                  />
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    aria-label={`Поднять технологию ${String(index + 1)}`}
                    disabled={isSubmitting || index === 0}
                    onClick={() => {
                      const next = [...stackItems];
                      const moving = next[index] ?? "";
                      const displaced = next[index - 1] ?? "";
                      next[index] = displaced;
                      next[index - 1] = moving;
                      setStack(next);
                    }}
                  >
                    Выше
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    aria-label={`Опустить технологию ${String(index + 1)}`}
                    disabled={isSubmitting || index === stackItems.length - 1}
                    onClick={() => {
                      const next = [...stackItems];
                      const moving = next[index] ?? "";
                      const displaced = next[index + 1] ?? "";
                      next[index] = displaced;
                      next[index + 1] = moving;
                      setStack(next);
                    }}
                  >
                    Ниже
                  </Button>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    aria-label={`Удалить технологию ${String(index + 1)}`}
                    disabled={isSubmitting}
                    onClick={() => {
                      setStack(stackItems.filter((_, itemIndex) => itemIndex !== index));
                    }}
                  >
                    Удалить
                  </Button>
                </div>
                <FieldError id={errorId} message={itemError} />
              </li>
            );
          })}
        </ul>
        <div>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={isSubmitting}
            onClick={() => {
              setStack([...stackItems, ""]);
            }}
          >
            Добавить технологию
          </Button>
        </div>
      </fieldset>

      <fieldset className="flex flex-col gap-4 border-t border-border pt-6">
        <legend className="mb-1 text-base font-semibold">Русский</legend>
        <div>
          <label htmlFor="ru-title" className={labelClassName}>
            Название на русском
          </label>
          <input
            id="ru-title"
            type="text"
            aria-invalid={ruTitleError ? true : undefined}
            aria-describedby={ruTitleError ? "ru-title-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={isSubmitting}
            {...register("ru.title")}
          />
          <FieldError id="ru-title-error" message={ruTitleError} />
        </div>
        <div>
          <label htmlFor="ru-summary" className={labelClassName}>
            Краткое описание на русском
          </label>
          <textarea
            id="ru-summary"
            rows={4}
            aria-invalid={ruSummaryError ? true : undefined}
            aria-describedby={ruSummaryError ? "ru-summary-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={isSubmitting}
            {...register("ru.summary")}
          />
          <FieldError id="ru-summary-error" message={ruSummaryError} />
        </div>
      </fieldset>

      <section aria-labelledby="project-english-heading" className="flex flex-col gap-4 border-t border-border pt-6">
        <h2 id="project-english-heading" className="text-base font-semibold">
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
                  setValue("en", { title: "", summary: "" }, { shouldDirty: true });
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
              <label htmlFor="en-title" className={labelClassName}>
                Название на английском
              </label>
              <input
                id="en-title"
                type="text"
                aria-invalid={enTitleError ? true : undefined}
                aria-describedby={enTitleError ? "en-title-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={isSubmitting}
                {...register("en.title")}
              />
              <FieldError id="en-title-error" message={enTitleError} />
            </div>
            <div>
              <label htmlFor="en-summary" className={labelClassName}>
                Краткое описание на английском
              </label>
              <textarea
                id="en-summary"
                rows={4}
                aria-invalid={enSummaryError ? true : undefined}
                aria-describedby={enSummaryError ? "en-summary-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={isSubmitting}
                {...register("en.summary")}
              />
              <FieldError id="en-summary-error" message={enSummaryError} />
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
          {isSubmitting ? "Сохранение…" : mode === "create" ? "Создать проект" : "Сохранить изменения"}
        </Button>
        <CancelEditing isDirty={isDirty} disabled={isSubmitting} />
      </div>
    </form>
  );
}
