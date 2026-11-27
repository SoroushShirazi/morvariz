// Dental chart through the real UI + API: the odontogram is derived from persisted case lines.
// Proves: 52-tooth FDI catalog with Universal/Palmer notations, recorded teeth carry real
// catalog data, empty teeth are honest, notation/dentition/table switching preserves
// canonical identity, add-item persists, and the full chart page mirrors the case.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

test('odontogram reflects persisted case lines and survives reload', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `chart-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Chart Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `CH${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `CH-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [
        { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null },
        { catalogItemId: item.itemId, tooth: '36', shade: 'A3', material: null, quantity: 1, notes: null },
      ],
    },
  })).json();
  const caseId = created.caseId as string;

  // API contract: 52-tooth catalog, two teeth with lines, derived notations, case-level assets.
  const apiChart = await (await request.get(`${API}/cases/${caseId}/chart`, { headers: auth })).json();
  expect(apiChart.numberingSystem).toBe('FDI');
  expect(apiChart.teeth.length).toBe(52);
  expect(apiChart.permanentToothCount).toBe(32);
  expect(apiChart.deciduousToothCount).toBe(20);
  expect(apiChart.teethWithLines).toBe(2);
  const t11 = apiChart.teeth.find((t: { code: string }) => t.code === '11');
  expect(t11.universal).toBe('8');
  expect(t11.palmer).toBe('1┘');
  expect(apiChart.assets).toEqual([]);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  const chartSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Dental chart' }) });
  await expect(chartSection.getByRole('heading', { name: 'Dental chart' })).toBeVisible();
  await expect(chartSection.getByText('2 teeth with items')).toBeVisible();
  await expect(chartSection.getByText('2 active')).toBeVisible();

  // Recorded tooth 11 carries its real catalog item in the shared detail panel.
  await chartSection.getByRole('button', { name: /FDI 11/ }).click();
  await expect(chartSection.getByText('Zirconia Crown')).toBeVisible();
  await expect(chartSection.getByText('FDI', { exact: true }).first()).toBeVisible();
  await expect(chartSection.getByText('Upper arch').first()).toBeVisible();

  // Notation switch: Universal label 8 is the same canonical tooth (FDI 11 stays in details).
  await chartSection.getByRole('tab', { name: 'Universal' }).click();
  await expect(chartSection.getByRole('button', { name: /Universal 8/ })).toBeVisible();
  await expect(chartSection.getByText('FDI', { exact: true }).first()).toBeVisible();
  await chartSection.getByRole('tab', { name: 'FDI' }).click();
  await expect(chartSection.getByRole('button', { name: /FDI 11/ })).toBeVisible();

  // Empty tooth: an explicit "no item" state, never a fabricated finding.
  await chartSection.getByRole('button', { name: /FDI 12/ }).click();
  await expect(chartSection.getByText('No item is recorded on this tooth.')).toBeVisible();
  await expect(chartSection.getByText('Zirconia Crown')).toHaveCount(0);

  // Accessible table view shows the same authoritative data.
  await chartSection.getByRole('tab', { name: 'Table' }).click();
  await expect(chartSection.getByRole('table')).toBeVisible();
  await chartSection.getByRole('tab', { name: 'Chart' }).click();
  await expect(chartSection.getByRole('button', { name: /FDI 11/ })).toBeVisible();

  // Add a treatment item for the selected tooth (real POST /cases/{id}/lines).
  await chartSection.getByRole('button', { name: /FDI 12/ }).click();
  await page.getByRole('button', { name: 'Add item for this tooth' }).click();
  const addDialog = page.getByRole('dialog', { name: 'Add treatment item' });
  await expect(addDialog.getByLabel('Tooth')).toHaveValue('12');
  await addDialog.getByLabel('Catalog item').selectOption({ index: 1 });
  await addDialog.getByLabel('Shade').fill('A3');
  await addDialog.getByRole('button', { name: 'Save' }).click();
  await expect(addDialog).toHaveCount(0);
  await expect(chartSection.getByText('3 teeth with items')).toBeVisible();
  await chartSection.getByRole('button', { name: /FDI 12/ }).click();
  await expect(chartSection.getByText('Zirconia Crown').first()).toBeVisible();

  // Backend duplicate rule: same tooth + same catalog item is a conflict, not a second row.
  await page.getByRole('button', { name: 'Add item for this tooth' }).click();
  const dupDialog = page.getByRole('dialog', { name: 'Add treatment item' });
  await dupDialog.getByLabel('Catalog item').selectOption({ index: 1 });
  await dupDialog.getByLabel('Shade').fill('A3');
  await dupDialog.getByRole('button', { name: 'Save' }).click();
  await expect(dupDialog.getByRole('alert')).toBeVisible();
  await dupDialog.getByRole('button', { name: 'Cancel' }).click();

  // Full chart page mirrors the same persisted data with a back link.
  await page.goto(`/org/${seed.orgId}/cases/${caseId}/chart`);
  await expect(page.getByRole('heading', { name: 'Dental chart' }).first()).toBeVisible();
  await expect(page.getByText('3 teeth with items')).toBeVisible();
  const fullViewTableTab = page.getByRole('tab', { name: 'Table' });
  await fullViewTableTab.click();
  await expect(page.getByRole('table')).toBeVisible();
  const fullTableSelect = page.getByRole('button', { name: /FDI 11.*Incisor/ }).first();
  await fullTableSelect.click();
  await expect(page.getByText('Zirconia Crown').first()).toBeVisible();
  await page.getByRole('tab', { name: 'Chart' }).click();
  const fullTooth = page.getByRole('button', { name: /FDI 11.*Incisor/ }).first();
  await expect(fullTooth).toBeVisible();
  await fullTooth.scrollIntoViewIfNeeded();
  await fullTooth.click();
  await expect(page.getByText('Zirconia Crown').first()).toBeVisible();
  const back = page.getByRole('link', { name: 'Back to case' });
  await expect(back).toHaveAttribute('href', `/org/${seed.orgId}/cases/${caseId}`);
  await back.click();
  await page.waitForURL(new RegExp(`/cases/${caseId}$`));
  await expect(page.getByText('3 teeth with items')).toBeVisible();

  // Selection is a view concern only; the persisted data is identical after reload.
  await page.reload();
  await expect(page.getByText('3 teeth with items')).toBeVisible();
  await page.locator('section').filter({ has: page.getByRole('heading', { name: 'Dental chart' }) }).getByRole('button', { name: /FDI 36/ }).click();
  await expect(page.getByText('Zirconia Crown').first()).toBeVisible();
});
