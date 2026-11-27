// Batch76 D2: viewport screenshot evidence (mocked API, synthetic data only).
// Screens are captured at emulated viewports into docs/product/batch-76/evidence/.
// They document layout state; functional assertions live in the interaction specs.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

test.use({ viewport: { width: 390, height: 844 } });

const ROSTER = [{ membershipId: 'm-1', userName: 'Tech', status: 'Active', roles: ['Member'] }];

test.describe('viewport screenshot evidence (mocked API)', () => {
  test('capture mobile evidence set', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76shots');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await page.route('**/api/v1/orgs/*/equipment*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/maintenance*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/cases*', (route) => route.fulfill({
      json: { items: [{ caseId: 'c-1', caseNumber: 'C-9001', status: 'Accepted', clinicName: 'Mock Clinic', patientRef: 'PAT-1', priority: 'Normal', dueDate: null, assignedMembershipId: null, lineCount: 2 }], total: 1 },
    }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/catalog/items*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await loginUI(page, org.email, org.password);

    await page.goto(`/org/${org.orgId}/equipment`);
    await expect(page.getByText('No equipment registered yet.').first()).toBeVisible();
    await page.screenshot({ path: '../docs/product/batch-76/evidence/m-equipment.png' });

    await page.goto(`/org/${org.orgId}/cases`);
    await expect(page.getByText('C-9001').first()).toBeVisible();
    await page.screenshot({ path: '../docs/product/batch-76/evidence/m-cases.png' });

    const more = page.getByRole('button', { name: 'More' });
    if (await more.isVisible()) {
      await more.click();
      await expect(page.getByRole('dialog')).toBeVisible();
      await page.screenshot({ path: '../docs/product/batch-76/evidence/m-nav-drawer.png' });
      await page.keyboard.press('Escape');
    }

    await page.goto(`/org/${org.orgId}/studio`);
    await expect(page.getByTestId('studio-empty')).toBeVisible({ timeout: 30000 });
    await page.screenshot({ path: '../docs/product/batch-76/evidence/m-studio-empty.png' });
  });
});
