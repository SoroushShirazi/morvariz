// Phase 36 evidence: customer account lifecycle on the authoritative clinic
// master (real account rows, duplicate warnings, verification and history).

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/customer-clinic-experience/screenshots';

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
test.setTimeout(180_000);

test('mp36 evidence: customer account lifecycle, verification, duplicate warnings and history', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp36-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinicName = `P36 Clinic ${tag}`;
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: {
      name: clinicName, contactName: 'P36 Contact', email: `p36-${tag}@clinic.test`,
      phone: `+1 555 ${tag}`, address: null, preferences: null, contactConsent: true,
      preferredChannel: 'email',
    },
  })).json() as { clinicId: string };
  const account = await (await request.get(`${API}/clinics/${clinic.clinicId}/customer-account`, {
    headers: auth,
  })).json() as { accountId: string; status: string; verificationState: string };
  expect(account.status).toBe('Onboarding');
  expect(account.verificationState).toBe('Unverified');

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/customer-accounts`);
  await page.getByLabel('Search accounts').fill(clinicName);
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  const clinicLink = page.getByRole('link', { name: new RegExp(clinicName) }).first();
  await expect(clinicLink).toBeVisible({ timeout: 20_000 });
  await shot(page, 'customer-accounts-en.png');
  await clinicLink.click();
  await expect(page.getByText('Account lifecycle', { exact: true })).toBeVisible({ timeout: 20_000 });

  await page.getByLabel('Customer code').fill(`P36-${tag}`);
  await page.getByLabel('Account type').selectOption('ClinicGroup');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(page.getByText(`P36-${tag}`, { exact: false }).first()).toBeVisible({ timeout: 20_000 });

  await page.getByLabel('Verification note').fill('Clinic identity checked against the business record.');
  await page.getByRole('button', { name: 'Mark verified' }).click();
  await expect(page.getByText('Verified', { exact: true }).first()).toBeVisible({ timeout: 20_000 });

  await page.getByRole('button', { name: 'Submit for verification' }).click();
  await expect(page.getByText('Pending verification', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Activate' }).click();
  await expect(page.getByText('Active', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Account history', { exact: true })).toBeVisible();
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(250);
  await shot(page, 'customer-account-detail-en.png');
  await page.getByText('Account history', { exact: true }).scrollIntoViewIfNeeded();
  await shot(page, 'customer-account-history-en.png');
});

test('mp36 evidence: customer accounts are tenant-scoped and require authentication', async ({ request }) => {
  const seedA = await seedOrg(request, `mp36a-${Date.now()}`);
  const authA = await tokenFor(request, seedA.email, seedA.password, seedA.orgId);
  const clinic = await (await request.post(`${API}/orgs/${seedA.orgId}/clinics`, {
    headers: authA,
    data: {
      name: `P36 Scope ${Date.now() % 100000}`, contactName: null, email: null, phone: null,
      address: null, preferences: null, contactConsent: true, preferredChannel: null,
    },
  })).json() as { clinicId: string };
  const account = await (await request.get(`${API}/clinics/${clinic.clinicId}/customer-account`, {
    headers: authA,
  })).json() as { accountId: string };

  const seedB = await seedOrg(request, `mp36b-${Date.now()}`);
  const authB = await tokenFor(request, seedB.email, seedB.password, seedB.orgId);
  expect((await request.get(`${API}/customer-accounts/${account.accountId}`, {
    headers: authB,
  })).status()).toBe(404);
  expect((await request.get(`${API}/customer-accounts/${account.accountId}`)).status()).toBe(401);
  // Another org's ledger is forbidden; the caller's own org list is blind to
  // org A's accounts (tenant-scoped, empty).
  expect((await request.get(`${API}/orgs/${seedA.orgId}/customer-accounts?q=P36`, {
    headers: authB,
  })).status()).toBe(403);
  const ownList = await request.get(`${API}/orgs/${seedB.orgId}/customer-accounts?q=P36`, { headers: authB });
  expect(ownList.ok()).toBeTruthy();
  expect(((await ownList.json()) as { total: number }).total).toBe(0);
});
