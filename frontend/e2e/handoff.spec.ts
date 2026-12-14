// Batch82 real-browser handoff: exact version → production task → QC trace.
// Real API (:5299) + E2E DB + vite (:5290). Synthetic users only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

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

async function seedAcceptedCase(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, suffix: string) {
  const clinic = await (await request.post(`${API}/orgs/${orgId}/clinics`, {
    headers: auth,
    data: { name: `HO Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${orgId}/catalog/items`, {
    headers: auth,
    data: { code: `HO${suffix}`, name: 'HO Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `HO-${suffix}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  for (const action of ['submit', 'accept']) {
    const r = await request.post(`${API}/cases/${caseId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} accepted case`).toBe(200);
  }
  const up = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'ho-v1.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up.status()).toBe(201);
  const asset = await up.json();
  const taskRes = await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth,
    data: { title: 'Mill handoff crown', notes: null, assignedMembershipId: null, dueDate: null },
  });
  expect(taskRes.status()).toBe(201);
  const task = await taskRes.json();
  return { caseId, assetId: asset.assetId as string, version: asset.version as number, taskId: task.taskId as string };
}

test('handoff pins the exact version, links the task, and surfaces in case history', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `ho-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const { caseId, assetId, taskId } = await seedAcceptedCase(request, auth, seed.orgId, String(Date.now()).slice(-6));

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${assetId}`);
  await expect(page.getByRole('heading', { name: 'Design handoff' })).toBeVisible({ timeout: 30000 });
  // Link the receiving task explicitly (incoming would leave it unlinked).
  await page.getByLabel('Receiving task').selectOption(taskId);
  const confirm = page.getByRole('button', { name: 'Confirm handoff' });
  await expect(confirm).toBeEnabled({ timeout: 15000 });
  await confirm.click();
  await expect(page.getByText('Handoff recorded').first()).toBeVisible({ timeout: 15000 });
  const openTask = page.getByRole('link', { name: 'Open production task' });
  await expect(openTask).toHaveAttribute('href', `/org/${seed.orgId}/cases/${caseId}#task-${taskId}`);

  // Durable: reload keeps the handoff; case history shows the event.
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Design handoff' })).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('Active').first()).toBeVisible({ timeout: 15000 });
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByText('Design handoff recorded').first()).toBeVisible({ timeout: 30000 });

  expect(errors, 'console pageerrors').toEqual([]);
});

test('new version after handoff supersedes explicitly and preserves the original', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `hs-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const sfx = String(Date.now()).slice(-6);
  const { caseId, assetId, taskId } = await seedAcceptedCase(request, auth, seed.orgId, sfx);

  // First handoff pins v1.
  const h1 = await (await request.post(`${API}/cases/${caseId}/handoffs`, {
    headers: auth, data: { assetId, assetVersion: 1, taskId },
  })).json();

  // Revised asset v2, then superseding handoff via the API (same authorized flow).
  const up2 = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}&supersedesAssetId=${assetId}`, {
    headers: auth,
    multipart: { file: { name: 'ho-v2.stl', mimeType: 'model/stl', buffer: binaryStl(2) } },
  });
  expect(up2.status()).toBe(201);
  const v2 = await up2.json();
  const h2 = await request.post(`${API}/cases/${caseId}/handoffs`, {
    headers: auth,
    data: { assetId: v2.assetId, assetVersion: v2.version, taskId, supersedesHandoffId: h1.handoffId },
  });
  expect(h2.status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${assetId}`);
  await expect(page.getByRole('heading', { name: 'Design handoff' })).toBeVisible({ timeout: 30000 });
  // Original preserved as Superseded; new handoff Active — never silently replaced.
  await expect(page.getByText('Superseded').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Active').first()).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});
