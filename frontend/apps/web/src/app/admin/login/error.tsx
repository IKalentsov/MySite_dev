"use client";

import { useEffect } from "react";

import { Button } from "@mysite/ui";

export default function AdminLoginError({ error, reset }: { error: Error; reset: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <main className="mx-auto flex min-h-svh w-full max-w-xl flex-col justify-center px-6 py-10">
      <h1 className="text-2xl font-semibold tracking-tight">Не удалось открыть страницу входа</h1>
      <p className="mt-2 text-muted-foreground">
        Проверьте, что API и база данных доступны, и попробуйте ещё раз.
      </p>
      <div className="mt-6">
        <Button onClick={() => reset()}>Повторить</Button>
      </div>
    </main>
  );
}
