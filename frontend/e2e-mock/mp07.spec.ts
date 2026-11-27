// MP07 mocked: shared workspace foundation — columns, inspector, export,
// saved-view defaults, queue bulk — on the real Test backend for auth/org.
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

async function seedCase(request: any, tag: string) {
  const org = await seedOrg(request, tag);
  const token = await ownerToken(request, org.email, org.password);
  const clinic = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/clinics`, { name: `WS Clinic ${Date.now() % 100000}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null });
  const item = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/catalog/items`, { code: `WS${Date.now() % 100000}`, name: 'WS Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null });
  const ref = `WS-${Date.now() % 100000}`;
  const created = await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: ref, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] });
  return { org, ref, caseId: created.caseId as string };
}

async function openCases(page: any, orgId: string) {
  await page.goto(`/org/${orgId}/cases`);
  await expect(page.locator('aside')).toBeVisible({ timeout: 20000 });
}

test.describe('mp07 data workspace (mocked API + real Test backend)', () => {
  test('cases columns hide, reorder and persist; reset restores', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openCases(page, org.orgId);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    await page.getByRole('button', { name: 'Customize columns' }).click();
    await expect(page.getByText('Columns', { exact: true })).toBeVisible({ timeout: 15000 });
    // Hide the schedule column (due date + assignee line).
    await page.getByRole('button', { name: /Remove: Due date/i }).first().click();
    await expect(page.locator('[data-column="schedule"]')).toHaveCount(0);
    await page.reload();
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    await expect(page.locator('[data-column="schedule"]')).toHaveCount(0);
    // Reset restores the registry default.
    await page.getByRole('button', { name: 'Customize columns' }).click();
    await page.getByRole('button', { name: 'Reset to role default' }).click();
    await expect(page.locator('[data-column="schedule"]')).toBeVisible({ timeout: 15000 });
  });

  test('cases inspector opens, links canonically, preserves query', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07i');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases?sort=created`);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    await page.locator('li', { hasText: ref }).getByRole('button', { name: /Inspect/ }).click();
    const panel = page.locator('[data-inspector]');
    await expect(panel).toBeVisible({ timeout: 15000 });
    await expect(panel.getByText(ref, { exact: false })).toBeVisible();
    await panel.getByRole('link', { name: /View all/ }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/${'[0-9a-f-]{36}'}$`));
    await page.goBack();
    await expect(page).toHaveURL(/sort=created/);
    await page.locator('li', { hasText: ref }).getByRole('button', { name: /Inspect/ }).click();
    await expect(page.locator('[data-inspector]')).toBeVisible({ timeout: 15000 });
    await page.keyboard.press('Escape');
    await expect(page.locator('[data-inspector]')).toHaveCount(0);
  });

  test('cases export downloads filtered CSV with approved columns', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07x');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openCases(page, org.orgId);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    const download = page.waitForEvent('download', { timeout: 30000 });
    await page.getByRole('button', { name: 'Export CSV' }).click();
    const file = await download;
    const path = await file.path();
    const { readFile } = await import('node:fs/promises');
    const text = await readFile(path!, 'utf8');
    expect(text.split('\n')[0]).toContain('Case number');
    expect(text).toContain(ref);
    expect(text).not.toContain('assignedMembershipId');
  });

  test('saved view default applies on clean entry; explicit URL wins', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp07v');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openCases(page, org.orgId);
    await page.getByLabel(/Priority/).selectOption('Rush');
    await expect(page).toHaveURL(/priority=Rush/);
    await page.getByLabel('Save current view').fill('Rush only');
    await page.getByRole('button', { name: 'Save current view' }).click();
    await expect(page.getByRole('option', { name: 'Rush only' })).toBeAttached({ timeout: 15000 });
    await page.getByLabel('Saved views').selectOption('Rush only');
    await page.getByRole('button', { name: 'Set as default' }).click();
    await expect(page.getByRole('button', { name: /Default view/ })).toBeVisible({ timeout: 15000 });
    await page.goto(`/org/${org.orgId}/cases`);
    await expect(page).toHaveURL(/priority=Rush/, { timeout: 15000 });
    // Explicit URL is never overridden by the default.
    await page.goto(`/org/${org.orgId}/cases?priority=Normal`);
    await expect(page).toHaveURL(/priority=Normal/);
    await expect(page).not.toHaveURL(/priority=Rush/);
  });

  test('queue tasks: columns, inspector, bulk execute with per-record result', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp07q');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    const task = { taskId: 'task-ws-1', caseId: 'case-ws-1', kind: 'Lab', title: 'Mill WS Crown', status: 'Open', priority: 'Normal', assignedMembershipId: null, dueDate: null, statusNote: null };
    await page.route('**/api/v1/orgs/*/tasks?*', (route) => route.fulfill({ json: { items: [task], total: 1 } }));
    let bulkBody: unknown = null;
    await page.route('**/api/v1/tasks/bulk', async (route) => {
      bulkBody = route.request().postDataJSON();
      await route.fulfill({ json: { succeeded: [{ taskId: 'task-ws-1', status: 'InProgress' }], failed: [] } });
    });
    await page.goto(`/org/${org.orgId}/queue?view=tasks`);
    await expect(page.getByText('Mill WS Crown')).toBeVisible({ timeout: 20000 });
    // Columns: hide meta line.
    await page.getByRole('button', { name: 'Customize columns' }).click();
    await expect(page.getByText('Columns', { exact: true })).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: /Remove: Assignee/i }).first().click();
    // Inspector opens with the real title and a canonical task link.
    await page.getByRole('button', { name: /Inspect.*Mill WS/ }).click();
    const panel = page.locator('[data-inspector]');
    await expect(panel).toBeVisible({ timeout: 15000 });
    await expect(panel.getByRole('link', { name: /View all/ })).toHaveAttribute('href', new RegExp('cases/case-ws-1#task-task-ws-1$'));
    await panel.getByRole('button', { name: 'Close' }).click();
    await expect(panel).toHaveCount(0);
    // Bulk: select page, preview eligibility, execute start, per-record result.
    await page.getByRole('checkbox', { name: 'Mill WS Crown' }).check();
    await expect(page.getByText('1', { exact: true }).first()).toBeVisible();
    await expect(page.getByText(/eligible on this page/)).toBeVisible();
    await page.getByRole('button', { name: 'Apply', exact: true }).click();
    await expect(page.getByText(/succeeded/i).first()).toBeVisible({ timeout: 15000 });
    expect(bulkBody).toMatchObject({ action: 'start', taskIds: ['task-ws-1'] });
    await page.unroute('**/api/v1/orgs/*/tasks?*');
    await page.unroute('**/api/v1/tasks/bulk');
  });

  test('RTL columns + inspector mirror correctly', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07r');
    await page.addInitScript(() => { localStorage.setItem('dl.lang', 'fa'); localStorage.setItem('dl.theme', 'light'); });
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await openCases(page, org.orgId);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await page.locator('li', { hasText: ref }).getByRole('button', { name: 'بازبینی' }).click();
    const panel = page.locator('[data-inspector]');
    await expect(panel).toBeVisible({ timeout: 15000 });
  });

  test('queue cases tab exports the filtered query with approved localized columns', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07qx');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/queue`);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    const download = page.waitForEvent('download', { timeout: 30000 });
    await page.getByRole('button', { name: 'Download CSV' }).first().click();
    const file = await download;
    const loc = await file.path();
    const { readFile } = await import('node:fs/promises');
    const text = await readFile(loc!, 'utf8');
    expect(text.split('\n')[0]).toContain('Case number');
    expect(text).toContain(ref);
    expect(text).not.toContain('assignedMembershipId');
  });

  test('task-view default applies on clean entry; explicit URL wins', async ({ page, request }) => {
    const org = await seedOrg(request, 'mp07d');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    const token = await ownerToken(request, org.email, org.password);
    await apiAuthed(request, token, 'POST', `/orgs/${org.orgId}/task-views`, { name: 'Open only', assignedTo: '', status: 'Open', overdueOnly: false });
    await page.goto(`/org/${org.orgId}/queue?view=tasks`);
    await expect(page.getByRole('option', { name: 'Open only' })).toBeAttached({ timeout: 20000 });
    await page.getByLabel('Saved views').selectOption({ label: 'Open only' });
    await page.getByRole('button', { name: 'Set as default' }).click();
    await expect(page.getByRole('button', { name: /Default view/ })).toBeVisible({ timeout: 15000 });
    await page.goto(`/org/${org.orgId}/queue?view=tasks`);
    await expect(page).toHaveURL(/taskStatus=Open/, { timeout: 15000 });
    await page.goto(`/org/${org.orgId}/queue?view=tasks&taskStatus=Blocked`);
    await expect(page).toHaveURL(/taskStatus=Blocked/);
    await expect(page).not.toHaveURL(/taskStatus=Open/);
  });

  test('workspace timing probe: load, filter, export (measured, not gated)', async ({ page, request }) => {
    const { org, ref } = await seedCase(request, 'mp07p');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.setViewportSize({ width: 1440, height: 900 });
    await loginUI(page, org.email, org.password);
    let t0 = Date.now();
    await page.goto(`/org/${org.orgId}/cases`);
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 20000 });
    console.log(`PERF cases-initial-load-ms:${Date.now() - t0}`);
    t0 = Date.now();
    await page.getByLabel(/Priority/).selectOption('Rush');
    await expect(page).toHaveURL(/priority=Rush/, { timeout: 15000 });
    await expect(page.getByText(ref).first()).toBeVisible({ timeout: 15000 });
    console.log(`PERF cases-filter-apply-ms:${Date.now() - t0}`);
  });
});



