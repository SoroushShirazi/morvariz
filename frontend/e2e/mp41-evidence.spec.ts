// Feature 41 evidence: customer-success workspace against the actual backend
// (Test DB only). No mocks: seed real clinics/cases/tickets/feedback via API,
// verify KPIs/trends/clinics/drill-down/follow-ups, then empty state, RTL,
// mobile and permission-denied states with genuine screenshots.

import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-41-customer-success-intelligence/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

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
test.setTimeout(240_000);

test('mp41 evidence: dashboard, drill-down, RTL, mobile, empty and forbidden states', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp41-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);

  // Seed: clinic + cases (submitted/completed) + complaint + low feedback.
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `CS Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `CS41${tag}`, name: 'CS41 Crown', category: 'Crown', unit: 'unit', basePrice: 80, currency: 'USD', description: null },
  })).json() as { itemId: string };
  async function makeCase(patient: string): Promise<string> {
    const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: patient, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json() as { caseId: string };
    await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
    return created.caseId;
  }
  const caseA = await makeCase(`CS41A-${tag}`);
  await request.post(`${API}/cases/${caseA}/accept`, { headers: auth });
  const caseDone = await makeCase(`CS41D-${tag}`);
  await request.post(`${API}/cases/${caseDone}/accept`, { headers: auth });
  await request.post(`${API}/cases/${caseDone}/complete`, { headers: auth });
  const caseOverdue = await makeCase(`CS41O-${tag}`);
  await request.post(`${API}/cases/${caseOverdue}/accept`, { headers: auth });

  const complaint = await request.post(`${API}/cases/${caseA}/tickets`, {
    headers: auth,
    data: { category: 'Complaint', priority: 'Normal', title: 'Shade complaint', description: 'Too dark.', shipmentId: null, dueDate: null },
  });
  expect(complaint.status()).toBe(201);
  const feedback = await request.post(`${API}/cases/${caseDone}/feedback`, {
    headers: auth, data: { score: 1, comment: 'Arrived late.', shipmentId: null },
  });
  expect(feedback.status()).toBe(201);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/analytics`);
  await page.getByRole('tab', { name: 'Customers' }).click();
  await expect(page.getByText('Customer Success Intelligence')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Submitted').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(`CS Clinic ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'cs-dashboard-en.png');

  // Drill-down into the clinic profile.
  await page.getByRole('button', { name: `CS Clinic ${tag}` }).first().click();
  await expect(page.getByText('Clinic profile')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Segment history', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'cs-drilldown-en.png');

  // Follow-up list surfaces the complaint/low-feedback clinic with reasons.
  await expect(page.getByText('Suggested follow-ups')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/Open complaint|Low feedback/i).first()).toBeVisible({ timeout: 20_000 });

  // Persian RTL + mobile on a fresh org (empty state).
  await page.getByRole('button', { name: /Sign out/i }).first().click();
  const seed2 = await seedOrg(request, `mp41e-${Date.now()}`);
  await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); });
  await loginUI(page, seed2.email, seed2.password);
  await page.goto(`/org/${seed2.orgId}/analytics`);
  await page.getByRole('tab', { name: /مشتریان|Customers/ }).click();
  await expect.poll(async () => page.evaluate(() => document.documentElement.dir), { timeout: 20_000 }).toBe('rtl');
  await expect(page.getByText('هوش موفقیت مشتری')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'cs-empty-fa.png');
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
  await shot(page, 'cs-mobile-fa.png');

  // Permission-denied: a clinic user hitting the route directly sees the
  // authorized error state, never internal data.
  await page.getByRole('button', { name: /خروج|Sign out/i }).first().click();
  const seed3 = await seedOrg(request, `mp41f-${Date.now()}`);
  const auth3 = await tokenFor(request, seed3.email, seed3.password, seed3.orgId);
  const clinic3 = await (await request.post(`${API}/orgs/${seed3.orgId}/clinics`, {
    headers: auth3,
    data: { name: `F Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const dentistEmail = `mp41-${tag}@clinic.test`;
  await request.post(`${API}/clinics/${clinic3.clinicId}/dentists`, {
    headers: auth3, data: { fullName: 'F Dentist', email: dentistEmail, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${seed3.orgId}/roles`, { headers: auth3 })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${seed3.orgId}/invitations`, {
    headers: auth3, data: { email: dentistEmail, roleIds: [dentistRole], clinicId: clinic3.clinicId },
  })).json() as { invitationId: string };
  const inbox = await getInboxDir(request);
  const inviteText = await readFile(path.join(inbox, `invite-${invitation.invitationId.replace(/-/g, '')}.txt`), 'utf8');
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName: `mp41dent${tag}`, password: seed3.password },
  });
  await page.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, dentistEmail, seed3.password);
  await page.goto(`/org/${seed3.orgId}/analytics`);
  await page.getByRole('tab', { name: 'Customers' }).click();
  await expect(page.getByRole('alert').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'cs-forbidden-en.png');
});
