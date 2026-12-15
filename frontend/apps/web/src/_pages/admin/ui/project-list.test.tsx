import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { AdminProjectResponse } from "@mysite/api-client";

import { AdminProjectList } from "./project-list";

function project(
  id: string,
  title: string,
  isPublished: boolean,
  overrides: Partial<AdminProjectResponse> = {},
): AdminProjectResponse {
  return {
    id,
    link: `https://example.com/${id}`,
    year: 2026,
    sortOrder: 1,
    isPublished,
    stack: ["C#"],
    translations: { ru: { title, summary: "Описание" } },
    createdAtUtc: "2026-12-15T00:00:00Z",
    updatedAtUtc: "2026-12-15T00:00:00Z",
    ...overrides,
  };
}

describe("AdminProjectList", () => {
  it("shows an empty state with a way to create the first project", () => {
    render(<AdminProjectList projects={[]} deleteAction={vi.fn()} />);

    expect(screen.getByRole("heading", { name: "Проектов пока нет" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Создать первый проект" })).toHaveAttribute(
      "href",
      "/admin/projects/new",
    );
  });

  it("shows every project with its status, year, order and an edit link", () => {
    render(
      <AdminProjectList
        projects={[
          project("draft", "Черновой проект", false),
          project("live", "Опубликованный проект", true, { year: 2025, sortOrder: 3 }),
        ]}
        deleteAction={vi.fn()}
      />,
    );

    const articles = screen.getAllByRole("article");
    expect(articles).toHaveLength(2);

    const draft = within(articles[0] as HTMLElement);
    expect(draft.getByRole("heading", { level: 2, name: "Черновой проект" })).toBeInTheDocument();
    expect(draft.getByText("Черновик")).toBeInTheDocument();
    expect(draft.getByText(/Год: 2026/)).toBeInTheDocument();
    expect(draft.getByRole("link", { name: "Редактировать проект: Черновой проект" })).toHaveAttribute(
      "href",
      "/admin/projects/draft",
    );

    const live = within(articles[1] as HTMLElement);
    expect(live.getByText("Опубликован")).toBeInTheDocument();
    expect(live.getByText(/Год: 2025/)).toBeInTheDocument();
    expect(live.getByText(/Порядок: 3/)).toBeInTheDocument();
  });

  it("requires explicit confirmation before deleting and calls the action only after it", async () => {
    const user = userEvent.setup();
    const action = vi.fn(() => Promise.resolve({}));

    render(
      <AdminProjectList projects={[project("abc", "Проект", false)]} deleteAction={action} />,
    );

    await user.click(screen.getByRole("button", { name: "Удалить проект: Проект" }));
    expect(action).not.toHaveBeenCalled();

    const confirmation = screen.getByRole("group", { name: "Подтверждение удаления: Проект" });
    expect(confirmation).toHaveTextContent(/безвозвратно/);

    await user.click(within(confirmation).getByRole("button", { name: "Отмена" }));
    expect(screen.queryByRole("group", { name: "Подтверждение удаления: Проект" })).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "Удалить проект: Проект" }));
    const confirmButton = screen.getByRole("button", { name: "Да, удалить" });
    await user.click(confirmButton);

    expect(action).toHaveBeenCalledTimes(1);
    expect(action).toHaveBeenCalledWith("abc");
  });

  it("disables the confirmation while deleting and shows an error if it fails", async () => {
    const user = userEvent.setup();
    let resolveAction: ((result: { error?: string }) => void) | undefined;
    const action = vi.fn(
      () =>
        new Promise<{ error?: string }>((resolve) => {
          resolveAction = resolve;
        }),
    );

    render(<AdminProjectList projects={[project("abc", "Проект", false)]} deleteAction={action} />);

    await user.click(screen.getByRole("button", { name: "Удалить проект: Проект" }));
    const confirmButton = screen.getByRole("button", { name: "Да, удалить" });
    await user.click(confirmButton);

    expect(confirmButton).toBeDisabled();
    expect(confirmButton).toHaveTextContent("Удаление…");

    resolveAction?.({ error: "Проект не найден." });

    expect(await screen.findByRole("alert")).toHaveTextContent("Проект не найден.");
  });
});