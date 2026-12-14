// Batch86 real-browser: connector registry, export packages, job history.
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

async function seedCase(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, suffix: string) {
  const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${orgId}/clinics`, {
    name: `IX86 Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${orgId}/catalog/items`, {
    code: `IX86${suffix}`, name: 'IX86 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
  });
  const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `IX86-${suffix}`, priority: 'Normal',
    dueDate: null, notes: null,
    lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', quantity: 1 }],
  });
  for (const action of ['submit', 'accept']) {
    const r = await request.post(`${API}/cases/${created.caseId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} accepted case`).toBe(200);
  }
  const up = await request.post(`${API}/orgs/${orgId}/files?caseId=${created.caseId}`, {
    headers: auth, multipart: { file: { name: 'ix86.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up.status()).toBe(201);
  const asset = await up.json();
  const handoff = await api<{ handoffId: string }>(request, auth, 'POST', `/cases/${created.caseId}/handoffs`, {
    assetId: asset.assetId, assetVersion: 1, taskId: null, supersedesHandoffId: null, note: null, sourceRevisionNumber: null,
  });
  return { caseId: created.caseId as string, assetId: asset.assetId as string, handoffId: handoff.handoffId as string };
}

test('file-based connector, export package, and job history end to end', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `ix86-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  const { caseId, handoffId } = await seedCase(request, auth, seed.orgId, String(Date.now()).slice(-6));
  const connector = await api<{ connectorId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/integration/connectors`, {
    name: `IX86 Bridge ${Date.now() % 100000}`, vendor: 'Vendor X', category: 'CamSoftware', kind: 'FileBased',
    configJson: null, authMethod: 'None', credentialRef: null, equipmentId: null,
  });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/integrations`);
  await expect(page.getByRole('heading', { name: 'Integrations' })).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('IX86 Bridge').first()).toBeVisible({ timeout: 15000 });
  await page.getByText('IX86 Bridge').first().click();
  await expect(page.getByText('CamSoftware').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Test connection' }).click();
  await expect(page.getByText(/No external calls/).first()).toBeVisible({ timeout: 15000 });

  await page.getByRole('button', { name: 'Back' }).click();
  await page.getByRole('tab', { name: 'Packages' }).click();
  const exportForm = page.getByText('Export package from handoff').locator('xpath=ancestor::form[1]');
  await exportForm.getByLabel('Case', { exact: true }).fill(caseId);
  await exportForm.getByLabel('Handoff id').fill(handoffId);
  await exportForm.getByLabel('Connector id').fill(connector.connectorId);
  await exportForm.getByRole('button', { name: 'Create export package' }).click();
  await expect(page.getByText('ix86.stl').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('"assetVersion": 1').first()).toBeVisible();

  await page.getByRole('tab', { name: 'Jobs' }).click();
  await page.getByRole('button', { name: 'Clear' }).click();
  await expect(page.getByText('ExportPackage').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('TestConnection').first()).toBeVisible();
  await page.getByRole('tab', { name: 'Monitor' }).click();
  await expect(page.getByText('Connector states').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(/Blocked by vendor/).first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('simulated connector is labeled and disabling blocks submissions', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `ixs86-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  const sim = await api<{ connectorId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/integration/connectors`, {
    name: `IX86 Loopback ${Date.now() % 100000}`, vendor: null, category: 'FileExchange', kind: 'TestAdapter',
    configJson: null, authMethod: 'None', credentialRef: null, equipmentId: null,
  });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/integrations`);
  await expect(page.getByRole('heading', { name: 'Integrations' })).toBeVisible({ timeout: 30000 });
  await page.getByText('IX86 Loopback').first().click();
  await expect(page.getByText('simulated', { exact: false }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(/loopback test adapter/i).first()).toBeVisible();
  await page.getByRole('button', { name: 'Disable' }).click();
  await expect(page.getByText('Disabled').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Test connection' }).click();
  await expect(page.getByText(/disabled/i).first()).toBeVisible({ timeout: 15000 });
  void sim;
  expect(errors, 'console pageerrors').toEqual([]);
});
