"use client";

import { useTheme } from "next-themes";
import { useSyncExternalStore } from "react";

import type { Locale } from "@/shared/config/locales";

const labels = {
  ru: { title: "Тема", system: "Системная", light: "Светлая", dark: "Тёмная" },
  en: { title: "Theme", system: "System", light: "Light", dark: "Dark" },
};

const subscribe = () => () => undefined;

export function ThemeSwitch({ lang }: { lang: Locale }) {
  const { theme, setTheme } = useTheme();
  const text = labels[lang];
  // Reserve the control's space until next-themes can read the stored choice.
  const hydrated = useSyncExternalStore(
    subscribe,
    () => true,
    () => false,
  );

  return (
    <label className={`flex items-center gap-2 text-sm ${hydrated ? "" : "invisible"}`}>
      {text.title}
      <select
        className="min-h-11 rounded-md border border-muted-foreground bg-background px-2 text-base text-foreground focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-foreground"
        value={hydrated ? theme : "system"}
        onChange={(event) => setTheme(event.currentTarget.value)}
      >
        <option value="system">{text.system}</option>
        <option value="light">{text.light}</option>
        <option value="dark">{text.dark}</option>
      </select>
    </label>
  );
}
