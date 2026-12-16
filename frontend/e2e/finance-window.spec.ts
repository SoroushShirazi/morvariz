// Finance forecast window persistence (Test DB).
// The from/to/clinic filter drafts apply explicitly and are committed to the
// URL, so a refresh or shared link restores the same forecast window.

import { expect, test } from './error-telemetry';
import { loginUI, reloadWithSession, seedOrg } from './helpers';


test('forecast window persists in the URL across reload', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `finurl-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/finance`);

  // The range control is a calendar popover (keyboard-operable grid), not text
  // inputs: closed <details> content is hidden from the accessibility tree.
  // Scope to the forecast form through its always-rendered <summary> (the
  // invoice ledger form has none); `has` locators are re-rooted at the form,
  // so the inner locator must stay relative (a nested `form summary` matches
  // nothing).
  const form = page.locator('form').filter({ has: page.locator('summary') });
  const summary = form.locator('summary');
  await summary.click();
  const grid = page.getByRole('grid');
  await expect(grid).toBeVisible();
  // Navigate back to March 2026 relative to the real current month (the
  // calendar opens on today's month).
  for (let i = 0; i < 36; i++) {
    const label = await grid.getAttribute('aria-label');
    if (/March 2026/.test(label ?? '')) break;
    await page.getByRole('button', { name: 'Previous month' }).click();
  }
  await expect(grid).toHaveAccessibleName(/March 2026/);
  await grid.getByRole('button', { name: '1', exact: true }).click();
  await grid.getByRole('button', { name: '31', exact: true }).click();
  // Collapse the popover first: on narrow screens the open calendar overlays
  // the Apply button and intercepts the click.
  await summary.click();
  await form.getByRole('button', { name: 'Apply' }).click();
  await expect(page).toHaveURL(/from=2026-03-01/);
  await expect(page).toHaveURL(/to=2026-03-31/);

  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  await expect(page).toHaveURL(/from=2026-03-01/);
  await expect(page).toHaveURL(/to=2026-03-31/);
  await expect(page.locator('form summary', { hasText: /March 1, 2026/ })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});
