// Batch94 real-E2E: deterministic metrics from synthetic fixtures, saved
// report privacy, data-quality observations on the isolated stack.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch94 analytics (isolated E2E)', () => {
  test('throughput, finance and data-quality from real records', async ({ page, request }) => {
    const tag = `b94-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/clinics`, {
      name: `E2E AN ${tag}`.slice(0, 30), contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    });
    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/catalog/items`, {
      code: `AN${Date.now() % 100000}`, name: 'E2E Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
    });
    const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `AN-${tag}`.slice(0, 20), priority: 'Normal',
      dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', quantity: 2 }],
    });
    await api(request, auth, 'POST', `/cases/${created.caseId}/submit`, {});
    await api(request, auth, 'POST', `/cases/${created.caseId}/accept`, {});
    await api(request, auth, 'POST', `/cases/${created.caseId}/complete`, {});

    const tp = await api<{ casesCompleted: number; completedUnits: number }>(request, auth, 'GET', `/orgs/${org.orgId}/analytics/production/throughput?windowDays=30`);
    expect(tp.casesCompleted).toBe(1);
    expect(tp.completedUnits).toBe(2);

    const fin = await api<{ outstanding: { currency: string }[]; note: string }>(request, auth, 'GET', `/orgs/${org.orgId}/analytics/finance/summary`);
    expect(fin.note).toContain('receivables');

    const dq = await api<{ ruleId: string }[]>(request, auth, 'GET', `/orgs/${org.orgId}/analytics/data-quality`);
    expect(Array.isArray(dq)).toBeTruthy();

    const saved = await api<{ reportId: string; metricVersion: number }>(request, auth, 'POST', `/orgs/${org.orgId}/analytics/reports`, {
      name: 'Weekly', reportType: 'executive', dimension: null, filtersJson: '{}',
    });
    // A saved definition records the metric-catalog version it was written
    // against. Current is v2 (Feature 41 added customer-success segments);
    // a deliberate catalog bump must update this expectation, never silently
    // reinterpret older reports.
    expect(saved.metricVersion).toBe(2);

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/analytics`);
    await expect(page.getByText('Active cases').first()).toBeVisible({ timeout: 15000 });
  });
});
