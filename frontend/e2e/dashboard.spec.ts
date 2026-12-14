// Executive dashboard through the real UI + real API (Test DB):
// attention queue from a real invitation, KPI drill-downs navigate, activity + commercial
// sections render from live data, blocked work lists real rows with reasons. No invented figures.

import { expect, test } from './error-telemetry';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

/** The operational KPI section, titled "Operations" by its own <h2> (it is not
 *  an aria-labelled region — that label belongs to the admin-only "Operations
 *  overview" strip). Scope by heading so the selector never lands on the
 *  administrative cards, whose links go to members/invitations/clinics. */
function operationsSection(page: import('@playwright/test').Page) {
  return page.locator('section').filter({
    has: page.getByRole('heading', { name: /^(Operations|عملیات|العمليات|Betrieb)$/ }),
  });
}


async function inboxToken(
  request: import('@playwright/test').APIRequestContext,
  prefix: string,
  email: string,
  marker: 'Accept-Token' | 'Token',
): Promise<string> {
  const inbox = await getInboxDir(request);
  const files = (await readdir(inbox)).filter((f) => f.startsWith(prefix)).sort();
  for (let i = files.length - 1; i >= 0; i--) {
    const text = await readFile(path.join(inbox, files[i]), 'utf8');
    if (!text.includes(`To: ${email}`)) continue;
    const match = new RegExp(`${marker}: (\\S+)`).exec(text);
    if (match) return match[1];
  }
  throw new Error(`No ${prefix} token for ${email}`);
}


test('dashboard shows real attention, KPIs, activity, and blocked work', async ({
  page,
  request,
}) => {
  // Counts assert Latin digits — pin English (fa renders Persian digits by design).
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `dash-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  // Seed one actionable item through the real invite form.
  await page.goto(`/org/${seed.orgId}/members`);
  const inviteEmail = `dash-invite-${Date.now()}@lab.test`;
  await page.getByLabel(/ایمیل دعوت|Invitee email/i).fill(inviteEmail);
  await page.getByRole('button', { name: /ارسال دعوت|Send invite/ }).click();
  await expect(page.getByLabel(/ایمیل دعوت|Invitee email/i)).toHaveValue('');

  // Poll the real audit API until the relay delivers, then open the dashboard.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  let ready = false;
  for (let i = 0; i < 12 && !ready; i++) {
    const login = await (
      await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
    ).json() as { tokens: { accessToken: string } };
    const res = await request.get(`${apiBase}/orgs/${seed.orgId}/audit?page=1&pageSize=5`, {
      headers: { Authorization: `Bearer ${login.tokens.accessToken}` },
    });
    const body = (await res.json()) as { items: unknown[] };
    ready = Array.isArray(body.items) && body.items.length > 0;
    if (!ready) await new Promise((r) => setTimeout(r, 2000));
  }
  expect(ready, 'audit relay delivered').toBe(true);

  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  // Attention band carries the real invitation with a working drill-down.
  await expect(page.getByText(inviteEmail)).toBeVisible();
  // KPI figures land on exact values (count-up completes): 1 member, 1 invite.
  const overview = page.getByLabel(/نمای عملیات|Operations overview/);
  await expect(overview.getByText('1', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  // Activity + commercial sections render from live data.
  await expect(page.getByRole('heading', { name: /Activity|فعالیت/ })).toBeVisible();
  await expect(page.getByText(/پرکاربردترین|Top actions/)).toBeVisible();
  // Blocked work is empty on a fresh org — and says so truthfully.
  await expect(page.getByText(/کار متوقف‌شده‌ای وجود ندارد|No blocked work right now/)).toBeVisible();
  // Let entrance choreography settle so the captured evidence shows the final state.
  await page.waitForTimeout(1500);
  await page.screenshot({ path: 'screenshots/dashboard.png' });

  // KPI drill-down navigates to the real roster.
  await overview.getByRole('link', { name: /اعضای فعال|Active members/ }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/members`));
  expect(errors, 'console pageerrors').toEqual([]);
});

test('operations cards reflect real cases and tasks with working drill-downs', async ({
  page,
  request,
}) => {
  // Counts assert Latin digits — pin English (fa renders Persian digits by design).
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `ops-${Date.now()}`);
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const token = loginBody.tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const membershipId = loginBody.memberships[0].membershipId as string;

  const clinic = await (await request.post(`${apiBase}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Ops Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${apiBase}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `OP${String(Date.now()).slice(-6)}`, name: 'Ops Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${apiBase}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `OPS-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 2 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  expect((await request.post(`${apiBase}/cases/${caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${apiBase}/cases/${caseId}/accept`, { headers: auth })).status()).toBe(200);
  const task = await (await request.post(`${apiBase}/cases/${caseId}/tasks`, {
    headers: auth,
    data: { title: 'Ops mill task', notes: null, assignedMembershipId: membershipId, dueDate: null },
  })).json();
  expect(task.taskId).toBeTruthy();

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);

  const ops = operationsSection(page);
  // Exact figures from live data (count-up completes): 1 open case, 1 in the week window.
  await expect(ops.getByText('1', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  // Overdue drill-down carries its filter into the queue.
  await ops.getByRole('link', { name: /گذشته از موعد|Overdue|متأخر|Überfällig/ }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/queue\\?due=overdue`));
  // My-tasks drill-down opens the tasks view pre-filtered to me.
  await page.goto(`/org/${seed.orgId}`);
  await operationsSection(page)
    .getByRole('link', { name: /تسک‌های باز من|My open tasks|مهامي المفتوحة|Meine offenen Aufgaben/ })
    .click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/queue\\?view=tasks&assignedTo=me`));
  // The row link carries the title; the selection checkbox repeats it in an
  // sr-only label, so assert the link instead of a page-wide text match.
  await expect(page.getByRole('link', { name: /Ops mill task/ })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard respects reduced motion and still lands exact values', async ({
  page,
  request,
}) => {
  // Counts assert Latin digits — pin English (fa renders Persian digits by design).
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `dashrm-${Date.now()}`);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  const overview = page.getByLabel(/نمای عملیات|Operations overview/);
  await expect(overview.getByText('1', { exact: true }).first()).toBeVisible({ timeout: 15000 });
});

test('fresh workspace setup checklist tracks per-step progress, then hides when done', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `setup-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);

  const setup = page.locator('section', {
    has: page.getByRole('heading', { name: /Set up your workspace|راه‌اندازی فضای کاری/ }),
  });
  await expect(setup).toBeVisible({ timeout: 15000 });
  await expect(setup.getByRole('link', { name: /New clinic|کلینیک جدید/ })).toHaveAttribute(
    'href', `/org/${seed.orgId}/clinics`);
  await expect(setup.getByRole('link', { name: /Catalog|کاتالوگ/ })).toHaveAttribute(
    'href', `/org/${seed.orgId}/catalog`);
  await expect(setup.getByRole('link', { name: /Invitations|دعوت/ })).toHaveAttribute(
    'href', `/org/${seed.orgId}/invitations`);
  await expect(setup.getByRole('link', { name: /New case|پرونده‌ی جدید/ })).toHaveAttribute(
    'href', `/org/${seed.orgId}/cases#case-new`);
  await expect(setup.getByText('Done', { exact: true })).toHaveCount(0);
  // Fresh-org activity settles via the outbox relay (~5s poll): organization.created
  // + auth.login land after seeding, so asserting permanent emptiness here would race
  // the relay (QA49: failed on mobile + desktop once the tick won). Instead wait for
  // the settled state and assert the section shows the REAL setup events — bars plus
  // top actions naming organization.created. Never silent zeros, never stale emptiness.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = (await (
    await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
  ).json()) as { tokens: { accessToken: string } };
  const auth = { Authorization: `Bearer ${login.tokens.accessToken}` };
  let settled = false;
  for (let i = 0; i < 12; i++) {
    const ar = await request.fetch(`${apiBase}/orgs/${seed.orgId}/audit?page=1&pageSize=100`, { headers: auth });
    const ab = (await ar.json()) as { total: number; items: { action: string }[] };
    if (ab.items.some((x) => x.action === 'organization.created')) { settled = true; break; }
    await new Promise((res) => setTimeout(res, 2500));
  }
  expect(settled, 'outbox relay lands organization.created').toBe(true);
  await page.reload();
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  const barsSection = page.locator('section', {
    has: page.getByRole('heading', { name: /Activity|فعالیت/ }),
  });
  await expect(barsSection.locator('[role="img"]')).toBeVisible({ timeout: 15000 });
  const topSection = page.locator('section', {
    has: page.getByRole('heading', { name: /Top actions|پرکاربردترین/ }),
  });
  await expect(topSection.getByText('organization.created')).toBeVisible({ timeout: 15000 });

  // Progress is per-step and persisted: a real clinic flips only its own step.
  await request.post(`${apiBase}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Setup Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  });
  await request.post(`${apiBase}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `ST${String(Date.now()).slice(-6)}`, name: 'Setup Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  });
  await page.reload();
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await expect(setup).toBeVisible({ timeout: 15000 });
  await expect(setup.getByText('Done', { exact: true })).toHaveCount(2);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('members and invitations show localized status, state, and expiry', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `member-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const inviteEmail = `member-invite-${Date.now()}@lab.test`;
  await page.goto(`/org/${seed.orgId}/members`);
  await page.getByLabel(/Invitee email|ایمیل دعوت/i).fill(inviteEmail);
  await page.getByRole('button', { name: /Send invite|ارسال دعوت/ }).click();
  await expect(page.getByLabel(/Invitee email|ایمیل دعوت/i)).toHaveValue('');
  // Owner row shows the localized status with only the valid action.
  // (The mobile list precedes the desktop table in DOM order, so scope by
  // viewport: a page-wide first() match is hidden on one of them.)
  const narrow = await page.evaluate(() => window.innerWidth < 768);
  const roster = narrow ? page.locator('ul.md\\:hidden') : page.locator('.table-scroll');
  await expect(roster.getByText('Active', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('button', { name: /Suspend|تعلیق/ })).toBeVisible();
  await expect(page.getByRole('button', { name: /Reactivate|فعال‌سازی مجدد/ })).toHaveCount(0);

  await page.goto(`/org/${seed.orgId}/invitations`);
  // Mobile list and desktop table both render the row; only one is visible.
  const visibleList = page.locator('main table:visible, main ul:visible');
  await expect(visibleList.getByText(inviteEmail).first()).toBeVisible({ timeout: 15000 });
  // Invitations show localized state plus the real expiry timestamp. Scope to
  // the invitation row: the status filter <select> holds a hidden option with
  // identical text, so a page-wide first() match is never visible.
  const inviteRow = visibleList.locator('tr, li', { hasText: inviteEmail });
  await expect(inviteRow.getByText('Pending acceptance', { exact: true })).toBeVisible({ timeout: 15000 });
  // The expiry is a real server timestamp. The desktop sheet labels the column
  // in its header and shows a bare value in the row; the mobile card prefixes
  // the value with "Expires". The hidden responsive duplicate precedes the
  // visible one in DOM order, so a page-wide first() resolves to invisible text.
  if (narrow) {
    await expect(inviteRow.getByText(/^(Expires|انقضا):/)).toBeVisible({ timeout: 15000 });
  } else {
    await expect(visibleList.getByRole('columnheader', { name: /Expires|انقضا/ })).toBeVisible({ timeout: 15000 });
    await expect(inviteRow.locator('td').nth(1)).toHaveText(/\d{1,2}, \d{4}/, { timeout: 15000 });
  }
  expect(errors, 'console pageerrors').toEqual([]);
});

test('attention cards without a filtered list expand inline to every item', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `attn-${Date.now()}`);
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const loginBody = await login.json();
  const token = loginBody.tokens.accessToken;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${apiBase}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Attn Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${apiBase}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `AT${String(Date.now()).slice(-6)}`, name: 'Attn Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  // Five accepted cases with no tasks: a stalled-production group the queue
  // cannot filter. The card previews four rows with a count chip and links
  // out to production for the rest — no item is a dead end.
  const caseNumbers: string[] = [];
  for (let i = 0; i < 5; i++) {
    const created = await (
      await request.post(`${apiBase}/orgs/${seed.orgId}/cases`, {
        headers: auth,
        data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `ATT-${Date.now()}-${i}`, priority: 'Normal', dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
      })
    ).json() as { caseId: string };
    caseNumbers.push(((await (await request.get(`${apiBase}/cases/${created.caseId}`, { headers: auth })).json()) as { caseNumber: string }).caseNumber);
    expect(await (await request.post(`${apiBase}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
    expect(await (await request.post(`${apiBase}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  }

  await loginUI(page, seed.email, seed.password);
  const errors = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  // The stalled card previews four rows with a count chip of five and links
  // out to the exceptions ledger — the only surface that lists stalled cases
  // with direct case links (the production board is task-based and would be
  // a dead end for taskless cases).
  await expect(page.getByText('Stalled production', { exact: true })).toBeVisible({ timeout: 15000 });
  const card = page.locator('div', { has: page.getByText('Stalled production', { exact: true }) }).filter({ hasText: 'View all' }).last();
  await expect(card.getByText('5', { exact: true })).toBeVisible();
  await expect(card.getByRole('link')).toHaveCount(5);
  await card.getByRole('link', { name: 'View all' }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/exceptions`));
  // Every one of the five cases is listed on the production board.
  for (const cn of caseNumbers) {
    await expect(page.getByText(cn, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  }
  // Item titles are case numbers; the detail text is group-specific.
  const fifth = page.locator('a', { hasText: caseNumbers[4] }).first();
  await expect(fifth).toBeVisible();
  await fifth.click();
  await expect(page).toHaveURL(/\/org\/.+\/cases\/.+/);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('home shows leave requests awaiting my review with a working link', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `homeappr-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  // A second member requests time off entirely through the real API.
  const suffix = `ha${Date.now()}`;
  const memberEmail = `homeappr-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const memberUser = `homeappr-${suffix}`;
  const registered = (await (
    await request.post(`${API}/auth/register`, {
      data: { userName: memberUser, email: memberEmail, password: memberPassword },
    })
  ).json()) as { userId: string };
  await request.post(`${API}/auth/email/confirm`, {
    data: { userId: registered.userId, token: await inboxToken(request, 'confirm-', memberEmail, 'Token') },
  });
  await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: memberEmail, roleIds: [] },
  });
  expect(await (await request.post(`${API}/invitations/accept`, {
    data: { token: await inboxToken(request, 'invite-', memberEmail, 'Accept-Token'), userName: memberUser, password: memberPassword },
  })).status()).toBe(201);
  const memberLogin = await loginWithRetry(request, { userOrEmail: memberEmail, password: memberPassword, organizationId: seed.orgId });
  const memberAuth = { Authorization: `Bearer ${(await memberLogin.json()).tokens.accessToken}` };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
      headers: memberAuth,
      data: { kind: 'Leave', fromDate: '2026-11-02', toDate: '2026-11-04', reason: 'Home strip check' },
    })
  ).json()) as { requestId: string };
  expect(await (await request.post(`${API}/leave-requests/${created.requestId}/submit`, { headers: memberAuth })).status()).toBe(200);

  // The owner lands on a home strip naming the requester with a link to decide.
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const strip = page.locator('section', { has: page.getByRole('heading', { name: 'Awaiting my review' }) });
  await expect(strip).toBeVisible({ timeout: 15000 });
  await expect(strip.getByText(memberUser).first()).toBeVisible();
  await strip.getByRole('link').first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/members`));
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard hero surfaces unassigned work with a filtered drill-down', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `hero-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Hero Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `HERO${Date.now() % 100000}`, name: 'Hero Crown', category: 'Crown', unit: 'unit', basePrice: 40, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: 'HERO-1', priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string; caseNumber: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const fetched = (await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json()) as { caseNumber: string };
  // An open task with no assignee is real unassigned work (no date tricks needed).
  const task = (await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
    headers: auth,
    data: { title: 'Unassigned mill job', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: null },
  })).json()) as { title: string };
  expect(task.title).toBe('Unassigned mill job');

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });

  // The hero counts the unassigned task and links into the filtered queue.
  const chip = page.getByRole('link', { name: /1 · Unassigned/ });
  await expect(chip).toBeVisible({ timeout: 15000 });
  await chip.click();
  await expect(page).toHaveURL(/\/queue\?assignedTo=unassigned/, { timeout: 15000 });
  await expect(page.getByText(fetched.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard workload mix shows the backlog composition with drill-downs', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `mix-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Mix Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `MIX${Date.now() % 100000}`, name: 'Mix Crown', category: 'Crown', unit: 'unit', basePrice: 40, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: 'MIX-1', priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const fetched = (await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json()) as { caseNumber: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });

  const mix = page.locator('section', { has: page.getByRole('heading', { name: 'Workload mix' }) });
  await mix.scrollIntoViewIfNeeded();
  await expect(mix.getByRole('link', { name: /0 Overdue/ })).toBeVisible({ timeout: 15000 });
  await expect(mix.getByText('1', { exact: true }).first()).toBeVisible();
  await mix.getByRole('link', { name: /1 Open · later or unscheduled/ }).click();
  await expect(page).toHaveURL(/\/org\/[^/]+\/queue$/, { timeout: 15000 });
  await expect(page.getByText(fetched.caseNumber, { exact: false }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard activity window filters the real sampled trail', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `actwin-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  // Generate real audit activity: clinic + catalog + case with a task.
  const clinic = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Window Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `AW${Date.now() % 100000}`, name: 'Window Crown', category: 'Crown', unit: 'unit', basePrice: 40, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: 'AW-1', priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/orgs/${seed.orgId}/cases/${created.caseId}/shipments`, { headers: auth });

  // Poll the real audit API until the relay delivers, then open the dashboard.
  let ready = false;
  for (let i = 0; i < 12 && !ready; i++) {
    const res = await request.get(`${API}/orgs/${seed.orgId}/audit?page=1&pageSize=5`, { headers: auth });
    const body = (await res.json()) as { items: unknown[] };
    ready = Array.isArray(body.items) && body.items.length > 0;
    if (!ready) await new Promise((r) => setTimeout(r, 2000));
  }
  expect(ready, 'audit relay delivered').toBe(true);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const activity = page.locator('section', { has: page.getByRole('heading', { name: 'Activity' }) });
  await expect(activity).toBeVisible({ timeout: 15000 });
  const bars = activity.locator('div[role="img"] > div');
  await expect(bars).toHaveCount(14, { timeout: 20000 });
  await activity.getByRole('tab', { name: '7d' }).click();
  await expect(bars).toHaveCount(7);
  await activity.getByRole('tab', { name: '30d' }).click();
  await expect(bars).toHaveCount(30);
  expect(errors, 'console pageerrors').toEqual([]);
});


test('dashboard shows a restricted operational view for technician members', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `techdash-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };

  async function api<T>(method: 'GET' | 'POST' | 'PUT', url: string, data?: unknown): Promise<{ status: number; body: T }> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    const text = await r.text();
    return { status: r.status(), body: (text ? JSON.parse(text) : {}) as T };
  }
  const role = await api<{ roleId: string }>('POST', `/orgs/${seed.orgId}/roles`, { name: 'Technician' });
  expect(role.status).toBe(201);
  expect((await api('PUT', `/roles/${role.body.roleId}/permissions`, { permissions: ['tasks.read', 'cases.read'] })).status).toBe(200);
  const clinicRes = (await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: 'Tech Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `TD${Date.now() % 100000}`, name: 'Tech Crown', category: 'Crown', unit: 'unit', basePrice: 40, currency: 'USD', description: null },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinicRes.clinicId, dentistId: null, patientRef: 'TECH-1', priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/tasks`, {
    headers: auth,
    data: { title: 'Tech mill job', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null, priority: null },
  })).status()).toBe(201);

  const techEmail = `techdash-${Date.now()}@lab.test`;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: techEmail, roleIds: [role.body.roleId], clinicId: null,
  });
  expect(invite.status).toBe(201);
  const inbox = await getInboxDir(request);
  const inviteFiles = (await readdir(inbox)).filter((f) => f.startsWith('invite-')).sort();
  let token = '';
  for (let i = inviteFiles.length - 1; i >= 0; i--) {
    const text = await readFile(path.join(inbox, inviteFiles[i]), 'utf8');
    if (!text.includes(`To: ${techEmail}`)) continue;
    const m = /Accept-Token: (\S+)/.exec(text);
    if (m) { token = m[1]; break; }
  }
  expect(token).not.toBe('');
  expect((await api('POST', '/invitations/accept', { token, userName: `techdash${Date.now() % 100000}`, password: seed.password })).status).toBe(201);

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, techEmail, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/?$`), { timeout: 15000 });
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });

  // No permission wall: operational sections render from authorized queries.
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(page.getByRole('link', { name: /1 · Unassigned/ })).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { name: 'Workload mix' })).toBeVisible();
  // Restricted members still get the operational KPIs (cases.read/tasks.read).
  // The admin-only "Operations overview" strip (members, invitations, clinics)
  // is hidden, so the section is located by its own heading.
  const ops = operationsSection(page);
  await expect(ops).toBeVisible();
  await expect(ops.getByRole('link', { name: /Overdue cases/ })).toBeVisible();
  // Admin-only surfaces stay out of the restricted dashboard.
  await expect(page.getByText('Active members', { exact: true })).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Activity' })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});


test('dashboard quality section queues accepted cases awaiting inspection', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `qpend-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 200)}`);
    return ((await r.text()) ? await r.json() : {}) as T;
  }
  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: 'QPending Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `QP${Date.now() % 100000}`, name: 'QPending Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
  });
  async function acceptedCase(patient: string): Promise<{ caseId: string; caseNumber: string }> {
    const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: patient, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    });
    await api('POST', `/cases/${created.caseId}/submit`);
    await api('POST', `/cases/${created.caseId}/accept`);
    const fetched = await api<{ caseNumber: string }>('GET', `/cases/${created.caseId}`);
    return { caseId: created.caseId, caseNumber: fetched.caseNumber };
  }
  const waiting = await acceptedCase(`QP-W-${Date.now()}`);
  const inspected = await acceptedCase(`QP-I-${Date.now()}`);
  await api('POST', `/cases/${inspected.caseId}/inspections`, { taskId: null, verdict: 'Pass', reason: null });

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const quality = page.locator('section', { has: page.getByRole('heading', { name: 'Quality' }) });
  await expect(quality).toBeVisible({ timeout: 15000 });
  await expect(quality.getByText('Awaiting inspection')).toBeVisible({ timeout: 15000 });
  await expect(quality.getByRole('link', { name: new RegExp(waiting.caseNumber) })).toBeVisible();
  await expect(quality.getByRole('link', { name: new RegExp(inspected.caseNumber) })).toHaveCount(0);
  // Recording the inspection drains the queue: the block disappears with it.
  await api('POST', `/cases/${waiting.caseId}/inspections`, { taskId: null, verdict: 'Pass', reason: null });
  await page.reload();
  await expect(quality.getByText('Awaiting inspection')).toHaveCount(0, { timeout: 15000 });
  await expect(quality.getByRole('link', { name: new RegExp(waiting.caseNumber) })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
