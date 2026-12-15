"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";

import {
  adminLoginUrl,
  clearAdminSessionCookie,
  createAdminProjectApi,
  deleteAdminProjectApi,
  loginAdmin,
  logoutAdmin,
  readAdminSessionToken,
  profileFormSchema,
  projectFormSchema,
  safeAdminNextPath,
  saveAdminProfileApi,
  setAdminSessionCookie,
  toFieldErrors,
  updateAdminProjectApi,
  type ActionResult,
  type AdminProfileResponse,
  type AdminProfileValues,
  type AdminProjectResponse,
  type AdminProjectValues,
  type SaveOutcome,
} from "@/_pages/admin";

export async function loginAction(values: { password: string; next: string }): Promise<{ error?: string }> {
  const result = await loginAdmin(values.password);

  if (!result.ok) {
    if (result.reason === "invalid") {
      return { error: "Неверный пароль." };
    }

    if (result.reason === "rate-limited") {
      return { error: "Слишком много попыток входа. Попробуйте ещё раз через минуту." };
    }

    return { error: "Не удалось войти. Попробуйте ещё раз позже." };
  }

  await setAdminSessionCookie(result.token, result.expiresAtUtc);
  redirect(safeAdminNextPath(values.next));
}

export async function logoutAction(): Promise<void> {
  const token = await readAdminSessionToken();

  if (token && !(await logoutAdmin(token))) {
    // Never report a successful sign-out while the server session is still valid.
    redirect("/admin?logout=failed");
  }

  await clearAdminSessionCookie();
  redirect(adminLoginUrl("/admin", "logged-out"));
}

async function requireActionToken(nextPath: string): Promise<string> {
  const token = await readAdminSessionToken();

  if (!token) {
    redirect(adminLoginUrl(nextPath, "expired"));
  }

  return token;
}

async function expireSession(nextPath: string): Promise<never> {
  await clearAdminSessionCookie();
  redirect(adminLoginUrl(nextPath, "expired"));
}

function toFailure<T>(outcome: Extract<SaveOutcome<T>, { ok: false }>): ActionResult<T> {
  return {
    ok: false,
    fieldErrors: outcome.fieldErrors ?? {},
    formError: outcome.formError,
  };
}

export async function saveProfileAction(
  values: AdminProfileValues,
): Promise<ActionResult<AdminProfileResponse>> {
  const token = await requireActionToken("/admin/profile");
  const parsed = profileFormSchema.safeParse(values);

  if (!parsed.success) {
    return { ok: false, fieldErrors: toFieldErrors(parsed.error) };
  }

  const outcome = await saveAdminProfileApi(token, parsed.data);

  if (outcome.ok) {
    revalidatePath("/admin");
    revalidatePath("/admin/profile");
    return { ok: true, value: outcome.value };
  }

  if (outcome.unauthorized) {
    return expireSession("/admin/profile");
  }

  return toFailure(outcome);
}

export async function createProjectAction(
  values: AdminProjectValues,
): Promise<ActionResult<AdminProjectResponse>> {
  const token = await requireActionToken("/admin/projects/new");
  const parsed = projectFormSchema.safeParse(values);

  if (!parsed.success) {
    return { ok: false, fieldErrors: toFieldErrors(parsed.error) };
  }

  const outcome = await createAdminProjectApi(token, parsed.data);

  if (outcome.ok) {
    revalidatePath("/admin");
    return { ok: true, value: outcome.value };
  }

  if (outcome.unauthorized) {
    return expireSession("/admin/projects/new");
  }

  return toFailure(outcome);
}

export async function updateProjectAction(
  id: string,
  values: AdminProjectValues,
): Promise<ActionResult<AdminProjectResponse>> {
  const nextPath = `/admin/projects/${id}`;
  const token = await requireActionToken(nextPath);
  const parsed = projectFormSchema.safeParse(values);

  if (!parsed.success) {
    return { ok: false, fieldErrors: toFieldErrors(parsed.error) };
  }

  const outcome = await updateAdminProjectApi(token, id, parsed.data);

  if (outcome.ok) {
    revalidatePath("/admin");
    revalidatePath(nextPath);
    return { ok: true, value: outcome.value };
  }

  if (outcome.unauthorized) {
    return expireSession(nextPath);
  }

  return toFailure(outcome);
}

export async function deleteProjectAction(id: string): Promise<{ error?: string }> {
  const token = await requireActionToken("/admin");
  const outcome = await deleteAdminProjectApi(token, id);

  if (outcome.ok) {
    revalidatePath("/admin");
    redirect("/admin");
  }

  if (outcome.unauthorized) {
    return expireSession("/admin");
  }

  return { error: outcome.formError ?? "Не удалось удалить проект. Попробуйте ещё раз." };
}