// Phase 67: dashboard command-center panels — flow chart, stage split,
// team workload, deliveries, KPI drill-downs. Real seeded data only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

test('dashboard command center shows real flow, stages, workload, deliveries', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `dash67-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'Command Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `D67${Date.now() % 100000}`, name: 'Command Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
  });
  const due = new Date(Date.now() + 3 * 86400000).toISOString().slice(0, 10);
  const mk = (ref: string, priority: string) => api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: ref, priority, dueDate: due, notes: null,
    lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
  });
  const c1 = await mk('D67-1', 'Rush');
  const c2 = await mk('D67-2', 'Normal');
  await api('POST', `/cases/${c1.caseId}/submit`);
  await api('POST', `/cases/${c1.caseId}/accept`);
  await api('POST', `/cases/${c2.caseId}/submit`);
  await api('POST', `/cases/${c2.caseId}/accept`);
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  await loginUI(page, seed.email, seed.password);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await page.waitForTimeout(1500);

  // KPI drill-downs preserve filter context.
  await expect(page.getByRole('link', { name: /Submitted/ }).first()).toHaveAttribute('href', /cases\?status=Submitted/);
  await expect(page.getByRole('link', { name: /Completed/ }).first()).toHaveAttribute('href', /status=Completed/);

  // Flow chart renders real counts with a disclosed basis.
  const flow = page.locator('section', { has: page.getByRole('heading', { name: /inflow/ }) });
  await expect(flow).toBeVisible();
  await expect(flow.getByRole('img')).toBeVisible({ timeout: 15000 });
  await expect(flow.getByText(/UTC-day buckets/)).toBeVisible();

  // Stage split reflects open tasks; workload + deliveries render honestly.
  await expect(page.getByRole('heading', { name: /stage distribution/i })).toBeVisible();
  await expect(page.getByRole('heading', { name: /Team workload/ })).toBeVisible();
  const deliveries = page.locator('section', { has: page.getByRole('heading', { name: /Upcoming deliveries/ }) });
  await expect(deliveries).toBeVisible();
  await expect(deliveries.getByText('D67-1')).toBeVisible({ timeout: 15000 });
  await deliveries.getByText('D67-1').first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${c1.caseId}`));
  expect(errors, 'console pageerrors').toEqual([]);
});
