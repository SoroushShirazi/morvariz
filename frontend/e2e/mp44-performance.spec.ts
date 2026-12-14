// Feature 44 performance measurement against the actual API (Test DB only).
// No invented targets: this records the observed duration, payload size and
// artifact size in the current local environment. Dataset is small (one
// organization, one clinic, one case, one saved report) and is stated as such.

import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

test.setTimeout(180_000);

test('mp44 performance: execute / runs / export / list', async ({ request }) => {
  const seed = await seedOrg(request, `mp44perf-${Date.now()}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const auth = {
    Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}`,
  };
  const org = seed.orgId;
  const tag = String(Date.now() % 100000);

  const clinic = (await (await request.post(`${API}/orgs/${org}/clinics`, {
    headers: auth,
    data: {
      name: `Perf Clinic ${tag}`, contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    },
  })).json()) as { clinicId: string };
  const item = (await (await request.post(`${API}/orgs/${org}/catalog/items`, {
    headers: auth,
    data: {
      code: `PERF-${tag}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit',
      basePrice: 120, currency: 'USD', description: null,
    },
  })).json()) as { itemId: string };
  const created = (await (await request.post(`${API}/orgs/${org}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PERF-P-${tag}`, priority: 'Normal',
      dueDate: null, notes: null, branchId: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json()) as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });

  const report = (await (await request.post(`${API}/orgs/${org}/analytics/reports`, {
    headers: auth,
    data: {
      name: `Perf report ${tag}`, reportType: 'production', dimension: 'branch',
      filtersJson: JSON.stringify({ from: '2026-01-01', to: '2026-12-31' }),
    },
  })).json()) as { reportId: string };

  async function time(label: string, path: string, method = 'GET', data?: unknown) {
    const started = Date.now();
    const response = await request.fetch(`${API}${path}`, {
      method, headers: auth, data,
    });
    const elapsed = Date.now() - started;
    const body = await response.body();
    console.log(`PERF ${label}: status=${response.status()} ms=${elapsed} bytes=${body.length}`);
    return { status: response.status(), elapsed, bytes: body.length };
  }

  // Warm-up request (JIT/EF first-query cost) then three measured executions.
  await time('execute-warmup', `/orgs/${org}/analytics/reports/${report.reportId}/execute`, 'POST', {});
  const executions = [] as number[];
  for (let i = 0; i < 3; i++) {
    const r = await time(`execute-${i + 1}`, `/orgs/${org}/analytics/reports/${report.reportId}/execute`, 'POST', {});
    executions.push(r.elapsed);
    expect(r.status).toBe(200);
  }
  const runs = await time('runs', `/orgs/${org}/analytics/reports/${report.reportId}/runs`);
  expect(runs.status).toBe(200);
  const exportRun = await time('export-csv', `/orgs/${org}/analytics/reports/${report.reportId}/export?format=csv`);
  expect(exportRun.status).toBe(200);
  const list = await time('report-list', `/orgs/${org}/analytics/reports`);
  expect(list.status).toBe(200);

  console.log(`PERF summary dataset=1 org / 1 clinic / 1 case / 1 saved report / ${runs.bytes} bytes history`);
  console.log(`PERF execute median-ish samples=${JSON.stringify(executions)}`);
});
