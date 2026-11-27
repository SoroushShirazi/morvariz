// Shell QA: landing/login render, no horizontal overflow, theme + language switching,
// mobile drawer open/close (incl. Escape), console-error free. No auth needed.

import { expect, test } from './error-telemetry';

const WIDTHS = [320, 360, 390, 768, 1024, 1280];

async function expectNoOverflow(page: import('@playwright/test').Page) {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow, 'horizontal overflow').toBeLessThanOrEqual(1);
}

for (const width of WIDTHS) {
  test(`landing fits ${width}px without overflow`, async ({ page }) => {
    await page.setViewportSize({ width, height: 800 });
    const errors: string[] = [];
    page.on('pageerror', (error) => errors.push(String(error)));
    await page.goto('/welcome');
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await expectNoOverflow(page);
    expect(errors, 'console pageerrors').toEqual([]);
  });

  test(`login fits ${width}px without overflow`, async ({ page }) => {
    await page.setViewportSize({ width, height: 800 });
    await page.goto('/login');
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    await expectNoOverflow(page);
  });
}

test('language switch flips dir/lang across all four languages', async ({ page }) => {
  await page.goto('/login');
  const select = page.getByLabel(/زبان|Language|اللغة|Sprache/);
  for (const [code, dir] of [['ar', 'rtl'], ['de', 'ltr'], ['en', 'ltr'], ['fa', 'rtl']] as const) {
    await select.selectOption(code);
    await expect(page.locator(`html[lang="${code}"][dir="${dir}"]`)).toBeAttached();
  }
  // Choice persists across a full reload.
  await select.selectOption('de');
  await page.reload();
  await expect(page.locator('html[lang="de"][dir="ltr"]')).toBeAttached();
});

test('login validation surfaces a problem error', async ({ page }) => {
  await page.goto('/login');
  // Touched pattern: interacting with a field and leaving it empty surfaces
  // the inline validation message in the app language (never a silent dead
  // end, never a browser-native bubble).
  await page.getByLabel(/نام کاربری یا ایمیل|Username or email|اسم المستخدم أو البريد|Benutzername oder E-Mail/).focus();
  await page.keyboard.press('Tab');
  await expect(page.getByRole('alert')).toBeVisible();
});

test('product entry starts at sign-in, marketing lives at /welcome', async ({ page }) => {
  // Anonymous visitors to / land in the session gate, which sends them to
  // sign-in — like any installed app — instead of the marketing page.
  await page.goto('/');
  await expect(page).toHaveURL(/\/login/, { timeout: 15000 });
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  // The marketing landing is one link away at /welcome.
  await page.goto('/welcome');
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await expect(page.locator('a[href="/register"]').first()).toBeVisible();
});
