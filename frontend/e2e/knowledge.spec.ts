// Batch85 real-browser: knowledge directory, document lifecycle, contextual links.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test('knowledge directory, lifecycle, search, and contextual links', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `kb85-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };

  const maker = await api<{ manufacturerId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/knowledge/manufacturers`, {
    name: `KB85 Mill ${Date.now() % 100000}`, tradingName: null, country: 'Germany', website: 'https://example.com/kb85', supportChannel: null, externalId: null,
  });
  const sku = `KB85-${Date.now() % 100000}`;
  const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/inventory/items`, {
    sku, name: 'KB85 Blank', description: null, category: 'Ceramic', unit: 'pc',
    supplier: null, reorderThreshold: null, manufacturer: 'KB85 Mill', manufacturerProductCode: 'K-14',
  });
  const product = await api<{ productId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/knowledge/products`, {
    manufacturerId: maker.manufacturerId, name: 'KB85 Block', family: null, productCode: 'K-14',
    catalogNumber: null, category: 'Material', description: null, declaredForm: 'Block', declaredDimensions: null, internalItemId: item.itemId,
  });
  const doc = await api<{ docId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/knowledge/documents`, {
    title: `KB85 Milling Guide ${Date.now() % 100000}`, type: 'IntegrationGuide', access: 'Internal', supersedesDocId: null,
  });
  void product;
  const rev = await api<{ revisionId: string }>(request, auth, 'POST', `/knowledge/documents/${doc.docId}/revisions`, {
    assetId: null, externalUrl: 'https://example.com/kb85-guide', sourceType: 'OfficialManufacturer',
    sourceUrl: 'https://example.com/kb85-guide', publicationDate: null, language: 'en', licenseNote: null, reason: 'Initial capture',
  });
  await api(request, auth, 'POST', `/knowledge/documents/${doc.docId}/links`, { targetKind: 'InventoryItem', targetId: item.itemId });
  await api(request, auth, 'PUT', `/knowledge/revisions/${rev.revisionId}/steps`, { steps: ['Load blank', 'Mill and inspect'] });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/knowledge`);
  await expect(page.getByRole('heading', { name: 'Knowledge' })).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('KB85 Mill').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('tab', { name: 'Products' }).click();
  await expect(page.getByText('KB85 Block').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('tab', { name: 'Documents' }).click();
  await expect(page.getByText('KB85 Milling Guide').first()).toBeVisible({ timeout: 15000 });
  await page.getByText('KB85 Milling Guide').first().click();
  await expect(page.getByText('r1').first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Load blank').first()).toBeVisible();
  await page.getByRole('button', { name: 'Submit for review' }).click();
  await expect(page.getByText('InReview').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Verify' }).first().click();
  await expect(page.getByText('Verified').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Approve' }).click();
  await expect(page.getByText('Approved').first()).toBeVisible({ timeout: 15000 });
  await page.getByRole('button', { name: 'Release', exact: true }).click();
  await expect(page.getByText('Released').first()).toBeVisible({ timeout: 15000 });

  await page.getByRole('button', { name: 'Back' }).click();
  await page.getByRole('tab', { name: 'Search' }).click();
  await page.getByPlaceholder('Manufacturer, product, code, or title…').fill('KB85');
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(page.getByText('KB85 Milling Guide').first()).toBeVisible({ timeout: 15000 });

  // Contextual link on the stocked inventory item (desktop table row; the
  // expanded detail panel renders in the following sibling row).
  await page.goto(`/org/${seed.orgId}/inventory`);
  await page.getByLabel('Search', { exact: true }).first().fill(sku);
  await page.getByLabel('Search', { exact: true }).first().press('Enter');
  const row = page.locator('tbody tr').filter({ hasText: sku }).first();
  await expect(row).toBeVisible({ timeout: 30000 });
  await row.getByRole('button', { name: 'View details' }).click();
  await page.getByRole('button', { name: /Knowledge documents/ }).click();
  await expect(page.getByText('KB85 Milling Guide')).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('equipment manual links render on the equipment record', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `kbeq-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${(await login.json()).tokens.accessToken as string}` };
  const machine = await api<{ equipmentId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/equipment`, {
    name: `KB85 Mill ${Date.now() % 100000}`, model: 'DWX-52D', serial: `KB85-${Date.now() % 100000}`, location: 'Cell A',
  });
  const doc = await api<{ docId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/knowledge/documents`, {
    title: `KB85 Mill Manual ${Date.now() % 100000}`, type: 'EquipmentManual', access: 'Internal', supersedesDocId: null,
  });
  await api(request, auth, 'POST', `/knowledge/documents/${doc.docId}/revisions`, {
    assetId: null, externalUrl: 'https://example.com/kb85-manual', sourceType: 'OfficialManufacturer',
    sourceUrl: null, publicationDate: null, language: null, licenseNote: null, reason: null,
  });
  await api(request, auth, 'POST', `/knowledge/documents/${doc.docId}/links`, { targetKind: 'Equipment', targetId: machine.equipmentId });

  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/equipment`);
  await expect(page.getByText('KB85 Mill').first()).toBeVisible({ timeout: 30000 });
  await page.getByText('KB85 Mill').first().click();
  await page.getByRole('button', { name: /Knowledge documents/ }).click();
  await expect(page.getByText('KB85 Mill Manual').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
