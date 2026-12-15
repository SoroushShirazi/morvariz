// Batch76: equipment page at 390px — no horizontal overflow, key controls
// visible and tappable. Runs against the isolated E2E stack (own ports +
// dedicated DB), never the canonical servers.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

test.use({ viewport: { width: 390, height: 844 } });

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

test('equipment registry stays usable at 390px', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `eqmob-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const machine = (await (
    await request.post(`${API}/orgs/${seed.orgId}/equipment`, {
      headers: auth, data: { name: 'Mobile Mill', model: null, serial: 'SN-MOB', location: 'Room A' },
    })
  ).json()) as { equipmentId: string };

  const yesterday = new Date(Date.now() - 86400000).toISOString().slice(0, 10);
  await request.post(`${API}/equipment/${machine.equipmentId}/maintenance`, {
    headers: auth, data: { title: 'Mobile check', notes: null, dueDate: yesterday },
  });

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/equipment`);
  await expect(page.getByText('Mobile Mill').first()).toBeVisible({ timeout: 15000 });

  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow, 'no horizontal overflow at 390px').toBeLessThanOrEqual(1);

  await expect(page.getByLabel('Status').first()).toBeVisible();
  await expect(page.getByRole('button', { name: 'Apply' }).first()).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Maintenance queue' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Schedule' })).toBeVisible();
  await expect(page.getByText('Mobile check').first()).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});
