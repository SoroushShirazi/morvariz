// MP03 mocked: command center — scope filter, exact match, commands,
// suggestions (recents/pins/favs), partial-source honesty.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

async function ownerToken(request: any, email: string, password: string): Promise<string> {
  const r = await request.post(`${API}/auth/login`, { data: { userOrEmail: email, password } });
  if (!r.ok()) throw new Error(`login → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
  return ((await r.json()).tokens as { accessToken: string }).accessToken;
}
async function apiAuthed(request: any, token: string, method: string, url: string, data?: unknown): Promise<any> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { Authorization: `Bearer ${token}`, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
  const t = await r.text();
  return t ? JSON.parse(t) : {};
}

async function openPalette(page: any) {
  // Wait for the shell (and its global Ctrl+K listener) before pressing.
  await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
  await page.keyboard.press('ControlOrMeta+k');
  await expect(page.getByPlaceholder(/Search modules and records/)).toBeVisible({ timeout: 15000 });
}

test.describe('mp03 command center (mocked API + real Test backend)', () => {
  test('scope filters modules vs records', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp03s');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill('Production');
    await expect(page.getByRole('button', { name: /Records/ })).toBeVisible();
    await page.getByRole('button', { name: 'Records', exact: true }).click();
    await expect(page.locator('[role="dialog"]').getByRole('button', { name: 'Production', exact: true })).toHaveCount(0);
    await page.getByRole('button', { name: 'Modules', exact: true }).click();
    // Exact identifier match is promoted to its own card (single identity:
    // the duplicate is removed from the module list).
    const exactSection = page.locator('section', { has: page.getByText('Exact match', { exact: true }) });
    await expect(exactSection).toBeVisible();
    await exactSection.getByRole('button', { name: /Production/ }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/production$`));
    await page.keyboard.press('Escape');
  });

  test('exact identifier match navigates to the record', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp03e');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    const token = await ownerToken(request, org.email, org.password);
    const clinic = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/clinics`, { name: 'Exact Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
    const item = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: 'EXCT1', name: 'Exact Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
    const patientRef = `EXCT-${Date.now() % 100000}`;
    const created = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
    await page.goto(`/org/${org.orgId}/home`);
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill(patientRef);
    await expect(page.getByText('Exact match', { exact: true })).toBeVisible({ timeout: 20000 });
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/${created.caseId}$`));
  });

  test('commands execute real navigation; suggestions show recents and pins', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp03c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases`);
    // Pin Cases via the sidebar star.
    await page.locator('aside').getByRole('link', { name: 'Cases', exact: true }).first().hover();
    await page.getByRole('button', { name: /Pin module: Cases/ }).click();
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill('New cl');
    const dialog = page.locator('[role="dialog"]');
    await expect(dialog.locator('section[aria-label="Commands"]')).toBeVisible({ timeout: 15000 });
    await dialog.locator('section[aria-label="Commands"]').getByRole('button', { name: 'New clinic' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/clinics$`));
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill('New case');
    const exactSection = dialog.locator('section', { has: page.getByText('Exact match', { exact: true }) });
    await expect(exactSection).toBeVisible({ timeout: 15000 });
    await exactSection.getByRole('button', { name: /New case/ }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases#case-new`));
    await openPalette(page);
    const dlg = page.locator('[role="dialog"]');
    await expect(dlg.getByText('Recent', { exact: true })).toBeVisible({ timeout: 15000 });
    await expect(dlg.getByText('Pinned', { exact: true })).toBeVisible();
  });

  test('exact case match offers chart and studio related links', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp03r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    const token = await ownerToken(request, org.email, org.password);
    const clinic = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/clinics`, { name: 'Rel Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
    const item = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `RL${Date.now() % 100000}`, name: 'Rel Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
    const patientRef = `REL-${Date.now() % 100000}`;
    const created = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
    await page.goto(`/org/${org.orgId}/home`);
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill(patientRef);
    const exact = page.locator('section[aria-label="Exact match"]');
    await expect(exact).toBeVisible({ timeout: 20000 });
    await exact.getByRole('button', { name: /Dental chart/ }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/${created.caseId}/chart$`));
  });

  test('partial source failure is disclosed, not hidden', async ({ page, request }) => {    const org = await seedOrg(request, 'mp03p');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await page.route('**/api/v1/orgs/*/cases?*', (route) => route.abort('failed'));
    await openPalette(page);
    await page.getByPlaceholder(/Search modules and records/).fill('zzzqqq');
    await expect(page.getByText(/may be incomplete|unreachable/i)).toBeVisible({ timeout: 20000 });
    await page.unroute('**/api/v1/orgs/*/cases?*');
  });
});
