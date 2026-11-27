// Batch96 real-E2E: provisioning, subscription revisions, entitlement
// enforcement, suspension/reactivation, scoped exports on the isolated stack.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch96 saas platform (isolated E2E)', () => {
  test('provision, revise subscription, suspend/reactivate, export', async ({ page, request }) => {
    const tag = `b96-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const tenant = await api<{ lifecycleState: string }>(request, auth, 'POST', `/orgs/${org.orgId}/saas/tenant/provision`, { displayName: null });
    expect(tenant.lifecycleState).toBe('Active');
    const current = await api<{ planCode: string; status: string }>(request, auth, 'GET', `/orgs/${org.orgId}/saas/subscription/current`, undefined);
    expect(current.planCode).toBe('starter');

    const changed = await api<{ revision: number; planCode: string }>(request, auth, 'POST', `/orgs/${org.orgId}/saas/subscriptions`, {
      planCode: 'growth', status: 'Active', reason: null,
    });
    expect(changed.revision).toBe(2);
    expect(changed.planCode).toBe('growth');

    const usage = await api<{ meterKey: string }[]>(request, auth, 'GET', `/orgs/${org.orgId}/saas/usage`, undefined);
    expect(usage.some((m) => m.meterKey === 'members.active')).toBeTruthy();

    const suspended = await api<{ lifecycleState: string }>(request, auth, 'POST', `/orgs/${org.orgId}/saas/suspend`, { reason: 'e2e hold' });
    expect(suspended.lifecycleState).toBe('Suspended');
    const reactivated = await api<{ lifecycleState: string }>(request, auth, 'POST', `/orgs/${org.orgId}/saas/reactivate`, {});
    expect(reactivated.lifecycleState).toBe('Active');

    const manifest = await api<{ exportId: string; status: string }>(request, auth, 'POST', `/orgs/${org.orgId}/saas/exports`, { scope: 'cases', format: 'json' });
    expect(manifest.status).toBe('Requested');

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/subscription`);
    await expect(page.getByText('growth').first()).toBeVisible({ timeout: 15000 });
  });
});
