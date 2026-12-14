// Batch88 mocked: enterprise center — overview, branches, workcells, inventory.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const OVERVIEW = {
  branches: [
    { branchId: 'b-1', name: 'HQ Main', code: 'HQ-1', isActive: true, activeCases: 2, openTasks: 3, unassignedTasks: 1, blockedTasks: 0, locations: 2, equipmentLinked: 1 },
  ],
  tasks: { total: 5, unassigned: 1, blocked: 0, rework: 1, completed: 2 },
  workcells: [{ workcellId: 'w-1', name: 'Milling Cell', branchName: 'HQ Main', equipmentCount: 1, operationsLast30d: 4, note: 'Recorded operations in the last 30 days.' }],
  locations: [{ locationId: 'l-1', name: 'Shelf A', code: 'A-1', branchName: 'HQ Main', movementRows: 6, note: 'All-time movement rows.' }],
  quality: { recentInspections: 2, failed: 0, openNonconformances: 0, activeHolds: 0 },
  shipments: { inTransit: 1, recentNumbers: ['S-1'] },
  procurement: { openRequests: 1, openOrders: 0, suppliers: 2 },
  equipment: { active: 3, outOfService: 0, retired: 0, overdueMaintenance: 0 },
  finance: [{ branchId: 'b-1', branchName: 'HQ Main', currency: 'USD', invoiced: 100, paid: 40, outstanding: 60, invoiceCount: 1 }],
  financeNote: 'Grouped by branch and currency; never converted.',
  suppliers: [{ name: 'Ivoclar', orderCount: 2 }],
  clinics: [{ name: 'Mock Clinic', dentistCount: 1, activeCaseCount: 2 }],
  manufacturers: [{ name: 'Ivoclar', productCount: 0 }],
  branchesNetwork: [{ name: 'HQ Main', memberCount: 1 }],
  unavailable: [],
  generatedAtUtc: '2026-11-05T10:00:00Z',
  capsNote: 'Branches capped at 10.',
};

let branches: { branchId: string; name: string; code?: string | null; isActive: boolean }[] = [];
let workcells: { workcellId: string; name: string; branchName?: string | null; equipmentCount: number; isActive: boolean }[] = [];
let locations: { locationId: string; name: string; code?: string | null; branchId?: string | null; isActive: boolean }[] = [];

async function mockEnterprise(page: import('@playwright/test').Page) {
  branches = [{ branchId: 'b-1', name: 'HQ Main', code: 'HQ-1', isActive: true }];
  workcells = [{ workcellId: 'w-1', name: 'Milling Cell', branchName: 'HQ Main', equipmentCount: 1, isActive: true }];
  locations = [{ locationId: 'l-1', name: 'Shelf A', code: 'A-1', branchId: 'b-1', isActive: true }];
  await page.route('**/api/v1/orgs/*/enterprise/overview', (route) => route.fulfill({ json: OVERVIEW }));
  await page.route('**/api/v1/orgs/*/branches', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string } | null;
      const row = { branchId: 'b-9', name: body?.name ?? 'New', code: null, isActive: true };
      branches.push(row);
      await route.fulfill({ json: { branchId: row.branchId }, status: 201 });
      return;
    }
    await route.fulfill({ json: branches });
  });
  await page.route('**/api/v1/orgs/*/branches/*/reactivate', async (route) => {
    const id = route.request().url().split('/branches/')[1].split('/')[0];
    const row = branches.find((b) => b.branchId === id);
    if (row) row.isActive = true;
    await route.fulfill({ json: row ?? {} });
  });
  await page.route('**/api/v1/orgs/*/branches/*/deactivate', async (route) => {
    const id = route.request().url().split('/branches/')[1].split('/')[0];
    const row = branches.find((b) => b.branchId === id);
    if (row) row.isActive = false;
    await route.fulfill({ json: {} });
  });
  await page.route('**/api/v1/orgs/*/enterprise/workcells*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string } | null;
      const row = { workcellId: 'w-9', name: body?.name ?? 'Cell', branchName: null, equipmentCount: 0, isActive: true };
      workcells.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: workcells });
  });
  await page.route('**/api/v1/enterprise/workcells/*/equipment', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/orgs/*/inventory/locations', async (route) => {
    await route.fulfill({ json: locations });
  });
  await page.route('**/api/v1/orgs/*/inventory/locations/full', async (route) => {
    const body = route.request().postDataJSON() as { name: string } | null;
    const row = { locationId: 'l-9', name: body?.name ?? 'Shelf', code: null, branchId: null, isActive: true };
    locations.push(row);
    await route.fulfill({ json: row, status: 201 });
  });
  await page.route('**/api/v1/orgs/*/inventory/transfers', (route) => route.fulfill({
    json: { out: { movementId: 'm-out', lot: 'LOT-1' }, in: { movementId: 'm-in', lot: 'LOT-1' } }, status: 201,
  }));
  await page.route('**/api/v1/orgs/*/purchase-requests', (route) => route.fulfill({
    json: { requestId: 'pr-1' }, status: 201,
  }));
}

test.describe('batch88 enterprise center (mocked API)', () => {
  test('overview shows branch workload and currency-separated finance', async ({ page, request }) => {
    const org = await seedOrg(request, 'b88o');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockEnterprise(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/enterprise`);
    await expect(page.getByRole('tab', { name: 'Overview' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('HQ Main').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('USD').first()).toBeVisible();
    await expect(page.getByText('Grouped by branch and currency; never converted.').first()).toBeVisible();
  });

  test('branches deactivate/reactivate and workcells link equipment', async ({ page, request }) => {
    const org = await seedOrg(request, 'b88b');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockEnterprise(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/enterprise`);
    await page.getByRole('tab', { name: 'Branches' }).click();
    await expect(page.getByText('HQ Main').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Deactivate' }).click();
    await expect(page.getByRole('button', { name: 'Reactivate' }).first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Workcells' }).click();
    await expect(page.getByText('Milling Cell').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Milling Cell').first().click();
    await page.getByPlaceholder('Equipment id…').fill('e-1');
    const resp = page.waitForResponse((r) => r.url().includes('/enterprise/workcells/') && r.request().method() === 'POST');
    await page.getByRole('button', { name: 'Link equipment' }).click();
    await resp;
  });

  test('inventory locations and lot-preserving transfer', async ({ page, request }) => {
    const org = await seedOrg(request, 'b88i');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockEnterprise(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/enterprise`);
    await page.getByRole('tab', { name: 'Inventory' }).click();
    await expect(page.getByText('Shelf A').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('lot preserved', { exact: false }).first()).toBeVisible();
  });
});
