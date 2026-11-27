// Login visual coverage (unauthenticated, no mocks, no seeding):
// fa/en desktop 1600x900 stage illustration, fa mobile 390x844 readability, and
// a reduced-motion stillness check (two frames 1.5s apart must be identical:
// the SVG stage is deterministic, so any drift is a real regression).

import { expect, test } from './error-telemetry';

const STAGE = '[data-testid="login-stage-illustration"]:visible';
const CANVAS = STAGE;
const FALLBACK = STAGE;

test('login stage renders with zero pageerrors in Persian on desktop 1600x900', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewportSize({ width: 1600, height: 900 });
  await page.goto('/login');
  await expect(page.locator(STAGE).first()).toBeVisible({ timeout: 20000 });
  await page.screenshot({ path: 'screenshots/login-visual-fa-desktop.png' });
  expect(errors, 'zero pageerrors on fa desktop login').toEqual([]);
});

test('login stage renders with zero pageerrors in English on desktop 1600x900', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewportSize({ width: 1600, height: 900 });
  await page.goto('/login');
  await expect(page.locator(STAGE).first()).toBeVisible({ timeout: 20000 });
  await page.screenshot({ path: 'screenshots/login-visual-en-desktop.png' });
  expect(errors, 'zero pageerrors on en desktop login').toEqual([]);
});

test('login form stays readable in Persian on mobile 390x844', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/login');
  await expect(page.locator(STAGE).first()).toBeVisible({ timeout: 20000 });
  await expect(page.locator('form input[autocomplete="username"]').first()).toBeVisible();
  await page.screenshot({ path: 'screenshots/login-visual-fa-mobile.png' });
  expect(errors, 'zero pageerrors on fa mobile login').toEqual([]);
});

test('login stage is still under reduced motion', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  await page.emulateMedia({ reducedMotion: 'reduce' });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewportSize({ width: 1600, height: 900 });
  await page.goto('/login');
  await expect(page.locator(STAGE).first()).toBeVisible({ timeout: 20000 });
  if (await page.locator(CANVAS).first().isVisible()) {
    const first = await page.screenshot({ path: 'screenshots/login-visual-reduced-motion-a.png' });
    await page.waitForTimeout(1500);
    const second = await page.screenshot({ path: 'screenshots/login-visual-reduced-motion-b.png' });
    expect(first.equals(second), 'reduced-motion freezes the login stage animation').toBe(true);
  } else {
    await expect(page.locator(FALLBACK).first()).toBeVisible();
    await page.screenshot({ path: 'screenshots/login-visual-reduced-motion-fallback.png' });
  }
  expect(errors, 'zero pageerrors on reduced-motion login').toEqual([]);
});
