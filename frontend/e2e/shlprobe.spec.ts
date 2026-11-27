import { expect, test } from '@playwright/test';
import { loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

test('capture app shell states', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `shellcap-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth, data: { name: 'Shell Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth, data: { code: 'SH1', name: 'Shell Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: 'SHELL-1', priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json()) as { caseId: string };

  await page.goto('/login');
  await page.getByLabel(/^(Username or email)$/i).fill(seed.email);
  await page.getByLabel(/^(Password)$/i).fill(seed.password);
  await page.getByRole('button', { name: /Sign in/ }).click();
  await page.waitForURL(/\/org\//);
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/org/${seed.orgId}`);
  await page.waitForTimeout(2000);
  await page.screenshot({ path: 'app-home-d.png' });
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  await page.waitForTimeout(2000);
  await page.screenshot({ path: 'app-case-d.png' });
  await page.evaluate(() => window.scrollTo(0, 1200));
  await page.waitForTimeout(500);
  await page.screenshot({ path: 'app-case-d2.png' });
  expect(true).toBe(true);
});
