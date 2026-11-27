// Feature 46 performance measurement against the real API (Test DB only).
// Small local dataset; records observed latency and payload sizes, no SLA.

import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

test.setTimeout(180_000);

test('mp46 performance: registry, credentials, webhooks, history, activity', async ({ request }) => {
  const seed = await seedOrg(request, `mp46perf-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const auth = {
    Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}`,
  };
  const org = seed.orgId;

  async function time(label: string, path: string, method = 'GET', data?: unknown) {
    const started = Date.now();
    const response = await request.fetch(`${API}${path}`, { method, headers: auth, data });
    const elapsed = Date.now() - started;
    const body = await response.body();
    console.log(`PERF46 ${label}: status=${response.status()} ms=${elapsed} bytes=${body.length}`);
    return { status: response.status(), elapsed, bytes: body.length, body };
  }

  const partners = await time('partners-list', `/orgs/${org}/partners`);
  expect(partners.status).toBe(200);
  const reg = await time('partner-register', `/orgs/${org}/partners`, 'POST', {
    name: 'Perf Co', applicationName: 'Perf App', contact: null, documentation: null,
    requestedScopes: ['partner.cases.read'], isTest: true,
  });
  expect(reg.status).toBe(201);
  const partnerId = (JSON.parse(new TextDecoder().decode(reg.body)) as { partnerId: string }).partnerId;
  const dec = await time('partner-decision', `/orgs/${org}/partners/${partnerId}/decision`, 'POST', {
    status: 'Approved', approvedScopes: ['partner.cases.read'], note: null,
  });
  expect(dec.status).toBe(200);
  const cred = await time('credential-issue', `/orgs/${org}/partners/${partnerId}/credentials`, 'POST', {
    label: 'perf', expiresAtUtc: null,
  });
  expect(cred.status).toBe(201);
  const creds = await time('credential-list', `/orgs/${org}/partners/${partnerId}/credentials`);
  expect(creds.status).toBe(200);
  const sub = await time('subscription-create', `/orgs/${org}/partners/${partnerId}/subscriptions`, 'POST', {
    eventType: 'case.status.changed', callbackUrl: 'http://localhost:9/hook', isTestOnly: true,
  });
  expect(sub.status).toBe(201);
  const subId = (JSON.parse(new TextDecoder().decode(sub.body)) as {
    subscription: { subscriptionId: string };
  }).subscription.subscriptionId;
  const subs = await time('subscription-list', `/orgs/${org}/partners/${partnerId}/subscriptions`);
  expect(subs.status).toBe(200);
  const proc = await time('deliveries-process', `/orgs/${org}/partners/deliveries/process`, 'POST', {});
  expect(proc.status).toBe(200);
  const hist = await time('delivery-history', `/orgs/${org}/partners/subscriptions/${subId}/deliveries`);
  expect(hist.status).toBe(200);
  const act = await time('activity-search', `/orgs/${org}/partners/activity?cap=50`);
  expect(act.status).toBe(200);

  console.log('PERF46 summary dataset=1 org / 1 partner / 1 credential / 1 subscription');
});
