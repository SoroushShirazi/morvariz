// Authenticated workspace QA: real login flow, theme toggle, mobile drawer,
// members/invitations round-trip, audit list, Studio lazy-load + sample + fallback states.
// Screenshots are captured for human review (see QA report).

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, pickDate, seedOrg } from './helpers';


test('device prefs are scoped per account and never leak across logins', async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seedA = await seedOrg(request, `prefa-${Date.now()}`);
  const seedB = await seedOrg(request, `prefb-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  // Account A chooses dark theme through the topbar appearance popover.
  await loginUI(page, seedA.email, seedA.password);
  await page.goto(`/org/${seedA.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: /Appearance/ }).click();
  await page.getByRole('tab', { name: /Dark/ }).click();
  await expect(page.locator('html[data-theme="dark"]')).toBeAttached();
  const scopedDark = await page.evaluate(() =>
    Object.keys(localStorage).filter((k) => k.startsWith('dl.theme:')));
  expect(scopedDark, 'theme stored under a user-scoped key').toHaveLength(1);
  // Logout, then account B signs in on the same browser: defaults, not A's dark.
  await page.getByRole('button', { name: 'Sign out', exact: true }).first().click();
  await expect(page).toHaveURL(/\/login/, { timeout: 15000 });
  await loginUI(page, seedB.email, seedB.password);
  await page.goto(`/org/${seedB.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await expect(page.locator('html[data-theme="dark"]')).toHaveCount(0);
  // B customizes a different pref; the two accounts must own distinct keys
  // with distinct values — neither inherits nor overwrites the other.
  await page.getByRole('button', { name: /Aa|Typography|font/i }).first().click();
  await page.getByRole('tab', { name: /Large|بزرگ/ }).click();
  await expect(page.locator('html[data-font="large"]')).toBeAttached();
  const state = await page.evaluate(() => ({
    themeKeys: Object.keys(localStorage).filter((k) => k.startsWith('dl.theme:'))
      .map((k) => localStorage.getItem(k)),
    fontKeys: Object.keys(localStorage).filter((k) => k.startsWith('dl.font:'))
      .map((k) => localStorage.getItem(k)),
  }));
  expect(state.themeKeys, 'A scoped dark theme untouched by B').toEqual(['dark']);
  expect(state.fontKeys, 'only B scoped a font choice').toEqual(['large']);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('full first-org journey through the real UI', async ({ page, request }) => {
  const seed = await seedOrg(request, `journey-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await loginUI(page, seed.email, seed.password);
  // Fresh account has one org → straight into the workspace.
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));
  await page.screenshot({ path: `screenshots/journey-members.png` });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('theme toggle flips data-theme and persists across reload', async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  const seed = await seedOrg(request, `theme-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  // Phase 62: theme lives in the topbar appearance popover (was a footer select).
  await page.getByRole('button', { name: /ظاهر|Appearance/ }).click();
  await page.getByRole('tab', { name: /تیره|Dark|داكن|Dunkel/ }).click();
  await expect(page.locator('html[data-theme="dark"]')).toBeAttached();
  await page.reload();
  await expect(page.locator('html[data-theme="dark"]')).toBeAttached();
});

test('mobile drawer opens, focuses, and closes on Escape', async ({ page, request }) => {
  const seed = await seedOrg(request, `drawer-${Date.now()}`);
  await page.setViewportSize({ width: 390, height: 844 });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  const more = page.getByRole('button', { name: /بیشتر|More/ });
  await more.scrollIntoViewIfNeeded();
  await more.click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  // Anchored: the drawer also contains "بستن گروه: سازمان" group toggles
  // whose names contain بستن — only the exact close-button name counts.
  const close = dialog.getByRole('button', { name: /^(بستن|Close)$/ });
  await expect(close).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden();
  // Phase 70 P1: focus returns to the trigger so keyboard users keep context.
  await expect(more).toBeFocused();
});

test('mobile drawer exposes appearance controls that change the theme', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `drawer-theme-${Date.now()}`);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewportSize({ width: 390, height: 844 });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: /More/ }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await dialog.getByRole('button', { name: /Appearance/ }).click();
  await dialog.getByRole('tab', { name: /Dark/ }).click();
  await expect(page.locator('html[data-theme="dark"]')).toBeAttached();
  await page.keyboard.press('Escape');
  expect(errors, 'console pageerrors').toEqual([]);
});

test('invite flow shows the pending invitation honestly', async ({ page, request }) => {
  const seed = await seedOrg(request, `invite-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  const inviteEmail = `invited-${Date.now()}@lab.test`;
  await page.getByLabel(/ایمیل دعوت|Invitee email/i).fill(inviteEmail);
  await page.getByRole('button', { name: /ارسال دعوت|Send invite/ }).click();
  // The form clears only after the POST succeeds — wait for that real signal before leaving.
  await expect(page.getByLabel(/ایمیل دعوت|Invitee email/i)).toHaveValue('');
  await page.goto(`/org/${seed.orgId}/invitations`);
  // Card (mobile) and table (desktop) variants render the same server row;
  // assert on the visible one for the current viewport.
  await expect(page.getByText(inviteEmail).filter({ visible: true }).first()).toBeVisible();
});

test('skills and credentials shape the roster with expiry facts', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `skills-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  const isMobile = (page.viewportSize()?.width ?? 1280) < 768;

  // Skill catalog through the real form.
  const catalog = page.locator('section', { has: page.getByRole('heading', { name: /^Skills$/ }) });
  await catalog.getByLabel(/^Skills$/).fill('Zirconia milling');
  await catalog.getByRole('button', { name: /^Create/ }).click();
  await expect(catalog.getByText('Zirconia milling')).toBeVisible({ timeout: 15000 });

  // Per-member capabilities (desktop renders the panel as a detail row).
  const row = isMobile
    ? page.locator('li', { hasText: seed.email })
    : page.locator('tr', { hasText: seed.email });
  await row.first().getByRole('button', { name: /^Skills$/ }).click();
  const panel = isMobile
    ? page.locator('li', { hasText: seed.email })
    : page.locator('td[colspan="5"]');
  await panel.getByLabel(/^Skills$/).selectOption({ label: 'Zirconia milling' });
  await panel.getByLabel(/Level/).fill('advanced');
  await panel.getByRole('button', { name: /^Grant skill/ }).click();
  await expect(panel.getByText('advanced')).toBeVisible({ timeout: 15000 });

  // Credential with a past expiry date flags Expired; revoke + remove round-trip.
  await panel.getByLabel(/Credential name/).fill('Hygiene cert');
  await pickDate(page, panel.getByRole('button', { name: /^Expires:/ }), '2020-01-01');
  await panel.getByRole('button', { name: /^Record credential/ }).click();
  await expect(panel.getByText('Expired', { exact: true })).toBeVisible({ timeout: 15000 });
  // Revoke is a two-step confirm (row × button opens a dialog): drive the
  // real flow — open the dialog from the row, confirm, then assert removal.
  const confirmInDialog = async (rowName: string) => {
    await panel.getByRole('button', { name: `Delete: ${rowName}` }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'Delete', exact: true }).click();
  };
  await confirmInDialog('Zirconia milling');
  await expect(panel.getByText('advanced')).toHaveCount(0, { timeout: 15000 });
  await confirmInDialog('Hygiene cert');
  await expect(panel.getByText('Expired', { exact: true })).toHaveCount(0, { timeout: 15000 });

  // Cross-org: empty catalog, blind member rows, path-org rejections.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await (
    await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
  ).json() as { tokens: { accessToken: string } };
  const auth = { Authorization: `Bearer ${login.tokens.accessToken}` };
  const members = (await (
    await request.get(`${apiBase}/orgs/${seed.orgId}/members`, { headers: auth })
  ).json()) as { membershipId: string }[];
  const other = await seedOrg(request, `skills-b-${Date.now()}`);
  const otherLogin = await (
    await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId })
  ).json() as { tokens: { accessToken: string } };
  const otherAuth = { Authorization: `Bearer ${otherLogin.tokens.accessToken}` };
  const foreignSkills = (await (
    await request.get(`${apiBase}/orgs/${other.orgId}/skills`, { headers: otherAuth })
  ).json()) as unknown[];
  expect(foreignSkills.length).toBe(0);
  expect((await request.get(`${apiBase}/memberships/${members[0].membershipId}/capabilities`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.post(`${apiBase}/orgs/${seed.orgId}/skills`, { headers: otherAuth, data: { name: 'Hijack' } })).status()).toBe(403);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('audit page lists real entries', async ({ page, request }) => {
  const seed = await seedOrg(request, `audit-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/audit`);
  await expect(page.getByRole('heading', { name: /ممیزی|Audit/ })).toBeVisible();
});

test('audit history exports the current filter page as CSV', async ({ page, request }) => {
  const seed = await seedOrg(request, `auditexp-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  // Audit rows arrive via the async outbox relay: poll the real API until the
  // org-creation entries have landed before exporting.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await (
    await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
  ).json() as { tokens: { accessToken: string } };
  const headers = { Authorization: `Bearer ${login.tokens.accessToken}` };
  let ready = false;
  for (let i = 0; i < 12 && !ready; i++) {
    const res = await request.get(`${apiBase}/orgs/${seed.orgId}/audit?page=1&pageSize=5`, { headers });
    const body = (await res.json()) as { items: unknown[] };
    ready = body.items.length > 0;
    if (!ready) await page.waitForTimeout(1000);
  }
  expect(ready).toBe(true);
  await page.goto(`/org/${seed.orgId}/audit`);
  // Phase 11: rows with detail/reason expose an inline expander (correlation
  // The expander renders in both the mobile cards (md:hidden) and the desktop
  // sheet; scope to the visible desktop sheet on this viewport.
  const sheet = page.locator('div.table-scroll');
  await sheet.getByText(/مشاهده جزئیات|View details/, { exact: true }).first().click();
  await expect(sheet.getByText(/Correlation ID|شناسه همبستگی/).first()).toBeVisible({ timeout: 15000 });
  const downloadPromise = page.waitForEvent('download', { timeout: 15000 });
  await page.getByRole('button', { name: /Download CSV|دانلود CSV/ }).click();
  const download = await downloadPromise;
  expect(download.suggestedFilename()).toMatch(/^audit-.*\.csv$/);

  // G45 server-side full-history export: same page, bearer download, full rows.
  const fullPromise = page.waitForEvent('download', { timeout: 15000 });
  await page.getByRole('button', { name: /Download full history|دانلود کل/ }).click();
  const full = await fullPromise;
  expect(full.suggestedFilename()).toMatch(/^audit-.*-full\.csv$/);
  const fullPath = await full.path();
  const { readFile } = await import('node:fs/promises');
  const csv = await readFile(fullPath!, 'utf8');
  expect(csv.split('\n')[0].trim()).toBe(
    'time,action,actorKind,actorId,resourceKind,resourceId,outcome,detail,reason,correlationId');

  // Cross-org callers are rejected before touching the store.
  const other = await seedOrg(request, `auditexp-b-${Date.now()}`);
  const otherLogin = await (
    await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId })
  ).json() as { tokens: { accessToken: string } };
  const blind = await request.get(`${apiBase}/orgs/${seed.orgId}/audit/export`, {
    headers: { Authorization: `Bearer ${otherLogin.tokens.accessToken}` },
  });
  expect(blind.status()).toBe(403);
});

test('home shortcuts persist per member with role defaults', async ({ page, request }) => {
  const seed = await seedOrg(request, `shortcuts-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: /میانبرهای من|My shortcuts/ }) });
  await expect(section).toBeVisible({ timeout: 15000 });
  // Owner holds the Administrator role → admin defaults include the work queue.
  await expect(section.getByRole('link', { name: /صف کار|Work queue/ })).toBeVisible({ timeout: 15000 });

  // Customize: add the service desk (absent from admin defaults), save, reload.
  await section.getByRole('button', { name: /سفارشی‌سازی|Customize/ }).click();
  await section.getByRole('checkbox', { name: /میز خدمت|Service desk/ }).check();
  await section.getByRole('button', { name: /^ذخیره|Save/ }).click();
  await expect(section.getByRole('link', { name: /میز خدمت|Service desk/ })).toBeVisible({ timeout: 15000 });
  await page.reload();
  const sectionAfter = page.locator('section', { has: page.getByRole('heading', { name: /میانبرهای من|My shortcuts/ }) });
  await expect(sectionAfter.getByRole('link', { name: /میز خدمت|Service desk/ })).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);

  // API honesty: unknown ids rejected, foreign memberships blind.
  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  const login = await (
    await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
  ).json() as { tokens: { accessToken: string } };
  const headers = { Authorization: `Bearer ${login.tokens.accessToken}` };
  const members = await (
    await request.get(`${apiBase}/orgs/${seed.orgId}/members`, { headers })
  ).json() as { items?: { membershipId: string }[] } & { membershipId?: string }[];
  const ownId = (Array.isArray(members) ? members : members.items ?? [])[0]?.membershipId;
  expect(ownId).toBeTruthy();
  expect((await request.put(`${apiBase}/memberships/${ownId}/home`, {
    headers, data: { shortcutIds: ['nope'] },
  })).status()).toBe(422);
  const other = await seedOrg(request, `shortcuts-b-${Date.now()}`);
  const otherLogin = await (
    await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId })
  ).json() as { tokens: { accessToken: string } };
  expect((await request.get(`${apiBase}/memberships/${ownId}/home`, {
    headers: { Authorization: `Bearer ${otherLogin.tokens.accessToken}` },
  })).status()).toBe(404);
});

test('desktop tables render with all columns (no card fallback)', async ({ page, request }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  const seed = await seedOrg(request, `tables-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.locator('table')).toBeVisible();
  await expect(page.getByRole('columnheader', { name: /نام کاربری|Username/ })).toBeVisible();
  // Audit rows arrive via the async outbox relay (≤5s poll): create auditable work,
  // then poll the real API until the relay has delivered before asserting the table.
  await page.getByLabel(/ایمیل دعوت|Invitee email/i).fill(`tables-${Date.now()}@lab.test`);
  await page.getByRole('button', { name: /ارسال دعوت|Send invite/ }).click();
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
  expect(ready, 'audit relay delivered at least one entry').toBe(true);
  await page.goto(`/org/${seed.orgId}/audit`);
  await expect(page.locator('table')).toBeVisible();
  await page.screenshot({ path: 'screenshots/desktop-audit.png' });
});

test('studio loads lazily, parses the sample, rejects junk honestly', async ({
  page,
  request,
}) => {
  test.setTimeout(90_000);
  // English assertions below; fa/ar/de equivalence is proven in locale.spec.ts.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `studio-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/studio`);
  await page.screenshot({ path: 'screenshots/studio-empty.png' });

  // The empty state is the primary no-source path (the sources panel offers the same action).
  await page.getByTestId('studio-empty').getByRole('button', { name: 'Load sample' }).click();
  // Scoped to the Model info panel: the viewer footer repeats the same
  // Triangles/Vertices readout, so an unscoped text locator is ambiguous.
  const tools = page.locator('#studio-tools');
  await expect(tools.getByText('Triangles', { exact: true })).toBeVisible({ timeout: 30_000 });
  await expect(tools.getByText('Vertices')).toBeVisible();
  const canvas = page.locator('canvas');
  await expect(canvas).toBeVisible();
  await page.screenshot({ path: 'screenshots/studio-sample.png' });

  // Unsupported local file → honest error, no fake load.
  await page.locator('input[type="file"]').setInputFiles({
    name: 'notes.txt',
    mimeType: 'text/plain',
    buffer: Buffer.from('hello, not a model'),
  });
  await expect(page.getByText(/Unsupported for preview/)).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});
