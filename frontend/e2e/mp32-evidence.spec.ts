// Phase 32 evidence: real Equipment Intelligence Center journeys against the
// isolated test API/database. No mocked API responses.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/equipment-intelligence-center';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(300);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop with tablet/RTL passes.');
test.setTimeout(180_000);

async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string,
): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

async function seedScope(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, orgId: string) {
  const branch = await (await request.post(`${API}/orgs/${orgId}/branches`, {
    headers: auth, data: { name: `P32 Branch ${Date.now()}` },
  })).json() as { branchId: string };
  const workcell = await (await request.post(`${API}/orgs/${orgId}/enterprise/workcells`, {
    headers: auth,
    data: { name: `P32 Cell ${Date.now()}`, code: null, category: 'Milling', branchId: branch.branchId },
  })).json() as { workcellId: string };
  return { branchId: branch.branchId, workcellId: workcell.workcellId };
}

test('mp32 evidence: registration, commissioning, downtime, maintenance and return to service', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp32-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const scope = await seedScope(request, auth, seed.orgId);
  const serial = `P32-${String(Date.now()).slice(-8)}`;

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/equipment-center`);
  await expect(page.getByRole('heading', { level: 1, name: 'Equipment Intelligence Center' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-overview-empty-en.png');

  // Guided registration.
  await page.getByRole('button', { name: 'Register equipment' }).first().click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await dialog.getByLabel('Display name').fill('E2E Milling Unit');
  await dialog.getByLabel('Serial').fill(serial);
  await dialog.getByLabel('Model').fill('Ceramill Motion 2');
  await dialog.getByLabel('Asset tag').fill(`AST-${serial}`);
  await dialog.getByLabel('Category').fill('Milling');
  await dialog.getByLabel('Manufacturer').fill('Manufacturer');
  await shot(page, 'equipment-registration-en.png');
  await dialog.getByRole('button', { name: 'Next' }).click();
  await dialog.getByLabel('Branch').selectOption(scope.branchId);
  await dialog.getByLabel('Location').fill('Room A');
  await dialog.getByRole('button', { name: 'Next' }).click();
  await dialog.getByLabel('Calibration applicability').selectOption('NotRequired');
  await dialog.getByRole('button', { name: 'Next' }).click();
  await dialog.getByRole('button', { name: 'Register equipment', exact: true }).click();

  await expect(page.getByRole('heading', { level: 1, name: 'E2E Milling Unit' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Registered', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('not-commissioned', { exact: true })).toBeVisible();

  // Commission and assign a Workcell.
  await page.locator('summary', { hasText: 'Complete commissioning' }).click();
  await page.getByLabel('Commissioning note').fill('Installed, identified and location confirmed');
  await page.getByRole('button', { name: 'Complete commissioning', exact: true }).click();
  await expect(page.getByText('Commissioned', { exact: true }).first()).toBeVisible({ timeout: 20_000 });

  await page.locator('summary', { hasText: 'Assign Workcell' }).click();
  const assignPanel = page.locator('details').filter({ hasText: 'Assign Workcell' });
  await assignPanel.getByLabel('Workcell').selectOption(scope.workcellId);
  await assignPanel.getByPlaceholder('Reason').fill('Assigned after commissioning');
  await assignPanel.getByRole('button', { name: 'Assign Workcell', exact: true }).click();
  await expect(page.getByText('Available', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-detail-en.png');

  // Report a critical incident with downtime.
  await page.locator('summary', { hasText: 'Report incident' }).click();
  await page.getByLabel('Symptom category').fill('Spindle');
  await page.getByLabel('Observed symptom').fill('Spindle vibration and abnormal noise during operation');
  await page.getByLabel('Severity').selectOption('Critical');
  const expected = new Date(Date.now() + 4 * 3600_000).toISOString().slice(0, 16);
  await page.getByLabel('Expected end').fill(expected);
  await page.getByRole('button', { name: 'Report', exact: true }).click();
  await expect(page.getByText(/^Open downtime/).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Unavailable', { exact: true }).first()).toBeVisible();
  await shot(page, 'equipment-incident-en.png');

  await page.getByPlaceholder('End note').fill('Temporary restoration verified by maintenance');
  await page.getByRole('button', { name: 'End downtime', exact: true }).click();
  await expect(page.getByText(/^Open downtime/)).toHaveCount(0, { timeout: 20_000 });

  // Incident workflow: triage → investigate → resolve → close.
  await page.getByRole('button', { name: 'Triaged', exact: true }).click();
  await page.getByRole('button', { name: 'Investigating', exact: true }).click();
  await page.getByRole('button', { name: 'Resolved', exact: true }).click();
  let reasonDialog = page.getByRole('dialog');
  await reasonDialog.getByLabel('Observation').fill('Bearing replaced and vibration rechecked');
  await reasonDialog.getByRole('button', { name: 'Confirm', exact: true }).click();
  await page.getByRole('button', { name: 'Closed', exact: true }).click();
  reasonDialog = page.getByRole('dialog');
  await reasonDialog.getByLabel('Observation').fill('Incident closed after verification');
  await reasonDialog.getByRole('button', { name: 'Confirm', exact: true }).click();
  await expect(page.getByText('Closed', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('heading', { level: 1, name: 'E2E Milling Unit' })).toBeVisible({ timeout: 30_000 });
  await expect(page.getByRole('heading', { name: 'Maintenance' })).toBeVisible({ timeout: 30_000 });

  // Corrective maintenance with explicit return-to-service separation.
  await page.getByRole('button', { name: 'Create work order', exact: true }).click();
  const workOrderForm = page.locator('form').filter({ has: page.getByRole('checkbox', { name: 'Requires return-to-service decision' }) });
  await workOrderForm.getByLabel('Work order').fill('Replace spindle bearing');
  await workOrderForm.getByLabel('Kind').selectOption('Corrective');
  await workOrderForm.getByLabel('Priority').selectOption('High');
  await workOrderForm.getByRole('checkbox', { name: 'Requires return-to-service decision' }).check();
  await workOrderForm.getByRole('button', { name: 'Create work order', exact: true }).click();
  const maintenanceSection = page.locator('section', { has: page.getByRole('heading', { name: 'Maintenance' }) });
  await expect(maintenanceSection.getByText('Replace spindle bearing', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Start work', exact: true }).click();
  await page.getByRole('button', { name: 'Complete repair', exact: true }).click();
  reasonDialog = page.getByRole('dialog');
  await reasonDialog.getByLabel('Work performed').fill('Bearing replaced; run-in and vibration check completed');
  await reasonDialog.getByRole('button', { name: 'Complete repair', exact: true }).click();
  await expect(page.getByText('AwaitingReturnToService', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('awaiting-return-to-service', { exact: true })).toBeVisible();
  await shot(page, 'equipment-maintenance-en.png');

  await page.getByLabel('Decision outcome').selectOption('Approved');
  await page.getByLabel('Work order').selectOption({ index: 1 });
  await page.getByLabel('Decision reason').fill('Repair verified by authorized maintenance supervisor');
  await page.getByRole('button', { name: 'Record decision', exact: true }).click();
  await expect(page.getByText('Available', { exact: true }).first()).toBeVisible({ timeout: 20_000 });

  // Approved capability + eligibility evaluation.
  await page.getByRole('button', { name: 'Add capability', exact: true }).click();
  const capabilitySection = page.locator('section', { has: page.getByRole('heading', { name: 'Capabilities' }) });
  const capabilityForm = capabilitySection.locator('form');
  await capabilityForm.getByLabel('Operation code').fill('Milling');
  await capabilityForm.getByLabel('Source', { exact: true }).fill('Manufacturer manual section 4');
  await capabilityForm.getByRole('checkbox', { name: 'Approved' }).check();
  await capabilityForm.getByRole('button', { name: 'Add capability', exact: true }).click();
  await expect(page.getByText('Effective', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await page.locator('section', { has: page.getByRole('heading', { name: 'Capabilities' }) }).scrollIntoViewIfNeeded();
  await shot(page, 'equipment-capabilities-en.png');

  const calendar = page.locator('section', { has: page.getByRole('heading', { name: 'Availability calendar' }) });
  await calendar.scrollIntoViewIfNeeded();
  await shot(page, 'equipment-calendar-en.png');

  const eligibility = page.locator('section', { has: page.getByRole('heading', { name: 'Eligibility evaluation' }) });
  await eligibility.getByLabel('Operation code').fill('Milling');
  await eligibility.getByRole('button', { name: 'Evaluate', exact: true }).click();
  await expect(eligibility.getByText('Eligible', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-eligibility-en.png');

  // Overview + registry evidence.
  await page.goto(`/org/${seed.orgId}/equipment-center`);
  await expect(page.getByText('Total equipment', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-overview-en.png');
  await page.getByRole('button', { name: 'Equipment registry', exact: true }).click();
  await expect(page.getByText('E2E Milling Unit', { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-registry-en.png');
  const registrySection = page.locator('section', { has: page.getByRole('heading', { name: 'Equipment registry' }) });
  await registrySection.getByLabel('Search').fill('E2E Milling');
  await registrySection.getByRole('button', { name: 'Apply filters' }).click();
  await expect(page.getByText('E2E Milling Unit', { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-registry-filter-en.png');

  await page.getByRole('button', { name: 'Workcells', exact: true }).click();
  await shot(page, 'equipment-workcells-en.png');
  await page.getByRole('button', { name: 'Maintenance', exact: true }).click();
  await expect(page.getByText('Replace spindle bearing', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-maintenance-queue-en.png');
  await page.getByRole('button', { name: 'Incidents & downtime', exact: true }).click();
  await expect(page.getByText(/Spindle/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-incidents-queue-en.png');
  await page.getByRole('button', { name: 'Usage', exact: true }).click();
  await expect(page.getByText(/Actual equipment usage is not recorded/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-usage-en.png');
  await page.getByRole('button', { name: 'Analytics', exact: true }).click();
  await expect(page.getByText('Operational analytics', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-analytics-en.png');

  // Tablet workspace.
  await page.setViewportSize({ width: 834, height: 1112 });
  await page.goto(`/org/${seed.orgId}/equipment-center?tab=maintenance`);
  await expect(page.getByText('Replace spindle bearing', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-tablet-technician-en.png');
  await page.goto(`/org/${seed.orgId}/equipment-center`);
  await page.getByRole('button', { name: 'Equipment registry', exact: true }).click();
  await page.getByText('E2E Milling Unit', { exact: true }).filter({ visible: true }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'E2E Milling Unit' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-tablet-en.png');

  // Persian RTL registry + detail.
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.goto(`/org/${seed.orgId}/equipment-center`);
  await expect(page.getByRole('heading', { level: 1, name: 'مرکز هوشمندی تجهیزات' })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'فهرست تجهیزات' }).click();
  await expect(page.getByText('E2E Milling Unit', { exact: true }).filter({ visible: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-registry-fa.png');
  await page.getByText('E2E Milling Unit', { exact: true }).filter({ visible: true }).first().click();
  await expect(page.getByRole('heading', { level: 1, name: 'E2E Milling Unit' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-detail-fa.png');
});

test('mp32 evidence: calibration review and failed-result restriction', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp32cal-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const branch = await (await request.post(`${API}/orgs/${seed.orgId}/branches`, {
    headers: auth, data: { name: `Cal Branch ${Date.now()}` },
  })).json() as { branchId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/equipment-center/equipment`, {
    headers: auth,
    data: {
      name: 'E2E CMM Instrument', model: 'CMM 1', serial: `CMM-${String(Date.now()).slice(-8)}`,
      location: 'Metrology Room', branchId: branch.branchId, category: 'Measurement',
      manufacturer: 'Manufacturer', assetTag: null, criticality: 'High',
      calibrationApplicability: 'Required', requiresReturnToService: false,
      vendor: null, warrantyEndDate: null, reason: 'Calibration evidence setup',
    },
  })).json() as { equipmentId: string };
  expect((await request.post(`${API}/orgs/${seed.orgId}/equipment-center/equipment/${created.equipmentId}/commission`, {
    headers: auth, data: { note: 'Metrology installation confirmed' },
  })).status()).toBe(200);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/equipment-center/${created.equipmentId}`);
  await expect(page.getByRole('heading', { level: 1, name: 'E2E CMM Instrument' })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('calibration-missing', { exact: true })).toBeVisible();
  await shot(page, 'equipment-restricted-en.png');

  async function recordCalibration(result: 'Passed' | 'Failed') {
    await page.getByRole('button', { name: 'Record calibration', exact: true }).click();
    const form = page.locator('form').filter({ has: page.getByLabel('Performed by') });
    await form.getByLabel('Result').selectOption(result);
    await form.getByLabel('Performed at').fill(new Date(Date.now() + (result === 'Failed' ? 60_000 : 0)).toISOString().slice(0, 16));
    await form.getByLabel('Performed by').fill('External Metrology Ltd');
    await form.getByLabel('Provider').fill('External Metrology Ltd');
    await form.getByLabel('Certificate reference').fill(`CERT-${result}-${Date.now()}`);
    const due = new Date(Date.now() + 180 * 86400_000).toISOString().slice(0, 10);
    await form.getByLabel('Due at').fill(due);
    await form.getByLabel('Acceptance criteria reference').fill('Provider certificate criteria');
    await form.getByRole('button', { name: 'Record calibration', exact: true }).click();
    await expect(page.getByRole('button', { name: 'Approve calibration', exact: true }).first()).toBeVisible({ timeout: 20_000 });
    await page.getByRole('button', { name: 'Approve calibration', exact: true }).first().click();
  }

  await recordCalibration('Passed');
  await expect(page.getByText('Available', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-calibration-en.png');

  await recordCalibration('Failed');
  await expect(page.getByText('Unavailable', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('calibration-failed', { exact: true })).toBeVisible();
  await shot(page, 'equipment-calibration-failure-en.png');

  await page.goto(`/org/${seed.orgId}/equipment-center?tab=calibration`);
  await expect(page.getByText(/E2E CMM Instrument/).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'equipment-calibration-center-en.png');
});
