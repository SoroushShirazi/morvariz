// MP25 evidence: real forecasting center over isolated synthetic history.
// Historical rows are backdated in the isolated Test DB only; source records
// used by the UI are created through the real API.

import { expect, test } from './error-telemetry';
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';
const DB = process.env.E2E_DB_NAME ?? 'DentalLabOs_Test';
const EVIDENCE = '../docs/evidence/forecasting';

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function shotSection(page: import('@playwright/test').Page, file: string, title: string) {
  await page.evaluate((heading) => {
    const section = Array.from(document.querySelectorAll('section')).find((node) => {
      const h = node.querySelector('h2');
      return h?.textContent?.trim() === heading;
    });
    section?.scrollIntoView({ block: 'start' });
    window.scrollBy(0, -70);
  }, title);
  await page.waitForTimeout(300);
  await shot(page, file);
}

function sql(statement: string) {
  execFileSync('sqlcmd', ['-S', 'localhost', '-E', '-I', '-d', DB, '-b', '-Q', statement], {
    stdio: 'pipe', encoding: 'utf8',
  });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Forecast evidence is captured on desktop, with an explicit mobile/RTL pass.');
test.setTimeout(300_000);

test('mp25 evidence: insufficient history is explicit and not a zero forecast', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp25-empty-${Date.now()}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/forecasting`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production forecasting' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Not instrumented').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-insufficient-en.png');
  await page.getByRole('tab', { name: 'Production volume' }).click();
  await page.locator('section').filter({ hasText: 'Production volume forecast' })
    .getByRole('button', { name: 'Generate forecast' }).click();
  await expect(page.getByText('No reliable forecast is available', { exact: false }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-unavailable-en.png');
});

test('mp25 evidence: forecasting readiness, volume, demand, job estimates, workcells, delay, scenarios and model', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp25-${tag}`);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const body = await login.json() as {
    tokens: { accessToken: string };
    memberships: { membershipId: string }[];
  };
  const auth = { Authorization: `Bearer ${body.tokens.accessToken}` };
  const membershipId = body.memberships[0].membershipId;

  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const response = await request.fetch(`${API}${url}`, {
      method,
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    const text = await response.text();
    if (!response.ok()) throw new Error(`${method} ${url} -> ${response.status()}: ${text.slice(0, 300)}`);
    return (text ? JSON.parse(text) : {}) as T;
  }

  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Forecast Clinic ${tag}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `F${tag.slice(-6)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 150, currency: 'USD', description: null,
  });
  const kase = await api<{ caseId: string; caseNumber: string }>('POST', `/orgs/${seed.orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `P-FC-${tag}`,
    priority: 'Normal', dueDate: null, notes: 'Forecast fixture',
    lines: [{ catalogItemId: item.itemId, tooth: '16', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
  });
  await api('POST', `/cases/${kase.caseId}/submit`);
  await api('POST', `/cases/${kase.caseId}/accept`);

  const equipment = await api<{ equipmentId: string }>('POST', `/orgs/${seed.orgId}/equipment`, {
    name: 'Milling Unit F', model: 'Ceramill F', serial: `SN-F-${tag}`, location: 'Room F',
  });
  const workcell = await api<{ workcellId: string }>('POST', `/orgs/${seed.orgId}/enterprise/workcells`, {
    name: 'Milling Cell F', code: `MCF${tag.slice(-5)}`, category: 'Milling', branchId: null,
  });
  await api('POST', `/enterprise/workcells/${workcell.workcellId}/equipment`, {
    equipmentId: equipment.equipmentId,
  });

  const today = new Date();
  const due = (days: number) => {
    const d = new Date(today); d.setDate(d.getDate() + days);
    return d.toISOString().slice(0, 10);
  };
  async function task(title: string, priority: string, dueDate: string): Promise<string> {
    const created = await api<{ taskId: string }>('POST', `/cases/${kase.caseId}/tasks`, {
      title, notes: null, assignedMembershipId: membershipId, dueDate,
      requiredSkillId: null, priority,
    });
    return created.taskId;
  }
  const progress = await task('Active in progress', 'Normal', due(1));
  await api('POST', `/tasks/${progress}/start`);
  const open = await task('Active open', 'High', due(3));
  const blocked = await task('Blocked on material', 'Normal', due(0));
  await api('POST', `/tasks/${blocked}/start`);
  await api('POST', `/tasks/${blocked}/block`, { reason: 'Material hold' });

  const progressOp = await api<{ operationId: string }>(
    'POST', `/cases/${kase.caseId}/tasks/${progress}/operations`, {
      type: 'Polish', equipmentId: equipment.equipmentId,
    });
  await api('POST', `/cases/${kase.caseId}/tasks/${progress}/operations/${progressOp.operationId}/start`, {});
  await api('POST', `/cases/${kase.caseId}/tasks/${open}/operations`, {
    type: 'Mill', equipmentId: equipment.equipmentId,
  });

  // Historical population: 42 submitted/completed cases, 30 completed tasks,
  // 112 completed operations. Synthetic and isolated.
  sql(`
DECLARE @org uniqueidentifier='${seed.orgId}';
DECLARE @clinic uniqueidentifier='${clinic.clinicId}';
DECLARE @member uniqueidentifier='${membershipId}';
DECLARE @case uniqueidentifier='${kase.caseId}';
DECLARE @equipment uniqueidentifier='${equipment.equipmentId}';
;WITH n AS (SELECT TOP (42) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) i FROM sys.all_objects)
INSERT INTO cases.Cases
 (CaseId,OrgId,CaseNumber,Status,ClinicId,PatientRef,Priority,DueDate,Notes,CreatedByMembershipId,
  AssignedMembershipId,WorkflowVersion,NumberingSystem,BranchId,AcceptedSnapshotJson,CreatedAtUtc,SubmittedAtUtc,DecidedAtUtc)
SELECT NEWID(),@org,CONCAT('C-2026-F',RIGHT('0000'+CAST(i AS varchar(4)),4)),'Completed',@clinic,
 CONCAT('P-F',i),'Normal',NULL,NULL,@member,NULL,1,'FDI',NULL,NULL,
 DATEADD(day,-i,SYSDATETIMEOFFSET()),DATEADD(day,-i,SYSDATETIMEOFFSET()),
 DATEADD(hour,20,DATEADD(day,-i,SYSDATETIMEOFFSET())) FROM n;
;WITH n AS (SELECT TOP (30) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) i FROM sys.all_objects)
INSERT INTO cases.ProductionTasks
 (TaskId,OrgId,CaseId,Kind,SourceInspectionId,ParentTaskId,Title,Notes,Status,Priority,
  AssignedMembershipId,RequiredSkillId,DueDate,StatusNote,CreatedByMembershipId,CreatedAtUtc,StartedAtUtc,CompletedAtUtc)
SELECT NEWID(),@org,@case,'Standard',NULL,NULL,CONCAT('Historic task ',i),NULL,'Completed','Normal',
 NULL,NULL,CASE WHEN i%2=0 THEN CAST(DATEADD(day,1,DATEADD(day,-i,SYSDATETIMEOFFSET())) AS date)
 ELSE CAST(DATEADD(day,-1,DATEADD(day,-i,SYSDATETIMEOFFSET())) AS date) END,NULL,@member,
 DATEADD(hour,-20,DATEADD(day,-i,SYSDATETIMEOFFSET())),
 DATEADD(hour,-10,DATEADD(day,-i,SYSDATETIMEOFFSET())),
 DATEADD(day,-i,SYSDATETIMEOFFSET()) FROM n;
;WITH n AS (SELECT TOP (56) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) i FROM sys.all_objects),
 j AS (SELECT 1 x UNION ALL SELECT 2)
INSERT INTO cases.ProductionOperations
 (OperationId,OrgId,TaskId,Type,Status,EquipmentId,OperatorMembershipId,StartedAtUtc,CompletedAtUtc,
  Outcome,MovementId,CreatedByMembershipId,CreatedAtUtc)
SELECT NEWID(),@org,(SELECT TOP 1 TaskId FROM cases.ProductionTasks WHERE OrgId=@org AND Title LIKE 'Historic task %'),
 CASE WHEN j.x=1 THEN 'Mill' ELSE 'Sinter' END,'Done',@equipment,@member,
 DATEADD(hour,-2,DATEADD(day,-i,SYSDATETIMEOFFSET())),
 DATEADD(day,-i,SYSDATETIMEOFFSET()),NULL,NULL,@member,
 DATEADD(hour,-2,DATEADD(day,-i,SYSDATETIMEOFFSET())) FROM n CROSS JOIN j;
UPDATE cases.ProductionTasks SET CreatedAtUtc=DATEADD(hour,-12,SYSDATETIMEOFFSET()),
 StartedAtUtc=DATEADD(hour,-2,SYSDATETIMEOFFSET()) WHERE TaskId='${progress}';
UPDATE cases.ProductionTasks SET CreatedAtUtc=DATEADD(hour,-5,SYSDATETIMEOFFSET()) WHERE TaskId='${open}';
UPDATE cases.ProductionTasks SET CreatedAtUtc=DATEADD(hour,-30,SYSDATETIMEOFFSET()),
 StartedAtUtc=DATEADD(hour,-20,SYSDATETIMEOFFSET()) WHERE TaskId='${blocked}';
UPDATE cases.ProductionOperations SET CreatedAtUtc=DATEADD(hour,-2,SYSDATETIMEOFFSET()),
 StartedAtUtc=DATEADD(hour,-2,SYSDATETIMEOFFSET()) WHERE OperationId='${progressOp.operationId}';
`);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/forecasting`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production forecasting' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Deterministic historical baseline', { exact: false }).first())
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-overview-en.png');
  await page.goto(`/org/${seed.orgId}/production`);
  await expect(page.getByRole('heading', { name: 'Production forecast', exact: true }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByRole('link', { name: 'Open Forecasting Center' })).toBeVisible();
  await expect(page.getByText('Next 7 days (central)')).toBeVisible();
  await expect(page.getByText('Empirical range')).toBeVisible();
  await page.getByRole('heading', { name: 'Production forecast', exact: true }).scrollIntoViewIfNeeded();
  await shot(page, 'fc-control-tower-en.png');
  await page.goto(`/org/${seed.orgId}/forecasting`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production forecasting' }))
    .toBeVisible({ timeout: 20000 });
  const nav = page.getByRole('link', { name: 'Forecasting', exact: true }).last();
  await nav.scrollIntoViewIfNeeded();
  await expect(nav).toBeVisible();
  await shot(page, 'fc-nav-en.png');
  await shotSection(page, 'fc-readiness-en.png', 'Forecast readiness');

  await page.getByRole('tab', { name: 'Production volume' }).click();
  await page.getByLabel('Horizon').selectOption('7');
  await shot(page, 'fc-target-en.png');
  await page.locator('section').filter({ hasText: 'Production volume forecast' })
    .getByRole('button', { name: 'Generate forecast' }).click();
  await expect(page.getByText('Forecast total').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('MAE').first()).toBeVisible();
  await shotSection(page, 'fc-volume-en.png', 'Production volume forecast');

  await page.getByRole('tab', { name: 'Incoming demand' }).click();
  await page.locator('section').filter({ hasText: 'Incoming demand forecast' })
    .getByRole('button', { name: 'Generate forecast' }).click();
  await expect(page.getByText('Forecast total').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'fc-demand-en.png', 'Incoming demand forecast');

  await page.getByRole('tab', { name: 'Job estimates' }).click();
  const card = page.getByTestId(`candidate-${progress}`);
  await expect(card).toContainText('Active in progress', { timeout: 20000 });
  await card.getByRole('button', { name: 'Estimate' }).click();
  await expect(page.getByText('Remaining duration').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Forecast history').first()).toBeVisible();
  await shot(page, 'fc-individual-en.png');
  await page.getByText('Forecast history').first().scrollIntoViewIfNeeded();
  await shot(page, 'fc-history-en.png');
  const blockedCard = page.getByTestId(`candidate-${blocked}`);
  await blockedCard.getByRole('button', { name: 'Estimate' }).click();
  await expect(page.getByText('No reliable estimate is available', { exact: false }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-model-unavailable-en.png');

  await page.getByRole('tab', { name: 'Workcells' }).click();
  await expect(page.getByText('Capacity unavailable').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'fc-workcells-en.png', 'Workcell workload');

  await page.getByRole('tab', { name: 'Delay risk' }).click();
  await expect(page.getByText('Historical miss rate').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'fc-delay-en.png', 'Due-date delay risk');

  await page.getByRole('tab', { name: 'Scenarios' }).click();
  await page.getByLabel('Additional daily operations').fill('5');
  await page.getByLabel('Duration multiplier').fill('1.25');
  await page.getByLabel('Hypothetical backlog reduction (%)').fill('10');
  await page.getByRole('button', { name: 'Run scenario' }).click();
  await expect(page.getByText('Scenario completions').first()).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'fc-scenario-result-en.png', 'Hypothetical scenario');
  await page.getByLabel('Scenario name').fill(`Scenario ${tag.slice(-5)}`);
  await page.getByRole('button', { name: 'Save scenario' }).click();
  await expect(page.getByText('Scenario saved.')).toBeVisible({ timeout: 20000 });
  await shotSection(page, 'fc-scenario-saved-en.png', 'Saved scenarios');

  await page.getByRole('tab', { name: 'Model & evaluation' }).click();
  await expect(page.getByText('Deterministic baseline').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Data coverage').first()).toBeVisible();
  await shotSection(page, 'fc-model-en.png', 'Model and evaluation');
  await expect(page.getByRole('heading', { name: 'Monitoring and drift observation' }))
    .toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Candidate MAE (weekday mean)').first()).toBeVisible();
  await shotSection(page, 'fc-monitoring-en.png', 'Monitoring and drift observation');

  // No mutation of the actual active task by scenario evidence.
  const tasks = await api<{ items: { taskId: string; status: string }[] }>(
    'GET', `/cases/${kase.caseId}/tasks`);
  const active = tasks.items.find((x) => x.taskId === progress);
  expect(active?.status).toBe('InProgress');

  // Insufficient-history organization: explicit unavailable state, not zero.
  const empty = await seedOrg(request, `mp25-empty-${Date.now()}`);
  const emptyLogin = await loginWithRetry(request, {
    userOrEmail: empty.email, password: empty.password, organizationId: empty.orgId,
  });
  const emptyAuth = { Authorization: `Bearer ${(await emptyLogin.json()).tokens.accessToken as string}` };
  const emptyReadiness = await request.get(
    `${API}/orgs/${empty.orgId}/forecasting/readiness`, { headers: emptyAuth });
  expect(emptyReadiness.status()).toBe(200);
  const emptyBody = await emptyReadiness.json() as { targetKey: string; state: string }[];
  expect(emptyBody.find((x) => x.targetKey === 'completed_operations')?.state)
    .toBe('NOT_INSTRUMENTED');

  // Cross-tenant run access is denied.
  const run = await api<{ runId: string }>('POST', `/orgs/${seed.orgId}/forecasting/runs`, {
    targetKey: 'completed_operations', horizonDays: 7,
  });
  const otherRun = await request.get(
    `${API}/orgs/${empty.orgId}/forecasting/runs/${run.runId}`, { headers: emptyAuth });
  expect(otherRun.status()).toBe(404);
  const otherList = await request.get(
    `${API}/orgs/${empty.orgId}/forecasting/runs`, { headers: emptyAuth });
  expect(otherRun.status()).toBe(404);
  expect((await otherList.json() as unknown[]).length).toBe(0);

  // Copilot uses the same structured forecasting service.
  await page.goto(`/org/${seed.orgId}/copilot`);
  await expect(page.getByRole('heading', { level: 1, name: 'Laboratory Copilot' }))
    .toBeVisible({ timeout: 20000 });
  const before = await page.locator('article').count();
  await page.getByLabel('Ask the copilot').fill('Forecast production volume for next week');
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.locator('article')).toHaveCount(before + 1, { timeout: 20000 });
  const reply = page.locator('article').last();
  await expect(reply.getByRole('heading', { name: 'Production forecast', exact: true }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-copilot-en.png');

  // Mobile.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/forecasting`);
  await expect(page.getByRole('heading', { level: 1, name: 'Production forecasting' }))
    .toBeVisible({ timeout: 20000 });
  await page.getByRole('heading', { name: 'Forecast readiness' }).scrollIntoViewIfNeeded();
  await shot(page, 'fc-mobile-en.png');

  // Persian RTL.
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seed.orgId}/forecasting`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: /پیش‌بینی تولید/ }))
    .toBeVisible({ timeout: 20000 });
  await shot(page, 'fc-rtl-fa.png');
});
