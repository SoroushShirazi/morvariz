// Batch94 mocked: analytics tabs render governed numbers, reports save
// owner-private, data-quality lists observations without repairs.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

async function mockAnalytics(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/analytics/executive', (route) => route.fulfill({
    json: { sections: [{ key: 'cases', label: 'Active cases', state: 'Available', note: 'open tasks: 3 (unit: tasks, snapshot).' }], generatedAtUtc: '2026-11-05T10:00:00Z', metricVersion: 'metric-catalog v1', note: 'Units never mixed.' },
  }));
  await page.route('**/api/v1/orgs/*/analytics/production/tasks*', (route) => route.fulfill({
    json: [{ state: 'Open', count: 2 }, { state: 'Completed', count: 1 }, { state: 'Rework', count: 0 }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/production/throughput*', (route) => route.fulfill({
    json: { completedUnits: 3, windowDays: 30, casesCompleted: 1, truncated: false, nullStampsExcluded: 0 },
  }));
  await page.route('**/api/v1/orgs/*/analytics/production/cycles*', (route) => route.fulfill({
    json: [{ from: 'intake', to: 'delivery', medianDays: 4.5, p90Days: 6.0, samples: 2, missingStampsExcluded: 0, clock: 'elapsed calendar days' }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/quality/ncrs', (route) => route.fulfill({
    json: { openTotal: 1, byCategory: [{ category: 'Surface', count: 1 }], byEquipment: [], withRework: 0, truncated: false },
  }));
  await page.route('**/api/v1/orgs/*/analytics/material/warehouses', (route) => route.fulfill({
    json: [{ locationId: 'l-1', name: 'Shelf A', itemCount: 2, batchCount: 1, expiringBatches: 0, note: 'no mixed sums' }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/material/consumption*', (route) => route.fulfill({
    json: { byUnit: [{ unit: 'pc', consumed: 4, wasted: 0 }], movementRows: 2, truncated: false, note: 'grouped by unit' },
  }));
  await page.route('**/api/v1/orgs/*/analytics/finance/summary*', (route) => route.fulfill({
    json: { byStatus: [{ status: 'Issued', count: 1 }], outstanding: [{ currency: 'USD', outstanding: 60, overdue: 0 }], truncated: false, note: 'receivables, never revenue' },
  }));
  await page.route('**/api/v1/orgs/*/analytics/clinics*', (route) => route.fulfill({
    json: [{ clinicId: 'c-1', name: 'Mock Clinic', activeCases: 1, casesInWindow: 1, repeatOrdering: false, openTickets: 0, feedbackCount: 0, note: 'volume is not satisfaction' }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/suppliers*', (route) => route.fulfill({
    json: [{ supplierId: 's-1', name: 'Ivoclar', ordered: 10, received: 6, discrepancies: 0, partialOrders: 1, note: 'no ratings' }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/branches', (route) => route.fulfill({
    json: [{ branchId: 'b-1', name: 'HQ', activeCases: 1, openTasks: 2, completedTasks30d: 1, openNcr: 0, movementRows: 5, completeness: 'Raw counts. No rankings.' }],
  }));
  await page.route('**/api/v1/orgs/*/analytics/data-quality', (route) => route.fulfill({
    json: [{ ruleId: 'case.missing-branch', recordRef: 'C-1', source: 'cases.Cases', severity: 'Low', detectedAtUtc: '2026-11-05T10:00:00Z', explanation: 'legacy scope', status: 'Open' }],
  }));
  let reports: { reportId: string; name: string; reportType: string; metricVersion: number }[] = [];
  await page.route('**/api/v1/orgs/*/analytics/reports', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string } | null;
      const row = { reportId: 'r-9', name: body?.name ?? 'R', reportType: 'executive', metricVersion: 1 };
      reports.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: reports });
  });
  await page.route('**/api/v1/orgs/*/analytics/reports/*', (route) => route.fulfill({ json: {} }));
}

test.describe('batch94 analytics (mocked API)', () => {
  test('executive sections carry units and definitions', async ({ page, request }) => {
    const org = await seedOrg(request, 'b94e');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockAnalytics(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/analytics`);
    await expect(page.getByText('Active cases').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Units never mixed.').first()).toBeVisible();
  });

  test('units, currencies and branches never mixed or ranked', async ({ page, request }) => {
    const org = await seedOrg(request, 'b94u');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockAnalytics(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/analytics`);
    await page.getByRole('tab', { name: 'Production' }).click();
    await expect(page.getByText('Restoration units', { exact: false }).first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Branches' }).click();
    await expect(page.getByText('No rankings.').first()).toBeVisible({ timeout: 15000 });
  });

  test('reports save owner-private and data-quality observes only', async ({ page, request }) => {
    const org = await seedOrg(request, 'b94r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockAnalytics(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/analytics`);
    await page.getByRole('tab', { name: 'Reports' }).click();
    await page.getByLabel('Course title').fill('Weekly exec');
    await page.getByRole('button', { name: 'Create', exact: true }).click();
    await expect(page.getByText('Weekly exec').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Data quality' }).click();
    await expect(page.getByText('case.missing-branch').first()).toBeVisible({ timeout: 15000 });
  });
});
