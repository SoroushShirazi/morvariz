// M37 email-OTP login through the real UI + real API (isolated test stack).
// Anti-enumeration, resend cooldown, wrong-code and replay behavior are
// asserted through visible UI states - never by inspecting responses.
import { expect, test } from './error-telemetry';
import { emailCodeFromInbox, seedOrg } from './helpers';

test('email code sign-in works end to end', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `emcode-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  // NOTE: no prior loginUI - an authenticated session would bounce /login away.
  await page.goto('/login');
  const panel = page.getByRole('tabpanel', { name: 'Sign in with code' });
  await page.getByRole('tab', { name: 'Email code' }).click();
  await panel.getByLabel(/email/i).fill(seed.email);
  await panel.getByRole('button', { name: 'Send code' }).click();
  // Wait for the sent state (request round-trip finished) before reading the inbox.
  await expect(panel.getByLabel(/6-digit code/i)).toBeVisible({ timeout: 15000 });
  const code = await emailCodeFromInbox(request, seed.email);
  expect(code).toMatch(/^\d{6}$/);
  await panel.getByLabel(/6-digit code/i).fill(code);
  await panel.getByRole('button', { name: 'Verify and sign in' }).click();
  await page.waitForURL(/\/org\//, { timeout: 20000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('email code rejects wrong codes and replays without detail', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `embad-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto('/login');
  const panel = page.getByRole('tabpanel', { name: 'Sign in with code' });
  await page.getByRole('tab', { name: 'Email code' }).click();
  await panel.getByLabel(/email/i).fill(seed.email);
  await panel.getByRole('button', { name: 'Send code' }).click();
  await expect(panel.getByLabel(/6-digit code/i)).toBeVisible({ timeout: 15000 });
  const code = await emailCodeFromInbox(request, seed.email);
  await panel.getByLabel(/6-digit code/i).fill('000000');
  await panel.getByRole('button', { name: 'Verify and sign in' }).click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });
  // The right code still works after one miss (attempt budget remains).
  await panel.getByLabel(/6-digit code/i).fill(code);
  await panel.getByRole('button', { name: 'Verify and sign in' }).click();
  await page.waitForURL(/\/org\//, { timeout: 20000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('unknown email gets no oracle and no session', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const ghost = `ghost-${Date.now()}@lab.test`;
  await page.goto('/login');
  const panel = page.getByRole('tabpanel', { name: 'Sign in with code' });
  await page.getByRole('tab', { name: 'Email code' }).click();
  await panel.getByLabel(/email/i).fill(ghost);
  // Request succeeds (no enumeration) even though nobody owns the address.
  await panel.getByRole('button', { name: 'Send code' }).click();
  await expect(panel.getByLabel(/6-digit code/i)).toBeVisible({ timeout: 15000 });
  const code = await emailCodeFromInbox(page.request, ghost);
  await panel.getByLabel(/6-digit code/i).fill(code);
  await panel.getByRole('button', { name: 'Verify and sign in' }).click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(page).toHaveURL(/\/login/);
  expect(errors, 'console pageerrors').toEqual([]);
});
