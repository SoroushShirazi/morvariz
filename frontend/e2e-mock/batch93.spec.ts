// Batch93 mocked: developer portal — partner lifecycle and deliveries.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

let partners: { partnerId: string; name: string; applicationName: string; status: string; isTest: boolean; approvedScopes: string[] }[] = [];

async function mockPartners(page: import('@playwright/test').Page) {
  partners = [{ partnerId: 'p-1', name: 'Acme', applicationName: 'Acme App', status: 'Approved', isTest: true, approvedScopes: ['partner.cases.read'] }];
  await page.route('**/api/v1/orgs/*/partners', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { name: string; applicationName: string } | null;
      const row = { partnerId: 'p-9', name: body?.name ?? 'New', applicationName: body?.applicationName ?? 'App', status: 'PendingReview', isTest: true, approvedScopes: [] as string[] };
      partners.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: partners });
  });
  await page.route('**/api/v1/orgs/*/partners/*/decision', async (route) => {
    const id = route.request().url().split('/partners/')[1].split('/')[0];
    const row = partners.find((p) => p.partnerId === id);
    if (row) { row.status = 'Approved'; row.approvedScopes = ['partner.cases.read']; }
    await route.fulfill({ json: row ?? {} });
  });
  await page.route('**/api/v1/orgs/*/partners/*/credentials', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { credential: { credentialId: 'c-1', keyPrefix: 'dlp_abc', label: 'k', revokedAtUtc: null }, apiKey: 'dlp_SECRET-SHOWN-ONCE' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ credentialId: 'c-1', keyPrefix: 'dlp_abc', label: 'k', revokedAtUtc: null }] });
  });
  await page.route('**/api/v1/orgs/*/partners/*/subscriptions', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { subscriptionId: 's-9' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ subscriptionId: 's-1', eventType: 'case.status.changed', callbackUrl: 'https://hooks.example.com/a', isActive: true }] });
  });
  await page.route('**/api/v1/orgs/*/partners/subscriptions/*/deliveries', (route) => route.fulfill({
    json: [{ deliveryId: 'd-1', eventId: 'case:1:Submitted', eventType: 'prescription.submitted', status: 'DeliveredSimulated', attemptCount: 1, lastError: null }],
  }));
  await page.route('**/api/v1/orgs/*/partners/deliveries/process', (route) => route.fulfill({ json: { processed: 1 } }));
}

test.describe('batch93 developer portal (mocked API)', () => {
  test('partner registers, approves and issues a show-once key', async ({ page, request }) => {
    const org = await seedOrg(request, 'b93p');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockPartners(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/partners`);
    await expect(page.getByText('Acme').first()).toBeVisible({ timeout: 15000 });
    const row = page.locator('li', { hasText: 'Acme' }).first();
    await row.click();
    await row.getByRole('button', { name: 'Approve' }).click();
    await page.getByLabel('Label').fill('ci-key');
    await page.getByRole('button', { name: 'Issue key' }).click();
    await expect(page.getByText('dlp_SECRET-SHOWN-ONCE').first()).toBeVisible({ timeout: 15000 });
  });

  test('deliveries show stable identity and contracts list v1 routes', async ({ page, request }) => {
    const org = await seedOrg(request, 'b93d');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockPartners(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/partners`);
    await page.getByRole('tab', { name: 'Deliveries' }).click();
    await page.getByLabel('Subscription id').fill('s-1');
    await page.getByRole('button', { name: 'Process queue' }).click();
    await expect(page.getByText('case:1:Submitted').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Contracts' }).click();
    await expect(page.getByText('/api/v1/partner/v1/cases?clinicId=…').first()).toBeVisible({ timeout: 15000 });
  });
});
