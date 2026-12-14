// Phase 33 Stage 6 evidence: real cycle count against the isolated test API.
// The count snapshots the ledger, records a physical variance, submits for
// review and posts an authorized Adjust movement. No mocked responses.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/smart-inventory-material-traceability/screenshots';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(180_000);

async function tokenFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

interface ItemRow { itemId: string; sku: string; name: string; unit: string }
interface LocationRow { locationId: string; name: string }
interface CountLine { lineId: string; expectedQuantity?: number | null; variance?: number | null; countedQuantity?: number | null }
interface CountDetail { countId: string; status: string; lines: CountLine[] }

test('mp33 stage 6 evidence: count, variance review and approved adjustment', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp33count-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const stamp = String(Date.now()).slice(-7);
  const sku = `CNT-${stamp}`;
  const locationName = `Count Rack ${stamp}`;

  const item = await (await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
    headers: auth,
    data: {
      sku, name: 'E2E counted material', description: null, category: 'Raw material',
      unit: 'pc', supplier: null, reorderThreshold: null, manufacturer: null,
      manufacturerProductCode: null, barcode: null, trackingMode: 'None',
      requiresExpiry: false, requiresInspection: false, itemStatus: 'Active',
    },
  })).json() as ItemRow;
  const location = await (await request.post(`${API}/orgs/${seed.orgId}/inventory-center/locations`, {
    headers: auth,
    data: { name: locationName, code: null, branchId: null, parentLocationId: null, locationType: 'Shelf', isQuarantine: false },
  })).json() as LocationRow;
  expect((await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
    headers: auth,
    data: {
      itemId: item.itemId, locationId: location.locationId, quantity: 10, unit: null,
      lot: null, unitCost: null, currency: null, reference: 'count seed', opKey: null,
      expiryDate: null,
    },
  })).status()).toBe(201);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/inventory-center?tab=counts`);
  await expect(page.getByRole('heading', { level: 1, name: 'Smart Inventory & Material Traceability' })).toBeVisible({ timeout: 20_000 });

  const createSection = page.locator('section', { has: page.getByRole('heading', { name: 'Create count' }) });
  await createSection.getByRole('combobox').nth(0).selectOption({ label: locationName });
  await createSection.getByLabel('Count notes').fill('E2E cycle count for the monthly control');
  await shot(page, 'inventory-count-create-en.png');
  await createSection.getByRole('button', { name: 'Create count' }).click();
  await expect(page.getByText('Draft', { exact: true }).first()).toBeVisible({ timeout: 20_000 });

  const detailSection = page.locator('section', { has: page.getByText(`Count detail · ${locationName}`) });
  await detailSection.getByRole('button', { name: 'Start count' }).click();
  await expect(detailSection.getByText('Counting', { exact: true }).first()).toBeVisible({ timeout: 20_000 });

  await detailSection.getByLabel('Counted quantity').fill('8');
  await detailSection.getByLabel('Variance reason').fill('Two units missing at the shelf');
  await detailSection.getByRole('button', { name: 'Save count' }).click();
  await expect(detailSection.getByText('-2 pc')).toBeVisible({ timeout: 20_000 });
  await detailSection.getByRole('button', { name: 'Submit for review' }).click();
  await expect(detailSection.getByText('Review', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-count-variance-en.png');

  await detailSection.getByLabel('Approval note').fill('Variance reviewed and approved by the inventory supervisor');
  await detailSection.getByRole('button', { name: 'Approve & adjust' }).click();
  await expect(detailSection.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(detailSection.getByText(/Approved variances were posted/)).toBeVisible();
  await shot(page, 'inventory-count-completed-en.png');

  const balances = await (await request.get(`${API}/orgs/${seed.orgId}/inventory/balances?itemId=${item.itemId}&locationId=${location.locationId}`, { headers: auth })).json() as { onHand: number }[];
  expect(balances.length).toBe(1);
  expect(balances[0].onHand).toBe(8);
});
