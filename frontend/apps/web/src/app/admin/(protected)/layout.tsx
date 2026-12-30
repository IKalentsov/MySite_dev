import type { ReactNode } from "react";

import { AdminHeader, AdminNavigation } from "@/_pages/admin";

import { logoutAction } from "../actions";

export default function ProtectedAdminLayout({ children }: { children: ReactNode }) {
  return (
    <div className="mx-auto flex min-h-svh w-full max-w-4xl flex-col px-6 py-10">
      <AdminNavigation>
        <AdminHeader logoutAction={logoutAction} />
        <main className="mt-8 flex flex-col">{children}</main>
      </AdminNavigation>
    </div>
  );
}
