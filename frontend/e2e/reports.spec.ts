// Reports center through the real UI + real API (Test DB): an accepted case
// with an issued invoice plus stocked material; the overview counts show live
// server totals, the clinic statement lists the invoice with a working CSV
// export, and the stock report lists the balance with its own CSV. No mocks.

import { expect, test } from './error-telemetry';
import { readFile } from 'node:fs/promises';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('reports show live operations, clinic statement, and stock with CSV exports', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rep-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Accepted case + issued invoice (the statement's honest input).
  const suffix = `R${Date.now() % 100000}`;
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Report Clinic ${Date.now()}`, contactName: null, email: null, phone: null,
        address: null, preferences: null, contactConsent: true, preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `RP${suffix}`, name: 'Report Crown', category: 'Crown',
        unit: 'unit', basePrice: 90, currency: 'USD', description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `REP-${suffix}`,
        priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const inv = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth,
      data: { caseId: created.caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${inv.invoiceId}/issue`, { headers: auth })).status()).toBe(200);

  // Stocked material (the stock report's honest input).
  const sku = `RS-E2E-${Date.now() % 100000}`;
  const mat = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku, name: 'Report Resin', description: null, category: 'General', unit: 'g', supplier: null, reorderThreshold: null },
    })
  ).json()) as { itemId: string };
  const loc = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth, data: { name: 'Report Bay' },
    })
  ).json()) as { locationId: string };
  expect(await (await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
    headers: auth,
    data: { itemId: mat.itemId, locationId: loc.locationId, quantity: 50, unit: null, lot: null, unitCost: null, currency: null, reference: null, opKey: null },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/reports`);
  await expect(page.getByRole('heading', { name: 'Reports', level: 1 })).toBeVisible({ timeout: 15000 });

  // Overview: live server totals — one accepted case, one issued invoice, no shipments.
  const cases = page.locator('section', { has: page.getByRole('heading', { name: 'Cases' }) });
  await expect(cases.locator('li').first()).toContainText('1', { timeout: 15000 });
  await expect(cases.locator('li', { hasText: 'Accepted' })).toContainText('1');
  const invoices = page.locator('section', { has: page.getByRole('heading', { name: 'Invoices' }) });
  await expect(invoices.locator('li', { hasText: 'Issued' })).toContainText('1');
  const shipments = page.locator('section', { has: page.getByRole('heading', { name: 'Shipments' }) });
  await expect(shipments.locator('li').first()).toContainText('0');

  // Statement: pick the clinic → the issued invoice appears with a USD total,
  // and the CSV export downloads with a .csv name.
  const statement = page.locator('section', { has: page.getByRole('heading', { name: 'Statements' }) });
  await statement.getByLabel('Select clinic').selectOption(clinic.clinicId);
  await expect(statement.getByText(inv.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await expect(statement.getByText('USD').first()).toBeVisible();
  const csvWait = page.waitForEvent('download');
  await statement.getByRole('button', { name: 'Download CSV' }).click();
  const csv = await csvWait;
  expect(csv.suggestedFilename()).toMatch(/\.csv$/);

  // Stock: the received material is listed with its on-hand figure, plus CSV.
  const stock = page.locator('section', { has: page.getByRole('heading', { name: 'Stock report' }) });
  await expect(stock.getByText(sku).first()).toBeVisible({ timeout: 15000 });
  await expect(stock.locator('tr', { hasText: sku })).toContainText('50 g');
  const stockWait = page.waitForEvent('download');
  await stock.getByRole('button', { name: 'Download CSV' }).click();
  expect((await stockWait).suggestedFilename()).toMatch(/\.csv$/);

  expect(errors, 'console pageerrors').toEqual([]);
});

test('report drill-downs, filter persistence, and CSV injection defense', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rep2-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const suffix = `Q${Date.now() % 100000}`;
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Drill Clinic ${Date.now()}`, contactName: null, email: null, phone: null,
        address: null, preferences: null, contactConsent: true, preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `DQ${suffix}`, name: 'Drill Crown', category: 'Crown',
        unit: 'unit', basePrice: 40, currency: 'USD', description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `DRILL-${suffix}`,
        priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '21', shade: 'B1', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const inv = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth,
      data: { caseId: created.caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${inv.invoiceId}/issue`, { headers: auth })).status()).toBe(200);

  // Adversarial item name: the stock CSV must neutralize it, never emit a live formula.
  const evilName = '=HYPERLINK("https://evil.test")';
  const evilSku = `EV-${Date.now() % 100000}`;
  const evil = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku: evilSku, name: evilName, description: null, category: 'General', unit: 'g', supplier: null, reorderThreshold: null },
    })
  ).json()) as { itemId: string };
  const evilLoc = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth, data: { name: 'Evil Bay' },
    })
  ).json()) as { locationId: string };
  expect(await (await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
    headers: auth,
    data: { itemId: evil.itemId, locationId: evilLoc.locationId, quantity: 7, unit: null, lot: null, unitCost: null, currency: null, reference: null, opKey: null },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/reports`);
  await expect(page.getByRole('heading', { name: 'Reports', level: 1 })).toBeVisible({ timeout: 15000 });

  // Drill-down: the Accepted count links to the pre-filtered case list.
  const cases = page.locator('section', { has: page.getByRole('heading', { name: 'Cases' }) });
  await expect(cases.locator('li').first()).toContainText('1', { timeout: 15000 });
  await cases.getByRole('link', { name: /Accepted/ }).click();
  await expect(page).toHaveURL(/cases\?status=Accepted&includeClosed=1/);
  await expect(page.getByRole('heading', { name: 'Cases', level: 1 })).toBeVisible({ timeout: 15000 });
  await page.goBack();

  // Drill-down: the Issued count links to the pre-filtered finance ledger.
  const invoices = page.locator('section', { has: page.getByRole('heading', { name: 'Invoices' }) });
  await expect(invoices.locator('li', { hasText: 'Issued' })).toContainText('1', { timeout: 15000 });
  await invoices.getByRole('link', { name: /Issued/ }).click();
  await expect(page).toHaveURL(/finance\?invStatus=Issued/);
  await page.goBack();

  // Statement: clinic choice persists in the URL across reload; the invoice
  // number links to its case and the per-line PDF downloads.
  const statement = page.locator('section', { has: page.getByRole('heading', { name: 'Statements' }) });
  await statement.getByLabel('Select clinic').selectOption(clinic.clinicId);
  await expect(statement.getByText(inv.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await expect(page).toHaveURL(new RegExp(`stmtClinic=${clinic.clinicId}`));
  await statement.getByRole('link', { name: inv.invoiceNumber }).click();
  await expect(page).toHaveURL(new RegExp(`/cases/${created.caseId}$`));
  await page.goBack();
  await expect(statement.getByText(inv.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await page.reload();
  await expect(page.getByLabel('Select clinic')).toHaveValue(clinic.clinicId, { timeout: 15000 });
  const restated = page.locator('section', { has: page.getByRole('heading', { name: 'Statements' }) });
  await expect(restated.getByText(inv.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  const pdfWait = page.waitForEvent('download');
  await restated.getByRole('button', { name: 'Invoice PDF' }).click();
  expect((await pdfWait).suggestedFilename()).toMatch(/\.pdf$/);

  // Injection defense: the exported stock CSV guards the malicious name.
  const stock = page.locator('section', { has: page.getByRole('heading', { name: 'Stock report' }) });
  await expect(stock.getByText(evilSku).first()).toBeVisible({ timeout: 15000 });
  const evilWait = page.waitForEvent('download');
  await stock.getByRole('button', { name: 'Download CSV' }).click();
  const evilDownload = await evilWait;
  const evilPath = await evilDownload.path();
  expect(evilPath).not.toBeNull();
  const evilText = await readFile(evilPath!, 'utf8');
  expect(evilText).toContain(`"'${evilName.split('"')[0]}`);
  expect(evilText).not.toMatch(/,=HYPERLINK/);

  expect(errors, 'console pageerrors').toEqual([]);
});
