// Batch92 mocked: governance records — evidence, risks, changes, incidents.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

async function mockGovernance(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/governance/evidence', (route) => route.fulfill({
    json: [
      { key: 'documents', label: 'Controlled documents (Released)', openCount: 1, totalCount: 3, state: 'RequiresReview' },
      { key: 'risks', label: 'Open risk records', openCount: 1, totalCount: 1, state: 'RequiresReview' },
    ],
  }));
  await page.route('**/api/v1/orgs/*/governance/scope', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: {}, status: 200 });
      return;
    }
    await route.fulfill({ json: { orgId: 'o-1', operatingJurisdictions: '', legalManufacturerStatus: 'Unassessed' } });
  });
  await page.route('**/api/v1/orgs/*/governance/risks', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { riskId: 'r-9', identifier: 'R-1', title: 'Mill failure', status: 'Open' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ riskId: 'r-1', identifier: 'R-1', title: 'Mill failure', status: 'Open' }] });
  });
  await page.route('**/api/v1/orgs/*/governance/changes', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { changeId: 'c-9', identifier: 'C-1', status: 'Draft' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/v1/orgs/*/governance/incidents', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { incidentId: 'i-9', reference: 'INC-1', status: 'Observation' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [] });
  });
  await page.route('**/api/v1/orgs/*/governance/privacy', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/governance/reviews', (route) => route.fulfill({ json: [] }));
}

test.describe('batch92 governance records (mocked API)', () => {
  test('evidence dashboard labels states without scores', async ({ page, request }) => {
    const org = await seedOrg(request, 'b92e');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockGovernance(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/records`);
    await expect(page.getByText('Controlled documents (Released)').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('RequiresReview').first()).toBeVisible();
  });

  test('risks record without invented scores and changes warn on verification', async ({ page, request }) => {
    const org = await seedOrg(request, 'b92r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockGovernance(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/records`);
    await page.getByRole('tab', { name: 'Risks' }).click();
    await expect(page.getByText('R-1').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Changes' }).click();
    await expect(page.getByText('never implies verified impact').first()).toBeVisible({ timeout: 15000 });
  });
});
