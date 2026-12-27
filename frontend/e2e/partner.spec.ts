// Batch93 real-E2E: partner lifecycle, scoped V1 reads, subscription fan-out,
// inbound tracking callback on the isolated stack. Synthetic users only.
import { expect, test } from './error-telemetry';
import { approveQualityRelease, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

async function partnerGet<T>(request: import('@playwright/test').APIRequestContext, key: string, url: string): Promise<{ status: number; body: T }> {
  const r = await request.fetch(`${API}${url}`, { headers: { 'X-Api-Key': key } });
  const t = await r.text();
  return { status: r.status(), body: (t ? JSON.parse(t) : {}) as T };
}

test.describe('batch93 partner platform (isolated E2E)', () => {
  test('scoped v1 reads, fan-out deliveries, inbound tracking', async ({ page, request }) => {
    const tag = `b93-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const partner = await api<{ partnerId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/partners`, {
      name: `E2E PT ${tag}`.slice(0, 30), applicationName: 'E2E App', contact: null, documentation: null,
      requestedScopes: ['partner.cases.read', 'partner.shipments.read'], isTest: true,
    });
    await api(request, auth, 'POST', `/orgs/${org.orgId}/partners/${partner.partnerId}/decision`, {
      status: 'Approved', approvedScopes: ['partner.cases.read', 'partner.shipments.read'], note: null,
    });
    const issued = await api<{ credential: { credentialId: string }; apiKey: string }>(
      request, auth, 'POST', `/orgs/${org.orgId}/partners/${partner.partnerId}/credentials`, { label: 'e2e', expiresAtUtc: null });
    const key = issued.apiKey;
    expect(key.startsWith('dlp_')).toBeTruthy();

    await api(request, auth, 'POST', `/orgs/${org.orgId}/partners/${partner.partnerId}/subscriptions`, {
      eventType: 'prescription.submitted', callbackUrl: 'http://localhost:9/hook', isTestOnly: true,
    });
    await api(request, auth, 'POST', `/orgs/${org.orgId}/partners/${partner.partnerId}/subscriptions`, {
      eventType: 'shipment.status.changed', callbackUrl: 'http://localhost:9/hook', isTestOnly: true,
    });

    const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/clinics`, {
      name: `E2E CL ${tag}`.slice(0, 30), contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    });
    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/catalog/items`, {
      code: `PT${Date.now() % 100000}`, name: 'E2E Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
    });
    const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PT-${tag}`.slice(0, 20), priority: 'Normal',
      dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', quantity: 1 }],
    });
    await api(request, auth, 'POST', `/cases/${created.caseId}/submit`, {});

    const cases = await partnerGet<{ caseNumber: string; patientRef: string }[]>(request, key, `/partner/v1/cases?clinicId=${clinic.clinicId}`);
    expect(cases.status).toBe(200);
    expect(cases.body.some((c) => c.patientRef === `PT-${tag}`.slice(0, 20))).toBeTruthy();

    const forbidden = await partnerGet(request, key, `/partner/v1/catalog/items`);
    expect(forbidden.status).toBe(403);

    await api(request, auth, 'POST', `/cases/${created.caseId}/accept`, {});
    await approveQualityRelease(request, auth, org.orgId, created.caseId);
    await api(request, auth, 'POST', `/cases/${created.caseId}/complete`, {});

    const draft = await api<{ shipmentId: string; shipmentNumber: string }>(request, auth, 'POST', `/orgs/${org.orgId}/shipments`, {
      caseId: created.caseId,
    });
    await api(request, auth, 'POST', `/shipments/${draft.shipmentId}/ready`, {});
    await api(request, auth, 'POST', `/shipments/${draft.shipmentId}/handover`, { method: 'CourierManual', trackingRef: null });

    const tracked = await partnerPost(request, key, '/partner/v1/callbacks/shipment-tracking', {
      shipmentNumber: draft.shipmentNumber, trackingRef: 'TRK-PT', idempotencyKey: `pt-${tag}`.slice(0, 20),
    });
    expect(tracked.status).toBe(200);

    const ship = await partnerGet<{ shipmentNumber: string; trackingRef: string; status: string }>(
      request, key, `/partner/v1/shipments/${draft.shipmentNumber}`);
    expect(ship.status).toBe(200);
    expect(ship.body.trackingRef).toBe('TRK-PT');
    expect(ship.body.status).toBe('HandedOver');

    const subs = await api<{ subscriptionId: string }[]>(request, auth, 'GET', `/orgs/${org.orgId}/partners/${partner.partnerId}/subscriptions`);
    expect(subs.length).toBe(2);
    const processed = await api<{ processed: number }>(request, auth, 'POST', `/orgs/${org.orgId}/partners/deliveries/process`, {});
    expect(processed.processed).toBeGreaterThanOrEqual(1);

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/partners`);
    await expect(page.getByText(`E2E PT ${tag}`.slice(0, 30)).first()).toBeVisible({ timeout: 15000 });
  });
});

async function partnerPost<T>(request: import('@playwright/test').APIRequestContext, key: string, url: string, data: unknown): Promise<{ status: number; body: T }> {
  const r = await request.fetch(`${API}${url}`, { method: 'POST', headers: { 'X-Api-Key': key, 'Content-Type': 'application/json' }, data: JSON.stringify(data) });
  const t = await r.text();
  return { status: r.status(), body: (t ? JSON.parse(t) : {}) as T };
}
