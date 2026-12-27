// Billing cross-module journey through the real API + real UI (Test DB):
// intake → accepted case → invoice → issue → partial + full payment (live
// balances) → shipment → handover → delivered with proof → printable PDF
// downloaded through the UI, plus a cross-org blind-denial negative.
// No mocks: every step hits the running API and persists in SQL Server.

import { expect, test } from './error-telemetry';
import { approveQualityRelease, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  expect(login.ok(), 'org login').toBe(true);
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('billing journey: case to cash to proof of delivery with printable PDF', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `billj-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const suffix = `bj${Date.now() % 100000}`;

  // 1-2. Intake: clinic + catalog item (150 USD) + case with 2 units.
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Bill Clinic ${suffix}`, contactName: null, email: null, phone: null, address: '1 Lab Rd', preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `BJ${suffix}`, name: 'Bill Crown', category: 'Crown', unit: 'unit', basePrice: 150, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `BJP-${suffix}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 2, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  for (const step of ['submit', 'accept']) {
    expect(await (await request.post(`${API}/cases/${created.caseId}/${step}`, { headers: auth })).status(), step,
    ).toBe(200);
  }
  await approveQualityRelease(request, auth, seed.orgId, created.caseId);
  expect(await (await request.post(`${API}/cases/${created.caseId}/complete`, { headers: auth })).status()).toBe(200);

  // 3. Invoice: 2 x 150 = 300, issued with a due date inside the forecast window.
  const due = new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10);
  const invoice = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth, data: { caseId: created.caseId, dueDate: due, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${invoice.invoiceId}/issue`, { headers: auth })).status()).toBe(200);
  const issued = (await (await request.get(`${API}/invoices/${invoice.invoiceId}`, { headers: auth })).json()) as {
    total: number; balance: number; status: string;
  };
  expect(issued.total).toBe(300);
  expect(issued.balance).toBe(300);
  expect(issued.status).toBe('Issued');

  // 4. Payments: 100 partial, then 200 to settle (idempotent keys).
  expect(await (await request.post(`${API}/invoices/${invoice.invoiceId}/payments`, {
    headers: auth, data: { amount: 100, method: 'transfer', reference: 'BILLJ-1', idempotencyKey: `billj-1-${suffix}` },
  })).status()).toBe(201);
  const mid = (await (await request.get(`${API}/invoices/${invoice.invoiceId}`, { headers: auth })).json()) as {
    balance: number; paidAmount: number; status: string;
  };
  expect(mid.balance).toBe(200);
  expect(mid.paidAmount).toBe(100);
  expect(mid.status).toBe('PartiallyPaid');

  // 5. The printable PDF downloads through the real UI with the invoice name.
  // (Partially paid + due in range ⇒ listed in its week bucket; paid invoices
  // are settled and leave the forecast, so the download happens pre-settle.)
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/finance`);
  await expect(page.getByRole('heading', { name: /Finance|مالی/ })).toBeVisible({ timeout: 15000 });
  // Week buckets render localized full dates ("Week starting March 1, 2026"),
  // never ISO strings — select by the week label, then drill into the invoice.
  const weekBtns = page.getByRole('button', { name: /Week starting|شروع هفته/ });
  await expect(weekBtns.first()).toBeVisible({ timeout: 15000 });
  for (const btn of await weekBtns.all()) {
    await btn.click();
    try {
      await page.getByText(invoice.invoiceNumber).first().waitFor({ timeout: 4000 });
      break;
    } catch {
      /* not this week — the next click auto-collapses it */
    }
  }
  await expect(page.getByText(invoice.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  const row = page.locator('li', { hasText: invoice.invoiceNumber }).first();
  const downloadPromise = page.waitForEvent('download');
  await row.getByRole('button', { name: /Invoice PDF|PDF/ }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toContain('.pdf');
  expect(await download.path()).not.toBeNull();

  // 6. Settle in full, then ship to proof of delivery.
  expect(await (await request.post(`${API}/invoices/${invoice.invoiceId}/payments`, {
    headers: auth, data: { amount: 200, method: 'transfer', reference: 'BILLJ-2', idempotencyKey: `billj-2-${suffix}` },
  })).status()).toBe(201);
  const settled = (await (await request.get(`${API}/invoices/${invoice.invoiceId}`, { headers: auth })).json()) as {
    balance: number; status: string;
  };
  expect(settled.balance).toBe(0);
  expect(settled.status).toBe('Paid');

  const shipment = (await (
    await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId: created.caseId } })
  ).json()) as { shipmentId: string };
  expect(await (await request.post(`${API}/shipments/${shipment.shipmentId}/ready`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/shipments/${shipment.shipmentId}/handover`, {
    headers: auth, data: { method: 'CourierManual', trackingRef: 'TRK-BILLJ-1' },
  })).status()).toBe(200);
  expect(await (await request.post(`${API}/shipments/${shipment.shipmentId}/deliver`, {
    headers: auth, data: { receiverName: 'Front Desk', proofNote: 'Box intact' },
  })).status()).toBe(200);
  const delivered = (await (await request.get(`${API}/shipments/${shipment.shipmentId}`, { headers: auth })).json()) as {
    status: string; receiverName: string;
  };
  expect(delivered.status).toBe('Delivered');
  expect(delivered.receiverName).toBe('Front Desk');

  // 7. Cross-org: the same invoice PDF and payment endpoints are blind 404s.
  const other = await seedOrg(request, `billj-b-${Date.now()}`);
  const otherAuth = { Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}` };
  expect((await request.get(`${API}/invoices/${invoice.invoiceId}/pdf`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.post(`${API}/invoices/${invoice.invoiceId}/payments`, {
    headers: otherAuth, data: { amount: 1, method: null, reference: null, idempotencyKey: null },
  })).status()).toBe(404);

  expect(errors, 'console pageerrors').toEqual([]);
});
