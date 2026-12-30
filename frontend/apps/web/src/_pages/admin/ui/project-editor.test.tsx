import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { AdminProjectResponse } from "@mysite/api-client";

import type { ActionResult, AdminProjectValues } from "../model/types";
import { ProjectEditor } from "./project-editor";

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

function projectResponse(overrides: Partial<AdminProjectResponse> = {}): AdminProjectResponse {
  return {
    id: "00000000-0000-0000-0000-000000000001",
    link: "https://example.com/project",
    year: 2026,
    sortOrder: 1,
    isPublished: false,
    stack: ["C#", "PostgreSQL"],
    translations: {
      ru: { title: "Проект", summary: "Описание" },
      en: { title: "Project", summary: "Summary" },
    },
    createdAtUtc: "2026-12-15T00:00:00Z",
    updatedAtUtc: "2026-12-15T00:00:00Z",
    ...overrides,
  };
}

function values(overrides: Partial<AdminProjectValues> = {}): AdminProjectValues {
  return {
    link: "https://example.com/project",
    year: "2026",
    sortOrder: "1",
    isPublished: false,
    stack: ["C#", "PostgreSQL"],
    ru: { title: "Проект", summary: "Описание" },
    en: null,
    ...overrides,
  };
}

describe("ProjectEditor", () => {
  it("guards changes to stack order and translations until restored", async () => {
    const user = userEvent.setup();
    render(<ProjectEditor mode="edit" initialValues={values()} saveAction={vi.fn()} />);
    const canUnload = () => window.dispatchEvent(new Event("beforeunload", { cancelable: true }));

    expect(canUnload()).toBe(true);
    await user.click(screen.getByRole("button", { name: "Поднять технологию 2" }));
    expect(canUnload()).toBe(false);
    await user.click(screen.getByRole("button", { name: "Опустить технологию 1" }));
    expect(canUnload()).toBe(true);
    await user.click(screen.getByRole("button", { name: "Добавить английский перевод" }));
    expect(canUnload()).toBe(false);
    await user.click(screen.getByRole("button", { name: "Убрать английский перевод" }));
    expect(canUnload()).toBe(true);
  });

  it.each([
    ["", "Укажите ссылку на проект."],
    ["ftp://example.com", "Ссылка должна быть абсолютным адресом http:// или https://."],
  ])("explains the invalid link '%s' beside the field", async (link, message) => {
    const user = userEvent.setup();
    const action = vi.fn();
    render(<ProjectEditor mode="edit" initialValues={values({ link })} saveAction={action} />);
    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));

    expect(screen.getByLabelText("Ссылка")).toHaveAccessibleDescription(message);
    expect(action).not.toHaveBeenCalled();
  });

  it.each([501, 8192])("submits a %i-character HTTP link intact", async (length) => {
    const user = userEvent.setup();
    const link = "https://example.com/".padEnd(length, "a");
    const action = vi.fn(
      (): Promise<ActionResult<AdminProjectResponse>> =>
        Promise.resolve({ ok: true, value: projectResponse({ link }) }),
    );

    render(<ProjectEditor mode="edit" initialValues={values({ link })} saveAction={action} />);
    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));

    expect(action).toHaveBeenCalledWith(expect.objectContaining({ link }));
    expect(screen.queryByText(/500 символов/)).not.toBeInTheDocument();
  });

  it("keeps a new project a draft: no publish checkbox, an explicit note and a create action", () => {
    const action = vi.fn(
      (values: AdminProjectValues): Promise<ActionResult<AdminProjectResponse>> => {
        void values;
        return Promise.resolve({ ok: true, value: projectResponse() });
      },
    );

    render(
      <ProjectEditor
        mode="create"
        initialValues={values({ link: "", ru: { title: "", summary: "" }, stack: [] })}
        saveAction={action}
      />,
    );

    expect(screen.getByText(/Новый проект сохраняется как черновик/)).toBeInTheDocument();
    expect(screen.queryByLabelText("Опубликован — виден посетителям")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Создать проект" })).toBeInTheDocument();
  });

  it("edits every field on both languages, publishes explicitly and reports success", async () => {
    const user = userEvent.setup();
    const action = vi.fn(
      (values: AdminProjectValues): Promise<ActionResult<AdminProjectResponse>> => {
        void values;
        return Promise.resolve({
          ok: true,
          value: projectResponse({ isPublished: true, stack: ["C#", "PostgreSQL"] }),
        });
      },
    );

    render(
      <ProjectEditor
        mode="edit"
        initialValues={values({ en: { title: "Project", summary: "Summary" } })}
        saveAction={action}
      />,
    );

    await user.clear(screen.getByLabelText("Год"));
    await user.type(screen.getByLabelText("Год"), "2025");
    await user.click(screen.getByLabelText("Опубликован — виден посетителям"));
    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));

    expect(action).toHaveBeenCalledTimes(1);
    const submitted = action.mock.calls[0]?.[0];
    expect(submitted?.year).toBe("2025");
    expect(submitted?.isPublished).toBe(true);
    expect(submitted?.ru).toEqual({ title: "Проект", summary: "Описание" });
    expect(submitted?.en).toEqual({ title: "Project", summary: "Summary" });
    expect(await screen.findByRole("status")).toHaveTextContent("Изменения сохранены.");
    expect(screen.getByLabelText("Опубликован — виден посетителям")).toBeChecked();
  });

  it("adds, reorders and removes stack items and sends the resulting order", async () => {
    const user = userEvent.setup();
    const action = vi.fn(
      (values: AdminProjectValues): Promise<ActionResult<AdminProjectResponse>> => {
        void values;
        return Promise.resolve({ ok: true, value: projectResponse({ stack: ["b", "a"] }) });
      },
    );

    render(
      <ProjectEditor
        mode="edit"
        initialValues={values({ stack: ["a", "b"] })}
        saveAction={action}
      />,
    );

    expect(screen.getByLabelText("Технология 1")).toHaveValue("a");
    await user.click(screen.getByRole("button", { name: "Поднять технологию 2" }));
    expect(screen.getByLabelText("Технология 1")).toHaveValue("b");
    expect(screen.getByLabelText("Технология 2")).toHaveValue("a");

    await user.click(screen.getByRole("button", { name: "Добавить технологию" }));
    await user.type(screen.getByLabelText("Технология 3"), "c");
    await user.click(screen.getByRole("button", { name: "Удалить технологию 3" }));
    expect(screen.queryByLabelText("Технология 3")).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));
    expect(action.mock.calls[0]?.[0].stack).toEqual(["b", "a"]);
  });

  it("unpublishes an explicitly checked project and sends isPublished false", async () => {
    const user = userEvent.setup();
    let submitted: AdminProjectValues | undefined;
    const action = vi.fn(
      (values: AdminProjectValues): Promise<ActionResult<AdminProjectResponse>> => {
        submitted = values;
        return Promise.resolve({ ok: true, value: projectResponse({ isPublished: false }) });
      },
    );

    render(
      <ProjectEditor
        mode="edit"
        initialValues={values({ isPublished: true })}
        saveAction={action}
      />,
    );

    const checkbox = screen.getByLabelText("Опубликован — виден посетителям");
    expect(checkbox).toBeChecked();
    await user.click(checkbox);
    expect(checkbox).not.toBeChecked();
    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));

    expect(action).toHaveBeenCalledTimes(1);
    expect(submitted?.isPublished).toBe(false);
  });

  it("shows field errors beside the field and does not save an invalid project", async () => {
    const user = userEvent.setup();
    const action = vi.fn();

    render(
      <ProjectEditor
        mode="create"
        initialValues={values({
          link: "not-a-link",
          stack: ["ok", " "],
          ru: { title: "", summary: "Описание" },
        })}
        saveAction={action}
      />,
    );

    await user.click(screen.getByRole("button", { name: "Создать проект" }));

    expect(action).not.toHaveBeenCalled();
    expect(screen.getByLabelText("Ссылка")).toHaveAttribute("aria-invalid", "true");
    const title = screen.getByLabelText("Название на русском");
    expect(title).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Ссылка")).toHaveFocus();
    expect(screen.getByLabelText("Технология 2")).toHaveAttribute("aria-invalid", "true");
  });

  it("shows the server's field error for the English translation beside that field", async () => {
    const user = userEvent.setup();
    const action = vi.fn(
      (): Promise<ActionResult<AdminProjectResponse>> =>
        Promise.resolve({
          ok: false,
          fieldErrors: {
            "en.summary": [
              "Заполните описание на английском целиком или уберите английский перевод.",
            ],
          },
        }),
    );

    render(
      <ProjectEditor
        mode="edit"
        initialValues={values({ en: { title: "Project", summary: "Summary" } })}
        saveAction={action}
      />,
    );

    await user.click(screen.getByRole("button", { name: "Сохранить изменения" }));

    const summary = screen.getByLabelText("Краткое описание на английском");
    expect(summary).toHaveAttribute("aria-invalid", "true");
    const alerts = await screen.findAllByRole("alert");
    expect(alerts.map((alert) => alert.textContent).join(" ")).toContain(
      "Заполните описание на английском",
    );
  });

  it("does not submit twice while saving", async () => {
    const user = userEvent.setup();
    let resolveAction: ((result: ActionResult<AdminProjectResponse>) => void) | undefined;
    const action = vi.fn(
      () =>
        new Promise<ActionResult<AdminProjectResponse>>((resolve) => {
          resolveAction = resolve;
        }),
    );

    render(<ProjectEditor mode="edit" initialValues={values()} saveAction={action} />);

    const submit = screen.getByRole("button", { name: "Сохранить изменения" });
    await user.click(submit);

    expect(submit).toBeDisabled();
    await user.click(submit);
    expect(action).toHaveBeenCalledTimes(1);

    resolveAction?.({ ok: true, value: projectResponse() });
    expect(await screen.findByRole("status")).toHaveTextContent("Изменения сохранены.");
  });
});
