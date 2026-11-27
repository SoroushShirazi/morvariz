// Batch90 real-E2E: supplier governance, receive-and-match with lot,
// availability, reconciliation on the isolated stack. Synthetic users only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch90 supply chain (isolated E2E)', () => {
  test('governance, mapping, receive-and-match, availability', async ({ page, request }) => {
    const tag = `b90-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const sup = await api<{ supplierId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/suppliers`, {
      name: `E2E Sup ${tag}`.slice(0, 30), contactName: null, email: null, phone: null, address: null,
    });
    const ident = await api<{ code: string }>(request, auth, 'POST', `/suppliers/${sup.supplierId}/identity`, {
      code: `ES-${Date.now() % 100000}`, category: 'Distributor',
    });
    expect(ident.code).toBeTruthy();
    const appr = await api<{ approvalStatus: string }>(request, auth, 'POST', `/suppliers/${sup.supplierId}/approval`, {
      decision: 'Approved', evidence: 'framework.pdf', scope: 'org',
    });
    expect(appr.approvalStatus).toBe('Approved');

    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/items`, {
      sku: `ES-${Date.now() % 100000}`, name: 'E2E Powder', description: null, category: 'Ceramic', unit: 'g',
      supplier: null, reorderThreshold: null, manufacturer: null, manufacturerProductCode: null,
    });
    const mapped = await api<{ supplierCode: string }>(request, auth, 'POST', `/suppliers/${sup.supplierId}/products`, {
      supplierCode: 'VEN-1', itemId: item.itemId, manufacturerId: null, description: null, orderingUnit: null,
    });
    expect(mapped.supplierCode).toBe('VEN-1');

    const loc = await api<{ locationId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/inventory/locations`, {
      name: `E2E Shelf ${tag}`.slice(0, 30),
    });
    const req = await api<{ requestId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/purchase-requests`, {
      itemId: item.itemId, quantity: 10, reason: null,
    });
    await api(request, auth, 'POST', `/purchase-requests/${req.requestId}/submit`, {});
    await api(request, auth, 'POST', `/purchase-requests/${req.requestId}/approve`, { note: null });
    const order = await api<{ orderId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/purchase-orders`, {
      supplierId: sup.supplierId, requestId: req.requestId, notes: null,
    });
    const detail = await api<{ lines: { lineId: string }[] }>(request, auth, 'GET', `/purchase-orders/${order.orderId}`);
    await api(request, auth, 'POST', `/purchase-orders/${order.orderId}/send`, {});
    const matched = await api<{ kind: string } | null>(request, auth, 'POST', `/orgs/${org.orgId}/receiving/receive-and-match`, {
      orderId: order.orderId, lineId: detail.lines[0].lineId, locationId: loc.locationId,
      receivedQty: 6, lot: 'LOT-ES', expiryDate: null, discrepancyKind: 'Short',
      discrepancyObserved: 'ordered 10, arrived 6', opKey: `es-${Date.now() % 1000000}`,
    });
    expect(matched?.kind).toBe('Short');

    const avail = await api<{ sku: string; onHand: number }[]>(request, auth, 'GET', `/orgs/${org.orgId}/material-availability`);
    expect(avail.some((a) => a.onHand >= 6)).toBeTruthy();

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/procurement?view=supply`);
    await expect(page.getByText('Material availability').first()).toBeVisible({ timeout: 15000 });
  });
});
