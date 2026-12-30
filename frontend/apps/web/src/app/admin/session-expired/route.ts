import { redirect } from "next/navigation";

import {
  adminLoginUrl,
  clearAdminSessionCookie,
  safeAdminNextPath,
} from "@/_pages/admin";

export async function GET(request: Request): Promise<never> {
  await clearAdminSessionCookie();

  const url = new URL(request.url);
  const next = safeAdminNextPath(url.searchParams.get("next"));

  // Keep the browser origin when the container listens on a different host or port.
  redirect(adminLoginUrl(next, "expired"));
}
