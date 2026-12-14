// G39 clinic onboarding through the real UI + API (Test DB): a name-only
// clinic starts 0/5 with the gap visible on the roster; the inline edit form
// plus the dentist roster flip info/order-method/settings/users; a real file
// on a real case completes files (5/5); reload persists; cross-org is blind.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('onboarding completes step by step from real records and persists', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `onb-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // Name-only clinic via the roster create form.
  const clinicName = `Onb Clinic ${Date.now()}`;
  await page.goto(`/org/${seed.orgId}/clinics`);
  await page.getByLabel(/^(Clinic|کلینیک)$/).first().fill(clinicName);
  await page.getByRole('button', { name: /Create|ایجاد/ }).click();
  await expect(page.getByText(clinicName).first()).toBeVisible({ timeout: 15000 });
  // Manager overview surfaces the gap immediately.
  await expect(page.getByRole('heading', { name: /Onboarding overview|نمای راه‌اندازی/ })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('0/5').first()).toBeVisible({ timeout: 15000 });

  await page.getByText(clinicName).first().click();
  await page.waitForURL(/\/clinics\//);
  const onb = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinic onboarding|راه‌اندازی کلینیک/ }),
  });
  await expect(onb.getByText('0/5').first()).toBeVisible({ timeout: 15000 });

  // Info + order-method + settings via the inline edit form (existing PUT clinic).
  await onb.getByRole('button', { name: /Edit|ویرایش/ }).click();
  await onb.getByLabel(/Contact name|نام رابط/).fill('Sara Manager');
  await onb.getByLabel(/^(Email|ایمیل)$/).fill('sara@clinic.test');
  await onb.getByLabel(/Preferred channel|کانال ترجیحی/).fill('Phone');
  await onb.getByLabel(/Contact preferences|ترجیحات تماس/).fill('Shade A2 default');
  await onb.getByRole('button', { name: /Save|ذخیره/ }).click();
  await expect(onb.getByText('3/5').first()).toBeVisible({ timeout: 15000 });

  // Users via the existing dentist roster on the same page (scoped: the
  // contacts form on this page reuses the same "Full name" label).
  const dentists = page.locator('section', { has: page.getByRole('heading', { name: /Dentists|دندانپزشکان/ }) });
  await dentists.getByLabel(/^(Full name|نام کامل)$/).fill('Dr. Karimi');
  await dentists.getByRole('button', { name: /Create|ایجاد/ }).click();
  await expect(onb.getByText('4/5').first()).toBeVisible({ timeout: 15000 });

  // Files via a real case + real upload through the API; the UI reflects it.
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinicId = page.url().split('/clinics/')[1].split(/[?#]/)[0];
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `ONB${String(Date.now()).slice(-6)}`, name: 'Onb Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const kase = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId, dentistId: null, patientRef: `ONB-${Date.now()}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  const upload = await page.request.post(`${API}/orgs/${seed.orgId}/files?caseId=${kase.caseId}`, {
    headers: { Authorization: auth.Authorization },
    multipart: { file: { name: 'scan.png', mimeType: 'image/png', buffer: PNG } },
  });
  expect(upload.status()).toBe(201);
  await page.reload();
  const onbReloaded = page.locator('section', {
    has: page.getByRole('heading', { name: /Clinic onboarding|راه‌اندازی کلینیک/ }),
  });
  await expect(onbReloaded.getByText('5/5').first()).toBeVisible({ timeout: 15000 });
  await expect(onbReloaded.getByText(/Onboarding complete|راه‌اندازی کامل/).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('onboarding is permission-gated and blind across orgs', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `onb-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Onb Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };

  expect((await request.get(`${API}/clinics/${clinic.clinicId}/onboarding`, { headers: auth })).status()).toBe(200);
  expect((await request.get(`${API}/orgs/${seed.orgId}/onboarding`, { headers: auth })).status()).toBe(200);
  expect((await request.get(`${API}/clinics/${clinic.clinicId}/onboarding`)).status()).toBe(401);

  const other = await seedOrg(request, `onb-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/clinics/${clinic.clinicId}/onboarding`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.get(`${API}/orgs/${seed.orgId}/onboarding`, { headers: otherAuth })).status()).toBe(403);
  void page;
});
