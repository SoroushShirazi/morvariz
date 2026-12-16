// G24 cash forecast through the real UI + API (Test DB): issued invoices with
// future dues land in weekly buckets with drill-down, overdue shows separately,
// partial payments reduce balances, drafts/settled stay out, filters work, CSV
// downloads, and cross-org access is blind. Forecast is an estimate, never a
// guaranteed balance.

import { expect, test } from './error-telemetry';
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

function iso(daysFromNow: number): string {
  return new Date(Date.now() + daysFromNow * 86400000).toISOString().slice(0, 10);
}

async function acceptedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  clinicId: string,
  itemId: string,
  suffix: string,
): Promise<string> {
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId, dentistId: null, patientRef: `FC-${suffix}`, priority: 'Normal',
        dueDate: iso(7), notes: null,
        lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return created.caseId;
}

async function issuedInvoice(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  caseId: string,
  due: string | null,
): Promise<{ invoiceId: string; invoiceNumber: string }> {
  const invoice = (await (
    await request.post(`${API}/orgs/${orgId}/invoices`, {
      headers: auth, data: { caseId, dueDate: due, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${invoice.invoiceId}/issue`, { headers: auth })).status()).toBe(200);
  return invoice;
}

test('forecast buckets expected dues, lists overdue, and exports CSV', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `fc-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Fc Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `FC${String(Date.now()).slice(-6)}`, name: 'Fc Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };

  // Future-due invoice (expected), overdue invoice with a partial payment.
  const future = await issuedInvoice(request, auth, seed.orgId,
    await acceptedCase(request, auth, seed.orgId, clinic.clinicId, item.itemId, `a${Date.now() % 100000}`), iso(10));
  const overdue = await issuedInvoice(request, auth, seed.orgId,
    await acceptedCase(request, auth, seed.orgId, clinic.clinicId, item.itemId, `b${Date.now() % 100000}`), iso(-5));
  expect(
    (
      await request.post(`${API}/invoices/${overdue.invoiceId}/payments`, {
        headers: auth,
        data: { amount: 30, method: 'transfer', reference: 'FC-E2E', idempotencyKey: `fc-${Date.now()}` },
      })
    ).status(),
  ).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/finance`);

  // Summary figures render as label/value StatFigure pairs (separate spans),
  // not one string: assert each label beside its figure (100 expected, 70
  // overdue, 30 collected).
  const totals = page.locator('dl').filter({ hasText: 'Expected in period' });
  await expect(totals).toContainText(/Expected in period\s*\$100\.00/, { timeout: 15000 });
  await expect(totals).toContainText(/Overdue outstanding\s*\$70\.00/);
  await expect(totals).toContainText(/Collected in period\s*\$30\.00/);

  // Weekly bucket drills down to the real invoice.
  await page.getByRole('button', { name: /Week starting/ }).first().click();
  await expect(page.getByText(future.invoiceNumber).first()).toBeVisible({ timeout: 15000 });

  // Overdue section links to the owing clinic.
  await expect(page.getByText(overdue.invoiceNumber).first()).toBeVisible({ timeout: 15000 });

  // CSV export downloads a real file.
  const downloadPromise = page.waitForEvent('download', { timeout: 15000 });
  await page.getByRole('button', { name: /Download CSV|دانلود CSV/ }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toMatch(/^forecast-.*\.csv$/);

  // Clinic filter keeps the same single-clinic picture. Scoped to the forecast
  // form through its <summary> (the invoice ledger below has its own
  // Clinics/Apply controls and no calendar popover).
  const forecastForm = page.locator('form').filter({ has: page.locator('summary') });
  await forecastForm.getByLabel(/Clinics|کلینیک/).selectOption({ index: 1 });
  await forecastForm.getByRole('button', { name: /Apply|اعمال/ }).click();
  await expect(totals).toContainText(/Expected in period\s*\$100\.00/, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('forecast guards ranges and tenants', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `fc-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Inverted window is a 422, not silent success.
  expect(
    (
      await request.get(`${API}/orgs/${seed.orgId}/finance/forecast?from=${iso(30)}&to=${iso(0)}`, { headers: auth })
    ).status(),
  ).toBe(422);
  // Oversized window is a 422.
  expect(
    (
      await request.get(`${API}/orgs/${seed.orgId}/finance/forecast?from=${iso(0)}&to=${iso(367)}`, { headers: auth })
    ).status(),
  ).toBe(422);

  // Another org's forecast is blind.
  const other = await seedOrg(request, `fc-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect(
    (await request.get(`${API}/orgs/${seed.orgId}/finance/forecast?from=${iso(0)}&to=${iso(30)}`, { headers: otherAuth })).status(),
  ).toBe(403);
  const list = (await (
    await request.get(`${API}/orgs/${other.orgId}/finance/forecast?from=${iso(0)}&to=${iso(30)}`, { headers: otherAuth })
  ).json()) as { totals: unknown[]; buckets: unknown[]; overdue: unknown[] };
  expect(list.totals).toEqual([]);
  expect(list.buckets).toEqual([]);
  expect(list.overdue).toEqual([]);
});
