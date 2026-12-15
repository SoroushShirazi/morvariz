// Phase 05 role-appropriate navigation through the real UI + real API: a
// technician-scoped membership sees operational destinations (Cases, Queue)
// but not administrative tools (Members, Roles, Invitations, Branches, Audit,
// Price lists); direct URLs stay server-guarded without crashing the shell.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

// Delivery is asynchronous (broker + worker poll); polling through the shared
// inbox helper avoids the race where the invite file has not been written yet.
async function inviteToken(
  request: import('@playwright/test').APIRequestContext,
  invitationId: string,
): Promise<string> {
  const file = `invite-${invitationId.replace(/-/g, '')}.txt`;
  const { text } = await waitForInboxFileMatching(request, (name, body) =>
    name === file ? body : null);
  const match = /Accept-Token: (\S+)/.exec(text);
  if (!match) throw new Error(`No accept token in ${file}`);
  return match[1];
}

test('navigation hides administrative tools from technician-scoped members', async ({ page, request }, testInfo) => {
  test.skip(testInfo.project.name !== 'desktop-1280', 'desktop sidebar layout only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `navscope-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };

  async function api<T>(method: 'GET' | 'POST' | 'PUT', url: string, data?: unknown): Promise<{ status: number; body: T }> {
    const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
    const text = await r.text();
    return { status: r.status(), body: (text ? JSON.parse(text) : {}) as T };
  }

  // Technician role: operational permissions only.
  const role = await api<{ roleId: string }>('POST', `/orgs/${seed.orgId}/roles`, { name: 'Technician' });
  expect(role.status).toBe(201);
  const perms = await api('PUT', `/roles/${role.body.roleId}/permissions`, { permissions: ['tasks.read', 'cases.read'] });
  expect(perms.status).toBe(200);

  const techEmail = `tech-${Date.now()}@lab.test`;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: techEmail, roleIds: [role.body.roleId], clinicId: null,
  });
  expect(invite.status).toBe(201);
  const accept = await api('POST', '/invitations/accept', {
    token: await inviteToken(request, invite.body.invitationId), userName: `tech${Date.now() % 100000}`, password: seed.password,
  });
  expect(accept.status).toBe(201);

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, techEmail, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/?$`), { timeout: 15000 });

  const sidebar = page.locator('aside');
  await expect(sidebar.getByRole('link', { name: 'Cases', exact: true })).toBeVisible({ timeout: 15000 });
  await expect(sidebar.getByRole('link', { name: 'Work queue', exact: true })).toBeVisible();
  for (const name of ['Members', 'Roles', 'Invitations', 'Branches', 'Audit', 'Price lists']) {
    await expect(sidebar.getByRole('link', { name, exact: true })).toHaveCount(0);
  }

  // Direct navigation to a guarded page surfaces the server denial, not a crash.
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});

test('mobile bottom navigation points technicians at work, not administration', async ({ page, request }, testInfo) => {
  test.skip(testInfo.project.name !== 'mobile-390', 'mobile bottom-nav layout only');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `navmob-${Date.now()}`);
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

  const techEmail = `techmob-${Date.now()}@lab.test`;
  const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: techEmail, roleIds: [role.body.roleId], clinicId: null,
  });
  expect(invite.status).toBe(201);
  expect((await api('POST', '/invitations/accept', {
    token: await inviteToken(request, invite.body.invitationId), userName: `techmob${Date.now() % 100000}`, password: seed.password,
  })).status).toBe(201);

  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await loginUI(page, techEmail, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/?$`), { timeout: 15000 });

  const bottom = page.locator('nav[aria-label="Primary navigation"]');
  await expect(bottom.getByRole('link', { name: 'Work queue', exact: true })).toBeVisible({ timeout: 15000 });
  await expect(bottom.getByRole('link', { name: 'Members', exact: true })).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
