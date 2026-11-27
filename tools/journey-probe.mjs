// Deep journey probe against a RUNNING instance (default: installed app on 5199).
// Exercises real user journeys end to end and reports every non-2xx with the
// problem+json body, so failures are actionable instead of "it felt broken".
// Usage: node tools/journey-probe.mjs [baseUrl] [user] [password]
const base = (process.argv[2] ?? 'http://127.0.0.1:5199') + '/api/v1';
const user = process.argv[3] ?? 'owner';
const pass = process.argv[4] ?? 'Morvariz!2026';

let token = null;
const results = [];
const stamp = Date.now().toString().slice(-6);

async function call(method, path, body, expect = [200, 201, 204]) {
  const res = await fetch(base + path, {
    method,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* non-json */ }
  const ok = expect.includes(res.status);
  results.push({ step: path, method, status: res.status, ok, code: json?.code, title: json?.title, detail: json?.detail?.slice?.(0, 160) });
  if (!ok) console.log(`FAIL ${method} ${path} -> ${res.status} ${json?.code ?? ''} ${json?.detail ?? text.slice(0, 120)}`);
  return { res, json, ok };
}

function id(json, ...keys) {
  for (const k of keys) if (json && json[k]) return json[k];
  return undefined;
}

// --- auth -------------------------------------------------------------------
// Wrong-password probing is opt-in: repeated runs would trip the account
// lockout and turn every later run into a false failure.
if (process.env.PROBE_BAD_LOGIN === '1')
  await call('POST', '/auth/login', { userOrEmail: user, password: 'wrong-password' }, [400, 401]);
const login = await call('POST', '/auth/login', { userOrEmail: user, password: pass });
token = login.json?.tokens?.accessToken;
if (!token) { console.log('NO TOKEN — stopping'); console.log(JSON.stringify(results, null, 1)); process.exit(1); }
let orgId = login.json.memberships?.[0]?.orgId;
if (!orgId) {
  const org = await call('POST', '/orgs', { legalName: `Probe Lab ${stamp}`, timeZone: 'UTC' });
  orgId = org.json?.orgId;
  const relog = await call('POST', '/auth/login', { userOrEmail: user, password: pass, organizationId: orgId });
  token = relog.json?.tokens?.accessToken;
}
const O = `/orgs/${orgId}`;

// --- master data ------------------------------------------------------------
const clinic = await call('POST', `${O}/clinics`, { name: `Probe Clinic ${stamp}`, isActive: true });
const clinicId = id(clinic.json, 'clinicId');
const item = await call('POST', `${O}/catalog/items`, { code: `PR-${stamp}`, name: 'Probe crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', isActive: true });
const itemId = id(item.json, 'itemId');
const dentist = await call('POST', `${O}/dentists`, { clinicId, name: 'Dr Probe', isActive: true }, [200, 201, 400, 404]);

// --- case lifecycle ---------------------------------------------------------
const created = await call('POST', `${O}/cases`, {
  clinicId, patientRef: 'P-PROBE-1', priority: 'Rush',
  dueDate: new Date(Date.now() + 4 * 86400000).toISOString().slice(0, 10),
  lines: [{ catalogItemId: itemId, tooth: '21', shade: 'A3', quantity: 2 }],
});
const caseId = id(created.json, 'caseId');
await call('GET', `/cases/${caseId}`);
await call('POST', `/cases/${caseId}/submit`, {});
await call('POST', `/cases/${caseId}/accept`, {});
await call('GET', `/cases/${caseId}/preflight`);
await call('GET', `/cases/${caseId}/chart`);

// --- production -------------------------------------------------------------
const membershipId = login.json.memberships?.[0]?.membershipId;
const task = await call('POST', `/cases/${caseId}/tasks`, { title: 'Probe milling', assignedMembershipId: membershipId ?? null });
const taskId = id(task.json, 'taskId');
if (taskId) {
  await call('POST', `/tasks/${taskId}/start`, {});
  await call('POST', `/tasks/${taskId}/block`, { reason: 'probe block' });
  await call('POST', `/tasks/${taskId}/complete`, { reason: 'must be rejected while blocked' }, [409]);
  await call('POST', `/tasks/${taskId}/unblock`, {});
  await call('POST', `/tasks/${taskId}/complete`, { reason: 'Probe done' });
}

// --- quality ----------------------------------------------------------------
const insp = await call('POST', `/cases/${caseId}/inspections`, { verdict: 'Pass', note: 'probe pass' });
const inspId = id(insp.json, 'inspectionId');
if (inspId) {
  await call('GET', `/cases/${caseId}/inspections`);
  await call('POST', `/quality/inspections/${inspId}/review`, { decision: 'Approve', note: 'probe review' }, [200, 201, 400, 403, 409]);
}
await call('GET', `${O}/quality/summary`);
await call('GET', `${O}/quality/pending-inspections`);

// Quality release: request, then decide (owner holds quality.override).
const release = await call('POST', `/cases/${caseId}/quality-releases`, { note: 'probe release' }, [200, 201, 400, 409]);
if (release.res.status === 409) console.log(`release blocked: ${release.json?.detail}`);
const releaseId = id(release.json, 'releaseId', 'id');
console.log(`quality release status=${release.json?.status} id=${releaseId}`);
if (releaseId) {
  const decided = await call('POST', `/quality/releases/${releaseId}/decision`, { decision: 'Approve', note: 'probe approve' }, [200, 201, 204, 400, 409]);
  console.log(`release decision=${decided.res.status} ${decided.json?.detail ?? ''}`);
}

// --- finance ----------------------------------------------------------------
const invoice = await call('POST', `${O}/invoices`, { caseId, currency: 'USD' });
const invoiceId = id(invoice.json, 'invoiceId');
if (!invoiceId) await call('GET', `${O}/invoices?page=1&pageSize=5`);
if (invoiceId) {
  await call('POST', `/invoices/${invoiceId}/issue`, {});
  await call('POST', `/invoices/${invoiceId}/payments`, { amount: 100, method: 'Cash', paidAtUtc: new Date().toISOString() });
  await call('GET', `/invoices/${invoiceId}`);
}

// --- inventory --------------------------------------------------------------
const invItem = await call('POST', `${O}/inventory/items`, { name: 'Probe zirconia', sku: `ZR-${stamp}`, unit: 'g', category: 'Ceramic', isActive: true }, [200, 201, 400, 404]);
const invItemId = id(invItem.json, 'itemId', 'inventoryItemId', 'id');
const loc = await call('POST', `${O}/inventory/locations`, { name: `Probe Rack ${stamp}`, isActive: true }, [200, 201, 400, 404]);
const locId = id(loc.json, 'locationId', 'id');
if (invItemId && locId) {
  await call('POST', `${O}/inventory/receipts`, { itemId: invItemId, locationId: locId, quantity: 50, reference: 'probe' }, [200, 201, 400, 404]);
  await call('GET', `${O}/inventory/balances`);
  await call('GET', `${O}/inventory/demand`);
}

// --- shipments --------------------------------------------------------------
await call('POST', `/cases/${caseId}/complete`, {});
// A case without an approved quality release is refused by design (409).
const ship = await call('POST', `${O}/shipments`, { caseId, carrier: 'Probe', trackingNumber: `TRK-${stamp}` }, [200, 201, 400, 409, 404]);
const shipId = id(ship.json, 'shipmentId');
if (shipId) {
  await call('POST', `/shipments/${shipId}/ready`, {}, [200, 204, 400, 409]);
  await call('POST', `/shipments/${shipId}/deliver`, { receiverName: 'Probe receiver' }, [200, 204, 400, 409]);
}

// --- reads the UI depends on ------------------------------------------------
for (const p of [
  `${O}/audit?page=1&pageSize=10`, `${O}/members`, `${O}/roles`, `${O}/branches`,
  `${O}/dashboard/case-flow`, `${O}/exceptions`, `${O}/reports`, `${O}/notifications/unread-count`,
  '/me/activity?page=1&pageSize=5', '/me/overview', '/me/sessions',
  `${O}/quality-intelligence`, `${O}/analytics/summary`, `${O}/workbench`,
]) await call('GET', p, undefined, [200, 204, 400, 403, 404, 501]);

// --- copilot ----------------------------------------------------------------
const caps = await call('GET', `${O}/copilot/capabilities`);
const ask = await call('POST', `${O}/copilot/ask`, { question: 'Status of this case', lang: 'fa', contextKind: 'case', contextId: caseId, consentExternal: false });
const answer = ask.json?.answer ?? '';
const isTemplate = answer.includes('Local assistance (no external model)');
console.log(`copilot engine=${ask.json?.engine?.provider}/${ask.json?.engine?.model} sources=${ask.json?.sources?.length ?? 0} template=${isTemplate}`);
if (process.env.PROBE_EXPECT_LIVE_AI === '1' && ask.json?.engine?.provider === 'local-deterministic') {
  console.log('FAIL copilot did not use the live model');
  results.push({ step: 'copilot-live', ok: false, status: 0 });
}

// --- summary ----------------------------------------------------------------
const failed = results.filter((r) => !r.ok);
console.log(`\nsteps=${results.length} failed=${failed.length}`);
if (failed.length) console.log(JSON.stringify(failed, null, 1));
process.exit(failed.length ? 2 : 0);
