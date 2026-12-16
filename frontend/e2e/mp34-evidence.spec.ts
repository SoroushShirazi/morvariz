// Phase 34 evidence: real cross-domain readiness workbench over the isolated
// test API. No mocked readiness responses.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/unified-production-execution/screenshots';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop with tablet/RTL passes.');
test.setTimeout(180_000);

async function tokenFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

test('mp34 evidence: readiness overview, blocked workspace, execution unknowns, blockers, tablet and RTL', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp34-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `P34 Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `P34${tag}`, name: 'P34 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `P34-${tag}`, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json() as { caseId: string; caseNumber: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });
  const readyTask = await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
    headers: auth, data: { title: 'Execution readiness task', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: 'Normal' },
  })).json() as { taskId: string };
  const heldTask = await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
    headers: auth, data: { title: 'Held execution task', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: 'High' },
  })).json() as { taskId: string };
  const hold = await request.post(`${API}/orgs/${seed.orgId}/quality/holds`, {
    headers: auth, data: { scopeKind: 'Task', scopeId: heldTask.taskId, reason: 'P34 synthetic readiness hold' },
  });
  expect(hold.status()).toBe(201);

  // Real inventory source: item + location + stock, then production requirements.
  const stockItem = await (await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
    headers: auth, data: { sku: `P34M${tag}`, name: `P34 Resin ${tag}`, description: null,
      category: 'Raw material', unit: 'g', supplier: null, reorderThreshold: null,
      trackingMode: 'None', requiresExpiry: false, requiresInspection: false, itemStatus: 'Active' },
  })).json() as { itemId: string };
  const stockLocation = await (await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
    headers: auth, data: { name: `P34 Rack ${tag}` },
  })).json() as { locationId: string };
  expect((await request.post(`${API}/orgs/${seed.orgId}/inventory/opening`, {
    headers: auth, data: { itemId: stockItem.itemId, locationId: stockLocation.locationId,
      quantity: 5, opKey: `P34-OPEN-${tag}` },
  })).status()).toBe(201);
  const readyRequirement = await request.post(`${API}/tasks/${readyTask.taskId}/materials`, {
    headers: auth, data: { itemId: stockItem.itemId, quantity: 2, unit: 'g',
      lotPolicy: 'Any', notes: 'P34 covered requirement' },
  });
  expect(readyRequirement.status()).toBe(201);
  const shortageRequirement = await request.post(`${API}/tasks/${heldTask.taskId}/materials`, {
    headers: auth, data: { itemId: stockItem.itemId, quantity: 40, unit: 'g',
      lotPolicy: 'Any', notes: 'P34 shortage requirement' },
  });
  expect(shortageRequirement.status()).toBe(201);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/execution-center`);
  await expect(page.getByRole('heading', { level: 1, name: 'Unified Production Execution & Resource Orchestration' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Evaluated tasks', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-overview-en.png');

  await page.getByRole('tab', { name: 'All work' }).click();
  await expect(page.getByRole('button', { name: /Held execution task/ }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-all-work-en.png');

  await page.getByRole('button', { name: /Held execution task/ }).click();
  await expect(page.getByText('Blocked', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('P34 synthetic readiness hold', { exact: true })).toBeVisible();
  await shot(page, 'execution-workspace-blocked-en.png');

  await page.getByRole('button', { name: 'Execution readiness', exact: true }).click();
  await expect(page.getByText('Unknown', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/No Digital Manufacturing Traveler domain exists/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-workspace-execution-unknown-en.png');

  await expect(page.getByText('Material requirements', { exact: true })).toBeVisible();
  await page.getByText('Material requirements', { exact: true }).scrollIntoViewIfNeeded();
  await expect(page.getByText('Shortage', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-material-shortage-en.png');

  await page.getByRole('tab', { name: 'Blockers' }).click();
  await expect(page.getByRole('button', { name: /Held execution task/ }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/quality hold/i).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-blockers-en.png');

  await page.getByRole('tab', { name: 'All work' }).click();
  await page.getByRole('button', { name: /Execution readiness task/ }).first().click();
  await expect(page.getByText('Covered', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByText('Material requirements', { exact: true }).scrollIntoViewIfNeeded();
  await shot(page, 'execution-material-ready-en.png');

  await page.setViewportSize({ width: 834, height: 1112 });
  await page.goto(`/org/${seed.orgId}/execution-center?tab=all`);
  await expect(page.getByRole('button', { name: /Execution readiness task/ }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-tablet-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.goto(`/org/${seed.orgId}/execution-center`);
  await expect(page.getByRole('heading', { level: 1, name: 'اجرای یکپارچه تولید و هماهنگی منابع' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'execution-fa.png');
});

test('mp34 evidence: tenant isolation and unauthenticated refusal', async ({ request }) => {
  const seedA = await seedOrg(request, `mp34a-${Date.now()}`);
  const authA = await tokenFor(request, seedA.email, seedA.password, seedA.orgId);
  const seedB = await seedOrg(request, `mp34b-${Date.now()}`);
  const authB = await tokenFor(request, seedB.email, seedB.password, seedB.orgId);

  // Tenant B cannot claim tenant A's org route.
  expect((await request.get(`${API}/orgs/${seedA.orgId}/execution-center/overview`, { headers: authB })).status()).toBe(403);
  // Tenant B's own queue is empty and cannot leak A's tasks.
  const queueB = await (await request.get(`${API}/orgs/${seedB.orgId}/execution-center/queue?scope=all&page=1&pageSize=25`, { headers: authB })).json() as { total: number };
  expect(queueB.total).toBe(0);
  // A random task id is a blind not-found.
  const missing = await request.get(`${API}/orgs/${seedB.orgId}/execution-center/readiness/tasks/${crypto.randomUUID()}`, { headers: authB });
  expect(missing.status()).toBe(404);
  // No bearer token is rejected.
  expect((await request.get(`${API}/orgs/${seedA.orgId}/execution-center/overview`)).status()).toBe(401);
});
