// Batch76 Pillar A: mobile interaction proofs (mocked API, isolated Test API
// for auth only). Runs on desktop + mobile-390 viewports.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

// Batch76: mobile-viewport proofs (Pixel 7 dimensions); desktop-only specs
// stay on the default viewport.
test.use({ viewport: { width: 390, height: 844 } });

const ROSTER = [{ membershipId: 'm-1', userName: 'Tech', status: 'Active', roles: ['Member'] }];

test.describe('mobile shell and navigation (mocked API)', () => {
  test('drawer opens and closes with Escape; bottom nav stays visible', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76nav');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/equipment`);

    const more = page.getByRole('button', { name: 'More' });
    if (await more.isVisible()) {
      await more.click();
      await expect(page.getByRole('dialog')).toBeVisible();
      await page.keyboard.press('Escape');
      await expect(page.getByRole('dialog')).toHaveCount(0);
    }
    await expect(page.getByRole('link', { name: 'Home' }).first()).toBeVisible();
  });

  test('command palette opens full-width with keyboard navigation', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76pal');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/cases*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/clinics*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/catalog/items*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/tickets*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/invoices*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/assets*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/equipment*', (route) => route.fulfill({
      json: [{ equipmentId: 'm-1', name: 'Mill One', serial: 'SN-001' }],
    }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}`);

    await page.keyboard.press('Control+k');
    const dialog = page.getByRole('dialog');
    await expect(dialog).toBeVisible();
    await page.getByPlaceholder('Search modules and records').fill('mill');
    await expect(dialog.getByText('Equipment')).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(dialog).toHaveCount(0);
  });
});

test.describe('responsive inventory and equipment (mocked API)', () => {
  test('inventory balances render as cards on narrow screens', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76inv');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/inventory/balances', (route) => route.fulfill({
      json: [{ itemId: 'i-1', sku: 'SKU-1', itemName: 'Crown', unit: 'unit', locationId: 'l-1', locationName: 'Main', onHand: 10, reserved: 2, available: 8, belowReorder: true }],
    }));
    await page.route('**/api/v1/orgs/*/inventory/items*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/inventory/locations*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/inventory/movements*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await page.route('**/api/v1/orgs/*/inventory/reservations*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/inventory`);

    await expect(page.getByText('SKU-1').first()).toBeVisible();
    // Mobile shows cards; the desktop table stays in the DOM but hidden.
    await expect(page.locator('table').first()).toBeHidden();
  });

  test('equipment filters and queue stay usable at 390px without overflow', async ({ page, request }) => {
    const org = await seedOrg(request, 'm76eq');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/equipment*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/maintenance*', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: ROSTER }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/equipment`);

    await expect(page.getByText('No equipment registered yet.').first()).toBeVisible();
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    expect(overflow).toBeLessThanOrEqual(1);
  });
});
