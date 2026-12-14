// Batch67 frontend interaction verification (mocked API, isolated from prod data).
// Support Desk queue: dashboard counts, filtering, owner names, assignment with
// 409 refresh semantics, empty/error recovery. Auth + org are real (isolated
// Test API); everything the desk displays comes from the mocks below.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

interface MockTicket {
  ticketId: string;
  caseId: string;
  clinicId: string;
  category: string;
  priority: string;
  title: string;
  status: string;
  ownerMembershipId: string | null;
  dueDate: string | null;
  createdAtUtc: string;
  description?: string | null;
  statusNote?: string | null;
  firstResponseAtUtc?: string | null;
  resolvedAtUtc?: string | null;
  closedAtUtc?: string | null;
}

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana' },
  { membershipId: 'm-2', userName: 'Omar' },
];

function ticket(over: Partial<MockTicket> & { ticketId: string }): MockTicket {
  return {
    caseId: 'case-1',
    clinicId: 'clinic-1',
    category: 'Request',
    priority: 'Normal',
    title: 'Untitled ticket',
    status: 'Open',
    ownerMembershipId: null,
    dueDate: null,
    createdAtUtc: '2026-10-01T10:00:00Z',
    ...over,
  };
}

test.describe('support desk (mocked API)', () => {
  test('dashboard counts link to matching filters', async ({ page, request }) => {
    const org = await seedOrg(request, 'deskmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const counts: Record<string, number> = { Open: 5, InProgress: 2, WaitingOnClinic: 1, Unassigned: 3 };
    await page.route('**/api/v1/orgs/*/tickets*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        const status = url.searchParams.get('status');
        const owner = url.searchParams.get('owner');
        const total =
          status === 'Open' && owner === 'unassigned' ? counts.Unassigned
          : status === 'Open' ? counts.Open
          : status === 'InProgress' ? counts.InProgress
          : status === 'WaitingOnClinic' ? counts.WaitingOnClinic
          : 0;
        await route.fulfill({ json: { items: [], total } });
        return;
      }
      await route.fulfill({ json: { items: [], total: 0 } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/desk`);

    await expect(page.getByText('5', { exact: true }).first()).toBeVisible();
    const openLink = page.getByRole('link', { name: 'Open' });
    await expect(openLink).toHaveAttribute('href', `/org/${org.orgId}/desk?status=Open`);
    await expect(page.getByRole('link', { name: 'Unassigned' })).toHaveAttribute(
      'href',
      `/org/${org.orgId}/desk?status=Open&owner=unassigned`,
    );
  });

  test('filtering narrows the queue and owner names resolve with fallback', async ({ page, request }) => {
    const org = await seedOrg(request, 'deskmockf');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const tickets = [
      ticket({ ticketId: 't-1', title: 'Printer jam', status: 'Open', ownerMembershipId: 'm-1', description: 'Tray 2 stuck' }),
      ticket({ ticketId: 't-2', title: 'Shade mismatch', status: 'Resolved', ownerMembershipId: 'm-2' }),
      ticket({ ticketId: 't-3', title: 'Late delivery', status: 'Open', ownerMembershipId: 'm-9' }),
    ];
    await page.route('**/api/v1/orgs/*/tickets*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        await route.fulfill({ json: { items: [], total: 0 } });
        return;
      }
      const status = url.searchParams.get('status');
      const items = status ? tickets.filter((t) => t.status === status) : tickets;
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/desk`);

    await expect(page.getByText('Printer jam')).toBeVisible();
    // Owner resolution is asserted through the quick-assign selects' values
    // (visible names also live inside option lists, so bare text matching is
    // ambiguous by design).
    await expect(page.getByLabel('Owner: Printer jam')).toHaveValue('m-1');
    await expect(page.getByLabel('Owner: Shade mismatch')).toHaveValue('m-2');
    // The visible fallback name shares its text node with sibling metadata, so
    // assert it inside the row link (option lists can never match there).
    await expect(
      page.getByRole('link', { name: /Late delivery/ }).getByText('Assigned'),
    ).toBeVisible();
    await expect(page.getByText('Tray 2 stuck')).toBeVisible();

    await page.getByLabel('Status').selectOption('Resolved');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/tickets?') && r.url().includes('status=Resolved')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByText('Shade mismatch')).toBeVisible();
    await expect(page.getByText('Printer jam')).toHaveCount(0);
  });

  test('assign updates the row and 409 surfaces an error with refresh', async ({ page, request }) => {
    const org = await seedOrg(request, 'deskmocka');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    let owner: string | null = null;
    let assigns = 0;
    let searches = 0;
    const failOnce: { armed: boolean } = { armed: true };
    await page.route('**/api/v1/orgs/*/tickets*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        await route.fulfill({ json: { items: [], total: 0 } });
        return;
      }
      searches += 1;
      await route.fulfill({
        json: {
          items: [ticket({ ticketId: 't-9', title: 'Rework request', status: 'Open', ownerMembershipId: owner })],
          total: 1,
        },
      });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/tickets/*/assign', async (route) => {
      assigns += 1;
      if (failOnce.armed) {
        failOnce.armed = false;
        await route.fulfill({
          status: 409,
          json: { code: 'conflict', title: 'Conflict', status: 409, detail: 'Ticket changed concurrently.' },
        });
        return;
      }
      const body = await route.request().postDataJSON();
      owner = body.ownerMembershipId as string;
      await route.fulfill({ json: {} });
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/desk`);

    const row = page.getByText('Rework request');
    await expect(row).toBeVisible();
    const searchesBefore = searches;
    await page.getByLabel('Owner: Rework request').selectOption('m-1');
    await expect(page.getByRole('alert')).toBeVisible();
    expect(searches).toBeGreaterThan(searchesBefore);

    failOnce.armed = false;
    await page.getByLabel('Owner: Rework request').selectOption('m-2');
    await page.waitForFunction(() => document.body.textContent?.includes('Omar') ?? false);
    await expect(page.getByLabel('Owner: Rework request')).toHaveValue('m-2');
    await expect(page.getByRole('link', { name: /Rework request.*Omar/ })).toBeVisible();
    expect(assigns).toBe(2);
  });

  test('empty and error states recover through retry', async ({ page, request }) => {
    const org = await seedOrg(request, 'deskmocke');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    // Failure is keyed on the applied filter (not call count): React StrictMode
    // double-fires the initial load in dev, which would otherwise consume
    // sequence-counted failures before the test applies its filter.
    let failedOnce = false;
    await page.route('**/api/v1/orgs/*/tickets*', async (route) => {
      const url = new URL(route.request().url());
      if (url.searchParams.get('pageSize') === '1') {
        await route.fulfill({ json: { items: [], total: 0 } });
        return;
      }
      const status = url.searchParams.get('status') ?? '';
      if (status === '') {
        await route.fulfill({ json: { items: [], total: 0 } });
        return;
      }
      if (!failedOnce) {
        failedOnce = true;
        await route.fulfill({ status: 500, json: { code: 'unexpected', title: 'boom', status: 500 } });
        return;
      }
      await route.fulfill({
        json: { items: [ticket({ ticketId: 't-7', title: 'Recovered ticket' })], total: 1 },
      });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/desk`);
    await expect(page.getByText('No tickets yet.')).toBeVisible();

    await page.getByLabel('Status').selectOption('Open');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('status=Open') && !r.url().includes('pageSize=1')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByRole('alert')).toBeVisible();

    await page.getByRole('button', { name: 'Retry' }).click();
    await expect(page.getByText('Recovered ticket')).toBeVisible();
  });
});
