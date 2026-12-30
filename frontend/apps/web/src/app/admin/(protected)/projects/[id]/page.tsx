import type { Metadata } from "next";
import { notFound } from "next/navigation";

import {
  ProjectEditor,
  loadAdminProject,
  requireAdminSession,
  toProjectValues,
} from "@/_pages/admin";

import { updateProjectAction } from "../../../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Редактирование проекта — админка MySite" };

export default async function AdminProjectPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ created?: string }>;
}) {
  const { id } = await params;
  const nextPath = `/admin/projects/${id}`;
  const token = await requireAdminSession(nextPath);
  const project = await loadAdminProject(token, id, nextPath);

  if (!project) {
    notFound();
  }

  const query = await searchParams;
  const title = project.translations.ru?.title ?? "Проект";

  return (
    <div>
      <h1 className="text-2xl font-semibold tracking-tight break-words">{title}</h1>
      <p className="mt-2 text-sm wrap-anywhere text-muted-foreground">
        Статус: {project.isPublished ? "опубликован" : "черновик"}. Ссылка проекта: {project.link}
      </p>
      {query.created === "1" ? (
        <p role="status" className="mt-4 rounded-md border border-border bg-muted px-3 py-2 text-sm">
          Проект создан как черновик.
        </p>
      ) : null}
      <ProjectEditor
        mode="edit"
        initialValues={toProjectValues(project)}
        saveAction={updateProjectAction.bind(null, id)}
      />
    </div>
  );
}
