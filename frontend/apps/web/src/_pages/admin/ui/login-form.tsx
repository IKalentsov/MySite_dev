"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { useForm } from "react-hook-form";

import { Button } from "@mysite/ui";

import { loginFormSchema, type LoginValues } from "../model/schemas";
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
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({
    resolver: zodResolver(loginFormSchema),
    defaultValues: { password: "" },
  });

  async function submit(values: LoginValues) {
    const result = await action({ password: values.password, next });

    if (result.error) {
      setError("password", { type: "server", message: result.error });
    }
  }

  const passwordError = errors.password?.message;

  return (
    <form
      onSubmit={(event) => {
        void handleSubmit(submit)(event);
      }}
      noValidate
      className="mt-8 flex max-w-sm flex-col gap-4"
    >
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
          type="password"
          autoComplete="current-password"
          aria-invalid={passwordError ? true : undefined}
          aria-describedby={passwordError ? "admin-login-error" : undefined}
          className={`${inputClassName} mt-1`}
          disabled={isSubmitting}
          {...register("password")}
        />
        {passwordError ? (
          <p id="admin-login-error" role="alert" className="mt-1 text-sm text-destructive">
            {passwordError}
          </p>
        ) : null}
      </div>

      <div>
        <Button type="submit" disabled={isSubmitting} aria-busy={isSubmitting}>
          {isSubmitting ? "Вход…" : "Войти"}
        </Button>
      </div>
    </form>
  );
}
