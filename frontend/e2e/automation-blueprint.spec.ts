// Automation blueprint: the visualization shows the REAL persisted graph (same
// data as the canvas editor), the REAL server catalog (triggers/actions/
// templates/engine), and honest rule-based engine copy — no invented vendors,
// no external imagery. Runs against the isolated E2E stack (Test DB), never Dev.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

async function createAutomation(request: import('@playwright/test').APIRequestContext, orgId: string, token: string) {
  const graph = {
    nodes: [
      { id: 'trigger', type: 'trigger', key: 'case.created', config: { triggerKey: 'case.created' }, x: 24, y: 140 },
      { id: 'action-1', type: 'action', key: 'notification.send', config: { actionKey: 'notification.send', eventType: 'review-requested', category: 'case' }, x: 224, y: 140 },
      { id: 'end', type: 'end', key: null, config: {}, x: 424, y: 140 },
    ],
    edges: [
      { id: 'e1', from: 'trigger', to: 'action-1' },
      { id: 'e2', from: 'action-1', to: 'end' },
    ],
  };
  const res = await request.post(`${API}/orgs/${orgId}/automations`, {
    data: {
      name: 'Blueprint probe', description: 'e2e blueprint probe', category: 'Administration',
      branchId: null, triggerKey: 'case.created', graph,
    },
    headers: { Authorization: `Bearer ${token}` },
  });
  expect(res.ok(), `create automation → ${res.status()}`).toBeTruthy();
  const body = (await res.json()) as { definition: { automationId: string } };
  return body.definition.automationId as string;
}

test('blueprint visualizes the real graph with real catalog copy', async ({ page, request }) => {
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `bp-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
  const automationId = await createAutomation(request, seed.orgId, token);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/automations/${automationId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  // Switch the editor to the blueprint view.
  await page.getByTestId('auto-view-toggle').getByRole('button', { name: 'Blueprint' }).click();
  await expect(page.getByTestId('blueprint-engine')).toBeVisible();

  // Honest engine record: rule-based deterministic engine, no generative AI.
  await expect(page.getByTestId('blueprint-engine')).toContainText('deterministic-automation-v1');
  await expect(page.getByTestId('blueprint-engine')).toContainText('Rule-based');

  // The blueprint renders the same three nodes as the persisted graph,
  // once in the desktop canvas and once in the mobile stepper list.
  await expect(page.getByTestId('blueprint-node')).toHaveCount(6);
  const canvas = page.getByTestId('blueprint-canvas');
  await expect(canvas).toBeVisible();
  await expect(canvas.getByTestId('blueprint-node').first()).toContainText('Case created');
  await expect(canvas.getByTestId('blueprint-node').nth(1)).toContainText('Send in-app notification');

  // Template gallery lists exactly the server catalog (4 real templates).
  await expect(page.getByTestId('blueprint-template')).toHaveCount(4);
  await expect(page.getByTestId('blueprint-template').first()).toContainText('Notify on new case');

  // Keyboard selection syncs with the shared selection state.
  await canvas.getByTestId('blueprint-node').first().focus();
  await expect(canvas.getByTestId('blueprint-node').first()).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(canvas.getByTestId('blueprint-node').first()).toHaveAttribute('aria-pressed', 'true');

  // No external vendor imagery is ever requested.
  const external = await page.evaluate(() =>
    performance.getEntriesByType('resource').map((r) => r.name).filter((u) => /simpleicons|21st\.dev|unpkg|cdn\.jsdelivr/.test(u)),
  );
  expect(external, 'external vendor requests').toEqual([]);

  // No horizontal overflow at desktop width.
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow, 'horizontal overflow').toBeLessThanOrEqual(1);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('blueprint stepper list carries the same graph on mobile', async ({ page, request }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `bpm-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (login as { tokens: { accessToken: string } }).tokens.accessToken;
  const automationId = await createAutomation(request, seed.orgId, token);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/automations/${automationId}`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  await page.getByTestId('auto-view-toggle').getByRole('button', { name: 'Blueprint' }).click();

  // Canvas defers to the stepper list on small screens; both render the nodes.
  await expect(page.getByTestId('blueprint-canvas')).toBeHidden();
  await expect(page.getByTestId('blueprint-node')).toHaveCount(6);
  await expect(page.getByTestId('blueprint-engine')).toContainText('deterministic-automation-v1');
  await expect(page.getByTestId('blueprint-template')).toHaveCount(4);

  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow, 'horizontal overflow').toBeLessThanOrEqual(1);
  expect(errors, 'console pageerrors').toEqual([]);
});
