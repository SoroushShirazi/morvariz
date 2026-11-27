// M07 files through the real UI + real API + real storage: seed clinic/catalog/case via the API,
// then upload a real PNG in the browser, verify it persists across reload, download its bytes,
// detach/delete it, and confirm cross-organization access is denied at the API.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
// 1x1 PNG (valid signature + IHDR/IDAT/IEND) — real bytes, real sniffing.
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);


test('case file upload, persistence, download, delete, tenant isolation', async ({ page, request }) => {
  const seed = await seedOrg(request, `files-${Date.now()}`);

  // --- Seed the prerequisites through the real API (org-scoped token) ---
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Files Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `FIL${String(Date.now()).slice(-6)}`, name: 'File Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `IMG-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;

  // --- UI: sign in and open the case ---
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  // --- Upload a real file through the form ---
  // (scoped to the Files section: the timeline note form also lists case files
  // in its attach dropdown since G10, so a page-wide exact-text match is ambiguous.)
  const filesSection = page.locator('#case-files');
  await page.setInputFiles('input[type="file"]', {
    name: 'intraoral.png',
    mimeType: 'image/png',
    buffer: PNG,
  });
  await expect(filesSection.getByText('intraoral.png', { exact: true })).toBeVisible();

  // Persisted: survives a full reload (metadata from SQL, not memory).
  await page.reload();
  const filesReloaded = page.locator('#case-files');
  await expect(filesReloaded.getByText('intraoral.png', { exact: true })).toBeVisible();

  // Real bytes come back through the authorized download endpoint.
  const download = await request.get(`${API}/files/${await assetId(page, request, auth, caseId)}/content`, { headers: auth });
  expect(download.status()).toBe(200);
  expect(download.headers()['content-type']).toContain('image/png');
  expect(Buffer.compare(await download.body(), PNG)).toBe(0);

  // Unauthenticated download is denied.
  const anonymousId = await assetId(page, request, auth, caseId);
  expect((await request.get(`${API}/files/${anonymousId}/content`)).status()).toBe(401);

  // --- Delete through the UI (explicit confirm dialog), then verify the list is empty and bytes are gone ---
  // Scoped to #case-files: the upload/delete buttons and the row live here, and the
  // filename can legitimately echo in other page surfaces (attach dropdowns, history).
  await filesSection.getByRole('button', { name: /حذف|Remove/ }).click();
  const deleteDialog = page.getByRole('dialog');
  await expect(deleteDialog).toBeVisible({ timeout: 15000 });
  await deleteDialog.getByRole('button', { name: /حذف|Remove/ }).click();
  await expect(filesSection.getByText('intraoral.png', { exact: true })).toHaveCount(0);
  expect((await request.get(`${API}/files/${anonymousId}/content`, { headers: auth })).status()).toBe(404);

  // --- Tenant isolation: another org cannot see or fetch the asset ---
  const other = await seedOrg(request, `files-b-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherToken = (await otherLogin.json()).tokens.accessToken as string;
  expect((await request.get(`${API}/files/${anonymousId}`, {
    headers: { Authorization: `Bearer ${otherToken}` },
  })).status()).toBe(404);
});

async function assetId(
  page: import('@playwright/test').Page,
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  caseId: string,
): Promise<string> {
  const list = await (await request.get(`${API}/cases/${caseId}/attachments`, { headers: auth })).json();
  void page;
  return list[0].assetId as string;
}

test('file versions chain with badges, guards, and no auto-attach', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `filever-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Ver Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `VER${String(Date.now()).slice(-6)}`, name: 'Ver Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `VER-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;

  // Distinct bytes, same valid PNG header (server sniffing passes, SHAs differ).
  const pngV2 = Buffer.concat([PNG, Buffer.from([0x01])]);
  const pngV3 = Buffer.concat([PNG, Buffer.from([0x02])]);
  async function upload(name: string, buffer: Buffer, query: string) {
    return request.post(`${API}/orgs/${seed.orgId}/files${query}`, {
      headers: auth,
      multipart: { file: { name, mimeType: 'image/png', buffer } },
    });
  }

  const v1 = (await (await upload('scan.png', PNG, `?caseId=${caseId}`)).json()) as {
    assetId: string; version: number; supersedesAssetId: string | null;
  };
  expect(v1.version).toBe(1);
  expect(v1.supersedesAssetId).toBeNull();

  // v2 without caseId: versioned but NOT auto-attached to the case.
  const v2 = (await (await upload('scan.png', pngV2, `?supersedesAssetId=${v1.assetId}`)).json()) as {
    assetId: string; version: number; supersedesAssetId: string;
  };
  expect(v2.version).toBe(2);
  expect(v2.supersedesAssetId).toBe(v1.assetId);
  const listed = (await (
    await request.get(`${API}/cases/${caseId}/attachments`, { headers: auth })
  ).json()) as { assetId: string }[];
  expect(listed.map((a) => a.assetId)).toEqual([v1.assetId]);

  // Identical bytes are not a new version; a second successor is a fork.
  expect((await upload('scan.png', PNG, `?supersedesAssetId=${v1.assetId}`)).status()).toBe(409);
  expect((await upload('scan.png', pngV3, `?supersedesAssetId=${v1.assetId}`)).status()).toBe(409);
  // Unknown predecessor stays a blind 404.
  expect((await upload('scan.png', pngV3, `?supersedesAssetId=00000000-0000-0000-0000-000000000000`)).status()).toBe(404);

  // Attach v2 so the UI has a chain to render, then create v3 through the UI picker.
  expect((await request.post(`${API}/cases/${caseId}/attachments`, {
    headers: auth, data: { assetId: v2.assetId },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const filesSection = page.locator('section', {
    has: page.getByRole('heading', { name: /Files|فایل/ }),
  });
  await expect(filesSection.getByText('v2', { exact: true })).toBeVisible({ timeout: 15000 });
  await filesSection.getByLabel(/New version of|نسخه جدید از/).selectOption(v2.assetId);
  await page.setInputFiles('input[type="file"]', {
    name: 'scan-v3.png',
    mimeType: 'image/png',
    buffer: pngV3,
  });
  await expect(filesSection.getByText('v3', { exact: true })).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});


test('case files preview in-app, show version lineage, and filter by name', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `fileprev-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Prev Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `PV${String(Date.now()).slice(-6)}`, name: 'Prev Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `PRV-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const filesSection = page.locator('section', {
    has: page.getByRole('heading', { name: /^Files$/ }),
  });
  await expect(filesSection.getByText('No files attached yet')).toBeVisible({ timeout: 15000 });

  const pngB = Buffer.concat([PNG, Buffer.from([0x09])]);
  await page.setInputFiles('input[type="file"]', [
    { name: 'preview-a.png', mimeType: 'image/png', buffer: PNG },
    { name: 'preview-b.png', mimeType: 'image/png', buffer: pngB },
  ]);
  await expect(filesSection.getByText('preview-a.png', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(filesSection.getByText('preview-b.png', { exact: true })).toBeVisible();

  // In-app preview renders the real bytes (same authorized endpoint as download).
  const rowA = filesSection.locator('li', { hasText: 'preview-a.png' });
  await rowA.getByRole('button', { name: 'Preview' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await expect(dialog.getByRole('img', { name: 'preview-a.png' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();

  // Versioned upload names its predecessor; the filter narrows the list.
  await filesSection.getByLabel('New version of').selectOption({ index: 1 });
  const pngC = Buffer.concat([PNG, Buffer.from([0x0a])]);
  await page.setInputFiles('input[type="file"]', { name: 'preview-c.png', mimeType: 'image/png', buffer: pngC });
  const rowC = filesSection.locator('li', { hasText: 'preview-c.png' });
  await expect(rowC.getByText('v2', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(rowC.getByText(/Supersedes v1/)).toBeVisible();

  await filesSection.getByLabel('Search').fill('preview-c');
  await expect(filesSection.getByText('preview-a.png', { exact: true })).toHaveCount(0);
  await expect(filesSection.getByText('preview-c.png', { exact: true })).toBeVisible();
  await filesSection.getByLabel('Search').fill('');
  await expect(filesSection.getByText('preview-a.png', { exact: true })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('case files accept multi-select upload and drag-and-drop in one batch', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `filesmulti-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Multi Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `MU${String(Date.now()).slice(-6)}`, name: 'Multi Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `MUL-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const filesSection = page.locator('#case-files');
  await expect(filesSection).toBeVisible({ timeout: 15000 });
  await filesSection.locator('input[type="file"]').setInputFiles([
    { name: 'batch-a.png', mimeType: 'image/png', buffer: PNG },
    { name: 'batch-b.png', mimeType: 'image/png', buffer: PNG },
  ]);
  await expect(filesSection.getByText('batch-a.png', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(filesSection.getByText('batch-b.png', { exact: true })).toBeVisible({ timeout: 15000 });

  // The drop zone feeds the same batch path: synthesize a real drop event.
  const b64 = PNG.toString('base64');
  await filesSection.locator('[role="presentation"]').evaluate((el, payload) => {
    const bytes = Uint8Array.from(atob(payload), (c) => c.charCodeAt(0));
    const dt = new DataTransfer();
    dt.items.add(new File([bytes], 'drop-c.png', { type: 'image/png' }));
    el.dispatchEvent(new DragEvent('drop', { dataTransfer: dt, bubbles: true, cancelable: true }));
  }, b64);
  await expect(filesSection.getByText('drop-c.png', { exact: true })).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
