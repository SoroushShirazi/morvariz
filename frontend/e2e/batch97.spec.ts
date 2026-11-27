// Batch97 executed workflow evidence (isolated E2E, synthetic data only):
// E2E-01 clinic onboarding → first order, and E2E-10 cross-tenant denial
// at the API level. Portal wizard + billing legs are covered by
// portal.spec.ts and billing-journey.spec.ts (not duplicated here).

import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { getInboxDir, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function inviteToken(
  request: import('@playwright/test').APIRequestContext,
  invitationId: string,
): Promise<string> {
  const inbox = await getInboxDir(request);
  const file = `invite-${invitationId.replace(/-/g, '')}.txt`;
  const text = await readFile(path.join(inbox, file), 'utf8');
  const match = /Accept-Token: (\S+)/.exec(text);
  if (!match) throw new Error(`No accept token in ${file}`);
  return match[1];
}

test.describe('batch97 executed workflows (isolated E2E)', () => {
  test('E2E-01 clinic onboarding to first submitted order', async ({ request }) => {
    const tag = `b97-${Date.now()}`;
    const seed = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
    const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };

    async function api<T>(method: 'GET' | 'POST', url: string, data?: unknown): Promise<T> {
      const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
      if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
      const t = await r.text();
      return (t ? JSON.parse(t) : {}) as T;
    }

    const clinicId = (await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
      name: `B97 Clinic ${Date.now() % 100000}`, contactName: 'B97 Contact', email: null, phone: null,
      address: null, preferences: null, contactConsent: true, preferredChannel: null,
    })).clinicId;
    const contact = await api<{ contactId: string }>('POST', `/clinics/${clinicId}/contacts`, {
      fullName: 'B97 Contact', category: 'General', email: null, phone: null, notes: null,
    });
    expect(contact.contactId).toBeTruthy();

    const dentistEmail = `b97-${Date.now()}@clinic.test`;
    await api('POST', `/clinics/${clinicId}/dentists`, { fullName: 'B97 Dentist', email: dentistEmail, phone: null, specialty: null });
    const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
    const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
    const invite = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
      email: dentistEmail, roleIds: [dentistRole], clinicId,
    });
    await api('POST', '/invitations/accept', {
      token: await inviteToken(request, invite.invitationId), userName: `b97dent${Date.now() % 100000}`, password: seed.password,
    });

    const itemId = (await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
      code: `B97${Date.now() % 100000}`, name: 'B97 Crown', category: 'Crown',
      unit: 'unit', basePrice: 75, currency: 'USD', description: null,
    })).itemId;
    const created = await api<{ caseId: string }>('POST', `/orgs/${seed.orgId}/cases`, {
      clinicId, dentistId: null, patientRef: `B97-${Date.now() % 100000}`, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: itemId, tooth: '21', shade: 'A3', material: null, quantity: 2, notes: null }],
    });
    await api('POST', `/cases/${created.caseId}/submit`);
    const fetched = await api<{ caseNumber: string; status: string; patientRef: string }>('GET', `/cases/${created.caseId}`);
    expect(fetched.status).toBe('Submitted');
    const events = await api<unknown[]>('GET', `/cases/${created.caseId}/events`);
    expect(events.length).toBeGreaterThan(0);
  });

  test('E2E-10 tenant B is denied tenant A records (blind 403/404)', async ({ request }) => {
    const seedA = await seedOrg(request, `b97a-${Date.now()}`);
    const loginA = await loginWithRetry(request, { userOrEmail: seedA.email, password: seedA.password, organizationId: seedA.orgId });
    const authA = { Authorization: `Bearer ${((await loginA.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
    const seedB = await seedOrg(request, `b97b-${Date.now()}`);
    const loginB = await loginWithRetry(request, { userOrEmail: seedB.email, password: seedB.password, organizationId: seedB.orgId });
    const authB = { Authorization: `Bearer ${((await loginB.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };

    async function mustSucceed<T>(auth: Record<string, string>, method: 'GET' | 'POST', url: string, data?: unknown): Promise<T> {
      const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
      if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
      const t = await r.text();
      return (t ? JSON.parse(t) : {}) as T;
    }
    const clinicA = (await mustSucceed<{ clinicId: string }>(authA, 'POST', `/orgs/${seedA.orgId}/clinics`, {
      name: `B97A ${Date.now() % 100000}`, contactName: null, email: null, phone: null,
      address: null, preferences: null, contactConsent: true, preferredChannel: null,
    })).clinicId;
    await mustSucceed(authB, 'POST', `/orgs/${seedB.orgId}/saas/tenant/provision`, { displayName: null });

    for (const url of [
      `/clinics/${clinicA}`,
      `/orgs/${seedA.orgId}/saas/tenant`,
      `/orgs/${seedA.orgId}/saas/entitlements`,
    ]) {
      const r = await request.fetch(`${API}${url}`, { headers: { ...authB } });
      expect(r.ok(), `tenant B must be denied ${url}`).toBeFalsy();
      expect([401, 403, 404]).toContain(r.status());
    }
  });
});
