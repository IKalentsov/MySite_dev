import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { AdminProfileResponse } from "@mysite/api-client";

import type { ActionResult, AdminProfileValues } from "../model/types";
import { ProfileEditor } from "./profile-editor";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ refresh: vi.fn() }),
}));

const savedProfile: AdminProfileResponse = {
  translations: {
    ru: { headline: "Привет", about: "Текст обо мне" },
    en: { headline: "Hello", about: "About me" },
  },
};

function initial(overrides: Partial<AdminProfileValues> = {}): AdminProfileValues {
  return {
    ru: { headline: "Привет", about: "Текст обо мне" },
    en: null,
    ...overrides,
  };
}

function warnsBeforeUnload() {
  return !window.dispatchEvent(new Event("beforeunload", { cancelable: true }));
}

describe("ProfileEditor", () => {
  it("only warns while an edit differs from the stored profile", async () => {
    const user = userEvent.setup();
    const { unmount } = render(
      <ProfileEditor initialProfile={initial()} isNew={false} saveAction={vi.fn()} />,
    );

    expect(warnsBeforeUnload()).toBe(false);
    await user.click(screen.getByRole("button", { name: "Добавить английский перевод" }));
    expect(warnsBeforeUnload()).toBe(true);
    await user.click(screen.getByRole("button", { name: "Убрать английский перевод" }));
    expect(warnsBeforeUnload()).toBe(false);
    await user.type(screen.getByLabelText("Заголовок на русском"), "!");
    expect(warnsBeforeUnload()).toBe(true);
    unmount();
    expect(warnsBeforeUnload()).toBe(false);
  });

  it("shows Russian and English separately and makes a missing English translation explicit", () => {
    render(
      <ProfileEditor
        initialProfile={initial()}
        isNew={false}
        saveAction={vi.fn()}
      />,
    );

    expect(screen.getByLabelText("Заголовок на русском")).toHaveValue("Привет");
    expect(screen.getByLabelText("Текст «обо мне» на русском")).toHaveValue("Текст обо мне");
    expect(screen.getByText(/Английский перевод отсутствует/)).toBeInTheDocument();
    expect(screen.queryByLabelText("Заголовок на английском")).not.toBeInTheDocument();
  });

  it("adds a whole English translation, saves it and confirms the result", async () => {
    const user = userEvent.setup();
    const action = vi.fn(
      (values: AdminProfileValues): Promise<ActionResult<AdminProfileResponse>> => {
        void values;
        return Promise.resolve({ ok: true, value: savedProfile });
      },
    );

    render(<ProfileEditor initialProfile={initial()} isNew={false} saveAction={action} />);

    await user.click(screen.getByRole("button", { name: "Добавить английский перевод" }));
    await user.type(screen.getByLabelText("Заголовок на английском"), "Hello");
    await user.type(screen.getByLabelText("Текст «обо мне» на английском"), "About me");
    await user.click(screen.getByRole("button", { name: "Сохранить профиль" }));

    expect(action).toHaveBeenCalledTimes(1);
    expect(action.mock.calls[0]?.[0]).toEqual({
      ru: { headline: "Привет", about: "Текст обо мне" },
      en: { headline: "Hello", about: "About me" },
    });
    expect(await screen.findByRole("status")).toHaveTextContent("Профиль сохранён.");
    expect(screen.getByLabelText("Заголовок на английском")).toHaveValue("Hello");
    expect(warnsBeforeUnload()).toBe(false);
    await user.type(screen.getByLabelText("Заголовок на английском"), "!");
    expect(warnsBeforeUnload()).toBe(true);
    await user.keyboard("{Backspace}");
    expect(warnsBeforeUnload()).toBe(false);
  });

  it("removes the English translation as a whole and saves only Russian", async () => {
    const user = userEvent.setup();
    const action = vi.fn(
      (values: AdminProfileValues): Promise<ActionResult<AdminProfileResponse>> => {
        void values;
        return Promise.resolve({
          ok: true,
          value: { translations: { ru: { headline: "Привет", about: "Текст обо мне" } } },
        });
      },
    );

    render(
      <ProfileEditor
        initialProfile={initial({ en: { headline: "Hello", about: "About me" } })}
        isNew={false}
        saveAction={action}
      />,
    );

    await user.click(screen.getByRole("button", { name: "Убрать английский перевод" }));
    expect(screen.queryByLabelText("Заголовок на английском")).not.toBeInTheDocument();
    expect(screen.getByText(/Английский перевод отсутствует/)).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Сохранить профиль" }));

    expect(action.mock.calls[0]?.[0].en).toBeNull();
  });

  it("ties a Russian validation error to its field and does not call the server", async () => {
    const user = userEvent.setup();
    const action = vi.fn((): Promise<ActionResult<AdminProfileResponse>> =>
      Promise.resolve({ ok: true, value: savedProfile }),
    );

    render(
      <ProfileEditor
        initialProfile={initial({ ru: { headline: "   ", about: "Текст обо мне" } })}
        isNew={false}
        saveAction={action}
      />,
    );

    await user.click(screen.getByRole("button", { name: "Сохранить профиль" }));

    expect(action).not.toHaveBeenCalled();
    const headline = screen.getByLabelText("Заголовок на русском");
    expect(headline).toHaveAttribute("aria-invalid", "true");
    const descriptionId = headline.getAttribute("aria-describedby") ?? "";
    expect(document.getElementById(descriptionId)).toHaveTextContent(
      "Укажите заголовок на русском",
    );
    expect(headline).toHaveFocus();
  });

  it("shows a partial English translation as an error beside the missing field", async () => {
    const user = userEvent.setup();
    const action = vi.fn();

    render(
      <ProfileEditor
        initialProfile={initial({ en: { headline: "Hello", about: "  " } })}
        isNew={false}
        saveAction={action}
      />,
    );

    await user.click(screen.getByRole("button", { name: "Сохранить профиль" }));

    expect(action).not.toHaveBeenCalled();
    expect(screen.getByLabelText("Заголовок на английском")).not.toHaveAttribute("aria-invalid");
    expect(screen.getByLabelText("Текст «обо мне» на английском")).toHaveAttribute(
      "aria-invalid",
      "true",
    );
  });

  it("disables repeat submission while saving and reports a server failure", async () => {
    const user = userEvent.setup();
    let resolveAction: ((result: ActionResult<AdminProfileResponse>) => void) | undefined;
    const action = vi.fn(
      () =>
        new Promise<ActionResult<AdminProfileResponse>>((resolve) => {
          resolveAction = resolve;
        }),
    );

    render(<ProfileEditor initialProfile={initial()} isNew={false} saveAction={action} />);

    const submit = screen.getByRole("button", { name: "Сохранить профиль" });
    await user.type(screen.getByLabelText("Заголовок на русском"), "!");
    await user.click(submit);

    expect(submit).toBeDisabled();
    expect(submit).toHaveTextContent("Сохранение…");
    await user.click(submit);
    expect(action).toHaveBeenCalledTimes(1);

    resolveAction?.({ ok: false, fieldErrors: {}, formError: "Сервер недоступен." });

    expect(await screen.findByRole("alert")).toHaveTextContent("Сервер недоступен.");
    expect(warnsBeforeUnload()).toBe(true);
    expect(screen.getByRole("button", { name: "Сохранить профиль" })).toBeEnabled();
  });
});
