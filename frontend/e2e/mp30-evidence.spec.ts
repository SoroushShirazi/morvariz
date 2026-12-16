// Phase 30 evidence: real finite-capacity scheduling journey.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/production-scheduling';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop with mobile/RTL passes.');
test.setTimeout(900_000);

test('mp30 evidence: plan, optimize, unscheduled hold, lock, scenario, publish', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp30-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const iso = (days: number) => new Date(Date.now() + days * 86400000).toISOString().slice(0, 10);

  expect((await request.post(`${API}/orgs/${seed.orgId}/enterprise/workcells`, {
    headers: auth, data: { name: `Scheduling Cell ${Date.now()}`, code: null, category: null, branchId: null },
  })).status()).toBe(201);

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Sched Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `SC${String(Date.now()).slice(-6)}`, name: 'Sched Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `SC-${Date.now()}`, priority: 'Normal',
      dueDate: iso(5), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  expect((await request.post(`${API}/cases/${caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${caseId}/accept`, { headers: auth })).status()).toBe(200);
  const detail = await (await request.get(`${API}/cases/${caseId}`, { headers: auth })).json();
  const caseNumber = detail.caseNumber as string;

  const task = async (title: string) => {
    const response = await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth, data: { title, dueDate: iso(2), priority: 'Normal' },
    });
    expect(response.status()).toBe(201);
    return (await response.json()) as { taskId: string };
  };
  await task('Milling step');
  await task('Finishing step');
  const held = await task('Held step');
  expect((await request.post(`${API}/orgs/${seed.orgId}/quality/holds`, {
    headers: auth, data: { scopeKind: 'Task', scopeId: held.taskId, reason: 'Synthetic hold for scheduling evidence' },
  })).status()).toBe(201);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/scheduling`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production scheduling' })).toBeVisible({ timeout: 20000 });
  await page.getByLabel('Plan name').fill('Evidence week plan');
  await page.getByRole('button', { name: 'Create plan' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Evidence week plan' })).toBeVisible({ timeout: 20000 });

  await page.getByRole('button', { name: 'Optimize' }).click();
  await expect(page.getByText('Feasible').first()).toBeVisible({ timeout: 30000 });
  await expect(page.getByText(caseNumber).first()).toBeVisible();
  await expect(page.getByText('Quality hold').first()).toBeVisible();
  await shot(page, 'sched-workbench-en.png');

  await page.getByRole('button', { name: new RegExp(caseNumber) }).first().click();
  await expect(page.getByText(/Workcell:/)).toBeVisible();
  await page.getByRole('button', { name: 'Lock for optimization' }).click();
  await expect(page.getByRole('button', { name: 'Unlock' })).toBeVisible({ timeout: 20000 });

  await page.getByRole('button', { name: 'Run scenario' }).click();
  await expect(page.getByText(/Scenario result|Window alternative/).first()).toBeVisible({ timeout: 30000 });
  await shot(page, 'sched-scenario-en.png');

  await page.getByRole('button', { name: 'Submit for review' }).click();
  await expect(page.getByText('In review').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Approve' }).click();
  await expect(page.getByText('Approved').first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Publish' }).click();
  await expect(page.getByText('Published').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'sched-published-en.png');

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/scheduling/${new URL(page.url()).pathname.split('/').pop()}`);
  await expect(page.getByRole('heading', { level: 1, name: 'Evidence week plan' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'sched-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/scheduling`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'زمان‌بندی تولید' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'sched-rtl-fa.png');
});
