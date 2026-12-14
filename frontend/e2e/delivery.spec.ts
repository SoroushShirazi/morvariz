// G36 delivery journey through the real UI + API (Test DB): completed case →
// draft → ready → handover → delivered with proof; failed/returned paths with
// reasons; non-completed cases cannot ship; cross-org shipments are blind.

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

async function completedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
): Promise<{ caseId: string; caseNumber: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: { name: `Ship Clinic ${suffix}`, contactName: null, email: null, phone: null, address: '9 Lab Rd', preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: { code: `SH${suffix}`, name: 'Ship Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `SHP-${suffix}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  for (const step of ['submit', 'accept']) {
    expect(await (await request.post(`${API}/cases/${created.caseId}/${step}`, { headers: auth })).status()).toBe(200);
  }

  // Physical dispatch requires an approved quality release (Phase 35). Seed
  // the real inspection -> review -> release chain; a zero-evidence Pass is
  // not valid, so record one observation first.
  const inspection = await request.post(`${API}/cases/${created.caseId}/inspections`, {
    headers: auth,
    data: {
      taskId: null, verdict: 'Pass', reason: 'E2E final conformity check',
      templateId: null, templateRevisionNumber: null,
    },
  });
  expect(inspection.status()).toBe(201);
  const inspectionId = ((await inspection.json()) as { inspectionId: string }).inspectionId;
  expect((await request.post(`${API}/cases/${created.caseId}/inspections/${inspectionId}/observations`, {
    headers: auth,
    data: {
      item: 'final-conformity', observedValue: 'Visual and dimensional check complete', unit: null,
      reference: 'E2E synthetic fixture — not a laboratory requirement', result: 'Pass', evidenceAssetId: null,
    },
  })).status()).toBe(201);
  expect((await request.post(`${API}/quality/inspections/${inspectionId}/review`, {
    headers: auth,
    data: { decision: 'Approve', note: 'Independent review: result and evidence verified.' },
  })).status()).toBe(200);
  const release = await request.post(`${API}/cases/${created.caseId}/quality-releases`, {
    headers: auth, data: { note: 'E2E release request' },
  });
  expect(release.status()).toBe(201);
  const releaseId = ((await release.json()) as { releaseId: string }).releaseId;
  expect((await request.post(`${API}/quality/releases/${releaseId}/decision`, {
    headers: auth,
    data: { decision: 'Approve', note: 'E2E release approved' },
  })).status()).toBe(200);

  expect((await request.post(`${API}/cases/${created.caseId}/complete`, { headers: auth })).status()).toBe(200);
  const fetched = (await (
    await request.get(`${API}/cases/${created.caseId}`, { headers: auth })
  ).json()) as { caseNumber: string };
  return { caseId: created.caseId, caseNumber: fetched.caseNumber };
}

test('Journey D: draft, ready, handover, delivered with proof', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `shipe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await completedCase(request, auth, seed.orgId, `d${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const shipping = page.locator('section', {
    has: page.getByRole('heading', { name: /مرسوله|Shipments|الشحنات|Sendungen/ }),
  });
  await expect(shipping.getByText(/No shipments yet|هنوز مرسوله/)).toBeVisible({ timeout: 15000 });

  await shipping.getByRole('button', { name: /New shipment|مرسوله جدید/ }).click();
  await expect(shipping.getByText('Draft', { exact: true })).toBeVisible({ timeout: 15000 });

  await shipping.getByRole('button', { name: /Mark ready|آماده ارسال/ }).click();
  const readyDialog = page.getByRole('dialog');
  await expect(readyDialog).toBeVisible({ timeout: 15000 });
  await readyDialog.getByRole('button', { name: /Mark ready|آماده ارسال/ }).click();
  await expect(shipping.getByText('Ready', { exact: true })).toBeVisible({ timeout: 15000 });

  await shipping.getByRole('button', { name: /Hand over|تحویل به پیک/ }).click();
  const handover = page.getByRole('dialog');
  await expect(handover).toBeVisible({ timeout: 15000 });
  await handover.getByLabel(/Tracking reference|کد پیگیری/).fill('TRK-E2E-1');
  await handover.getByRole('button', { name: /Hand over|تحویل به پیک/ }).click();
  await expect(shipping.getByText('Handed over', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(shipping.getByText('TRK-E2E-1')).toBeVisible();

  await shipping.getByRole('button', { name: /Record delivery|ثبت تحویل/ }).click();
  const deliver = page.getByRole('dialog');
  await expect(deliver).toBeVisible({ timeout: 15000 });
  await deliver.getByLabel(/Receiver name|نام تحویل/).fill('Front Desk');
  await deliver.getByLabel(/Proof note|یادداشت رسید/).fill('Box intact');
  await deliver.getByRole('button', { name: /Record delivery|ثبت تحویل/ }).click();
  await expect(shipping.getByText('Delivered', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(shipping.getByText('Front Desk')).toBeVisible();

  // Shipments list shows the record with working filters (pill buttons apply instantly to the URL).
  await page.goto(`/org/${seed.orgId}/shipments`);
  await expect(page.getByText('TRK-E2E-1')).toBeVisible({ timeout: 15000 });
  await page.getByRole('group', { name: 'Status' }).getByRole('button', { name: 'Delivered' }).click();
  await expect(page).toHaveURL(/status=Delivered/, { timeout: 15000 });
  await expect(page.getByText('TRK-E2E-1')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey D: failed and returned paths; draft-only cases cannot ship', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `shipe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await completedCase(request, auth, seed.orgId, `f${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const shipping = page.locator('section', {
    has: page.getByRole('heading', { name: /مرسوله|Shipments|الشحنات|Sendungen/ }),
  });
  await shipping.getByRole('button', { name: /New shipment|مرسوله جدید/ }).click();
  await expect(shipping.getByText('Draft', { exact: true })).toBeVisible({ timeout: 15000 });
  await shipping.getByRole('button', { name: /Mark ready|آماده ارسال/ }).click();
  await page.getByRole('dialog').getByRole('button', { name: /Mark ready|آماده ارسال/ }).click();
  await shipping.getByRole('button', { name: /Hand over|تحویل به پیک/ }).click();
  await page.getByRole('dialog').getByRole('button', { name: /Hand over|تحویل به پیک/ }).click();
  await expect(shipping.getByText('Handed over', { exact: true })).toBeVisible({ timeout: 15000 });

  await shipping.getByRole('button', { name: /Record failure|ثبت ناموفق/ }).click();
  const fail = page.getByRole('dialog');
  await fail.getByLabel(/Failure reason/).fill('Nobody answered');
  await fail.getByRole('button', { name: /Record failure|ثبت ناموفق/ }).click();
  await expect(shipping.getByText('Failed', { exact: true })).toBeVisible({ timeout: 15000 });

  await shipping.getByRole('button', { name: /Record return|ثبت بازگشت/ }).click();
  const ret = page.getByRole('dialog');
  await ret.getByLabel(/Return reason/).fill('Parcel came back');
  await ret.getByRole('button', { name: /Record return|ثبت بازگشت/ }).click();
  await expect(shipping.getByText('Returned', { exact: true })).toBeVisible({ timeout: 15000 });

  // A non-completed case explains why shipping is unavailable (no silent absence).
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Draft Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `DR${String(Date.now()).slice(-6)}`, name: 'Draft Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const draftCase = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `DRAFT-${Date.now()}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  await page.goto(`/org/${seed.orgId}/cases/${draftCase.caseId}`);
  const draftShipping = page.locator('section', {
    has: page.getByRole('heading', { name: /مرسوله|Shipments|الشحنات|Sendungen/ }),
  });
  await expect(draftShipping.getByText(/Only completed cases can ship/)).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey D: duplicate draft reports live-exists and auto-refreshes', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `shipe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await completedCase(request, auth, seed.orgId, `l${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // First draft via the API.
  const first = await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId } });
  expect(first.status()).toBe(201);
  const created = (await first.json()) as { shipmentId: string; shipmentNumber: string };
  expect(created.shipmentNumber).toMatch(/^SHP-/);

  // A second draft for the same case is a live conflict carrying the winner's
  // number and status (UX_Shipment_Org_Case_Live), never a silent duplicate.
  const dup = await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId } });
  expect(dup.status()).toBe(409);
  const problem = (await dup.json()) as { detail?: string; title?: string; code?: string };
  expect(problem.code).toBe('conflict');
  const detail = `${problem.detail ?? ''} ${problem.title ?? ''}`;
  expect(detail).toContain('already has live shipment');
  expect(detail).toContain('Resolve it first');
  expect(detail).toContain(created.shipmentNumber);

  // The case page picks up the live row created elsewhere (no stale empty state).
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const shipping = page.locator('section', {
    has: page.getByRole('heading', { name: /مرسوله|Shipments|الشحنات|Sendungen/ }),
  });
  await expect(shipping.getByText(created.shipmentNumber)).toBeVisible({ timeout: 15000 });

  // A duplicate New shipment from the UI resolves the same way: the list
  // refreshes to the live row and announces it via the live region.
  await shipping.getByRole('button', { name: /New shipment|مرسوله جدید/ }).click();
  await expect(shipping.getByText(/just created|no need to retry/i)).toBeVisible({ timeout: 15000 });
  await expect(shipping.getByText(/refreshed/i).first()).toBeVisible({ timeout: 15000 });
  await expect(shipping.getByText(created.shipmentNumber)).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey D: cross-org shipments are blind', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `shipe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await completedCase(request, auth, seed.orgId, `x${Date.now() % 100000}`);
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/shipments`, { headers: auth, data: { caseId } })
  ).json()) as { shipmentId: string };
  expect(created.shipmentId).toBeTruthy();

  const other = await seedOrg(request, `shipe2e-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/shipments/${created.shipmentId}`, { headers: otherAuth })).status()).toBe(404);
  expect(
    (await request.post(`${API}/shipments/${created.shipmentId}/ready`, { headers: otherAuth })).status(),
  ).toBe(404);
  const list = (await (
    await request.get(`${API}/orgs/${other.orgId}/shipments`, { headers: otherAuth })
  ).json()) as { items: unknown[]; total: number };
  expect(list.total).toBe(0);
});
