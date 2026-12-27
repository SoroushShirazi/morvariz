// Task triage slice through the real UI + real API (Test DB): create a task
// with priority + due date from the case page, edit title/notes/due/priority
// via the edit dialog (validation + persistence across reload), then triage it
// in the queue with priority filter and priority/due sorting. No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, pickDate, seedOrg } from './helpers';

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
): Promise<{ caseId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Triage Clinic ${suffix}`, contactName: null, email: null, phone: null,
        address: null, preferences: null, contactConsent: true, preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `TG${suffix}`, name: 'Triage Crown', category: 'Crown',
        unit: 'unit', basePrice: 40, currency: 'USD', description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `TRIAGE-${suffix}`,
        priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { caseId: created.caseId };
}

test('task priority, due date, and edit flow end to end', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `triage-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `t${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const production = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(production).toBeVisible({ timeout: 15000 });

  // Create with priority + due date through the real form.
  await production.getByLabel('Create task').fill('Urgent mill job');
  await pickDate(page, production.getByRole('button', { name: /^Due date:/ }), '2026-12-20');
  await production.getByLabel('Priority').selectOption('Urgent');
  await production.getByRole('button', { name: 'Create task' }).click();
  const row = production.locator('li', { hasText: 'Urgent mill job' });
  await expect(row).toBeVisible({ timeout: 15000 });
  await expect(row.getByText('Urgent', { exact: true })).toBeVisible();
  const dueLabel = new Intl.DateTimeFormat('en-US', { dateStyle: 'medium', timeZone: 'UTC' })
    .format(new Date('2026-12-20T00:00:00Z'));
  await expect(row).toContainText(dueLabel);

  // Edit: retitle, add a note, downgrade priority.
  await row.getByRole('button', { name: 'Edit task' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByLabel('Task title').fill('Urgent mill job v2');
  await dialog.getByLabel('Notes').fill('Shade guide attached');
  await dialog.getByLabel('Priority').selectOption('High');
  await dialog.getByRole('button', { name: 'Save changes' }).click();
  const edited = production.locator('li', { hasText: 'Urgent mill job v2' });
  await expect(edited).toBeVisible({ timeout: 15000 });
  await expect(edited.getByText('High', { exact: true })).toBeVisible();
  await expect(production.getByText('Urgent mill job v2')).toHaveCount(1);

  // Validation: an empty title cannot be saved.
  await edited.getByRole('button', { name: 'Edit task' }).click();
  const dialog2 = page.getByRole('dialog');
  await dialog2.getByLabel('Task title').fill('   ');
  await expect(dialog2.getByRole('button', { name: 'Save changes' })).toBeDisabled();
  await dialog2.getByRole('button', { name: 'Cancel' }).click();

  // Clear the due date explicitly.
  await edited.getByRole('button', { name: 'Edit task' }).click();
  const dialog3 = page.getByRole('dialog');
  await dialog3.getByRole('button', { name: 'Clear due date' }).click();
  await dialog3.getByRole('button', { name: 'Save changes' }).click();
  await expect(production.locator('li', { hasText: 'Urgent mill job v2' })).not.toContainText(dueLabel, { timeout: 15000 });

  // Reload: everything persists from the server.
  await page.reload();
  const productionAfter = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  const reloaded = productionAfter.locator('li', { hasText: 'Urgent mill job v2' });
  await expect(reloaded).toBeVisible({ timeout: 15000 });
  await expect(reloaded.getByText('High', { exact: true })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('queue triages tasks by priority filter and sort', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `triageq-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `q${Date.now() % 100000}`);

  async function createTask(title: string, priority: string, dueDate: string | null) {
    const r = await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth,
      data: { title, notes: null, assignedMembershipId: null, dueDate, requiredSkillId: null, priority },
    });
    expect(r.status()).toBe(201);
  }
  await createTask('Low slow job', 'Low', '2026-12-30');
  await createTask('Urgent rush job', 'Urgent', '2026-12-31');
  await createTask('Normal mid job', 'Normal', '2026-12-01');

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/queue?view=tasks`);
  const taskLinks = page.locator('a[href*="#task-"]');
  await expect(page.locator('li', { hasText: 'Urgent rush job' }).first()).toBeVisible({ timeout: 15000 });

  // Priority filter narrows to the matching task and commits to the URL.
  await page.getByLabel('Priority').selectOption('Urgent');
  await expect(page).toHaveURL(/taskPriority=Urgent/);
  await expect(page.locator('li', { hasText: 'Urgent rush job' }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.locator('li', { hasText: 'Low slow job' })).toHaveCount(0);
  await page.getByLabel('Priority').selectOption('');

  // Sort by priority: most urgent first.
  await Promise.all([
    page.waitForResponse((r) => r.url().includes('/tasks?') && r.url().includes('sort=priority')),
    page.getByLabel('Sort by').selectOption('priority'),
  ]);
  await expect(page).toHaveURL(/taskSort=priority/);
  // waitForResponse fires on network arrival; wait for the re-render before reading order.
  await expect(taskLinks.first()).toContainText('Urgent rush job');
  const titles = await taskLinks.allTextContents();
  expect(titles.findIndex((x) => x.includes('Urgent rush job'))).toBeLessThan(
    titles.findIndex((x) => x.includes('Low slow job')));

  // Sort by due date: earliest first.
  await Promise.all([
    page.waitForResponse((r) => r.url().includes('/tasks?') && r.url().includes('sort=due')),
    page.getByLabel('Sort by').selectOption('due'),
  ]);
  await expect(page).toHaveURL(/taskSort=due/);
  // Earliest due first (server order); wait for the re-render before reading order.
  await expect(taskLinks.first()).toContainText('Normal mid job');
  const titlesDue = await taskLinks.allTextContents();
  expect(titlesDue.findIndex((x) => x.includes('Normal mid job'))).toBeLessThan(
    titlesDue.findIndex((x) => x.includes('Urgent rush job')));

  // Filters survive reload from the URL.
  await page.goto(`/org/${seed.orgId}/queue?view=tasks&taskPriority=High`);
  await expect(page.getByText('No tasks match these filters.').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
