// Phase 7: /ai/* contract — deterministic, grounded, permission-gated.
// Locks the honest shape the UI never shows: provider=local-deterministic,
// real sources, explicit limitations, human-review warning. No external model.
import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

test('ai endpoints are grounded, gated and tenant-isolated', async ({ request }) => {
  const seed = await seedOrg(request, `ai7-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
  const auth = { Authorization: `Bearer ${token}` };
  async function api(method: string, url: string, data?: unknown) {
    const r = await request.fetch(`${API}${url}`, {
      method, headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    return r;
  }

  const clinic = await (await api('POST', `/orgs/${seed.orgId}/clinics`, { name: 'AI Clinic', contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null })).json() as { clinicId: string };
  const item = await (await api('POST', `/orgs/${seed.orgId}/catalog/items`, { code: `AI${String(Date.now()).slice(-6)}`, name: 'AI Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null })).json() as { itemId: string };
  const created = await (await api('POST', `/orgs/${seed.orgId}/cases`, { clinicId: clinic.clinicId, dentistId: null, patientRef: 'ai-probe', priority: 'Normal', dueDate: null, notes: 'Probe case for AI grounding.', lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }] })).json() as { caseId: string };
  const caseId = created.caseId;
  await api('POST', `/cases/${caseId}/submit`);
  await api('POST', `/cases/${caseId}/accept`);
  const task = await (await api('POST', `/cases/${caseId}/tasks`, { title: 'AI probe task', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: null })).json() as { taskId: string };
  await api('POST', `/tasks/${task.taskId}/complete`, { reason: 'probe' });
  await api('POST', `/cases/${caseId}/inspections`, { taskId: task.taskId, verdict: 'Fail', reason: 'probe failure with documented reason' });

  for (const url of [
    `/orgs/${seed.orgId}/ai/workload-summary`,
    `/orgs/${seed.orgId}/ai/cases/${caseId}/explanation`,
    `/orgs/${seed.orgId}/ai/failures?take=5`,
    `/orgs/${seed.orgId}/ai/cases/${caseId}/qc-explanation`,
    `/orgs/${seed.orgId}/ai/cases/${caseId}/discussion-summary`,
  ]) {
    const r = await api('GET', url);
    expect(r.ok(), `GET ${url} → ${r.status()}`).toBeTruthy();
    const body = (await r.json()) as Record<string, unknown>;
    expect(body.provider).toBe('local-deterministic');
    expect(typeof body.answerMarkdown).toBe('string');
    expect((body.answerMarkdown as string).length).toBeGreaterThan(0);
    expect(Array.isArray(body.sources)).toBe(true);
    expect((body.sources as unknown[]).length).toBeGreaterThan(0);
    expect(Array.isArray(body.limitations)).toBe(true);
    expect((body.limitations as unknown[]).length).toBeGreaterThan(0);
    expect(typeof body.humanReviewWarning).toBe('string');
    expect((body.humanReviewWarning as string).length).toBeGreaterThan(0);
  }

  // Tenant isolation: a second org cannot read the first org's AI answers.
  const other = await seedOrg(request, `ai7x-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherToken = (otherLogin as { tokens: { accessToken: string } }).tokens.accessToken;
  const cross = await request.get(`${API}/orgs/${seed.orgId}/ai/workload-summary`, {
    headers: { Authorization: `Bearer ${otherToken}` },
  });
  expect(cross.status()).toBe(403);

  // Unauthenticated callers get 401, never an answer.
  const anon = await request.get(`${API}/orgs/${seed.orgId}/ai/workload-summary`);
  expect([401, 403]).toContain(anon.status());
});
