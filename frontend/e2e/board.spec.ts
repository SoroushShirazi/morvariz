// Production workspace E2E: board columns, card assign, my work, deadlines,
// workload — all over the real task/case contracts. No mocks.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

async function seedProductionCase(
  request: import('@playwright/test').APIRequestContext,
  seed: { orgId: string },
  auth: Record<string, string>,
  tag: string,
  dueDate: string | null = null,
): Promise<{ caseId: string; caseNumber: string }> {
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `BW Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `BW${tag}`, name: 'BW Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `BW-${tag}`, priority: 'Normal', dueDate, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });
  const fetched = (await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json()) as { caseNumber: string };
  return { caseId: created.caseId, caseNumber: fetched.caseNumber };
}

test('production board groups tasks by status and assigns from the card', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `board-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string }; memberships: { membershipId: string; userName: string }[] };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const me = loginBody.memberships[0];
  const tag = String(Date.now() % 100000);
  const { caseId } = await seedProductionCase(request, seed, auth, tag);
  async function makeTask(title: string): Promise<string> {
    const t = (await (await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth, data: { title, notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: 'Normal' },
    })).json()) as { taskId: string };
    return t.taskId;
  }
  const tOpen = await makeTask(`Board open ${tag}`);
  const tProg = await makeTask(`Board prog ${tag}`);
  const tBlocked = await makeTask(`Board blocked ${tag}`);
  const tDone = await makeTask(`Board done ${tag}`);
  for (const id of [tProg, tBlocked, tDone]) {
    await request.post(`${API}/tasks/${id}/assign`, { headers: auth, data: { membershipId: me.membershipId } });
  }
  await request.post(`${API}/tasks/${tProg}/start`, { headers: auth });
  await request.post(`${API}/tasks/${tBlocked}/block`, { headers: auth, data: { reason: 'waiting on shade' } });
  await request.post(`${API}/tasks/${tDone}/start`, { headers: auth });
  await request.post(`${API}/tasks/${tDone}/complete`, { headers: auth, data: { reason: 'milled fine' } });
  // Rework backlog via a failed inspection + explicit rework task.
  const insp = (await (await request.post(`${API}/cases/${caseId}/inspections`, {
    headers: auth, data: { taskId: null, verdict: 'Fail', reason: 'open margin' },
  })).json()) as { inspectionId: string };
  await request.post(`${API}/cases/${caseId}/inspections/${insp.inspectionId}/rework`, {
    headers: auth, data: { title: `Board rework ${tag}`, notes: null, assignedMembershipId: null, dueDate: null },
  });

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/production`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  async function showStage(name: string) {
    const picker = page.getByLabel('Status', { exact: true });
    if (await picker.isVisible()) await picker.selectOption(name);
  }
  const openCol = page.locator('section[aria-label="Open"]');
  const progCol = page.locator('section[aria-label="In progress"]');
  const blockedCol = page.locator('section[aria-label="Blocked"]');
  const doneCol = page.locator('section[aria-label="Completed"]');
  await showStage('Open');
  await expect(openCol).toBeVisible({ timeout: 15000 });
  await expect(openCol.getByText(`Board open ${tag}`)).toBeVisible({ timeout: 15000 });
  // Blocked reason travels with the card.
  await showStage('Blocked');
  await expect(blockedCol.getByText(`Board blocked ${tag}`)).toBeVisible();
  await expect(blockedCol.getByText('waiting on shade')).toBeVisible();
  await showStage('Open');
  await expect(openCol.getByText(`Board rework ${tag}`)).toBeVisible();
  await showStage('In progress');
  await expect(progCol.getByText(`Board prog ${tag}`)).toBeVisible();
  await showStage('Completed');
  await expect(doneCol.getByText(`Board done ${tag}`)).toBeVisible();

  // Kind filter narrows to the correction backlog and lands in the URL.
  await page.getByLabel('Rework', { exact: true }).selectOption('Rework');
  await expect(page).toHaveURL(/kind=Rework/);
  await showStage('Open');
  await expect(page.locator('section[aria-label="Open"]').getByText(`Board rework ${tag}`)).toBeVisible({ timeout: 15000 });
  await expect(page.locator('section[aria-label="Open"]').getByText(`Board open ${tag}`)).toHaveCount(0);
  await page.getByLabel('Rework', { exact: true }).selectOption('');
  await expect(page).not.toHaveURL(/kind=/);

  // Card-level assignment names the technician and persists.
  await showStage('Open');
  const card = page.locator('section[aria-label="Open"] li', { hasText: `Board open ${tag}` });
  await card.getByLabel(/Reassign/).selectOption(me.membershipId);
  await expect(card.locator('p', { hasText: me.userName }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('my work shows assigned tasks and cases with URL persistence', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `mine-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string }; memberships: { membershipId: string }[] };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const me = loginBody.memberships[0].membershipId as string;
  const tag = String(Date.now() % 100000);
  const { caseId, caseNumber } = await seedProductionCase(request, seed, auth, tag);
  const title = `Mine mill ${tag}`;
  const created = (await (await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth, data: { title, notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: 'Normal' },
  })).json()) as { taskId: string };
  await request.post(`${API}/tasks/${created.taskId}/assign`, { headers: auth, data: { membershipId: me } });
  await request.post(`${API}/cases/${caseId}/assign`, { headers: auth, data: { membershipId: me } });

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/production?tab=mine`);
  await expect(page.getByText(title)).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(caseNumber).first()).toBeVisible();
  await page.reload();
  await expect(page.getByText(title)).toBeVisible({ timeout: 15000 });
  await expect(page).toHaveURL(/tab=mine/);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('deadlines and workload surface server-defined risk', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `risk-${Date.now()}`);
  const loginBody = await (await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })).json() as { tokens: { accessToken: string }; memberships: { membershipId: string; userName: string }[] };
  const auth = { Authorization: `Bearer ${loginBody.tokens.accessToken}` };
  const me = loginBody.memberships[0];
  const tag = String(Date.now() % 100000);
  // Past-due case creation is rejected by validation ("Due date cannot be in
  // the past"), so overdue cases only arise via time passage and cannot be
  // seeded here: the week bucket (+5d, UTC-safe) and past-due tasks (allowed)
  // carry the deadline assertions; the overdue bucket renders honestly empty.
  const future = new Date(Date.now() + 5 * 864e5).toISOString().slice(0, 10);
  const weekCase = await seedProductionCase(request, seed, auth, tag, future);
  const { caseId } = await seedProductionCase(request, seed, auth, `w${tag}`);
  const lateTitle = `Late glaze ${tag}`;
  const late = (await (await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth, data: { title: lateTitle, notes: null, assignedMembershipId: null, dueDate: '2020-01-02', requiredSkillId: null, priority: 'Normal' },
  })).json()) as { taskId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/production?tab=deadlines`);
  await expect(page.getByRole('heading', { name: 'Bottlenecks' })).toBeVisible({ timeout: 15000 });
  // Server buckets: the +5d case is due this week; the past-due task is
  // upcoming and unassigned; the overdue bucket is honestly empty here.
  await expect(page.getByRole('heading', { name: 'Overdue' })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('section').filter({ hasText: 'Next 7 days' }).getByRole('link', { name: new RegExp(weekCase.caseNumber) }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(lateTitle)).toBeVisible();
  // Bottleneck cards deep-link to matching filtered queue views.
  const bottlenecks = page.locator('section').filter({ hasText: 'Bottlenecks' });
  await expect(bottlenecks.getByRole('link', { name: 'Unassigned', exact: true })).toHaveAttribute('href', new RegExp('assignedTo=unassigned'));
  // Workload names the member and offers the unassigned queue with assignment.
  await page.goto(`/org/${seed.orgId}/production?tab=workload`);
  await expect(page.getByRole('link', { name: me.userName }).first()).toBeVisible({ timeout: 15000 });
  const queue = page.locator('section', { has: page.getByRole('heading', { name: 'Unassigned' }) });
  await expect(queue.getByText(lateTitle)).toBeVisible({ timeout: 15000 });
  await queue.locator('li', { hasText: lateTitle }).getByLabel(/Reassign/).selectOption(me.membershipId);
  await expect(queue.getByText(lateTitle)).toHaveCount(0, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
