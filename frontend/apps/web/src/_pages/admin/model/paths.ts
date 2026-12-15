export function safeAdminNextPath(value: string | null | undefined, fallback = "/admin"): string {
  if (!value) {
    return fallback;
  }

  const isAdminPath =
    value === "/admin" ||
    value.startsWith("/admin/") ||
    value.startsWith("/admin?");

  if (!isAdminPath || value.startsWith("//") || value.includes("\\") || /[\r\n]/.test(value)) {
    return fallback;
  }

  return value;
}

export function adminLoginUrl(nextPath: string, reason?: "expired" | "logged-out"): string {
  const parameters = new URLSearchParams({ next: safeAdminNextPath(nextPath) });

  if (reason) {
    parameters.set("reason", reason);
  }

  return `/admin/login?${parameters.toString()}`;
}

export function adminSessionExpiredUrl(nextPath: string): string {
  return `/admin/session-expired?next=${encodeURIComponent(safeAdminNextPath(nextPath))}`;
}
