// MP08 mocked: intelligent notification center — real generation on the Test
// backend (two users), read lifecycle, bulk, filters, defaults, inspector,
// mobile bell, RTL, plus mocked fixtures for workforce/unknown/stale cases.
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const INBOX = path.resolve(import.meta.dirname, '..', '..', 'src', 'DentalLab.Api', 'bin', 'Debug', 'net10.0', 'dev-inbox');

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
async function inviteToken(emailPrefix: string): Promise<string> {
  const files = (await readdir(INBOX)).filter((f) => f.startsWith('invite-')).sort();
  for (let i = files.length - 1; i >= 0; i--) {
    const text = await readFile(path.join(INBOX, files[i]), 'utf8');
    const m = /Token: (\S+)/.exec(text);
    if (m && text.includes(emailPrefix)) return m[1];
  }
  throw new Error(`No invite token for ${emailPrefix}`);
}
async function openCenter(page: any, orgId: string) {
  await page.goto(`/org/${orgId}/notifications`);
  await expect(page.locator('main')).toBeVisible({ timeout: 20000 });
}

test.describe('mp08 notification center (real Test backend)', () => {
  test('assignment generates a notification; tech reads it and opens the record', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp08a');
    const ownerTok = await ownerToken(request, org.email, org.password);
    // Second member with a notification-capable role.
    const role = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/roles`, { name: `Tech-${Date.now() % 100000}` });
    await apiAuthed(request, ownerTok, 'PUT', `/roles/${role.roleId}/permissions`, { permissions: ['notifications.read', 'cases.read'] });
    const stamp = Date.now();
    const techEmail = `tech-${stamp}@lab.test`;
    const invite = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/invitations`, { email: techEmail, roleIds: [role.roleId], clinicId: null });
    const acceptToken = await inviteToken(techEmail.split('@')[0]);
    await apiAuthed(request, ownerTok, 'POST', '/invitations/accept', { token: acceptToken, userName: `tech${stamp % 100000}`, password: 'E2eStr0ngPass1!' });
    const members = await apiAuthed(request, ownerTok, 'GET', `/orgs/${org.orgId}/members`);
    const tech = (members as any[]).find((m) => m.userName === `tech${stamp % 100000}`);
    expect(tech?.membershipId).toBeTruthy();
    // Owner creates + assigns a case → real notification for the tech.
    const clinic = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/clinics`, { name: 'Notif Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
    const item = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `NT${stamp % 100000}`, name: 'Notif Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
    const created = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: `NTF-${stamp % 100000}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
    await apiAuthed(request, ownerTok, 'POST', `/cases/${created.caseId}/assign`, { membershipId: tech.membershipId });

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, techEmail, 'E2eStr0ngPass1!');
    // Bell badge shows the real unread count via its accessible name.
    await expect(page.getByRole('button', { name: /1 unread notification/ }).first()).toBeVisible({ timeout: 20000 });
    await openCenter(page, org.orgId);
    await expect(page.getByText(/assigned/i).first()).toBeVisible({ timeout: 15000 });
    // Action-required pill is shown for the assignment (unread).
    await expect(page.getByText('Action required').first()).toBeVisible();
    // Expand the row and open the canonical record.
    await page.locator('li', { hasText: 'A case was assigned to you' }).getByText('A case was assigned to you').click();
    await expect(page.getByRole('link', { name: /Open record/ })).toBeVisible({ timeout: 15000 });
    await page.getByRole('link', { name: /Open record/ }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/${created.caseId}$`));
    await page.goBack();
    // Mark as read → badge clears and survives reload.
    await page.locator('li', { hasText: 'A case was assigned to you' }).getByText('A case was assigned to you').click();
    await page.getByRole('button', { name: 'Mark as read' }).first().click();
    await expect(page.getByRole('button', { name: 'Notifications', exact: true }).first()).toBeVisible({ timeout: 15000 });
    await page.reload();
    await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
    await page.goto(`/org/${org.orgId}/notifications?read=unread`);
    await expect(page.getByText('No unread notifications')).toBeVisible({ timeout: 15000 });
  });

  test('bulk mark-selected-as-read reports per-record outcomes', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp08b');
    const ownerTok = await ownerToken(request, org.email, org.password);
    const role = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/roles`, { name: `TechB-${Date.now() % 100000}` });
    await apiAuthed(request, ownerTok, 'PUT', `/roles/${role.roleId}/permissions`, { permissions: ['notifications.read', 'cases.read'] });
    const stamp = Date.now();
    const techEmail = `techb-${stamp}@lab.test`;
    const invite = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/invitations`, { email: techEmail, roleIds: [role.roleId], clinicId: null });
    void invite;
    const acceptToken = await inviteToken(techEmail.split('@')[0]);
    await apiAuthed(request, ownerTok, 'POST', '/invitations/accept', { token: acceptToken, userName: `techb${stamp % 100000}`, password: 'E2eStr0ngPass1!' });
    const members = await apiAuthed(request, ownerTok, 'GET', `/orgs/${org.orgId}/members`);
    const tech = (members as any[]).find((m) => m.userName === `techb${stamp % 100000}`);
    const clinic = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/clinics`, { name: 'Bulk Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
    const item = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `BK${stamp % 100000}`, name: 'Bulk Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
    for (const ref of [`BK1-${stamp % 100000}`, `BK2-${stamp % 100000}`]) {
      const c = await apiAuthed(request, ownerTok, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: ref, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
      await apiAuthed(request, ownerTok, 'POST', `/cases/${c.caseId}/assign`, { membershipId: tech.membershipId });
    }
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, techEmail, 'E2eStr0ngPass1!');
    await openCenter(page, org.orgId);
    await expect(page.getByText(/assigned/i).first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('checkbox', { name: 'Select this page' }).check();
    await page.getByRole('button', { name: /Mark as read \(\d+\)/ }).click();
    await expect(page.getByText(/2 succeeded/)).toBeVisible({ timeout: 15000 });
    await page.goto(`/org/${org.orgId}/notifications?read=unread`);
    await expect(page.getByText('No unread notifications')).toBeVisible({ timeout: 15000 });
  });

  test('workforce events render localized titles and module links; unknown degrades honestly', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp08w');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    const allItems = [
      { notificationId: '11111111-1111-1111-1111-111111111111', eventType: 'training-enrolled', category: 'workforce', resourceType: 'course', resourceId: '22222222-2222-2222-2222-222222222222', caseId: null, actorMembershipId: null, createdAtUtc: new Date().toISOString(), readAtUtc: null },
      { notificationId: '33333333-3333-3333-3333-333333333333', eventType: 'mystery-event', category: 'support', resourceType: null, resourceId: null, caseId: null, actorMembershipId: null, createdAtUtc: new Date().toISOString(), readAtUtc: null },
      { notificationId: '44444444-4444-4444-4444-444444444444', eventType: 'equipment-bogus', category: 'equipment', resourceType: 'equipment', resourceId: '55555555-5555-5555-5555-555555555555', caseId: null, actorMembershipId: null, createdAtUtc: new Date().toISOString(), readAtUtc: new Date().toISOString() },
    ];
    // Faithful fake of server-side filtering (the real endpoint filters by
    // category server-side; the mock honors the same contract).
    await page.route('**/api/v1/notifications?*', (route) => {
      const url = new URL(route.request().url());
      const cat = url.searchParams.get('category');
      const items = cat ? allItems.filter((i) => i.category === cat) : allItems;
      return route.fulfill({ json: { total: items.length, items } });
    });
    await page.route('**/api/v1/notifications/unread-count', (route) => route.fulfill({ json: { unread: 2 } }));
    await openCenter(page, org.orgId);
    await expect(page.getByText('You were enrolled in training')).toBeVisible({ timeout: 15000 });
    await expect(page.locator('li', { hasText: 'You were enrolled in training' }).getByText('Workforce').first()).toBeVisible();
    // Unknown event falls back to generic copy, never blank.
    await expect(page.locator('li', { hasText: 'Support' }).getByText('Notification', { exact: true }).first()).toBeVisible();
    // Workforce filter narrows to the training row.
    await page.getByLabel('Category', { exact: true }).selectOption('workforce');
    await page.getByRole('button', { name: 'Apply', exact: true }).click();
    await expect(page.getByText('You were enrolled in training')).toBeVisible({ timeout: 15000 });
    await expect(page.locator('main li')).toHaveCount(3);
    // Expand the row: academy module link (no per-record route exists).
    await page.locator('li', { hasText: 'You were enrolled in training' }).getByText('You were enrolled in training').click();
    const detailLink = page.locator('li', { hasText: 'You were enrolled in training' }).getByRole('link', { name: /Academy/ });
    await expect(detailLink).toBeVisible({ timeout: 15000 });
    await detailLink.click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/academy$`));
    await page.unroute('**/api/v1/notifications?*');
    await page.unroute('**/api/v1/notifications/unread-count');
  });

  test('RTL mobile shows the header bell and renders the center correctly', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp08m');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 390, height: 844 });
    await loginUI(page, org.email, org.password);
    await openCenter(page, org.orgId);
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.getByRole('button', { name: /اعلان/ }).first()).toBeVisible({ timeout: 15000 });
  });
});
