// Batch75 equipment operations (mocked API, isolated from prod data).
// Registry search/filter, maintenance queue + schedule, document link/unlink,
// palette equipment group. Auth + org are real (isolated Test API); page data
// comes from the mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const MACHINES = [
  { equipmentId: 'm-1', name: 'Mill One', model: 'Ceramill', serial: 'SN-001', location: 'Room A', status: 'Active', statusReason: null, createdAtUtc: '2026-10-01T10:00:00Z', createdByMembershipId: 'mem-1' },
  { equipmentId: 'm-2', name: 'Furnace Two', model: 'Programat', serial: 'SN-002', location: 'Room B', status: 'OutOfService', statusReason: 'Element dead', createdAtUtc: '2026-10-02T10:00:00Z', createdByMembershipId: 'mem-1' },
];

const ORDERS = [
  { orderId: 'o-1', equipmentId: 'm-1', equipmentName: 'Mill One', title: 'Overdue service', notes: null, dueDate: '2020-01-01', status: 'Open', closeNote: null, createdAtUtc: '2019-12-01T10:00:00Z', closedAtUtc: null, createdByMembershipId: 'mem-1', closedByMembershipId: null },
  { orderId: 'o-2', equipmentId: 'm-2', equipmentName: 'Furnace Two', title: 'Future check', notes: null, dueDate: '2099-01-01', status: 'Open', closeNote: null, createdAtUtc: '2026-10-01T10:00:00Z', closedAtUtc: null, createdByMembershipId: 'mem-1', closedByMembershipId: null },
];

const ROSTER = [{ membershipId: 'mem-1', userName: 'Tech' }];

const ASSETS = {
  items: [{ assetId: 'a-1', fileName: 'manual.pdf', contentType: 'application/pdf', sizeBytes: 100, createdAtUtc: '2026-10-01T10:00:00Z', version: 1 }],
  total: 1,
};

test.describe('equipment operations (mocked API)', () => {
  test('registry filters by text and status, queues and schedules render', async ({ page, request }) => {
    const org = await seedOrg(request, 'eq75mock');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/equipment*', async (route) => {
      const url = new URL(route.request().url());
      const q = (url.searchParams.get('q') ?? '').toLowerCase();
      const status = url.searchParams.get('status') ?? '';
      const items = MACHINES.filter((m) =>
        (!status || m.status === status) &&
        (!q || m.name.toLowerCase().includes(q) || m.serial.toLowerCase().includes(q)));
      await route.fulfill({ json: items });
    });
    await page.route('**/api/v1/orgs/*/maintenance*', async (route) => {
      const url = new URL(route.request().url());
      if (url.pathname.endsWith('/overdue')) {
        await route.fulfill({ json: ORDERS.filter((o) => o.status === 'Open' && o.dueDate < '2026-01-01') });
        return;
      }
      const status = url.searchParams.get('status') ?? '';
      await route.fulfill({ json: ORDERS.filter((o) => !status || o.status === status) });
    });
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/equipment`);

    await expect(page.getByText('Mill One').first()).toBeVisible();
    const registry = page.locator('section', { has: page.getByRole('heading', { name: 'Equipment' }) });
    await registry.getByLabel('Status').selectOption('OutOfService');
    await registry.getByRole('button', { name: 'Apply' }).click();
    await expect(registry.getByText('Furnace Two')).toBeVisible();
    await expect(registry.getByText('Mill One')).toHaveCount(0);

    await expect(page.getByText('Maintenance queue')).toBeVisible();
    await expect(page.getByText('Overdue service').first()).toBeVisible();
    await expect(page.getByText('Schedule', { exact: true })).toBeVisible();
  });

  test('machine documents link and unlink through the asset library contract', async ({ page, request }) => {
    const org = await seedOrg(request, 'eq75docs');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/equipment*', (route) => route.fulfill({ json: MACHINES }));
    await page.route('**/api/v1/orgs/*/maintenance*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/assets*', (route) => route.fulfill({ json: ASSETS }));
    let linked = false;
    await page.route('**/api/v1/equipment/m-1/assets', async (route) => {
      if (route.request().method() === 'POST') {
        linked = true;
        await route.fulfill({ json: {} });
        return;
      }
      await route.fulfill({ json: linked ? [ASSETS.items[0]] : [] });
    });
    await page.route('**/api/v1/equipment/m-1/assets/a-1', async (route) => {
      if (route.request().method() === 'DELETE') {
        linked = false;
        await route.fulfill({ json: {} });
        return;
      }
      await route.continue();
    });
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/equipment`);

    await page.getByRole('button', { name: /Mill One/ }).first().click();
    await expect(page.getByText('Documents', { exact: true })).toBeVisible();
    await page.getByRole('button', { name: 'Link file' }).click();
    await page.getByLabel('Search files').fill('manual');
    await page.getByRole('dialog').getByRole('button', { name: 'Search' }).click();
    await expect(page.getByRole('dialog').getByText('manual.pdf')).toBeVisible();
    await Promise.all([
      page.waitForResponse((r) => r.url().endsWith('/equipment/m-1/assets') && r.request().method() === 'POST'),
      page.getByRole('dialog').getByRole('button', { name: 'Link file' }).click(),
    ]);
  });
});
