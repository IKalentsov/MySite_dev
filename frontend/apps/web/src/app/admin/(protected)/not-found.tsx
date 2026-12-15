import Link from "next/link";

import { Button } from "@mysite/ui";

export default function AdminNotFound() {
  return (
    <section className="mt-8">
      <h1 className="text-2xl font-semibold tracking-tight">Проект не найден</h1>
      <p className="mt-2 text-muted-foreground">Возможно, он уже удалён.</p>
      <Button asChild className="mt-4">
        <Link href="/admin">К списку проектов</Link>
      </Button>
    </section>
  );
}
