// Dashboard blocked-work section through the real UI + API (Test DB): a blocked
// production task appears with its reason, owner and case link; the link lands
// on the real case. No invented figures.

import { expect, test } from '@playwright/test';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('blocked work lists live rows with reasons and case links', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `blocked-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken as string}` };
  const membershipId = loginBody.memberships[0].membershipId as string;

  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth, data: { name: `Blocked Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth, data: { code: `BL${String(Date.now()).slice(-6)}`, name: 'Blocked Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `BL-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
    })
  ).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });
  const task = (await (
    await request.post(`${API}/cases/${created.caseId}/tasks`, {
      headers: auth, data: { title: 'Blocked mill run', notes: null, assignedMembershipId: membershipId, dueDate: null, requiredSkillId: null },
    })
  ).json()) as { taskId: string };
  expect(await (await request.post(`${API}/tasks/${task.taskId}/block`, {
    headers: auth, data: { reason: 'Waiting on alloy delivery' },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}`);
  const section = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Blocked work' }) });
  const row = section.locator('li', { hasText: 'Blocked mill run' });
  await expect(row).toBeVisible({ timeout: 15000 });
  await expect(row.getByText('Waiting on alloy delivery')).toBeVisible();
  await row.click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}`));
  expect(errors, 'console pageerrors').toEqual([]);
});
