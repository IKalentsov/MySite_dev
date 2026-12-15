"use client";

import { ThemeProvider } from "next-themes";
import type { ReactNode } from "react";

// The theme bootstrap script must execute on the server-rendered page, but React must not treat
// it as an executable client-rendered script (it warns in development and never runs it anyway).
// See node_modules/next/dist/docs/app/guides/preventing-flash-before-hydration.md (InlineScript).
const themeScriptProps = {
  type: typeof window === "undefined" ? "text/javascript" : "text/plain",
} as const;

export function Providers({ children }: { children: ReactNode }) {
  return (
    <ThemeProvider
      attribute="class"
      defaultTheme="system"
      enableSystem
      disableTransitionOnChange
      scriptProps={themeScriptProps}
    >
      {children}
    </ThemeProvider>
  );
}
