// TEMPORARY Phase 63 Persian gate (deleted after run): fa + teal + compact.
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';
import path from 'node:path';

const SHOT = path.resolve(import.meta.dirname, '..', '..', 'docs', 'execution', 'ux-after');

test('phase63 Persian gate', async ({ page, request }) => {
  test.setTimeout(240000);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `g63fa-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  // On narrow viewports the shell controls live in the drawer; reopen it
  // after every selection (selecting closes it by design).
  const narrow = (page.viewportSize()?.width ?? 1280) < 768;
  async function openControls() {
    if (!narrow) return;
    await page.getByRole('button', { name: /More|بیشتر/ }).click();
    await expect(page.getByRole('dialog')).toBeVisible({ timeout: 15000 });
  }
  await openControls();
  // Switch to Persian through the real globe popover.
  await page.getByRole('button', { name: /Language/ }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await expect(page.locator('html[lang="fa"][dir="rtl"]')).toBeAttached({ timeout: 15000 });
  // Teal accent + compact density through the real popovers.
  await openControls();
  await page.getByRole('button', { name: /ظاهر/ }).click();
  await page.getByRole('radio', { name: /فیروزه‌ای/ }).click();
  await openControls();
  await page.getByRole('button', { name: /اندازه قلم/ }).click();
  await page.getByRole('tab', { name: /فشرده/ }).click();
  await expect(page.locator('html[data-accent="teal"][data-density="compact"]')).toBeAttached();
  await page.waitForTimeout(800);
  await page.screenshot({ path: path.join(SHOT, '63-after-fa-teal-compact-1280.png'), fullPage: false });
  await page.goto(`/org/${seed.orgId}/cases`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await page.waitForTimeout(800);
  await page.screenshot({ path: path.join(SHOT, '63-after-fa-teal-cases-1280.png'), fullPage: false });
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow, 'no horizontal overflow in fa compact').toBeLessThanOrEqual(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
