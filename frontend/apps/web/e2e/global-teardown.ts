import { rmSync } from "node:fs";

import { adminCredentialsPath } from "./admin-credentials";

export default function globalTeardown(): void {
  rmSync(adminCredentialsPath(), { force: true });
}
