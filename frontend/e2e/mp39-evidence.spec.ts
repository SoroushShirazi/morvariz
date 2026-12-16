// Feature 39 evidence: real clinic collaboration workspace against the actual
// backend (Test DB only). No mocks: discussion → item → comment → resolve,
// ticket → annotation → approval → history, plus RTL/mobile/isolation states.

import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-39-clinic-collaboration/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=',
  'base64',
);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function tokenFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

async function seedClinicCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, tag: string, clinicName: string, patientRef: string,
) {
  const clinic = await (await request.post(`${API}/orgs/${orgId}/clinics`, {
    headers: auth,
    data: { name: clinicName, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${orgId}/catalog/items`, {
    headers: auth,
    data: { code: `F39${tag}`, name: 'F39 Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 110, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json() as { caseId: string };
  expect((await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  const upload = await request.post(`${API}/orgs/${orgId}/files?caseId=${created.caseId}`, {
    headers: auth,
    multipart: { file: { name: 'shade.png', mimeType: 'image/png', buffer: PNG } },
  });
  expect(upload.status()).toBe(201);
  const asset = await upload.json() as { assetId: string };
  expect((await request.put(`${API}/orgs/${orgId}/cases/${created.caseId}/assets/${asset.assetId}/portal-visibility`, {
    headers: auth, data: { visible: true },
  })).status()).toBe(200);
  return { clinicId: clinic.clinicId, caseId: created.caseId, assetId: asset.assetId };
}

async function inviteDentist(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, clinicId: string, email: string, userName: string, password: string,
) {
  await request.post(`${API}/clinics/${clinicId}/dentists`, {
    headers: auth, data: { fullName: 'F39 Dentist', email, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${orgId}/roles`, { headers: auth })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${orgId}/invitations`, {
    headers: auth, data: { email, roleIds: [dentistRole], clinicId },
  })).json() as { invitationId: string };
  const invitePrefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
  const { text: inviteText } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  expect(inviteToken).toBeTruthy();
  expect((await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName, password },
  })).status()).toBe(201);
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(240_000);

test('mp39 evidence: collaboration workspace discussion, request, annotation, approval and history', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp39-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const dentistEmail = `f39-${tag}@clinic.test`;
  const dentistUser = `f39dent${tag}`;
  const setup = await seedClinicCase(request, auth, seed.orgId, tag, `F39 Clinic ${tag}`, `F39-${tag}`);
  await inviteDentist(request, auth, seed.orgId, setup.clinicId, dentistEmail, dentistUser, seed.password);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 20_000 });
  await page.goto(`/portal/cases/${setup.caseId}`);
  await expect(page.getByText('Case collaboration')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-workspace-en.png');

  // Discussion: create session on the shared asset, then an item + comment + resolve.
  await page.getByRole('button', { name: 'New discussion' }).click();
  await page.getByPlaceholder('e.g. Shade match before sintering').fill('Shade match before sintering');
  await page.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.getByText('Shade match before sintering')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-discussion-en.png');

  await page.getByPlaceholder('Short note title').fill('Margin shade?');
  await page.getByPlaceholder('Full note detail…').fill('Does A2 match the canine?');
  await page.getByRole('button', { name: 'Post', exact: true }).first().click();
  await expect(page.getByText('Margin shade?').first()).toBeVisible({ timeout: 20_000 });

  await page.getByPlaceholder('Write your message…').fill('Confirmed from the chairside photo.');
  await page.getByRole('button', { name: 'Post', exact: true }).nth(1).click();
  await expect(page.getByText('Confirmed from the chairside photo.')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-comment-en.png');

  await page.getByPlaceholder(/Outcome or reason/).fill('Shade confirmed by both sides.');
  await page.getByRole('button', { name: 'Resolve', exact: true }).click();
  await expect(page.getByText('Shade confirmed by both sides.')).toBeVisible({ timeout: 20_000 });

  // Revision request.
  await page.getByRole('tab', { name: 'Revision requests' }).click();
  await page.getByRole('button', { name: 'New request' }).click();
  await page.getByPlaceholder('Request summary').fill('Polish the distal margin');
  await page.getByPlaceholder('What should change or be reviewed?').fill('The distal margin feels overextended.');
  await page.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.getByText('Polish the distal margin').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-request-en.png');

  // Image annotation: tap the shared image to pin coordinates, then post.
  await page.getByRole('tab', { name: 'Image notes' }).click();
  await expect(page.locator('img').first()).toBeVisible({ timeout: 20_000 });
  const img = page.locator('img').first();
  await img.click({ position: { x: 5, y: 5 } });
  await page.getByPlaceholder('Tap the image to set coordinates, then describe…').fill('Dark spot near the margin.');
  await page.getByRole('button', { name: 'Post', exact: true }).click();
  await expect(page.getByText('Dark spot near the margin.').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-annotation-en.png');

  // Approval decision on the shared asset version.
  await page.getByRole('tab', { name: 'Approvals' }).click();
  await page.getByPlaceholder(/Decision reason/).fill('Shade matches the reference photo.');
  await page.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.getByText('Shade matches the reference photo.').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-approval-en.png');

  // History + files tabs render the durable records.
  await page.getByRole('tab', { name: 'History' }).click();
  await expect(page.getByText('newest first')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-history-en.png');
  await page.getByRole('tab', { name: 'Files' }).click();
  await expect(page.getByText('shade.png').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-files-en.png');

  // Reload: everything must come from the server, never from page memory.
  await page.reload();
  await expect(page.getByText('Case collaboration')).toBeVisible({ timeout: 20_000 });
  await page.getByRole('tab', { name: 'Approvals' }).click();
  await expect(page.getByText('Shade matches the reference photo.').first()).toBeVisible({ timeout: 20_000 });
});

test('mp39 evidence: RTL, mobile, tablet and cross-clinic isolation', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp39i-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const setupA = await seedClinicCase(request, auth, seed.orgId, `${tag}a`, `F39 Clinic A ${tag}`, `F39A-${tag}`);
  const setupB = await seedClinicCase(request, auth, seed.orgId, `${tag}b`, `F39 Clinic B ${tag}`, `F39B-${tag}`);
  await inviteDentist(request, auth, seed.orgId, setupA.clinicId, `f39a-${tag}@clinic.test`, `f39adent${tag}`, seed.password);
  await inviteDentist(request, auth, seed.orgId, setupB.clinicId, `f39b-${tag}@clinic.test`, `f39bdent${tag}`, seed.password);

  await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); });
  await loginUI(page, `f39a-${tag}@clinic.test`, seed.password);
  await page.goto(`/portal/cases/${setupA.caseId}`);
  await expect.poll(async () => page.evaluate(() => document.documentElement.dir), { timeout: 20_000 }).toBe('rtl');
  await expect(page.getByText('همکاری پرونده')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-workspace-fa.png');

  // Cross-clinic isolation: dentist A cannot open clinic B's case.
  await page.goto(`/portal/cases/${setupB.caseId}`);
  await expect(page.getByText(/یافت نشد|Not found|خطا/i).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'collab-isolation-fa.png');

  // Mobile + tablet: no horizontal overflow, primary actions reachable.
  await page.goto(`/portal/cases/${setupA.caseId}`);
  await expect(page.getByText('همکاری پرونده')).toBeVisible({ timeout: 20_000 });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
  await shot(page, 'collab-mobile-fa.png');
  await page.setViewportSize({ width: 768, height: 1024 });
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
  await shot(page, 'collab-tablet-fa.png');
});
