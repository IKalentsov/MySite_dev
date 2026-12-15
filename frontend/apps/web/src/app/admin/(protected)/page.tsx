import type { Metadata } from "next";
import Link from "next/link";

import { AdminProjectList, loadAdminProjects, requireAdminSession } from "@/_pages/admin";
import { Button } from "@mysite/ui";

import { deleteProjectAction } from "../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Проекты — админка MySite" };

export default async function AdminProjectsPage() {
  const token = await requireAdminSession("/admin");
  const projects = await loadAdminProjects(token, "/admin");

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
      <AdminProjectList projects={projects.items} deleteAction={deleteProjectAction} />
    </div>
  );
}
