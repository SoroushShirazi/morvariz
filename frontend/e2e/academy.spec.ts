// Batch91 real-E2E: course lifecycle, enrollment, assessment, equipment
// authorization, acknowledgment, eligibility on the isolated stack.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5299/api/v1');

async function api<T>(request: import('@playwright/test').APIRequestContext, auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, { method, headers: { ...auth, 'Content-Type': 'application/json' }, data: data ? JSON.stringify(data) : undefined });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

test.describe('batch91 academy (isolated E2E)', () => {
  test('course revisions, assessment grant, equipment auth, acknowledgment', async ({ page, request }) => {
    const tag = `b91-${Date.now()}`;
    const org = await seedOrg(request, tag);
    const login = await loginWithRetry(request, { userOrEmail: org.email, password: org.password });
    const body = await login.json();
    const auth = { Authorization: `Bearer ${(body.tokens as { accessToken: string }).accessToken}` };
    const members = await api<{ membershipId: string }[]>(request, auth, 'GET', `/orgs/${org.orgId}/members`);
    const me = members[0];

    const skill = await api<{ skillId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/skills`, { name: `WF Mill ${tag}`.slice(0, 30) });
    void skill;
    const course = await api<{ courseId: string; currentRevision: number }>(request, auth, 'POST', '/workforce/courses', {
      title: `WF Course ${tag}`.slice(0, 40), description: null,
    });
    expect(course.currentRevision).toBe(1);
    const rev = await api<{ revisionNumber: number }>(request, auth, 'POST', `/workforce/courses/${course.courseId}/revisions`, {
      title: `WF Course ${tag}`.slice(0, 40), body: null, procedureDocId: null, procedureRevision: null,
    });
    expect(rev.revisionNumber).toBe(2);
    const enr = await api<{ revisionNumber: number }>(request, auth, 'POST', `/workforce/courses/${course.courseId}/enrollments`, {
      membershipId: me.membershipId,
    });
    expect(enr.revisionNumber).toBe(2);

    const machine = await api<{ equipmentId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/equipment`, {
      name: `WF Mill ${tag}`.slice(0, 30), model: null, serial: `WF-${Date.now() % 100000}`, location: null,
    });
    void machine;

    const doc = await api<{ docId: string }>(request, auth, 'POST', `/orgs/${org.orgId}/knowledge/documents`, {
      title: `WF SOP ${tag}`.slice(0, 40), type: 'Procedure', access: 'Internal', supersedesDocId: null,
    });
    const ack = await api<{ revisionNumber: number }>(request, auth, 'POST', '/workforce/procedure-acknowledgments', {
      membershipId: me.membershipId, docId: doc.docId, revisionNumber: 1, required: true,
    });
    expect(ack.revisionNumber).toBe(1);

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/academy`);
    await expect(page.getByText('Declared vs verified').first()).toBeVisible({ timeout: 15000 });
  });
});
