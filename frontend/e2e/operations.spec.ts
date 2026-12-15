// Batch83 real-browser: operations overview + handoffs + team queue.
// Isolated stack (:5299/:5290) + E2E DB. Synthetic users only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

function binaryStl(): Buffer {
  const bytes = Buffer.alloc(84 + 50);
  bytes.writeUInt32LE(1, 80);
  const floats = [0, 0, 1, -8, -8, 0, 8, -8, 0, 0, 8, 0];
  let at = 84;
  for (const value of floats) {
    bytes.writeFloatLE(value, at);
    at += 4;
  }
  return bytes;
}

test('operations overview derives stage, blockers, and actions from real records', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `op-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const sfx = String(Date.now()).slice(-6);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth, data: { name: `OP Clinic ${sfx}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth, data: { code: `OP${sfx}`, name: 'OP Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `OP-${sfx}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json();
  const caseId = created.caseId as string;
  for (const action of ['submit', 'accept']) {
    const r = await request.post(`${API}/cases/${caseId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} accepted case`).toBe(200);
  }
  const up = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth, multipart: { file: { name: 'op-v1.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up.status()).toBe(201);
  const asset = await up.json();
  const taskRes = await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth, data: { title: 'Mill ops crown', notes: null, assignedMembershipId: null, dueDate: null },
  });
  expect(taskRes.status()).toBe(201);
  const insp = await request.post(`${API}/cases/${caseId}/inspections`, {
    headers: auth, data: { verdict: 'Fail', reason: 'chipped margin' },
  });
  expect(insp.status()).toBe(201);
  const ho = await request.post(`${API}/cases/${caseId}/handoffs`, {
    headers: auth, data: { assetId: asset.assetId, assetVersion: asset.version },
  });
  expect(ho.status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('Quality attention').first()).toBeVisible();
  await expect(page.getByText(/has no rework task yet/).first()).toBeVisible();
  await expect(page.getByRole('link', { name: 'Create design handoff' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Design handoff', exact: true }).first()).toBeVisible();
  await expect(page.getByText('Active').first()).toBeVisible({ timeout: 15000 });

  // Team queue surfaces the incoming handoff (no receiving task linked).
  await page.goto(`/org/${seed.orgId}/work`);
  await expect(page.getByRole('heading', { name: 'Workbench' })).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: /Incoming handoffs/ }).click();
  await expect(page.getByText('Handoff v1').first()).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});
