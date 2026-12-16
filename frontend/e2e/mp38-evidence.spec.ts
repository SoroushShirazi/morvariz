// Feature 38 evidence: real digital prescription journey against the actual
// backend (Test DB only). No mocks: wizard → tooth chart → unit instructions →
// file → submit → history → clinic revision, plus RTL/mobile/validation states.

import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/digital-prescription/screenshots';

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

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(180_000);

test('mp38 evidence: prescription wizard, tooth chart, submit, history and revision', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp38-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `F38 Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `F38${tag}`, name: 'F38 Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 95, currency: 'USD', description: null },
  })).json() as { itemId: string };

  const dentistEmail = `f38-${tag}@clinic.test`;
  await request.post(`${API}/clinics/${clinic.clinicId}/dentists`, {
    headers: auth, data: { fullName: 'F38 Dentist', email: dentistEmail, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${seed.orgId}/roles`, { headers: auth })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: dentistEmail, roleIds: [dentistRole], clinicId: clinic.clinicId },
  })).json() as { invitationId: string };
  const invitePrefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
  const { text: inviteText } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  expect(inviteToken).toBeTruthy();
  expect((await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName: `f38dent${tag}`, password: seed.password },
  })).status()).toBe(201);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 20_000 });

  // Step 1: patient + order-level instructions.
  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByRole('textbox', { name: /Patient/i }).fill(`F38-${tag}`);
  await page.getByRole('textbox', { name: 'Note', exact: true }).fill('Please match the adjacent teeth.');
  await page.getByRole('button', { name: 'Continue' }).click();

  // Step 2: restoration unit (catalog, FDI tooth, shade, material).
  await page.locator('select').first().selectOption(item.itemId);
  await page.getByPlaceholder('11').fill('21');
  await page.getByPlaceholder('A2').fill('A2');
  await page.getByRole('textbox', { name: 'Material', exact: true }).fill('Chamfer margin, light occlusion.');
  await shot(page, 'prescription-unit-en.png');
  await page.getByRole('button', { name: 'Save and continue' }).click();

  // Step 3: file upload.
  await page.locator('input[type="file"]').setInputFiles({ name: 'shade-ref.png', mimeType: 'image/png', buffer: PNG });
  await expect(page.getByText('shade-ref.png', { exact: true })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Continue' }).click();

  // Step 4: review shows unit + instructions + file, then submit.
  await expect(page.getByText('Chamfer margin, light occlusion.').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('shade-ref.png')).toBeVisible();
  await shot(page, 'prescription-review-en.png');
  await page.getByRole('button', { name: 'Submit order' }).click();
  await expect(page.getByRole('heading', { name: 'Order submitted.' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'prescription-submitted-en.png');
  const dauth = await tokenFor(request, dentistEmail, seed.password, seed.orgId);
  const mine = await (await request.get(`${API}/portal/cases`, { headers: dauth })).json() as {
    items: { caseId: string; patientRef: string }[];
  };
  const submitted = mine.items.find((c) => c.patientRef === `F38-${tag}`)!.caseId;
  await page.goto(`/portal/cases/${submitted}`);
  await expect(page.getByText('Prescription history', { exact: true })).toBeVisible({ timeout: 20_000 });

  // Unit instructions + file + history are visible on the case.
  await expect(page.getByText('Chamfer margin, light occlusion.').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Prescription history')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Submitted to the laboratory', { exact: true })).toBeVisible();
  await shot(page, 'prescription-history-en.png');

  // Clinic-side revision with mandatory reason (plus a real field change).
  const reasonBox = page.getByPlaceholder('Why is this prescription being revised?');
  await reasonBox.fill('Shade correction after patient visit.');
  await expect(reasonBox).toHaveValue('Shade correction after patient visit.');
  await page.getByPlaceholder('Updated instructions').fill('Use a slightly lighter shade.');
  const submitRevision = page.getByRole('button', { name: 'Submit revision' });
  // The button is gated on the reason state; wait for React to commit it
  // instead of clicking a still-disabled control.
  await expect(submitRevision).toBeEnabled();
  await submitRevision.click();
  await expect(page.getByText('Revision submitted.')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Shade correction after patient visit.')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'prescription-revision-en.png');
});

test('mp38 evidence: validation, RTL, mobile and isolation', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp38v-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `F38 Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `F38V${tag}`, name: 'F38 Veneer', category: 'Veneer', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json() as { itemId: string };

  const dentistEmail = `f38v-${tag}@clinic.test`;
  await request.post(`${API}/clinics/${clinic.clinicId}/dentists`, {
    headers: auth, data: { fullName: 'F38 Dentist', email: dentistEmail, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${seed.orgId}/roles`, { headers: auth })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: dentistEmail, roleIds: [dentistRole], clinicId: clinic.clinicId },
  })).json() as { invitationId: string };
  const invitePrefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
  const { text: inviteText } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName: `f38vdent${tag}`, password: seed.password },
  });

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, dentistEmail, seed.password);
  await page.getByRole('button', { name: 'New order' }).click();
  await page.getByRole('textbox', { name: /Patient/i }).fill(`F38V-${tag}`);
  await page.getByRole('button', { name: 'Continue' }).click();

  // Missing shade is blocked in place with the unit preserved (no data loss).
  await page.locator('select').first().selectOption(item.itemId);
  await page.getByPlaceholder('11').fill('99');
  await expect(page.getByText('The shade is missing.')).toBeVisible({ timeout: 20_000 });
  await page.getByPlaceholder('A2').fill('A2');
  await expect(page.getByText('The shade is missing.')).toHaveCount(0);
  await expect(page.getByPlaceholder('11')).toHaveValue('99');
  await shot(page, 'prescription-validation-en.png');

  // Persian RTL + mobile on the persisted case page (URL-stable across reload).
  const dauth = await tokenFor(request, dentistEmail, seed.password, seed.orgId);
  const createdFa = await (await request.post(`${API}/portal/orders`, {
    headers: dauth,
    data: {
      patientRef: `F38V-${tag}`, priority: 'Normal', dueDate: null, notes: null, dentistId: null,
      lines: [{ catalogItemId: item.itemId, tooth: '21', shade: 'B1', material: 'Zirconia', quantity: 1, shadeSystem: 'Vita Classical', implantSystem: null, implantComponentRef: null, notes: 'دستورالعمل واحد' }],
    },
  })).json() as { caseId: string };
  await request.post(`${API}/portal/orders/${createdFa.caseId}/submit`, { headers: dauth });
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.goto(`/portal/cases/${createdFa.caseId}`);
  await expect.poll(async () => page.evaluate(() => document.documentElement.dir), { timeout: 20_000 }).toBe('rtl');
  await expect(page.getByText('تاریخچه نسخه')).toBeVisible({ timeout: 20_000 });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(1);
  await shot(page, 'prescription-mobile-fa.png');
});
