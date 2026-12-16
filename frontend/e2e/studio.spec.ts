// M10 Studio through the real browser + real API + real storage:
// upload a real STL to a case, load it in the Studio, read the geometry stats computed from the
// mesh, measure two surface points, persist the measurement, reload, and recover it.
// Also proves the measurement endpoint is case/tenant scoped.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

// One triangle, 16 x 16 x 0 in the XY plane: a real binary STL (84 + 50 bytes).
function binaryStl(facets = 1): Buffer {
  const bytes = Buffer.alloc(84 + 50 * facets);
  bytes.writeUInt32LE(facets, 80);
  let at = 84;
  const floats = [0, 0, 1, -8, -8, 0, 8, -8, 0, 0, 8, 0];
  for (let f = 0; f < facets; f++) {
    for (const value of floats) {
      bytes.writeFloatLE(value, at);
      at += 4;
    }
  }
  return bytes;
}

async function seedCaseWithAssets(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, suffix: string) {
  const clinic = await (await request.post(`${API}/orgs/${orgId}/clinics`, {
    headers: auth,
    data: { name: `WF Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${orgId}/catalog/items`, {
    headers: auth,
    data: { code: `WF${suffix}`, name: 'WF Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `WF-${suffix}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  const up1 = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'v1.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up1.status()).toBe(201);
  const a1 = await up1.json();
  const up2 = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}&supersedesAssetId=${a1.assetId}`, {
    headers: auth,
    multipart: { file: { name: 'v2.stl', mimeType: 'model/stl', buffer: binaryStl(2) } },
  });
  expect(up2.status()).toBe(201);
  const a2 = await up2.json();
  return { caseId, v1: a1.assetId as string, v2: a2.assetId as string };
}

test('studio workflow integration: assets, case files, compare, review, back-nav', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `wf-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const { caseId, v1, v2 } = await seedCaseWithAssets(request, auth, seed.orgId, String(Date.now()).slice(-6));

  await loginUI(page, seed.email, seed.password);

  // DS-WF-01: Asset Library row links a parsable model into the Studio with case context.
  await page.goto(`/org/${seed.orgId}/assets`);
  const row = page.locator('li', { has: page.getByText('v2.stl', { exact: true }) }).first();
  // The row's deep link is the contract: on narrow viewports the wrapped
  // action row can sit under the filter section at the click point (mobile
  // hit-test intercepts), so assert the target and load it directly — the
  // same pattern the back-nav step below uses for the shell exit animation.
  const studioHref = await row.getByRole('link', { name: 'Open in Studio' }).getAttribute('href');
  expect(studioHref).toBe(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${v2}`);
  await page.goto(studioHref!);
  await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('V2.STL', { exact: false }).first()).toBeVisible();

  // Back navigation returns to the owning case. (The shell's exit
  // animation can stall the outlet swap under software GL, so the test
  // asserts the link target and loads it directly; the mocked suite covers
  // the href itself.)
  const backHref = await page.getByRole('link', { name: 'Back to case' }).getAttribute('href');
  expect(backHref).toBe(`/org/${seed.orgId}/cases/${caseId}`);
  await page.goto(backHref!);
  await expect(page.getByRole('heading', { name: 'Files', exact: true })).toBeVisible({ timeout: 30000 });

  // DS-WF-03: Case 360 file opens the exact version in the Studio.
  const files = page.locator('section', { has: page.getByRole('heading', { name: 'Files', exact: true }) });
  await files.getByRole('link', { name: 'Studio' }).first().click();
  await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 30000 });

  // DS-WF-04: version comparison deep link loads both versions side by side.
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${v1}&compareId=${v2}`);
  await expect(page.getByRole('button', { name: 'Side by side' })).toHaveAttribute('aria-pressed', 'true', { timeout: 30000 });

  // DS-WF-02/05: asset-anchored review note posts and persists per model.
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${v1}`);
  await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 30000 });
  const noteHeading = page.getByRole('heading', { name: 'Review notes' });
  await noteHeading.scrollIntoViewIfNeeded();
  const noteList = noteHeading.locator('..').locator('ul');
  const savedNote = noteList.locator('li', { hasText: 'WF review note' });
  const composer = page.getByLabel('Write a review note…');
  await composer.fill('WF review note');
  // The persistence contract is the POST, not any text on the page: asserting
  // `getByText` could resolve against the composer before the request finished,
  // and the reload below would then abort the in-flight POST (observed: trace
  // status -1, no row written, note gone after reload).
  const posted = page.waitForResponse(
    (response) =>
      response.request().method() === 'POST' &&
      new URL(response.url()).pathname.endsWith(`/cases/${caseId}/notes`),
  );
  await page.getByRole('button', { name: 'Post note' }).click();
  expect((await posted).status(), 'review note POST').toBe(201);
  await expect(savedNote).toBeVisible({ timeout: 15000 });
  await expect(composer).toHaveValue('');
  await page.reload();
  await expect(savedNote).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});


test('case STL loads real geometry, measurement persists across reload', async ({ page, request }) => {
  // English assertions below; fa/ar/de equivalence is proven in locale.spec.ts.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `studio-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Studio Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `STU${String(Date.now()).slice(-6)}`, name: 'Studio Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const createdCase = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `STU-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = createdCase.caseId as string;

  const stl = binaryStl();
  const uploaded = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'arch.stl', mimeType: 'model/stl', buffer: stl } },
  });
  expect(uploaded.status()).toBe(201);
  const asset = await uploaded.json();

  // The bytes are served back untouched through the authorized download route.
  const download = await request.get(`${API}/files/${asset.assetId}/content`, { headers: auth });
  expect(download.status()).toBe(200);
  expect(Buffer.compare(await download.body(), stl)).toBe(0);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}`);

  // Load the real case asset.
  await expect(page.getByText('arch.stl', { exact: true })).toBeVisible();
  await page.getByText('arch.stl', { exact: true }).click();

  // Geometry stats come from the parsed mesh, not from the file header.
  // (Scoped to the Model info panel: Batch79 model cards repeat the count.)
  const modelInfo = page.locator('aside#studio-tools > div', { has: page.getByRole('heading', { name: 'Model info' }) });
  await expect(modelInfo.getByText('Triangles', { exact: true })).toBeVisible();
  // Triangle count cell (the dt/dd pair): the panel grew extra "1" values
  // (shells), so assert the value cell of the Triangles row specifically.
  await expect(modelInfo.locator('dt:text-is("Triangles") + dd')).toHaveText('1');
  await expect(modelInfo.getByText('Extent X')).toBeVisible();

  // Measure two points on the actual surface. The canvas is scrolled back
  // into view first: the side panel grew in Batch79, so focusing a panel
  // control may leave the viewport off-screen (a user would look at the
  // model before clicking it).
  await page.getByRole('button', { name: 'measure', exact: true }).click();
  const canvas = page.locator('canvas');
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  expect(box).not.toBeNull();
  await page.mouse.click(box!.x + box!.width * 0.5, box!.y + box!.height * 0.5);
  await expect(page.getByText('Click the second point.')).toBeVisible();
  await canvas.scrollIntoViewIfNeeded();
  const box2 = await canvas.boundingBox();
  await page.mouse.click(box2!.x + box2!.width * 0.56, box2!.y + box2!.height * 0.54);
  await page.getByText(/Measurement ready/).scrollIntoViewIfNeeded();
  await expect(page.getByText(/Measurement ready/)).toBeVisible();

  await page.getByRole('radio', { name: 'Millimetres (operator-verified)' }).check();
  await page.getByPlaceholder(/Label/).fill('arch span');
  await page.getByRole('button', { name: 'Save measurement' }).click();

  // Persisted in SQL and rendered from the server list.
  await expect(page.getByText('arch span', { exact: true })).toBeVisible();
  await expect(page.locator('li').filter({ hasText: 'arch span' }).getByText(/mm$/)).toBeVisible();

  // Survives a full reload + re-opening the same asset.
  await page.reload();
  await page.getByText('arch.stl', { exact: true }).click();
  await expect(page.getByText('arch span', { exact: true })).toBeVisible();

  // Server list agrees (real SQL row, server-recomputed distance > 0).
  const listed = await (await request.get(`${API}/cases/${caseId}/measurements?assetId=${asset.assetId}`, { headers: auth })).json();
  expect(listed.length).toBe(1);
  expect(listed[0].label).toBe('arch span');
  expect(listed[0].scaleIsMillimetres).toBe(true);
  expect(listed[0].distanceModelUnits).toBeGreaterThan(0);

  // Another organization cannot read this case's measurements or the asset.
  const other = await seedOrg(request, `studio-b-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherAuth = { Authorization: `Bearer ${(await otherLogin.json()).tokens.accessToken as string}` };
  expect((await request.get(`${API}/cases/${caseId}/measurements`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.get(`${API}/files/${asset.assetId}/content`, { headers: otherAuth })).status()).toBe(404);

  // Delete through the UI (two-tap confirm), then verify both the row and the rendered item are gone.
  await page.getByRole('button', { name: 'Delete arch span' }).click();
  await page.getByRole('button', { name: 'Confirm delete' }).click();
  await expect(page.getByText('arch span', { exact: true })).toHaveCount(0);
  const afterDelete = await (await request.get(`${API}/cases/${caseId}/measurements?assetId=${asset.assetId}`, { headers: auth })).json();
  expect(afterDelete.length).toBe(0);
  // The asset itself is untouched by measurement deletion.
  expect((await request.get(`${API}/files/${asset.assetId}/content`, { headers: auth })).status()).toBe(200);
});

test('studio empty state, rename, visibility, focus, presets, and case-switch reset', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `studio2-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  // Empty state with no source: professional guidance, never a fake model.
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio`);
  await expect(page.getByText('No model open yet')).toBeVisible();
  await expect(page.locator('canvas')).toHaveCount(0);

  // Case A with a real asset + one saved measurement.
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Studio Clinic B ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `SB${String(Date.now()).slice(-6)}`, name: 'Studio Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  async function makeCase(patient: string) {
    return (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: patient, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json()) as { caseId: string };
  }
  const caseA = (await makeCase(`SA-${Date.now()}`)).caseId;
  const uploadedA = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseA}`, {
    headers: auth,
    multipart: { file: { name: 'arch.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(uploadedA.status()).toBe(201);
  const assetA = (await uploadedA.json()) as { assetId: string };
  const saved = await (await request.post(`${API}/cases/${caseA}/measurements`, {
    headers: auth,
    data: {
      assetId: assetA.assetId, label: 'span one', ax: -8, ay: -8, az: 0, bx: 8, by: -8, bz: 0,
      scaleIsMillimetres: false,
    },
  })).json();

  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseA}`);
  await page.getByText('arch.stl', { exact: true }).click();
  const row = page.locator('li').filter({ hasText: 'span one' });
  await expect(row).toBeVisible();

  // Rename persists across reload (PATCH endpoint, same points/distance).
  await row.getByRole('button', { name: 'Rename' }).click();
  await row.getByLabel('Rename').fill('span renamed');
  await row.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByText('span renamed', { exact: true })).toBeVisible();
  await page.reload();
  await page.getByText('arch.stl', { exact: true }).click();
  await expect(page.getByText('span renamed', { exact: true })).toBeVisible();
  const relisted = (await (
    await request.get(`${API}/cases/${caseA}/measurements?assetId=${assetA.assetId}`, { headers: auth })
  ).json()) as { label: string; distanceModelUnits: number }[];
  expect(relisted).toHaveLength(1);
  expect(relisted[0].label).toBe('span renamed');
  expect(relisted[0].distanceModelUnits).toBeCloseTo(16, 6);

  // Unknown scale is labeled honestly (model units, never invented millimetres).
  await expect(page.locator('li').filter({ hasText: 'span renamed' }).getByText(/model units/i)).toBeVisible();

  // Visibility toggle flips state without dropping the list.
  const toggle = page.getByRole('button', { name: /Hide measurements|Show measurements/ });
  await expect(toggle).toHaveAttribute('aria-pressed', 'true');
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-pressed', 'false');
  await expect(page.getByText('span renamed', { exact: true })).toBeVisible();
  await toggle.click();
  await expect(toggle).toHaveAttribute('aria-pressed', 'true');

  // Selecting a row focuses it (aria-pressed) without console errors.
  const selectRow = page.locator('li').filter({ hasText: 'span renamed' }).getByRole('button').first();
  await selectRow.click();
  await expect(selectRow).toHaveAttribute('aria-pressed', 'true');

  // Back preset keeps the real geometry on screen (stats unchanged, no crash).
  // (Scoped: Batch79 model cards repeat the Triangles count.)
  const infoPanel = page.locator('aside#studio-tools > div', { has: page.getByRole('heading', { name: 'Model info' }) });
  await expect(infoPanel.getByText('Triangles', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Back', exact: true }).click();
  await expect(infoPanel.getByText('Triangles', { exact: true })).toBeVisible();
  await expect(infoPanel.locator('dt:text-is("Triangles") + dd')).toHaveText('1');

  // Switching cases resets the workspace: no stale model, points, or measurements.
  const caseB = (await makeCase(`SB-${Date.now()}`)).caseId;
  const uploadedB = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseB}`, {
    headers: auth,
    multipart: { file: { name: 'other.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(uploadedB.status()).toBe(201);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseB}`);
  await expect(page.getByText('arch.stl', { exact: true })).toHaveCount(0);
  await expect(page.getByText('span renamed', { exact: true })).toHaveCount(0);
  await expect(page.getByText('other.stl', { exact: true })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
  expect(saved.measurementId).toBeTruthy();
});

test('studio surfaces the version chain without forking it', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `verchain-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `VC Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `VC${String(Date.now()).slice(-6)}`, name: 'VCrown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `VC-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  const v1up = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'v1.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(v1up.status()).toBe(201);
  const v1 = await v1up.json();
  // Identical bytes would be rejected as a duplicate commit: v2 must differ.
  const stl2 = binaryStl();
  stl2.writeFloatLE(0.5, 84 + 4);
  const v2up = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}&supersedesAssetId=${v1.assetId}`, {
    headers: auth,
    multipart: { file: { name: 'v2.stl', mimeType: 'model/stl', buffer: stl2 } },
  });
  expect(v2up.status()).toBe(201);
  expect((await v2up.json()).version).toBe(2);

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}`);
  await expect(page.getByText('v1.stl', { exact: true })).toBeVisible();
  await expect(page.getByText('v2', { exact: true }).first()).toBeVisible();
  await expect(page.getByText(/v1 → v2/)).toBeVisible();
  await page.getByText('v1.stl', { exact: true }).click();
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 25000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('studio section view is visual-only and resets on case switch', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `section-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Sec Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `SC${String(Date.now()).slice(-6)}`, name: 'Section Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  async function makeCase(tag: string) {
    return (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `SEC-${tag}-${Date.now()}`, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json()).caseId as string;
  }
  const caseA = await makeCase('A');
  await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseA}`, {
    headers: auth,
    multipart: { file: { name: 'arch.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  const caseB = await makeCase('B');

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseA}`);
  await page.getByText('arch.stl', { exact: true }).click();
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 25000 });
  await page.getByRole('checkbox', { name: 'Section view' }).check();
  await expect(page.getByText('The section is visual only; the stored model is unchanged.')).toBeVisible();
  await page.getByRole('slider', { name: 'Section position' }).fill('80');
  // Case B has no model: the section toggle must be cleared with everything else.
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseB}`);
  await expect(page.getByTestId('studio-empty')).toBeVisible();
  await expect(page.getByRole('checkbox', { name: 'Section view' })).not.toBeChecked();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('studio names its case context and hides it without a case', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `ctx-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Ctx Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `CX${String(Date.now()).slice(-6)}`, name: 'Ctx Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `CTX-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'arch.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}`);
  const context = page.getByTestId('studio-case-context');
  await expect(context).toBeVisible();
  await expect(context.getByText(/CTX-/)).toBeVisible();
  // No case in context: no identity bar at all, honest empty state instead.
  await page.goto(`/org/${seed.orgId}/studio`);
  await expect(page.getByTestId('studio-case-context')).toHaveCount(0);
  await expect(page.getByTestId('studio-empty')).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('studio section disables cleanly and survives a version switch', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `sec2-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `S2 Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `S2${String(Date.now()).slice(-6)}`, name: 'S2 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `S2-${Date.now()}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  const v1up = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'a.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  const v1 = await v1up.json();
  const stl2 = binaryStl();
  stl2.writeFloatLE(0.5, 84 + 4);
  await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}&supersedesAssetId=${v1.assetId}`, {
    headers: auth,
    multipart: { file: { name: 'b.stl', mimeType: 'model/stl', buffer: stl2 } },
  });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}`);
  await page.getByText('a.stl', { exact: true }).click();
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 25000 });
  // Initial state: off, slider hidden.
  await expect(page.getByRole('checkbox', { name: 'Section view' })).not.toBeChecked();
  await expect(page.getByRole('slider', { name: 'Section position' })).toHaveCount(0);
  // Enable then disable: slider appears and disappears with the honest note.
  await page.getByRole('checkbox', { name: 'Section view' }).check();
  await expect(page.getByRole('slider', { name: 'Section position' })).toBeVisible();
  await page.getByRole('checkbox', { name: 'Section view' }).uncheck();
  await expect(page.getByRole('slider', { name: 'Section position' })).toHaveCount(0);
  // Re-enable, then switch versions: the clip intent carries to the new mesh.
  await page.getByRole('checkbox', { name: 'Section view' }).check();
  await page.getByText('b.stl', { exact: true }).click();
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 25000 });
  await expect(page.getByRole('checkbox', { name: 'Section view' })).toBeChecked();
  await expect(page.getByRole('slider', { name: 'Section position' })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('studio sample loads real dentition with attribution, not a primitive', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `sample-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio`);
  await page.getByRole('button', { name: 'Load sample' }).first().click();
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 30000 });
  // The licensed BodyParts3D dentition: tens of thousands of triangles, never
  // the 8-triangle parser-verification pyramid.
  const trianglesCell = page.locator('dt').filter({ hasText: /^Triangles$/ }).locator('xpath=following-sibling::dd[1]');
  await expect(trianglesCell).toBeVisible();
  const digits = ((await trianglesCell.textContent()) ?? '').replace(/[^0-9]/g, '');
  expect(Number(digits)).toBeGreaterThan(1000);
  await expect(page.getByText(/BodyParts3D/).first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('studio rejects corrupt and unsupported local files honestly', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `junk-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio`);
  const picker = page.locator('input[type="file"]');
  // Garbage bytes with a mesh extension: the loader throws, the queue reports
  // the per-file failure and no canvas ever mounts.
  await picker.setInputFiles({ name: 'junk.stl', mimeType: 'model/stl', buffer: Buffer.from('not a mesh at all') });
  const queue = page.getByLabel('Import queue');
  await expect(queue.getByText('junk.stl')).toBeVisible({ timeout: 15000 });
  await expect(queue.getByText('Failed', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.locator('canvas')).toHaveCount(0);
  // Unsupported extension: rejected before any parsing is attempted.
  await picker.setInputFiles({ name: 'photo.png', mimeType: 'image/png', buffer: Buffer.from([1, 2, 3, 4]) });
  await expect(page.getByText(/Unsupported for preview/).first()).toBeVisible({ timeout: 15000 });
  await expect(page.locator('canvas')).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

// Minimal self-contained binary glTF (single triangle): 12-byte header, JSON
// chunk (space-padded), BIN chunk with 3 float32 vertices. Mirrors the
// backend MinimalGlb fixture in M10StudioTests byte-for-byte in structure.
function minimalGlb(): Buffer {
  const json = Buffer.from(JSON.stringify({
    asset: { version: '2.0' }, scene: 0, scenes: [{ nodes: [0] }], nodes: [{ mesh: 0 }],
    meshes: [{ primitives: [{ attributes: { POSITION: 0 } }] }],
    bufferViews: [{ buffer: 0, byteLength: 36 }],
    accessors: [{ bufferView: 0, componentType: 5126, count: 3, type: 'VEC3' }],
    buffers: [{ byteLength: 36 }],
  }));
  const jsonPadded = Buffer.alloc(Math.ceil(json.length / 4) * 4, 0x20);
  json.copy(jsonPadded);
  const bin = Buffer.alloc(36);
  [0, 0, 0, 1, 0, 0, 0, 1, 0].forEach((v, i) => bin.writeFloatLE(v, i * 4));
  const total = 12 + 8 + jsonPadded.length + 8 + bin.length;
  const out = Buffer.alloc(total);
  let o = 0;
  out.write('glTF', o); o += 4;
  out.writeUInt32LE(2, o); o += 4;
  out.writeUInt32LE(total, o); o += 4;
  out.writeUInt32LE(jsonPadded.length, o); o += 4;
  out.write('JSON', o); o += 4;
  jsonPadded.copy(out, o); o += jsonPadded.length;
  out.writeUInt32LE(bin.length, o); o += 4;
  out.write('BIN\0', o); o += 4;
  bin.copy(out, o);
  return out;
}

test('studio loads a self-contained GLB and rejects a truncated one', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `glb-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio`);
  const picker = page.locator('input[type="file"]');
  // Valid single-triangle GLB: the canvas mounts and no error surfaces.
  await picker.setInputFiles({ name: 'tri.glb', mimeType: 'model/gltf-binary', buffer: minimalGlb() });
  await expect(page.locator('canvas')).toHaveCount(1, { timeout: 15000 });
  // Truncated download (valid header, short body): loader throws, the queue
  // reports the per-file failure honestly (no global alert, no crash).
  await picker.setInputFiles({ name: 'cut.glb', mimeType: 'model/gltf-binary', buffer: minimalGlb().subarray(0, 20) });
  const queue = page.getByLabel('Import queue');
  await expect(queue.getByText('cut.glb')).toBeVisible({ timeout: 15000 });
  await expect(queue.getByText('Failed', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

// Minimal 3MF (OPC ZIP, stored entries, single triangle): hand-built central
// directory, real CRC32 — no fixture files, no patient data. Mirrors the
// backend Minimal3mf fixture byte-for-byte in content.
function crc32(data: Buffer): number {
  let table: number[] | null = (crc32 as unknown as { t?: number[] }).t ?? null;
  if (!table) {
    table = [];
    for (let n = 0; n < 256; n++) {
      let c = n;
      for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
      table[n] = c >>> 0;
    }
    (crc32 as unknown as { t: number[] }).t = table;
  }
  let crc = 0xffffffff;
  for (const b of data) crc = table[(crc ^ b) & 0xff] ^ (crc >>> 8);
  return (crc ^ 0xffffffff) >>> 0;
}

function minimal3mf(): Buffer {
    // Valid single-triangle 3MF: the canvas mounts and no error surfaces.
    const files: [string, Buffer][] = [
      ['[Content_Types].xml', Buffer.from(
        '<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="model" ContentType="application/vnd.ms-package.3dmanufacturing-3dmodel+xml"/></Types>')],
      ['_rels/.rels', Buffer.from(
        '<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Target="/3D/3dmodel.model" Id="rel0" Type="http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel"/></Relationships>')],
      ['3D/3dmodel.model', Buffer.from(
        '<?xml version="1.0" encoding="UTF-8"?><model unit="millimeter" xmlns="http://schemas.microsoft.com/3dmanufacturing/core/2015/02"><resources><object id="1" type="model"><mesh><vertices><vertex x="0" y="0" z="0"/><vertex x="1" y="0" z="0"/><vertex x="0" y="1" z="0"/></vertices><triangles><triangle v1="0" v2="1" v3="2"/></triangles></mesh></object></resources><build><item objectid="1"/></build></model>')],
    ];
  const chunks: Buffer[] = [];
  const central: Buffer[] = [];
  let offset = 0;
  for (const [name, data] of files) {
    const nameBuf = Buffer.from(name);
    const crc = crc32(data);
    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(0, 6);
    local.writeUInt16LE(0, 8);
    local.writeUInt16LE(0, 10);
    local.writeUInt16LE(0, 12);
    local.writeUInt32LE(crc, 14);
    local.writeUInt32LE(data.length, 18);
    local.writeUInt32LE(data.length, 22);
    local.writeUInt16LE(nameBuf.length, 26);
    local.writeUInt16LE(0, 28);
    chunks.push(local, nameBuf, data);
    const head = Buffer.alloc(46);
    head.writeUInt32LE(0x02014b50, 0);
    head.writeUInt16LE(20, 4);
    head.writeUInt16LE(20, 6);
    head.writeUInt16LE(0, 8);
    head.writeUInt16LE(0, 10);
    head.writeUInt16LE(0, 12);
    head.writeUInt16LE(0, 14);
    head.writeUInt32LE(crc, 16);
    head.writeUInt32LE(data.length, 20);
    head.writeUInt32LE(data.length, 24);
    head.writeUInt16LE(nameBuf.length, 28);
    for (let i = 30; i < 46; i++) head.writeUInt8(0, i);
    head.writeUInt32LE(offset, 42);
    central.push(head, nameBuf);
    offset += local.length + nameBuf.length + data.length;
  }
  const centralStart = offset;
  const centralSize = central.reduce((n, b) => n + b.length, 0);
  const end = Buffer.alloc(22);
  end.writeUInt32LE(0x06054b50, 0);
  end.writeUInt16LE(files.length, 8);
  end.writeUInt16LE(files.length, 10);
  end.writeUInt32LE(centralSize, 12);
  end.writeUInt32LE(centralStart, 16);
  return Buffer.concat([...chunks, ...central, end]);
}

test('studio loads a minimal 3MF and rejects a renamed non-zip', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `tmf-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio`);
  const picker = page.locator('input[type="file"]');
  // Valid single-triangle 3MF: the canvas mounts and no error surfaces.
  await picker.setInputFiles({ name: 'tri.3mf', mimeType: 'model/3mf', buffer: minimal3mf() });
  await expect(page.locator('canvas')).toHaveCount(1, { timeout: 15000 });
  // Text bytes with a .3mf name: the loader throws, the queue reports honestly.
  await picker.setInputFiles({ name: 'fake.3mf', mimeType: 'model/3mf', buffer: Buffer.from('not a zip at all') });
  const queue = page.getByLabel('Import queue');
  await expect(queue.getByText('fake.3mf')).toBeVisible({ timeout: 15000 });
  await expect(queue.getByText('Failed', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
