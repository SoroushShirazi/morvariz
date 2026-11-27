// Phase 29 evidence: real Production Control Tower journey over the real API.
// Synthetic organization and records only.

import { expect, test } from './error-telemetry';
import { mkdirSync, readFileSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/production-control-tower';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Control Tower evidence is captured on desktop with mobile/RTL passes.');
test.setTimeout(900_000);

test('mp29 evidence: overview, drill-down, blockers, mobile and RTL', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp29-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const today = new Date();
  const iso = (days: number) => new Date(today.getTime() + days * 86400000).toISOString().slice(0, 10);

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `CT Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `CT${String(Date.now()).slice(-6)}`, name: 'Control Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `CT-${Date.now()}`, priority: 'Normal',
      dueDate: iso(6), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  const detail = await (await request.get(`${API}/cases/${caseId}`, { headers: auth })).json();
  const caseNumber = detail.caseNumber as string;
  expect((await request.post(`${API}/cases/${caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${caseId}/accept`, { headers: auth })).status()).toBe(200);

  const task = async (title: string, dueDate: string) => {
    const response = await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth, data: { title, dueDate, priority: 'Normal' },
    });
    expect(response.status()).toBe(201);
    return (await response.json()) as { taskId: string };
  };
  await task('Overdue crown', iso(-2));
  const blocked = await task('Blocked crown', iso(2));
  const completed = await task('Completed crown', iso(1));
  expect((await request.post(`${API}/tasks/${blocked.taskId}/block`, {
    headers: auth, data: { reason: 'Waiting for material delivery' },
  })).status()).toBe(200);
  expect((await request.post(`${API}/tasks/${completed.taskId}/complete`, {
    headers: auth, data: { reason: 'Synthetic completion' },
  })).status()).toBe(200);
  expect((await request.post(`${API}/orgs/${seed.orgId}/quality/holds`, {
    headers: auth, data: { scopeKind: 'Case', scopeId: caseId, reason: 'Synthetic quality hold for evidence' },
  })).status()).toBe(201);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/control-tower`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production Control Tower' })).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Live query')).toBeVisible();
  const openCard = page.locator('button').filter({ hasText: 'Open work items' }).first();
  await expect(openCard).toContainText('2');
  await expect(page.getByText('Overdue crown')).toBeVisible();
  await expect(page.getByText('Synthetic quality hold for evidence')).toBeVisible();
  await shot(page, 'ct-overview-en.png');

  const trendHeading = page.getByRole('heading', { name: 'Completion trend' });
  await expect(trendHeading).toBeVisible({ timeout: 20000 });
  await trendHeading.scrollIntoViewIfNeeded();
  await shot(page, 'ct-trend-en.png');

  await page.locator('button').filter({ hasText: 'Overdue' }).first().click();
  await expect(page.getByRole('dialog')).toBeVisible({ timeout: 20000 });
  await expect(page.getByRole('dialog')).toContainText(caseNumber);
  await page.getByPlaceholder('Case number or task title').fill(caseNumber);
  await expect(page.getByRole('dialog')).toContainText(caseNumber);
  await shot(page, 'ct-drilldown-en.png');

  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Export CSV' }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toContain('production-control-work-overdue');
  expect(await download.failure()).toBeNull();
  const csvPath = await download.path();
  expect(csvPath).toBeTruthy();
  const csv = readFileSync(csvPath!, 'utf8');
  expect(csv).toContain(caseNumber);
  expect(csv).toContain('DefinitionVersion');

  await page.getByRole('button', { name: 'Close' }).click();

  const perf = await page.evaluate(() => {
    const resources = performance.getEntriesByType('resource') as PerformanceResourceTiming[];
    const pick = (fragment: string) => resources
      .filter((r) => r.name.includes(fragment))
      .map((r) => Math.round(r.duration));
    return { overview: pick('/production-control/overview'), work: pick('/production-control/work-items') };
  });
  console.log(`MP29 timings (ms) overview=[${perf.overview.join('|')}] workItems=[${perf.work.join('|')}]`);

  // Refresh failure must preserve the last snapshot and surface a stale/error state.
  await page.route('**/production-control/overview*', (route) => route.abort());
  await page.getByRole('button', { name: 'Refresh' }).click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 20000 });
  await expect(openCard).toContainText('2');
  await shot(page, 'ct-stale-en.png');
  await page.unroute('**/production-control/overview*');
  await page.getByRole('button', { name: 'Refresh' }).click();
  await expect(page.getByRole('alert')).toHaveCount(0, { timeout: 20000 });

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/control-tower`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production Control Tower' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'ct-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/control-tower`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: 'برج کنترل تولید' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'ct-rtl-fa.png');
});
