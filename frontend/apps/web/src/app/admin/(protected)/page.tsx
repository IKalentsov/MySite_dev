import type { Metadata } from "next";
import Link from "next/link";

import { AdminProjectList, loadAdminProjects, requireAdminSession } from "@/_pages/admin";
import { Button } from "@mysite/ui";

import { deleteProjectAction } from "../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Проекты — админка MySite" };

export default async function AdminProjectsPage({
  searchParams,
}: {
  searchParams: Promise<{ logout?: string }>;
}) {
  const token = await requireAdminSession("/admin");
  const projects = await loadAdminProjects(token, "/admin");
  const query = await searchParams;

  return (
    <div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold tracking-tight">Портфолио-проекты</h1>
        <Button asChild size="sm">
          <Link href="/admin/projects/new">Новый проект</Link>
        </Button>
      </div>
      <p className="mt-2 text-sm text-muted-foreground">
        Все проекты, включая черновики, в том же порядке, что и на сайте.
      </p>
      {query.logout === "failed" ? (
        <p role="alert" className="mt-4 rounded-md border border-destructive/40 bg-muted px-3 py-2 text-sm text-destructive">
          Не удалось выйти: сессия на сервере не завершена. Попробуйте ещё раз.
        </p>
      ) : null}
      <AdminProjectList projects={projects.items} deleteAction={deleteProjectAction} />
    </div>
  );
}
