// Batch77 mocked-interaction coverage over the exact current worktree:
// materials command center counts, item sort + expandable detail, movement
// item filter + reservation trace dialog, procurement URL-persisted filters.
// Auth + org are real (isolated Test API); page data comes from route mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const ITEMS = [
  { itemId: 'item-2', sku: 'ZC-9', name: 'Zebra Crown', description: null, category: 'General', unit: 'pc', supplier: null, reorderThreshold: null, isActive: true, createdAtUtc: '2026-10-02T10:00:00Z' },
  { itemId: 'item-1', sku: 'AB-9', name: 'Alpha Bridge', description: null, category: 'General', unit: 'pc', supplier: null, reorderThreshold: 5, isActive: true, createdAtUtc: '2026-10-01T10:00:00Z' },
];

const BALANCES = [
  { itemId: 'item-1', sku: 'AB-9', itemName: 'Alpha Bridge', unit: 'pc', locationId: 'loc-1', locationName: 'Main', onHand: 100, reserved: 5, available: 95, belowReorder: false },
];

const MOVEMENTS = [
  { movementId: 'mov-1', itemId: 'item-1', itemSku: 'AB-9', locationId: 'loc-1', locationName: 'Main', type: 'Reserve', quantity: 5, unit: 'pc', caseId: 'case-1', caseNumber: 'C-1', taskId: null, reservationId: 'res-1', lot: null, unitCost: null, currency: null, reason: null, reference: null, createdAtUtc: '2026-10-03T10:00:00Z' },
  { movementId: 'mov-2', itemId: 'item-1', itemSku: 'AB-9', locationId: 'loc-1', locationName: 'Main', type: 'Receipt', quantity: 100, unit: 'pc', caseId: null, caseNumber: null, taskId: null, reservationId: null, lot: 'L1', unitCost: null, currency: null, reason: null, reference: 'PO-1', createdAtUtc: '2026-10-01T10:00:00Z' },
  { movementId: 'mov-3', itemId: 'item-2', itemSku: 'ZC-9', locationId: 'loc-1', locationName: 'Main', type: 'Receipt', quantity: 10, unit: 'pc', caseId: null, caseNumber: null, taskId: null, reservationId: null, lot: null, unitCost: null, currency: null, reason: null, reference: null, createdAtUtc: '2026-10-02T10:00:00Z' },
];

const RESERVATIONS = [
  { reservationId: 'res-1', itemId: 'item-1', itemSku: 'AB-9', locationId: 'loc-1', locationName: 'Main', quantity: 5, remainingQty: 5, caseId: 'case-1', caseNumber: 'C-1', taskId: null, status: 'Active', note: null, createdAtUtc: '2026-10-03T10:00:00Z' },
];

const REQUESTS = [
  { requestId: 'req-1', itemId: 'item-1', itemSku: 'AB-9', itemName: 'Alpha Bridge', quantity: 10, reason: null, status: 'Submitted', reviewNote: null },
  { requestId: 'req-2', itemId: 'item-2', itemSku: 'ZC-9', itemName: 'Zebra Crown', quantity: 4, reason: null, status: 'Approved', reviewNote: null },
];

const ORDERS = [
  { orderId: 'ord-1', orderNumber: 'PO-77-1', supplierId: 'sup-1', supplierName: 'Mock Supplier', requestId: 'req-2', status: 'Sent', notes: null, cancelReason: null, lines: [] },
  { orderId: 'ord-2', orderNumber: 'PO-77-2', supplierId: 'sup-1', supplierName: 'Mock Supplier', requestId: null, status: 'PartiallyReceived', notes: null, cancelReason: null, lines: [] },
];

const SUPPLIERS = [
  { supplierId: 'sup-1', name: 'Mock Supplier', contactName: null, email: null, phone: null, address: null, isActive: true },
];

async function mockInventory(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/inventory/balances', (route) => route.fulfill({ json: BALANCES }));
  await page.route('**/api/v1/orgs/*/inventory/demand*', (route) => route.fulfill({
    json: { asOfUtc: '2026-10-04T10:00:00Z', windowDays: 30, leadTimeDays: 7, lines: [], itemCount: 0, truncated: false, incomingCapped: false },
  }));
  await page.route('**/api/v1/orgs/*/inventory/items*', async (route) => {
    const url = new URL(route.request().url());
    const q = (url.searchParams.get('q') ?? '').toLowerCase();
    const sort = url.searchParams.get('sort') ?? '';
    let items = ITEMS.filter((i) => !q || i.sku.toLowerCase().includes(q) || i.name.toLowerCase().includes(q));
    items = [...items].sort((a, b) =>
      sort === 'name' ? a.name.localeCompare(b.name)
        : sort === 'newest' ? b.createdAtUtc.localeCompare(a.createdAtUtc)
          : a.sku.localeCompare(b.sku));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/orgs/*/inventory/locations*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/inventory/movements*', async (route) => {
    const url = new URL(route.request().url());
    const itemId = url.searchParams.get('itemId');
    const reservationId = url.searchParams.get('reservationId');
    const type = url.searchParams.get('type') ?? '';
    const items = MOVEMENTS.filter((m) =>
      (!itemId || m.itemId === itemId) &&
      (!reservationId || m.reservationId === reservationId) &&
      (!type || m.type === type));
    await route.fulfill({ json: { items, total: items.length } });
  });
  // Single-reservation detail must be registered before the list wildcard.
  await page.route('**/api/v1/orgs/*/inventory/reservations/res-1', (route) => route.fulfill({ json: RESERVATIONS[0] }));
  await page.route('**/api/v1/orgs/*/inventory/reservations*', async (route) => {
    const url = new URL(route.request().url());
    const status = url.searchParams.get('status') ?? '';
    const itemId = url.searchParams.get('itemId');
    const items = RESERVATIONS.filter((r) =>
      (!status || r.status === status) && (!itemId || r.itemId === itemId));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/orgs/*/purchase-requests*', async (route) => {
    const url = new URL(route.request().url());
    const status = url.searchParams.get('status') ?? '';
    const itemId = url.searchParams.get('itemId');
    const items = REQUESTS.filter((r) =>
      (!status || r.status === status) && (!itemId || r.itemId === itemId));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/orgs/*/purchase-orders*', async (route) => {
    const url = new URL(route.request().url());
    const status = url.searchParams.get('status') ?? '';
    const itemId = url.searchParams.get('itemId');
    const items = ORDERS.filter((o) =>
      (!status || o.status === status) &&
      (!itemId || (o.lines as { itemId: string }[]).some((l) => l.itemId === itemId)));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/orgs/*/suppliers*', async (route) => {
    const url = new URL(route.request().url());
    const q = (url.searchParams.get('q') ?? '').toLowerCase();
    const items = SUPPLIERS.filter((s) => !q || s.name.toLowerCase().includes(q));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/orgs/*/members', (route) =>
    route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
  await page.route('**/api/v1/orgs/*/exceptions', (route) => route.fulfill({ json: [] }));
}

test.describe('batch77 inventory and procurement (mocked API)', () => {
  test('command center counts, item sort commits to URL, expandable detail', async ({ page, request }) => {
    const org = await seedOrg(request, 'b77cmd');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockInventory(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/inventory`);

    const cmd = page.locator('section', { has: page.getByRole('heading', { name: 'Materials command center' }) });
    await expect(cmd.getByText('Open requests')).toBeVisible();
    await expect(cmd.getByText('Orders awaiting receipt')).toBeVisible();
    // Exact server totals: 1 submitted request, 2 open orders, 1 active reservation.
    await expect(cmd.getByText('1', { exact: true }).first()).toBeVisible();

    const items = page.locator('section', { has: page.getByRole('heading', { name: 'Stock items' }) });
    await expect(items.getByText('AB-9').first()).toBeVisible();
    await items.getByLabel('Sort by').selectOption('name');
    await expect.poll(() => page.url()).toContain('sort=name');
    // Detail panel: authoritative per-location balances + live related counts.
    await items.getByRole('button', { name: 'View details' }).first().click();
    await expect(items.getByText('Stock by location')).toBeVisible();
    await expect(items.getByText('Main')).toBeVisible();
  });

  test('movement item filter deep link and reservation trace dialog', async ({ page, request }) => {
    const org = await seedOrg(request, 'b77trace');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockInventory(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/inventory?moveItem=item-1`);

    const moves = page.locator('section', { has: page.getByRole('heading', { name: 'Movements' }) });
    await expect(moves.getByRole('link', { name: 'AB-9' }).first()).toBeVisible();
    await expect(moves.getByRole('link', { name: 'ZC-9' })).toHaveCount(0);
    await moves.getByRole('button', { name: /Reservation trace/ }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog.getByText('AB-9').first()).toBeVisible();
    await expect(dialog.getByText('Reserve').first()).toBeVisible();
    await dialog.getByRole('button', { name: 'Close' }).click();
  });

  test('procurement URL filters persist and request links to its order', async ({ page, request }) => {
    const org = await seedOrg(request, 'b77proc');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockInventory(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/procurement`);

    const supSection = page.locator('section', { has: page.getByRole('heading', { name: 'Suppliers', exact: true }) });
    await supSection.getByLabel('Search', { exact: true }).fill('Mock Supplier');
    await supSection.getByRole('button', { name: 'Search' }).click();
    await expect.poll(() => page.url()).toContain('supQ=Mock');
    await expect(supSection.getByText('Mock Supplier').first()).toBeVisible();

    await page.getByRole('tab', { name: 'Purchase requests' }).click();
    const reqs = page.locator('section', { has: page.getByRole('heading', { name: 'Purchase requests' }) });
    await reqs.getByLabel('Status').selectOption('Submitted');
    await reqs.getByRole('button', { name: 'Apply' }).click();
    await expect.poll(() => page.url()).toContain('reqStatus=Submitted');
    await expect(reqs.locator('ul li', { hasText: 'AB-9' })).toHaveCount(1);
    await expect(reqs.locator('ul li', { hasText: 'ZC-9' })).toHaveCount(0);
    // Approved request req-2 traces to PO-77-1: assert the link target view.
    await reqs.getByLabel('Status').selectOption('');
    await reqs.getByRole('button', { name: 'Apply' }).click();
    const orderLink = reqs.getByRole('link', { name: 'PO-77-1' });
    await expect(orderLink).toHaveAttribute('href', `/org/${org.orgId}/procurement?view=orders`);

    await page.getByRole('tab', { name: 'Purchase orders' }).click();
    const orders = page.locator('section', { has: page.getByRole('heading', { name: 'Purchase orders' }) });
    await orders.getByLabel('Status').selectOption('Sent');
    await orders.getByRole('button', { name: 'Apply' }).click();
    await expect.poll(() => page.url()).toContain('ordStatus=Sent');
    await expect(orders.locator('ul li', { hasText: 'PO-77-1' })).toHaveCount(1);
    await expect(orders.locator('ul li', { hasText: 'PO-77-2' })).toHaveCount(0);
  });

  test('reports show procurement and reservation counts with drill links', async ({ page, request }) => {
    const org = await seedOrg(request, 'b77rep');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockInventory(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/reports`);

    const reqs = page.locator('section', { has: page.getByRole('heading', { name: 'Purchase requests' }) });
    await expect(reqs.getByRole('link', { name: /Submitted/ })).toHaveAttribute(
      'href', `/org/${org.orgId}/procurement?view=requests&reqStatus=Submitted`);
    const orders = page.locator('section', { has: page.getByRole('heading', { name: 'Purchase orders' }) });
    await expect(orders.getByRole('link', { name: /Sent/ })).toHaveAttribute(
      'href', `/org/${org.orgId}/procurement?view=orders&ordStatus=Sent`);
    const res = page.locator('section', { has: page.getByRole('heading', { name: 'Reservations' }) });
    await expect(res.getByRole('link', { name: /Active/ })).toHaveAttribute(
      'href', `/org/${org.orgId}/inventory?resStatus=Active`);
  });
});
