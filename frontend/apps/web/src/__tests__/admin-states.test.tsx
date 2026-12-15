import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";

import AdminError from "../app/admin/(protected)/error";
import AdminLoading from "../app/admin/(protected)/loading";

describe("admin route loading state", () => {
  it("marks the screen as busy and hides the skeleton from assistive technology", () => {
    const { container } = render(<AdminLoading />);

    expect(container.querySelector('[aria-busy="true"]')).not.toBeNull();
    expect(container.querySelectorAll('[aria-hidden="true"]').length).toBeGreaterThan(0);
    expect(container.querySelector("h1")).toBeNull();
  });
});

describe("admin route error state", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("shows a clear message and a retry action without technical detail", () => {
    vi.spyOn(console, "error").mockImplementation(() => undefined);
    render(<AdminError error={new Error("connect ECONNREFUSED 127.0.0.1:5054")} reset={vi.fn()} />);

    expect(
      screen.getByRole("heading", { level: 1, name: "Не удалось загрузить админку" }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Проверьте, что API и база данных доступны/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Повторить" })).toBeInTheDocument();
    expect(screen.queryByText(/ECONNREFUSED/)).not.toBeInTheDocument();
  });

  it("calls reset when the owner retries and logs the technical error once", async () => {
    const user = userEvent.setup();
    const reset = vi.fn();
    const error = new Error("boom");
    const consoleError = vi.spyOn(console, "error").mockImplementation(() => undefined);

    render(<AdminError error={error} reset={reset} />);
    await user.click(screen.getByRole("button", { name: "Повторить" }));

    expect(reset).toHaveBeenCalledTimes(1);
    expect(consoleError).toHaveBeenCalledWith(error);
  });
});
