// Phase 33 evidence: real Smart Inventory journeys against the isolated test
// API/database. No mocked API responses. Quantities are server-derived from the
// existing stock movement ledger.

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

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop with tablet/RTL passes.');
test.setTimeout(240_000);

async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string,
): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

interface ItemRow { itemId: string; sku: string; name: string; unit: string }
interface LotRow { lotId: string; lotNumber: string; status: string; onHand: number; available: number }
interface LocationRow { locationId: string; name: string }
interface ReservationRow { reservationId: string }
interface IssueRow { issueId: string; status: string; quantity: number; remainingQuantity: number }
interface RecallImpact { qualityHoldIds: string[] }
interface ConversionRow { conversionId: string; fromUnit: string; toUnit: string; factor: number; approved: boolean }

async function findItem(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, sku: string) {
  const page = await (await request.get(`${API}/orgs/${orgId}/inventory/items?q=${encodeURIComponent(sku)}&page=1&pageSize=10`, { headers: auth })).json() as { items: ItemRow[] };
  const item = page.items.find((i) => i.sku === sku);
  if (!item) throw new Error(`Seeded item ${sku} not found`);
  return item;
}

async function findLot(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, lotNumber: string) {
  const page = await (await request.get(`${API}/orgs/${orgId}/inventory-center/lots?q=${encodeURIComponent(lotNumber)}&page=1&pageSize=10`, { headers: auth })).json() as { items: LotRow[] };
  const lot = page.items.find((l) => l.lotNumber === lotNumber);
  if (!lot) throw new Error(`Seeded lot ${lotNumber} not found`);
  return lot;
}

async function findLocation(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string, name: string) {
  const rows = await (await request.get(`${API}/orgs/${orgId}/inventory-center/locations/tree`, { headers: auth })).json() as LocationRow[];
  const location = rows.find((l) => l.name === name);
  if (!location) throw new Error(`Location ${name} not found`);
  return location;
}

test('mp33 evidence: item, conversion, receipt, inspection, issue, consumption, return, waste and trace', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp33-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const stamp = String(Date.now()).slice(-7);
  const sku = `ZIR-${stamp}`;
  const lotNumber = `LOT-33-${stamp}`;
  const locationName = `E2E Rack ${stamp}`;
  const expiry = new Date(Date.now() + 240 * 86400_000).toISOString().slice(0, 10);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/inventory-center`);
  await expect(page.getByRole('heading', { level: 1, name: 'Smart Inventory & Material Traceability' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-overview-en.png');

  // 1. Material catalog item with lot tracking + required inspection.
  await page.getByRole('tab', { name: 'Material catalog' }).click();
  await page.getByRole('button', { name: 'New material' }).click();
  const itemDialog = page.getByRole('dialog');
  await expect(itemDialog).toBeVisible();
  await itemDialog.getByLabel('SKU').fill(sku);
  await itemDialog.getByLabel('Material', { exact: true }).fill('E2E Zirconia Disc');
  await itemDialog.getByLabel('Category').fill('Raw material');
  await itemDialog.getByLabel('Unit').selectOption('pc');
  await itemDialog.getByLabel('Tracking mode').selectOption('Lot');
  await itemDialog.getByLabel('Requires inspection').check();
  await shot(page, 'inventory-catalog-create-en.png');
  await itemDialog.getByRole('button', { name: 'Create material' }).click();
  await expect(page.getByText(sku, { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-catalog-en.png');

  // 2. Proposed conversion: 1 box = 100 pc. The create form posts
  // `approved: false`, and this evidence journey does not approve the proposal,
  // so it stays a Draft; stock operations only apply approved factors.
  const itemRow = page.locator('tr', { hasText: sku });
  await itemRow.getByRole('button', { name: 'Unit conversions' }).click();
  const conversionSection = page.locator('section', { has: page.getByRole('heading', { name: 'Unit conversions', exact: true }) });
  const conversionForm = conversionSection.locator('form');
  await conversionForm.getByLabel('From unit').selectOption('box');
  await conversionForm.getByLabel('To unit').selectOption('pc');
  await conversionForm.getByLabel('Factor').fill('100');
  await conversionForm.getByRole('button', { name: 'Add conversion' }).click();
  const conversionRow = conversionSection.locator('li').filter({ hasText: '1 box = 100 pc' });
  await expect(conversionRow).toBeVisible({ timeout: 20_000 });
  await expect(conversionRow.getByText('Draft', { exact: true })).toBeVisible();
  await shot(page, 'inventory-unit-conversion-en.png');

  // 3. Warehouse location + lot receipt. The receipt is entered in the item base
  // unit because the Draft conversion above is not applied: purchase-unit
  // receipt stays unexercised without an approved conversion.
  await page.getByRole('tab', { name: 'Receiving' }).click();
  const locationSection = page.locator('section', { has: page.getByRole('heading', { name: 'Location', exact: true }) });
  const locationForm = locationSection.locator('form').first();
  await locationForm.getByLabel('Location').fill(locationName);
  await locationForm.getByLabel('Code').fill(`RACK${stamp.slice(-3)}`);
  await locationForm.getByLabel('Status').selectOption('Shelf');
  await locationForm.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(page.locator('li').filter({ hasText: locationName }).first()).toBeVisible({ timeout: 20_000 });

  const receiveSection = page.locator('section', { has: page.getByRole('heading', { name: 'Receive lot' }) });
  const receiveForm = receiveSection.locator('form');
  await receiveForm.getByRole('combobox').nth(0).selectOption({ label: `${sku} · E2E Zirconia Disc` });
  await receiveForm.getByRole('combobox').nth(1).selectOption({ label: locationName });
  await receiveForm.getByLabel(/^Quantity/).fill('200');
  await receiveForm.getByLabel('Unit', { exact: true }).fill('pc');
  await receiveForm.getByLabel('Internal lot number').fill(lotNumber);
  await receiveForm.getByLabel('Supplier lot').fill(`SUP-${stamp}`);
  await receiveForm.getByLabel('Manufacturer lot').fill(`MFG-${stamp}`);
  await receiveForm.getByLabel('Expiry date').fill(expiry);
  await receiveForm.getByLabel('Reference').fill(`RECEIPT-${stamp}`);
  await shot(page, 'inventory-receiving-en.png');
  await receiveForm.getByRole('button', { name: 'Post receipt' }).click();
  await expect(page.getByText(lotNumber).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('AwaitingInspection', { exact: true }).first()).toBeVisible();
  await shot(page, 'inventory-receipt-posted-en.png');

  // 4. Inspection authority accepts the lot; on-hand is the base quantity (200 pc).
  await page.getByRole('tab', { name: 'Lots' }).click();
  await page.getByText(lotNumber).first().click();
  const lotSection = page.locator('section', { has: page.getByText(`Lot detail · ${lotNumber}`) });
  await expect(lotSection.getByText('AwaitingInspection', { exact: true })).toBeVisible({ timeout: 20_000 });
  // Acceptance has its own optional `Note`; the exact `Reason` field now belongs
  // to Quarantine, so this evidence must not be typed into the quarantine field.
  await lotSection.getByLabel('Note', { exact: true }).fill('Supplier lot certificate checked against physical delivery');
  await shot(page, 'inventory-lot-awaiting-inspection-en.png');
  await lotSection.getByRole('button', { name: 'Accept', exact: true }).click();
  await expect(lotSection.getByText('Accepted', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(lotSection.getByText(/200/).first()).toBeVisible();
  await shot(page, 'inventory-lot-detail-en.png');

  // Resolve the seeded identifiers through the real API.
  const item = await findItem(request, auth, seed.orgId, sku);
  const lot = await findLot(request, auth, seed.orgId, lotNumber);
  const location = await findLocation(request, auth, seed.orgId, locationName);
  expect(item.itemId).toBeTruthy();
  expect(lot.status).toBe('Accepted');
  expect(lot.onHand).toBe(200);

  // The conversion this journey created is stored as a Draft (`approved:
  // false`) because the evidence never approves it; no approved factor exists
  // for stock operations to apply.
  const conversions = await (await request.get(`${API}/orgs/${seed.orgId}/inventory-center/items/${item.itemId}/conversions`, { headers: auth })).json() as ConversionRow[];
  const boxConversion = conversions.find((c) => c.fromUnit === 'box' && c.toUnit === 'pc');
  expect(boxConversion?.approved).toBe(false);

  // 5. Reservation is a commitment, not consumption. Seed through the legacy
  // authorized endpoint (same ledger), then fulfil it through the new issue workflow.
  const reserved = await request.post(`${API}/orgs/${seed.orgId}/inventory/reservations`, {
    headers: auth,
    data: {
      itemId: item.itemId, locationId: location.locationId, quantity: 50,
      caseId: null, taskId: null, opKey: `mp33-res-${stamp}`, note: 'Evidence reservation',
      lot: lotNumber, expiryDate: expiry,
    },
  });
  expect(reserved.status()).toBe(201);
  const reservation = await reserved.json() as ReservationRow;

  await page.getByRole('tab', { name: 'Issue & consumption' }).click();
  const issueSectionForm = page.locator('section', { has: page.getByRole('heading', { name: 'Issue material' }) });
  const issueForm = issueSectionForm.locator('form');
  await issueForm.getByRole('combobox').nth(0).selectOption({ label: `${sku} · E2E Zirconia Disc` });
  await issueForm.getByRole('combobox').nth(1).selectOption({ label: locationName });
  await issueForm.getByLabel(/^Quantity/).fill('50');
  const lotSelect = issueForm.getByRole('combobox').nth(2);
  const lotOption = await lotSelect.locator('option', { hasText: lotNumber }).getAttribute('value');
  expect(lotOption).toBeTruthy();
  await lotSelect.selectOption(lotOption!);
  await issueForm.getByLabel('Reservation ID').fill(reservation.reservationId);
  await issueForm.getByLabel('Reference').fill(`ISSUE-${stamp}`);
  await shot(page, 'inventory-issue-reservation-en.png');
  await issueForm.getByRole('button', { name: 'Create issue' }).click();
  await expect(page.getByText('Issued', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-issued-en.png');

  const issuePage = await (await request.get(`${API}/orgs/${seed.orgId}/inventory-center/issues?itemId=${item.itemId}&page=1&pageSize=10`, { headers: auth })).json() as { items: IssueRow[] };
  const issue = issuePage.items[0];
  expect(issue.quantity).toBe(50);
  expect(issue.status).toBe('Issued');

  // 6. Actual consumption, unused return and waste reconcile to zero remaining.
  await page.getByRole('button', { name: new RegExp(sku) }).first().click();
  const issueSection = page.locator('section', { has: page.getByText(`Issue detail · ${sku}`) });
  await expect(issueSection).toBeVisible({ timeout: 20_000 });

  const consumptionForm = issueSection.locator('form').filter({ hasText: 'Record actual consumption' });
  await consumptionForm.getByLabel('Quantity').fill('30');
  await consumptionForm.getByLabel('Reason').fill('Actual use recorded from the authorized production workflow');
  await consumptionForm.getByRole('button', { name: 'Apply' }).click();
  await expect(issueSection.getByText('30 pc').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-consumption-en.png');

  const returnForm = issueSection.locator('form').filter({ hasText: 'Return to stock' });
  await returnForm.getByLabel('Quantity').fill('10');
  await returnForm.getByRole('combobox').nth(0).selectOption('ReturnToStock');
  await returnForm.getByRole('combobox').nth(1).selectOption({ label: locationName });
  await returnForm.getByLabel('Reason').fill('Unused sealed material returned to the warehouse');
  await returnForm.getByRole('button', { name: 'Apply' }).click();
  await expect(issueSection.getByText('10 pc').first()).toBeVisible({ timeout: 20_000 });

  const wasteForm = issueSection.locator('form').filter({ hasText: 'Record waste' });
  await wasteForm.getByLabel('Quantity').fill('10');
  await wasteForm.getByLabel('Reason').fill('Cutting waste from the production run');
  await wasteForm.getByRole('button', { name: 'Apply' }).click();
  await expect(issueSection.getByText('Closed', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-return-waste-en.png');

  // 7. Forward / backward traceability from the lot master.
  await page.getByRole('tab', { name: 'Lots' }).click();
  await page.getByText(lotNumber).first().click();
  const traceSection = page.locator('section', { has: page.getByText(`Lot detail · ${lotNumber}`) });
  await traceSection.getByRole('button', { name: 'Forward trace' }).click();
  await expect(page.getByText('Forward trace', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/A reservation is not proof/).first()).toBeVisible();
  await shot(page, 'inventory-forward-trace-en.png');
  await traceSection.getByRole('button', { name: 'Backward trace' }).click();
  await expect(page.getByText(/Backward trace shows the recorded receipt/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-backward-trace-en.png');

  // 7b. Authorized disposal posts a negative Waste movement and preserves the lot.
  // The location is now mandatory: there is no silent fallback, and the submit
  // button stays disabled until the operator picks a location that holds stock.
  const disposalSection = page.locator('section', { has: page.getByRole('heading', { name: 'Authorized disposal' }) });
  await disposalSection.getByLabel('Disposal quantity (pc)').fill('5');
  await disposalSection.getByLabel('Disposal reason').fill('Damaged material removed from usable stock');
  await disposalSection.getByLabel('Disposal process reference').fill(`DISPOSAL-${stamp}`);
  const disposalButton = disposalSection.getByRole('button', { name: 'Record disposal' });
  await expect(disposalButton).toBeDisabled();
  await disposalSection.getByLabel('Location').selectOption({ label: locationName });
  await expect(disposalButton).toBeEnabled();
  await disposalButton.click();
  await expect(disposalSection.getByText('Damaged material removed from usable stock').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-disposal-en.png');

  // 8. Quality quarantine blocks issue and is released only with quality authority.
  // Quarantine owns the single exact `Reason` field; release records its own note.
  await traceSection.getByLabel('Reason', { exact: true }).fill('Supplier certificate discrepancy discovered after receipt');
  await traceSection.getByRole('button', { name: 'Quarantine', exact: true }).click();
  await expect(traceSection.getByText('Quarantined', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-quality-quarantine-en.png');

  const blocked = await request.post(`${API}/orgs/${seed.orgId}/inventory-center/issues`, {
    headers: auth,
    data: {
      itemId: item.itemId, locationId: location.locationId, quantity: 1, unit: 'pc',
      lotId: lot.lotId, caseId: null, taskId: null, reservationId: null,
      reference: 'quarantine-block', notes: null, opKey: null,
    },
  });
  expect(blocked.status()).toBe(409);

  // The quality hold itself is released through the authoritative Quality workflow;
  // inventory then re-releases the lot for use. A warehouse user cannot skip this.
  const impactBeforeRelease = await (await request.get(`${API}/orgs/${seed.orgId}/inventory-center/lots/${lot.lotId}/impact`, { headers: auth })).json() as RecallImpact;
  expect(impactBeforeRelease.qualityHoldIds.length).toBe(1);
  const holdReleased = await request.post(`${API}/quality/holds/${impactBeforeRelease.qualityHoldIds[0]}/release`, {
    headers: auth, data: { releaseNote: 'Quality review completed; certificate discrepancy resolved' },
  });
  expect(holdReleased.status()).toBe(200);
  await traceSection.getByLabel('Release · Note', { exact: true }).fill('Quality review completed; certificate discrepancy resolved');
  await traceSection.getByRole('button', { name: 'Release', exact: true }).click();
  await expect(traceSection.getByText('Accepted', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-quality-release-en.png');

  // 9. Recall-impact foundation shows actual consumption and remaining stock.
  await traceSection.getByRole('button', { name: 'Impact analysis' }).click();
  await expect(page.getByText('Recall impact', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(/missing links are unknown/).first()).toBeVisible();
  await shot(page, 'inventory-recall-impact-en.png');

  // 10. Overview reflects the movement history.
  await page.getByRole('tab', { name: 'Overview' }).click();
  await expect(page.getByText('Active lots', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-overview-populated-en.png');

  // 11. Tablet receiving and picking workspaces.
  await page.setViewportSize({ width: 834, height: 1112 });
  await page.goto(`/org/${seed.orgId}/inventory-center?tab=receiving`);
  await expect(page.getByRole('heading', { level: 1, name: 'Smart Inventory & Material Traceability' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-tablet-receiving-en.png');
  await page.goto(`/org/${seed.orgId}/inventory-center?tab=issues`);
  await expect(page.getByText(sku, { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-tablet-issue-en.png');

  // 12. Persian RTL catalog + lot detail.
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/inventory-center`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.goto(`/org/${seed.orgId}/inventory-center?tab=catalog`);
  await expect(page.getByRole('heading', { level: 1, name: 'انبار هوشمند و ردیابی مواد' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText(sku, { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-catalog-fa.png');
  await page.getByRole('tab', { name: 'لات‌ها' }).click();
  await page.getByText(lotNumber).first().click();
  await expect(page.getByText(`جزئیات لات · ${lotNumber}`).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'inventory-lot-detail-fa.png');
});

test('mp33 evidence: tenant isolation and unauthenticated access refusal', async ({ request }) => {
  const seedA = await seedOrg(request, `mp33ta-${Date.now()}`);
  const authA = await tokenFor(request, seedA.email, seedA.password, seedA.orgId);
  const stamp = String(Date.now()).slice(-7);
  const itemA = await (await request.post(`${API}/orgs/${seedA.orgId}/inventory/items`, {
    headers: authA,
    data: {
      sku: `SEC-${stamp}`, name: 'Tenant A material', description: null, category: 'Raw material',
      unit: 'pc', supplier: null, reorderThreshold: null, manufacturer: null,
      manufacturerProductCode: null, barcode: null, trackingMode: 'Lot',
      requiresExpiry: false, requiresInspection: false, itemStatus: 'Active',
    },
  })).json() as ItemRow;
  const locationA = await (await request.post(`${API}/orgs/${seedA.orgId}/inventory-center/locations`, {
    headers: authA,
    data: { name: `Tenant A Rack ${stamp}`, code: null, branchId: null, parentLocationId: null, locationType: 'Shelf', isQuarantine: false },
  })).json() as LocationRow;
  const lotA = await (await request.post(`${API}/orgs/${seedA.orgId}/inventory-center/lots/receive`, {
    headers: authA,
    data: {
      itemId: itemA.itemId, locationId: locationA.locationId, quantity: 2, unit: 'pc',
      lotNumber: `SEC-LOT-${stamp}`, supplierLot: null, manufacturerLot: null,
      supplierId: null, purchaseOrderId: null, manufactureDate: null, expiryDate: null,
      unitCost: null, currency: null, reference: null, notes: null, opKey: null,
    },
  })).json() as { lotId: string; lotNumber: string };

  const seedB = await seedOrg(request, `mp33tb-${Date.now()}`);
  const authB = await tokenFor(request, seedB.email, seedB.password, seedB.orgId);

  expect((await request.get(`${API}/orgs/${seedB.orgId}/inventory-center/lots/${lotA.lotId}`, { headers: authB })).status()).toBe(404);
  expect((await request.get(`${API}/orgs/${seedA.orgId}/inventory-center/lots/${lotA.lotId}`, { headers: authB })).status()).toBe(403);
  const lotsB = await (await request.get(`${API}/orgs/${seedB.orgId}/inventory-center/lots?page=1&pageSize=50`, { headers: authB })).json() as { total: number };
  expect(lotsB.total).toBe(0);
  const issuesB = await (await request.post(`${API}/orgs/${seedB.orgId}/inventory-center/issues`, {
    headers: authB,
    data: {
      itemId: itemA.itemId, locationId: locationA.locationId, quantity: 1, unit: 'pc',
      lotId: lotA.lotId, caseId: null, taskId: null, reservationId: null,
      reference: null, notes: null, opKey: null,
    },
  }));
  expect(issuesB.status()).toBe(404);
  expect((await request.get(`${API}/orgs/${seedA.orgId}/inventory-center/overview`)).status()).toBe(401);
});
