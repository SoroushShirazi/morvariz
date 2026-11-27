// MP15 visual evidence. Real app, isolated Test stack, synthetic/repo sample only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';
import { readFileSync } from 'node:fs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/precision-measurement/evidence';
const TEETH = readFileSync('public/models/bodyParts3D-teeth.stl');

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Precision workspace evidence is captured in the desktop viewport.');

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${s.orgId}/clinics`, {
    headers: auth,
    data: { name: `PM Evidence ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${s.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `PE${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${s.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PM15-EV-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/cases/${caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${caseId}/accept`, { headers: auth });
  const up = await request.post(`${API}/orgs/${s.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'bodyParts3D-teeth.stl', mimeType: 'model/stl', buffer: TEETH } },
  });
  const asset = await up.json();
  return { s, auth, caseId, assetId: asset.assetId as string };
}

async function open(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>, lang = 'en') {
  await page.addInitScript((language) => localStorage.setItem('dl.lang', language), lang);
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/cases/${seeded.caseId}/measure/${seeded.assetId}`);
  await expect(page.getByRole('heading', { name: lang === 'fa' ? 'اندازه‌گیری دقیق' : 'Precision measurement' })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
}

async function pick(page: import('@playwright/test').Page, fx: number, fy: number) {
  const canvas = page.locator('canvas').first();
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  if (!box) throw new Error('canvas not visible');
  await page.mouse.click(box.x + box.width * fx, box.y + box.height * fy);
}

async function createViaApi(
  request: import('@playwright/test').APIRequestContext,
  seeded: Awaited<ReturnType<typeof seed>>, body: unknown,
) {
  const r = await request.post(`${API}/cases/${seeded.caseId}/precision-measurements`, { headers: seeded.auth, data: body });
  expect(r.ok()).toBeTruthy();
  return r.json();
}

test('mp15 evidence: distance, angle, bounds, provenance, comparison, section', async ({ page, request }) => {
  const seeded = await seed(request, `mp15ev-${Date.now()}`);
  await open(page, seeded);
  await page.screenshot({ path: `${EVIDENCE}/pm-overview-desktop-en.png` });

  // Real raycast picks; capture the in-progress distance before saving.
  await page.getByRole('button', { name: 'Point-to-point distance' }).click();
  await pick(page, 0.5, 0.5);
  await pick(page, 0.56, 0.54);
  await expect(page.getByRole('button', { name: 'Save measurement' })).toBeEnabled({ timeout: 15000 });
  await page.getByLabel('Name').fill('Arch span');
  await page.getByLabel('Feature key').fill('arch-span');
  await page.locator('canvas').first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-live-distance-overlay-desktop-en.png` });
  await page.getByRole('button', { name: 'Save measurement' }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-live-distance-desktop-en.png` });
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByRole('button', { name: /Arch span/ })).toBeVisible({ timeout: 20000 });

  const list = await (await request.get(`${API}/cases/${seeded.caseId}/precision-measurements?assetId=${seeded.assetId}`, { headers: seeded.auth })).json();
  const anchors = list.measurements[0].anchors as { x: number; y: number; z: number }[];
  const [a, b] = anchors;
  await createViaApi(request, seeded, {
    type: 'distance', assetId: seeded.assetId, name: 'Arch span (review)', note: 'Second reading for comparison.',
    featureKey: 'arch-span', tooth: '11', anchors: [a, { x: b.x + 0.4, y: b.y, z: b.z }],
  });
  await createViaApi(request, seeded, {
    type: 'angle', assetId: seeded.assetId, name: 'Cusp angle', note: 'Three surface references.',
    featureKey: null, tooth: '11', anchors: [a, b, { x: b.x + 2, y: b.y + 2, z: b.z + 2 }],
  });
  await createViaApi(request, seeded, {
    type: 'bounds', assetId: seeded.assetId, name: 'Mesh bounds', note: null, featureKey: null, tooth: null, anchors: [],
  });

  await page.reload();
  await expect(page.getByRole('heading', { name: 'Precision measurement' })).toBeVisible();
  await page.getByRole('button', { name: /Cusp angle/ }).click();
  await page.getByText('Provenance and method').evaluate((el) => el.scrollIntoView({ block: 'start' }));
  await page.screenshot({ path: `${EVIDENCE}/pm-provenance-desktop-en.png` });

  await page.getByRole('button', { name: /Mesh bounds/ }).click();
  await page.getByText('Bounding dimensions').first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-bounds-desktop-en.png` });

  await page.getByRole('button', { name: 'Surface distance' }).click();
  await pick(page, 0.5, 0.5);
  await pick(page, 0.58, 0.56);
  await expect(page.getByText(/Shortest path on the welded mesh vertex graph/)).toBeVisible({ timeout: 20000 });
  await page.getByLabel('Name').first().fill('Surface span');
  await page.screenshot({ path: `${EVIDENCE}/pm-surface-distance-desktop-en.png` });
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByRole('button', { name: /Surface span/ })).toBeVisible({ timeout: 20000 });

  await page.getByLabel('Base measurement').selectOption({ label: 'Arch span (v1)' });
  await page.getByLabel('Compare with').selectOption({ label: 'Arch span (review) (v1)' });
  await page.getByRole('button', { name: 'Compare', exact: true }).click();
  await page.getByText('Difference', { exact: true }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-comparison-desktop-en.png` });

  // Cross-version comparison with explicit user-declared correspondence.
  const v2Bytes = Buffer.from(`solid v2
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 20 0 0
vertex 0 20 0
endloop
endfacet
endsolid v2
`, 'utf8');
  const v2Up = await request.post(`${API}/orgs/${seeded.s.orgId}/files?caseId=${seeded.caseId}&supersedesAssetId=${seeded.assetId}`, {
    headers: seeded.auth,
    multipart: { file: { name: 'bodyParts3D-teeth-v2.stl', mimeType: 'model/stl', buffer: v2Bytes } },
  });
  expect(v2Up.ok()).toBeTruthy();
  const v2 = (await v2Up.json()).assetId as string;
  await createViaApi(request, seeded, {
    type: 'distance', assetId: v2, name: 'Arch span v2', note: 'Cross-version reading.',
    featureKey: 'arch-span', tooth: '11', anchors: [a, { x: b.x + 0.4, y: b.y, z: b.z }],
  });
  await page.reload();
  await page.getByLabel('Base measurement').selectOption({ label: 'Arch span (v1)' });
  await page.getByLabel('Compare with').selectOption({ label: 'Arch span v2 (v2) · bodyParts3D-teeth-v2.stl' });
  await page.getByRole('button', { name: 'Compare', exact: true }).click();
  await expect(page.getByText(/Different source versions/)).toBeVisible();
  await page.getByText('Difference', { exact: true }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-comparison-cross-version-desktop-en.png` });

  await page.getByRole('button', { name: 'Cross-section' }).click();
  await page.getByLabel('Plane axis').selectOption('y');
  await page.getByRole('button', { name: 'Compute axis section' }).click();
  await expect(page.getByText('Section result')).toBeVisible({ timeout: 20000 });
  await page.getByText('Section result').evaluate((el) => el.scrollIntoView({ block: 'start' }));
  await page.screenshot({ path: `${EVIDENCE}/pm-section-result-desktop-en.png` });
  await page.locator('canvas').first().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-section-overlay-desktop-en.png` });
});

test('mp15 evidence: restoration design workspace entry', async ({ page, request }) => {
  const seeded = await seed(request, `mp15design-${Date.now()}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/design/${seeded.caseId}`);
  await expect(page.getByRole('heading', { name: 'Restoration design' })).toBeVisible({ timeout: 15000 });
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  const link = page.getByRole('link', { name: /Precision measurement/ }).first();
  await expect(link).toBeVisible({ timeout: 15000 });
  await link.scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/pm-design-entry-en.png` });
});

test('mp15 evidence: operator-declared millimetres', async ({ page, request }) => {
  const seeded = await seed(request, `mp15unit-${Date.now()}`);
  await createViaApi(request, seeded, {
    type: 'distance', assetId: seeded.assetId, name: 'Raw reading', note: null,
    featureKey: null, tooth: null,
    anchors: [{ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }],
  });
  const declared = await request.post(`${API}/cases/${seeded.caseId}/precision-measurements/unit-declaration`, {
    headers: seeded.auth, data: { assetId: seeded.assetId, unit: 'mm', note: 'CAD export is millimetres.' },
  });
  expect(declared.ok()).toBeTruthy();
  await open(page, seeded);
  await expect(page.getByText('Operator-declared millimetres').first()).toBeVisible();
  await expect(page.getByText(/Raw coordinate units/).first()).toBeVisible();
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: `${EVIDENCE}/pm-declared-units-desktop-en.png` });
});

test('mp15 evidence: unsaved picks prompt before a tool switch', async ({ page, request }) => {
  const seeded = await seed(request, `mp15evd-${Date.now()}`);
  await open(page, seeded);
  await page.getByRole('button', { name: 'Point-to-point distance' }).click();
  await pick(page, 0.5, 0.5);
  await expect(page.getByText('Select the next surface point (2/2)')).toBeVisible();
  await page.getByRole('button', { name: 'Three-point angle' }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page.getByText('Discard selected points?')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/pm-unsaved-discard-desktop-en.png` });
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByText('Select the next surface point (2/2)')).toBeVisible();
});

test('mp15 evidence: RTL Persian and mobile review layout', async ({ page, request }) => {
  const seeded = await seed(request, `mp15loc-${Date.now()}`);
  const list = await createViaApi(request, seeded, {
    type: 'bounds', assetId: seeded.assetId, name: 'ابعاد مش', note: null, featureKey: null, tooth: null, anchors: [],
  });
  void list;
  await open(page, seeded, 'fa');
  await page.getByRole('button', { name: /ابعاد مش/ }).click();
  await page.screenshot({ path: `${EVIDENCE}/pm-provenance-desktop-fa.png` });

  await page.setViewportSize({ width: 390, height: 844 });
  await page.screenshot({ path: `${EVIDENCE}/pm-history-mobile-fa.png` });
});
