// MP15 real E2E: seeded case + real STL, real raycast picks, server-recalculated
// distance/angle/bounds, persisted provenance, reload, comparison, axis section.
// Synthetic geometry only; no patient data.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';
import { readFileSync } from 'node:fs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const TEETH = readFileSync('public/models/bodyParts3D-teeth.stl');

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Precise surface picking requires the desktop/tablet workspace; mobile keeps review mode.');

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${s.orgId}/clinics`, {
    headers: auth,
    data: { name: `Precision Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${s.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `PM${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${s.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PM15-${Date.now()}`, priority: 'Normal',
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

async function open(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>) {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/cases/${seeded.caseId}/measure/${seeded.assetId}`);
  await expect(page.getByRole('heading', { name: 'Precision measurement' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Raw coordinate units', { exact: true }).first()).toBeVisible();
  await expect(page.locator('canvas')).toBeVisible({ timeout: 20000 });
}

async function pick(page: import('@playwright/test').Page, fx = 0.5, fy = 0.5) {
  const canvas = page.locator('canvas').first();
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  if (!box) throw new Error('canvas not visible');
  await page.mouse.click(box.x + box.width * fx, box.y + box.height * fy);
}

test('unit declaration is version-scoped and historical records stay raw', async ({ page, request }) => {
  const seeded = await seed(request, `mp15u-${Date.now()}`);
  await open(page, seeded);
  await expect(page.getByText('Raw coordinate units', { exact: true }).first()).toBeVisible();

  await page.getByRole('button', { name: 'Point-to-point distance' }).click();
  await pick(page, 0.5, 0.5);
  await pick(page, 0.56, 0.54);
  await page.getByLabel('Name').first().fill('Before declaration');
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByRole('button', { name: /Before declaration/ })).toBeVisible({ timeout: 20000 });

  await page.getByRole('button', { name: 'Declare millimetres for this version' }).click();
  await expect(page.getByText(/Coordinates of this version will be interpreted as millimetres/)).toBeVisible();
  await page.getByRole('button', { name: 'Declare millimetres for this version' }).last().click();
  await expect(page.getByText('Operator-declared millimetres').first()).toBeVisible({ timeout: 20000 });
  await page.reload();
  await expect(page.getByText('Operator-declared millimetres').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText(/Raw coordinate units/).first()).toBeVisible();
  await page.getByRole('button', { name: /Before declaration/ }).click();
  await expect(page.getByText('Raw coordinate units', { exact: true }).first()).toBeVisible();
});

test('unsaved picks require an explicit discard confirmation before switching tools', async ({ page, request }) => {
  const seeded = await seed(request, `mp15d-${Date.now()}`);
  await open(page, seeded);

  await page.getByRole('button', { name: 'Point-to-point distance' }).click();
  await pick(page, 0.5, 0.5);
  await expect(page.getByText('Select the next surface point (2/2)')).toBeVisible();

  // Switching tools must not silently drop a real, unsaved pick.
  await page.getByRole('button', { name: 'Three-point angle' }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page.getByText('Discard selected points?')).toBeVisible();
  await page.getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByText('Select the next surface point (2/2)')).toBeVisible();

  await page.getByRole('button', { name: 'Three-point angle' }).click();
  await page.getByRole('button', { name: 'Discard' }).click();
  await expect(page.getByText('Select the next surface point (1/3)')).toBeVisible();
});

test('real pick, save, reload, compare, and axis section', async ({ page, request }) => {
  const seeded = await seed(request, `mp15a-${Date.now()}`);
  await open(page, seeded);

  // Real raycast picks on the actual BodyParts3D sample.
  await page.getByRole('button', { name: 'Point-to-point distance' }).click();
  await pick(page, 0.5, 0.5);
  await pick(page, 0.56, 0.54);
  await expect(page.getByRole('button', { name: 'Save measurement' })).toBeEnabled({ timeout: 15000 });
  await page.getByLabel('Name').fill('E2E span');
  await page.getByLabel('Feature key').fill('span');
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByRole('button', { name: /E2E span/ })).toBeVisible({ timeout: 20000 });

  const listed = await (await request.get(`${API}/cases/${seeded.caseId}/precision-measurements?assetId=${seeded.assetId}`, { headers: seeded.auth })).json();
  expect(listed.measurements.length).toBe(1);
  const anchors = listed.measurements[0].anchors as { x: number; y: number; z: number }[];
  expect(anchors.length).toBe(2);
  const [a, b] = anchors;

  const make = async (data: unknown) => {
    const r = await request.post(`${API}/cases/${seeded.caseId}/precision-measurements`, { headers: seeded.auth, data });
    expect(r.ok()).toBeTruthy();
  };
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
  const v2Upload = await request.post(`${API}/orgs/${seeded.s.orgId}/files?caseId=${seeded.caseId}&supersedesAssetId=${seeded.assetId}`, {
    headers: seeded.auth,
    multipart: { file: { name: 'bodyParts3D-teeth-v2.stl', mimeType: 'model/stl', buffer: v2Bytes } },
  });
  expect(v2Upload.ok()).toBeTruthy();
  const v2 = (await v2Upload.json()).assetId as string;
  await make({
    type: 'distance', assetId: v2, name: 'E2E span 2', note: null,
    featureKey: 'span', tooth: null,
    anchors: [a, { x: b.x + 1, y: b.y, z: b.z }],
  });
  await make({
    type: 'angle', assetId: seeded.assetId, name: 'E2E angle', note: null,
    featureKey: null, tooth: null,
    anchors: [a, b, { x: b.x + 2, y: b.y + 2, z: b.z + 2 }],
  });
  await make({
    type: 'bounds', assetId: seeded.assetId, name: 'E2E bounds', note: null,
    featureKey: null, tooth: null, anchors: [],
  });

  // Persisted records and provenance survive a full reload.
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Precision measurement' })).toBeVisible();
  await page.getByRole('button', { name: /E2E bounds/ }).click();
  await expect(page.getByText('local-aabb')).toBeVisible();
  await expect(page.getByText('mp15.2').first()).toBeVisible();
  await expect(page.getByText(/SHA-256/)).toBeVisible();

  await page.getByRole('button', { name: /E2E angle/ }).click();
  await expect(page.getByText('three-point-angle')).toBeVisible();

  await page.getByRole('button', { name: /E2E bounds/ }).click();
  await expect(page.getByText('local-aabb')).toBeVisible();
  await expect(page.getByText('X', { exact: true })).toBeVisible();

  // Real surface path preview and persistence.
  await page.getByRole('button', { name: 'Surface distance' }).click();
  await pick(page, 0.5, 0.5);
  await pick(page, 0.58, 0.56);
  await expect(page.getByText(/Shortest path on the welded mesh vertex graph/)).toBeVisible({ timeout: 20000 });
  await page.getByLabel('Name').first().fill('E2E surface');
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByRole('button', { name: /E2E surface/ })).toBeVisible({ timeout: 20000 });

  // Explicit cross-version comparison: user-declared feature key.
  await page.getByLabel('Base measurement').selectOption({ label: 'E2E span (v1)' });
  await page.getByLabel('Compare with').selectOption({ label: 'E2E span 2 (v2) · bodyParts3D-teeth-v2.stl' });
  await page.getByRole('button', { name: 'Compare', exact: true }).click();
  await expect(page.getByText('Difference', { exact: true })).toBeVisible();
  await expect(page.getByText(/Feature correspondence/i).first()).toBeVisible();

  // Real axis section through the bounding-box centre.
  await page.getByRole('button', { name: 'Cross-section' }).click();
  await page.getByLabel('Plane axis').selectOption('y');
  await page.getByRole('button', { name: 'Compute axis section' }).click();
  await expect(page.getByText('Section result')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Segments', { exact: true })).toBeVisible();
  await expect(page.getByText('Total curve length')).toBeVisible();
});