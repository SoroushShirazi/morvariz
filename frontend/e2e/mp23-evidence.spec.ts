// MP23 evidence: real workflow intelligence over isolated synthetic production
// records. Timestamps are set in the isolated Test DB only to create realistic
// queue ages; no Development data is touched and no metric is fabricated.

import { expect, test } from './error-telemetry';
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';
const DB = process.env.E2E_DB_NAME ?? 'DentalLabOs_Test';
const EVIDENCE = '../docs/evidence/workflow';

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function shotSection(page: import('@playwright/test').Page, file: string, title: string) {
  await page.waitForTimeout(500);
  await page.evaluate((heading) => {
    const section = Array.from(document.querySelectorAll('section')).find((node) => {
      const h = node.querySelector('h2, h3');
      return h?.textContent?.trim() === heading;
    });
    section?.scrollIntoView({ block: 'start' });
    window.scrollBy(0, -90);
  }, title);
  await page.waitForTimeout(250);
  await shot(page, file);
}

function sql(statement: string) {
  execFileSync('sqlcmd', ['-S', 'localhost', '-E', '-d', DB, '-b', '-Q', statement], {
    stdio: 'pipe',
    encoding: 'utf8',
  });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Workflow evidence is captured on desktop, with an explicit mobile/RTL pass.');

test.setTimeout(210_000);

test('mp23 evidence: workflow map, queues, insights, review, workcells and copilot', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp23-${tag}`);
  const ownerLogin = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const ownerBody = await ownerLogin.json() as {
    tokens: { accessToken: string };
    memberships: { membershipId: string }[];
  };
  const auth = { Authorization: `Bearer ${ownerBody.tokens.accessToken}` };
  const membershipId = ownerBody.memberships[0].membershipId;

  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, {
      method,
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    const text = await r.text();
    if (!r.ok()) throw new Error(`${method} ${url} -> ${r.status()}: ${text.slice(0, 300)}`);
    return (text ? JSON.parse(text) : {}) as T;
  }

  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Workflow Clinic ${tag}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `W${tag.slice(-6)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 140, currency: 'USD', description: null,
  });
  const kase = await api<{ caseId: string; caseNumber: string }>('POST', `/orgs/${seed.orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `P-WF-${tag}`,
    priority: 'Normal', dueDate: null, notes: 'Workflow intelligence fixture',
    lines: [{
      catalogItemId: item.itemId, tooth: '16', shade: 'A2', material: 'Zirconia',
      quantity: 1, notes: null,
    }],
  });
  await api('POST', `/cases/${kase.caseId}/submit`);
  await api('POST', `/cases/${kase.caseId}/accept`);

  async function task(title: string): Promise<string> {
    const created = await api<{ taskId: string }>('POST', `/cases/${kase.caseId}/tasks`, {
      title, notes: null, assignedMembershipId: membershipId, dueDate: null,
      requiredSkillId: null, priority: 'Normal',
    });
    return created.taskId;
  }

  const openOld = await task('Open old restoration');
  const openNew = await task('Open new restoration');
  const progress = await task('Running mill operation');
  const blocked = await task('Blocked model review');
  await api('POST', `/tasks/${progress}/start`);
  await api('POST', `/tasks/${blocked}/start`);
  await api('POST', `/tasks/${blocked}/block`, { reason: 'Waiting on model review' });

  const completed: string[] = [];
  for (let i = 1; i <= 6; i++) {
    const id = await task(`Completed restoration ${i}`);
    await api('POST', `/tasks/${id}/start`);
    await api('POST', `/tasks/${id}/complete`, { reason: `Finished restoration ${i}` });
    completed.push(id);
  }

  const inspection = await api<{ inspectionId: string }>('POST', `/cases/${kase.caseId}/inspections`, {
    taskId: null, verdict: 'Fail', reason: 'Marginal fit requires rework',
    templateId: null, templateRevisionNumber: null,
  });
  const rework = await api<{ taskId: string }>(
    'POST', `/cases/${kase.caseId}/inspections/${inspection.inspectionId}/rework`, {
      title: 'Rework margin', notes: null, assignedMembershipId: membershipId,
      dueDate: null, requiredSkillId: null, priority: 'Normal',
    });

  await api('POST', `/tasks/${openNew}/dependencies`, { dependsOnTaskId: blocked });

  const equipment = await api<{ equipmentId: string }>('POST', `/orgs/${seed.orgId}/equipment`, {
    name: 'Milling Unit WF', model: 'Ceramill', serial: `SN-WF-${tag}`, location: 'Room A',
  });
  const workcell = await api<{ workcellId: string }>('POST', `/orgs/${seed.orgId}/enterprise/workcells`, {
    name: 'Milling Cell', code: `MC${tag.slice(-5)}`, category: 'Milling', branchId: null,
  });
  await api('POST', `/enterprise/workcells/${workcell.workcellId}/equipment`, {
    equipmentId: equipment.equipmentId,
  });
  const activeOp = await api<{ operationId: string }>(
    'POST', `/cases/${kase.caseId}/tasks/${progress}/operations`, {
      type: 'Mill', equipmentId: equipment.equipmentId,
    });
  await api('POST', `/cases/${kase.caseId}/tasks/${progress}/operations/${activeOp.operationId}/start`, {});
  const doneOp = await api<{ operationId: string }>(
    'POST', `/cases/${kase.caseId}/tasks/${openNew}/operations`, {
      type: 'Sinter', equipmentId: equipment.equipmentId,
    });
  await api('POST', `/cases/${kase.caseId}/tasks/${openNew}/operations/${doneOp.operationId}/start`, {});
  await api('POST', `/cases/${kase.caseId}/tasks/${openNew}/operations/${doneOp.operationId}/complete`, {
    outcome: 'Sintered', movementId: null,
  });

  const updates = [
    `DECLARE @now datetimeoffset = SYSDATETIMEOFFSET();`,
    `UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-6,@now) WHERE TaskId='${openOld}';`,
    `UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-1,@now) WHERE TaskId='${openNew}';`,
    `UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-5,@now), StartedAtUtc = DATEADD(day,-4,@now) WHERE TaskId='${progress}';`,
    `UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-5,@now), StartedAtUtc = DATEADD(day,-4,@now) WHERE TaskId='${blocked}';`,
    `UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-2,@now) WHERE TaskId='${rework.taskId}';`,
  ];
  completed.forEach((id, i) => {
    const days = i + 1;
    updates.push(`UPDATE cases.ProductionTasks SET CreatedAtUtc = DATEADD(day,-${days * 2},@now), `
      + `StartedAtUtc = DATEADD(hour,6,DATEADD(day,-${days * 2},@now)), `
      + `CompletedAtUtc = DATEADD(day,-${days},@now) WHERE TaskId='${id}';`);
  });
  updates.push(`UPDATE cases.ProductionOperations SET CreatedAtUtc = DATEADD(day,-2,@now), `
    + `StartedAtUtc = DATEADD(day,-2,@now), CompletedAtUtc = DATEADD(hour,3,DATEADD(day,-2,@now)) `
    + `WHERE OperationId='${doneOp.operationId}';`);
  updates.push(`UPDATE cases.ProductionOperations SET StartedAtUtc = DATEADD(hour,-12,@now) `
    + `WHERE OperationId='${activeOp.operationId}';`);
  sql(updates.join('\n'));

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/workflow`);
  await expect(page.getByRole('heading', { level: 1, name: 'Workflow intelligence' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Active tasks').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'wf-overview-en.png');

  const openStage = page.locator('[data-stage="open"]').first();
  await openStage.click();
  await expect(page).toHaveURL(/tab=instances/, { timeout: 20000 });
  await expect(page.getByRole('tab', { name: 'Instances' })).toHaveAttribute('aria-selected', 'true');
  await expect(page.getByText('Open old restoration').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-instances-open-en.png', 'Instances');

  await page.getByRole('tab', { name: 'Overview' }).click();
  const blockedInsight = page.getByRole('button', { name: /Recorded blocked work/ }).first();
  await expect(blockedInsight).toBeVisible({ timeout: 20000 });
  await blockedInsight.click();
  await expect(page.getByText('Insight detail')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Suggested investigation')).toBeVisible();
  await shot(page, 'wf-insight-en.png');
  await page.evaluate(() => {
    const heading = Array.from(document.querySelectorAll('h4'))
      .find((node) => node.textContent?.trim() === 'Suggested investigation');
    heading?.scrollIntoView({ block: 'center' });
  });
  await page.waitForTimeout(250);
  await shot(page, 'wf-recommendation-en.png');
  await page.getByLabel('Review note').fill('Assign an owner to check the blocked model review.');
  await page.getByRole('button', { name: 'Investigating', exact: true }).click();
  await expect(page.getByText('Review recorded.')).toBeVisible({ timeout: 20000 });
  await shot(page, 'wf-review-en.png');

  await page.getByRole('tab', { name: 'Dependencies' }).click();
  await expect(page.getByText('Blocked model review').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-dependencies-en.png', 'Dependencies');

  await page.getByRole('tab', { name: 'Workload' }).click();
  await expect(page.getByText('Recorded assignment counts only', { exact: false }).first())
    .toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-workload-en.png', 'Workload');

  await page.getByRole('tab', { name: 'Rework & handoffs' }).click();
  await expect(page.getByText('Rework margin').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-rework-en.png', 'Rework');

  await page.getByRole('tab', { name: 'Workcells' }).click();
  await expect(page.getByText('Milling Cell').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-workcells-en.png', 'Workcells');

  await page.getByRole('tab', { name: 'Data coverage' }).click();
  await expect(page.getByText('Not instrumented').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'wf-coverage-en.png', 'Data coverage');

  // Case lifecycle view uses the same verified case/event source.
  await page.getByRole('tab', { name: 'Overview' }).click();
  await page.locator('select').first().selectOption('case');
  await expect(page.getByRole('button', { name: /Draft/ }).first()).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await shot(page, 'wf-case-en.png');

  // Copilot uses the same authoritative overview.
  await page.goto(`/org/${seed.orgId}/copilot`);
  await expect(page.getByRole('heading', { level: 1, name: 'Laboratory Copilot' }))
    .toBeVisible({ timeout: 20000 });
  const before = await page.locator('article').count();
  await page.getByLabel('Ask the copilot').fill('Where is work accumulating?');
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.locator('article')).toHaveCount(before + 1, { timeout: 20000 });
  const reply = page.locator('article').last();
  await expect(reply.getByRole('heading', { name: 'Workflow intelligence', exact: true }))
    .toBeVisible({ timeout: 20000 });
  await expect(reply.getByText(/Active tasks/).first()).toBeVisible();
  await shot(page, 'wf-copilot-en.png');

  // Cross-organization access is denied at the route and service boundary.
  const other = await seedOrg(request, `mp23-other-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, {
    userOrEmail: other.email, password: other.password, organizationId: other.orgId,
  });
  const otherAuth = { Authorization: `Bearer ${(await otherLogin.json()).tokens.accessToken as string}` };
  expect((await request.get(
    `${API}/orgs/${seed.orgId}/workflow-intelligence/overview?workflow=production&days=30`,
    { headers: otherAuth })).status()).toBe(403);
  expect((await request.get(
    `${API}/orgs/${other.orgId}/workflow-intelligence/overview?workflow=production&days=30`,
    { headers: otherAuth })).status()).toBe(200);

  // Mobile and Persian RTL.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/workflow?workflow=production&days=30`);
  await expect(page.getByRole('heading', { level: 1, name: 'Workflow intelligence' }))
    .toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await shot(page, 'wf-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/workflow?workflow=production&days=30`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: /هوش جریان کار/ }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'wf-rtl-fa.png');
});
