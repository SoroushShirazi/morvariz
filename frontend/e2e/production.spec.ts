// M08 production loop through the real UI + API: accept a case, create/assign/start/complete
// a task from the case screen, record a passing QC inspection, and verify persistence + history.

import { expect, test } from './error-telemetry';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function seedCase(request: import('@playwright/test').APIRequestContext, seed: { orgId: string }, tag: string) {
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const body = await login.json();
  const auth = { Authorization: `Bearer ${body.tokens.accessToken as string}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Prod Clinic ${tag} ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `PD${String(Date.now()).slice(-6)}`, name: 'Prod Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `PD-${tag}-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  expect((await request.post(`${API}/cases/${caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { auth, caseId };
}

test('accepted case runs the full task lifecycle and a passing QC', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `prod-${Date.now()}`);
  const { caseId } = await seedCase(request, seed, 'ok');

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  // Production section is on the real detail screen.
  await expect(page.getByRole('heading', { name: 'Production' })).toBeVisible();
  await expect(page.getByText('No tasks recorded yet.')).toBeVisible();

  // Create + start + complete a task, all through the UI.
  // (Start requires an assignee by design, so assign at creation.)
  const taskSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await page.getByLabel('Create task').fill('Mill zirconia coping');
  await page.getByLabel('Assignee').selectOption({ index: 1 });
  await page.getByRole('button', { name: 'Create task' }).click();
  await expect(taskSection.getByText('Mill zirconia coping')).toBeVisible();

  const taskRow = page.locator('li', { hasText: 'Mill zirconia coping' });
  await taskRow.getByRole('button', { name: 'Start' }).click();
  await expect(taskRow.getByText('In progress')).toBeVisible();

  await taskRow.getByRole('button', { name: 'Complete' }).click();
  await page.getByLabel('Block reason or completion note…').fill('Coping milled, fits die.');
  await taskRow.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(taskRow.getByText('Completed')).toBeVisible();

  // Record a passing inspection; it persists across reload.
  const inspectionSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await page.getByLabel('Record inspection').selectOption('Pass');
  await page.getByLabel('Fail reason (required) or pass note…').fill('Margins verified under loupe.');
  await page.getByRole('button', { name: 'Record inspection' }).click();
  await expect(inspectionSection.getByText('Margins verified under loupe.')).toBeVisible();

  await page.reload();
  const taskSectionAfter = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await expect(taskSectionAfter.getByText('Mill zirconia coping')).toBeVisible();
  await expect(taskRow.getByText('Completed')).toBeVisible();
  await expect(taskSectionAfter.getByText('Margins verified under loupe.')).toBeVisible();

  // The task also surfaces in the queue Tasks tab (server-side).
  await page.getByRole('heading', { name: 'Production' }).scrollIntoViewIfNeeded();
  await page.screenshot({ path: 'screenshots/production-case.png', fullPage: false });
  // (Mobile has no sidebar: the queue link lives in the More drawer.)
  if ((page.viewportSize()?.width ?? 1280) < 768) {
    await page.getByRole('button', { name: 'More' }).click();
    await page.getByRole('dialog').getByRole('link', { name: 'Work queue' }).click();
  } else {
    await page.getByRole('link', { name: 'Work queue' }).first().click();
  }
  await page.getByRole('tab', { name: 'Tasks' }).click();
  await expect(page.getByRole('link', { name: 'Mill zirconia coping' })).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('task checklist gates completion until all steps are done', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `prodcl-${Date.now()}`);
  const { auth, caseId } = await seedCase(request, seed, 'checklist');

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const taskSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await page.getByLabel('Create task').fill('Crown checklist task');
  await page.getByLabel('Assignee').selectOption({ index: 1 });
  await page.getByRole('button', { name: 'Create task' }).click();
  const taskRow = taskSection.locator('li', { hasText: 'Crown checklist task' });
  await expect(taskRow).toBeVisible({ timeout: 15000 });
  await taskRow.getByRole('button', { name: 'Start' }).click();
  await expect(taskRow.getByText('In progress')).toBeVisible({ timeout: 15000 });

  // Two checklist steps through the real UI.
  await taskRow.getByRole('button', { name: /^Checklist/ }).click();
  await taskRow.getByLabel('Add step').fill('Try-in on die');
  await taskRow.getByRole('button', { name: 'Add step' }).click();
  await expect(taskRow.getByRole('checkbox', { name: 'Try-in on die' })).toBeVisible({ timeout: 15000 });
  await taskRow.getByLabel('Add step').fill('Check margins');
  await taskRow.getByRole('button', { name: 'Add step' }).click();
  await expect(taskRow.getByRole('checkbox', { name: 'Check margins' })).toBeVisible({ timeout: 15000 });

  // Completion is refused while steps are open (server-enforced guardrail;
  // the UI reports the stable conflict code, never the raw detail).
  await taskRow.getByRole('button', { name: 'Complete' }).click();
  await page.getByLabel('Block reason or completion note…').fill('Almost done.');
  await taskRow.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(taskSection.getByText('This action conflicts with the current state.')).toBeVisible({ timeout: 15000 });
  await expect(taskRow.getByText('In progress')).toBeVisible({ timeout: 15000 });

  // Checking both steps unblocks completion; state survives reload.
  await taskRow.getByRole('checkbox', { name: 'Try-in on die' }).click();
  await expect(taskRow.getByRole('checkbox', { name: 'Try-in on die' })).toBeChecked({ timeout: 15000 });
  await taskRow.getByRole('checkbox', { name: 'Check margins' }).click();
  await expect(taskRow.getByRole('checkbox', { name: 'Check margins' })).toBeChecked({ timeout: 15000 });
  await taskRow.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(taskRow.getByText('Completed')).toBeVisible({ timeout: 15000 });
  await page.reload();
  const taskRowAfter = page.locator('li', { hasText: 'Crown checklist task' });
  await taskRowAfter.getByRole('button', { name: /^Checklist/ }).click();
  await expect(taskRowAfter.getByRole('checkbox', { name: 'Try-in on die' })).toBeChecked({ timeout: 15000 });
  await expect(taskRowAfter.getByRole('checkbox', { name: 'Check margins' })).toBeChecked({ timeout: 15000 });

  // Cross-org callers get a blind 404, never the items.
  const other = await seedOrg(request, `prodcl-b-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherAuth = { Authorization: `Bearer ${((await otherLogin.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const tasks = (await (
    await request.get(`${API}/cases/${caseId}/tasks?page=1&pageSize=5`, { headers: auth })
  ).json()) as { items: { taskId: string }[] };
  expect((await request.get(`${API}/tasks/${tasks.items[0].taskId}/checklist`, { headers: otherAuth })).status()).toBe(404);
  expect(errors, 'console pageerrors').toEqual([]);
});

test('QC fail without reason is rejected; rework loop preserves history', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `prodrej-${Date.now()}`);
  const { auth, caseId } = await seedCase(request, seed, 'rej');

  // Fail without a reason is rejected by the server contract (422, not silent success).
  expect((await request.post(`${API}/cases/${caseId}/inspections`, {
    headers: auth, data: { taskId: null, verdict: 'Fail', reason: null },
  })).status()).toBe(422);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  // Record the fail through the UI with a real defect reason.
  const prodSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await page.getByLabel('Record inspection').selectOption('Fail');
  await page.getByLabel('Fail reason (required) or pass note…').fill('Open margin on distal.');
  await page.getByRole('button', { name: 'Record inspection' }).click();
  await expect(prodSection.getByText('Open margin on distal.', { exact: true })).toBeVisible();

  // A rework task is created from the failed inspection (unassigned by design);
  // assign it from the row, then run it.
  await page.getByRole('button', { name: 'Create rework task' }).click();
  const reworkRow = page.locator('li', { hasText: 'Rework:' }).first();
  await expect(reworkRow).toBeVisible();
  await reworkRow.getByText('Manage task', { exact: true }).click();
  await reworkRow.getByLabel(/Reassign:/).selectOption({ index: 1 });
  await reworkRow.getByRole('button', { name: 'Start' }).click();
  await expect(reworkRow.getByText('In progress')).toBeVisible();
  await reworkRow.getByRole('button', { name: 'Complete' }).click();
  await page.getByLabel('Block reason or completion note…').fill('Margin closed and repolished.');
  await reworkRow.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(reworkRow.getByText('Completed')).toBeVisible();

  // Reinspection passes; the original fail row is still there (append-only).
  await page.getByLabel('Record inspection').selectOption('Pass');
  await page.getByLabel('Fail reason (required) or pass note…').fill('Rechecked after rework.');
  await page.getByRole('button', { name: 'Record inspection' }).click();
  await expect(prodSection.getByText('Rechecked after rework.', { exact: true })).toBeVisible();
  await expect(prodSection.getByText('Open margin on distal.', { exact: true })).toBeVisible();

  // The case history records the whole loop.
  await expect(page.getByText(/case\.qc-failed/).first()).toBeVisible();
  await expect(page.getByText(/case\.rework-created/).first()).toBeVisible();

  await page.reload();
  const prodSectionAfter = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  await expect(prodSectionAfter.getByText('Open margin on distal.', { exact: true })).toBeVisible();
  await expect(prodSectionAfter.getByText('Rechecked after rework.', { exact: true })).toBeVisible();

  expect(errors, 'console pageerrors').toEqual([]);
});

test('skill-gated assignment rejects unskilled members and clears cleanly', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `prodskill-${Date.now()}`);
  const { auth, caseId } = await seedCase(request, seed, 'skill');

  // Skill catalog + grant through the real API; second member joins unskilled
  // (register → confirm → invite → accept mirrors leave.spec Journey S).
  const skill = (await (
    await request.post(`${API}/orgs/${seed.orgId}/skills`, {
      headers: auth, data: { name: 'Ceramic layering' },
    })
  ).json()) as { skillId: string };
  const suffix = `sk${Date.now()}`;
  const memberEmail = `skill-${suffix}@lab.test`;
  const memberPassword = 'E2eStr0ngPass1!';
  const registered = (await (
    await request.post(`${API}/auth/register`, {
      data: { userName: `skill-${suffix}`, email: memberEmail, password: memberPassword },
    })
  ).json()) as { userId: string };
  async function inboxToken(
    request: import('@playwright/test').APIRequestContext,
    prefix: string,
    email: string,
    marker: string,
  ): Promise<string> {
    const inbox = await getInboxDir(request);
    const files = (await readdir(inbox)).filter((f) => f.startsWith(prefix)).sort();
    for (let i = files.length - 1; i >= 0; i--) {
      const text = await readFile(path.join(inbox, files[i]), 'utf8');
      if (!text.includes(`To: ${email}`)) continue;
      const match = new RegExp(`${marker}: (\\S+)`).exec(text);
      if (match) return match[1];
    }
    throw new Error(`No ${prefix} token for ${email}`);
  }
  await request.post(`${API}/auth/email/confirm`, {
    data: { userId: registered.userId, token: await inboxToken(request, 'confirm-', memberEmail, 'Token') },
  });
  await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
    headers: auth, data: { email: memberEmail, roleIds: [] },
  });
  expect(await (await request.post(`${API}/invitations/accept`, {
    data: { token: await inboxToken(request, 'invite-', memberEmail, 'Accept-Token'), userName: `skill-${suffix}`, password: memberPassword },
  })).status()).toBe(201);
  const membersAfter = (await (
    await request.get(`${API}/orgs/${seed.orgId}/members`, { headers: auth })
  ).json()) as { membershipId: string; userName: string }[];
  const plainId = membersAfter.find((m) => m.userName === `skill-${suffix}`)!.membershipId;
  const ownerMembership = membersAfter.find((m) => m.membershipId !== plainId)!.membershipId;
  expect(await (await request.post(`${API}/memberships/${ownerMembership}/skills`, {
    headers: auth, data: { skillId: skill.skillId, level: null },
  })).status()).toBe(201);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const taskSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });

  // Create a guarded task through the UI; the requirement renders on the row.
  await page.getByLabel('Create task').fill('Layer porcelain');
  await page.getByLabel('Required skill').selectOption(skill.skillId);
  await page.getByRole('button', { name: 'Create task' }).click();
  const taskRow = taskSection.locator('li', { hasText: 'Layer porcelain' });
  await expect(taskRow.getByText('Required skill: Ceramic layering')).toBeVisible({ timeout: 15000 });

  // Reassigning the unskilled member surfaces the localized validation alert; nothing changes.
  await taskRow.getByText('Manage task', { exact: true }).click();
  await taskRow.getByLabel(/Reassign:/).selectOption(plainId);
  await expect(taskSection.getByRole('alert')).toBeVisible({ timeout: 15000 });
  const afterReject = (await (
    await request.get(`${API}/cases/${caseId}/tasks?page=1&pageSize=100`, { headers: auth })
  ).json()) as { items: { taskId: string; title: string; assignedMembershipId: string | null }[] };
  const rejected = afterReject.items.find((t) => t.title === 'Layer porcelain')!;
  expect(rejected.assignedMembershipId).toBeNull();

  // Clearing the requirement restores unguarded assignment. Both selects are
  // server-driven (controlled by the refreshed row), so wait for the UI to
  // reflect each round-trip before asserting through the API — otherwise a
  // loaded suite outruns the POST and reads stale state.
  await taskRow.getByLabel(/Required skill:/).selectOption('');
  await expect(taskRow.getByLabel(/Required skill:/)).toHaveValue('', { timeout: 15000 });
  await taskRow.getByLabel(/Reassign:/).selectOption(plainId);
  await expect(taskRow.getByLabel(/Reassign:/)).toHaveValue(plainId, { timeout: 15000 });
  const afterAssign = (await (
    await request.get(`${API}/cases/${caseId}/tasks?page=1&pageSize=100`, { headers: auth })
  ).json()) as { items: { taskId: string; title: string; assignedMembershipId: string | null }[] };
  expect(afterAssign.items.find((t) => t.title === 'Layer porcelain')!.assignedMembershipId).toBe(plainId);

  // Cross-org skill ids stay blind at the API.
  const other = await seedOrg(request, `prodskill-b-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherAuth = { Authorization: `Bearer ${((await otherLogin.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const foreign = (await (
    await request.post(`${API}/orgs/${other.orgId}/skills`, {
      headers: otherAuth, data: { name: 'Foreign skill' },
    })
  ).json()) as { skillId: string };
  expect((await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth,
    data: { title: 'Foreign work', notes: null, assignedMembershipId: null, dueDate: null, requiredSkillId: foreign.skillId },
  })).status()).toBe(404);

  expect(errors, 'console pageerrors').toEqual([]);
});

test('task dependencies gate start and completion in declared order', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `proddep-${Date.now()}`);
  const { auth, caseId } = await seedCase(request, seed, 'deps');

  // Two sequenced tasks through the real API (owner self-assigns).
  const members = (await (
    await request.get(`${API}/orgs/${seed.orgId}/members`, { headers: auth })
  ).json()) as { membershipId: string; userName: string }[];
  const ownerId = members.find((m) => m.userName.startsWith('e2e-proddep-'))!.membershipId;
  const mill = (await (
    await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth,
      data: { title: 'Dep mill coping', notes: null, assignedMembershipId: ownerId, dueDate: null, requiredSkillId: null },
    })
  ).json()) as { taskId: string };
  const glaze = (await (
    await request.post(`${API}/cases/${caseId}/tasks`, {
      headers: auth,
      data: { title: 'Dep layer porcelain', notes: null, assignedMembershipId: ownerId, dueDate: null, requiredSkillId: null },
    })
  ).json()) as { taskId: string };
  expect(await (await request.post(`${API}/tasks/${glaze.taskId}/dependencies`, {
    headers: auth, data: { dependsOnTaskId: mill.taskId },
  })).status()).toBe(201);
  // The reverse link is a cycle.
  expect(await (await request.post(`${API}/tasks/${mill.taskId}/dependencies`, {
    headers: auth, data: { dependsOnTaskId: glaze.taskId },
  })).status()).toBe(409);

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const taskSection = page.locator('section').filter({ has: page.getByRole('heading', { name: 'Production' }) });
  // Task rows carry the title in a semibold span; dependency entries use a
  // medium span, so title matching never collides with the deps panel.
  const rowByTitle = (title: string) =>
    taskSection.locator('li', { has: page.locator('span.font-semibold', { hasText: title }) });
  const glazeRow = rowByTitle('Dep layer porcelain');

  // The edge renders in the expandable dependencies panel.
  await glazeRow.getByRole('button', { name: /^Dependencies/ }).click();
  await expect(glazeRow.getByText('Dep mill coping')).toBeVisible({ timeout: 15000 });

  // Starting the gated task surfaces the conflict; nothing changes.
  await glazeRow.getByRole('button', { name: 'Start' }).click();
  await expect(taskSection.getByRole('alert')).toBeVisible({ timeout: 15000 });

  // Complete the prerequisite through the UI, then the gated task runs.
  const millRow = rowByTitle('Dep mill coping');
  await millRow.getByRole('button', { name: 'Start' }).click();
  await expect(millRow.getByText('In progress')).toBeVisible({ timeout: 15000 });
  await millRow.getByRole('button', { name: 'Complete' }).click();
  await millRow.getByLabel('Block reason or completion note…').fill('Milled to die.');
  await millRow.getByRole('button', { name: 'Complete', exact: true }).last().click();
  await expect(millRow.getByText('Completed')).toBeVisible({ timeout: 15000 });
  await glazeRow.getByRole('button', { name: 'Start' }).click();
  await expect(glazeRow.getByText('In progress')).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});

test('invalid transitions conflict and cross-org access stays blind', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `edge-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Edge Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `EG${String(Date.now()).slice(-6)}`, name: 'Edge Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  async function draftCase(tag: string) {
    return (await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `EDGE-${tag}-${Date.now()}`, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })).json()).caseId as string;
  }
  const draftId = await draftCase('D');

  // Double submit conflicts; completing or accepting a draft conflicts too.
  expect(await (await request.post(`${API}/cases/${draftId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${draftId}/submit`, { headers: auth })).status()).toBe(409);
  expect(await (await request.post(`${API}/cases/${draftId}/complete`, { headers: auth })).status()).toBe(409);
  const otherDraft = await draftCase('D2');
  expect(await (await request.post(`${API}/cases/${otherDraft}/accept`, { headers: auth })).status()).toBe(409);
  const caseId = draftId;

  // An unrelated organization sees nothing: case, lines and file bytes are blind 404s.
  const other = await seedOrg(request, `edge-b-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, { userOrEmail: other.email, password: other.password, organizationId: other.orgId });
  const otherAuth = { Authorization: `Bearer ${((await otherLogin.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  expect(await (await request.get(`${API}/cases/${caseId}`, { headers: otherAuth })).status()).toBe(404);
  expect(await (await request.get(`${API}/cases/${caseId}/lines`, { headers: otherAuth })).status()).toBe(404);
  const stl = Buffer.alloc(134);
  stl.writeUInt32LE(1, 80);
  const up = await request.post(`${API}/orgs/${seed.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'edge.stl', mimeType: 'model/stl', buffer: stl } },
  });
  expect(up.status()).toBe(201);
  const assetId = ((await up.json()) as { assetId: string }).assetId;
  expect(await (await request.get(`${API}/files/${assetId}/content`, { headers: otherAuth })).status()).toBe(404);

  // The UI still opens the case for its own org after the edge probes.
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  await expect(page.getByRole('heading', { name: 'Production' })).toBeVisible();
  expect(errors, 'console pageerrors').toEqual([]);
});
