// Batch89 real-E2E: clinic contacts, notes, timeline, commercial, reorder,
// portal agreements on the isolated stack (E2E DB). Synthetic users only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch89 customer platform (isolated E2E)', () => {
  test('contacts, notes, timeline, commercial and reorder', async ({ page, request }) => {
    const tag = `b89-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };

    const clinic = await api<{ clinicId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/clinics`, {
      name: `E2E CX ${tag}`.slice(0, 40), contactName: 'Liaison', email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null,
    });

    const contact = await api<{ contactId: string }>(request, auth, 'POST', `/clinics/${clinic.clinicId}/contacts`, {
      fullName: 'Mina Finance', category: 'Finance', email: null, phone: null, notes: null,
    });
    const note = await api<{ noteId: string }>(request, auth, 'POST', `/clinics/${clinic.clinicId}/notes`, {
      caseId: null, category: 'Relationship', body: 'Prefers morning calls',
    });
    expect(note.noteId).toBeTruthy();

    const item = await api<{ itemId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/catalog/items`, {
      code: `CX${Date.now() % 100000}`, name: 'CX Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null,
    });
    const itemId = item.itemId;
    const created = await api<{ caseId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/cases`, {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `CX-${tag}`.slice(0, 20), priority: 'Normal',
      dueDate: null, notes: null, lines: [{ catalogItemId: itemId, tooth: '11', shade: 'A2', quantity: 1 }],
    });
    const reorder = await api<{ lines: { quantity: number }[]; warning: string }>(
      request, auth, 'GET', `/clinics/${clinic.clinicId}/reorder/${created.caseId}`);
    expect(reorder.lines.length).toBeGreaterThanOrEqual(1);
    expect(reorder.warning).toContain('re-entered');

    const timeline = await api<{ events: { kind: string; source: string }[] }>(
      request, auth, 'GET', `/clinics/${clinic.clinicId}/timeline`);
    expect(timeline.events.some((e) => e.kind === 'contact')).toBeTruthy();
    expect(timeline.events.some((e) => e.kind === 'order')).toBeTruthy();
    expect(timeline.events.some((e) => e.kind === 'note')).toBeTruthy();

    const commercial = await api<{ note: string; agreements: unknown[] }>(
      request, auth, 'GET', `/clinics/${clinic.clinicId}/commercial`);
    expect(commercial.note).toContain('never change');

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/clinics/${clinic.clinicId}`);
    await expect(page.getByText('Authorized contacts').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Mina Finance').filter({ visible: true }).first()).toBeVisible();
    await expect(page.getByText('Prefers morning calls').filter({ visible: true }).first()).toBeVisible();
    await expect(page.getByText('Relationship timeline').first()).toBeVisible();
  });
});
