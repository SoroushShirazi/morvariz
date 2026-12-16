// ITEM 02 — Tooth Selection smoke: real case context, 2D map + panel sync.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

test('tooth map loads case context and selects FDI 11', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `tooth-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email,
    password: seed.password,
    organizationId: seed.orgId,
  });
  const token = ((await login.json()) as { tokens: { accessToken: string } })
    .tokens.accessToken;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Tooth Clinic ${Date.now()}`,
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
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `TH${String(Date.now()).slice(-6)}`,
        name: 'Tooth Crown',
        category: 'Crown',
        unit: 'unit',
        basePrice: 10,
        currency: 'USD',
        description: null,
      },
    })
  ).json()) as { itemId: string };
  const kase = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId,
        dentistId: null,
        patientRef: `TH-${Date.now()}`,
        priority: 'Normal',
        dueDate: null,
        notes: null,
        lines: [
          {
            catalogItemId: item.itemId,
            tooth: '11',
            shade: 'A2',
            material: null,
            quantity: 1,
            notes: null,
          },
        ],
      },
    })
  ).json()) as { caseId: string };

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/tooth-map?caseId=${kase.caseId}`);
  // Map renders FDI buttons; 11 should exist and be selectable.
  const tooth11 = page.locator('button[data-tooth="11"]').first();
  await expect(tooth11).toBeVisible({ timeout: 15000 });
  await tooth11.click();
  // Button reflects selection via aria-pressed (no color-only state).
  await expect(tooth11).toHaveAttribute('aria-pressed', 'true', {
    timeout: 15000,
  });
  expect(errors, 'console pageerrors').toEqual([]);
});
