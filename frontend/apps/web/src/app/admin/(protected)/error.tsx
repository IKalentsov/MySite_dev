"use client";

import { useEffect } from "react";

import { Button } from "@mysite/ui";

export default function AdminError({ error, reset }: { error: Error; reset: () => void }) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <section className="mt-8">
      <h1 className="text-2xl font-semibold tracking-tight">Не удалось загрузить админку</h1>
      <p className="mt-2 text-muted-foreground">
        Проверьте, что API и база данных доступны, и попробуйте ещё раз.
      </p>
      <div className="mt-6">
        <Button onClick={() => reset()}>Повторить</Button>
      </div>
    </section>
  );
}
