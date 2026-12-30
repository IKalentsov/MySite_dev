import assert from "node:assert/strict";
import test from "node:test";

import { connection } from "./database.mjs";

test("only the loopback binding reported by Docker can select a database", () => {
  const local = {
    ConnectionStrings__DefaultConnection: "Host=localhost;Port=5433;Database=MySite",
  };
  for (const binding of [undefined, local, "127.0.0.1:5433", "0.0.0.0:56789"]) {
    assert.throws(() => connection(binding, "public", "abc", "secret"), /binding/);
  }
  assert.equal(
    connection("127.0.0.1:56789", "public", "abc", "secret"),
    "Host=127.0.0.1;Port=56789;Database=mysite_public_abc;Username=postgres;Password=secret",
  );
});
