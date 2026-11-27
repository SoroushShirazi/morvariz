// Batch84 mocked: task operations traveler + studio tooth measurement.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', clinicId: 'c-1',
  clinicName: 'Mock Clinic', dentistId: null, dentistName: null, patientRef: 'P-9',
  priority: 'Normal', dueDate: null, notes: null, assignedMembershipId: null,
  workflowVersion: 1, hasSnapshot: false, createdAtUtc: '2026-10-01T10:00:00Z',
  lineCount: 1, revisionCount: 0,
};

const TASK = {
  taskId: 'task-1', caseId: 'case-9', kind: 'Standard', title: 'Mill crown',
  status: 'Open', priority: 'Normal', assignedMembershipId: null, requiredSkillId: null,
  notes: null, dueDate: null, statusNote: null, createdByMembershipId: 'm-1',
  createdAtUtc: '2026-10-01T10:00:00Z', startedAtUtc: null, completedAtUtc: null, parentTaskId: null,
};

let operations: { operationId: string; type: string; status: string; startedAtUtc: string | null; completedAtUtc: string | null; outcome: string | null }[] = [];
let observations: { observationId: string; item: string; observedValue: string; result: string | null }[] = [];

async function mockCase(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/operations/overview*', (route) => route.fulfill({
    json: { caseId: 'case-9', status: 'Accepted', stage: 'Production', writesBlocked: false, blockers: [], nextActions: [], unavailable: [] },
  }));
  await page.route('**/api/v1/cases/case-9/handoffs*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/tasks**', async (route) => {
    const url = route.request().url();
    const method = route.request().method();
    if (url.includes('/operations')) {
      const body = method === 'POST' ? (route.request().postDataJSON() as { type?: string; outcome?: string; reason?: string } | null) : null;
      if (method === 'GET') {
        await route.fulfill({ json: operations });
      } else if (url.endsWith('/operations')) {
        const row = { operationId: 'op-1', type: body?.type ?? 'sinter', status: 'Pending', startedAtUtc: null, completedAtUtc: null, outcome: null };
        operations = [row];
        await route.fulfill({ json: row, status: 201 });
      } else if (url.endsWith('/start')) {
        operations = operations.map((o) => ({ ...o, status: 'InProgress', startedAtUtc: '2026-10-05T10:00:00Z' }));
        await route.fulfill({ json: operations[0] });
      } else if (url.endsWith('/complete')) {
        operations = operations.map((o) => ({ ...o, status: 'Done', completedAtUtc: '2026-10-05T11:00:00Z', outcome: body?.outcome ?? null }));
        await route.fulfill({ json: operations[0] });
      } else {
        await route.fulfill({ json: operations[0] ?? {} });
      }
      return;
    }
    if (method !== 'GET') {
      await route.fulfill({ status: 405, json: { title: 'Method not allowed' } });
      return;
    }
    await route.fulfill({ json: { items: [TASK], total: 1 } });
  });
  await page.route('**/api/v1/cases/case-9/events*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/attachments*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/lines*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/notes*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/approvals*', (route) => route.fulfill({ json: { items: [], pinnedApprovalId: null } }));
  await page.route('**/api/v1/cases/case-9/revision-requests*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/revisions*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/inspections**', (route) => {
    if (route.request().url().includes('/observations')) {
      if (route.request().method() === 'GET') {
        void route.fulfill({ json: observations });
        return;
      }
      const body = route.request().postDataJSON() as { item: string; observedValue: string } | null;
      const row = { observationId: 'o-1', item: body?.item ?? '', observedValue: body?.observedValue ?? '', result: null };
      observations = [row];
      void route.fulfill({ json: row, status: 201 });
      return;
    }
    void route.fulfill({ json: [{ inspectionId: 'insp-1', caseId: 'case-9', taskId: 'task-1', verdict: 'Fail', reason: 'chip', inspectorMembershipId: 'm-1', createdAtUtc: '2026-10-04T10:00:00Z' }] });
  });
  await page.route('**/api/v1/cases/case-9/tickets*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/cases/case-9/feedback*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/preflight*', (route) => route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', ready: true, blockers: 0, warnings: 0, evaluatedAtUtc: '2026-10-01T10:00:00Z', findings: [] } }));
  await page.route('**/api/v1/cases/case-9/chart*', (route) => route.fulfill({ json: { teeth: [], unmappedLines: [] } }));
  await page.route('**/api/v1/orgs/*/members*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/skills*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/invoices*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/orgs/*/cases/case-9/shipments*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/inventory/reservations*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/orgs/*/inventory/movements*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
}

test.describe('batch84 manufacturing traveler (mocked API)', () => {
  test('operations record, start, and complete through the task row', async ({ page, request }) => {
    operations = [];
    const org = await seedOrg(request, 'b84o');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCase(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9`);
    await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: /Manufacturing operations/ }).click();
    await expect(page.getByText('No operations recorded for this task yet.')).toBeVisible();
    await page.getByPlaceholder('Operation step, e.g. mill, sinter, polish…').fill('sinter');
    await page.getByRole('button', { name: 'Record operation' }).click();
    await expect(page.getByText('sinter').first()).toBeVisible({ timeout: 15000 });
    const opRow = page.getByText('sinter', { exact: true }).locator('xpath=ancestor::li[1]');
    await opRow.getByRole('button', { name: 'Start' }).click();
    await expect(page.getByText('InProgress').first()).toBeVisible({ timeout: 15000 });
    await page.getByPlaceholder('Outcome or note for complete / skip…').fill('within spec');
    await opRow.getByRole('button', { name: 'Complete' }).click();
    await expect(page.getByText('Done').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('within spec').first()).toBeVisible();
  });

  test('inspection observations record measured values separately from evaluation', async ({ page, request }) => {
    observations = [];
    const org = await seedOrg(request, 'b84q');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCase(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9`);
    await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: /^Observations/ }).click();
    await expect(page.getByText('No observations recorded for this inspection yet.')).toBeVisible();
    await page.getByPlaceholder('What was observed…').fill('Margin integrity');
    await page.getByPlaceholder('Measured value…').fill('continuous, no gap');
    await page.getByRole('button', { name: 'Record operation' }).click();
    await expect(page.getByText('Margin integrity').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('continuous, no gap').first()).toBeVisible();
  });
});
