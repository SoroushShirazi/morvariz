// Batch69 frontend interaction verification (mocked API, isolated from prod data).
// Workbench overview, bucket paging, row expansion, start actions with 409 handling,
// team queues, RTL + empty states. Auth + org are real (isolated Test API);
// everything the workbench displays comes from the mocks below.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

interface MockItem {
  kind: string;
  id: string;
  title: string;
  status: string;
  caseId: string | null;
  caseNumber: string | null;
  createdAtUtc: string;
  dueDate: string | null;
  reason: string;
}

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana' },
  { membershipId: 'm-2', userName: 'Omar' },
];

function item(over: Partial<MockItem> & { id: string }): MockItem {
  return {
    kind: 'task',
    title: 'Untitled work',
    status: 'Open',
    caseId: 'case-9',
    caseNumber: null,
    createdAtUtc: '2026-10-01T10:00:00Z',
    dueDate: null,
    reason: 'action-required',
    ...over,
  };
}

test.describe('personal workbench (mocked API)', () => {
  test('overview counts link into paged buckets', async ({ page, request }) => {
    const org = await seedOrg(request, 'wbmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const tasks = [item({ id: 't-1', title: 'Grind coping' }), item({ id: 't-2', title: 'Mill bar' })];
    await page.route('**/api/v1/workbench/overview', (route) =>
      route.fulfill({
        json: {
          tasksOpen: 2, tasksInProgress: 1, tasksBlocked: 0,
          ticketsOpen: 0, ticketsInProgress: 0, ticketsWaiting: 0,
          casesMine: 1, reviewsMine: 0, reworkMine: 0, notificationsUnread: 3,
          tasksUnassigned: null, ticketsUnassigned: null,
        },
      }),
    );
    await page.route('**/api/v1/workbench/items*', async (route) => {
      const url = new URL(route.request().url());
      const bucket = url.searchParams.get('bucket');
      const p = Number(url.searchParams.get('page') ?? 1);
      const size = Number(url.searchParams.get('pageSize') ?? 25);
      const all = bucket === 'task-open' ? tasks : [];
      await route.fulfill({ json: { items: all.slice((p - 1) * size, p * size), total: all.length } });
    });
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/work`);

    await expect(page.getByRole('heading', { name: 'Workbench' })).toBeVisible();
    // The customize toggle group also names sections — scope absence to the cards.
    await expect(page.locator('dl').getByText('Team queue')).toHaveCount(0);
    await page.getByRole('button', { name: /Needs your action · 2/ }).click();
    await expect(page.getByText('Grind coping').first()).toBeVisible();
    await expect(page.getByText('1 / 1', { exact: true })).toBeVisible();

    await page.getByRole('button', { name: 'Back to workbench' }).click();
    await expect(page.getByRole('heading', { name: 'Workbench' })).toBeVisible();
  });

  test('start action refreshes honestly and 409 surfaces without false success', async ({ page, request }) => {
    const org = await seedOrg(request, 'wbmocka');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    let open = [item({ id: 't-9', title: 'Polish crown' })];
    let starts = 0;
    await page.route('**/api/v1/workbench/overview', (route) =>
      route.fulfill({
        json: {
          tasksOpen: open.length, tasksInProgress: 0, tasksBlocked: 0,
          ticketsOpen: 0, ticketsInProgress: 0, ticketsWaiting: 0,
          casesMine: 0, reviewsMine: 0, reworkMine: 0, notificationsUnread: 0,
          tasksUnassigned: null, ticketsUnassigned: null,
        },
      }),
    );
    await page.route('**/api/v1/workbench/items*', async (route) => {
      await route.fulfill({ json: { items: open, total: open.length } });
    });
    await page.route('**/api/v1/tasks/*/start', async (route) => {
      starts += 1;
      if (starts === 1) {
        // First start hits a concurrent change: 409 must refresh, not lie.
        await route.fulfill({ status: 409, json: { code: 'conflict', title: 'Conflict', status: 409 } });
        return;
      }
      open = [];
      await route.fulfill({ json: {} });
    });
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/work?view=task-open`);

    await page.getByRole('button', { name: 'Start' }).click();
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page.getByText('Polish crown').first()).toBeVisible();
    expect(starts).toBe(1);

    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/tasks/t-9/start')),
      page.getByRole('button', { name: 'Start' }).click(),
    ]);
    await expect(page.getByText('Nothing in this section.')).toBeVisible();
    expect(starts).toBe(2);
  });

  test('team queues and notifications strip render for authorized roles', async ({ page, request }) => {
    const org = await seedOrg(request, 'wbmockt');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/workbench/overview', (route) =>
      route.fulfill({
        json: {
          tasksOpen: 0, tasksInProgress: 0, tasksBlocked: 0,
          ticketsOpen: 0, ticketsInProgress: 0, ticketsWaiting: 1,
          casesMine: 0, reviewsMine: 1, reworkMine: 0, notificationsUnread: 2,
          tasksUnassigned: 4, ticketsUnassigned: 1,
        },
      }),
    );
    await page.route('**/api/v1/workbench/items*', async (route) => {
      const url = new URL(route.request().url());
      const bucket = url.searchParams.get('bucket');
      const all =
        bucket === 'ticket-waiting'
          ? [item({ id: 'k-1', kind: 'ticket', title: 'Shade question', status: 'WaitingOnClinic', reason: 'waiting' })]
          : [];
      await route.fulfill({ json: { items: all, total: all.length } });
    });
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/work`);

    await expect(page.locator('dl').getByText('Team queue')).toBeVisible();
    await page.getByRole('button', { name: /Waiting on others · 1/ }).click();
    await expect(page.getByText('Shade question').first()).toBeVisible();
    await page.getByText('Shade question').first().click();
    await expect(page.getByRole('link', { name: /Open record: C-9/ })).toBeVisible();
  });

  test('RTL locale and empty states', async ({ page, request }) => {
    const org = await seedOrg(request, 'wbmocke');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
    await page.route('**/api/v1/workbench/overview', (route) =>
      route.fulfill({
        json: {
          tasksOpen: 0, tasksInProgress: 0, tasksBlocked: 0,
          ticketsOpen: 0, ticketsInProgress: 0, ticketsWaiting: 0,
          casesMine: 0, reviewsMine: 0, reworkMine: 0, notificationsUnread: 0,
          tasksUnassigned: null, ticketsUnassigned: null,
        },
      }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/work`);
    await expect(page.locator('html[dir="rtl"]')).toBeAttached();
    await expect(page.getByRole('heading', { name: 'میز کار' })).toBeVisible();
    await expect(page.getByText('در حال حاضر کاری به شما واگذار نشده است.')).toBeVisible();
  });
});
