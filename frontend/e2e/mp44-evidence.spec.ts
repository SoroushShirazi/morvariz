// Feature 44 evidence: advanced business intelligence against the actual
// backend (Test DB only). No mocks: seed a clinic/case, save a real report,
// execute it, export the server CSV, share it, schedule it, and capture the
// run history. Persian RTL plus 390/768/1280/1440 viewports are genuine
// captures from the running app.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-44-advanced-business-intelligence/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function authFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return { Authorization: `Bearer ${body.tokens.accessToken}` };
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(240_000);

test('mp44 evidence: execute, export, share, schedule and history with RTL and responsive', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp44-${Date.now()}`);
  const auth = await authFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const orgUrl = `/org/${seed.orgId}`;

  // ── Seed a clinic + case so clinic cohorts and KPI labels are real ──────
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: {
      name: `BI Clinic ${tag}`, contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: {
      code: `BI44-${tag}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit',
      basePrice: 120, currency: 'USD', description: null,
    },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `BI44-P-${tag}`, priority: 'Normal',
      dueDate: null, notes: null, branchId: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 2, notes: null }],
    },
  })).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });

  // ── UI: empty state first (no saved reports yet) ────────────────────────
  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`${orgUrl}/analytics?tab=reports`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Nothing here yet.')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-empty-en.png');

  // ── Save a real report via the API (definition only) ────────────────────
  const report = (await (await request.post(`${API}/orgs/${seed.orgId}/analytics/reports`, {
    headers: auth,
    data: {
      name: `Weekly operations ${tag}`, reportType: 'production', dimension: 'branch',
      filtersJson: JSON.stringify({ from: '2026-01-01', to: '2026-12-31' }),
    },
  })).json()) as { reportId: string };
  expect(report.reportId).toBeTruthy();

  // ── Execute the saved definition through the UI ─────────────────────────
  await page.reload();
  await expect(page.getByText(`Weekly operations ${tag}`)).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: `Weekly operations ${tag}` }).click();
  await page.getByRole('button', { name: 'Run report' }).click();
  await expect(page.getByText('Execution result')).toBeVisible({ timeout: 30_000 });
  await expect(page.getByText('Generated at:')).toBeVisible({ timeout: 30_000 });
  await expect(page.getByText('Succeeded').first()).toBeVisible({ timeout: 30_000 });
  await expect(page.getByText('Manual').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-executed-en.png');

  // ── Share the report (owner → org visible) ──────────────────────────────
  await page.getByRole('button', { name: 'Share', exact: true }).click();
  await expect(page.getByText('Sharing updated.')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('button', { name: 'Unshare', exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Shared').first()).toBeVisible({ timeout: 20_000 });

  // ── Server CSV export (scope + filters applied server-side) ─────────────
  const [download] = await Promise.all([
    page.waitForEvent('download', { timeout: 30_000 }),
    page.getByRole('button', { name: 'Server CSV export' }).click(),
  ]);
  expect(download.suggestedFilename()).toMatch(/\.csv$/);

  // ── Schedule a recurring run and show the next-run row ──────────────────
  await page.getByRole('button', { name: 'Schedule', exact: true }).click();
  await expect(page.getByText('Schedule saved.')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Next run:')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Enabled', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-scheduled-en.png');

  // ── Persian RTL ──────────────────────────────────────────────────────────
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.reload();
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('button', { name: 'اجرای گزارش' }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: `Weekly operations ${tag}` }).click();
  await expect(page.getByText('تاریخچه اجرا')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('اجرای بعدی').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-fa.png');

  // ── KPI labels: active snapshot vs 30-day window ────────────────────────
  await page.evaluate(() => localStorage.setItem('dl.lang', 'en'));
  await page.goto(`${orgUrl}/analytics?tab=customers`);
  await expect(page.getByText('Active cases (now)').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Cases in the last 30 days').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'analytics-customers-labels-en.png');

  // ── Wide desktop 1440 ────────────────────────────────────────────────────
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`${orgUrl}/analytics?tab=reports`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-wide-en.png');

  // ── Tablet 768 ───────────────────────────────────────────────────────────
  await page.setViewportSize({ width: 768, height: 1024 });
  await page.reload();
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'reports-tablet-en.png');

  // ── Mobile 390 ───────────────────────────────────────────────────────────
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  await shot(page, 'reports-mobile-en.png');
});
