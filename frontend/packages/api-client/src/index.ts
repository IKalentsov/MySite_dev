import type { components } from "./generated/openapi";
import { ApiError } from "./api-error";
import { createApiClient } from "./client";

export { ApiError } from "./api-error";
export { createApiClient } from "./client";

export type OwnerProfile = components["schemas"]["OwnerProfileResponse"];
export type Project = components["schemas"]["ProjectResponse"];
export type HomeResponse = components["schemas"]["HomeResponse"];

/** Options for continuing the projects page. */
export type GetHomeOptions = {
  /** The cursor returned by the previous page; omit it for the first page. */
  cursor?: string;
};

/** The home page content: the owner's profile, which may be absent, and the published projects. */
export async function getHome(locale: string, options: GetHomeOptions = {}): Promise<HomeResponse> {
  const { data, response, error } = await createApiClient().GET("/api/v1/home", {
    params: { query: { locale, cursor: options.cursor } },
    cache: "no-store",
  });

  if (!data) {
    throw new ApiError(response.status, error);
  }

  return data;
}
export type AdminLoginRequest = components["schemas"]["AdminLoginRequest"];
export type AdminLoginResponse = components["schemas"]["AdminLoginResponse"];
export type AdminSessionResponse = components["schemas"]["AdminSessionResponse"];
export type AdminProfileTranslation = components["schemas"]["AdminProfileTranslation"];
export type AdminProfileResponse = components["schemas"]["AdminProfileResponse"];
export type AdminProjectTranslation = components["schemas"]["AdminProjectTranslation"];
export type AdminProjectResponse = components["schemas"]["AdminProjectResponse"];
export type AdminProjectListResponse = components["schemas"]["AdminProjectListResponse"];
export type CreateAdminProjectRequest = components["schemas"]["CreateAdminProjectRequest"];
export type SaveAdminProjectRequest = components["schemas"]["SaveAdminProjectRequest"];
export type SaveAdminProfileRequest = components["schemas"]["SaveAdminProfileRequest"];
