import os from "node:os";
import path from "node:path";

/** Where global setup leaves the ephemeral owner password for the admin spec. Never in the repo. */
export function adminCredentialsPath(): string {
  return path.join(os.tmpdir(), "mysite-e2e-admin-credentials.json");
}
