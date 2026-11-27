// Journey I — inventory end to end through the real UI + real API (Test DB):
// item + location → receive → reserve against a real case/task → partial consume +
// waste → release → persisted balances + movement history; over-reserve rejected;
// cross-org inventory is blind; no mock figures anywhere.

import { expect, test } from './error-telemetry';
import type { Locator, Page } from '@playwright/test';
import { loginUI, loginWithRetry, reloadWithSession, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

// Accessible names are dictionary values, not test fixtures. The inventory
// screen opens in the operator's stored language (Persian is the product
// default), so every control pattern spans all four locales: the journeys
// prove the same flow whichever language the operator uses.
const L = {
  stockItems: /اقلام انبار|Stock items|أصناف المخزون|Bestandsartikel/,
  locations: /مکان‌ها|Locations|المواقع|Lagerorte/,
  quantity: /تعداد|Qty|الكمية|Menge/,
  cases: /^پرونده‌ها$|^Cases$|^الملفات$|^Fälle$/,
  tasks: /^تسک‌ها$|^Tasks$|^المهام$|^Aufgaben$/,
  task: /^تسک$|^Tasks?$|^مهمة$|^Aufgabe$/,
  lot: /بچ|Lot|التشغيلة|Charge/,
  reason: /دلیل|Reason|السبب|Grund/,
  search: /جست‌وجو|Search|بحث|Suche/,
} as const;

// Section headings come from the same dictionary. Sections are scoped by the
// heading they own so two controls named "Stock items" never collide.
const H = {
  stockItems: L.stockItems,
  balances: /موجودی‌ها|Balances|الأرصدة|Bestände/,
  locations: L.locations,
  receive: /دریافت کالا|Receive stock|استلام بضاعة|Wareneingang/,
  reservations: /رزروها|Reservations|الحجوزات|Reservierungen/,
  movements: /گردش‌ها|Movements|الحركات|Bewegungen/,
  lotTrace: /ردیابی بچ|Lot trace|تتبع التشغيلة|Chargenverfolgung/,
} as const;

function sectionOf(page: Page, heading: RegExp): Locator {
  return page.locator('section', { has: page.getByRole('heading', { name: heading }) });
}

/** The one visible entry for a text on a surface that renders twice — a table
 *  row on desktop, a stacked card on mobile; only one copy is in the
 *  accessibility tree at a time. */
function visibleEntry(scope: Locator, text: string): Locator {
  return scope
    .getByRole('row')
    .filter({ hasText: text })
    .or(scope.getByRole('listitem').filter({ hasText: text }));
}

function escapeRegExp(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

/** Choose a stock item the way an operator does: open the SearchSelect by its
 *  accessible name, type the SKU printed in the list, then pick the single row
 *  whose accessible name carries it. The typed text is the journey proof — the
 *  picker filters the server page, so the API id is never typed into the UI. */
async function pickStock(scope: Locator, sku: string) {
  const box = scope.getByRole('combobox', { name: L.stockItems });
  await box.click();
  await box.fill(sku);
  const option = scope.getByRole('option', { name: new RegExp(escapeRegExp(sku)) });
  await expect(option, 'the picker should filter to exactly the typed SKU').toHaveCount(1);
  await option.click();
  await expect(box).toHaveValue(new RegExp(escapeRegExp(sku)));
}

/** Choose a value in a native <select> by its accessible name. */
async function choose(scope: Locator, name: RegExp, value: string) {
  const select = scope.getByRole('combobox', { name });
  await select.selectOption(value);
  await expect(select).toHaveValue(value);
}

/** Reserve against a real case and one of its tasks. The reservation form
 *  renders the case and task lists as native <select>s, enabled in that order:
 *  the task list only arrives after the case is chosen. */
async function pickCaseTask(scope: Locator, caseId: string, taskTitle: string, taskId: string) {
  await choose(scope, L.cases, caseId);
  const tasks = scope.getByRole('combobox', { name: L.tasks });
  await expect(tasks).toBeEnabled();
  await expect(tasks).toContainText(taskTitle);
  await tasks.selectOption(taskId);
  await expect(tasks).toHaveValue(taskId);
}

/** Choose the Direct-consume task: that picker is a SearchSelect, filtered by
 *  the task title the operator reads. */
async function pickTask(scope: Locator, taskTitle: string) {
  const box = scope.getByRole('combobox', { name: L.task });
  await box.click();
  await box.fill(taskTitle);
  const option = scope.getByRole('option', { name: taskTitle, exact: true });
  await expect(option).toHaveCount(1);
  await option.click();
  await expect(box).toHaveValue(taskTitle);
}

async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return body.tokens.accessToken;
}

async function acceptedCaseWithTask(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
): Promise<{ caseId: string; taskId: string; taskTitle: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Inv Clinic ${suffix}`,
        contactName: null,
        email: null,
        phone: null,
        address: null,
        preferences: null,
        contactConsent: true,
        preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `IC${suffix}`,
        name: 'Inventory Crown',
        category: 'Crown',
        unit: 'unit',
        basePrice: 50,
        currency: 'USD',
        description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId,
        dentistId: null,
        patientRef: `INV-${suffix}`,
        priority: 'Normal',
        dueDate: new Date(Date.now() + 7 * 86400000).toISOString().slice(0, 10),
        notes: null,
        lines: [
          { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null },
        ],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const taskTitle = 'Mill coping';
  const task = (await (
    await request.post(`${API}/cases/${created.caseId}/tasks`, {
      headers: auth,
      data: { title: taskTitle, notes: null, assignedMembershipId: null, dueDate: null },
    })
  ).json()) as { taskId: string };
  return { caseId: created.caseId, taskId: task.taskId, taskTitle };
}

test('Journey I: receive, reserve, consume, waste, release with live balances', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `inve2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId, taskId, taskTitle } = await acceptedCaseWithTask(request, auth, seed.orgId, `i${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/inventory`);

  // 1-2. Create material + location through the real forms.
  const sku = `ZR-E2E-${Date.now() % 100000}`;
  const stockSection = sectionOf(page, H.stockItems);
  await stockSection.getByLabel('SKU').fill(sku);
  await stockSection.getByLabel(/نام قلم|Item name|اسم الصنف|Artikelname/).fill('E2E Zirconia');
  await stockSection.getByLabel(/واحد|Unit|الوحدة|Einheit/).selectOption('g');
  await page.getByRole('button', { name: /قلم جدید|New item|صنف جديد|Neuer Artikel/ }).click();
  await expect(visibleEntry(stockSection, sku)).toBeVisible({ timeout: 15000 });
  await page.getByLabel(/مکان جدید|New location|موقع جديد|Neuer Lagerort/).fill('Main E2E');
  await page.getByRole('button', { name: /ایجاد|Create|إنشاء|Erstellen/ }).first().click();
  const locationsSection = sectionOf(page, H.locations);
  await expect(locationsSection.getByText('Main E2E', { exact: true })).toBeVisible({ timeout: 15000 });

  const itemsBody = (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/items?q=${sku}&page=1&pageSize=5`, { headers: auth })
  ).json()) as { items: { itemId: string; sku: string }[] };
  // The row the forms created is the server's row: same SKU, one item.
  expect(itemsBody.items).toHaveLength(1);
  expect(itemsBody.items[0].sku).toBe(sku);
  const itemId = itemsBody.items[0].itemId;
  const locsBody = (await request.get(`${API}/orgs/${seed.orgId}/inventory/locations`, { headers: auth })
    .then((r) => r.json())) as { locationId: string; name: string }[];
  const locationId = locsBody.find((l) => l.name === 'Main E2E')!.locationId;

  // 3. Receive 100 g and verify the authoritative balances.
  const balances = sectionOf(page, H.balances);
  const receive = sectionOf(page, H.receive);
  await pickStock(receive, sku);
  await choose(receive, L.locations, locationId);
  await receive.getByRole('spinbutton', { name: L.quantity }).fill('100');
  await receive.getByRole('button', { name: H.receive }).click();
  const row = visibleEntry(balances, sku);
  // Figures sit in their own cells (the unit chip is separate), so assert
  // exact figures: after a 100 receipt both on-hand and available read 100.
  await expect(row.getByText('100', { exact: true })).toHaveCount(2, { timeout: 15000 });

  // 5. Reserve 40 against the real case/task: available drops, on-hand does not.
  const reservations = sectionOf(page, H.reservations);
  await pickStock(reservations, sku);
  await choose(reservations, L.locations, locationId);
  await reservations.getByRole('spinbutton', { name: L.quantity }).fill('40');
  await pickCaseTask(reservations, caseId, taskTitle, taskId);
  await reservations
    .getByRole('button', { name: /رزرو جدید|New reservation|حجز جديد|Neue Reservierung/ })
    .click();
  const resRow = reservations.getByRole('listitem').filter({ hasText: sku });
  await expect(resRow.getByText(/^(Active|فعال)$/)).toBeVisible({ timeout: 15000 });
  // Available drops to 60 while on-hand stays 100.
  await expect(row.getByText('100', { exact: true })).toHaveCount(1);
  await expect(row.getByText('60', { exact: true })).toHaveCount(1);

  // Over-reserve is honestly rejected (localized validation, no state change).
  await reservations.getByRole('spinbutton', { name: L.quantity }).fill('200');
  await reservations
    .getByRole('button', { name: /رزرو جدید|New reservation|حجز جديد|Neue Reservierung/ })
    .click();
  await expect(reservations.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(resRow).toContainText('40/40');
  await expect(row.getByText('60', { exact: true })).toHaveCount(1);

  // 7. Partial consume 25, waste 5 with reason, release the remaining 10.
  await resRow
    .getByRole('button', { name: /مصرف \/ ضایعات|Consume \/ Waste|استهلاك \/ هالك|Verbrauchen \/ Ausschuss/ })
    .click();
  await resRow.getByRole('spinbutton', { name: L.quantity }).fill('25');
  await resRow.getByRole('button', { name: /^مصرف$|^Consume$|^استهلاك$|^Verbrauchen$/ }).click();
  await expect(resRow).toContainText('15/40', { timeout: 15000 });
  await resRow
    .getByRole('button', { name: /مصرف \/ ضایعات|Consume \/ Waste|استهلاك \/ هالك|Verbrauchen \/ Ausschuss/ })
    .click();
  await resRow.getByRole('spinbutton', { name: L.quantity }).fill('5');
  await resRow.getByLabel(L.reason).fill('chipped edge');
  await resRow.getByRole('button', { name: /^ضایعات$|^Waste$|^هالك$|^Ausschuss$/ }).click();
  await expect(resRow).toContainText('10/40', { timeout: 15000 });
  await resRow.getByLabel(L.reason).fill('job done');
  await resRow
    .getByRole('button', { name: /آزادسازی رزرو|Release reservation|تحرير الحجز|Reservierung freigeben/ })
    .click();
  await expect(resRow).toContainText(/Released|آزادشده/, { timeout: 15000 });

  // 8-9. Balances + history, then reload persistence.
  // Consume 25 + waste 5 leave on-hand 70; releasing the remaining 10
  // restores available to 70 as well.
  await expect(row.getByText('70', { exact: true })).toHaveCount(2, { timeout: 15000 });
  const movements = sectionOf(page, H.movements);
  await expect(movements.getByRole('listitem').filter({ hasText: /Receipt|رسید|استلام|Wareneingang/ }).first()).toBeVisible({ timeout: 15000 });
  await expect(movements.getByRole('listitem').filter({ hasText: /Reserve|رزرو|حجز|Reservierung/ }).first()).toBeVisible();
  await expect(movements.getByRole('listitem').filter({ hasText: /Consume|مصرف|استهلاك|Verbrauch/ }).first()).toBeVisible();
  await expect(movements.getByRole('listitem').filter({ hasText: /Waste|ضایعات|هدر|Ausschuss/ }).first()).toBeVisible();
  await expect(movements.getByRole('listitem').filter({ hasText: /Release|آزادسازی|تحرير|Freigabe/ }).first()).toBeVisible();
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const rowAfter = visibleEntry(sectionOf(page, H.balances), sku);
  await expect(rowAfter.getByText('70', { exact: true })).toHaveCount(2, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey I: lot flows reserve-to-consume and traces to cases', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `lote2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId, taskId, taskTitle } = await acceptedCaseWithTask(request, auth, seed.orgId, `l${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku: `LT-${Date.now() % 100000}`, name: 'Lot Powder', description: null, category: 'Ceramic', unit: 'g', supplier: null, reorderThreshold: null },
    })
  ).json()) as { itemId: string; sku: string };
  const loc = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth, data: { name: `Lot Shelf ${Date.now()}` },
    })
  ).json()) as { locationId: string };
  expect(
    (await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
      headers: auth,
      data: { itemId: item.itemId, locationId: loc.locationId, quantity: 100, unit: 'g', lot: 'BATCH-E2E', unitCost: null, currency: null, reference: null, opKey: `lot-${Date.now()}` },
    })).status(),
  ).toBe(201);

  await page.goto(`/org/${seed.orgId}/inventory`);
  const reservations = sectionOf(page, H.reservations);
  await pickStock(reservations, item.sku);
  await choose(reservations, L.locations, loc.locationId);
  await reservations.getByRole('spinbutton', { name: L.quantity }).fill('40');
  await reservations.getByLabel(L.lot).fill('BATCH-E2E');
  await pickCaseTask(reservations, caseId, taskTitle, taskId);
  await reservations
    .getByRole('button', { name: /رزرو جدید|New reservation|حجز جديد|Neue Reservierung/ })
    .click();
  const resRow = reservations.getByRole('listitem').filter({ hasText: item.sku });
  await expect(resRow.getByText(/^(Active|فعال)$/)).toBeVisible({ timeout: 15000 });
  await expect(resRow).toContainText('40/40');

  // Unknown lots are rejected at reserve time (grounded traceability).
  await reservations.getByRole('spinbutton', { name: L.quantity }).fill('40');
  await reservations.getByLabel(L.lot).fill('GHOST-9');
  await reservations
    .getByRole('button', { name: /رزرو جدید|New reservation|حجز جديد|Neue Reservierung/ })
    .click();
  await expect(reservations.getByRole('alert')).toBeVisible({ timeout: 15000 });
  await expect(resRow).toContainText('40/40');

  // Consume inherits the lot; the trace links the batch to receipt + case.
  await resRow
    .getByRole('button', { name: /مصرف \/ ضایعات|Consume \/ Waste|استهلاك \/ هالك|Verbrauchen \/ Ausschuss/ })
    .click();
  await resRow.getByRole('spinbutton', { name: L.quantity }).fill('25');
  await resRow.getByRole('button', { name: /^مصرف$|^Consume$|^استهلاك$|^Verbrauchen$/ }).click();
  await expect(resRow).toContainText('15/40', { timeout: 15000 });

  const trace = sectionOf(page, H.lotTrace);
  await pickStock(trace, item.sku);
  await trace.getByLabel(L.lot).fill('BATCH-E2E');
  await trace.getByRole('button', { name: L.search }).click();
  await expect(trace.getByText('100 g').first()).toBeVisible({ timeout: 15000 });
  await expect(trace.getByText('-25 g').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey I: demand outlook flags shortfalls from real use, clears with inflow', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `demande2e-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { taskId } = await acceptedCaseWithTask(request, auth, seed.orgId, `dm${Date.now()}`);

  const sku = `DM${String(Date.now()).slice(-6)}`;
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku, name: 'Demand Powder', description: null, category: 'Ceramic', unit: 'g', supplier: null, reorderThreshold: null },
    })
  ).json()) as { itemId: string };
  const loc = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth, data: { name: `Demand Shelf ${Date.now()}` },
    })
  ).json()) as { locationId: string };
  expect((await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
    headers: auth,
    data: { itemId: item.itemId, locationId: loc.locationId, quantity: 100, unit: 'g', lot: null, unitCost: null, currency: null, reference: null, opKey: `dm-r-${Date.now()}` },
  })).status()).toBe(201);
  expect((await request.post(`${API}/inventory/reservations/consume-direct`, {
    headers: auth,
    data: { itemId: item.itemId, locationId: loc.locationId, quantity: 90, taskId, reason: null, opKey: `dm-c-${Date.now()}` },
  })).status()).toBe(200);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/inventory`);
  const outlook = page.locator('section', { has: page.getByRole('heading', { name: /^Demand outlook$/ }) });
  await expect(outlook).toBeVisible({ timeout: 15000 });
  // Assumption labeled on the section; the heavy-use item flags a shortfall.
  await expect(outlook.getByText(/Average use/)).toBeVisible({ timeout: 15000 });
  const row = outlook.getByRole('listitem').filter({ hasText: sku });
  await expect(row.getByText('Projected shortfall')).toBeVisible({ timeout: 15000 });

  // An open purchase order offsets the projection (displayed, never auto-ordered).
  const sup = (await (
    await request.post(`${API}/orgs/${seed.orgId}/suppliers`, {
      headers: auth, data: { name: `Demand Sup ${Date.now()}`, contactName: null, email: null, phone: null, address: null },
    })
  ).json()) as { supplierId: string };
  const order = (await (
    await request.post(`${API}/orgs/${seed.orgId}/purchase-orders`, {
      headers: auth, data: { supplierId: sup.supplierId, requestId: null, notes: null },
    })
  ).json()) as { orderId: string };
  await request.post(`${API}/purchase-orders/${order.orderId}/lines`, {
    headers: auth, data: { itemId: item.itemId, quantity: 50, unitPrice: 2, currency: 'USD' },
  });
  expect((await request.post(`${API}/purchase-orders/${order.orderId}/send`, { headers: auth })).status()).toBe(200);
  await page.reload();
  const outlookAfter = page.locator('section', { has: page.getByRole('heading', { name: /^Demand outlook$/ }) });
  await expect(outlookAfter).toBeVisible({ timeout: 15000 });
  await expect(outlookAfter.getByText('Projected shortfall')).toHaveCount(0, { timeout: 15000 });

  // Cross-org callers are rejected before touching the store.
  const other = await seedOrg(request, `demande2e-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/orgs/${seed.orgId}/inventory/demand?windowDays=30&leadTimeDays=7`, { headers: otherAuth })).status()).toBe(403);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('Journey I: cross-org inventory is blind', async ({ page, request }) => {
  const seed = await seedOrg(request, `invneg-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId, taskId } = await acceptedCaseWithTask(request, auth, seed.orgId, `n${Date.now() % 100000}`);
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: {
        sku: `ZR-X-${Date.now() % 100000}`,
        name: 'Secret powder',
        description: null,
        category: 'Ceramic',
        unit: 'g',
        supplier: null,
        reorderThreshold: null,
      },
    })
  ).json()) as { itemId: string };
  const location = (await (
    await request.post(`${API}/orgs/${seed.orgId}/inventory/locations`, {
      headers: auth,
      data: { name: 'Secret Vault' },
    })
  ).json()) as { locationId: string };

  const other = await seedOrg(request, `invnegB-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/inventory/items/${item.itemId}`, { headers: otherAuth })).status()).toBe(404);
  // Path-org mismatch is rejected before touching services (403, same convention as
  // cases/finance); foreign resource IDs are blind 404s.
  expect(
    (
      await request.post(`${API}/orgs/${seed.orgId}/inventory/receipts`, {
        headers: otherAuth,
        data: { itemId: item.itemId, locationId: location.locationId, quantity: 5, unit: null, lot: null, unitCost: null, currency: null, reference: null, opKey: null },
      })
    ).status(),
  ).toBe(403);
  expect(
    (
      await request.post(`${API}/orgs/${seed.orgId}/inventory/reservations`, {
        headers: otherAuth,
        data: { itemId: item.itemId, locationId: location.locationId, quantity: 5, caseId, taskId, opKey: null, note: null },
      })
    ).status(),
  ).toBe(403);
  const list = (await (
    await request.get(`${API}/orgs/${other.orgId}/inventory/items?page=1&pageSize=50`, { headers: otherAuth })
  ).json()) as { total: number };
  expect(list.total).toBe(0);

  // The foreign org sees an empty shelf, never the other org's rows.
  await loginUI(page, other.email, other.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${other.orgId}/inventory`);
  await expect(
    page.getByText(/هنوز قلمی ثبت نشده|No stock items yet|لا توجد أصناف|Noch keine Artikel/),
  ).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('direct consume and waste post without a reservation and move balances', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `invd-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { taskId, taskTitle } = await acceptedCaseWithTask(request, auth, seed.orgId, `d${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/inventory`);

  // Item + location + opening receipt through the proven forms.
  const sku = `ZD-E2E-${Date.now() % 100000}`;
  const stockSection = sectionOf(page, H.stockItems);
  await stockSection.getByLabel('SKU').fill(sku);
  await stockSection.getByLabel('Item name').fill('E2E Direct Resin');
  await stockSection.getByLabel('Unit').selectOption('g');
  await page.getByRole('button', { name: 'New item' }).click();
  await expect(visibleEntry(stockSection, sku)).toBeVisible({ timeout: 15000 });
  await page.getByLabel('New location').fill('Direct Bay');
  await page.getByRole('button', { name: 'Create' }).first().click();
  const itemsBody = (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/items?q=${sku}&page=1&pageSize=5`, { headers: auth })
  ).json()) as { items: { itemId: string }[] };
  const itemId = itemsBody.items[0].itemId;
  const locsBody = (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/locations`, { headers: auth })
  ).json()) as { locationId: string; name: string }[];
  const locationId = locsBody.find((l) => l.name === 'Direct Bay')!.locationId;
  const receive = sectionOf(page, H.receive);
  await pickStock(receive, sku);
  await choose(receive, L.locations, locationId);
  await receive.getByRole('spinbutton', { name: L.quantity }).fill('100');
  await receive.getByRole('button', { name: H.receive }).click();
  const balances = sectionOf(page, H.balances);
  const entry = visibleEntry(balances, sku);
  await expect(entry.getByText('100', { exact: true })).toHaveCount(2, { timeout: 15000 });

  // The new direct section consumes against an open task with no reservation.
  const direct = page.locator('section', { has: page.getByRole('heading', { name: 'Direct consume' }) });
  await expect(direct).toBeVisible({ timeout: 15000 });
  await pickStock(direct, sku);
  await choose(direct, L.locations, locationId);
  await pickTask(direct, taskTitle);
  await direct.getByRole('spinbutton', { name: L.quantity }).fill('30');
  await direct.getByRole('button', { name: 'Consume', exact: true }).click();
  const balancesOf = async () => (await (
    await request.get(`${API}/orgs/${seed.orgId}/inventory/balances`, { headers: auth })
  ).json()) as { itemId: string; locationId: string; onHand: number }[];
  await expect.poll(async () => (await balancesOf()).find((b) => b.itemId === itemId && b.locationId === locationId)?.onHand, { timeout: 15000 }).toBe(70);
  await expect(entry.getByText('70', { exact: true })).toHaveCount(2, { timeout: 15000 });

  // Direct waste with a reason moves the rest the same way.
  await direct.getByRole('spinbutton', { name: L.quantity }).fill('10');
  await direct.getByLabel('Reason').fill('cracked jar');
  await direct.getByRole('button', { name: 'Waste', exact: true }).click();
  await expect.poll(async () => (await balancesOf()).find((b) => b.itemId === itemId && b.locationId === locationId)?.onHand, { timeout: 15000 }).toBe(60);
  await expect(entry.getByText('60', { exact: true })).toHaveCount(2, { timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});
