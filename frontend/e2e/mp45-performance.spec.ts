// Feature 45 performance measurement against the real API (Test DB only).
// Small local dataset; records observed latency and payload sizes, no SLA.

import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

test.setTimeout(180_000);

test('mp45 performance: entitlements, subscription, catalog, billing, quota', async ({ request }) => {
  const seed = await seedOrg(request, `mp45perf-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const auth = {
    Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}`,
  };
  const org = seed.orgId;
  const existing = (await (await request.get(`${API}/platform/saas/prices`, { headers: auth })).json()) as
    Array<{ planCode: string; interval: string; currency: string; effectiveToUtc?: string | null }>;
  if (!existing.some((p) => p.planCode === 'starter' && p.interval === 'Monthly'
    && p.currency === 'USD' && !p.effectiveToUtc)) {
    const price = await request.post(`${API}/platform/saas/prices`, {
      headers: auth,
      data: {
        planCode: 'starter', interval: 'Monthly', currency: 'USD', amount: 100,
        trialDays: 0, graceDays: 3, memberLimit: 5, branchLimit: 2,
        storageLimitBytes: null, effectiveFromUtc: null,
      },
    });
    expect(price.status()).toBe(201);
  }
  expect((await request.post(`${API}/orgs/${org}/saas/tenant/provision`, {
    headers: auth, data: { displayName: null },
  })).status()).toBe(200);

  async function time(label: string, path: string, method = 'GET', data?: unknown) {
    const started = Date.now();
    const response = await request.fetch(`${API}${path}`, { method, headers: auth, data });
    const elapsed = Date.now() - started;
    const body = await response.body();
    console.log(`PERF45 ${label}: status=${response.status()} ms=${elapsed} bytes=${body.length}`);
    return { status: response.status(), elapsed, bytes: body.length, body };
  }

  await time('entitlements-warmup', `/orgs/${org}/saas/entitlements`);
  const ent = await time('entitlements', `/orgs/${org}/saas/entitlements`);
  expect(ent.status).toBe(200);
  const sub = await time('subscription-current', `/orgs/${org}/saas/subscription/current`);
  expect(sub.status).toBe(200);
  const catalog = await time('catalog', `/orgs/${org}/saas/catalog`);
  expect(catalog.status).toBe(200);
  const quota = await time('quota', `/orgs/${org}/saas/quota`);
  expect(quota.status).toBe(200);
  const billing = await time('billing', `/orgs/${org}/saas/billing`);
  expect(billing.status).toBe(200);
  const platform = await time('platform-overview', '/platform/saas/tenants?cap=50');
  expect(platform.status).toBe(200);
  const checkout = await time('checkout-start', `/orgs/${org}/saas/billing/checkout`, 'POST',
    { planCode: 'starter', interval: 'Monthly', currency: 'USD' });
  expect(checkout.status).toBe(200);
  const checkoutId = (JSON.parse(new TextDecoder().decode(checkout.body)) as { checkoutId: string }).checkoutId;
  const completed = await time('sandbox-complete',
    `/orgs/${org}/saas/billing/checkout/${checkoutId}/sandbox-complete`, 'POST', { success: true });
  expect(completed.status).toBe(200);
  const after = await time('billing-after-activation', `/orgs/${org}/saas/billing`);
  expect(after.status).toBe(200);

  console.log('PERF45 summary dataset=1 org / 1 subscription / 1 price row / 1 payment');
});
