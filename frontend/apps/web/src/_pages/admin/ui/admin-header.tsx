"use client";

import Link from "next/link";

import { Button } from "@mysite/ui";
import { ThemeSwitch } from "@/features/theme-switch";

import { useGuardNavigation } from "./unsaved-changes";

export function AdminHeader({ logoutAction }: { logoutAction: () => Promise<void> }) {
  const guardNavigation = useGuardNavigation();

  return (
    <header className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-4">
      <nav aria-label="Админка" className="flex flex-wrap items-center gap-4 text-sm">
        <Link
          className="font-semibold underline-offset-4 hover:underline"
          href="/admin"
          onNavigate={guardNavigation}
        >
          Проекты
        </Link>
        <Link
          className="underline-offset-4 hover:underline"
          href="/admin/profile"
          onNavigate={guardNavigation}
        >
          Профиль
        </Link>
      </nav>
      <ThemeSwitch lang="ru" />
      <form action={logoutAction} onSubmit={guardNavigation}>
        <Button type="submit" variant="outline" size="sm">
          Выйти
        </Button>
      </form>
    </header>
  );
}
