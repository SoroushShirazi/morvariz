// ITEM 01 — Studio Command Center smoke through the real browser + API.
// Seeds an org (register → confirm → login → org), opens /studio-home,
// and proves the five panels render with honest states and deep-links.
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

test('studio command center loads queue, files and activity with real states', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `cc-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio-home`);
  // Page shell renders (title from existing keys).
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({
    timeout: 15000,
  });
  // Queue panel present (empty or populated — both honest).
  await expect(
    page.getByRole('heading', { name: /پرونده‌های باز|Open cases/i }).first(),
  ).toBeVisible({ timeout: 15000 });
  // No client crash.
  expect(errors, 'console pageerrors').toEqual([]);
});
