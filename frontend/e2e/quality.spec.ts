// Batch87 real-browser: genealogy reconstruction, template lifecycle, holds.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

function binaryStl(): Buffer {
  const bytes = Buffer.alloc(84 + 50);
  bytes.writeUInt32LE(1, 80);
  let at = 84;
  for (const value of [0, 0, 1, -8, -8, 0, 8, -8, 0, 0, 8, 0]) {
    bytes.writeFloatLE(value, at);
    at += 4;
  }
  return bytes;
}

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

async function seedChain(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, suffix: string) {
  const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${orgId}/clinics`, {
    name: `Q87 Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${orgId}/catalog/items`, {
    code: `Q87${suffix}`, name: 'Q87 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
  });
  const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `Q87-${suffix}`, priority: 'Normal',
    dueDate: null, notes: null,
    lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', quantity: 1 }],
  });
  const caseId = created.caseId as string;
  for (const action of ['submit', 'accept']) {
    const r = await request.post(`${API}/cases/${caseId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} accepted case`).toBe(200);
  }
  const task = await api<{ taskId: string }>(request, auth, 'POST', `/cases/${caseId}/tasks`, {
    title: 'Mill Q87 bridge', notes: null, assignedMembershipId: null, dueDate: null,
  });
  const stock = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${orgId}/inventory/items`, {
    sku: `Q87Z-${suffix}`, name: 'Q87 Blank', description: null, category: 'Ceramic', unit: 'pc',
    supplier: null, reorderThreshold: null, manufacturer: null, manufacturerProductCode: null,
  });
  const loc = await api<{ locationId: string }>(request, auth, 'POST', `/orgs/${orgId}/inventory/locations`, { name: `Q87-${suffix}` });
  await api(request, auth, 'POST', `/orgs/${orgId}/inventory/receipts`, {
    itemId: stock.itemId, locationId: loc.locationId, quantity: 10, unit: 'pc', lot: 'LOT-Q', unitCost: null, currency: null, reference: null, opKey: `q87r-${suffix}`, expiryDate: null,
  });
  const res = await api<{ reservationId: string }>(request, auth, 'POST', `/orgs/${orgId}/inventory/reservations`, {
    itemId: stock.itemId, locationId: loc.locationId, quantity: 4, caseId, taskId: task.taskId as string, opKey: `q87s-${suffix}`, note: null, lot: 'LOT-Q', expiryDate: null,
  });
  await api(request, auth, 'POST', `/inventory/reservations/${res.reservationId}/consume`, {
    quantity: 2, reason: null, opKey: `q87c-${suffix}`,
  });
  const machine = await api<{ equipmentId: string }>(request, auth, 'POST', `/orgs/${orgId}/equipment`, {
    name: `Q87 Mill ${suffix}`, model: 'DWX', serial: `Q87-${suffix}`, location: 'Cell A',
  });
  const op = await api<{ operationId: string }>(request, auth, 'POST', `/cases/${caseId}/tasks/${task.taskId}/operations`, {
    type: 'mill', equipmentId: machine.equipmentId,
  });
  await api(request, auth, 'POST', `/cases/${caseId}/tasks/${task.taskId}/operations/${op.operationId}/start`, {});
  await api(request, auth, 'POST', `/cases/${caseId}/tasks/${task.taskId}/operations/${op.operationId}/complete`, { outcome: 'within spec', movementId: null });
  const up = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}`, {
    headers: auth, multipart: { file: { name: 'q87.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up.status()).toBe(201);
  const asset = await up.json();
  const handoff = await api<{ handoffId: string }>(request, auth, 'POST', `/cases/${caseId}/handoffs`, {
    assetId: asset.assetId, assetVersion: 1, taskId: task.taskId, supersedesHandoffId: null, note: null, sourceRevisionNumber: null,
  });
  const template = await api<{ templateId: string }>(request, auth, 'POST', `/orgs/${orgId}/quality/templates`, {
    title: `Q87 Template ${suffix}`, category: 'Crown', stage: 'Final',
  });
  const rev = await api<{ revisionId: string }>(request, auth, 'POST', `/quality/templates/${template.templateId}/revisions`, {
    title: null, itemsJson: '[{"text":"Verify margin continuity","requiresEvidence":true}]',
  });
  for (const action of ['submit', 'approve', 'release']) {
    const r = await request.post(`${API}/quality/templates/${template.templateId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} template`).toBe(200);
  }
  const inspection = await api<{ inspectionId: string }>(request, auth, 'POST', `/cases/${caseId}/inspections`, {
    taskId: task.taskId, verdict: 'Fail', reason: 'chipped margin', templateId: template.templateId, templateRevisionNumber: 1,
  });
  await api(request, auth, 'POST', `/cases/${caseId}/inspections/${inspection.inspectionId}/observations`, {
    // Must be one of the pinned template characteristics (revision item above):
    // the server rejects observations outside the inspection plan.
    item: 'Verify margin continuity', observedValue: 'continuous, no gap', unit: null, reference: null, result: 'Fail', evidenceAssetId: asset.assetId,
  });
  const ncr = await api<{ ncrId: string }>(request, auth, 'POST', `/cases/${caseId}/ncrs`, {
    inspectionId: inspection.inspectionId, category: 'Surface', title: `Q87 Chip ${suffix}`, description: 'Margin chipped at try-in',
    evidenceAssetId: asset.assetId, taskId: task.taskId, operationId: op.operationId, equipmentId: machine.equipmentId, materialMovementId: null, opKey: null,
  });
  return { caseId, handoffId: handoff.handoffId as string, templateId: template.templateId as string, revId: rev.revisionId as string, ncrId: ncr.ncrId as string };
}

test('genealogy reconstructs the seeded chain with gaps marked', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `qg87-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  const { caseId } = await seedChain(request, auth, seed.orgId, String(Date.now()).slice(-6));

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await expect(page.getByRole('heading', { name: 'Quality center' })).toBeVisible({ timeout: 30000 });
  await page.getByPlaceholder('Case id…').fill(caseId);
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(page.getByText('11', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('mill', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('LOT-Q').first()).toBeVisible();
  await expect(page.getByText('Fail').first()).toBeVisible();
  await expect(page.getByText('Q87 Chip').first()).toBeVisible();
  await expect(page.getByText(/Missing:/).first()).toBeVisible();
  await page.getByRole('tab', { name: 'Metrics' }).click();
  await expect(page.getByText('Inspections recorded').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('template lifecycle and quality hold via UI', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `qt87-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  const { caseId } = await seedChain(request, auth, seed.orgId, String(Date.now()).slice(-6));

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await expect(page.getByRole('heading', { name: 'Quality center' })).toBeVisible({ timeout: 30000 });
  await page.getByRole('tab', { name: 'Templates' }).click();
  await page.getByLabel('Template title').fill(`Q87 UI Template ${Date.now() % 100000}`);
  await page.getByRole('button', { name: 'New template' }).click();
  await expect(page.getByText('Draft').first()).toBeVisible({ timeout: 15000 });
  await page.locator('textarea').fill('[{"text": "Check margin continuity", "requiresEvidence": true}]');
  await page.getByRole('button', { name: 'Add revision' }).click();
  await expect(page.getByText('r1').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Submit for review' }).click();
  await expect(page.getByText('InReview').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Approve' }).click();
  await page.getByRole('button', { name: 'Release', exact: true }).click();
  await expect(page.getByText('Released').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('tab', { name: 'Holds' }).click();
  await page.getByLabel('Scope id').fill(caseId);
  await page.getByLabel('Reason').fill('UI audit hold');
  await page.getByRole('button', { name: 'Place hold' }).click();
  await expect(page.getByText('UI audit hold').first()).toBeVisible({ timeout: 15000 });
  // The release now requires the reviewer's own note (the previous literal was
  // an audit-integrity defect), so the test must type one first.
  await page.getByLabel('Release note').fill('Released after UI audit review');
  await page.getByRole('button', { name: 'Release hold' }).click();
  await expect(page.getByText('Released').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
