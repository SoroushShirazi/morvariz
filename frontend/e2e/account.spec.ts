// Account self-service through the real UI + API (Test DB): the signed-in
// member sees their identity and roles, a wrong current password is rejected
// with a localized error, and a correct change takes effect — the next login
// succeeds with the new password and fails with the old one. No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('account shows my identity and changes the password', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `acct-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/account`);
  await expect(page.getByRole('heading', { name: 'Account', level: 1 })).toBeVisible({ timeout: 15000 });
  // Scope to main: on mobile the desktop sidebar (incl. its identity footer)
  // stays mounted but hidden, and its role label would match first page-wide.
  const main = page.locator('main');
  await expect(main.getByText(seed.email).first()).toBeVisible();
  await expect(main.getByText('Administrator').first()).toBeVisible();

  const form = page.locator('form', { has: page.getByLabel('Current password', { exact: true }) });
  // Wrong current password: localized error, nothing changes.
  await form.getByLabel('Current password', { exact: true }).fill('WrongPass1!');
  await form.getByLabel('New password', { exact: true }).fill('NewStr0ngPass2!');
  await form.getByLabel('Confirm new password', { exact: true }).fill('NewStr0ngPass2!');
  await form.getByRole('button', { name: 'Change password' }).click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });

  // Correct change: explicit success confirmation.
  await form.getByLabel('Current password', { exact: true }).fill(seed.password);
  await form.getByRole('button', { name: 'Change password' }).click();
  await expect(page.getByText('Password changed. Please sign in again.')).toBeVisible({ timeout: 15000 });

  // The new password works for the next login; the old one is dead.
  const good = await request.post(`${API}/auth/login`, {
    data: { userOrEmail: seed.email, password: 'NewStr0ngPass2!', organizationId: seed.orgId },
  });
  expect(good.status()).toBe(200);
  const bad = await request.post(`${API}/auth/login`, {
    data: { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId },
  });
  expect(bad.status()).toBe(401);
  expect(errors, 'console pageerrors').toEqual([]);
});
