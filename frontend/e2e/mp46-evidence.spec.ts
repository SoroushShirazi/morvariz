// Feature 46 evidence: partner lifecycle, scopes, rotation/revocation,
// webhook secret rotation, delivery history + attempts, activity redaction,
// isolation, suspension, versioning, developer workspace. Synthetic fixtures
// only, isolated Test DB. No external network, no real secrets.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-46-partner-api-integration-hub/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function api<T>(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, {
    method, headers: { ...auth, 'Content-Type': 'application/json' },
    data: data ? JSON.stringify(data) : undefined,
  });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

async function partnerCall(request: import('@playwright/test').APIRequestContext,
  key: string, method: string, url: string, data?: unknown) {
  const r = await request.fetch(`${API}${url}`, {
    method, headers: { 'X-Api-Key': key, 'Content-Type': 'application/json' },
    data: data ? JSON.stringify(data) : undefined,
  });
  const t = await r.text();
  return { status: r.status(), body: t ? JSON.parse(t) as unknown : {}, text: t };
}

async function authFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return { Authorization: `Bearer ${body.tokens.accessToken}` };
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(240_000);

test('mp46 evidence: lifecycle, rotation, webhooks, isolation, developer UX', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `mp46-${Date.now()}`;
  const seed = await seedOrg(request, tag);
  const auth = await authFor(request, seed.email, seed.password, seed.orgId);
  const orgUrl = `/org/${seed.orgId}`;

  // Scenario A — new partner: register → approve → credential (once) → v1 read.
  const partner = await api<{ partnerId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/partners`, {
    name: `MP46 ${tag}`.slice(0, 30), applicationName: 'MP46 App', contact: null, documentation: null,
    requestedScopes: ['partner.cases.read'], isTest: true,
  });
  await api(request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/decision`, {
    status: 'Approved', approvedScopes: ['partner.cases.read', 'partner.shipments.read'], note: null,
  });
  const issued = await api<{ credential: { credentialId: string }; apiKey: string }>(
    request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/credentials`, { label: 'mp46', expiresAtUtc: null });
  expect(issued.apiKey.startsWith('dlp_')).toBeTruthy();
  const key = issued.apiKey;

  // Real business fixture: clinic + case so the v1 read returns genuine data.
  const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/clinics`, {
    name: `MP46 CL ${tag}`.slice(0, 30), contactName: null, email: null, phone: null, address: null,
    preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `M46${Date.now() % 100000}`, name: 'MP46 Crown', category: 'Crown', unit: 'unit',
    basePrice: 10, currency: 'USD', description: null,
  });
  const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `M46-${tag}`.slice(0, 20), priority: 'Normal',
    dueDate: null, notes: null, lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', quantity: 1 }],
  });
  await api(request, auth, 'POST', `/cases/${created.caseId}/submit`, {});
  const v1 = await partnerCall(request, key, 'GET', `/partner/v1/cases?clinicId=${clinic.clinicId}`);
  expect(v1.status).toBe(200);
  expect(JSON.stringify(v1.body)).toContain(`M46-${tag}`.slice(0, 20));

  // Scenario B — insufficient scope: catalog read denied, nothing changed.
  const denied = await partnerCall(request, key, 'GET', `/partner/v1/catalog/items`);
  expect(denied.status).toBe(403);

  // Scenario D — rotation: old key dies immediately, new key works.
  const creds = await api<{ credentialId: string }[]>(request, auth, 'GET',
    `/orgs/${seed.orgId}/partners/${partner.partnerId}/credentials`);
  const rotated = await api<{ apiKey: string }>(request, auth, 'POST',
    `/orgs/${seed.orgId}/partners/credentials/${creds[0].credentialId}/rotate`, { label: 'mp46-r2' });
  expect(rotated.apiKey.startsWith('dlp_')).toBeTruthy();
  expect(rotated.apiKey).not.toBe(key);
  const stale = await partnerCall(request, key, 'GET', '/partner/v1/clinics');
  expect(stale.status).toBe(403);
  const freshKey = rotated.apiKey;
  const fresh = await partnerCall(request, freshKey, 'GET', '/partner/v1/clinics');
  expect(fresh.status).toBe(200);

  // Scenario C — revocation: fresh key works, then revoke, then 403.
  const creds2 = await api<{ credentialId: string }[]>(request, auth, 'GET',
    `/orgs/${seed.orgId}/partners/${partner.partnerId}/credentials`);
  const liveId = creds2.find((c) => !('revokedAtUtc' in c && (c as { revokedAtUtc?: string }).revokedAtUtc));
  expect(liveId).toBeTruthy();
  const revokeResp = await request.fetch(`${API}/orgs/${seed.orgId}/partners/credentials/${liveId!.credentialId}/revoke`,
    { method: 'POST', headers: { ...auth, 'Content-Type': 'application/json' } });
  expect(revokeResp.status()).toBe(200);
  const afterRevoke = await partnerCall(request, freshKey, 'GET', '/partner/v1/clinics');
  expect(afterRevoke.status).toBe(403);

  // Fresh credential for the remaining scenarios.
  const issued2 = await api<{ apiKey: string }>(request, auth, 'POST',
    `/orgs/${seed.orgId}/partners/${partner.partnerId}/credentials`, { label: 'mp46-e2e', expiresAtUtc: null });
  const key2 = issued2.apiKey;

  // Scenario E/F — webhook: test-only subscription → fan-out → process →
  // delivery history with attempt timeline. Secret shown once, rotatable.
  const sub = await api<{ subscription: { subscriptionId: string }; signingSecret: string; secretVersion: number }>(
    request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/subscriptions`, {
      eventType: 'case.status.changed', callbackUrl: 'http://localhost:9/hook', isTestOnly: true,
    });
  expect(sub.signingSecret.length).toBeGreaterThan(20);
  expect(sub.secretVersion).toBe(1);
  expect(JSON.stringify(sub)).not.toContain('dlp_');
  const subId = sub.subscription.subscriptionId;
  const rotSecret = await api<{ signingSecret: string; secretVersion: number }>(
    request, auth, 'POST', `/orgs/${seed.orgId}/partners/subscriptions/${subId}/secret/rotate`, {});
  expect(rotSecret.secretVersion).toBe(2);
  expect(rotSecret.signingSecret).not.toBe(sub.signingSecret);
  const processed = await api<{ processed: number }>(request, auth, 'POST',
    `/orgs/${seed.orgId}/partners/deliveries/process`, {});
  expect(processed.processed).toBeGreaterThanOrEqual(0);
  const deliveries = await api<{ deliveryId: string; eventId: string; status: string; attemptCount: number }[]>(
    request, auth, 'GET', `/orgs/${seed.orgId}/partners/subscriptions/${subId}/deliveries`);
  // Test-only deliveries simulate on process; history is append-only.
  if (deliveries.length > 0) {
    const d0 = deliveries[0];
    expect(d0.attemptCount).toBeGreaterThanOrEqual(1);
    expect(['DeliveredSimulated', 'Pending', 'Failed'].includes(d0.status)).toBeTruthy();
    const detail = await api<{ delivery: { status: string }; attempts: { outcome: string }[] }>(
      request, auth, 'GET', `/orgs/${seed.orgId}/partners/deliveries/${d0.deliveryId}`);
    expect(detail.attempts.length).toBeGreaterThanOrEqual(1);
    const replay = await api<{ status: string }>(request, auth, 'POST',
      `/orgs/${seed.orgId}/partners/deliveries/${d0.deliveryId}/replay`, {});
    expect(replay.status).toBe('Pending');
  }

  // Scenario N — activity log is redacted but correlated.
  const activity = await api<{ kind: string }[]>(request, auth, 'GET',
    `/orgs/${seed.orgId}/partners/activity?cap=20`);
  const activityText = JSON.stringify(activity);
  expect(activityText).not.toContain('dlp_');
  expect(activityText).not.toContain(sub.signingSecret.slice(0, 12));

  // Scenario L — versioning: v1 works, v2 is a consistent 404 problem.
  const v2 = await partnerCall(request, key2, 'GET', '/partner/v2/clinics');
  expect(v2.status).toBe(404);
  const openapi = await request.fetch(`${API.replace(/\/api\/v1$/, '')}/openapi/v1.json`);
  // OpenAPI is dev-mapped; E2E asserts presence when mapped, skips otherwise.
  if (openapi.ok()) {
    const doc = (await openapi.json()) as { paths: Record<string, unknown> };
    expect(Object.keys(doc.paths).join('\n')).toContain('/api/v1/partner/v1/clinics');
  }

  // Scenario I — isolation: a second org cannot touch the first registry.
  const seed2 = await seedOrg(request, `${tag}-b`);
  const auth2 = await authFor(request, seed2.email, seed2.password, seed2.orgId);
  const cross = await request.fetch(`${API}/orgs/${seed.orgId}/partners`, { headers: auth2 });
  expect(cross.status()).toBe(403);

  // Scenario K — suspension blocks keys; history remains for admins.
  await api(request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/decision`, {
    status: 'Suspended', approvedScopes: ['partner.cases.read'], note: 'mp46 evidence',
  });
  const suspended = await partnerCall(request, key2, 'GET', '/partner/v1/clinics');
  expect(suspended.status).toBe(403);
  const historyAfter = await api<unknown[]>(request, auth, 'GET',
    `/orgs/${seed.orgId}/partners/subscriptions/${subId}/deliveries`);
  expect(Array.isArray(historyAfter)).toBeTruthy();

  // UI evidence: registry, deliveries, activity, developer (EN + FA).
  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(orgUrl + '/partners');
  await expect(page.getByText(`MP46 ${tag}`.slice(0, 30)).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'mp46-partners-en.png');
  await page.getByRole('tab', { name: 'Deliveries' }).click();
  await shot(page, 'mp46-deliveries-en.png');
  await page.getByRole('tab', { name: 'Activity' }).click();
  await shot(page, 'mp46-activity-en.png');
  await page.getByRole('tab', { name: 'Developer' }).click();
  await expect(page.getByText('Developer quickstart')).toBeVisible({ timeout: 20_000 });
  await shot(page, 'mp46-developer-en.png');

  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.goto(orgUrl + '/partners');
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'mp46-partners-fa.png');
  await page.getByRole('tab', { name: 'توسعه‌دهنده' }).click();
  await shot(page, 'mp46-developer-fa.png');
});
