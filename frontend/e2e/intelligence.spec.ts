// G38 clinic relationship intelligence through the real UI + API (Test DB):
// case/delivery/feedback/financial figures aggregate from real records with
// working drill-down links; cross-org access is blind. No scores are invented —
// every figure traces to a seeded record.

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
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

function iso(daysFromNow: number): string {
  return new Date(Date.now() + daysFromNow * 86400000).toISOString().slice(0, 10);
}

test('clinic intelligence aggregates cases, deliveries, feedback, and balance', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rel-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Rel Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `RL${String(Date.now()).slice(-6)}`, name: 'Rel Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const mkCase = async (suffix: string) => {
    const created = (await (
      await request.post(`${API}/orgs/${seed.orgId}/cases`, {
        headers: auth,
        data: {
          clinicId: clinic.clinicId, dentistId: null, patientRef: `REL-${suffix}`, priority: 'Normal',
          dueDate: iso(7), notes: null,
          lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
        },
      })
    ).json()) as { caseId: string };
    expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
    expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
    return created.caseId;
  };
  const openId = await mkCase(`o${Date.now() % 100000}`);
  const doneId = await mkCase(`d${Date.now() % 100000}`);
  await approveQualityRelease(request, auth, seed.orgId, doneId);
  expect(await (await request.post(`${API}/cases/${doneId}/complete`, { headers: auth })).status()).toBe(200);
  const failId = await mkCase(`f${Date.now() % 100000}`);
  await approveQualityRelease(request, auth, seed.orgId, failId);
  expect(await (await request.post(`${API}/cases/${failId}/complete`, { headers: auth })).status()).toBe(200);

  // On-time delivery + 5-star feedback on the completed case.
  const draft = (await (
    await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId: doneId } })
  ).json()) as { shipmentId: string };
  expect(await (await request.post(`${API}/shipments/${draft.shipmentId}/ready`, { headers: auth })).status()).toBe(200);
  expect(
    await (await request.post(`${API}/shipments/${draft.shipmentId}/handover`, { headers: auth, data: { method: 'Pickup', trackingRef: null } })).status(),
  ).toBe(200);
  expect(
    await (await request.post(`${API}/shipments/${draft.shipmentId}/deliver`, { headers: auth, data: { receiverName: 'Front Desk', proofNote: null } })).status(),
  ).toBe(200);
  expect(
    (await request.post(`${API}/cases/${doneId}/feedback`, { headers: auth, data: { shipmentId: draft.shipmentId, score: 5, comment: 'Perfect fit' } })).status(),
  ).toBe(201);
  expect(
    (await request.post(`${API}/cases/${openId}/feedback`, { headers: auth, data: { shipmentId: null, score: 2, comment: 'Shade off' } })).status(),
  ).toBe(201);

  // Failed delivery + overdue balance on the other completed case.
  const draft2 = (await (
    await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId: failId } })
  ).json()) as { shipmentId: string };
  expect(await (await request.post(`${API}/shipments/${draft2.shipmentId}/ready`, { headers: auth })).status()).toBe(200);
  expect(
    await (await request.post(`${API}/shipments/${draft2.shipmentId}/handover`, { headers: auth, data: { method: 'Pickup', trackingRef: null } })).status(),
  ).toBe(200);
  expect(
    await (await request.post(`${API}/shipments/${draft2.shipmentId}/fail`, { headers: auth, data: { reason: 'Nobody answered' } })).status(),
  ).toBe(200);
  const future = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, { headers: auth, data: { caseId: doneId, dueDate: iso(10), discountAmount: 0 } })
  ).json()) as { invoiceId: string };
  expect(await (await request.post(`${API}/invoices/${future.invoiceId}/issue`, { headers: auth })).status()).toBe(200);
  const overdueInv = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, { headers: auth, data: { caseId: failId, dueDate: iso(-5), discountAmount: 0 } })
  ).json()) as { invoiceId: string };
  expect(await (await request.post(`${API}/invoices/${overdueInv.invoiceId}/issue`, { headers: auth })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/clinics/${clinic.clinicId}`);
  const intel = page.locator('section', {
    has: page.getByRole('heading', { name: /Relationship|ارتباط/ }),
  });
  await expect(intel.getByText(/Open cases: 1/)).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText(/Completed cases: 2/)).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText('3.5')).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText(/Total outstanding: \$200\.00/)).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText(/Overdue: \$100\.00/)).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText(/Failed deliveries|تحویل‌های ناموفق/)).toBeVisible({ timeout: 15000 });
  await expect(intel.getByText(/Unhappy customers|مشتریان ناراضی/)).toBeVisible({ timeout: 15000 });

  // Drill-down reaches the real case list.
  await intel.getByRole('link', { name: /View all|مشاهده/ }).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases`), { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('clinic intelligence is blind across orgs', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rel-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Rel Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };

  const other = await seedOrg(request, `rel-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/clinics/${clinic.clinicId}/intelligence`, { headers: otherAuth })).status()).toBe(404);
});
