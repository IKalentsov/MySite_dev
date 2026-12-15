import type { Metadata } from "next";

import { ProjectEditor, requireAdminSession, type AdminProjectValues } from "@/_pages/admin";

import { createProjectAction } from "../../../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Новый проект — админка MySite" };

export default async function NewAdminProjectPage() {
  await requireAdminSession("/admin/projects/new");

  const initialValues: AdminProjectValues = {
    link: "",
    year: String(new Date().getUTCFullYear()),
    sortOrder: "0",
    isPublished: false,
    stack: [],
    ru: { title: "", summary: "" },
    en: null,
  };

  return (
    <div>
      <h1 className="text-2xl font-semibold tracking-tight">Новый проект</h1>
      <p className="mt-2 text-sm text-muted-foreground">
        Заполните карточку. Новый проект сохраняется черновиком и не появляется на сайте до публикации.
      </p>
      <ProjectEditor mode="create" initialValues={initialValues} saveAction={createProjectAction} />
    </div>
  );
}
