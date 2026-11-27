// G31 time-off journey through the real UI + real API (Test DB): member
// requests → submits → manager approves with a note; self-approval refused
// (SoD, visible in the UI as no Approve button on own rows); overlap guarded;
// cross-org blind. No mocks.

import { expect, test } from './error-telemetry';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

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

test('Journey S: request, submit, approve with a note; no self-approval', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `leavee2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Member side entirely through the real API: register → confirm → invite → accept.
  const suffix = `lv${Date.now()}`;
  const memberEmail = `leave-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const registered = (await (
    await request.post(`${API}/auth/register`, {
      data: { userName: `leave-${suffix}`, email: memberEmail, password: memberPassword },
    })
  ).json()) as { userId: string };
  await request.post(`${API}/auth/email/confirm`, {
    data: { userId: registered.userId, token: await inboxToken(request, 'confirm-', memberEmail, 'Token') },
  });
  await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: memberEmail, roleIds: [] },
  });
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: { token: await inboxToken(request, 'invite-', memberEmail, 'Accept-Token'), userName: `leave-${suffix}`, password: memberPassword },
  });
  expect(accepted.status()).toBe(201);
  const memberAuth = {
    Authorization: `Bearer ${await tokenFor(request, memberEmail, memberPassword, seed.orgId)}`,
  };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: /^Time off$/ }) });
  await expect(section).toBeVisible({ timeout: 15000 });

  // Owner requests their own leave through the real form → Draft, no Approve button (SoD).
  await section.getByLabel(/^From$/).fill('2026-11-02');
  await section.getByLabel(/^To$/).fill('2026-11-04');
  await section.getByLabel(/^Reason$/).fill('Family trip');
  await section.getByRole('button', { name: /^Create/ }).click();
  const ownRow = section.locator('li', { hasText: 'Family trip' });
  await expect(ownRow.getByText('Draft', { exact: true })).toBeVisible({ timeout: 15000 });
  await ownRow.getByRole('button', { name: /^Submit request/ }).click();
  await expect(ownRow.getByText('Submitted', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(ownRow.getByRole('button', { name: /^Approve/ })).toHaveCount(0);
  const ownList = (await (
    await request.get(`${API}/orgs/${seed.orgId}/leave-requests`, { headers: auth })
  ).json()) as { requestId: string; reason: string | null }[];
  const ownId = ownList.find((r) => r.reason === 'Family trip')!.requestId;
  expect((await request.post(`${API}/leave-requests/${ownId}/approve`, {
    headers: auth, data: { note: null },
  })).status()).toBe(409);

  // Member requests + submits through the real API; the owner approves in the UI.
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
      headers: memberAuth, data: { kind: 'Sick', fromDate: '2026-11-10', toDate: '2026-11-11', reason: 'Flu' },
    })
  ).json()) as { requestId: string };
  expect((await request.post(`${API}/leave-requests/${created.requestId}/submit`, { headers: memberAuth })).status()).toBe(200);
  // The section list fetched before the member's API submit — reload to see it.
  await page.reload();
  const memberRow = section.locator('li', { hasText: 'Flu' });
  await expect(memberRow.getByText('Submitted', { exact: true })).toBeVisible({ timeout: 15000 });
  await memberRow.getByRole('button', { name: /^Approve/ }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel(/Review note/).fill('Get well soon');
  await dialog.getByRole('button', { name: /^Approve/ }).click();
  await expect(memberRow.getByText('Approved', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(memberRow.getByText('Get well soon')).toBeVisible({ timeout: 15000 });

  // Overlap with the approved range is a conflict, never stored.
  expect((await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
    headers: memberAuth, data: { kind: 'Leave', fromDate: '2026-11-11', toDate: '2026-11-12', reason: null },
  })).status()).toBe(409);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey S: cross-org leave is blind', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `leavee2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
      headers: auth, data: { kind: 'Leave', fromDate: '2026-12-01', toDate: '2026-12-02', reason: null },
    })
  ).json()) as { requestId: string };
  expect(created.requestId).toBeTruthy();

  const other = await seedOrg(request, `leavee2e-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  const list = (await (
    await request.get(`${API}/orgs/${other.orgId}/leave-requests`, { headers: otherAuth })
  ).json()) as unknown[];
  expect(list.length).toBe(0);
  expect((await request.post(`${API}/leave-requests/${created.requestId}/submit`, { headers: otherAuth })).status()).toBe(404);
});

test('Away-today strip shows approved absences overlapping today', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `leaveaway-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Member joins through the real invite flow (same as Journey S).
  const suffix = `aw${Date.now()}`;
  const memberEmail = `away-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const memberName = `away-${suffix}`;
  const registered = (await (
    await request.post(`${API}/auth/register`, {
      data: { userName: memberName, email: memberEmail, password: memberPassword },
    })
  ).json()) as { userId: string };
  await request.post(`${API}/auth/email/confirm`, {
    data: { userId: registered.userId, token: await inboxToken(request, 'confirm-', memberEmail, 'Token') },
  });
  await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: memberEmail, roleIds: [] },
  });
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: { token: await inboxToken(request, 'invite-', memberEmail, 'Accept-Token'), userName: memberName, password: memberPassword },
  });
  expect(accepted.status()).toBe(201);
  const memberAuth = {
    Authorization: `Bearer ${await tokenFor(request, memberEmail, memberPassword, seed.orgId)}`,
  };

  // A 3-day UTC window always overlaps the device-local today (max skew < 1 day).
  const day = 86400000;
  const iso = (t: number) => new Date(t).toISOString().slice(0, 10);
  const now = Date.now();
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
      headers: memberAuth, data: { kind: 'Leave', fromDate: iso(now - day), toDate: iso(now + day), reason: 'Away probe' },
    })
  ).json()) as { requestId: string };
  expect((await request.post(`${API}/leave-requests/${created.requestId}/submit`, { headers: memberAuth })).status()).toBe(200);
  expect((await request.post(`${API}/leave-requests/${created.requestId}/approve`, {
    headers: auth, data: { note: 'Enjoy' },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: /^Time off$/ }) });
  await expect(section.getByText('Away today').first()).toBeVisible({ timeout: 15000 });
  await expect(section.getByText(memberName).first()).toBeVisible({ timeout: 15000 });
  await expect(section.getByText('No absences visible today.')).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('manager submits and cancels a member draft from the roster', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `levmgr-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  // Second member joins entirely through the real API.
  const suffix = `lm${Date.now()}`;
  const memberEmail = `leave-mgr-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const memberUser = `leave-mgr-${suffix}`;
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

  // The member files a draft and stops: the manager drives it from the roster.
  const reason = `Manager handles this ${Date.now()}`;
  expect(await (await request.post(`${API}/orgs/${seed.orgId}/leave-requests`, {
    headers: memberAuth,
    data: { kind: 'Leave', fromDate: '2026-12-01', toDate: '2026-12-03', reason },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/members`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: 'Time off' }) });
  await expect(section).toBeVisible({ timeout: 15000 });
  const row = section.locator('li', { hasText: reason });
  await expect(row).toBeVisible({ timeout: 15000 });
  await row.getByRole('button', { name: 'Submit request' }).click();
  await expect(row.getByText('Submitted')).toBeVisible({ timeout: 15000 });
  await row.getByRole('button', { name: 'Cancel' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Confirm' }).click();
  await expect(row.getByText('Cancelled')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
