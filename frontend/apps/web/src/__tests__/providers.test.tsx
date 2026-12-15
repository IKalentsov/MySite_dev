import { render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { Providers } from "../app/providers";

describe("Providers", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("rerenders children without React script-tag console error", () => {
    const consoleError = vi.spyOn(console, "error").mockImplementation(() => undefined);
    const { rerender } = render(
      <Providers>
        <span>ru</span>
      </Providers>,
    );

    rerender(
      <Providers>
        <span>en</span>
      </Providers>,
    );

    const scriptWarnings = consoleError.mock.calls.filter(([message]) =>
      String(message).includes("Encountered a script tag while rendering React component"),
    );
    expect(scriptWarnings).toHaveLength(0);
  });
});
