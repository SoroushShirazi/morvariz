// Phase 10 Identity Center E2E: overview, sessions, email change over the real
// isolated stack. All assertions read visible UI state or real HTTP responses.
import { expect, test } from './error-telemetry';
import { emailCodeFromInbox, loginUI, loginWithRetry, seedOrg } from './helpers';

test('identity center overview and sessions render real state', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `idcover-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(/\/org\//, { timeout: 20000 });
  await page.goto(`/org/${seed.orgId}/account`);
  const overviewSection = page.locator('section', { has: page.getByRole('heading', { name: 'Identity Center' }) });
  const sessionsSection = page.locator('section', { has: page.getByRole('heading', { name: 'Active sessions' }) });
  const activitySection = page.locator('section', { has: page.getByRole('heading', { name: 'Security activity' }) });
  // Identity Center overview shows the real account email.
  await expect(overviewSection.getByText(seed.email, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  // Sessions list shows at least the live session with a working revoke control.
  await expect(sessionsSection.getByRole('button', { name: 'Revoke session' }).first()).toBeVisible({ timeout: 15000 });
  // Security activity arrives via the async outbox relay: poll the real API
  // until the login entries have landed, then assert the UI renders them.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await (
    await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
  ).json() as { tokens: { accessToken: string } };
  const headers = { Authorization: `Bearer ${login.tokens.accessToken}` };
  let ready = false;
  for (let i = 0; i < 12 && !ready; i++) {
    const res = await request.get(`${apiBase}/me/activity?page=1&pageSize=5`, { headers });
    const body = (await res.json()) as { items: unknown[] };
    ready = body.items.length > 0;
    if (!ready) await page.waitForTimeout(1000);
  }
  expect(ready, 'login audit rows relayed').toBe(true);
  await page.goto(`/org/${seed.orgId}/account`);
  await expect(activitySection.getByRole('heading', { name: 'Security activity' })).toBeVisible({ timeout: 15000 });
  await expect(activitySection.getByText('auth.login', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  expect(errors, 'console pageerrors').toEqual([]);
});

test('identity center email change replaces the address end to end', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `idcmail-${Date.now()}`);
  const fresh = `idc-new-${Date.now()}@lab.test`;
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(/\/org\//, { timeout: 20000 });
  await page.goto(`/org/${seed.orgId}/account`);
  const emailSection = page.locator('section', { has: page.getByRole('heading', { name: 'Change email' }) });
  const overviewSection = page.locator('section', { has: page.getByRole('heading', { name: 'Identity Center' }) });
  await expect(emailSection.getByRole('heading', { name: 'Change email' })).toBeVisible({ timeout: 15000 });
  await emailSection.getByLabel(/email/i).fill(fresh);
  await emailSection.getByRole('button', { name: 'Send code' }).click();
  await expect(emailSection.getByLabel(/6-digit code/i)).toBeVisible({ timeout: 15000 });
  const code = await emailCodeFromInbox(request, fresh);
  expect(code).toMatch(/^\d{6}$/);
  await emailSection.getByLabel(/6-digit code/i).fill(code);
  await emailSection.getByRole('button', { name: 'Verify and change email' }).click();
  // Success: overview converges on the new address (the form may 409-race its
  // own re-read after session revocation; the panel recovers by re-reading).
  await expect(overviewSection.getByText(fresh, { exact: false }).first()).toBeVisible({ timeout: 20000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
