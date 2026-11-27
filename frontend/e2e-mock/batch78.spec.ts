// Batch78 mocked-interaction coverage: job pack assembly + readiness,
// board stage/priority URL filters + waiting-on + age, undated queue,
// queue taskUndated filter, reports rework cell, workbench task anchor.
// Auth + org are real (isolated Test API); page data comes from route mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const TASKS = [
  { taskId: 't-open', caseId: 'case-1', kind: 'Standard', parentTaskId: null, title: 'Mill coping', notes: 'Use shade A2', status: 'Open', priority: 'High', assignedMembershipId: 'm-1', requiredSkillId: null, dueDate: null, statusNote: null, createdByMembershipId: 'm-1', createdAtUtc: '2026-10-01T10:00:00Z', startedAtUtc: null, completedAtUtc: null },
  { taskId: 't-blocked', caseId: 'case-1', kind: 'Standard', parentTaskId: null, title: 'Stain glaze', notes: null, status: 'Blocked', priority: 'Normal', assignedMembershipId: 'm-1', requiredSkillId: null, dueDate: '2026-11-01', statusNote: 'Waiting for mill', createdByMembershipId: 'm-1', createdAtUtc: '2026-10-02T10:00:00Z', startedAtUtc: '2026-10-03T10:00:00Z', completedAtUtc: null },
  { taskId: 't-done', caseId: 'case-1', kind: 'Rework', parentTaskId: null, title: 'Rework shade', notes: null, status: 'Completed', priority: 'Urgent', assignedMembershipId: 'm-1', requiredSkillId: null, dueDate: null, statusNote: null, createdByMembershipId: 'm-1', createdAtUtc: '2026-09-20T10:00:00Z', startedAtUtc: '2026-09-21T10:00:00Z', completedAtUtc: '2026-09-22T10:00:00Z' },
];

const DEPS = [
  { taskId: 't-blocked', dependsOnTaskId: 't-open', dependsOnTitle: 'Mill coping', dependsOnStatus: 'Open', createdAtUtc: '2026-10-03T10:00:00Z' },
];

const CASE = {
  caseId: 'case-1', caseNumber: 'C-7801', status: 'Accepted', clinicName: 'Mock Clinic',
  patientRef: 'P-78', priority: 'Normal', dueDate: null, notes: null,
  assignedMembershipId: null, createdAtUtc: '2026-10-01T10:00:00Z',
};

const APPROVALS = {
  items: [
    { approvalId: 'ap-1', caseId: 'case-1', assetId: 'a-1', assetVersion: 2, decision: 'Approved', reason: 'Fits margins', createdByMembershipId: 'm-1', createdAtUtc: '2026-10-04T10:00:00Z' },
    { approvalId: 'ap-0', caseId: 'case-1', assetId: 'a-0', assetVersion: 1, decision: 'Approved', reason: 'First pass', createdByMembershipId: 'm-1', createdAtUtc: '2026-10-02T10:00:00Z' },
  ],
  pinnedApprovalId: 'ap-1',
};

const ASSETS = [
  { assetId: 'a-1', fileName: 'coping-v2.stl', contentType: 'model/stl', sizeBytes: 1234, createdAtUtc: '2026-10-04T10:00:00Z', version: 2, supersedesAssetId: 'a-0' },
];

const RESERVATIONS = {
  items: [
    { reservationId: 'res-1', itemId: 'item-1', itemSku: 'ZR-1', quantity: 10, remainingQty: 10, status: 'Active', locationName: 'Main' },
  ],
  total: 1,
};

const MOVEMENTS = {
  items: [
    { movementId: 'mov-1', type: 'Reserve', quantity: 10, unit: 'g', itemSku: 'ZR-1', createdAtUtc: '2026-10-05T10:00:00Z' },
  ],
  total: 1,
};

const EVENTS = [
  { caseEventId: 'e-1', action: 'case.task-created', actorMembershipId: 'm-1', reason: null, createdAtUtc: '2026-10-01T10:00:00Z' },
  { action: 'case.design-approved', actorMembershipId: 'm-1', reason: null, createdAtUtc: '2026-10-04T10:00:00Z', caseEventId: 'e-2' },
];

async function mockProduction(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/orgs/*/cases*', async (route) => {
    const url = new URL(route.request().url());
    if (url.searchParams.get('includeClosed') === 'false') {
      await route.fulfill({ json: { items: [{ caseId: 'case-1', caseNumber: 'C-7801', status: 'Accepted', patientRef: 'P-78', priority: 'Normal' }], total: 1 } });
      return;
    }
    await route.fulfill({ json: { items: [], total: 0 } });
  });
  await page.route('**/api/v1/orgs/*/tasks*', async (route) => {
    const url = new URL(route.request().url());
    const status = url.searchParams.get('status') ?? '';
    const kind = url.searchParams.get('kind') ?? '';
    const priority = url.searchParams.get('priority') ?? '';
    const undated = url.searchParams.get('undatedOnly') === 'true';
    const assignedTo = url.searchParams.get('assignedTo') ?? '';
    const items = TASKS.filter((x) =>
      (!status || x.status === status) &&
      (!kind || x.kind === kind) &&
      (!priority || x.priority === priority) &&
      (!undated || !x.dueDate) &&
      (!assignedTo || (assignedTo === 'me' ? x.assignedMembershipId === 'm-1' : true)));
    await route.fulfill({ json: { items, total: items.length } });
  });
  await page.route('**/api/v1/tasks/t-blocked/dependencies', (route) => route.fulfill({ json: DEPS }));
  await page.route('**/api/v1/orgs/*/members', (route) =>
    route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
  await page.route('**/api/v1/orgs/*/skills', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/exceptions', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/inventory/reservations*', (route) =>
    route.fulfill({ json: RESERVATIONS }));
  await page.route('**/api/v1/orgs/*/inventory/movements*', (route) =>
    route.fulfill({ json: MOVEMENTS }));
  await page.route('**/api/v1/cases/case-1/tasks*', (route) =>
    route.fulfill({ json: { items: TASKS, total: TASKS.length } }));
  await page.route('**/api/v1/cases/case-1/approvals', (route) => route.fulfill({ json: APPROVALS }));
  await page.route('**/api/v1/cases/case-1/attachments', (route) => route.fulfill({ json: ASSETS }));
  await page.route('**/api/v1/cases/case-1/inspections', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-1/events', (route) => route.fulfill({ json: EVENTS }));
  await page.route('**/api/v1/cases/case-1', (route) => route.fulfill({ json: CASE }));
}

test.describe('batch78 production planning (mocked API)', () => {
  test('board stage and priority persist in URL, blocked cards explain waiting-on, age shows', async ({ page, request }) => {
    const org = await seedOrg(request, 'b78board');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockProduction(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/production?tab=board`);

    const board = page.locator('section', { has: page.getByRole('heading', { name: 'Open' }) });
    await expect(board.getByText('Mill coping').first()).toBeVisible();
    // Age badge uses recorded timestamps, never an SLA.
    await expect(board.getByText(/in stage \d+d/).first()).toBeVisible();
    const blocked = page.locator('section', { has: page.getByRole('heading', { name: 'Blocked' }) });
    await expect(blocked.getByText('Stain glaze').first()).toBeVisible();
    await blocked.getByRole('button', { name: /Waiting on/ }).click();
    await expect(blocked.getByText('Mill coping')).toBeVisible();
    await expect(blocked.getByText('Open', { exact: true }).first()).toBeVisible();
    await blocked.getByRole('button', { name: /Waiting on/ }).click();
    // Priority filter commits to the URL and narrows the column.
    await page.getByLabel('Priority').selectOption('Urgent');
    await expect.poll(() => page.url()).toContain('priority=Urgent');
    await expect(board.getByText('Mill coping')).toHaveCount(0);

    // Technician workspace: skill context, per-task job-pack link.
    await page.goto(`/org/${org.orgId}/production?tab=mine`);
    await expect(page.getByRole('link', { name: 'Manufacturing job pack' }).first()).toHaveAttribute(
      'href', `/org/${org.orgId}/cases/case-1/job-pack`);
  });

  test('undated queue lists dateless open work with honest hint and queue drill', async ({ page, request }) => {
    const org = await seedOrg(request, 'b78undated');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockProduction(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/production?tab=deadlines`);

    const undated = page.locator('section', { has: page.getByRole('heading', { name: 'Undated' }) });
    await expect(undated.getByText('Mill coping').first()).toBeVisible();
    await expect(undated.getByText(/not overdue, just unscheduled/)).toBeVisible();
    const drill = undated.getByRole('link', { name: /View all/ });
    await expect(drill).toHaveAttribute('href', `/org/${org.orgId}/queue?view=tasks&taskStatus=Open&taskUndated=1`);
  });

  test('job pack assembles pinned design, tasks, materials, and timeline with readiness', async ({ page, request }) => {
    const org = await seedOrg(request, 'b78pack');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockProduction(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-1/job-pack`);

    await expect(page.getByRole('heading', { name: 'Manufacturing job pack' })).toBeVisible();
    await expect(page.getByText('C-7801').first()).toBeVisible();
    // Readiness: pinned design verified, tasks partial, materials present, QC clean.
    const readiness = page.locator('section', { has: page.getByRole('heading', { name: 'Production readiness' }) });
    await expect(readiness.getByText('v2')).toBeVisible();
    // Pinned version shown, never silently substituted: v1 untouched.
    const design = page.locator('section', { has: page.getByRole('heading', { name: 'Approved design' }) });
    await expect(design.getByText('coping-v2.stl').first()).toBeVisible();
    await expect(design.getByRole('link', { name: 'Open in Studio' }).first()).toHaveAttribute(
      'href', `/org/${org.orgId}/studio?caseId=case-1&assetId=a-1`);
    // Tasks with instructions, materials with reservations, timeline with events.
    await expect(page.getByText('Use shade A2')).toBeVisible();
    await expect(page.getByText('ZR-1').first()).toBeVisible();
    await expect(page.getByText('case.design-approved')).toBeVisible();
    await expect(page.getByRole('button', { name: 'Print' })).toBeVisible();
  });

  test('queue undated filter commits to URL and reports rework drills to board', async ({ page, request }) => {
    const org = await seedOrg(request, 'b78queue');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockProduction(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/queue?view=tasks`);

    await page.getByLabel('Undated').check();
    await expect.poll(() => page.url()).toContain('taskUndated=1');
    await expect(page.getByText('Mill coping').first()).toBeVisible();

    await page.goto(`/org/${org.orgId}/reports`);
    const rework = page.locator('section', { has: page.getByRole('heading', { name: 'Rework', exact: true }) });
    await expect(rework.getByRole('link', { name: /Open/ }).first()).toHaveAttribute(
      'href', `/org/${org.orgId}/production?tab=board&kind=Rework`);
  });
});
