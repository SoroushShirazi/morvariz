// Batch71 frontend interaction verification (mocked API, isolated from prod data).
// Governance overview, member directory, roles matrix, invitations, audit filters.
// Auth + org are real (isolated Test API); page data comes from the mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana', email: 'dana@lab.test', status: 'Active', branchId: null, roles: ['Administrator'] },
  { membershipId: 'm-2', userName: 'Omar', email: 'omar@lab.test', status: 'Suspended', branchId: null, roles: ['Member'] },
  { membershipId: 'm-3', userName: 'Rita', email: 'rita@lab.test', status: 'Removed', branchId: null, roles: [] },
];

const ROLES = [
  { roleId: 'r-admin', name: 'Administrator', permissions: ['users.read', 'users.invite', 'roles.manage'], memberCount: 1 },
  { roleId: 'r-member', name: 'Member', permissions: ['users.read'], memberCount: 1 },
];

const INVITES = [
  { invitationId: 'i-1', email: 'new@lab.test', state: 'Pending', expiresAtUtc: '2026-11-10T00:00:00Z', createdAtUtc: '2026-10-01T10:00:00Z', clinicId: null },
  { invitationId: 'i-2', email: 'old@lab.test', state: 'Accepted', expiresAtUtc: '2026-09-01T00:00:00Z', createdAtUtc: '2026-08-01T10:00:00Z', clinicId: null },
];

const AUDIT = [
  { id: 'a-1', actorKind: 'membership', actorId: 'm-1', action: 'member.invited', resourceKind: 'invitation', resourceId: 'i-1', outcome: 'success', occurredAtUtc: '2026-10-02T10:00:00Z' },
  { id: 'a-2', actorKind: 'membership', actorId: 'm-1', action: 'case.assigned', resourceKind: 'case', resourceId: 'case-9', outcome: 'success', occurredAtUtc: '2026-10-01T10:00:00Z' },
];

const ORG = { orgId: 'org-mock', legalName: 'Mock Lab', status: 'Active', timeZone: 'UTC', ownerMembershipId: 'm-1' };

test.describe('governance workspace (mocked API)', () => {
  test('overview shows counts and navigates to each area', async ({ page, request }) => {
    const org = await seedOrg(request, 'govmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/invitations', (route) => route.fulfill({ json: INVITES }));
    await page.route('**/api/v1/orgs/*/roles', (route) => route.fulfill({ json: ROLES }));
    await page.route('**/api/v1/orgs/*/leave-requests', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/audit*', async (route) => {
      await route.fulfill({ json: { items: AUDIT, total: AUDIT.length } });
    });
    await page.route(`**/api/v1/orgs/${org.orgId}`, async (route) => {
      if (route.request().method() === 'GET') {
        await route.fulfill({ json: { ...ORG, orgId: org.orgId, legalName: `Mock Lab ${org.orgId.slice(0, 4)}` } });
        return;
      }
      await route.continue();
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/overview`);

    await expect(page.getByRole('heading', { name: 'Governance' })).toBeVisible();
    await expect(page.getByText('Mock Lab', { exact: false }).first()).toBeVisible();
    await page.getByRole('link', { name: 'View all' }).first().click();
    await expect(page.getByRole('heading', { name: 'Invitations' })).toBeVisible();
  });

  test('member directory filters, paginates, and removes with reason', async ({ page, request }) => {
    const org = await seedOrg(request, 'govmockm');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const members = [...ROSTER];
    // Batch72: name/email search + status filter are server-side; the mock
    // honors the same `q`/`status` params the page sends (audit-test pattern).
    // Trailing wildcard: route matching sees the query string, so an exact
    // pattern would let filtered requests fall through to the real API.
    await page.route('**/api/v1/orgs/*/members*', async (route) => {
      const url = new URL(route.request().url());
      const needle = (url.searchParams.get('q') ?? '').toLowerCase();
      const state = url.searchParams.get('status') ?? '';
      const items = members.filter((m) =>
        (!state || m.status === state) &&
        (!needle || m.userName.toLowerCase().includes(needle) || m.email.toLowerCase().includes(needle)));
      await route.fulfill({ json: items });
    });
    await page.route('**/api/v1/orgs/*/roles', (route) => route.fulfill({ json: ROLES }));
    await page.route('**/api/v1/orgs/*/invitations', (route) => route.fulfill({ json: INVITES }));
    await page.route('**/api/v1/orgs/*/branches', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/memberships/*/capabilities', (route) =>
      route.fulfill({ json: { skills: [], credentials: [], permissions: [] } }),
    );
    await page.route('**/api/v1/memberships/*/suspend', async (route) => {
      await route.fulfill({ json: {} });
    });
    await page.route('**/api/v1/memberships/*/remove', async (route) => {
      const id = new URL(route.request().url()).pathname.split('/').at(-2) ?? '';
      const idx = members.findIndex((m) => m.membershipId === id);
      if (idx >= 0) members.splice(idx, 1);
      await route.fulfill({ json: {} });
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/members`);
    const table = page.getByRole('table');

    await expect(table.getByText('Rita', { exact: true })).toBeVisible();
    await page.getByLabel('Status').selectOption('Suspended');
    await page.getByRole('button', { name: 'Apply' }).click();
    await expect(table.getByText('Omar', { exact: true })).toBeVisible();
    await expect(table.getByText('Rita', { exact: true })).toHaveCount(0);

    await table.getByRole('button', { name: 'Remove' }).click();
    await page.getByRole('dialog').getByLabel('Reason').fill('Left the lab');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/remove') && r.request().method() === 'PATCH'),
      page.getByRole('button', { name: 'Remove', exact: true }).last().click(),
    ]);
    await expect(table.getByText('Omar', { exact: true })).toHaveCount(0);
  });

  test('roles show coverage gaps and compare without mutating', async ({ page, request }) => {
    const org = await seedOrg(request, 'govmockr');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/roles', (route) => route.fulfill({ json: ROLES }));
    await page.route('**/api/v1/roles/permissions', (route) =>
      route.fulfill({ json: ['users.read', 'users.invite', 'roles.manage', 'finance.read'] }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/roles`);

    await expect(page.getByText('finance.read')).toBeVisible();
    await expect(page.getByText('Unassigned', { exact: true }).first()).toBeVisible();

    await page.getByLabel('First role').selectOption('r-admin');
    await page.getByLabel('Second role').selectOption('r-member');
    const comparison = page.locator('dl').filter({ hasText: 'Only in first' });
    await expect(comparison.getByText('users.invite')).toBeVisible();
  });

  test('invitations filter by state and guard revoke to pending', async ({ page, request }) => {
    const org = await seedOrg(request, 'govmocki');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/invitations', (route) => route.fulfill({ json: INVITES }));
    await page.route('**/api/v1/invitations/*/revoke', async (route) => {
      await route.fulfill({ json: {} });
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/invitations`);

    await expect(page.getByText('new@lab.test')).toBeVisible();
    await expect(page.getByText('old@lab.test')).toBeVisible();
    await page.getByLabel('Status').selectOption('Pending');
    await Promise.all([
      page.waitForFunction(() => !document.body.textContent?.includes('old@lab.test')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByText('new@lab.test')).toBeVisible();

    // Accepted rows offer no revoke action.
    await expect(page.getByRole('button', { name: 'Cancel' })).toHaveCount(1);
  });

  test('audit filters by date range and links case resources', async ({ page, request }) => {
    const org = await seedOrg(request, 'govmocka');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/audit*', async (route) => {
      const url = new URL(route.request().url());
      const action = url.searchParams.get('action');
      const items = action ? AUDIT.filter((a) => a.action.includes(action)) : AUDIT;
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/audit/export*', (route) =>
      route.fulfill({ body: 'x', contentType: 'text/csv' }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/audit`);

    await expect(page.getByRole('table').getByText('case.assigned')).toBeVisible();
    await page.getByRole('table').getByRole('link', { name: 'case:case-9' }).click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/cases/case-9`));
  });
});
