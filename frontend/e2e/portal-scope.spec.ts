// G06-S1 dentist-portal scope through the real UI + real API: clinic created,
// roster dentist added with email, clinic-bound invite sent, pending list shows
// the Portal access badge, and a non-roster invite surfaces a localized alert.
// Accept/scope/claim/confinement are covered by DentistPortalScopeTests (API).

import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

test('clinic-bound invite creates a portal-scoped pending invitation', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `portal-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // Clinic through the UI.
  const clinicName = `Portal Clinic ${Date.now() % 100000}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  await page.getByLabel(/^Clinic$/).first().fill(clinicName);
  await page.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.getByText(clinicName).first()).toBeVisible({ timeout: 15000 });
  await page.getByText(clinicName).first().click();
  await expect(page.getByRole('heading', { name: 'Dentists' })).toBeVisible({ timeout: 15000 });

  // Roster dentist with a contact email (required for the portal binding).
  const dentists = page.locator('section', { has: page.getByRole('heading', { name: 'Dentists' }) });
  const dentistEmail = `dentist-${Date.now()}@clinic.test`;
  await dentists.getByLabel('Full name').fill('Portal Dentist');
  await dentists.getByLabel('Email').fill(dentistEmail);
  await dentists.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(dentists.getByText('Portal Dentist').filter({ visible: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(dentists.getByText(dentistEmail).filter({ visible: true }).first()).toBeVisible({ timeout: 15000 });

  // Clinic-bound invite through the Members UI.
  await page.goto(`/org/${seed.orgId}/members`);
  await page.getByLabel('Invitee email').fill(dentistEmail);
  await page.getByLabel('Portal clinic').selectOption({ label: clinicName });
  await expect(page.getByText(/limited to that clinic/)).toBeVisible();
  await page.getByRole('button', { name: 'Send invite' }).click();
  await expect(page.getByLabel('Invitee email')).toHaveValue('', { timeout: 15000 });

  // Pending list shows the portal badge for the bound invite.
  await page.goto(`/org/${seed.orgId}/invitations`);
  const row = page.locator('main tr, main li').filter({ hasText: dentistEmail }).filter({ visible: true }).first();
  await expect(row).toBeVisible({ timeout: 15000 });
  await expect(row.getByText('Portal access', { exact: true })).toBeVisible();

  // Non-roster email with the same clinic binding is rejected with an alert.
  await page.goto(`/org/${seed.orgId}/members`);
  await page.getByLabel('Invitee email').fill(`stranger-${Date.now()}@clinic.test`);
  await page.getByLabel('Portal clinic').selectOption({ label: clinicName });
  await page.getByRole('button', { name: 'Send invite' }).click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});
