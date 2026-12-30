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
  ["ru", "Включить светлую тему", "Включить тёмную тему"],
  ["en", "Switch to light mode", "Switch to dark mode"],
] as const)(
  "toggles from the system palette and back with a single button in %s",
  async (lang, light, dark) => {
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

    const button = screen.getByRole("button", { name: light });
    await user.click(button);
    expect(button).toHaveAccessibleName(dark);
    await user.click(button);
    expect(button).toHaveAccessibleName(light);
  },
);
