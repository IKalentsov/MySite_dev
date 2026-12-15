import { readFileSync } from "node:fs";
import path from "node:path";

/** The isolated stack the admin spec runs against: its own database, API and Next server. */
export const adminWebBase = "http://127.0.0.1:3101";
export const adminApiBase = "http://127.0.0.1:5055";
export const adminDatabaseName = "mysite_e2e_admin";

export function repositoryRoot(): string {
  return path.resolve(__dirname, "../../../..");
}

/** The connection string of the dedicated admin e2e database, never the owner's local one. */
export function adminConnectionString(): string {
  const explicit = process.env.ADMIN_E2E_CONNECTION_STRING;

  if (explicit) {
    return explicit;
  }

  const base = process.env.ConnectionStrings__DefaultConnection ?? readLocalConnectionString();
  return withAdminDatabase(base);
}

function readLocalConnectionString(): string {
  const file = path.join(
    repositoryRoot(),
    "backend",
    "src",
    "MySite.Web",
    "appsettings.Development.json",
  );
  const configuration = JSON.parse(readFileSync(file, "utf8")) as {
    ConnectionStrings?: { DefaultConnection?: string };
  };
  const connectionString = configuration.ConnectionStrings?.DefaultConnection;

  if (!connectionString) {
    throw new Error(`No connection string for the admin e2e database: set ConnectionStrings__DefaultConnection or ${file}.`);
  }

  return connectionString;
}

function withAdminDatabase(connectionString: string): string {
  const pattern = /(^|;)\s*Database\s*=\s*[^;]*/i;

  if (!pattern.test(connectionString)) {
    throw new Error("The e2e base connection string has no Database= entry.");
  }

  return connectionString.replace(pattern, (_match, separator: string) => `${separator}Database=${adminDatabaseName}`);
}
