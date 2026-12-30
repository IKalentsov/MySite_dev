"use client";

import { useTheme } from "next-themes";
import { useSyncExternalStore } from "react";

import { Button } from "@mysite/ui";
import type { Locale } from "@/shared/config/locales";

const labels = {
  ru: { light: "Включить светлую тему", dark: "Включить тёмную тему" },
  en: { light: "Switch to light mode", dark: "Switch to dark mode" },
};

const subscribe = () => () => undefined;

export function ThemeSwitch({ lang }: { lang: Locale }) {
  const { resolvedTheme, setTheme } = useTheme();

  // Reserve the control's space until next-themes can read the stored choice.
  const hydrated = useSyncExternalStore(
    subscribe,
    () => true,
    () => false,
  );

  const next = hydrated && resolvedTheme === "dark" ? "light" : "dark";
  const label = labels[lang][next];

  return (
    <Button
      type="button"
      variant="ghost"
      size="icon-lg"
      className={`cursor-pointer rounded-full bg-background text-foreground transition-none focus-visible:ring-2 focus-visible:ring-foreground ${hydrated ? "" : "invisible"}`}
      aria-label={label}
      title={label}
      onClick={() => setTheme(next)}
    >
      <svg
        aria-hidden="true"
        viewBox="0 0 24 24"
        className="size-5"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.8"
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        {next === "light" ? (
          <>
            <circle cx="12" cy="12" r="4" />
            <path d="M12 2v2m0 16v2M2 12h2m16 0h2M4.93 4.93l1.41 1.41m11.32 11.32 1.41 1.41M4.93 19.07l1.41-1.41M17.66 6.34l1.41-1.41" />
          </>
        ) : (
          <path d="M20.9 13.4A9 9 0 0 1 10.6 3.1a9 9 0 1 0 10.3 10.3Z" />
        )}
      </svg>
    </Button>
  );
}
