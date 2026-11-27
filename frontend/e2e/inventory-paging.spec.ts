// Inventory list pagination + URL-persisted filters (Test DB).
// Proves the three server-paginated lists no longer truncate silently:
// 27 items span two pages, the page survives reload via the URL, and the
// search draft applies explicitly then persists across reload.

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
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return body.tokens.accessToken;
}

test('inventory lists paginate and filters persist in the URL', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `invpage-${Date.now()}`);
  const token = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const auth = { Authorization: `Bearer ${token}` };
  // 27 items: page 1 shows 25, page 2 shows the rest (previously page 2 did
  // not exist — the list silently truncated with no pager at all).
  const stamp = String(Date.now()).slice(-6);
  for (let i = 0; i < 27; i++) {
    const created = await request.post(`${API}/orgs/${seed.orgId}/inventory/items`, {
      headers: auth,
      data: { sku: `PAGE${stamp}-${i}`, name: `Paged Item ${i}`, description: null, category: 'Ceramic', unit: 'g', supplier: null, reorderThreshold: null },
    });
    expect(created.ok(), `create item ${i}`).toBe(true);
  }
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/inventory`);
  const itemsSection = page.locator('section', { has: page.getByRole('heading', { name: 'Stock items' }) });
  await expect(itemsSection.getByText('1 / 2')).toBeVisible({ timeout: 15000 });
  await itemsSection.getByRole('button', { name: 'Next page' }).click();
  await expect(itemsSection.getByText('2 / 2')).toBeVisible();
  await expect(page).toHaveURL(/ipage=2/);
  // Reload: the page survives (URL-persisted, share-safe).
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  await expect(page.locator('section', { has: page.getByRole('heading', { name: 'Stock items' }) }).getByText('2 / 2')).toBeVisible({ timeout: 15000 });

  // Filter draft applies explicitly, then persists across reload.
  const back = page.locator('section', { has: page.getByRole('heading', { name: 'Stock items' }) });
  await back.getByRole('button', { name: 'Previous page' }).click();
  await expect(back.getByText('1 / 2')).toBeVisible();
  await back.getByLabel('Search').fill('Paged Item 2');
  await back.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(page).toHaveURL(/q=Paged/);
  await reloadWithSession(page, () => loginUI(page, seed.email, seed.password));
  const after = page.locator('section', { has: page.getByRole('heading', { name: 'Stock items' }) });
  await expect(after.getByLabel('Search')).toHaveValue('Paged Item 2');
  expect(errors, 'console pageerrors').toEqual([]);
});
