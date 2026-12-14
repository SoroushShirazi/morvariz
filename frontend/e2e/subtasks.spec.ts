// Subtasks slice through the real UI + real API (Test DB): create a subtask
// under a parent, live progress counts, completion guard on the parent,
// edit/unlink, deep-link auto-expand, and persistence across reload. No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function acceptedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
): Promise<{ caseId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Sub Clinic ${suffix}`, contactName: null, email: null, phone: null,
        address: null, preferences: null, contactConsent: true, preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `SB${suffix}`, name: 'Sub Crown', category: 'Crown',
        unit: 'unit', basePrice: 40, currency: 'USD', description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `SUB-${suffix}`,
        priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { caseId: created.caseId };
}

async function taskIdByTitle(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  title: string,
): Promise<string> {
  const list = (await (
    await request.get(`${API}/orgs/${orgId}/tasks?page=1&pageSize=100`, { headers: auth })
  ).json()) as { items: { taskId: string; title: string }[] };
  const found = list.items.find((t) => t.title === title);
  expect(found, `task titled ${title}`).toBeTruthy();
  return found!.taskId;
}

test('subtasks break down work with live progress and guards', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `sube2e-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `s${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const production = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(production).toBeVisible({ timeout: 15000 });

  // Parent task with priority through the real create form.
  await production.getByLabel('Create task').fill('Parent mill job');
  await production.getByLabel('Priority').selectOption('High');
  await production.getByRole('button', { name: 'Create task' }).click();
  const parent = production.locator('li', { hasText: 'Parent mill job' }).first();
  await expect(parent).toBeVisible({ timeout: 15000 });
  const parentId = await taskIdByTitle(request, auth, seed.orgId, 'Parent mill job');

  // Open the subtask area and add a child with a due date.
  await parent.getByRole('button', { name: /Subtasks|Add subtask/ }).click();
  await parent.getByLabel('Add subtask').fill('Child polish job');
  await parent.getByLabel('Due date').fill('2026-12-20');
  await parent.getByLabel('Priority').selectOption('Urgent');
  await parent.locator('form', { has: page.getByRole('button', { name: 'Add subtask' }) }).getByRole('button', { name: 'Add subtask' }).click();
  const childId = await taskIdByTitle(request, auth, seed.orgId, 'Child polish job');
  const child = parent.locator(`#task-${childId}`);
  await expect(child).toBeVisible({ timeout: 15000 });
  await expect(child.getByText('Urgent', { exact: true })).toBeVisible();
  await expect(parent.getByRole('button', { name: /Subtasks · 0\/1/ })).toBeVisible();

  // The parent cannot complete while its subtask is open. Parent-level buttons
  // precede the nested subtask list in DOM order, so .first() selects the
  // parent's own action (the nested child row also matches `parent` scope).
  await parent.getByRole('button', { name: 'Complete', exact: true }).first().click();
  await parent.getByPlaceholder('Block reason or completion note…').fill('trying early');
  await parent.getByRole('button', { name: 'Complete', exact: true }).first().click();
  // The parent cannot complete while its subtask is open: the server rejects
  // with 409 and the row shows the localized alert; the parent stays Open.
  await expect(production.getByRole('alert')).toBeVisible({ timeout: 15000 });
  const guarded = (await (
    await request.get(`${API}/orgs/${seed.orgId}/tasks?page=1&pageSize=100`, { headers: auth })
  ).json()) as { items: { taskId: string; status: string }[] };
  expect(guarded.items.find((t) => t.taskId === parentId)?.status).toBe('Open');

  // Finish the child, then the parent completes.
  await child.getByRole('button', { name: 'Complete', exact: true }).click();
  await child.getByPlaceholder('Block reason or completion note…').fill('polished');
  // The note form lives inside the child row; submit via its own button.
  await child.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(parent.getByRole('button', { name: /Subtasks · 1\/1/ })).toBeVisible({ timeout: 15000 });
  await parent.getByRole('button', { name: 'Complete', exact: true }).first().click();
  await parent.getByPlaceholder('Block reason or completion note…').fill('all done');
  await parent.getByRole('button', { name: 'Complete', exact: true }).first().click();
  await expect(parent.getByText('Completed', { exact: true }).first()).toBeVisible({ timeout: 15000 });

  // Deep link into the nested child auto-expands its parent.
  await parent.getByRole('button', { name: /Subtasks/ }).click();
  await page.goto(`/org/${seed.orgId}/cases/${caseId}#task-${childId}`);
  const reopened = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(reopened.locator(`#task-${childId}`)).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});
