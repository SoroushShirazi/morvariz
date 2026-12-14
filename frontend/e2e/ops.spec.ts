// G48 reliability + recovery center through the real UI + API (Test DB):
// live database/queue/storage/version sections render from real state, backup
// stays honestly unverified, and callers without audit.read are rejected.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('ops center shows live state with backup honestly unverified', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `ops-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/ops`);

  // Overall + database: Test DB is migrated, so applied is live and connected.
  await expect(page.getByRole('heading', { name: 'Overall' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('available').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { name: 'Database' })).toBeVisible({ timeout: 15000 });
  // Queues/storage/version sections render live figures (no fabricated green).
  await expect(page.getByRole('heading', { name: 'Queues' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { name: 'Storage' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { name: 'Version and deployment' })).toBeVisible({ timeout: 15000 });
  // Backup honesty: unverified, never claimed.
  await expect(page.getByText('unverified').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(/No backup mechanism|isolated restore/i).first()).toBeVisible({ timeout: 15000 });
  // Failures section renders (empty on a fresh org).
  await expect(page.getByRole('heading', { name: 'Recent failures' })).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('ops health is permission-gated and org-anchored', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `ops-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const ok = await request.get(`${API}/orgs/${seed.orgId}/ops/health`, { headers: auth });
  expect(ok.status()).toBe(200);
  const body = (await ok.json()) as { overall: string; backup: { status: string } };
  expect(['available', 'degraded']).toContain(body.overall);
  expect(body.backup.status).toBe('unverified');

  // No token → 401; other org's token against this org → 403/404 (never leaked).
  expect((await request.get(`${API}/orgs/${seed.orgId}/ops/health`)).status()).toBe(401);
  const other = await seedOrg(request, `ops-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/orgs/${seed.orgId}/ops/health`, { headers: otherAuth })).status()).toBe(403);
  void page;
});
