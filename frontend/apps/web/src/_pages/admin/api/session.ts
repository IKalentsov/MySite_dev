import { cookies, headers } from "next/headers";
import { redirect } from "next/navigation";

import { adminLoginUrl, adminSessionExpiredUrl } from "../model/paths";
import { validateAdminSession } from "./admin-api";

export const ADMIN_SESSION_COOKIE = "admin_session";

function isLocalHost(host: string | null): boolean {
  if (!host) {
    return true;
  }

  const lower = host.toLowerCase();
  return (
    lower === "localhost" ||
    lower.startsWith("localhost:") ||
    lower.startsWith("127.0.0.1") ||
    lower.startsWith("[::1]")
  );
}

async function useSecureCookie(): Promise<boolean> {
  const requestHeaders = await headers();
  const forwardedProto = requestHeaders.get("x-forwarded-proto")?.split(",")[0]?.trim().toLowerCase();

  if (forwardedProto === "https") {
    return true;
  }

  if (forwardedProto === "http") {
    return false;
  }

  const host = requestHeaders.get("x-forwarded-host") ?? requestHeaders.get("host");
  return process.env.NODE_ENV === "production" && !isLocalHost(host);
}

export async function readAdminSessionToken(): Promise<string | null> {
  const store = await cookies();
  return store.get(ADMIN_SESSION_COOKIE)?.value ?? null;
}

export async function setAdminSessionCookie(token: string, expiresAtUtc: string): Promise<void> {
  const store = await cookies();

  store.set({
    name: ADMIN_SESSION_COOKIE,
    value: token,
    httpOnly: true,
    sameSite: "lax",
    secure: await useSecureCookie(),
    path: "/admin",
    expires: new Date(expiresAtUtc),
  });
}

export async function clearAdminSessionCookie(): Promise<void> {
  const store = await cookies();

  store.set({
    name: ADMIN_SESSION_COOKIE,
    value: "",
    httpOnly: true,
    sameSite: "lax",
    secure: await useSecureCookie(),
    path: "/admin",
    maxAge: 0,
  });
}

/** The only way a protected admin page reaches its data: a valid owner session is required. */
export async function requireAdminSession(nextPath: string): Promise<string> {
  const token = await readAdminSessionToken();

  if (!token) {
    redirect(adminLoginUrl(nextPath));
  }

  if (!(await validateAdminSession(token))) {
    redirect(adminSessionExpiredUrl(nextPath));
  }

  return token;
}
