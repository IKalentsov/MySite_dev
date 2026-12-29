import "server-only";

import {
  ApiError,
  createApiClient,
  type AdminProfileResponse,
  type AdminProjectListResponse,
  type AdminProjectResponse,
  type CreateAdminProjectRequest,
  type SaveAdminProfileRequest,
  type SaveAdminProjectRequest,
} from "@mysite/api-client";

import type {
  AdminProfileValues,
  AdminProjectValues,
  FieldErrors,
  SaveOutcome,
} from "../model/types";
import { localizeServerErrors } from "../model/validation";

export type AdminLoginOutcome =
  | { ok: true; token: string; expiresAtUtc: string }
  | { ok: false; reason: "invalid" | "rate-limited" | "unavailable" };

function bearer(token: string): Record<string, string> {
  return { Authorization: `Bearer ${token}` };
}

function readValidationErrors(error: unknown): FieldErrors | undefined {
  if (typeof error !== "object" || error === null) {
    return undefined;
  }

  const candidate = error as { errors?: unknown };

  if (typeof candidate.errors !== "object" || candidate.errors === null) {
    return undefined;
  }

  const result: FieldErrors = {};

  for (const [key, value] of Object.entries(candidate.errors as Record<string, unknown>)) {
    if (Array.isArray(value) && value.every((item): item is string => typeof item === "string")) {
      result[key] = value;
    }
  }

  return result;
}

const unavailableProject = "Не удалось сохранить проект. Попробуйте ещё раз.";
const unavailableNetwork = "Не удалось связаться с сервером. Попробуйте ещё раз.";

export async function loginAdmin(password: string): Promise<AdminLoginOutcome> {
  try {
    const { data, response } = await createApiClient().POST("/api/v1/admin/session", {
      body: { password },
      cache: "no-store",
    });

    if (data) {
      return { ok: true, token: data.token, expiresAtUtc: data.expiresAtUtc };
    }

    if (response.status === 429) {
      return { ok: false, reason: "rate-limited" };
    }

    if (response.status === 401) {
      return { ok: false, reason: "invalid" };
    }

    return { ok: false, reason: "unavailable" };
  } catch {
    return { ok: false, reason: "unavailable" };
  }
}

export async function logoutAdmin(token: string): Promise<boolean> {
  try {
    const { response } = await createApiClient().DELETE("/api/v1/admin/session", {
      headers: bearer(token),
      cache: "no-store",
    });

    // 401 means the session is already not valid on the server, so signing out is complete.
    return response.status === 204 || response.status === 401;
  } catch {
    return false;
  }
}

export async function validateAdminSession(token: string): Promise<boolean> {
  const { response } = await createApiClient().GET("/api/v1/admin/session", {
    headers: bearer(token),
    cache: "no-store",
  });

  if (response.status === 401) {
    return false;
  }

  if (!response.ok) {
    throw new Error(`The admin session check answered ${String(response.status)}.`);
  }

  return true;
}

export async function getAdminProfile(token: string): Promise<AdminProfileResponse | null> {
  const { data, error, response } = await createApiClient().GET("/api/v1/admin/profile", {
    headers: bearer(token),
    cache: "no-store",
  });

  if (response.status === 404) {
    return null;
  }

  if (!data) {
    throw new ApiError(response.status, error);
  }

  return data;
}

export async function listAdminProjects(token: string): Promise<AdminProjectListResponse> {
  const { data, error, response } = await createApiClient().GET("/api/v1/admin/projects", {
    headers: bearer(token),
    cache: "no-store",
  });

  if (!data) {
    throw new ApiError(response.status, error);
  }

  return data;
}

export async function getAdminProject(
  token: string,
  id: string,
): Promise<AdminProjectResponse | null> {
  const { data, error, response } = await createApiClient().GET("/api/v1/admin/projects/{id}", {
    params: { path: { id } },
    headers: bearer(token),
    cache: "no-store",
  });

  if (response.status === 404) {
    return null;
  }

  if (!data) {
    throw new ApiError(response.status, error);
  }

  return data;
}

function projectTranslations(values: AdminProjectValues): Record<string, { title: string; summary: string }> {
  return {
    ru: { title: values.ru.title, summary: values.ru.summary },
    ...(values.en ? { en: { title: values.en.title, summary: values.en.summary } } : {}),
  };
}

export async function saveAdminProfileApi(
  token: string,
  values: AdminProfileValues,
): Promise<SaveOutcome<AdminProfileResponse>> {
  const body: SaveAdminProfileRequest = {
    translations: {
      ru: { headline: values.ru.headline, about: values.ru.about },
      ...(values.en ? { en: { headline: values.en.headline, about: values.en.about } } : {}),
    },
  };

  try {
    const { data, error, response } = await createApiClient().PUT("/api/v1/admin/profile", {
      body,
      headers: bearer(token),
      cache: "no-store",
    });

    if (data) {
      return { ok: true, value: data };
    }

    if (response.status === 401) {
      return { ok: false, unauthorized: true };
    }

    if (response.status === 400) {
      return { ok: false, fieldErrors: localizeServerErrors(readValidationErrors(error)) };
    }

    return { ok: false, fieldErrors: {}, formError: "Не удалось сохранить профиль. Попробуйте ещё раз." };
  } catch {
    return { ok: false, fieldErrors: {}, formError: unavailableNetwork };
  }
}

export async function createAdminProjectApi(
  token: string,
  values: AdminProjectValues,
): Promise<SaveOutcome<AdminProjectResponse>> {
  const body: CreateAdminProjectRequest = {
    link: values.link.trim(),
    year: Number(values.year.trim()),
    sortOrder: Number(values.sortOrder.trim()),
    stack: values.stack.map((item) => item.trim()),
    translations: projectTranslations(values),
  };

  try {
    const { data, error, response } = await createApiClient().POST("/api/v1/admin/projects", {
      body,
      headers: bearer(token),
      cache: "no-store",
    });

    if (data) {
      return { ok: true, value: data };
    }

    if (response.status === 401) {
      return { ok: false, unauthorized: true };
    }

    if (response.status === 400 || response.status === 409) {
      let fieldErrors = localizeServerErrors(readValidationErrors(error));

      if (response.status === 409) {
        fieldErrors = { ...fieldErrors, link: ["Эта ссылка уже используется другим проектом."] };
      }

      return { ok: false, fieldErrors };
    }

    return { ok: false, fieldErrors: {}, formError: unavailableProject };
  } catch {
    return { ok: false, fieldErrors: {}, formError: unavailableNetwork };
  }
}

export async function updateAdminProjectApi(
  token: string,
  id: string,
  values: AdminProjectValues,
): Promise<SaveOutcome<AdminProjectResponse>> {
  const body: SaveAdminProjectRequest = {
    link: values.link.trim(),
    year: Number(values.year.trim()),
    sortOrder: Number(values.sortOrder.trim()),
    isPublished: values.isPublished,
    stack: values.stack.map((item) => item.trim()),
    translations: projectTranslations(values),
  };

  try {
    const { data, error, response } = await createApiClient().PUT("/api/v1/admin/projects/{id}", {
      params: { path: { id } },
      body,
      headers: bearer(token),
      cache: "no-store",
    });

    if (data) {
      return { ok: true, value: data };
    }

    if (response.status === 401) {
      return { ok: false, unauthorized: true };
    }

    if (response.status === 404) {
      return { ok: false, fieldErrors: {}, formError: "Проект не найден. Возможно, он уже удалён." };
    }

    if (response.status === 400 || response.status === 409) {
      let fieldErrors = localizeServerErrors(readValidationErrors(error));

      if (response.status === 409) {
        fieldErrors = { ...fieldErrors, link: ["Эта ссылка уже используется другим проектом."] };
      }

      return { ok: false, fieldErrors };
    }

    return { ok: false, fieldErrors: {}, formError: unavailableProject };
  } catch {
    return { ok: false, fieldErrors: {}, formError: unavailableNetwork };
  }
}

export async function deleteAdminProjectApi(
  token: string,
  id: string,
): Promise<SaveOutcome<undefined>> {
  try {
    const { response } = await createApiClient().DELETE("/api/v1/admin/projects/{id}", {
      params: { path: { id } },
      headers: bearer(token),
      cache: "no-store",
    });

    if (response.status === 204) {
      return { ok: true, value: undefined };
    }

    if (response.status === 401) {
      return { ok: false, unauthorized: true };
    }

    if (response.status === 404) {
      return { ok: false, fieldErrors: {}, formError: "Проект не найден. Возможно, он уже удалён." };
    }

    return { ok: false, fieldErrors: {}, formError: "Не удалось удалить проект. Попробуйте ещё раз." };
  } catch {
    return { ok: false, fieldErrors: {}, formError: unavailableNetwork };
  }
}
