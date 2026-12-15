// G06-S2 dentist portal end to end: invite → accept → dentist login lands in
// /portal (never the lab workspace), sees only their clinic's cases, opens a
// limited detail (no prices/internal fields), and other-clinic cases are a
// blind error — never leaked data. Real UI + real API.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

async function inviteToken(
  request: import('@playwright/test').APIRequestContext,
  invitationId: string,
): Promise<string> {
  const file = `invite-${invitationId.replace(/-/g, '')}.txt`;
  // Delivery is asynchronous (broker + worker poll); poll via the shared
  // inbox helper instead of racing the first write.
  const { text } = await waitForInboxFileMatching(request, (name, body) =>
    name === file ? body : null);
  const match = /Accept-Token: (\S+)/.exec(text);
  if (!match) throw new Error(`No accept token in ${file}`);
  return match[1];
}

test('dentist portal shows only my clinic cases with limited fields', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `portal-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };

  async function api<T>(method: 'GET' | 'POST', url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    const t = await r.text();
    return (t ? JSON.parse(t) : {}) as T;
  }

  const clinicA = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Portal Clinic A ${Date.now() % 100000}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const clinicB = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Portal Clinic B ${Date.now() % 100000}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const item = (await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `PC${Date.now() % 100000}`, name: 'Portal Crown', category: 'Crown',
    unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  })).itemId;
  async function makeCase(clinicId: string, patient: string): Promise<{ caseId: string; caseNumber: string; patientRef: string }> {
    const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
      clinicId, dentistId: null, patientRef: patient, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    });
    await api('POST', `/cases/${created.caseId}/submit`);
    await api('POST', `/cases/${created.caseId}/accept`);
    const fetched = await api<{ caseNumber: string }>('GET', `/cases/${created.caseId}`);
    return { caseId: created.caseId, caseNumber: fetched.caseNumber, patientRef: patient };
  }
  const caseA = await makeCase(clinicA, `PORT-A-${Date.now()}`);
  const caseB = await makeCase(clinicB, `PORT-B-${Date.now()}`);

  const dentistEmail = `portal-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinicA}/dentists`, { fullName: 'Portal Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole], clinicId: clinicA,
  });
  await api('POST', '/invitations/accept', {
    token: await inviteToken(request, invite.invitationId), userName: `portaldent${Date.now() % 100000}`, password: seed.password,
  });

  // Dentist login lands in the portal shell, never the lab workspace.
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });
  await expect(page.getByRole('heading', { level: 1 })).toContainText('Dentist portal', { timeout: 15000 });

  // Only my clinic's case is listed.
  await expect(page.getByRole('link', { name: caseA.caseNumber })).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('link', { name: caseB.caseNumber })).toHaveCount(0);
  await expect(page.getByText(caseA.patientRef)).toBeVisible();

  // Limited detail: tooth/shade present, no money anywhere.
  await page.getByRole('link', { name: caseA.caseNumber }).click();
  await expect(page).toHaveURL(new RegExp(`/portal/cases/${caseA.caseId}$`), { timeout: 15000 });
  await expect(page.getByText('11', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('A2', { exact: false }).first()).toBeVisible();
  await expect(page.locator('body')).not.toContainText('USD');

  // S4: the clinic attaches a scan to the working case; the lab sees it linked.
  // (Uploads to completed cases conflict by design — tested at the API level.)
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  await page.locator('input[type="file"]').setInputFiles({ name: 'scan.png', mimeType: 'image/png', buffer: png });
  await expect(page.getByText('scan.png', { exact: true })).toBeVisible({ timeout: 15000 });
  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: 'Download scan.png', exact: true }).click();
  expect((await downloadPromise).suggestedFilename()).toBe('scan.png');
  const linked = await api<{ assetId: string }[]>('GET', `/cases/${caseA.caseId}/attachments`);
  expect(linked.length).toBe(1);

  // Junk bytes with an image name are rejected without touching the case.
  const filesSection = page.locator('section', { has: page.getByRole('heading', { name: 'Files' }) });
  await page.locator('input[type="file"]').setInputFiles({ name: 'evil.png', mimeType: 'image/png', buffer: Buffer.from('NOT A PNG AT ALL....') });
  await expect(filesSection.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('evil.png', { exact: true })).toHaveCount(0);

  // Other clinic's case by direct URL: blind error, never the case.
  await page.goto(`/portal/cases/${caseB.caseId}`);
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(caseB.caseNumber, { exact: true })).toHaveCount(0);

  // S3: the lab ships the case; the dentist sees tracking, replies, and reads
  // the lab's message — all inside the portal, no lab internals.
  await page.goto(`/portal/cases/${caseA.caseId}`);
  await expect(page.getByRole('heading', { name: 'Shipments' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('No shipments yet.')).toBeVisible();
  // Terminal cases lock portal writes, so the dentist replies while the case
  // is still active (before completion/dispatch).
  await page.getByPlaceholder(/Write your reply/).fill('Thanks — please hurry the shade try-in.');
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.getByText('Thanks — please hurry the shade try-in.')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('You', { exact: true })).toBeVisible();
  // Physical dispatch requires an approved quality release (inspection →
  // observation → review → release request → approve).
  const inspectionId = (await api<{ inspectionId: string }>(
    'POST', `/cases/${caseA.caseId}/inspections`,
    { taskId: null, verdict: 'Pass', reason: 'E2E final conformity check', templateId: null, templateRevisionNumber: null },
  )).inspectionId;
  await api('POST', `/cases/${caseA.caseId}/inspections/${inspectionId}/observations`, {
    item: 'final-conformity', observedValue: 'Visual and dimensional check complete', unit: null,
    reference: 'E2E synthetic fixture - not a laboratory requirement', result: 'Pass', evidenceAssetId: null,
  });
  await api('POST', `/quality/inspections/${inspectionId}/review`, {
    decision: 'Approve', note: 'Independent review: result and evidence verified.',
  });
  const releaseId = (await api<{ releaseId: string }>(
    'POST', `/cases/${caseA.caseId}/quality-releases`, { note: 'E2E release request' },
  )).releaseId;
  await api('POST', `/quality/releases/${releaseId}/decision`, {
    decision: 'Approve', note: 'E2E release approved',
  });
  await api('POST', `/cases/${caseA.caseId}/complete`);
  const draft = await api<{ shipmentId: string }>('POST', `/orgs/${seed.orgId}/shipments`, { caseId: caseA.caseId });
  await api('POST', `/shipments/${draft.shipmentId}/ready`);
  await api('POST', `/shipments/${draft.shipmentId}/handover`, { method: 'CourierManual', trackingRef: 'TRK-E2E-1' });
  await page.reload();
  await expect(page.getByText('TRK-E2E-1')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('CourierManual')).toBeVisible();
  await expect(page.getByText('Thanks — please hurry the shade try-in.')).toBeVisible();
  await api('POST', `/cases/${caseA.caseId}/notes`, { body: 'On it — milling today.', kind: 'Message', replyToNoteId: null, attachmentAssetId: null });
  await page.reload();
  await expect(page.getByText('On it — milling today.')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Laboratory', { exact: true })).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('portal dashboard, tracking stepper, files, and terminal lock', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const seed = await seedOrg(request, `pdash-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown, multipart?: unknown): Promise<T> {
    const opts: Record<string, unknown> = multipart
      ? { method, headers: auth, multipart }
      : { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined };
    const r = await request.fetch(`${API}${url}`, opts as never);
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinicId = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'Dash Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const itemId = (await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `PD${Date.now() % 100000}`, name: 'Dash Crown', category: 'Crown', unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  })).itemId;
  async function makeCase(patient: string, priority: string): Promise<{ caseId: string; caseNumber: string }> {
    const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
      clinicId, dentistId: null, patientRef: patient, priority, dueDate: null, notes: null,
      lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    });
    await api('POST', `/cases/${created.caseId}/submit`);
    const fetched = await api<{ caseNumber: string }>('GET', `/cases/${created.caseId}`);
    return { caseId: created.caseId, caseNumber: fetched.caseNumber };
  }
  const rush = await makeCase(`RUSH-${Date.now()}`, 'Rush');
  const normal = await makeCase(`NORM-${Date.now()}`, 'Normal');
  await api('POST', `/cases/${normal.caseId}/accept`);
  const done = await makeCase(`DONE-${Date.now()}`, 'Normal');
  await api('POST', `/cases/${done.caseId}/accept`);
  // Physical dispatch requires an approved quality release (inspection →
  // observation → independent review → release request → approve).
  const inspectionId = (await api<{ inspectionId: string }>(
    'POST', `/cases/${done.caseId}/inspections`,
    { taskId: null, verdict: 'Pass', reason: 'E2E final conformity check', templateId: null, templateRevisionNumber: null },
  )).inspectionId;
  await api('POST', `/cases/${done.caseId}/inspections/${inspectionId}/observations`, {
    item: 'final-conformity', observedValue: 'Visual and dimensional check complete', unit: null,
    reference: 'E2E synthetic fixture - not a laboratory requirement', result: 'Pass', evidenceAssetId: null,
  });
  await api('POST', `/quality/inspections/${inspectionId}/review`, {
    decision: 'Approve', note: 'Independent review: result and evidence verified.',
  });
  const releaseId = (await api<{ releaseId: string }>(
    'POST', `/cases/${done.caseId}/quality-releases`, { note: 'E2E release request' },
  )).releaseId;
  await api('POST', `/quality/releases/${releaseId}/decision`, {
    decision: 'Approve', note: 'E2E release approved',
  });
  await api('POST', `/cases/${done.caseId}/complete`);
  const shipment = await api<{ shipmentId: string }>('POST', `/orgs/${seed.orgId}/shipments`, { caseId: done.caseId });
  await api('POST', `/shipments/${shipment.shipmentId}/ready`);
  await api('POST', `/shipments/${shipment.shipmentId}/handover`, { method: 'CourierManual', trackingRef: 'TRK-DASH-1' });
  await api('POST', `/shipments/${shipment.shipmentId}/deliver`, { receiverName: 'Reception' });
  await api('POST', `/cases/${rush.caseId}/notes`, { body: 'Please hurry this one.', kind: 'Message', replyToNoteId: null, attachmentAssetId: null });

  const dentistEmail = `pdash-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinicId}/dentists`, { fullName: 'Dash Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole], clinicId,
  });
  const token = await inviteToken(request, invite.invitationId);
  await api('POST', '/invitations/accept', { token, userName: `pdd${Date.now() % 100000}`, password: seed.password });

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });

  // Dashboard: clinic identity, attention, honest metrics.
  await expect(page.getByText('Dash Clinic').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { name: 'Needs attention' })).toBeVisible();
  const attention = page.locator('section', { has: page.getByRole('heading', { name: 'Needs attention' }) });
  await expect(attention.getByRole('link', { name: new RegExp(rush.caseNumber) })).toBeVisible();
  await expect(attention.getByRole('link', { name: new RegExp(normal.caseNumber) })).toHaveCount(0);
  // Metrics: 2 active, 1 attention (rush submitted shows once, as rush).
  await expect(page.getByText('Recently completed')).toBeVisible();
  await expect(page.getByRole('link', { name: new RegExp(done.caseNumber) }).first()).toBeVisible();

  // Server-side status filter narrows the list and lands in the URL.
  await page.getByLabel('Status').selectOption('Submitted');
  await expect(page).toHaveURL(/status=Submitted/);
  await expect(page.getByRole('link', { name: new RegExp(rush.caseNumber) }).first()).toBeVisible({ timeout: 15000 });
  await page.getByLabel('Status').selectOption('');
  await expect(page).not.toHaveURL(/status=/);

  // Tracking detail: explanation, stepper, shipment dates, file batch.
  await page.getByRole('link', { name: new RegExp(done.caseNumber) }).first().click();
  await expect(page).toHaveURL(new RegExp(`/portal/cases/${done.caseId}$`), { timeout: 15000 });
  await expect(page.getByText('Laboratory work is finished.')).toBeVisible({ timeout: 15000 });
  const tracking = page.locator('section').first();
  await expect(tracking.getByText('Delivered')).toBeVisible();
  await expect(page.getByText('TRK-DASH-1')).toBeVisible();
  // Terminal cases lock the file dropzone (server 409s regardless).
  await expect(page.getByText('This order is closed — no new files can be added.')).toBeVisible();
  await expect(page.locator('input[type="file"]')).toHaveCount(0);

  // Working case: batch file upload through the UI.
  await page.getByRole('link', { name: 'Back to orders' }).click();
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });
  await page.getByRole('link', { name: new RegExp(normal.caseNumber) }).first().click();
  await expect(page.getByText('The laboratory accepted the order and is working on it.')).toBeVisible({ timeout: 15000 });
  const filesSection = page.locator('section', { has: page.getByRole('heading', { name: 'Files' }) });
  await filesSection.locator('input[type="file"]').setInputFiles([
    { name: 'portal-a.png', mimeType: 'image/png', buffer: png },
    { name: 'portal-b.png', mimeType: 'image/png', buffer: png },
  ]);
  await expect(filesSection.getByText('portal-a.png', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(filesSection.getByText('portal-b.png', { exact: true })).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dentist creates, resumes, and submits an order through the portal wizard', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const seed = await seedOrg(request, `porder-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown, multipart?: unknown): Promise<T> {
    const opts: Record<string, unknown> = multipart
      ? { method, headers: auth, multipart }
      : { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined };
    const r = await request.fetch(`${API}${url}`, opts as never);
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinicId = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'Order Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `PO${Date.now() % 100000}`, name: 'Order Crown', category: 'Crown', unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  });
  const dentistEmail = `porder-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinicId}/dentists`, { fullName: 'Order Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole], clinicId,
  });
  const token = await inviteToken(request, invite.invitationId);
  await api('POST', '/invitations/accept', { token, userName: `pod${Date.now() % 100000}`, password: seed.password });

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });

  // Step 1: identity.
  await page.getByRole('button', { name: 'New order' }).click();
  await expect(page).toHaveURL(/\/portal\/order$/, { timeout: 15000 });
  await page.getByLabel('Patient ref').fill('PORTAL-1');
  await page.getByRole('button', { name: 'Continue' }).click();

  // Step 2: restoration line from the clinic-safe catalog (no prices shown).
  // Batch73: combobox role (the per-line validation <ul> shares the label text).
  const catalogSelect = page.getByRole('combobox', { name: /Catalog item/ });
  await expect(catalogSelect.locator('option', { hasText: 'Order Crown' })).toHaveCount(1, { timeout: 15000 });
  await expect(page.locator('form, body')).not.toContainText('USD');
  await catalogSelect.selectOption(item.itemId);
  await page.getByLabel('Tooth').fill('11');
  await page.getByLabel('Shade', { exact: true }).fill('A2');
  await page.getByRole('button', { name: 'Save and continue' }).click();

  // Step 3: attach a scan to the draft, then review.
  await expect(page.getByText('Draft saved.')).toBeVisible({ timeout: 15000 });
  await page.locator('input[type="file"]').setInputFiles({ name: 'scan.png', mimeType: 'image/png', buffer: png });
  await expect(page.getByText('scan.png', { exact: true })).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Continue' }).last().click();

  // Step 4: review + submit.
  await expect(page.getByText('PORTAL-1')).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Submit order' }).click();
  await expect(page.getByRole('heading', { name: 'Order submitted.' })).toBeVisible({ timeout: 15000 });

  // The submitted order lands in the portal list and in lab intake.
  await page.getByRole('link', { name: 'Back to orders' }).click();
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });
  const dentistLogin = await loginWithRetry(request, { userOrEmail: dentistEmail, password: seed.password, organizationId: seed.orgId });
  const dentistAuth = { Authorization: `Bearer ${((await dentistLogin.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function dentistApi<T>(method: string, url: string): Promise<T> {
    const r = await request.fetch(`${API}${url}`, { method, headers: dentistAuth });
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const submitted = await dentistApi<{ items: { caseId: string; status: string }[] }>('GET', `/portal/cases?status=Submitted&page=1&pageSize=25`);
  expect(submitted.items.length).toBeGreaterThan(0);
  const labVisible = await api<{ total: number }>('GET', `/orgs/${seed.orgId}/cases?status=Submitted&includeClosed=false&sort=due&page=1&pageSize=25`);
  expect(labVisible.total).toBeGreaterThan(0);

  // Duplicate suspicion surfaces instead of a silent twin.
  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByLabel('Patient ref').fill('PORTAL-1');
  await page.getByRole('button', { name: 'Continue' }).click();
  await page.getByRole('combobox', { name: /Catalog item/ }).selectOption(item.itemId);
  await page.getByLabel('Tooth').fill('11');
  await page.getByLabel('Shade', { exact: true }).fill('A2');
  await page.getByRole('button', { name: 'Save and continue' }).click();
  await expect(page.getByText('Possible duplicate')).toBeVisible({ timeout: 15000 });

  // Resume: the unsubmitted duplicate draft reopens prefilled and submits.
  const drafts = await dentistApi<{ items: { caseId: string; status: string }[] }>('GET', `/portal/cases?status=Draft&page=1&pageSize=25`);
  const draftId = drafts.items[0].caseId as string;
  await page.goto(`/portal/order?draft=${draftId}`);
  await expect(page.getByLabel('Patient ref')).toHaveValue('PORTAL-1', { timeout: 15000 });
  await page.getByRole('button', { name: 'Continue' }).click();
  await page.getByRole('button', { name: 'Save and continue' }).click();
  await page.getByRole('button', { name: 'Continue' }).last().click();
  await page.getByRole('button', { name: 'Submit order' }).click();
  await expect(page.getByRole('heading', { name: 'Order submitted.' })).toBeVisible({ timeout: 15000 });
  const emptyDrafts = await dentistApi<{ items: unknown[] }>('GET', `/portal/cases?status=Draft&page=1&pageSize=25`);
  expect(emptyDrafts.items.length).toBe(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('portal file sizes scale beyond kilobytes', async ({ page, request }) => {
  // Phase 71: the portal size formatter must switch units (B/KB/MB), not
  // print raw kilobyte counts for multi-megabyte scans.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const seed = await seedOrg(request, `pmb-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown, multipart?: unknown): Promise<T> {
    const opts: Record<string, unknown> = multipart
      ? { method, headers: auth, multipart }
      : { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined };
    const r = await request.fetch(`${API}${url}`, opts as never);
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinicId = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'Big Files Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const itemId = (await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `MB${Date.now() % 100000}`, name: 'MB Crown', category: 'Crown', unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  })).itemId;
  const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
    clinicId, dentistId: null, patientRef: `MB-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null,
    lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
  });
  await api('POST', `/cases/${created.caseId}/submit`);
  await api('POST', `/cases/${created.caseId}/accept`);
  // Upload through the dentist UI (not the lab endpoint): lab uploads are
  // lab-internal by design (M115 portalVisible:false) and stay hidden until
  // explicitly shared, so only a portal upload exercises the portal size tiers.
  const dentistEmail = `dentmb-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinicId}/dentists`, { fullName: 'MB Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole], clinicId,
  });
  await api('POST', '/invitations/accept', {
    token: await inviteToken(request, invite.invitationId), userName: `dentmb${Date.now() % 100000}`, password: seed.password,
  });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, dentistEmail, seed.password);
  await page.goto(`/portal/cases/${created.caseId}`);
  const big = Buffer.concat([png, Buffer.alloc(1500000)]);
  await page.locator('input[type="file"]').setInputFiles({ name: 'big-scan.png', mimeType: 'image/png', buffer: big });
  const filesSection = page.locator('section', { has: page.getByRole('heading', { name: 'Files' }) });
  await expect(filesSection.getByText('big-scan.png', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(filesSection.getByText('1.4 MB')).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('clinic approvals are visible and decidable through the portal UI', async ({ page, request }) => {
  // Phase 71: the collaboration decision route is gated on portal.approve.
  // The negative permission matrix (read-only / approve-only / scope-less /
  // closed account → 403) is covered by PortalCollaborationTests at the API
  // level; this spec proves the approver actually sees the Approvals tab and
  // decision form and can record a decision through the UI.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const seed = await seedOrg(request, `papr-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown, multipart?: unknown): Promise<T> {
    const opts: Record<string, unknown> = multipart
      ? { method, headers: auth, multipart }
      : { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined };
    const r = await request.fetch(`${API}${url}`, opts as never);
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinicId = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'Approve Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  })).clinicId;
  const itemId = (await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `AP${Date.now() % 100000}`, name: 'Approve Crown', category: 'Crown', unit: 'unit', basePrice: 90, currency: 'USD', description: null,
  })).itemId;
  const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
    clinicId, dentistId: null, patientRef: `AP-${Date.now()}`, priority: 'Normal', dueDate: null, notes: null,
    lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
  });
  await api('POST', `/cases/${created.caseId}/submit`);
  await api('POST', `/cases/${created.caseId}/accept`);

  // Lab uploads a shade photo and shares it with the portal: approvals bind
  // an exact shared asset version, so an unshared file could never be decided.
  const upload = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${created.caseId}`, {
    headers: auth, multipart: { file: { name: 'shade.png', mimeType: 'image/png', buffer: png } },
  });
  if (!upload.ok()) throw new Error(`POST files → ${upload.status()}: ${(await upload.text()).slice(0, 300)}`);
  const assetId = ((await upload.json()) as { assetId: string }).assetId;
  const share = await request.put(
    `${API}/orgs/${seed.orgId}/cases/${created.caseId}/assets/${assetId}/portal-visibility`,
    { headers: { ...auth, 'Content-Type': 'application/json' }, data: JSON.stringify({ visible: true }) });
  if (!share.ok()) throw new Error(`PUT portal-visibility → ${share.status()}: ${(await share.text()).slice(0, 300)}`);

  const dentistEmail = `papr-${Date.now()}@clinic.test`;
  await api('POST', `/clinics/${clinicId}/dentists`, { fullName: 'Approve Dentist', email: dentistEmail, phone: null, specialty: null });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole], clinicId,
  });
  await api('POST', '/invitations/accept', {
    token: await inviteToken(request, invite.invitationId), userName: `papd${Date.now() % 100000}`, password: seed.password,
  });

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15000 });

  const fetched = await api<{ caseNumber: string }>('GET', `/cases/${created.caseId}`);
  await page.getByRole('link', { name: fetched.caseNumber }).click();
  await expect(page).toHaveURL(new RegExp(`/portal/cases/${created.caseId}$`), { timeout: 15000 });

  // The approver (Dentist role carries portal.approve) sees the Approvals tab
  // with the decision form bound to the shared file.
  await page.getByRole('tab', { name: 'Approvals' }).click();
  await expect(page.getByText('Record decision')).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('option', { name: 'shade.png' })).toBeAttached({ timeout: 15000 });

  const reason = `Shade matches the reference ${Date.now()}`;
  const form = page.locator('form', { has: page.getByText('Record decision') });
  await form.getByPlaceholder('Decision reason (3–1000 chars)…').fill(reason);
  await form.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.getByText(reason)).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
