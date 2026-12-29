import "server-only";

import { redirect } from "next/navigation";

import { ApiError } from "@mysite/api-client";

import type {
  AdminProfileResponse,
  AdminProjectListResponse,
  AdminProjectResponse,
} from "@mysite/api-client";

import { adminSessionExpiredUrl } from "../model/paths";
import {
  getAdminProfile,
  getAdminProject,
  listAdminProjects,
} from "./admin-api";

function onFailure(error: unknown, nextPath: string): never {
  if (error instanceof ApiError && error.status === 401) {
    redirect(adminSessionExpiredUrl(nextPath));
  }

  throw error;
}

export async function loadAdminProfile(
  token: string,
  nextPath: string,
): Promise<AdminProfileResponse | null> {
  try {
    return await getAdminProfile(token);
  } catch (error) {
    return onFailure(error, nextPath);
  }
}

export async function loadAdminProjects(
  token: string,
  nextPath: string,
): Promise<AdminProjectListResponse> {
  try {
    return await listAdminProjects(token);
  } catch (error) {
    return onFailure(error, nextPath);
  }
}

export async function loadAdminProject(
  token: string,
  id: string,
  nextPath: string,
): Promise<AdminProjectResponse | null> {
  try {
    return await getAdminProject(token, id);
  } catch (error) {
    return onFailure(error, nextPath);
  }
}
