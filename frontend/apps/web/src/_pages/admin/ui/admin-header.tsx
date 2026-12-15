import Link from "next/link";

import { Button } from "@mysite/ui";

export function AdminHeader({ logoutAction }: { logoutAction: () => Promise<void> }) {
  return (
    <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-4">
      <nav aria-label="Админка" className="flex flex-wrap items-center gap-4 text-sm">
        <Link className="font-semibold underline-offset-4 hover:underline" href="/admin">
          Проекты
        </Link>
        <Link className="underline-offset-4 hover:underline" href="/admin/profile">
          Профиль
        </Link>
      </nav>
      <form action={logoutAction}>
        <Button type="submit" variant="outline" size="sm">
          Выйти
        </Button>
      </form>
    </header>
  );
}
