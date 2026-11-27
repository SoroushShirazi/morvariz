// Phase 7: schedule trigger params are editable in the builder (P0 fix).
// Creates a schedule.daily automation WITHOUT time/timezone, proves the
// backend rejects it, then proves the UI exposes time/timezone inputs,
// saving with params makes validation pass. Isolated E2E stack only.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

async function createScheduleAutomation(request: import('@playwright/test').APIRequestContext, orgId: string, token: string) {
  const graph = {
    nodes: [
      { id: 'trigger', type: 'trigger', key: 'schedule.daily', config: { triggerKey: 'schedule.daily' }, x: 24, y: 140 },
      { id: 'action-1', type: 'action', key: 'notification.send', config: { actionKey: 'notification.send', recipientMembershipId: '{{actor.membershipId}}', eventType: 'review-requested', category: 'production' }, x: 224, y: 140 },
      { id: 'end', type: 'end', key: null, config: {}, x: 424, y: 140 },
    ],
    edges: [
      { id: 'e1', from: 'trigger', to: 'action-1' },
      { id: 'e2', from: 'action-1', to: 'end' },
    ],
  };
  const res = await request.post(`${API}/orgs/${orgId}/automations`, {
    data: { name: 'Schedule probe', description: 'phase7 schedule params', category: 'Notifications', branchId: null, triggerKey: 'schedule.daily', graph },
    headers: { Authorization: `Bearer ${token}` },
  });
  expect(res.ok(), `create automation → ${res.status()}`).toBeTruthy();
  const body = (await res.json()) as { definition: { automationId: string } };
  return body.definition.automationId as string;
}

test('schedule.daily trigger exposes time/timezone and validates', async ({ page, request }) => {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(String(e)));
  const seed = await seedOrg(request, `sched7-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
  const automationId = await createScheduleAutomation(request, seed.orgId, token);

  const invalid = await request.post(`${API}/orgs/${seed.orgId}/automations/${automationId}/validate`, {
    headers: { Authorization: `Bearer ${token}` },
  });
  expect(invalid.ok()).toBeTruthy();
  const invalidBody = (await invalid.json()) as { valid: boolean; issues: { code: string }[] };
  expect(invalidBody.valid).toBe(false);
  expect(invalidBody.issues.map((i) => i.code)).toEqual(expect.arrayContaining(['schedule.time', 'schedule.timezone']));

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/automations/${automationId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  const timeInput = page.getByLabel('Run time (HH:mm)');
  const tzInput = page.getByLabel('Time zone (IANA)');
  await expect(timeInput).toBeVisible({ timeout: 20000 });
  await expect(tzInput).toBeVisible();

  await timeInput.fill('08:30');
  await tzInput.fill('UTC');
  await page.getByRole('button', { name: 'Save draft' }).click();
  await expect(page.getByText('Saved', { exact: true })).toBeVisible({ timeout: 20000 });

  await page.getByRole('button', { name: 'Validate' }).click();
  await expect(page.getByText('Graph is valid')).toBeVisible({ timeout: 20000 });

  expect(errors, 'console pageerrors').toEqual([]);
});
