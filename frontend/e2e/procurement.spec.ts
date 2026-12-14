// G27 procurement journey through the real UI + API (Test DB): supplier →
// request → approve → order from request → send → inventory receipt →
// match (no double count) → received → close; damage note; cross-org blind.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg, reloadWithSession } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('Journey P: request, approve, order, receipt, match, close', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `poe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Stock item + location via the real inventory API.
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku: `PO${String(Date.now()).slice(-6)}`, name: 'PO Powder', description: null, category: 'Ceramic', unit: 'g', supplier: null, reorderThreshold: null },
    })
  ).json()) as { itemId: string };
  const loc = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth, data: { name: `PO Shelf ${Date.now()}` },
    })
  ).json()) as { locationId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/procurement`);

  // Suppliers tab: create.
  const supplierName = `Acme Dental ${Date.now()}`;
  await page.getByLabel(/Supplier name|نام تأمین/).fill(supplierName);
  await page.getByLabel(/Contact name|نام رابط/).fill('Sales');
  await page.getByRole('button', { name: /^Create|ایجاد/ }).click();
  await expect(page.getByText(supplierName)).toBeVisible({ timeout: 15000 });

  // Requests tab: create → submit → approve.
  await page.getByRole('tab', { name: /Purchase requests|درخواست/ }).click();
  await page.getByLabel(/Catalog item|قلم کاتالوگ/).selectOption({ index: 1 });
  // QuantityEditor names its steppers "Qty -1/+1": anchor the input exactly.
  await page.getByLabel(/^(Qty|تعداد)$/).fill('100');
  await page.getByRole('button', { name: /^Create|ایجاد/ }).click();
  await expect(page.locator('tr', { hasText: 'Draft' }).first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: /Submit request|ثبت درخواست/ }).click();
  await expect(page.locator('tr', { hasText: 'Submitted' }).first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: /Approve|تأیید/ }).click();
  const approve = page.getByRole('dialog');
  await expect(approve).toBeVisible({ timeout: 15000 });
  await approve.getByRole('button', { name: /Approve|تأیید/ }).click();
  await expect(page.locator('tr', { hasText: 'Approved' }).first()).toBeVisible({ timeout: 15000 });

  // Orders tab: order from the approved request, send it.
  await page.getByRole('tab', { name: /Purchase orders|سفارش/ }).click();
  await page.getByLabel(/Suppliers|تأمین/).selectOption({ label: supplierName });
  await page.getByLabel(/From request|از محل/).selectOption({ index: 1 });
  await page.getByRole('button', { name: /^Create|ایجاد/ }).click();
  await expect(page.getByText(/PO-20/).first()).toBeVisible({ timeout: 15000 });
  await page.getByText(/PO-20/).first().click();
  await page.getByRole('button', { name: /Send order|ارسال سفارش/ }).click();
  await expect(page.locator('tr', { hasText: 'Sent' }).first()).toBeVisible({ timeout: 15000 });

  // Physical receipt through the inventory API posts stock exactly once.
  const before = (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/balances?itemId=${item.itemId}&locationId=${loc.locationId}`, { headers: auth })
  ).json()) as { available: number }[];
  const beforeQty = before.length === 0 ? 0 : before[0].available;
  const receipt = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
      headers: auth,
      data: { itemId: item.itemId, locationId: loc.locationId, quantity: 100, unit: 'g', lot: null, unitCost: null, currency: null, reference: 'PO-UI', opKey: `po-ui-${Date.now()}` },
    })
  ).json()) as { movementId: string };

  // Match the posted receipt to the open line with a damage note.
  await page.getByRole('button', { name: /Match receipt|تطبیق رسید/ }).click();
  const match = page.getByRole('dialog');
  await expect(match).toBeVisible({ timeout: 15000 });
  await match.getByLabel(/Match receipt|تطبیق رسید/).selectOption({ index: 1 });
  await match.getByLabel(/Damage|مغایرت/).fill('Box dented, contents fine');
  await match.getByRole('button', { name: /Match receipt|تطبیق رسید/ }).click();
  await expect(page.locator('tr', { hasText: 'Received' }).first()).toBeVisible({ timeout: 15000 });
  expect(receipt.movementId).toBeTruthy();

  // Stock moved exactly once (100), never again through matching.
  const after = (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/balances?itemId=${item.itemId}&locationId=${loc.locationId}`, { headers: auth })
  ).json()) as { available: number }[];
  expect(after[0].available).toBe(beforeQty + 100);

  await page.getByRole('button', { name: /Close order|بستن سفارش/ }).click();
  await expect(page.locator('tr', { hasText: 'Closed' }).first()).toBeVisible({ timeout: 15000 });

  // G30 supplier intel: expand the supplier row — counted facts, no scores.
  await page.getByRole('tab', { name: /Suppliers|تأمین/ }).click();
  await page.getByRole('button', { name: supplierName }).click();
  await expect(page.getByText('Orders: 1').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Fill: 100/100').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Receipts: 1 (1)').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Receipt discrepancies: 1').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(/no scores/).first()).toBeVisible({ timeout: 15000 });
  const intelList = (await (
    await request.get(`${API}/orgs/${seed.orgId}/suppliers`, { headers: auth })
  ).json()) as { items: { supplierId: string; name: string }[] };
  const intelId = intelList.items.find((s) => s.name === supplierName)!.supplierId;
  const intel = (await (
    await request.get(`${API}/suppliers/${intelId}/intel`, { headers: auth })
  ).json()) as Record<string, unknown>;
  expect(JSON.stringify(intel).toLowerCase()).not.toContain('score');
  expect(JSON.stringify(intel).toLowerCase()).not.toContain('rating');
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey P: cross-org procurement is blind', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `poe2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const sup = (await (
    await request.post(`${API}/orgs/${seed.orgId}/suppliers`, {
      headers: auth, data: { name: `Blind ${Date.now()}`, contactName: null, email: null, phone: null, address: null },
    })
  ).json()) as { supplierId: string };
  expect(sup.supplierId).toBeTruthy();

  const other = await seedOrg(request, `poe2e-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.put(`${API}/suppliers/${sup.supplierId}`, {
    headers: otherAuth, data: { name: 'Hijack', contactName: null, email: null, phone: null, address: null },
  })).status()).toBe(404);
  const list = (await (
    await request.get(`${API}/orgs/${other.orgId}/suppliers`, { headers: otherAuth })
  ).json()) as { items: unknown[]; total: number };
  expect(list.total).toBe(0);
  // G30 intel is permission-gated and tenant-isolated: blind 404 cross-org.
  expect((await request.get(`${API}/suppliers/${sup.supplierId}/intel`, { headers: otherAuth })).status()).toBe(404);
});

test('supplier details can be edited from the UI and persist', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `suped-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const name = `Edit Me ${Date.now()}`;
  await request.post(`${API}/orgs/${seed.orgId}/suppliers`, {
    headers: auth,
    data: { name, contactName: null, email: null, phone: null, address: null },
  });

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/procurement`);
  const section = page.locator('section', { has: page.getByRole('heading', { name: 'Suppliers' }) });
  await expect(section).toBeVisible({ timeout: 15000 });
  const row = section.locator('li', { hasText: name }).first();
  await expect(row).toBeVisible({ timeout: 15000 });
  await row.getByRole('button', { name: 'Edit', exact: true }).click();
  const dialog = page.getByRole('dialog');
  const renamed = `${name} Renamed`;
  await dialog.getByLabel('Supplier name').fill(renamed);
  await dialog.getByLabel('Contact name').fill('Edited Contact');
  await dialog.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(section.getByText(renamed).first()).toBeVisible({ timeout: 15000 });

  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const after = page.locator('section', { has: page.getByRole('heading', { name: 'Suppliers' }) });
  await expect(after.getByText(renamed).first()).toBeVisible({ timeout: 15000 });
  await expect(after.getByText('Edited Contact').first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});
