"use client";

import { useState, type FormEvent } from "react";

import { Button } from "@mysite/ui";

import { inputClassName, labelClassName } from "./field-error";

type LoginAction = (values: { password: string; next: string }) => Promise<{ error?: string }>;

export function LoginForm({
  action,
  next,
  notice,
}: {
  action: LoginAction;
  next: string;
  notice: string | null;
}) {
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (pending) {
      return;
    }

    if (password.length === 0) {
      setError("Введите пароль.");
      return;
    }

    setError(null);
    setPending(true);

    try {
      const result = await action({ password, next });

      if (result.error) {
        setError(result.error);
      }
    } finally {
      setPending(false);
    }
  }

  return (
    <form onSubmit={(event) => {
        void handleSubmit(event);
      }} noValidate className="mt-8 flex max-w-sm flex-col gap-4">
      {notice ? (
        <p role="alert" className="rounded-md border border-border bg-muted px-3 py-2 text-sm text-foreground">
          {notice}
        </p>
      ) : null}

      <div>
        <label htmlFor="admin-password" className={labelClassName}>
          Пароль
        </label>
        <input
          id="admin-password"
          name="password"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(event) => {
            setPassword(event.target.value);
          }}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "admin-login-error" : undefined}
          className={`${inputClassName} mt-1`}
          disabled={pending}
        />
        {error ? (
          <p id="admin-login-error" role="alert" className="mt-1 text-sm text-destructive">
            {error}
          </p>
        ) : null}
      </div>

      <div>
        <Button type="submit" disabled={pending} aria-busy={pending}>
          {pending ? "Вход…" : "Войти"}
        </Button>
      </div>
    </form>
  );
}