// G09-S2 design approvals through the real UI + API (Test DB): decisions bind
// exact versions, the pin is explicit (approve never pins), history survives
// resubmits, vague approves are 422, and unknown pins are blind 404s.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);


test('design approvals bind versions with an explicit pin', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `design-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Design Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `DSN${String(Date.now()).slice(-6)}`, name: 'Design Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `DSN-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;

  async function upload(name: string, buffer: Buffer, query: string) {
    const res = await request.post(`${API}/orgs/${seed.orgId}/files${query}`, {
      headers: auth,
      multipart: { file: { name, mimeType: 'image/png', buffer } },
    });
    expect(res.status()).toBe(201);
    return (await res.json()) as { assetId: string; version: number };
  }
  const v1 = await upload('design.png', PNG, `?caseId=${caseId}`);
  const pngV2 = Buffer.concat([PNG, Buffer.from([0x01])]);
  const v2 = await upload('design.png', pngV2, `?caseId=${caseId}&supersedesAssetId=${v1.assetId}`);

  // Vague approve (empty asset id) is 422; well-formed but unknown ids are blind 404s.
  expect((await request.post(`${API}/cases/${caseId}/approvals`, {
    headers: auth, data: { assetId: '00000000-0000-0000-0000-000000000000', decision: 'Approved', reason: 'Looks fine' },
  })).status()).toBe(422);
  expect((await request.post(`${API}/cases/${caseId}/approvals`, {
    headers: auth, data: { assetId: '11111111-1111-1111-1111-111111111111', decision: 'Approved', reason: 'Looks fine' },
  })).status()).toBe(404);
  expect((await request.post(`${API}/cases/${caseId}/approvals/pin`, {
    headers: auth, data: { approvalId: '22222222-2222-2222-2222-222222222222' },
  })).status()).toBe(404);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const approvals = page.locator('section', {
    has: page.getByRole('heading', { name: /Design approvals|تأییدهای طراحی/ }),
  });
  await expect(approvals.getByText('No design decisions recorded').first()).toBeVisible({ timeout: 15000 });

  // Approve v1 through the UI form.
  await approvals.getByLabel('Files').selectOption(v1.assetId);
  await approvals.getByLabel('Decision reason').fill('Margins look correct');
  await approvals.getByRole('button', { name: 'Record design decision' }).click();
  // History rows are `li` elements; the file picker options carry the same text.
  const row = (section: typeof approvals, text: string) =>
    section.locator('li').filter({ hasText: text });
  await expect(row(approvals, 'v1 — design.png')).toBeVisible({ timeout: 15000 });
  // Approving never pins: no banner, but a Pin button on the row.
  await expect(approvals.getByText('Pinned approval').first()).toHaveCount(0);
  await approvals.getByRole('button', { name: 'Pin', exact: true }).click();
  await expect(approvals.getByRole('button', { name: 'Unpin', exact: true })).toBeVisible({ timeout: 15000 });

  // Resubmit path: approving v2 keeps v1 history; the pin still points at v1.
  expect((await request.post(`${API}/cases/${caseId}/approvals`, {
    headers: auth, data: { assetId: v2.assetId, decision: 'Approved', reason: 'Updated shade file' },
  })).status()).toBe(201);
  await page.reload();
  const reloaded = page.locator('section', {
    has: page.getByRole('heading', { name: /Design approvals|تأییدهای طراحی/ }),
  });
  await expect(row(reloaded, 'v2 — design.png')).toBeVisible({ timeout: 15000 });
  await expect(row(reloaded, 'v1 — design.png')).toBeVisible({ timeout: 15000 });
  // The pin still points at v1 after the resubmit.
  await expect(reloaded.getByText('Pinned approval').first()).toBeVisible({ timeout: 15000 });
  // Move the pin to v2, then clear it.
  await reloaded.getByRole('button', { name: 'Pin', exact: true }).click();
  await expect(reloaded.getByText('Pinned approval').first()).toBeVisible({ timeout: 15000 });
  await reloaded.getByRole('button', { name: 'Unpin', exact: true }).click();
  await expect(reloaded.getByText('Pinned approval')).toHaveCount(0);
  await expect(reloaded.getByRole('button', { name: 'Unpin', exact: true })).toHaveCount(0);
  await expect(row(reloaded, 'v1 — design.png')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('revision requests anchor versions with a terminal lifecycle', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `review-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Review Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `REV${String(Date.now()).slice(-6)}`, name: 'Review Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `REV-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;

  async function upload(name: string, buffer: Buffer, query: string) {
    const res = await request.post(`${API}/orgs/${seed.orgId}/files${query}`, {
      headers: auth,
      multipart: { file: { name, mimeType: 'image/png', buffer } },
    });
    expect(res.status()).toBe(201);
    return (await res.json()) as { assetId: string; version: number };
  }
  const v1 = await upload('review.png', PNG, `?caseId=${caseId}`);

  // Vague request is 422; create + terminal lifecycle through the API.
  expect((await request.post(`${API}/cases/${caseId}/revision-requests`, {
    headers: auth, data: { assetId: '00000000-0000-0000-0000-000000000000', body: 'Fix it' },
  })).status()).toBe(422);
  const created = await request.post(`${API}/cases/${caseId}/revision-requests`, {
    headers: auth, data: { assetId: v1.assetId, body: 'Please re-check the margin' },
  });
  expect(created.status()).toBe(201);
  const reqId = ((await created.json()) as { requestId: string }).requestId;
  expect((await request.post(`${API}/cases/${caseId}/revision-requests/${reqId}/resolve`, {
    headers: auth, data: { resolutionNote: 'ok' },
  })).status()).toBe(422);
  expect((await request.post(`${API}/cases/${caseId}/revision-requests/${reqId}/resolve`, {
    headers: auth, data: { resolutionNote: 'Margin corrected and verified' },
  })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${caseId}/revision-requests/${reqId}/reject`, {
    headers: auth, data: { resolutionNote: 'Changed mind here' },
  })).status()).toBe(409);

  // UI: second request through the form, rejected through the dialog.
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const reviews = page.locator('section', {
    has: page.getByRole('heading', { name: /Review requests/ }),
  });
  const reviewRow = (text: string) => reviews.locator('li').filter({ hasText: text });
  await reviews.getByLabel('Files').selectOption(v1.assetId);
  await reviews.getByLabel('Request text').fill('Shade looks off as well');
  await reviews.getByRole('button', { name: 'Request a revision' }).click();
  await expect(reviewRow('Shade looks off as well')).toBeVisible({ timeout: 15000 });
  await expect(reviewRow('Shade looks off as well').getByText('Open', { exact: true })).toBeVisible({ timeout: 15000 });
  await reviewRow('Shade looks off as well').getByRole('button', { name: 'Reject', exact: true }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByLabel('Resolution note').fill('Shade is within tolerance');
  await dialog.getByRole('button', { name: 'Reject', exact: true }).click();
  await expect(reviewRow('Shade looks off as well').getByText('Rejected', { exact: true })).toBeVisible({ timeout: 15000 });
  // Terminal: no action buttons remain on the closed row.
  await expect(reviewRow('Shade looks off as well').getByRole('button')).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
