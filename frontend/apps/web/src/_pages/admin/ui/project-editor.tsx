"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";

import type { AdminProjectResponse } from "@mysite/api-client";
import { Button } from "@mysite/ui";

import type { ActionResult, AdminProjectValues, FieldErrors } from "../model/types";
import { toProjectValues } from "../model/mapping";
import { fieldId, validateProjectValues } from "../model/validation";
import { FieldError, inputClassName, labelClassName } from "./field-error";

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
  const [values, setValues] = useState(initialValues);
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);
  const [pending, setPending] = useState(false);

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

  function clearStackErrors() {
    setErrors((current) =>
      Object.fromEntries(Object.entries(current).filter(([key]) => !key.startsWith("stack"))),
    );
  }

  function update(field: "link" | "year" | "sortOrder" | "isPublished", value: string | boolean) {
    setValues((current) => ({ ...current, [field]: value }));
    clearError(field);
    setSaved(false);
  }

  function setRu(field: "title" | "summary", value: string) {
    setValues((current) => ({ ...current, ru: { ...current.ru, [field]: value } }));
    clearError(`translations.ru.${field}`);
    setSaved(false);
  }

  function setEn(field: "title" | "summary", value: string) {
    setValues((current) =>
      current.en ? { ...current, en: { ...current.en, [field]: value } } : current,
    );
    clearError(`translations.en.${field}`);
    setSaved(false);
  }

  function updateStackItem(index: number, value: string) {
    setValues((current) => {
      const stack = [...current.stack];
      stack[index] = value;
      return { ...current, stack };
    });
    clearError(`stack[${String(index)}]`);
    setSaved(false);
  }

  function addStackItem() {
    setValues((current) => ({ ...current, stack: [...current.stack, ""] }));
    setSaved(false);
  }

  function removeStackItem(index: number) {
    setValues((current) => ({ ...current, stack: current.stack.filter((_, i) => i !== index) }));
    clearStackErrors();
    setSaved(false);
  }

  function moveStackItem(index: number, offset: number) {
    setValues((current) => {
      const target = index + offset;

      if (target < 0 || target >= current.stack.length) {
        return current;
      }

      const stack = [...current.stack];
      const moving = stack[index] ?? "";
      const displaced = stack[target] ?? "";
      stack[index] = displaced;
      stack[target] = moving;
      return { ...current, stack };
    });
    clearStackErrors();
    setSaved(false);
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (pending) {
      return;
    }

    setSaved(false);
    setFormError(null);

    const found = validateProjectValues(values);
    setErrors(found);

    if (Object.keys(found).length > 0) {
      focusFirstError(found);
      return;
    }

    setPending(true);

    try {
      const result = await saveAction(values);

      if (result.ok) {
        setErrors({});

        if (mode === "create") {
          router.push(`/admin/projects/${result.value.id}?created=1`);
          router.refresh();
          return;
        }

        setValues(toProjectValues(result.value));
        setSaved(true);
        router.refresh();
      } else {
        setErrors(result.fieldErrors);
        setFormError(
          result.formError ??
            (Object.keys(result.fieldErrors).length > 0
              ? "Проверьте выделенные поля."
              : "Не удалось сохранить проект."),
        );
        focusFirstError(result.fieldErrors);
      }
    } finally {
      setPending(false);
    }
  }

  const linkError = errors.link?.[0];
  const yearError = errors.year?.[0];
  const sortOrderError = errors.sortOrder?.[0];
  const ruTitleError = errors["translations.ru.title"]?.[0];
  const ruSummaryError = errors["translations.ru.summary"]?.[0];
  const enTitleError = errors["translations.en.title"]?.[0];
  const enSummaryError = errors["translations.en.summary"]?.[0];
  const generalErrors = Object.entries(errors)
    .filter(([key]) => fieldId(key) === null)
    .flatMap(([, messages]) => messages);

  return (
    <form onSubmit={(event) => {
        void handleSubmit(event);
      }} noValidate className="mt-6 flex max-w-2xl flex-col gap-6">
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

      {generalErrors.length > 0 ? (
        <p role="alert" className="rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          {generalErrors.join(" ")}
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
            name="link"
            type="url"
            value={values.link}
            onChange={(event) => {
              update("link", event.target.value);
            }}
            aria-invalid={linkError ? true : undefined}
            aria-describedby={linkError ? "link-error" : undefined}
            placeholder="https://github.com/…"
            className={`${inputClassName} mt-1`}
            disabled={pending}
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
              name="year"
              type="text"
              inputMode="numeric"
              value={values.year}
              onChange={(event) => {
                update("year", event.target.value);
              }}
              aria-invalid={yearError ? true : undefined}
              aria-describedby={yearError ? "year-error" : undefined}
              className={`${inputClassName} mt-1`}
              disabled={pending}
            />
            <FieldError id="year-error" message={yearError} />
          </div>
          <div>
            <label htmlFor="sortOrder" className={labelClassName}>
              Порядок в году
            </label>
            <input
              id="sortOrder"
              name="sortOrder"
              type="text"
              inputMode="numeric"
              value={values.sortOrder}
              onChange={(event) => {
                update("sortOrder", event.target.value);
              }}
              aria-invalid={sortOrderError ? true : undefined}
              aria-describedby={sortOrderError ? "sortOrder-error" : undefined}
              className={`${inputClassName} mt-1`}
              disabled={pending}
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
              name="isPublished"
              type="checkbox"
              checked={values.isPublished}
              onChange={(event) => {
                update("isPublished", event.target.checked);
              }}
              className="size-4"
              disabled={pending}
            />
            <label htmlFor="isPublished" className="text-sm font-medium">
              Опубликован — виден посетителям
            </label>
          </div>
        )}
      </fieldset>

      <fieldset className="flex flex-col gap-2 border-t border-border pt-6">
        <legend className="mb-1 text-base font-semibold">Стек технологий</legend>
        {values.stack.length === 0 ? (
          <p className="text-sm text-muted-foreground">Список технологий пуст.</p>
        ) : null}
        <ul className="flex flex-col gap-3">
          {values.stack.map((item, index) => {
            const itemError = errors[`stack[${String(index)}]`]?.[0];
            const inputId = `stack-${String(index)}`;
            const errorId = `${inputId}-error`;

            return (
              <li key={inputId}>
                <div className="flex flex-wrap items-center gap-2">
                  <label htmlFor={inputId} className="sr-only">
                    Технология {String(index + 1)}
                  </label>
                  <input
                    id={inputId}
                    name={inputId}
                    type="text"
                    value={item}
                    onChange={(event) => {
                      updateStackItem(index, event.target.value);
                    }}
                    aria-invalid={itemError ? true : undefined}
                    aria-describedby={itemError ? errorId : undefined}
                    className={`${inputClassName} min-w-0 flex-1`}
                    disabled={pending}
                  />
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    aria-label={`Поднять технологию ${String(index + 1)}`}
                    disabled={pending || index === 0}
                    onClick={() => {
                      moveStackItem(index, -1);
                    }}
                  >
                    Выше
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    aria-label={`Опустить технологию ${String(index + 1)}`}
                    disabled={pending || index === values.stack.length - 1}
                    onClick={() => {
                      moveStackItem(index, 1);
                    }}
                  >
                    Ниже
                  </Button>
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    aria-label={`Удалить технологию ${String(index + 1)}`}
                    disabled={pending}
                    onClick={() => {
                      removeStackItem(index);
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
            disabled={pending}
            onClick={() => {
              addStackItem();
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
            name="ru-title"
            type="text"
            value={values.ru.title}
            onChange={(event) => {
              setRu("title", event.target.value);
            }}
            aria-invalid={ruTitleError ? true : undefined}
            aria-describedby={ruTitleError ? "ru-title-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={pending}
          />
          <FieldError id="ru-title-error" message={ruTitleError} />
        </div>
        <div>
          <label htmlFor="ru-summary" className={labelClassName}>
            Краткое описание на русском
          </label>
          <textarea
            id="ru-summary"
            name="ru-summary"
            rows={4}
            value={values.ru.summary}
            onChange={(event) => {
              setRu("summary", event.target.value);
            }}
            aria-invalid={ruSummaryError ? true : undefined}
            aria-describedby={ruSummaryError ? "ru-summary-error" : undefined}
            className={`${inputClassName} mt-1`}
            disabled={pending}
          />
          <FieldError id="ru-summary-error" message={ruSummaryError} />
        </div>
      </fieldset>

      <section aria-labelledby="project-english-heading" className="flex flex-col gap-4 border-t border-border pt-6">
        <h2 id="project-english-heading" className="text-base font-semibold">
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
                  setValues((current) => ({ ...current, en: { title: "", summary: "" } }));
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
                name="en-title"
                type="text"
                value={values.en.title}
                onChange={(event) => {
                  setEn("title", event.target.value);
                }}
                aria-invalid={enTitleError ? true : undefined}
                aria-describedby={enTitleError ? "en-title-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={pending}
              />
              <FieldError id="en-title-error" message={enTitleError} />
            </div>
            <div>
              <label htmlFor="en-summary" className={labelClassName}>
                Краткое описание на английском
              </label>
              <textarea
                id="en-summary"
                name="en-summary"
                rows={4}
                value={values.en.summary}
                onChange={(event) => {
                  setEn("summary", event.target.value);
                }}
                aria-invalid={enSummaryError ? true : undefined}
                aria-describedby={enSummaryError ? "en-summary-error" : undefined}
                className={`${inputClassName} mt-1`}
                disabled={pending}
              />
              <FieldError id="en-summary-error" message={enSummaryError} />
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
          {pending ? "Сохранение…" : mode === "create" ? "Создать проект" : "Сохранить изменения"}
        </Button>
      </div>
    </form>
  );
}