import { NextResponse } from "next/server";

import {
  adminLoginUrl,
  clearAdminSessionCookie,
  safeAdminNextPath,
} from "@/_pages/admin";

export async function GET(request: Request): Promise<NextResponse> {
  await clearAdminSessionCookie();

  const url = new URL(request.url);
  const next = safeAdminNextPath(url.searchParams.get("next"));

  return NextResponse.redirect(new URL(adminLoginUrl(next, "expired"), url));
}
