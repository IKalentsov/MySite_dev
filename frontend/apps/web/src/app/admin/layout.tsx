import type { Metadata } from "next";
import type { ReactNode } from "react";

import { Providers } from "../providers";
import "../globals.css";

export const metadata: Metadata = {
  title: "Админка — MySite",
  robots: { index: false, follow: false },
};

export default function AdminRootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="ru" suppressHydrationWarning>
      <body>
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
