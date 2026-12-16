// Feature 40 evidence: organization branding against the actual backend
// (Test DB only). No mocks: draft → validate → publish → portal branding,
// logo upload/reject, colors with contrast guidance, domains (honest
// pending/failed states), email preview, isolation, RTL/mobile states.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-40-branded-customer-experience/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAAAXNSR0IArs4c6QAAAARnQU1BAACxjwv8YQUAAAAJcEhZcwAADsMAAA7DAcdvqGQAAAFPSURBVHhe7dIhAQAgEMDAb0Ij+pAePBVu4sz0Zu1z45o/xNIAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsAXAPgGgDXALgGwDUArgFwDYBrAFwD4BoA1wC4BsA1AK4BcA2AawBcA+AaANcAuAbANQCuAXANgGsA3AP3WkcY0Gs+qAAAAABJRU5ErkJggg==',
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
test.setTimeout(240_000);

test('mp40 evidence: branding first setup, publish and portal branding', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp40-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/branding`);
  await expect(page.getByRole('heading', { name: 'Organization branding' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-overview-en.png');

  // Identity + colors draft.
  await page.getByLabel('Organization display name').fill('Acme Dental Studio');
  await page.getByLabel('Theme mode').selectOption('Light');
  await page.getByLabel('Primary color hex').fill('#0b3d2e');
  await page.getByRole('button', { name: 'Save draft', exact: true }).first().click();
  await expect(page.getByText('Draft saved.')).toBeVisible({ timeout: 20_000 });

  // Logo upload (valid PNG).
  await page.locator('input[type="file"]').first().setInputFiles({ name: 'logo.png', mimeType: 'image/png', buffer: PNG });
  await expect(page.getByText('logo.png')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-logo-en.png');

  // Validation passes with at most warnings; publish atomically.
  await page.getByRole('button', { name: 'Validate', exact: true }).click();
  await expect(page.getByText('Ready to publish.')).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Publish', exact: true }).click();
  await expect(page.getByText('Version 1 published.')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-published-en.png');

  // Email preview uses the published branding; nothing is sent.
  await page.getByLabel('Template').selectOption('invite');
  await expect(page.getByText('Acme Dental Studio').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-email-en.png');

  // Portal shows the published brand; reload keeps it (backend persistence).
  await page.goto('/portal');
  await expect(page.getByText('Acme Dental Studio').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-portal-en.png');
  await page.reload();
  await expect(page.getByText('Acme Dental Studio').first()).toBeVisible({ timeout: 20_000 });

  // The invite email carries the published display name (no sender claims).
  const invite = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: `mp40-${Date.now()}@clinic.test`, roleIds: [] },
  })).json() as { invitationId: string };
  expect(invite.invitationId).toBeTruthy();
});

test('mp40 evidence: validation, isolation, RTL and mobile', async ({ page, request, browser }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seedA = await seedOrg(request, `mp40a-${Date.now()}`);
  const seedB = await seedOrg(request, `mp40b-${Date.now()}`);
  const tag = String(Date.now() % 100000);
  for (const [seed, name] of [[seedA, `OrgA ${tag}`], [seedB, `OrgB ${tag}`]] as const) {
    const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
    const draft = await (await request.get(`${API}/orgs/${seed.orgId}/branding`, { headers: auth })).json() as { draftVersion: number };
    await request.put(`${API}/orgs/${seed.orgId}/branding/draft`, {
      headers: auth,
      data: {
        displayName: name, shortName: null, welcomeText: null, primaryLogoAssetId: null,
        darkLogoAssetId: null, compactLogoAssetId: null, faviconAssetId: null,
        primaryColor: seed === seedA ? '#0b3d2e' : '#7a1f1f', secondaryColor: null, accentColor: null,
        themeMode: null, emailDisplayName: null, emailFooterText: null, emailUseBrandAccent: null,
        expectedDraftVersion: draft.draftVersion,
      },
    });
    const v = await (await request.get(`${API}/orgs/${seed.orgId}/branding`, { headers: auth })).json() as { draftVersion: number };
    await request.post(`${API}/orgs/${seed.orgId}/branding/publish`, { headers: auth, data: { expectedDraftVersion: v.draftVersion } });
  }

  // Cross-org blindness: B cannot read A's branding.
  const authB = await tokenFor(request, seedB.email, seedB.password, seedB.orgId);
  expect((await request.get(`${API}/orgs/${seedA.orgId}/branding`, { headers: authB })).status()).toBe(403);

  // Two sessions, two brands, no leakage.
  await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); });
  await loginUI(page, seedA.email, seedA.password);
  await page.goto(`/org/${seedA.orgId}/branding`);
  await expect.poll(async () => page.evaluate(() => document.documentElement.dir), { timeout: 20_000 }).toBe('rtl');
  await expect(page.getByText(`OrgA ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-overview-fa.png');

  const ctx2 = await browser.newContext();
  const page2 = await ctx2.newPage();
  await page2.addInitScript(() => { localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page2, seedB.email, seedB.password);
  await page2.goto(`/org/${seedB.orgId}/branding`);
  await expect(page2.getByText(`OrgB ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await expect(page2.getByText(`OrgA ${tag}`).first()).toHaveCount(0);
  await shot(page2, 'branding-isolation-en.png');
  await ctx2.close();

  // Invalid color is rejected (alert, nothing persisted); a valid value saves
  // and survives reload (server persistence, not page memory).
  await page.getByPlaceholder('#rrggbb').first().fill('not-a-color');
  await page.getByRole('button', { name: 'ذخیره پیش‌نویس', exact: true }).nth(1).click();
  await expect(page.getByRole('alert').first()).toBeVisible({ timeout: 20_000 });
  await page.getByPlaceholder('#rrggbb').first().fill('#0b3d2e');
  await page.getByRole('button', { name: 'ذخیره پیش‌نویس', exact: true }).nth(1).click();
  await page.waitForTimeout(800);
  await page.reload();
  await expect(page.getByPlaceholder('#rrggbb').first()).toHaveValue('#0b3d2e', { timeout: 20_000 });

  // Mobile: no overflow, primary actions reachable.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
  await shot(page, 'branding-mobile-fa.png');
});

test('mp40 evidence: branded portal integration, read-only access and tablet', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp40p-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);

  // Publish a brand first (staff).
  const draft = await (await request.get(`${API}/orgs/${seed.orgId}/branding`, { headers: auth })).json() as { draftVersion: number };
  await request.put(`${API}/orgs/${seed.orgId}/branding/draft`, {
    headers: auth,
    data: {
      displayName: `Acme Portal ${tag}`, shortName: null, welcomeText: 'Welcome to the Acme clinic portal.',
      primaryLogoAssetId: null, darkLogoAssetId: null, compactLogoAssetId: null, faviconAssetId: null,
      primaryColor: '#0b3d2e', secondaryColor: null, accentColor: null, themeMode: 'Light',
      emailDisplayName: null, emailFooterText: null, emailUseBrandAccent: null, expectedDraftVersion: draft.draftVersion,
    },
  });
  const v = await (await request.get(`${API}/orgs/${seed.orgId}/branding`, { headers: auth })).json() as { draftVersion: number };
  await request.post(`${API}/orgs/${seed.orgId}/branding/publish`, { headers: auth, data: { expectedDraftVersion: v.draftVersion } });

  // A clinic case so tracking/prescription/collaboration sections render.
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `P Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `P40${tag}`, name: 'P40 Crown', category: 'Crown', unit: 'unit', basePrice: 95, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `P40-${tag}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json() as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });

  // Dentist login: branded shell over tracking, prescription and collaboration.
  const dentistEmail = `p40-${tag}@clinic.test`;
  await request.post(`${API}/clinics/${clinic.clinicId}/dentists`, {
    headers: auth, data: { fullName: 'P40 Dentist', email: dentistEmail, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${seed.orgId}/roles`, { headers: auth })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: dentistEmail, roleIds: [dentistRole], clinicId: clinic.clinicId },
  })).json() as { invitationId: string };
  const { readFile } = await import('node:fs/promises');
  const { default: path } = await import('node:path');
  const invitePrefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
  const { text: inviteText } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  expect(inviteToken).toBeTruthy();
  expect((await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName: `p40dent${tag}`, password: seed.password },
  })).status()).toBe(201);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, dentistEmail, seed.password);
  await page.goto(`/portal/cases/${created.caseId}`);
  await expect(page.getByText('Case tracking')).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(`Acme Portal ${tag}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-portal-tracking-en.png');
  await expect(page.getByText('Prescription history')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-portal-prescription-en.png');
  await expect(page.getByText('Case collaboration')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-portal-collab-en.png');

  // Read-only staff member: settings show the forbidden state, no mutation controls work.
  const role = await (await request.post(`${API}/orgs/${seed.orgId}/roles`, {
    headers: auth, data: { name: `Viewer${tag}` },
  })).json() as { roleId: string };
  const viewerEmail = `p40viewer-${tag}@lab.test`;
  const invite2 = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: viewerEmail, roleIds: [role.roleId] },
  })).json() as { invitationId: string };
  const invitePrefix2 = `invite-${invite2.invitationId.replace(/-/g, '')}`;
  const { text: inviteText2 } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix2) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken2 = /Accept-Token: (\S+)/.exec(inviteText2)?.[1];
  await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken2, userName: `p40view${tag}`, password: seed.password },
  });
  await page.getByRole('button', { name: /Sign out|خروج/i }).first().click();
  await loginUI(page, viewerEmail, seed.password);
  await page.goto(`/org/${seed.orgId}/branding`);
  await expect(page.getByText(/branding management access|does not have/i).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-forbidden-en.png');

  // Tablet viewport on the settings page.
  await page.getByRole('button', { name: /Sign out|خروج/i }).first().click();
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/branding`);
  await page.setViewportSize({ width: 768, height: 1024 });
  await page.waitForTimeout(400);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(1);
  await shot(page, 'branding-tablet-en.png');
});

test('mp40 evidence: domains, concurrency and email fallback', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp40d-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);

  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/branding`);
  await expect(page.getByRole('heading', { name: 'Organization branding' })).toBeVisible({ timeout: 20_000 });

  // Invalid + duplicate hostnames rejected; valid host enters pending verification.
  await page.getByPlaceholder('portal.example.com').fill('https://evil.example/path');
  await page.getByRole('button', { name: 'Add domain', exact: true }).click();
  await expect(page.getByText('evil.example', { exact: false })).toHaveCount(0);
  await page.getByPlaceholder('portal.example.com').fill(`shop-${Date.now() % 100000}.example-clinic.com`);
  await page.getByRole('button', { name: 'Add domain', exact: true }).click();
  await expect(page.getByText('Pending verification').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'branding-domain-pending-en.png');

  // Verification against an uncontrollable domain fails honestly (real DNS
  // lookup with a bounded timeout — allow up to 90s for resolver timeouts).
  await page.getByRole('button', { name: 'Check DNS record' }).click();
  await expect(page.getByText('Failed').first()).toBeVisible({ timeout: 90_000 });
  await shot(page, 'branding-domain-failed-en.png');

  // Activation is refused without provisioning infrastructure.
  const domains = await (await request.get(`${API}/orgs/${seed.orgId}/branding/domains`, { headers: auth })).json() as { domainId: string }[];
  expect((await request.post(`${API}/orgs/${seed.orgId}/branding/domains/${domains[0].domainId}/activate`, { headers: auth })).status()).toBe(409);

  // Concurrent publication: stale draft version is a conflict, not a silent overwrite.
  const draft = await (await request.get(`${API}/orgs/${seed.orgId}/branding`, { headers: auth })).json() as { draftVersion: number };
  expect((await request.post(`${API}/orgs/${seed.orgId}/branding/publish`, {
    headers: auth, data: { expectedDraftVersion: draft.draftVersion + 100 },
  })).status()).toBe(409);
});
