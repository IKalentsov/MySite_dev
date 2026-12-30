import { expect, test, type Locator, type Page } from "@playwright/test";

// The admin project serves all three routes on the same origin, including localStorage.
test.beforeEach(({ page }) => {
  page.on("console", (message) => {
    if (["error", "warning"].includes(message.type())) {
      expect
        .soft(message.text())
        .not.toMatch(/hydrat|server rendered HTML|Minified React error #418/i);
    }
  });
  page.on("pageerror", (error) =>
    expect.soft(error.message).not.toMatch(/hydrat|Minified React error #418/i),
  );
});

async function checkHeader(page: Page, select: Locator) {
  await expect(select).toBeVisible();
  await expect(page.getByRole("navigation")).toBeVisible();
  const layout = await page.locator("header").evaluate((header) => {
    const nav = header.querySelector("nav")!.getBoundingClientRect();
    const label = header.querySelector("label")!.getBoundingClientRect();
    return {
      fits:
        header.scrollWidth <= header.clientWidth &&
        header.getBoundingClientRect().right <= innerWidth,
      separated: nav.right <= label.left || nav.bottom <= label.top,
    };
  });
  expect(layout).toEqual({ fits: true, separated: true });
}

async function checkPalette(select: Locator, palette: "light" | "dark") {
  await expect(select).toHaveCSS("color-scheme", palette);
  const [ink, paper] = await select.evaluate((element) => {
    const style = getComputedStyle(element);
    const canvas = document.createElement("canvas").getContext("2d")!;
    function luminance(color: string) {
      // Rasterize the OKLCH tokens to sRGB before measuring WCAG contrast.
      canvas.fillStyle = color;
      canvas.fillRect(0, 0, 1, 1);
      const pixels = canvas.getImageData(0, 0, 1, 1).data;
      function linear(channel: number) {
        const c = channel / 255;
        return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
      }
      return (
        0.2126 * linear(pixels[0]!) + 0.7152 * linear(pixels[1]!) + 0.0722 * linear(pixels[2]!)
      );
    }
    return [luminance(style.color), luminance(style.backgroundColor)] as const;
  });
  expect(paper > ink).toBe(palette === "light");
  expect((Math.max(ink, paper) + 0.05) / (Math.min(ink, paper) + 0.05)).toBeGreaterThanOrEqual(4.5);
}

for (const initial of ["dark", "light"] as const) {
  test(`system starts ${initial}, manual override persists and System resumes tracking`, async ({
    page,
    browser,
  }) => {
    const opposite = initial === "dark" ? "light" : "dark";
    await page.emulateMedia({ colorScheme: initial });
    await page.goto("/ru");
    const select = page.getByRole("combobox", { name: "Тема" });
    await expect(select).toHaveValue("system");
    await checkPalette(select, initial);
    await page.emulateMedia({ colorScheme: opposite });
    await checkPalette(select, opposite);
    await expect(select).toHaveValue("system");

    await select.selectOption(opposite);
    await page.emulateMedia({ colorScheme: initial });
    await checkPalette(select, opposite);
    await page.reload();
    await expect(select).toHaveValue(opposite);
    await checkPalette(select, opposite);

    const fresh = await browser.newPage({ colorScheme: initial });
    try {
      await fresh.goto(page.url());
      const independent = fresh.getByRole("combobox", { name: "Тема" });
      await expect(independent).toHaveValue("system");
      await checkPalette(independent, initial);
    } finally {
      await fresh.close();
    }

    await select.selectOption("system");
    await checkPalette(select, initial);
    await page.reload();
    await expect(select).toHaveValue("system");
    await page.emulateMedia({ colorScheme: opposite });
    await checkPalette(select, opposite);
  });
}

for (const width of [320, 360]) {
  test(`theme travels between locales and the signed-in header at ${width}px`, async ({ page }) => {
    await page.setViewportSize({ width, height: 800 });
    await page.goto("/ru");
    const select = page.getByRole("combobox", { name: "Тема" });
    await checkHeader(page, select);
    const english = page.getByRole("link", { name: "English" });
    await english.press("Tab");
    await expect(select).toBeFocused();
    await expect(select).toHaveCSS("outline-width", "2px");
    await select.press("End");
    await expect(select).toHaveValue("dark");
    await english.click();
    const translated = page.getByRole("combobox", { name: "Theme" });
    await checkHeader(page, translated);
    await expect(translated).toHaveValue("dark");

    await page.goto("/admin");
    await page.getByLabel("Пароль").fill(process.env.E2E_PASSWORD ?? "");
    await page.getByRole("button", { name: "Войти" }).click();
    await checkHeader(page, select);
    await expect(select).toHaveValue("dark");
    await select.selectOption("light");
    await page.getByRole("link", { name: "Профиль" }).click();
    await expect(page).toHaveURL(/\/admin\/profile$/);
    await expect(select).toHaveValue("light");
    await page.getByRole("button", { name: "Выйти" }).click();
    await expect(page).toHaveURL(/\/admin\/login/);
    await page.goto("/ru");
    await expect(select).toHaveValue("light");
    await checkPalette(select, "light");
  });
}
