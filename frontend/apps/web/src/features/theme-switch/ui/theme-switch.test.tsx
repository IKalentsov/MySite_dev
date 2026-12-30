import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { ThemeProvider } from "next-themes";
import { afterEach, expect, test, vi } from "vitest";

import { ThemeSwitch } from "./theme-switch";

afterEach(() => {
  vi.unstubAllGlobals();
  localStorage.removeItem("theme");
});

test.each([
  ["ru", "Тема", "Системная", "Светлая", "Тёмная"],
  ["en", "Theme", "System", "Light", "Dark"],
] as const)(
  "shows the chosen mode in %s even when System resolves to Dark",
  async (lang, name, system, light, dark) => {
    vi.stubGlobal("matchMedia", () => ({
      matches: true,
      addListener: vi.fn(),
      removeListener: vi.fn(),
    }));
    const user = userEvent.setup();
    render(
      <ThemeProvider scriptProps={{ type: "text/plain" }}>
        <ThemeSwitch lang={lang} />
      </ThemeProvider>,
    );

    const select = screen.getByRole("combobox", { name });
    expect(select).toHaveDisplayValue(system);
    for (const choice of [light, dark, system]) {
      await user.selectOptions(select, choice);
      expect(select).toHaveDisplayValue(choice);
    }
  },
);
