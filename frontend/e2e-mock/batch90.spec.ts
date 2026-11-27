// Batch90 mocked: supplier detail governance, availability and risk.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

async function mockSupply(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/suppliers*', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { supplierId: 's-9' }, status: 201 });
      return;
    }
    await route.fulfill({
      json: {
        items: [{ supplierId: 's-1', name: 'Ivoclar', contactName: null, email: null, phone: null, address: null, isActive: true, code: 'IVO-1', category: 'Distributor', approvalStatus: 'Approved' }],
        total: 1,
      },
    });
  });
  await page.route('**/api/v1/suppliers/s-1/intel', (route) => route.fulfill({
    json: { supplierId: 's-1', supplierName: 'Ivoclar', asOfUtc: '2026-11-05T10:00:00Z', orders: { total: 2, draft: 0, sent: 1, partiallyReceived: 1, received: 0, closed: 0, cancelled: 0 }, quantityOrdered: 10, quantityReceived: 6, spend: [], receiptCount: 1, discrepancyCount: 1, recentOrders: [], warnings: [], truncated: false },
  }));
  await page.route('**/api/v1/suppliers/s-1/identity', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/suppliers/s-1/approval', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/suppliers/s-1/products', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ json: { supplierProductId: 'sp-9', supplierCode: 'IV-1' }, status: 201 });
      return;
    }
    await route.fulfill({ json: [{ supplierProductId: 'sp-1', supplierCode: 'IV-1', itemSku: 'ZR-1', isActive: true }] });
  });
  await page.route('**/api/v1/suppliers/s-1/performance', (route) => route.fulfill({
    json: [{ key: 'volume.ordered', label: 'Quantity ordered', value: '10', unit: 'units', basis: 'sum of PO line QuantityOrdered' }],
  }));
  await page.route('**/api/v1/suppliers/s-1/reconciliation', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/material-availability*', (route) => route.fulfill({
    json: [{ itemId: 'i-1', sku: 'ZR-1', onHand: 4, reserved: 1, availableNet: 3, openRequestQty: 0, outstandingOrderQty: 4, batchCount: 1, expiringBatches: 0, note: 'On-hand ledger sum.' }],
  }));
  await page.route('**/api/v1/orgs/*/supply-risk*', (route) => route.fulfill({
    json: [{ key: 'delivery-discrepancies', label: 'Recorded delivery discrepancies', basis: 'rows in procurement.ReceivingDiscrepancies', count: 1 }],
  }));
  await page.route('**/api/v1/orgs/*/receiving/receive-and-match', (route) => route.fulfill({ json: null }));
  await page.route('**/api/v1/orgs/*/purchase-requests*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/orgs/*/purchase-orders*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
}

test.describe('batch90 supply chain (mocked API)', () => {
  test('supplier governance, products and documented performance', async ({ page, request }) => {
    const org = await seedOrg(request, 'b90s');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockSupply(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/procurement`);
    await expect(page.getByText('Ivoclar').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Ivoclar').first().click();
    await expect(page.getByText('Approval status').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('IV-1').first()).toBeVisible();
    await expect(page.getByText('Quantity ordered').first()).toBeVisible();
  });

  test('availability distinguishes net stock and risk is sourced', async ({ page, request }) => {
    const org = await seedOrg(request, 'b90a');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockSupply(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/procurement?view=supply`);
    await expect(page.getByText('Material availability').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('ZR-1').first()).toBeVisible();
    await expect(page.getByText('Recorded delivery discrepancies').first()).toBeVisible();
    await expect(page.getByText('A supplier confirmation is not a receipt').first()).toBeVisible();
  });
});
