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

async function checkHeader(page: Page, toggle: Locator) {
  await expect(toggle).toBeVisible();
  await expect(page.getByRole("navigation")).toBeVisible();
  const layout = await page.locator("header").evaluate((header) => {
    const nav = header.querySelector("nav")!.getBoundingClientRect();
    const button = header.querySelector("button")!.getBoundingClientRect();
    return {
      fits:
        header.scrollWidth <= header.clientWidth &&
        header.getBoundingClientRect().right <= innerWidth,
      separated: nav.right <= button.left || nav.bottom <= button.top,
    };
  });
  expect(layout).toEqual({ fits: true, separated: true });
}

async function checkPalette(toggle: Locator, palette: "light" | "dark") {
  await expect(toggle).toHaveCSS("color-scheme", palette);
  const [ink, paper] = await toggle.evaluate((element) => {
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
    // The hover background can be translucent. Composite it over the page before the icon.
    canvas.fillStyle = getComputedStyle(document.body).backgroundColor;
    canvas.fillRect(0, 0, 1, 1);
    const background = luminance(style.backgroundColor);
    return [luminance(style.color), background] as const;
  });
  expect(paper > ink).toBe(palette === "light");
  expect((Math.max(ink, paper) + 0.05) / (Math.min(ink, paper) + 0.05)).toBeGreaterThanOrEqual(4.5);
}

for (const initial of ["dark", "light"] as const) {
  test(`follows system ${initial} until the first click, then remembers the choice`, async ({
    page,
    browser,
  }) => {
    const opposite = initial === "dark" ? "light" : "dark";
    await page.emulateMedia({ colorScheme: initial });
    await page.goto("/ru");
    const toggle = page.getByRole("button", { name: /Включить .* тему/ });
    await checkPalette(toggle, initial);
    await page.emulateMedia({ colorScheme: opposite });
    await checkPalette(toggle, opposite);
    await toggle.click();
    await checkPalette(toggle, initial);
    await page.emulateMedia({ colorScheme: initial });
    await page.emulateMedia({ colorScheme: opposite });
    await checkPalette(toggle, initial);
    await page.reload();
    await checkPalette(toggle, initial);

    const fresh = await browser.newPage({ colorScheme: opposite });
    try {
      await fresh.goto(page.url());
      await checkPalette(fresh.getByRole("button", { name: /Включить .* тему/ }), opposite);
    } finally {
      await fresh.close();
    }

    await toggle.click();
    await checkPalette(toggle, opposite);
  });
}

for (const width of [320, 360]) {
  test(`theme travels between locales and the signed-in header at ${width}px`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: "light" });
    await page.setViewportSize({ width, height: 800 });
    await page.goto("/ru");
    const toggle = page.getByRole("button", { name: /Включить .* тему/ });
    await checkHeader(page, toggle);
    const english = page.getByRole("link", { name: "English" });
    await english.press("Tab");
    await expect(toggle).toBeFocused();
    await expect(toggle).not.toHaveCSS("box-shadow", "none");
    await toggle.press("Enter");
    await expect(toggle).toHaveAccessibleName("Включить светлую тему");
    await english.click();
    const translated = page.getByRole("button", { name: "Switch to light mode" });
    await checkHeader(page, translated);
    await checkPalette(translated, "dark");

    await page.goto("/admin");
    await page.getByLabel("Пароль").fill(process.env.E2E_PASSWORD ?? "");
    await page.getByRole("button", { name: "Войти" }).click();
    await checkHeader(page, toggle);
    await expect(toggle).toHaveAccessibleName("Включить светлую тему");
    await toggle.press("Space");
    await page.getByRole("link", { name: "Профиль" }).click();
    await expect(page).toHaveURL(/\/admin\/profile$/);
    await expect(toggle).toHaveAccessibleName("Включить тёмную тему");
    await page.getByRole("button", { name: "Выйти" }).click();
    await expect(page).toHaveURL(/\/admin\/login/);
    await page.goto("/ru");
    await expect(toggle).toHaveAccessibleName("Включить тёмную тему");
    await checkPalette(toggle, "light");
  });
}
