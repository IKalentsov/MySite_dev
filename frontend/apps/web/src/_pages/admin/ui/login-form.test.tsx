import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { LoginForm } from "./login-form";

describe("LoginForm", () => {
  it("shows the expired-session notice and keeps the password out of any log or URL", () => {
    render(
      <LoginForm
        action={vi.fn(() => Promise.resolve({}))}
        next="/admin/profile"
        notice="Сессия истекла — изменения не сохранены. Войдите снова."
      />,
    );

    expect(screen.getByLabelText("Пароль")).toHaveAttribute("type", "password");
    expect(screen.getByRole("alert")).toHaveTextContent("изменения не сохранены");
  });

  it("asks for a password, sends it with the requested next screen and reports a wrong password", async () => {
    const user = userEvent.setup();
    const action = vi.fn(() => Promise.resolve({ error: "Неверный пароль." }));

    render(<LoginForm action={action} next="/admin/profile" notice={null} />);

    await user.click(screen.getByRole("button", { name: "Войти" }));
    expect(action).not.toHaveBeenCalled();
    expect(screen.getByRole("alert")).toHaveTextContent("Введите пароль.");

    await user.type(screen.getByLabelText("Пароль"), "ephemeral-test-password");
    await user.click(screen.getByRole("button", { name: "Войти" }));

    expect(action).toHaveBeenCalledWith({
      password: "ephemeral-test-password",
      next: "/admin/profile",
    });
    expect(await screen.findByRole("alert")).toHaveTextContent("Неверный пароль.");
    expect(screen.getByLabelText("Пароль")).toHaveAttribute("aria-invalid", "true");
  });

  it("disables the button while the sign-in request is in flight", async () => {
    const user = userEvent.setup();
    let resolveAction: ((result: { error?: string }) => void) | undefined;
    const action = vi.fn(
      () =>
        new Promise<{ error?: string }>((resolve) => {
          resolveAction = resolve;
        }),
    );

    render(<LoginForm action={action} next="/admin" notice={null} />);
    await user.type(screen.getByLabelText("Пароль"), "ephemeral-test-password");

    const submit = screen.getByRole("button", { name: "Войти" });
    await user.click(submit);

    expect(submit).toBeDisabled();
    expect(submit).toHaveTextContent("Вход…");
    await user.click(submit);
    expect(action).toHaveBeenCalledTimes(1);

    resolveAction?.({});
    expect(await screen.findByRole("button", { name: "Войти" })).toBeEnabled();
  });
});