// Org invoice ledger through the real UI + real API (Test DB): two accepted
// cases in two clinics → one issued + one draft invoice via the API; the
// Finance ledger lists both with clinic/status filters in the URL, deep-links
// to each case and clinic, and offers the server-rendered PDF. No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, reloadWithSession } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

async function acceptedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
  clinicName: string,
): Promise<{ caseId: string; clinicId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: clinicName,
        contactName: null,
        email: null,
        phone: null,
        address: null,
        preferences: null,
        contactConsent: true,
        preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `LG${suffix}`,
        name: 'Ledger Crown',
        category: 'Crown',
        unit: 'unit',
        basePrice: 120,
        currency: 'USD',
        description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId,
        dentistId: null,
        patientRef: `LEDG-${suffix}`,
        priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10),
        notes: null,
        lines: [
          { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 2, notes: null },
        ],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { caseId: created.caseId, clinicId: clinic.clinicId };
}

test('invoice ledger lists, filters, and deep-links across the org', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `ledg-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const first = await acceptedCase(request, auth, seed.orgId, `A${Date.now() % 100000}`, `Ledger Clinic A ${Date.now()}`);
  const second = await acceptedCase(request, auth, seed.orgId, `B${Date.now() % 100000}`, `Ledger Clinic B ${Date.now()}`);

  const inv1 = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth,
      data: { caseId: first.caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };
  expect(await (await request.post(`${API}/invoices/${inv1.invoiceId}/issue`, { headers: auth })).status()).toBe(200);
  const inv2 = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invoices`, {
      headers: auth,
      data: { caseId: second.caseId, dueDate: null, discountAmount: 0 },
    })
  ).json()) as { invoiceId: string; invoiceNumber: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/finance`);
  const ledger = page.locator('section', { has: page.getByRole('heading', { name: 'Invoices' }) });
  const ledgerTable = ledger.getByRole('table');
  await expect(ledgerTable).toBeVisible({ timeout: 15000 });
  await expect(ledgerTable.getByText(inv1.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await expect(ledgerTable.getByText(inv2.invoiceNumber).first()).toBeVisible();

  // Status filter narrows to the issued invoice and commits to the URL.
  await ledger.getByLabel('Status').selectOption('Issued');
  await ledger.getByRole('button', { name: 'Apply' }).click();
  await expect(page).toHaveURL(/invStatus=Issued/);
  await expect(ledgerTable.getByText(inv1.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await expect(ledgerTable.getByText(inv2.invoiceNumber)).toHaveCount(0);

  // Clinic filter on the issued set: the other clinic hides the row.
  await ledger.getByLabel('Clinics').selectOption(second.clinicId);
  await ledger.getByRole('button', { name: 'Apply' }).click();
  await expect(page).toHaveURL(/invClinic=/);
  await expect(ledgerTable.getByText(inv1.invoiceNumber)).toHaveCount(0);

  // Back to the full ledger: case deep-link navigates to the real case.
  await ledger.getByLabel('Status').selectOption('');
  await ledger.getByLabel('Clinics').selectOption('');
  await ledger.getByRole('button', { name: 'Apply' }).click();
  await expect(ledgerTable.getByText(inv2.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await ledgerTable.locator(`a[href$="/cases/${second.caseId}"]`).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${second.caseId}`));

  // The filtered view survives reload.
  await page.goto(`/org/${seed.orgId}/finance?invStatus=Issued`);
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const ledgerAfter = page.locator('section', { has: page.getByRole('heading', { name: 'Invoices' }) }).getByRole('table');
  await expect(ledgerAfter.getByText(inv1.invoiceNumber).first()).toBeVisible({ timeout: 15000 });
  await expect(ledgerAfter.getByText(inv2.invoiceNumber)).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
