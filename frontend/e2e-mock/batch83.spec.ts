// Batch83 mocked: Case360 operations + handoffs sections, team queue buckets.
// Real auth on isolated Test API; page data from route mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', clinicId: 'c-1',
  clinicName: 'Mock Clinic', dentistId: null, dentistName: null, patientRef: 'P-9',
  priority: 'Normal', dueDate: null, notes: null, assignedMembershipId: null,
  workflowVersion: 1, hasSnapshot: false, createdAtUtc: '2026-10-01T10:00:00Z',
  lineCount: 1, revisionCount: 0,
};

const OVERVIEW = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', priority: 'Normal',
  clinicId: 'c-1', assignedMembershipId: null, dueDate: null,
  createdAtUtc: '2026-10-01T10:00:00Z', stage: 'QualityAttention', writesBlocked: false,
  assets: { total: 1, latestVersion: 1 },
  handoffs: { total: 1, active: 1 },
  production: { open: 1 },
  quality: { latest: [{ verdict: 'Fail' }], failsWithoutRework: [{ inspectionId: 'i-1' }] },
  reviews: { open: 1 },
  tickets: { open: 0 },
  shipments: { total: 0 },
  finance: { total: 1 },
  inventory: { movements: 0, activeReservations: 0 },
  blockers: [
    { code: 'rework-missing', severity: 'blocking', message: 'Failed inspection has no rework task yet.', href: '/org/o/cases/case-9#inspection-i-1', resolvableByMe: true },
  ],
  nextActions: [
    { key: 'create-handoff', label: 'Create design handoff', allowed: true, reason: null, href: '/org/o/studio?caseId=case-9' },
    { key: 'submit', label: 'Submit case', allowed: false, reason: 'Only draft cases can be submitted.', href: '/org/o/cases/case-9' },
  ],
  unavailable: ['inventory'],
};

let handoffs: { handoffId: string; assetVersion: number; taskId: string | null; status: string; note: string | null; createdAtUtc: string }[] = [];

async function mockCase(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/operations/overview', (route) => route.fulfill({ json: OVERVIEW }));
  await page.route('**/api/v1/cases/case-9/handoffs', async (route) => {
    if (route.request().method() === 'GET') await route.fulfill({ json: handoffs });
  });
  await page.route('**/api/v1/cases/case-9/handoffs/*/cancel', async (route) => {
    handoffs = handoffs.map((h) => ({ ...h, status: 'Cancelled' }));
    await route.fulfill({ json: { ...handoffs[0], status: 'Cancelled' } });
  });
  await page.route('**/api/v1/cases/case-9/events*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/attachments*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/lines*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/notes*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/approvals*', (route) => route.fulfill({ json: { items: [], pinnedApprovalId: null } }));
  await page.route('**/api/v1/cases/case-9/revision-requests*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/revisions*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/tasks*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/cases/case-9/inspections*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/tickets*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/cases/case-9/feedback*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/preflight*', (route) => route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', ready: true, blockers: 0, warnings: 0, evaluatedAtUtc: '2026-10-01T10:00:00Z', findings: [] } }));
  await page.route('**/api/v1/cases/case-9/chart*', (route) => route.fulfill({ json: { teeth: [], unmappedLines: [] } }));
  await page.route('**/api/v1/orgs/*/members*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/skills*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/invoices*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/orgs/*/cases/case-9/shipments', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/inventory/reservations*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/orgs/*/inventory/movements*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
}

test.describe('batch83 case operations (mocked API)', () => {
  test('operations overview shows derived stage, blockers, and gated actions', async ({ page, request }) => {
    const org = await seedOrg(request, 'b83o');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCase(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9`);
    await expect(page.getByRole('heading', { name: 'Operations overview' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('QualityAttention').first()).toBeVisible();
    await expect(page.getByText('Failed inspection has no rework task yet.').first()).toBeVisible();
    await expect(page.getByText('Blocking').first()).toBeVisible();
    // Allowed action navigates; disallowed action names its reason, not a button.
    await expect(page.getByRole('link', { name: 'Create design handoff' })).toBeVisible();
    await expect(page.getByText(/Only draft cases can be submitted/).first()).toBeVisible();
    await expect(page.getByText(/Unavailable sections/).first()).toBeVisible();
  });

  test('handoffs section lists versions and cancels without deleting', async ({ page, request }) => {
    handoffs = [{ handoffId: 'h-1', assetVersion: 1, taskId: 'task-1', status: 'Active', note: null, createdAtUtc: '2026-10-04T10:00:00Z' }];
    const org = await seedOrg(request, 'b83h');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockCase(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-9`);
    await expect(page.getByRole('heading', { name: 'Design handoff', exact: true }).first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByRole('link', { name: 'Open production task' })).toHaveAttribute(
      'href', `#task-task-1`);
    await page.getByRole('button', { name: 'Cancel handoff' }).click();
    await expect(page.getByText('Cancelled').first()).toBeVisible({ timeout: 15000 });
  });

  test('team queues surface incoming handoffs and team rework', async ({ page, request }) => {
    const org = await seedOrg(request, 'b83w');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/workbench/overview', (route) => route.fulfill({
      json: {
        tasksOpen: 0, tasksInProgress: 0, tasksBlocked: 0, ticketsOpen: 0,
        ticketsInProgress: 0, ticketsWaiting: 0, casesMine: 0, reviewsMine: 0,
        reworkMine: 0, notificationsUnread: 0, tasksUnassigned: null,
        ticketsUnassigned: null, handoffsIncoming: 1, reworkTeam: 1,
      },
    }));
    await page.route('**/api/v1/workbench/items*', async (route) => {
      const bucket = new URL(route.request().url()).searchParams.get('bucket');
      if (bucket === 'handoff-incoming') {
        await route.fulfill({ json: { items: [{ kind: 'handoff', id: 'h-1', title: 'Handoff v1', status: 'Active', caseId: 'case-9', caseNumber: null, createdAtUtc: '2026-10-04T10:00:00Z', dueDate: null, reason: 'action-required' }], total: 1 } });
      } else if (bucket === 'rework-team') {
        await route.fulfill({ json: { items: [{ kind: 'rework', id: 'task-9', title: 'Rework crown', status: 'Open', caseId: 'case-9', caseNumber: null, createdAtUtc: '2026-10-04T10:00:00Z', dueDate: null, reason: 'action-required' }], total: 1 } });
      } else {
        await route.fulfill({ json: { items: [], total: 0 } });
      }
    });
    await page.route('**/api/v1/cases/case-9', (route) =>
      route.fulfill({ json: { caseId: 'case-9', caseNumber: 'C-9', status: 'Accepted' } }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/work`);
    await expect(page.getByRole('heading', { name: 'Workbench' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: /Incoming handoffs · 1/ }).click();
    await expect(page.getByText('Handoff v1').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Handoff v1').first().click();
    await expect(page.getByRole('link', { name: /Open record/ })).toHaveAttribute(
      'href', `/org/${org.orgId}/cases/case-9#case-handoffs`);
    await page.getByRole('button', { name: 'Back to workbench' }).click();
    await page.getByRole('button', { name: /Team rework · 1/ }).click();
    await expect(page.getByText('Rework crown').first()).toBeVisible({ timeout: 15000 });
  });
});
