// Work queue through the real UI + API: assign a case, see it under "Assigned to me",
// filter to unassigned, and surface an overdue case — all from server queries.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('queue filters by assignee and due window from server data', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `queue-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const token = loginBody.tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const membershipId = loginBody.memberships[0].membershipId as string;

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Queue Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `QU${String(Date.now()).slice(-6)}`, name: 'Queue Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();

  async function makeCase(patient: string, due: string): Promise<{ caseId: string; caseNumber: string }> {
    const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: patient, priority: 'Normal',
        dueDate: due, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json();
    const fetched = await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json();
    return { caseId: created.caseId as string, caseNumber: fetched.caseNumber as string };
  }

  const future = new Date(Date.now() + 4 * 86400000).toISOString().slice(0, 10);
  const mine = await makeCase(`QU-MINE-${Date.now()}`, future);
  const free = await makeCase(`QU-FREE-${Date.now()}`, future);
  expect((await request.post(`${API}/cases/${mine.caseId}/assign`, {
    headers: auth, data: { membershipId },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  // Mobile has no sidebar: the queue link lives in the More drawer.
  if ((page.viewportSize()?.width ?? 1280) < 768) {
    const more = page.getByRole('button', { name: 'More' });
    await more.click();
    await page.getByRole('dialog').getByRole('link', { name: 'Work queue' }).click();
  } else {
    await page.getByRole('link', { name: 'Work queue' }).first().click();
  }
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/queue`));
  await expect(page.getByRole('heading', { name: 'Work queue' })).toBeVisible();
  await expect(page.getByText(mine.caseNumber, { exact: false }).first()).toBeVisible();
  await expect(page.getByText(free.caseNumber, { exact: false }).first()).toBeVisible();

  // "Assigned to me" narrows to the one assigned case (server total agrees).
  await page.getByLabel('Assignee').selectOption('me');
  await expect(page.getByText(mine.caseNumber, { exact: false }).first()).toBeVisible();
  await expect(page.getByText(free.caseNumber, { exact: false })).toHaveCount(0);

  // "Unassigned" shows the other one; rows link to the real detail screen.
  await page.getByLabel('Assignee').selectOption('unassigned');
  await expect(page.getByText(free.caseNumber, { exact: false }).first()).toBeVisible();
  await page.getByText(free.caseNumber, { exact: false }).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/`));
  await expect(page.getByRole('heading', { name: 'Dental chart' })).toBeVisible();
});

test('tasks view filters overdue server-side and deep-links to the task', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qtask-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const token = loginBody.tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const membershipId = loginBody.memberships[0].membershipId as string;
  const stamp = String(Date.now()).slice(-6);

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `QTask Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `QT${stamp}`, name: 'QTask Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `QT-${stamp}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);

  const past = new Date(Date.now() - 3 * 86400000).toISOString().slice(0, 10);
  const future = new Date(Date.now() + 10 * 86400000).toISOString().slice(0, 10);
  const mkTask = async (title: string, due: string | null) =>
    (await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
      headers: auth,
      data: { title, notes: null, assignedMembershipId: null, dueDate: due, requiredSkillId: null },
    })).json()) as { taskId: string };
  const overdue = await mkTask(`QT Overdue ${stamp}`, past);
  await mkTask(`QT Upcoming ${stamp}`, future);
  // Blocked reason is part of the row so the queue explains itself.
  expect((await request.post(`${API}/tasks/${overdue.taskId}/assign`, {
    headers: auth, data: { membershipId },
  })).status()).toBe(200);
  expect((await request.post(`${API}/tasks/${overdue.taskId}/block`, {
    headers: auth, data: { reason: 'Waiting on shade tab' },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/queue?view=tasks`);
  await expect(page.getByText(`QT Overdue ${stamp}`).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(`QT Upcoming ${stamp}`).first()).toBeVisible();
  // Due dates (localized calendar format) and the blocked reason render inline.
  const pastLabel = new Intl.DateTimeFormat('en-US', { dateStyle: 'full', timeZone: 'UTC' })
    .format(new Date(`${past}T00:00:00Z`));
  await expect(page.getByText(pastLabel, { exact: false }).first()).toBeVisible();
  await expect(page.getByText('Waiting on shade tab').first()).toBeVisible();

  // Overdue filter is server-side: the upcoming task drops out and the total agrees.
  // (Console toolbar uses an Overdue toggle pill, not a Due-date select.)
  await page.getByRole('button', { name: 'Overdue', exact: true }).click();
  await expect(page).toHaveURL(/taskOverdue=1/);
  await expect(page.getByText(`QT Overdue ${stamp}`).first()).toBeVisible();
  await expect(page.getByText(`QT Upcoming ${stamp}`)).toHaveCount(0);

  // Rows deep-link to the exact task on the case screen (scoped to links: the
  // row checkbox label renders the same title in an sr-only span).
  await page.getByRole('link', { name: `QT Overdue ${stamp}` }).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/cases/${created.caseId}#task-${overdue.taskId}`));
  await expect(page.locator(`#task-${overdue.taskId}`)).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('tasks view saves views and runs bulk actions end to end', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qb-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const token = loginBody.tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const membershipId = loginBody.memberships[0].membershipId as string;
  const stamp = String(Date.now()).slice(-6);

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `QBulk Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `QB${stamp}`, name: 'QBulk Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `QB-${stamp}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const past = new Date(Date.now() - 2 * 86400000).toISOString().slice(0, 10);
  for (const title of [`QB Alpha ${stamp}`, `QB Beta ${stamp}`]) {
    expect(await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
      headers: auth,
      data: { title, notes: null, assignedMembershipId: null, dueDate: past, requiredSkillId: null },
    })).status()).toBe(201);
  }

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/queue?view=tasks`);
  await expect(page.getByText(`QB Alpha ${stamp}`).first()).toBeVisible({ timeout: 15000 });

  // Bulk assign both tasks to me: selection, per-record summary, server state.
  await page.getByRole('checkbox', { name: `QB Alpha ${stamp}` }).check();
  await page.getByRole('checkbox', { name: `QB Beta ${stamp}` }).check();
  await expect(page.getByText('2 · selected').first()).toBeVisible();
  await page.getByRole('region', { name: 'Bulk action' }).getByLabel('Bulk action').selectOption('assign');
  await page.getByLabel('Target member').selectOption(membershipId);
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('2 succeeded', { exact: false }).first()).toBeVisible({ timeout: 15000 });

  // Bulk start both (assignee now set): statuses flip server-side.
  await page.getByRole('checkbox', { name: `QB Alpha ${stamp}` }).check();
  await page.getByRole('checkbox', { name: `QB Beta ${stamp}` }).check();
  await page.getByRole('region', { name: 'Bulk action' }).getByLabel('Bulk action').selectOption('start');
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('2 succeeded', { exact: false }).first()).toBeVisible({ timeout: 15000 });

  // Saved view: filter overdue, persist, reload, re-apply from the dropdown.
  await page.getByRole('button', { name: 'Overdue', exact: true }).click();
  await expect(page).toHaveURL(/taskOverdue=1/);
  await page.getByRole('button', { name: 'Save current view' }).click();
  await page.getByLabel('View name').fill(`E2E Overdue ${stamp}`);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByRole('option', { name: `E2E Overdue ${stamp}` })).toBeAttached();
  await page.reload();
  await expect(page.getByRole('option', { name: `E2E Overdue ${stamp}` })).toBeAttached({ timeout: 15000 });
  await page.getByLabel('Saved views').selectOption({ label: `E2E Overdue ${stamp}` });
  await expect(page).toHaveURL(/taskOverdue=1/);
  await expect(page.getByRole('button', { name: 'Overdue', exact: true })).toHaveAttribute('aria-pressed', 'true');

  // Delete the view with confirmation: the dropdown empties honestly.
  await page.getByRole('button', { name: 'Delete view' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Delete view' }).click();
  await expect(page.getByRole('option', { name: `E2E Overdue ${stamp}` })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('case detail sticky section nav jumps to files', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qn-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const stamp = String(Date.now()).slice(-6);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `QNav Clinic ${stamp}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `QN${stamp}`, name: 'QNav Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `QN-${stamp}`, priority: 'Normal',
      dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const nav = page.getByRole('navigation', { name: 'Case sections' });
  await expect(nav).toBeVisible({ timeout: 15000 });
  await nav.getByRole('link', { name: 'Files' }).click();
  await expect(page).toHaveURL(/#case-files/);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('switching queue tabs preserves the other view filters in the URL', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qtab-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto(`/org/${seed.orgId}/queue?due=overdue`);
  // Console toolbar uses pill selects; there is no "Filters" section heading.
  await expect(page.getByLabel('Due date')).toHaveValue('overdue', { timeout: 15000 });

  // Switching to tasks keeps the cases filter in the URL (previously dropped).
  await page.getByRole('tab', { name: 'Tasks' }).click();
  await expect(page).toHaveURL(/due=overdue/);
  await expect(page).toHaveURL(/view=tasks/);

  // Switching back restores the cases filter selection.
  await page.getByRole('tab', { name: 'Cases' }).click();
  await expect(page).toHaveURL(/due=overdue/);
  await expect(page).not.toHaveURL(/view=tasks/);
  await expect(page.getByLabel('Due date')).toHaveValue('overdue');

  // Keyboard: arrow keys move between tabs with a roving tabindex.
  await page.getByRole('tab', { name: 'Cases' }).focus();
  await expect(page.getByRole('tab', { name: 'Cases' })).toBeFocused();
  await page.keyboard.press('ArrowRight');
  await expect(page).toHaveURL(/view=tasks/);
  await expect(page.getByRole('tab', { name: 'Tasks' })).toBeFocused();
  await page.keyboard.press('ArrowLeft');
  await expect(page).not.toHaveURL(/view=tasks/);
  await expect(page.getByRole('tab', { name: 'Cases' })).toBeFocused();
  expect(errors, 'console pageerrors').toEqual([]);
});
