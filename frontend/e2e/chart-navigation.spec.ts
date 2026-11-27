// Full navigation-path proof: from the sidebar, through the real cases list, into a real
// case, using the dental chart + treatment plan + preflight exactly as a lab user would.
// No direct-URL seeding of the detail page: every step follows a visible link or button.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('chart and treatment plan are reachable through real navigation', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `navpath-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Nav Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `NV${String(Date.now()).slice(-6)}`, name: 'Nav Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `NV-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  // The create response carries only the id; the human-readable number comes from the real API.
  const fetched = await (await request.get(`${API}/cases/${caseId}`, { headers: auth })).json();
  const caseNumber = fetched.caseNumber as string;
  expect(caseNumber).toMatch(/^C-/);

  // 1-3. Sign in, open Cases from the real navigation, open the case from the real list.
  // (Mobile has no sidebar: Cases lives in the More drawer.)
  const isMobile = (page.viewportSize()?.width ?? 1280) < 768;
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  if (isMobile) {
    await page.getByRole('button', { name: 'More' }).click();
    await page.getByRole('dialog').getByRole('link', { name: 'Cases' }).click();
  } else {
    await page.getByRole('link', { name: 'Cases' }).first().click();
  }
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases$`));
  const caseLink = page.locator('main a[href$="/cases/' + caseId + '"]:visible').first();
  await expect(caseLink).toBeVisible({ timeout: 15000 });
  await page.screenshot({ path: 'screenshots/navpath-cases-list.png' });
  await caseLink.click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/`));

  // 4-5. Patient/overview data and the chart are on the real page.
  await expect(page.getByRole('heading', { name: caseNumber })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Dental chart' })).toBeVisible();
  // Chart stats render as tiles (dentition counts + recorded-items), not one
  // summary line.
  await expect(page.getByText('Permanent teeth', { exact: true })).toBeVisible();
  await expect(page.getByText('1 tooth with items', { exact: true })).toBeVisible();

  // 6-7. Tooth selection shows its real line; treatment plan lists it.
  await page.getByRole('button', { name: /FDI 11/ }).first().click();
  await expect(page.locator('aside').getByText('Nav Crown')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Treatment plan' })).toBeVisible();
  await expect(page.getByRole('button', { name: /Planned/ })).toBeVisible();

  // 8. Add a second item from the chart context; backend persists it.
  await page.getByRole('button', { name: 'Add treatment' }).click();
  const dialog = page.getByRole('dialog', { name: 'Add treatment item' });
  await expect(dialog.getByLabel('Tooth')).toHaveValue('11');
  await dialog.getByLabel('Tooth').fill('21');
  await dialog.getByLabel('Catalog item').selectOption({ index: 1 });
  await dialog.getByLabel('Shade').fill('A3');
  await dialog.getByRole('button', { name: 'Save' }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.getByText('2 teeth with items', { exact: true })).toBeVisible();

  // 9. Reload: the added line and the chart survive.
  await page.reload();
  await expect(page.getByText('2 teeth with items', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: /FDI 21/ }).first().click();
  await expect(page.locator('aside').getByText('Nav Crown')).toBeVisible();
  await expect(page.locator('aside').getByText(/A3/)).toBeVisible();
  await expect(page.locator('aside').getByText('Active', { exact: true })).toBeVisible();

  // 10. Preflight panel reflects the same case on the same screen.
  await expect(page.getByRole('heading', { name: 'Case readiness' })).toBeVisible();
  await expect(page.getByText('Ready', { exact: true })).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});
