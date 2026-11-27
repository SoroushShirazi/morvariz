// Feature 43 evidence: enterprise multi-branch operations against the actual
// backend (Test DB only). No mocks: seed branches, a case in Branch A, a
// pending transfer to Branch B and a workcell via API, then verify the
// enterprise workspace (overview/transfers/capacity/consolidated statements),
// acceptance, Persian RTL, tablet and mobile with genuine screenshots.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-43-enterprise-multi-branch-operations/evidence';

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

test('mp43 evidence: branch scope, transfers, capacity, consolidated statements, RTL and responsive', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp43-${Date.now()}`);
  const auth = await authFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const orgUrl = `/org/${seed.orgId}`;

  // ── Seed: two branches, clinic, item, a case in Branch A + a workcell ────
  const branchA = (await (await request.post(`${API}/orgs/${seed.orgId}/branches`, {
    headers: auth, data: { name: `Branch A ${tag}`, code: `A${tag}` },
  })).json()) as { branchId: string };
  const branchB = (await (await request.post(`${API}/orgs/${seed.orgId}/branches`, {
    headers: auth, data: { name: `Branch B ${tag}`, code: `B${tag}` },
  })).json()) as { branchId: string };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `BR Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `BR43-${tag}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `BR43-P-${tag}`, priority: 'Normal',
      dueDate: null, notes: null, branchId: branchA.branchId,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });
  // Issue an invoice so the consolidated branch statements have real rows.
  const invoice = (await (await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
    headers: auth, data: { caseId: created.caseId, dueDate: null, discountAmount: 0 },
  })).json()) as { invoiceId: string };
  const issued = await request.post(`${API}/invoices/${invoice.invoiceId}/issue`, { headers: auth });
  expect(issued.status()).toBe(200);
  const workcell = await request.post(`${API}/orgs/${seed.orgId}/enterprise/workcells`, {
    headers: auth, data: { name: `Mill A ${tag}`, code: `MA${tag}`, category: null, branchId: branchA.branchId },
  });
  expect(workcell.status()).toBe(201);

  // Inter-branch transfer: Branch A → Branch B (Pending until accepted).
  const transfer = (await (await request.post(`${API}/cases/${created.caseId}/branch-transfer`, {
    headers: auth, data: { branchId: branchB.branchId, reason: 'Capacity balancing' },
  })).json()) as { transferId: string; status: string };
  expect(transfer.status).toBe('Pending');

  // ── UI: English workspace ────────────────────────────────────────────────
  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`${orgUrl}/enterprise`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Multi-branch operations')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(`Branch A ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Organization-wide (all branches)')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-overview-en.png');

  // Transfers tab: pending row → accept (the case then moves).
  await page.getByRole('button', { name: 'Branch transfers' }).click();
  await expect(page.getByText('Transfers awaiting receipt')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Capacity balancing')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-transfers-en.png');
  await page.getByRole('button', { name: 'Accept and move' }).first().click();
  await expect(page.getByText('No transfers are awaiting receipt.')).toBeVisible({ timeout: 20_000 });

  // Capacity tab: real rows per branch.
  await page.getByRole('button', { name: 'Cross-branch capacity' }).click();
  await expect(page.getByText('Active cases:', { exact: false }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(`Branch A ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-capacity-en.png');

  // Finance tab: consolidated branch statements + org total.
  await page.getByRole('button', { name: 'Finance', exact: true }).click();
  await expect(page.getByText('Consolidated branch statements')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/Organization total/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-finance-en.png');

  // ── Persian RTL ──────────────────────────────────────────────────────────
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.reload();
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'انتقال‌های شعبه' }).click();
  await expect(page.getByText('انتقال‌های در انتظار دریافت')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-transfers-fa.png');

  // ── Tablet + mobile viewports (genuine captures) ─────────────────────────
  await page.setViewportSize({ width: 768, height: 1024 });
  await page.evaluate(() => localStorage.setItem('dl.lang', 'en'));
  await page.reload();
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'enterprise-tablet-en.png');

  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  await shot(page, 'enterprise-mobile-en.png');
});
