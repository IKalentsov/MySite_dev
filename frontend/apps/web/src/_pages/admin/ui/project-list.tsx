"use client";

import Link from "next/link";
import { useState } from "react";

import type { AdminProjectResponse } from "@mysite/api-client";
import { Button } from "@mysite/ui";

export function AdminProjectList({
  projects,
  deleteAction,
}: {
  projects: AdminProjectResponse[];
  deleteAction: (id: string) => Promise<{ error?: string }>;
}) {
  const [confirmingId, setConfirmingId] = useState<string | null>(null);
  const [pendingId, setPendingId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function confirmDelete(id: string) {
    if (pendingId !== null) {
      return;
    }

    setPendingId(id);
    setError(null);

    try {
      const result = await deleteAction(id);

      if (result.error) {
        setError(result.error);
        setPendingId(null);
      }
    } finally {
      setPendingId((current) => (current === id ? null : current));
    }
  }

  if (projects.length === 0) {
    return (
      <section aria-labelledby="projects-empty-heading" className="mt-8">
        <h2 id="projects-empty-heading" className="text-lg font-semibold">
          Проектов пока нет
        </h2>
        <p className="mt-2 text-muted-foreground">
          Создайте первый проект — он сохранится как черновик и не появится на сайте, пока вы его не
          опубликуете.
        </p>
        <Button asChild className="mt-4">
          <Link href="/admin/projects/new">Создать первый проект</Link>
        </Button>
      </section>
    );
  }

  return (
    <div className="mt-6">
      {error ? (
        <p role="alert" className="mb-4 rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          {error}
        </p>
      ) : null}

      <ul className="flex flex-col gap-4">
        {projects.map((project) => {
          const title = project.translations.ru?.title ?? "Без русского названия";
          const confirming = confirmingId === project.id;
          const pending = pendingId === project.id;

          return (
            <li key={project.id}>
              <article
                aria-labelledby={`project-${project.id}-title`}
                className="rounded-lg border border-border bg-card p-4 text-card-foreground"
              >
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div className="min-w-0">
                    <h2 id={`project-${project.id}-title`} className="text-lg font-semibold break-words">
                      {title}
                    </h2>
                    <p className="mt-1 text-sm text-muted-foreground">
                      Год: {String(project.year)} · Порядок: {String(project.sortOrder)}
                    </p>
                    <a
                      href={project.link}
                      rel="noreferrer"
                      target="_blank"
                      className="mt-1 block text-sm break-all text-primary underline-offset-4 hover:underline"
                    >
                      {project.link}
                    </a>
                  </div>
                  <span
                    className={`rounded-full border px-2 py-0.5 text-xs ${
                      project.isPublished
                        ? "border-primary/40 text-foreground"
                        : "border-border text-muted-foreground"
                    }`}
                  >
                    {project.isPublished ? "Опубликован" : "Черновик"}
                  </span>
                </div>

                <div className="mt-4 flex flex-wrap items-center gap-3">
                  <Link
                    href={`/admin/projects/${project.id}`}
                    aria-label={`Редактировать проект: ${title}`}
                    className="text-sm font-medium text-primary underline-offset-4 hover:underline"
                  >
                    Редактировать
                  </Link>
                  <Button
                    type="button"
                    variant="destructive"
                    size="sm"
                    aria-label={`Удалить проект: ${title}`}
                    onClick={() => {
                      setConfirmingId(project.id);
                      setError(null);
                    }}
                  >
                    Удалить
                  </Button>
                </div>

                {confirming ? (
                  <div
                    role="group"
                    aria-label={`Подтверждение удаления: ${title}`}
                    className="mt-3 rounded-md border border-destructive/40 p-3"
                  >
                    <p className="text-sm">
                      Удалить проект «{title}» безвозвратно? Переводы и стек тоже будут удалены.
                    </p>
                    <div className="mt-3 flex flex-wrap gap-2">
                      <Button
                        type="button"
                        variant="destructive"
                        size="sm"
                        disabled={pending}
                        onClick={() => {
                          void confirmDelete(project.id);
                        }}
                      >
                        {pending ? "Удаление…" : "Да, удалить"}
                      </Button>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        disabled={pending}
                        onClick={() => {
                          setConfirmingId(null);
                        }}
                      >
                        Отмена
                      </Button>
                    </div>
                  </div>
                ) : null}
              </article>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
