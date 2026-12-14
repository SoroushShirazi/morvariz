// Phase 12 resilience E2E: controlled network fault injection over the real
// stack. The overview call is stalled beyond the 30s client budget; the UI
// must fail fast with the localized timeout message (never an infinite
// skeleton), then recover through the ErrorBox retry once the fault lifts.
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

test('hung API surfaces a timeout with safe retry', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `resil-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(/\/org\//, { timeout: 20000 });
  await page.route('**/api/v1/me/overview', async (route) => {
    await new Promise((r) => setTimeout(r, 35_000));
    await route.continue();
  });
  await page.goto(`/org/${seed.orgId}/account`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: 'Identity Center' }) });
  await expect(section.getByText('The request timed out. Try again.')).toBeVisible({ timeout: 60_000 });
  // Recovery: lift the fault, retry through the real retry control.
  await page.unrouteAll({ behavior: 'wait' });
  await section.getByRole('button', { name: 'Retry' }).click();
  await expect(section.getByText(seed.email, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
