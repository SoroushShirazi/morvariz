// Batch72 mocked interaction verification (mocked API, isolated from prod data).
// Exceptions Center, reporting tickets section, bulk eligibility preview,
// device-local filter views, Data Quality Center, clinic activity timeline.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const EXCEPTIONS = [
  {
    kind: 'overdue-cases',
    total: 1,
    items: [{ title: 'C-1001', detail: 'due 2026-10-01', caseId: 'case-1', shipmentId: null }],
  },
  {
    kind: 'low-stock',
    total: 1,
    items: [{ title: 'SKU-1 · Item', detail: 'avail 0 unit @ Main', caseId: null, shipmentId: null }],
  },
];

const INTEL = {
  clinicId: 'clinic-1',
  clinicName: 'Mock Clinic',
  asOfUtc: '2026-10-20T10:00:00Z',
  cases: { total: 2, open: 1, completed: 1, cancelledOrRejected: 0, overdueOpen: 0 },
  deliveries: null,
  feedback: { count: 1, averageScore: 2, unhappyCount: 0 },
  financial: null,
  recentCases: [
    { caseId: 'case-9', caseNumber: 'C-9009', status: 'Accepted', createdAtUtc: '2026-10-19T10:00:00Z' },
  ],
  recentFeedback: [
    { caseId: 'case-8', caseNumber: 'C-9008', score: 5, comment: 'Great', createdAtUtc: '2026-10-18T10:00:00Z' },
  ],
  warnings: [],
  tickets: [
    { ticketId: 'tick-1', title: 'Shade question', status: 'Open', caseId: 'case-9', createdAtUtc: '2026-10-20T09:00:00Z' },
  ],
  truncated: false,
};

test.describe('batch72 platform program (mocked API)', () => {
  test('exceptions center lists groups and drills into the owning queue', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72exc');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/exceptions', (route) => route.fulfill({ json: EXCEPTIONS }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/exceptions`);

    await expect(page.getByRole('heading', { name: 'Exceptions' })).toBeVisible();
    await expect(page.getByText('C-1001').first()).toBeVisible();
    await page.getByRole('link', { name: 'View all' }).first().click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/queue\\?due=overdue`));
  });

  test('reports shows tickets by status from the same search endpoint', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72rep');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/tickets*', async (route) => {
      const url = new URL(route.request().url());
      const status = url.searchParams.get('status');
      await route.fulfill({ json: { items: [], total: status === 'Open' ? 3 : 0 } });
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/reports`);

    await expect(page.getByText('Tickets by status')).toBeVisible();
    const section = page.locator('section', { hasText: 'Tickets by status' });
    await expect(section.getByText('3').first()).toBeVisible();
    await section.getByRole('link', { name: 'Open' }).first().click();
    await expect(page).toHaveURL(new RegExp(`/org/${org.orgId}/desk\\?status=Open`));
  });

  test('queue bulk preview counts eligible rows before applying', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72bulk');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/task-views*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/tasks*', (route) => route.fulfill({
      json: {
        items: [
          { taskId: 'task-1', caseId: 'case-1', kind: 'Lab', title: 'Crown Mill', status: 'Open', priority: 'Normal', assignedMembershipId: null, dueDate: null, statusNote: null },
          { taskId: 'task-2', caseId: 'case-2', kind: 'Lab', title: 'Bridge Fit', status: 'Blocked', priority: 'Normal', assignedMembershipId: null, dueDate: null, statusNote: null },
        ],
        total: 2,
      },
    }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/queue?view=tasks`);

    await page.getByRole('checkbox', { name: 'Crown Mill' }).check();
    await page.getByRole('checkbox', { name: 'Bridge Fit' }).check();
    const bulk = page.locator('section', { hasText: 'eligible on this page' });
    await expect(bulk.getByText('1 / 2 eligible on this page')).toBeVisible();
    await bulk.getByRole('combobox').selectOption('complete');
    await expect(bulk.getByText('2 / 2 eligible on this page')).toBeVisible();
  });

  test('cases device views persist locally and re-apply filters', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72views');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/cases*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/exceptions', (route) => route.fulfill({ json: [] }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases?q=hello`);

    await page.getByLabel('Save current view').fill('hello-view');
    await page.getByRole('button', { name: 'Save current view' }).click();
    await expect(page.getByLabel('Device saved views')).toContainText('hello-view');

    await page.reload();
    await expect(page.getByLabel('Device saved views')).toContainText('hello-view');
    await page.goto(`/org/${org.orgId}/cases`);
    await page.getByLabel('Device saved views').selectOption('hello-view');
    await expect(page).toHaveURL(/q=hello/);
  });

  test('data quality flags expired, duplicate, and stale assignments', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72dq');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/invitations', (route) => route.fulfill({
      json: [
        { invitationId: 'i-1', email: 'dup@lab.test', state: 'Pending', expiresAtUtc: '2020-01-01T00:00:00Z', createdAtUtc: '2019-12-01T00:00:00Z' },
        { invitationId: 'i-2', email: 'dup@lab.test', state: 'Pending', expiresAtUtc: '2020-02-01T00:00:00Z', createdAtUtc: '2019-12-02T00:00:00Z' },
        { invitationId: 'i-3', email: 'ok@lab.test', state: 'Accepted', expiresAtUtc: '2020-01-01T00:00:00Z', createdAtUtc: '2019-12-01T00:00:00Z' },
      ],
    }));
    await page.route('**/api/v1/orgs/*/tasks*', (route) => route.fulfill({
      json: {
        items: [
          { taskId: 'task-9', caseId: 'case-9', title: 'Orphan Task', status: 'Open', assignedMembershipId: 'm-gone' },
        ],
        total: 1,
      },
    }));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({
      json: [{ membershipId: 'm-here', userName: 'Here', status: 'Active' }],
    }));
    await page.route('**/api/v1/orgs/*/ops/health', (route) => route.fulfill({
      json: { queues: { outboxDeadLetter: 0, jobsDeadLetter: 0 } },
    }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/quality`);

    await expect(page.getByRole('heading', { name: 'Data quality' })).toBeVisible();
    await expect(page.getByText('dup@lab.test').first()).toBeVisible();
    await expect(page.getByText('Orphan Task')).toBeVisible();
  });

  test('clinic page shows a unified recent-activity timeline', async ({ page, request }) => {
    const org = await seedOrg(request, 'b72clinic');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/clinics/clinic-1', async (route) => {
      if (route.request().method() !== 'GET') { await route.continue(); return; }
      await route.fulfill({ json: {
        clinicId: 'clinic-1', name: 'Mock Clinic', contactName: null, email: null,
        phone: null, address: null, preferences: null, contactConsent: false,
        preferredChannel: null, isActive: true, dentistCount: 0,
      } });
    });
    await page.route('**/api/v1/clinics/*/dentists*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/clinics/*/price-overrides*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/clinics/*/intelligence', (route) => route.fulfill({ json: INTEL }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/clinics/clinic-1`);

    await expect(page.getByText('Recent activity')).toBeVisible();
    await expect(page.getByText('Shade question').first()).toBeVisible();
    await expect(page.getByText('C-9009').first()).toBeVisible();
  });
});
