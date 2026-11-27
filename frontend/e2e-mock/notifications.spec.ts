// Batch68 frontend interaction verification (mocked API, isolated from prod data).
// Bell, inbox, filters, pagination, read transitions, detail expansion with
// authorized case resolution + unavailable fallback, RTL, empty/error recovery.
// Auth + org are real (isolated Test API); everything else comes from the mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

interface MockNotif {
  notificationId: string;
  eventType: string;
  category: string;
  resourceType: string | null;
  resourceId: string | null;
  caseId: string | null;
  actorMembershipId: string | null;
  createdAtUtc: string;
  readAtUtc: string | null;
}

const ROSTER = [
  { membershipId: 'm-1', userName: 'Dana' },
  { membershipId: 'm-2', userName: 'Omar' },
];

function notif(over: Partial<MockNotif> & { notificationId: string }): MockNotif {
  return {
    eventType: 'task-assigned',
    category: 'production',
    resourceType: 'task',
    resourceId: 'task-1',
    caseId: 'case-9',
    actorMembershipId: 'm-2',
    createdAtUtc: '2026-10-01T10:00:00Z',
    readAtUtc: null,
    ...over,
  };
}

function statefulInbox(initial: MockNotif[]) {
  const rows = new Map(initial.map((n) => [n.notificationId, { ...n }]));
  return {
    list: () => [...rows.values()].sort((a, b) => (a.createdAtUtc < b.createdAtUtc ? 1 : -1)),
    setRead: (id: string, read: boolean) => {
      const row = rows.get(id);
      if (!row) return false;
      row.readAtUtc = read ? '2026-10-02T10:00:00Z' : null;
      return true;
    },
    markAll: () => {
      let n = 0;
      for (const row of rows.values()) {
        if (!row.readAtUtc) {
          row.readAtUtc = '2026-10-02T10:00:00Z';
          n += 1;
        }
      }
      return n;
    },
    unread: () => [...rows.values()].filter((r) => !r.readAtUtc).length,
  };
}

test.describe('notification center (mocked API)', () => {
  test('bell shows unread count, recent items, and links to the inbox', async ({ page, request }) => {
    const org = await seedOrg(request, 'notifmock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const inbox = statefulInbox([
      notif({ notificationId: 'n-1', eventType: 'ticket-assigned', category: 'support' }),
      notif({ notificationId: 'n-2', eventType: 'qc-failed', category: 'quality', readAtUtc: '2026-10-01T11:00:00Z' }),
    ]);
    await page.route('**/api/v1/notifications/unread-count', (route) =>
      route.fulfill({ json: { unread: inbox.unread() } }),
    );
    await page.route('**/api/v1/notifications?*', async (route) => {
      const url = new URL(route.request().url());
      if (url.pathname !== '/api/v1/notifications') return route.fallback();
      const items = inbox.list();
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases`);

    const bell = page.getByRole('button', { name: '1 unread notifications' });
    await expect(bell).toBeVisible();
    await bell.click();
    await expect(page.getByText('A support ticket was assigned to you').first()).toBeVisible();
    await page.getByRole('link', { name: 'View all' }).click();
    await expect(page.getByRole('heading', { name: 'Notification center' })).toBeVisible();
  });

  test('inbox filters, paginates, and marks rows read/unread', async ({ page, request }) => {
    const org = await seedOrg(request, 'notifmockq');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const inbox = statefulInbox(
      Array.from({ length: 30 }, (_, i) =>
        notif({
          notificationId: `n-${i}`,
          eventType: i % 3 === 0 ? 'ticket-assigned' : 'task-assigned',
          category: i % 3 === 0 ? 'support' : 'production',
          createdAtUtc: `2026-10-${String((i % 28) + 1).padStart(2, '0')}T10:00:00Z`,
        }),
      ),
    );
    await page.route('**/api/v1/notifications/unread-count', (route) =>
      route.fulfill({ json: { unread: inbox.unread() } }),
    );
    // Specific sub-paths first: Playwright tries routes in registration order and
    // the `?*` glob below also matches `/notifications/{id}/read` and `/read-all`.
    await page.route('**/api/v1/notifications/*/read', async (route) => {
      const id = new URL(route.request().url()).pathname.split('/').at(-2) ?? '';
      const body = await route.request().postDataJSON();
      if (!inbox.setRead(id, body.read === true)) {
        await route.fulfill({ status: 404, json: { code: 'not-found', title: 'missing', status: 404 } });
        return;
      }
      await route.fulfill({ json: { notificationId: id, readAtUtc: '2026-10-02T10:00:00Z' } });
    });
    await page.route('**/api/v1/notifications/read-all', async (route) => {
      const marked = inbox.markAll();
      await route.fulfill({ json: { marked } });
    });
    await page.route('**/api/v1/notifications?*', async (route) => {
      const url = new URL(route.request().url());
      if (url.pathname !== '/api/v1/notifications') return route.fallback();
      const category = url.searchParams.get('category');
      const unreadOnly = url.searchParams.get('unreadOnly');
      const p = Number(url.searchParams.get('page') ?? 1);
      const size = Number(url.searchParams.get('pageSize') ?? 25);
      let items = inbox.list();
      if (category) items = items.filter((r) => r.category === category);
      if (unreadOnly === 'true') items = items.filter((r) => !r.readAtUtc);
      if (unreadOnly === 'false') items = items.filter((r) => !!r.readAtUtc);
      await route.fulfill({ json: { items: items.slice((p - 1) * size, p * size), total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/notifications`);

    await expect(page.getByText('1 / 2', { exact: true })).toBeVisible();
    await page.getByLabel('Category').selectOption('support');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/notifications?') && r.url().includes('category=support')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);
    await expect(page.getByText('1 / 1', { exact: true })).toBeVisible();

    await page.getByLabel('Read state').selectOption('all');
    await page.getByLabel('Category').selectOption('');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/notifications?') && !r.url().includes('category=')),
      page.getByRole('button', { name: 'Apply' }).click(),
    ]);

    // Row locators re-resolve after each mutation, so assert on the globally
    // unique action buttons (filter <option> text can never match a button).
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/read') && r.request().method() === 'PATCH'),
      page.getByRole('button', { name: 'Mark as read' }).first().click(),
    ]);
    await expect(page.getByRole('button', { name: 'Mark as unread' }).first()).toBeVisible();
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/read') && r.request().method() === 'PATCH'),
      page.getByRole('button', { name: 'Mark as unread' }).first().click(),
    ]);
    await expect(page.getByRole('button', { name: 'Mark as unread' })).toHaveCount(0);

    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/notifications?')),
      page.getByRole('button', { name: 'Mark all as read' }).click(),
    ]);
    await expect(page.getByRole('button', { name: 'Mark as unread' }).first()).toBeVisible();
  });

  test('detail expansion resolves the case live and degrades honestly', async ({ page, request }) => {
    const org = await seedOrg(request, 'notifmockd');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    const inbox = statefulInbox([
      notif({ notificationId: 'n-live', eventType: 'review-requested', category: 'design' }),
      notif({ notificationId: 'n-gone', eventType: 'case-assigned', category: 'case', caseId: 'case-gone' }),
      notif({ notificationId: 'n-mystery', eventType: 'future-event-x', category: 'case' }),
    ]);
    await page.route('**/api/v1/notifications/unread-count', (route) =>
      route.fulfill({ json: { unread: inbox.unread() } }),
    );
    await page.route('**/api/v1/notifications?*', async (route) => {
      const url = new URL(route.request().url());
      if (url.pathname !== '/api/v1/notifications') return route.fallback();
      const items = inbox.list();
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }),
    );
    await page.route('**/api/v1/cases/case-gone', (route) =>
      route.fulfill({ status: 404, json: { code: 'not-found', title: 'missing', status: 404 } }),
    );
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/notifications`);

    // Unknown event type renders a generic fallback, never a crash.
    await expect(page.getByText('Notification', { exact: true }).first()).toBeVisible();

    await page.getByRole('button', { name: /New review request/ }).click();
    await expect(page.getByRole('link', { name: /Open record: C-9/ })).toHaveAttribute(
      'href',
      `/org/${org.orgId}/cases/case-9`,
    );
    await expect(page.getByText('Omar', { exact: true })).toBeVisible();

    await page.getByRole('button', { name: /A case was assigned to you/ }).click();
    await expect(page.getByText('This record is no longer available to you.')).toBeVisible();
    await expect(page.getByRole('link', { name: /Open record/ })).toHaveCount(0);
  });

  test('RTL locale, empty and error states recover through retry', async ({ page, request }) => {
    const org = await seedOrg(request, 'notifmocke');
    let failedOnce = false;
    await page.route('**/api/v1/notifications/unread-count', (route) =>
      route.fulfill({ json: { unread: 0 } }),
    );
    await page.route('**/api/v1/notifications?*', async (route) => {
      const url = new URL(route.request().url());
      if (url.pathname !== '/api/v1/notifications') return route.fallback();
      const unreadOnly = url.searchParams.get('unreadOnly') === 'true';
      if (unreadOnly && !failedOnce) {
        failedOnce = true;
        await route.fulfill({ status: 500, json: { code: 'unexpected', title: 'boom', status: 500 } });
        return;
      }
      await route.fulfill({ json: { items: [], total: 0 } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/notifications`);
    await expect(page.locator('html[dir="rtl"]')).toBeAttached();
    await expect(page.getByRole('heading', { name: 'مرکز اعلان‌ها' })).toBeVisible();
    await expect(page.getByText('اعلان تازه‌ای نیست.')).toBeVisible();

    await page.getByLabel('وضعیت خواندن').selectOption('unread');
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/notifications?') && r.url().includes('unreadOnly=true')),
      page.getByRole('button', { name: 'اعمال' }).click(),
    ]);
    await expect(page.getByRole('alert')).toBeVisible();

    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/notifications?') && r.url().includes('unreadOnly=true')),
      page.getByRole('button', { name: 'تلاش مجدد' }).click(),
    ]);
    await expect(page.getByText('اعلان خوانده‌نشده‌ای نیست. همه‌چیز به‌روز است.')).toBeVisible();
  });
});
