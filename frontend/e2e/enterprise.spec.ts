// Batch88 real-E2E: enterprise platform on the isolated stack (E2E DB).
// Synthetic users only (e2e-*-tag); never touches Dev or shared Test.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch88 enterprise platform (isolated E2E)', () => {
  test('branches, workcells, lot-preserving transfer and overview', async ({ page, request }) => {
    const tag = `b88-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const token = body.tokens.accessToken as string;
    const auth = { Authorization: `Bearer ${token}` };

    const branch = await api<{ branchId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/branches`, { name: `E2E HQ ${tag}` });
    const updated = await api<{ code: string }>(request, auth, 'PUT', `/orgs/${org.orgId}/branches/${branch.branchId}`, {
      name: `E2E HQ ${tag}`, code: `E88-${Date.now() % 100000}`, contactName: null, phone: null, address: null,
    });
    expect(updated.code).toBeTruthy();

    const cell = await api<{ workcellId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/enterprise/workcells`, {
      name: `E2E Cell ${tag}`, code: null, category: 'Milling', branchId: branch.branchId,
    });
    const machine = await api<{ equipmentId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/equipment`, {
      name: `E2E Mill ${tag}`, model: 'DWX', serial: `E88-${tag}`.slice(0, 20), location: 'Cell A',
    });
    const link = await request.post(`${API}/enterprise/workcells/${cell.workcellId}/equipment`, {
      headers: auth, data: { equipmentId: machine.equipmentId },
    });
    expect(link.ok()).toBeTruthy();

    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/items`, {
      sku: `E88-${Date.now() % 1000000}`, name: 'E2E Blank', description: null, category: 'Ceramic', unit: 'pc',
      supplier: null, reorderThreshold: null, manufacturer: null, manufacturerProductCode: null,
    });
    const from = await api<{ locationId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/locations/full`, {
      name: `E2E Shelf A ${tag}`.slice(0, 40), code: null, branchId: branch.branchId,
    });
    const to = await api<{ locationId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/locations/full`, {
      name: `E2E Shelf B ${tag}`.slice(0, 40), code: null, branchId: branch.branchId,
    });
    await api(request, auth, 'POST', `/orgs/${org.orgId}/inventory/receipts`, {
      itemId: item.itemId, locationId: from.locationId, quantity: 10, unit: 'pc', lot: 'LOT-E88', unitCost: null, currency: null, reference: null, opKey: `e88r-${tag}`.slice(0, 40), expiryDate: null,
    });
    const moved = await api<{ out: { lot: string }; in: { lot: string } }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/transfers`, {
      itemId: item.itemId, fromLocationId: from.locationId, toLocationId: to.locationId, quantity: 4, opKey: `e88t-${tag}`.slice(0, 40), lot: 'LOT-E88',
    });
    expect(moved.out.lot).toBe('LOT-E88');
    expect(moved.in.lot).toBe('LOT-E88');

    const overview = await api<{ branches: { name: string }[]; financeNote: string }>(request, auth, 'GET', `/orgs/${org.orgId}/enterprise/overview`);
    expect(overview.branches.length).toBeGreaterThanOrEqual(1);
    expect(overview.financeNote).toContain('never converted');

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/enterprise`);
    await expect(page.getByRole('tab', { name: 'Overview' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText(`E2E HQ ${tag}`).first()).toBeVisible({ timeout: 15000 });
  });
});
