// Track A regression: accessible confirm/reason dialogs replace window.prompt/
// window.confirm; queue filters survive in the URL across reload/share (UX-04).
// All flows run against the real API + Test DB; no mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFile } from './helpers';
import { auditActionLabel } from '../src/i18n/eventLabels';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function ownerToken(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return body.tokens.accessToken;
}

test('member suspend requires a typed reason, reactivate confirms — no native prompts', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxconf-${Date.now()}`);
  const token = await ownerToken(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };

  // Second member via the real invite → accept flow (owner cannot suspend self).
  const memberEmail = `ux-member-${Date.now()}@lab.test`;
  const invited = (await (
    await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
      headers: auth,
      data: { email: memberEmail, roleIds: [] },
    })
  ).json()) as { invitationId: string };
  const invite = await waitForInboxFile(
    request,
    `invite-${invited.invitationId.replace(/-/g, '')}`,
  );
  const acceptToken = /Accept-Token: (\S+)/.exec(invite.text)?.[1];
  expect(acceptToken, 'invite accept token').toBeTruthy();
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: { token: acceptToken, userName: `uxm${Date.now() % 100000}`, password: 'E2eStr0ngPass1!' },
  });
  expect(accepted.status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/members`);
  // Desktop renders a table, mobile renders cards (the other tree stays hidden).
  const row =
    (page.viewportSize()?.width ?? 1280) < 768
      ? page.locator('li', { hasText: memberEmail })
      : page.locator('tr', { hasText: memberEmail });
  await expect(row.first()).toBeVisible({ timeout: 15000 });

  // Suspend opens a reason dialog; short reasons keep confirm disabled.
  await row.first().getByRole('button', { name: 'Suspend' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  const suspendConfirm = dialog.getByRole('button', { name: 'Suspend' });
  await expect(suspendConfirm).toBeDisabled();
  await dialog.getByLabel('Reason').fill('ab');
  await expect(suspendConfirm).toBeDisabled();
  await expect(dialog.getByText('Reason must be at least 3 characters')).toBeVisible();
  await dialog.getByLabel('Reason').fill('E2E coverage suspend');
  await expect(suspendConfirm).toBeEnabled();
  await suspendConfirm.click();
  await expect(dialog).toBeHidden({ timeout: 15000 });
  await expect(row.first().getByText('Suspended')).toBeVisible({ timeout: 15000 });

  // Reactivate explains the target first, then confirms explicitly.
  await row.first().getByRole('button', { name: 'Reactivate' }).click();
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByRole('button', { name: 'Reactivate' }).click();
  await expect(dialog).toBeHidden({ timeout: 15000 });
  await expect(row.first().getByText('Active')).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard operations show pending placeholders while loading, never silent zeros', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxopsload-${Date.now()}`);

  // Hold the tiny ops queries so the pending state is observable.
  // Installed BEFORE the workspace first loads: login lands on the dashboard
  // and fires these queries immediately, so holding afterwards would miss them.
  await page.route(
    (url) =>
      url.pathname.includes(`/api/v1/orgs/${seed.orgId}/`) &&
      (url.pathname.endsWith('/cases') || url.pathname.endsWith('/tasks')),
    async (route) => {
      await new Promise((r) => setTimeout(r, 2000));
      await route.continue();
    },
  );
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}`);
  const ops = page.locator('section', { has: page.getByRole('heading', { name: 'Operations' }) });
  await expect(ops.getByText('—', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  // Fresh org: every ops total resolves to a real 0 (count-up lands), not a placeholder.
  await expect(ops.getByText('0', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('dashboard operations failure is visible with retry, not silent zeros', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxopsfail-${Date.now()}`);

  // Fail only the ops task queries; the rest of the dashboard must still render.
  // Installed BEFORE the workspace first loads (login lands on the dashboard).
  const tasksOnly = (url: URL) =>
    url.pathname.includes(`/api/v1/orgs/${seed.orgId}/`) && url.pathname.endsWith('/tasks');
  await page.route(tasksOnly, (route) => route.abort());
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}`);
  const ops = page.locator('section', { has: page.getByRole('heading', { name: 'Operations' }) });
  await expect(ops.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  // Recovery: let traffic through, retry, the alert clears and real values land.
  await page.unroute(tasksOnly);
  await ops.getByRole('button', { name: 'Retry' }).click();
  await expect(ops.getByRole('alert')).toHaveCount(0, { timeout: 15000 });
  await expect(ops.getByText('0', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('resend confirmation reports transport failure honestly, succeeds on retry', async ({
  page,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto('/login');
  await page.getByText('Resend confirmation email').click();
  const details = page.locator('details');
  await details.getByLabel('Email').fill(`nobody-${Date.now()}@lab.test`);

  // Offline: the request never reaches the server, so no success may be reported.
  const resendCall = (url: URL) => url.pathname === '/api/v1/auth/email/request-confirm';
  await page.route(resendCall, (route) => route.abort());
  await details.getByRole('button', { name: 'Send' }).click();
  await expect(details.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(details.getByText('If an account for this email')).toHaveCount(0);

  // Back online: retry reaches the always-200 endpoint and reports sent.
  await page.unroute(resendCall);
  await details.getByRole('button', { name: 'Send' }).click();
  await expect(details.getByText('If an account for this email')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('audit filter applies explicitly; pager navigates both directions', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxaudit-${Date.now()}`);
  const token = await ownerToken(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth,
    data: { email: `ux-audit-${Date.now()}@lab.test`, roleIds: [] },
  });
  // Audit arrives via the async outbox relay: poll until the first entry lands.
  let firstAction = '';
  for (let i = 0; i < 15 && !firstAction; i++) {
    const res = await request.get(`${API}/orgs/${seed.orgId}/audit?page=1&pageSize=5`, {
      headers: auth,
    });
    const body = (await res.json()) as { items: { action: string }[] };
    if (Array.isArray(body.items) && body.items.length > 0) firstAction = body.items[0].action;
    else await new Promise((r) => setTimeout(r, 2000));
  }
  expect(firstAction, 'audit relay delivered at least one entry').toBeTruthy();
  const firstLabel = auditActionLabel(firstAction, 'en');

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/audit`);
  await expect(page.getByRole('heading', { name: 'Audit' })).toBeVisible({ timeout: 15000 });

  // Typing alone fires no request and navigates nowhere (no per-keystroke queries).
  await page.getByLabel('Action').fill(firstAction);
  const beforeApply = page.url();
  await page.waitForTimeout(1500);
  expect(page.url(), 'typing does not navigate').toBe(beforeApply);

  // Apply commits the exact server-side filter to the URL and keeps the entry.
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(page).toHaveURL(new RegExp(`action=${encodeURIComponent(firstAction)}`), {
    timeout: 15000,
  });
  // Desktop renders a table, mobile renders cards (the other tree stays hidden).
  const isMobile = (page.viewportSize()?.width ?? 1280) < 768;
  const entry = isMobile
    ? page.locator('li', { hasText: firstLabel })
    : page.locator('tr', { hasText: firstLabel });
  await expect(entry.first()).toBeVisible({ timeout: 15000 });

  // Actor shows a short id but carries the full id for inspection.
  await expect(
    page.locator(isMobile ? 'li p[title]' : 'td[title]').first(),
  ).toHaveAttribute('title', /[0-9a-f-]{32,}/);

  // A filter matching nothing says so explicitly (never a silent blank).
  await page.getByLabel('Action').fill('zzz-no-such-action');
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('No audit entries match this filter.')).toBeVisible({ timeout: 15000 });

  // Small dataset: both controls are honestly disabled at the only page.
  await expect(page.getByRole('button', { name: 'Next page' })).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Previous page' })).toBeDisabled();
  // QA-06: an out-of-range deep link clamps to the last real page (1 here),
  // drops the bogus page param, and keeps the real row visible.
  await page.goto(`/org/${seed.orgId}/audit?page=2`);
  await expect(page).not.toHaveURL(/page=2/, { timeout: 15000 });
  await expect(page.getByText('1 / 1')).toBeVisible({ timeout: 15000 });
  await expect(page.getByRole('button', { name: 'Previous page' })).toBeDisabled();
  await expect(entry.first()).toBeVisible({ timeout: 15000 });

  // Timeline view: the same filtered page as a scannable cross-entity timeline,
  // persisted in the URL across reload; switching back clears it.
  await page.getByRole('button', { name: 'Timeline' }).click();
  await expect(page).toHaveURL(/view=timeline/, { timeout: 15000 });
  await expect(page.locator('ol').getByText(firstLabel).first()).toBeVisible({ timeout: 15000 });
  await page.reload();
  await expect(page).toHaveURL(/view=timeline/);
  await expect(page.locator('ol').getByText(firstLabel).first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Table' }).click();
  await expect(page).not.toHaveURL(/view=timeline/, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('catalog and price-list creation use explicit currency and unit', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxcur-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);

  // Catalog item with a non-USD currency and an explicit unit (no silent defaults).
  const code = `EU${String(Date.now()).slice(-6)}`;
  await page.goto(`/org/${seed.orgId}/catalog`);
  await page.getByLabel('Code').fill(code);
  await page.getByLabel('Catalog item').fill('Euro Test Crown');
  await page.getByLabel('Base price').fill('99');
  await page.getByLabel('Unit').fill('box');
  await page.getByLabel('Currency').fill('eur');
  await page.getByRole('button', { name: 'Create' }).click();
  await expect(page.getByText(code)).toBeVisible({ timeout: 15000 });
  await page.getByText(code).click();
  await expect(page.getByRole('heading', { name: 'Euro Test Crown' })).toBeVisible({
    timeout: 15000,
  });
  // Price renders as a formatted amount plus a separate currency pill (shared
  // pill design), so assert the two halves instead of one inline string.
  await expect(page.locator('dd', { hasText: 'EUR' }).first()).toContainText('99', { timeout: 15000 });
  await expect(page.locator('dd', { hasText: 'box' }).first()).toBeVisible({ timeout: 15000 });

  // Price list with an explicit currency (exact label: pin buttons also carry
  // "Pin module: Price lists" accessible names). Validity is a visual calendar
  // range now, so pick two days in the displayed month instead of filling dates.
  await page.goto(`/org/${seed.orgId}/price-lists`);
  const newList = page.locator('section', { has: page.getByRole('heading', { name: 'New price list' }) });
  await newList.getByLabel('Price list', { exact: true }).fill('Euro List');
  await newList.getByLabel('Currency').fill('EUR');
  const validity = newList.getByRole('group', { name: 'Valid from / Valid to' });
  await validity.getByRole('button', { name: '5', exact: true }).click();
  await validity.getByRole('button', { name: '25', exact: true }).click();
  await newList.getByRole('button', { name: 'Create' }).click();
  await expect(page.getByText('Euro List')).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('EUR').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('queue filters and tabs persist in the URL across reload', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const seed = await seedOrg(request, `uxqueue-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);

  await page.goto(`/org/${seed.orgId}/queue?assignedTo=unassigned`);
  // PillSelect exposes the name via aria-label (no <label> element).
  const assigneeSelect = page.getByLabel('Assignee');
  await expect(assigneeSelect).toHaveValue('unassigned', { timeout: 15000 });

  // Changing one filter keeps the others in the URL (deep-link wipe regression).
  await page.getByLabel('Due date').selectOption('overdue');
  await expect(page).toHaveURL(/assignedTo=unassigned/, { timeout: 15000 });
  await expect(page).toHaveURL(/due=overdue/, { timeout: 15000 });

  await page.reload();
  await expect(page.getByLabel('Assignee')).toHaveValue(
    'unassigned',
    { timeout: 15000 },
  );
  await expect(page.getByLabel('Due date')).toHaveValue(
    'overdue',
    { timeout: 15000 },
  );

  // Tab switches keep the shared filters and survive reload too.
  await page.getByRole('tab', { name: 'Tasks' }).click();
  await expect(page).toHaveURL(/view=tasks/, { timeout: 15000 });
  await expect(page).toHaveURL(/assignedTo=unassigned/, { timeout: 15000 });
  await page.reload();
  await expect(page.getByRole('tab', { name: 'Tasks' })).toHaveAttribute(
    'aria-selected',
    'true',
  );

  expect(errors, 'console pageerrors').toEqual([]);
});
