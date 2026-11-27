// Batch84 real-browser: dental prescription fields, operations traveler,
// studio tooth measurement, portal implant intake. Isolated stack + E2E DB.
import { expect, test } from './error-telemetry';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';

async function inviteToken(
  request: import('@playwright/test').APIRequestContext,
  invitationId: string,
): Promise<string> {
  const inbox = await getInboxDir(request);
  const names = await readdir(inbox);
  const name = names.filter((f) => f.startsWith(`invite-${invitationId.replace(/-/g, '')}`)).sort().at(-1)!;
  const text = await readFile(path.join(inbox, name), 'utf8');
  return /Accept-Token: (\S+)/.exec(text)![1];
}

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

async function seedDentalCase(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, suffix: string) {
  const clinic = await (await request.post(`${API}/orgs/${orgId}/clinics`, {
    headers: auth, data: { name: `D84 Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${orgId}/catalog/items`, {
    headers: auth, data: { code: `D84${suffix}`, name: 'D84 Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const groupId = '11111111-1111-4111-8111-111111111111';
  const created = await (await request.post(`${API}/orgs/${orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `D84-${suffix}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [
        { catalogItemId: item.itemId, tooth: '11', shade: 'A2', shadeSystem: 'Vita Classical', material: 'Zirconia', implantSystem: 'Astra', implantComponentRef: 'TX-4.0', quantity: 1, prosthesisGroupId: groupId, unitRole: 'Abutment' },
        { catalogItemId: item.itemId, tooth: '12', shade: 'A2', shadeSystem: 'Vita Classical', material: 'Zirconia', quantity: 1, prosthesisGroupId: groupId, unitRole: 'Pontic' },
      ],
    },
  })).json();
  const caseId = created.caseId as string;
  for (const action of ['submit', 'accept']) {
    const r = await request.post(`${API}/cases/${caseId}/${action}`, { headers: auth, data: {} });
    expect(r.status(), `${action} accepted case`).toBe(200);
  }
  const up = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}`, {
    headers: auth, multipart: { file: { name: 'd84.stl', mimeType: 'model/stl', buffer: binaryStl() } },
  });
  expect(up.status()).toBe(201);
  const asset = await up.json();
  const taskRes = await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth, data: { title: 'Mill D84 bridge', notes: null, assignedMembershipId: null, dueDate: null },
  });
  expect(taskRes.status()).toBe(201);
  const insp = await request.post(`${API}/cases/${caseId}/inspections`, {
    headers: auth, data: { verdict: 'Fail', reason: 'chipped margin' },
  });
  expect(insp.status()).toBe(201);
  const inspection = await insp.json();
  const obs = await request.post(`${API}/cases/${caseId}/inspections/${inspection.inspectionId}/observations`, {
    headers: auth, data: { item: 'Margin integrity', observedValue: 'continuous, no gap', unit: null, reference: null, result: 'Pass', evidenceAssetId: null },
  });
  expect(obs.status()).toBe(201);
  const task = await taskRes.json();
  return { caseId, assetId: asset.assetId as string, taskId: task.taskId as string };
}

test('dental fields persist, display, and drive operations + tooth measurement', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `d84-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const { caseId, assetId, taskId } = await seedDentalCase(request, auth, seed.orgId, String(Date.now()).slice(-6));

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible({ timeout: 30000 });
  // Dental fields render on the case lines.
  await expect(page.getByText('Vita Classical').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(/Astra/).first()).toBeVisible();
  await expect(page.getByText(/Abutment/).first()).toBeVisible();

  // Manufacturing traveler through the task row.
  await page.getByRole('button', { name: /Manufacturing operations/ }).click();
  await page.getByPlaceholder('Operation step, e.g. mill, sinter, polish…').fill('mill');
  await page.getByRole('button', { name: 'Record operation' }).click();
  const opRow = page.getByText('mill', { exact: true }).locator('xpath=ancestor::li[1]');
  await expect(opRow).toBeVisible({ timeout: 15000 });
  await opRow.getByRole('button', { name: 'Start' }).click();
  await expect(page.getByText('InProgress').first()).toBeVisible({ timeout: 15000 });

  // Observations recorded on the inspection render with measured values intact.
  await page.getByRole('button', { name: /Observations/ }).first().click();
  await expect(page.getByText('Margin integrity').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('continuous, no gap').first()).toBeVisible();

  // Studio tooth measurement persists on the exact asset.
  await page.goto(`/org/${seed.orgId}/studio?caseId=${caseId}&assetId=${assetId}`);
  await expect(page.getByRole('heading', { name: 'Model info' })).toBeVisible({ timeout: 30000 });
  await page.getByRole('button', { name: 'measure', exact: true }).click();
  const canvas = page.locator('canvas');
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  await page.mouse.click(box!.x + box!.width * 0.5, box!.y + box!.height * 0.5);
  await expect(page.getByText('Click the second point.')).toBeVisible({ timeout: 15000 });
  const box2 = await canvas.boundingBox();
  await page.mouse.click(box2!.x + box2!.width * 0.56, box2!.y + box2!.height * 0.54);
  await expect(page.getByText(/Measurement ready/)).toBeVisible({ timeout: 15000 });
  await page.getByPlaceholder(/Label/).fill('cusp tip');
  await page.getByPlaceholder('Tooth').fill('11');
  await page.getByRole('button', { name: 'Save measurement' }).click();
  await expect(page.getByText('cusp tip').first()).toBeVisible({ timeout: 15000 });
  const listed = await (await request.get(`${API}/cases/${caseId}/measurements?assetId=${assetId}`, { headers: auth })).json();
  expect(listed.length).toBe(1);
  expect(listed[0].tooth).toBe('11');
  void taskId;
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dentist submits an implant-aware prescription through the portal', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `dp84-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `DP84 Clinic ${Date.now() % 100000}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `DP84${Date.now() % 100000}`, name: 'DP84 Crown', category: 'Crown', unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  });
  const dentistEmail = `dp84-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinic.clinicId}/dentists`, { fullName: 'DP Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [roles.find((r) => r.name === 'Dentist')!.roleId], clinicId: clinic.clinicId,
  });
  await api('POST', '/invitations/accept', { token: await inviteToken(request, invite.invitationId), userName: `dpd${Date.now() % 100000}`, password: seed.password });

  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });
  await page.getByRole('button', { name: 'New order' }).click();
  await expect(page).toHaveURL(/\/portal\/order$/, { timeout: 15000 });
  await page.getByLabel('Patient ref').fill('DP84-1');
  await page.getByRole('button', { name: 'Continue' }).click();
  const catalogSelect = page.getByRole('combobox', { name: /Catalog item/ });
  await catalogSelect.selectOption(item.itemId);
  await page.getByLabel('Tooth').fill('11');
  await page.getByLabel('Shade', { exact: true }).fill('A2');
  await page.getByLabel('Shade system').fill('Vita Classical');
  await page.getByLabel('Implant system').fill('Astra');
  await page.getByLabel('Implant component ref').fill('TX-4.0');
  await page.getByRole('button', { name: 'Save and continue' }).click();
  await expect(page.getByText('Draft saved.')).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Continue' }).last().click();
  await expect(page.getByText('Astra').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Submit order' }).click();
  await expect(page.getByRole('heading', { name: 'Order submitted.' })).toBeVisible({ timeout: 15000 });

  // Lab intake stored the verbatim implant reference.
  const lab = await api<{ items: { caseId: string }[] }>('GET', `/orgs/${seed.orgId}/cases?status=Submitted&includeClosed=false&sort=due&page=1&pageSize=25`);
  expect(lab.items.length).toBeGreaterThan(0);
  const detail = await api<{ tooth: string; implantSystem: string | null; shadeSystem: string | null }[]>('GET', `/cases/${lab.items[0].caseId}/lines`);
  const line = detail.find((l) => l.tooth === '11')!;
  expect(line.implantSystem).toBe('Astra');
  expect(line.shadeSystem).toBe('Vita Classical');
  expect(errors, 'console pageerrors').toEqual([]);
});
