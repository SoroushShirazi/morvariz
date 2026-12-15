// Batch92 real-E2E: scope, risk, change, incident, privacy on isolated stack.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch92 governance (isolated E2E)', () => {
  test('records lifecycle with explicit human decisions', async ({ page, request }) => {
    const tag = `b92-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const scope = await api<{ legalManufacturerStatus: string }>(request, auth, 'POST', `/orgs/${org.orgId}/governance/scope`, {
      operatingJurisdictions: 'DE', destinationJurisdictions: null, manufacturingLocation: 'Berlin',
      legalManufacturerStatus: 'UnderReview', legalManufacturerNote: 'counsel review',
    });
    expect(scope.legalManufacturerStatus).toBe('UnderReview');

    const risk = await api<{ riskId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/governance/risks`, {
      identifier: `R-${tag}`.slice(0, 20), title: 'Mill failure', description: 'Milling machine may fail during a job', category: 'Equipment',
    });
    const mitigated = await api<{ status: string }>(request, auth, 'POST', `/orgs/${org.orgId}/governance/risks/${risk.riskId}/status`, {
      status: 'Mitigated', mitigation: 'spare spindle', residual: 'downtime possible',
    });
    expect(mitigated.status).toBe('Mitigated');

    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/governance/privacy`, {
      category: 'PatientRef', source: 'Cases', purpose: 'Order tracking', scope: 'org', recipients: 'lab staff', location: 'cases.Cases', sensitive: false,
    });
    expect(item.itemId).toBeTruthy();

    const ev = await api<{ key: string }[]>(request, auth, 'GET', `/orgs/${org.orgId}/governance/evidence`);
    expect(ev.some((e) => e.key === 'risks')).toBeTruthy();

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/records`);
    await expect(page.getByText('Requires review').filter({ visible: true }).first()).toBeVisible({ timeout: 15000 });
  });
});
