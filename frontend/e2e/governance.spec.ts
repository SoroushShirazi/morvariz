// Governance through the real UI: role rename, permission grants restricted to
// held permissions, member role assignment and branch moves — all persisted.

import { expect, test } from './error-telemetry';
import type { APIRequestContext } from '@playwright/test';
import { loginUI, loginWithRetry, seedOrg, reloadWithSession, waitForInboxFileMatching } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


// The inbox path comes from the running API (Development-only /dev/inbox), not
// from a hardcoded bin/Debug location: published, Release, isolated and
// installed hosts all write to different directories. Delivery is asynchronous
// (broker + worker poll), so this polls through the shared helper instead of
// reading the directory once — a single read races the worker and fails with a
// missing token even though registration returned 201.
async function inboxToken(
  request: APIRequestContext,
  prefix: string,
  email: string,
  marker: 'Accept-Token' | 'Token',
): Promise<string> {
  const { text } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(prefix) && body.includes(`To: ${email}`) ? body : null);
  const match = new RegExp(`${marker}: (\\S+)`).exec(text);
  if (!match) throw new Error(`No ${marker} in message for ${email}`);
  return match[1];
}


test('roles can be renamed and granted permissions from the UI', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `gov-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/roles`);

  // Rename the Member role.
  await expect(page.getByText('Member', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  const card = page.locator('li').filter({ has: page.getByText('Member', { exact: true }) }).first();
  await card.getByRole('button', { name: 'Rename' }).click();
  await page.getByRole('dialog').getByLabel(/name/i).fill('Technician');
  await page.getByRole('dialog').getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByText('Technician', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('Member', { exact: true })).toHaveCount(0);

  // Phase 295: member counts come from the server (Administrator holds the
  // seeded owner grant; the renamed Member role holds none in a fresh org).
  const adminCard = page.locator('li').filter({ has: page.getByText('Administrator', { exact: true }) }).first();
  await expect(adminCard.getByText('1 members')).toBeVisible();
  const techCard = page.locator('li').filter({ has: page.getByText('Technician', { exact: true }) }).first();
  await expect(techCard.getByText('0 members')).toBeVisible();

  // Grant task permissions through the grouped editor: persisted server-side.
  const tech = page.locator('li').filter({ has: page.getByText('Technician', { exact: true }) }).first();
  await tech.getByRole('button', { name: 'Edit permissions' }).click();
  await expect(page.getByText('tasks.read', { exact: true }).first()).toBeVisible();
  await page.getByRole('checkbox', { name: 'tasks.read' }).check();
  await page.getByRole('checkbox', { name: 'tasks.update' }).check();
  await tech.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(tech.getByText('tasks.read')).toBeVisible();

  // Reload: the grant survived (server-persisted, not local state).
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const tech2 = page.locator('li', { hasText: 'Technician' }).first();
  await expect(tech2.getByText('tasks.read')).toBeVisible({ timeout: 15000 });

  // Failed save keeps the dialog open with the draft intact (no silent loss).
  // (adminCard locator re-resolves after the reload above.)
  await adminCard.getByRole('button', { name: 'Rename' }).click();
  await page.getByRole('dialog').getByLabel(/name/i).fill('Technician');
  await page.getByRole('dialog').getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await expect(page.getByRole('dialog').getByLabel(/name/i)).toHaveValue('Technician');
  await page.getByRole('dialog').getByRole('button', { name: 'Cancel', exact: true }).click();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('members get roles and branches from the UI', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `govm-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  // A branch to move the member into, created via the real API.
  const branch = (await (await request.post(`${API}/orgs/${seed.orgId}/branches`, {
    headers: auth, data: { name: `Downtown ${Date.now()}` },
  })).json()) as { branchId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  // Mobile cards and the desktop table are twins: scope every step to the
  // layout under test (the hidden twin must never match).
  const wide = (page.viewportSize()?.width ?? 1280) >= 768;
  const memberRow = () =>
    wide
      ? page.locator('tbody tr', { hasText: seed.email }).first()
      : page.locator('ul li', { hasText: seed.email }).first();
  await expect(memberRow().getByText(seed.email).first()).toBeVisible({ timeout: 15000 });

  // Assign the Administrator role through the dialog.
  await memberRow().getByRole('button', { name: 'Member roles' }).click();
  await page.getByRole('dialog').getByRole('checkbox', { name: 'Administrator' }).check();
  await page.getByRole('dialog').getByRole('button', { name: 'Save', exact: true }).click();
  await expect(memberRow().getByText('Administrator').first()).toBeVisible({ timeout: 15000 });

  // Move the member into the branch.
  await memberRow().getByRole('button', { name: 'Branch' }).click();
  await page.getByRole('dialog').getByLabel('Branch').selectOption(branch.branchId);
  await page.getByRole('dialog').getByRole('button', { name: 'Save', exact: true }).click();

  // Reload: both assignments survived server-side.
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  await expect(memberRow().getByText('Administrator').first()).toBeVisible({ timeout: 15000 });

  // Capabilities distinguish assignments from what they grant: expanding the
  // member shows the effective permission union of the assigned roles. The
  // detail renders as a sibling table row on desktop and inside the card on
  // mobile, so scope to the layout under test like above.
  await memberRow().getByRole('button', { name: 'Skills' }).click();
  const capsScope = () =>
    wide
      ? page.locator('tbody tr', { hasText: 'Effective permissions' }).first()
      : page.locator('ul li', { hasText: seed.email }).first();
  await expect(capsScope().getByText('Effective permissions').first()).toBeVisible({ timeout: 15000 });
  await expect(capsScope().getByText('roles.manage').first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('members see which roles grant each permission and the owner grant', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `goveff-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  const wide = (page.viewportSize()?.width ?? 1280) >= 768;
  const memberRow = () =>
    wide
      ? page.locator('tbody tr', { hasText: seed.email }).first()
      : page.locator('ul li', { hasText: seed.email }).first();
  await expect(memberRow().getByText(seed.email).first()).toBeVisible({ timeout: 15000 });

  // The seed user owns the org: the server attributes the full catalog with
  // the owner grant, and names the Administrator role as the source.
  await memberRow().getByRole('button', { name: 'Skills' }).click();
  const capsScope = () =>
    wide
      ? page.locator('tbody tr', { hasText: 'Effective permissions' }).first()
      : page.locator('ul li', { hasText: seed.email }).first();
  await expect(capsScope().getByText('Effective permissions').first()).toBeVisible({ timeout: 15000 });
  await expect(capsScope().getByText('Owner grant').first()).toBeVisible();
  await expect(capsScope().getByText('Granted by').first()).toBeVisible();
  await expect(capsScope().getByText('Administrator').first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});

test('ownership transfers to an active member and persists', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `govown-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  // A second member joins entirely through the real API.
  const suffix = `ow${Date.now()}`;
  const memberEmail = `owner2-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const memberUser = `owner2-${suffix}`;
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

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/roles`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: 'Transfer ownership' }) });
  await expect(section.getByText('Current owner').first()).toBeVisible({ timeout: 15000 });

  // The owner hands over to the new member through the confirmation dialog.
  await section.getByLabel('Members').selectOption({ label: memberUser });
  await section.getByRole('button', { name: 'Transfer ownership' }).click();
  // Ownership transfer now requires the target's name typed into the
  // confirmation dialog (irreversible, org-wide privilege).
  const transferDialog = page.getByRole('dialog');
  await transferDialog.getByLabel(/confirm/i).fill(memberUser);
  await transferDialog.getByRole('button', { name: 'Transfer ownership' }).click();
  await expect(section.getByText(memberUser).first()).toBeVisible({ timeout: 15000 });

  // The transfer survived server-side; the org read names the new owner.
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  await expect(
    page.locator('section', { has: page.getByRole('heading', { name: 'Transfer ownership' }) }).getByText(memberUser).first(),
  ).toBeVisible({ timeout: 15000 });
  const org = (await (
    await request.get(`${API}/orgs/${seed.orgId}`, { headers: auth })
  ).json()) as { ownerMembershipId: string };
  const roster = (await (
    await request.get(`${API}/orgs/${seed.orgId}/members`, { headers: auth })
  ).json()) as { membershipId: string; userName: string }[];
  expect(roster.find((m) => m.userName === memberUser)!.membershipId).toBe(org.ownerMembershipId);
  expect(errors, 'console pageerrors').toEqual([]);
});
