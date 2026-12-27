// G14-S1 equipment through the real UI + API (Test DB): registry with unique
// serials, explicit status transitions (retired terminal), maintenance orders
// with terminal closes, and the overdue section from the server date.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, pickDate, seedOrg } from './helpers';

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

test('equipment registry, transitions, maintenance and overdue', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `equip-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // Registry through the API: created Active; duplicate serial is a conflict.
  const first = (await (
    await request.post(`${API}/orgs/${seed.orgId}/equipment`, {
      headers: auth, data: { name: 'Milling Unit 1', model: 'Ceramill', serial: 'SN-001', location: 'Room A' },
    })
  ).json()) as { equipmentId: string; status: string };
  expect(first.status).toBe('Active');
  expect((await request.post(`${API}/orgs/${seed.orgId}/equipment`, {
    headers: auth, data: { name: 'Milling Unit 2', model: null, serial: 'SN-001', location: null },
  })).status()).toBe(409);
  // Unknown equipment stays a blind 404.
  expect((await request.post(`${API}/equipment/00000000-0000-0000-0000-000000000000/out-of-service`, {
    headers: auth, data: { reason: 'No such machine here' },
  })).status()).toBe(404);

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/equipment`);
  await expect(page.getByText('Milling Unit 1').first()).toBeVisible({ timeout: 15000 });

  // Registry rows (not overdue-section rows, which share the machine name)
  // are the `li` elements containing the expand button.
  const machineRow = (name: string) =>
    page.locator('li', { has: page.getByRole('button', { name }) }).first();

  // Register a second machine through the UI form.
  await page.getByLabel('Equipment name').fill('Furnace 1');
  await page.getByLabel('Serial').fill('F-100');
  await page.getByRole('button', { name: 'Register equipment' }).click();
  await expect(page.getByText('Furnace 1').first()).toBeVisible({ timeout: 15000 });

  // Batch75: server-side status + text filters share one filtered query.
  const registry = page.locator('section', { has: page.getByRole('heading', { name: 'Equipment' }) });
  await registry.getByLabel('Status').selectOption('OutOfService');
  await registry.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('Furnace 1')).toHaveCount(0);
  await registry.getByLabel('Status').selectOption('');
  await registry.getByLabel('Search').fill('F-100');
  await registry.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('Furnace 1').first()).toBeVisible();
  await expect(page.getByText('Milling Unit 1')).toHaveCount(0);
  await registry.getByLabel('Search').fill('');
  await registry.getByRole('button', { name: 'Apply' }).click();
  await expect(page.getByText('Milling Unit 1').first()).toBeVisible();

  // Take the mill out of service with a reason (dialog, no native prompt).
  const millRow = machineRow('Milling Unit 1');
  await millRow.getByRole('button', { name: 'Take out of service' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByLabel('Reason').fill('Spindle vibration');
  await dialog.getByRole('button', { name: 'Take out of service', exact: true }).click();
  await expect(millRow.getByText('Out of service', { exact: true })).toBeVisible({ timeout: 15000 });

  // Schedule overdue maintenance on the furnace, see it in the overdue section.
  const yesterday = new Date(Date.now() - 86400000).toISOString().slice(0, 10);
  const furnaceRow = machineRow('Furnace 1');
  await furnaceRow.getByRole('button', { name: /Furnace 1/ }).click();
  await furnaceRow.getByLabel('Maintenance title').fill('Replace heating element');
  await pickDate(page, furnaceRow.getByRole('button', { name: 'Due date', exact: true }), yesterday);
  await furnaceRow.getByRole('button', { name: 'Schedule maintenance' }).click();
  const overdue = page.locator('section', {
    has: page.getByRole('heading', { name: 'Overdue maintenance' }),
  });
  await expect(overdue.getByText('Replace heating element').first()).toBeVisible({ timeout: 15000 });

  // Complete it through the dialog; the overdue section goes quiet.
  await furnaceRow.getByRole('button', { name: 'Mark done' }).click();
  const doneDialog = page.getByRole('dialog');
  await expect(doneDialog).toBeVisible({ timeout: 15000 });
  await doneDialog.getByLabel('Note').fill('Element replaced and tested');
  await doneDialog.getByRole('button', { name: 'Mark done', exact: true }).click();
  await expect(furnaceRow.getByText('Done', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(overdue.getByText('Replace heating element')).toHaveCount(0);

  // Retire the mill through the confirm dialog; retired is terminal UI-side.
  await millRow.getByRole('button', { name: 'Retire' }).click();
  const retireDialog = page.getByRole('dialog');
  await expect(retireDialog).toBeVisible({ timeout: 15000 });
  await retireDialog.getByRole('button', { name: 'Retire', exact: true }).click();
  await expect(millRow.getByText('Retired', { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(millRow.getByRole('button', { name: 'Take out of service' })).toHaveCount(0);
  await expect(millRow.getByRole('button', { name: 'Return to service' })).toHaveCount(0);

  // Cross-org ids stay blind at the API.
  const other = await seedOrg(request, `equip-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/equipment/${first.equipmentId}`, { headers: otherAuth })).status()).toBe(404);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('equipment documents link and unlink through the asset library contract', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `equipdoc-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  // PNG bytes so the server-side content sniffing accepts the upload.
  const png = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const machine = (await (
    await request.post(`${API}/orgs/${seed.orgId}/equipment`, {
      headers: auth, data: { name: 'Doc Mill', model: null, serial: 'SN-DOC', location: null },
    })
  ).json()) as { equipmentId: string };
  const asset = (await (
    await request.post(`${API}/orgs/${seed.orgId}/files`, {
      headers: auth,
      multipart: { file: { name: 'manual.png', mimeType: 'image/png', buffer: png } },
    })
  ).json()) as { assetId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/equipment`);
  const row = page.locator('li', { has: page.getByRole('button', { name: /Doc Mill/ }) }).first();
  await row.getByRole('button', { name: /Doc Mill/ }).click();
  await expect(row.getByText('Documents', { exact: true })).toBeVisible({ timeout: 15000 });

  // Link an existing library file (server enforces same-org + not-deleted).
  await row.getByRole('button', { name: 'Link file' }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Search files').fill('manual');
  await dialog.getByRole('button', { name: 'Search' }).click();
  await expect(dialog.getByText('manual.png')).toBeVisible({ timeout: 15000 });
  await Promise.all([
    page.waitForResponse((r) => r.url().endsWith(`/equipment/${machine.equipmentId}/assets`) && r.request().method() === 'POST'),
    dialog.getByRole('button', { name: 'Link file' }).click(),
  ]);
  await expect(row.getByText('manual.png').first()).toBeVisible({ timeout: 15000 });
  await dialog.getByRole('button', { name: 'Cancel' }).click();

  // Unlink removes the row; the bytes stay in the library.
  await row.getByRole('button', { name: 'Unlink' }).click();
  const confirm = page.getByRole('dialog');
  await confirm.getByRole('button', { name: 'Unlink', exact: true }).click();
  await expect(row.getByText('manual.png')).toHaveCount(0);
  expect(errors, 'console pageerrors').toEqual([]);
});
