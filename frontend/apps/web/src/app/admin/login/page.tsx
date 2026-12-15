import type { Metadata } from "next";
import { redirect } from "next/navigation";

import {
  LoginForm,
  readAdminSessionToken,
  safeAdminNextPath,
  validateAdminSession,
} from "@/_pages/admin";

import { loginAction } from "../actions";

export const dynamic = "force-dynamic";

export const metadata: Metadata = { title: "Вход в админку — MySite" };

export default async function AdminLoginPage({
  searchParams,
}: {
  searchParams: Promise<{ next?: string; reason?: string }>;
}) {
  const parameters = await searchParams;
  const next = safeAdminNextPath(parameters.next);
  const token = await readAdminSessionToken();

  if (token) {
    let valid = false;

    try {
      valid = await validateAdminSession(token);
    } catch (error) {
      console.error(error);
    }

    if (valid) {
      redirect(next);
    }
  }

  const notice =
    parameters.reason === "expired"
      ? "Сессия истекла — изменения не сохранены. Войдите снова."
      : parameters.reason === "logged-out"
        ? "Вы вышли из админки."
        : null;

  return (
    <main className="mx-auto flex min-h-svh w-full max-w-xl flex-col px-6 py-10">
      <h1 className="text-2xl font-semibold tracking-tight">Вход в админку</h1>
      <p className="mt-2 text-muted-foreground">Закрытая область владельца сайта.</p>
      <LoginForm action={loginAction} next={next} notice={notice} />
    </main>
  );
}
