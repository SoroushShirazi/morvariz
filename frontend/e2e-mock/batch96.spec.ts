// Batch96 mocked: subscription surface — tenant, plans, entitlements, usage, exports.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

async function mockSaas(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/saas/tenant', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { orgId: 'o-1', displayName: 'Mock Lab', lifecycleState: 'Active', serviceStatus: 'Active', configRevision: 2, orgStatus: 'Active' } });
      return;
    }
    await route.fulfill({ json: { orgId: 'o-1', displayName: 'Mock Lab', lifecycleState: 'Active', serviceStatus: 'Active', configRevision: 1, orgStatus: 'Active' } });
  });
  await page.route('**/api/v1/orgs/*/saas/tenant/provision', (route) => route.fulfill({
    json: { orgId: 'o-1', displayName: 'Mock Lab', lifecycleState: 'Active', serviceStatus: 'Active', configRevision: 1, orgStatus: 'Active' },
  }));
  await page.route('**/api/v1/orgs/*/saas/subscription/current', (route) => route.fulfill({
    json: { subscriptionId: 's-1', planCode: 'growth', status: 'Active', revision: 2, startedAtUtc: new Date().toISOString() },
  }));
  await page.route('**/api/v1/orgs/*/saas/subscriptions', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { subscriptionId: 's-9', planCode: 'growth', status: 'Active', revision: 3, startedAtUtc: new Date().toISOString() }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ subscriptionId: 's-1', planCode: 'starter', status: 'Draft', revision: 1, startedAtUtc: new Date().toISOString() }] });
  });
  await page.route('**/api/v1/orgs/*/saas/plans', (route) => route.fulfill({
    json: [{ code: 'starter', displayName: 'Starter', description: 'd', features: ['studio', 'api.access'] }],
  }));
  await page.route('**/api/v1/orgs/*/saas/entitlements', (route) => route.fulfill({
    json: [{ featureKey: 'api.access', allowed: true, source: 'plan', reason: 'Included' }],
  }));
  await page.route('**/api/v1/orgs/*/saas/usage', (route) => route.fulfill({
    json: [{ meterKey: 'members.active', displayName: 'Active members', unit: 'members', value: 3, window: 'current snapshot', source: 's', countingRule: 'c' }],
  }));
  await page.route('**/api/v1/orgs/*/saas/exports', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { exportId: 'e-9', scope: 'cases', format: 'json', status: 'Requested', createdAtUtc: new Date().toISOString() }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ exportId: 'e-1', scope: 'cases', format: 'json', status: 'Ready', createdAtUtc: new Date().toISOString() }] });
  });
}

test.describe('batch96 subscription surface (mocked API)', () => {
  test('subscription shows plan, entitlements and usage', async ({ page, request }) => {
    const org = await seedOrg(request, 'b96m');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockSaas(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/subscription`);
    await expect(page.getByText('growth').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Entitlements' }).click();
    await expect(page.getByText('api.access').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Usage' }).click();
    await expect(page.getByText('Active members').first()).toBeVisible({ timeout: 15000 });
  });

  test('exports list shows scoped manifests', async ({ page, request }) => {
    const org = await seedOrg(request, 'b96e');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockSaas(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/subscription`);
    await page.getByRole('tab', { name: 'Exports' }).click();
    await expect(page.getByText('cases.json').first()).toBeVisible({ timeout: 15000 });
  });
});
