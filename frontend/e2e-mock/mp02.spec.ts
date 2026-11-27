// MP02 mocked: preferred landing page, recent destinations (persist/clear),
// org-scoped recents (no cross-org leak).
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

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

test.describe('mp02 adaptive workspace (mocked API)', () => {
  test('preferred landing page applies on next login, default restores home', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp02l');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/account`);
    await expect(page.getByRole('heading', { name: 'Account' }).first()).toBeVisible({ timeout: 15000 });
    await page.getByLabel('Landing page').selectOption('production');
    await page.getByRole('button', { name: 'Sign out' }).click();
    await page.waitForURL(/\/login/);
    await loginUI(page, org.email, org.password);
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/production$`));
    // Reset to default → home again.
    await page.goto(`/org/${org.orgId}/account`);
    await page.getByLabel('Landing page').selectOption('');
    await page.getByRole('button', { name: 'Sign out' }).click();
    await page.waitForURL(/\/login/);
    await loginUI(page, org.email, org.password);
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/?$`));
  });

  test('recent destinations persist, clear, and never cross organizations', async ({ page, request }) => {
    const orgA = await seedOrg(request, 'mp02a');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, orgA.email, orgA.password);
    const sidebar = page.locator('aside');
    await page.goto(`/org/${orgA.orgId}/cases`);
    await expect(sidebar.getByRole('link', { name: 'Cases', exact: true }).first()).toBeVisible({ timeout: 20000 });
    await page.goto(`/org/${orgA.orgId}/production`);
    await expect(sidebar.getByRole('link', { name: 'Production', exact: true }).first()).toBeVisible({ timeout: 20000 });
    await page.goto(`/org/${orgA.orgId}/members`);
    await expect(sidebar.getByRole('link', { name: 'Members', exact: true }).first()).toBeVisible({ timeout: 20000 });
    await expect(page.getByText('Recent', { exact: true }).first()).toBeVisible({ timeout: 15000 });
    // Recent rows are quick-access duplicates rendered outside .sidebar-link:
    // the group link keeps the single active marker and stable link counts.
    await expect(page.locator('aside a.sidebar-link[href$="/production"]')).toHaveCount(1);
    await expect(page.locator('aside ul[aria-label="Recent"]').getByRole('link', { name: 'Production', exact: true })).toBeVisible();
    await page.reload();
    await expect(page.getByText('Recent', { exact: true }).first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Clear history' }).click();
    await expect(page.getByText('Recent', { exact: true })).toHaveCount(0);
    // Second org, fresh account: no leaked trail.
    const orgB = await seedOrg(request, 'mp02b');
    await page.getByRole('button', { name: 'Sign out' }).click();
    await page.waitForURL(/\/login/);
    await loginUI(page, orgB.email, orgB.password);
    await page.goto(`/org/${orgB.orgId}/members`);
    await expect(page.getByText('Recent', { exact: true })).toHaveCount(0);
  });

  test('favorite records persist, open, and unpin', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp02f');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    const token = await ownerToken(request, org.email, org.password);
    const clinic = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/clinics`, {
      name: `Fav Clinic`, contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    });
    const item = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/catalog/items`, {
      code: `FV${Date.now() % 100000}`, name: 'Fav Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
    });
    const patientRef = `FAV-${Date.now() % 100000}`;
    const created = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef, priority: 'Normal',
      dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    });
    // Star the case on its detail page; survives reload.
    await page.goto(`/org/${org.orgId}/cases/${created.caseId}`);
    await expect(page.getByText(patientRef).first()).toBeVisible({ timeout: 20000 });
    await page.getByRole('button', { name: 'Add to favorites' }).click();
    await expect(page.getByRole('button', { name: 'Remove from favorites' })).toBeVisible();
    await page.reload();
    await expect(page.getByRole('button', { name: 'Remove from favorites' })).toBeVisible({ timeout: 20000 });
    // Account lists it grouped and it opens the record.
    await page.goto(`/org/${org.orgId}/account`);
    await expect(page.getByText('Favorite records', { exact: true })).toBeVisible({ timeout: 20000 });
    await page.getByRole('link', { name: new RegExp(patientRef) }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/${created.caseId}$`));
    // Remove from Account; gone everywhere.
    await page.goto(`/org/${org.orgId}/account`);
    await page.getByRole('button', { name: new RegExp(`Remove from favorites.*${patientRef}`) }).click();
    await expect(page.getByText('No starred records yet')).toBeVisible();
    await page.goto(`/org/${org.orgId}/cases/${created.caseId}`);
    await expect(page.getByRole('button', { name: 'Add to favorites' })).toBeVisible({ timeout: 20000 });
  });

  test('quick actions offer permitted create flows', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp02q');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/home`);
    await expect(page.getByText('Quick actions', { exact: true })).toBeVisible({ timeout: 20000 });
    const qa = page.locator('section', { hasText: 'Quick actions' });
    await expect(qa.getByRole('link', { name: 'New clinic' })).toHaveAttribute('href', `/org/${org.orgId}/clinics`);
    await qa.getByRole('link', { name: 'New case' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases#case-new`));
  });
});
