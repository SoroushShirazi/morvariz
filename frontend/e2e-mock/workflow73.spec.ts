// Batch73 T4: real-workflow browser coverage over the exact current worktree
// (mocked API, isolated from prod data). Production board + task start,
// portal cases + note reply, CaseDetail QC inspections + record.
// Auth + org are real (isolated Test API); page data comes from the mocks.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const TASKS = [
  { taskId: 'task-1', caseId: 'case-1', kind: 'Lab', title: 'Mill Crown', status: 'Open', priority: 'Normal', assignedMembershipId: 'm-1', dueDate: null, statusNote: null },
  { taskId: 'task-2', caseId: 'case-2', kind: 'Lab', title: 'Glaze Bridge', status: 'InProgress', priority: 'Normal', assignedMembershipId: null, dueDate: null, statusNote: null },
];

const PORTAL_CASES = {
  items: [
    { caseId: 'pc-1', caseNumber: 'P-1001', status: 'Accepted', clinicName: 'Mock Clinic', dentistName: 'Dr Mock', patientRef: 'PAT-1', priority: 'Normal', dueDate: null, lineCount: 2, createdAtUtc: '2026-10-01T10:00:00Z' },
  ],
  total: 1,
};

const PORTAL_DETAIL = {
  caseId: 'pc-1', caseNumber: 'P-1001', status: 'Accepted', clinicName: 'Mock Clinic',
  dentistName: 'Dr Mock', patientRef: 'PAT-1', priority: 'Normal', dueDate: null,
  lineCount: 2, createdAtUtc: '2026-10-01T10:00:00Z',
  lines: [{ tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, status: 'Accepted' }],
};

const CASE_DETAIL = {
  caseId: 'case-1', caseNumber: 'C-7001', status: 'Accepted', clinicId: 'clinic-1',
  clinicName: 'Mock Clinic', dentistName: null, patientRef: 'PAT-7', priority: 'Normal',
  dueDate: null, notes: null, assignedMembershipId: null, workflowVersion: 1,
  hasSnapshot: false, lineCount: 1, revisionCount: 0, createdAtUtc: '2026-10-01T10:00:00Z',
};

test.describe('workflows on current worktree (mocked API)', () => {
  test('production board buckets tasks and starts an open row', async ({ page, request }) => {
    const org = await seedOrg(request, 'w73prod');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/orgs/*/tasks*', async (route) => {
      const url = new URL(route.request().url());
      const status = url.searchParams.get('status');
      const items = status ? TASKS.filter((t) => t.status === status) : TASKS;
      await route.fulfill({ json: { items, total: items.length } });
    });
    await page.route('**/api/v1/orgs/*/members', (route) =>
      route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
    await page.route('**/api/v1/orgs/*/exceptions', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/tasks/task-1/start', (route) => route.fulfill({ json: {} }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/production`);

    await expect(page.getByText('Mill Crown').first()).toBeVisible();
    await expect(page.getByText('Glaze Bridge').first()).toBeVisible();
    await Promise.all([
      page.waitForResponse((r) => r.url().includes('/tasks/task-1/start') && r.request().method() === 'POST'),
      page.getByRole('button', { name: 'Start: Mill Crown' }).click(),
    ]);
  });

  test('portal lists cases and posts a note reply', async ({ page, request }) => {
    const org = await seedOrg(request, 'w73portal');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/portal/cases*', async (route) => {
      if (route.request().method() !== 'GET') { await route.continue(); return; }
      await route.fulfill({ json: PORTAL_CASES });
    });
    await page.route('**/api/v1/portal/cases/pc-1', (route) => route.fulfill({ json: PORTAL_DETAIL }));
    await page.route('**/api/v1/portal/cases/pc-1/shipments', (route) => route.fulfill({ json: [] }));
    await page.route('**/api/v1/portal/cases/pc-1/files', (route) => route.fulfill({ json: [] }));
    const notes = [{ noteId: 'n-1', body: 'Shade confirmed', createdAtUtc: '2026-10-02T10:00:00Z', isMine: false, replyToNoteId: null }];
    await page.route('**/api/v1/portal/cases/pc-1/notes', async (route) => {
      if (route.request().method() === 'POST') {
        notes.push({ noteId: 'n-2', body: 'Thanks, proceeding', createdAtUtc: '2026-10-03T10:00:00Z', isMine: true, replyToNoteId: null });
        await route.fulfill({ json: {} });
        return;
      }
      await route.fulfill({ json: notes });
    });
    await loginUI(page, org.email, org.password);
    await page.goto('/portal');

    await expect(page.getByText('P-1001').first()).toBeVisible();
    await page.getByRole('link', { name: /P-1001/ }).first().click();
    await expect(page.getByText('Shade confirmed')).toBeVisible();
    await page.getByLabel(/Write your reply/).fill('Thanks, proceeding');
    await Promise.all([
      page.waitForResponse((r) => r.url().endsWith('/portal/cases/pc-1/notes') && r.request().method() === 'POST'),
      page.getByRole('button', { name: 'Send' }).click(),
    ]);
    await expect(page.getByText('Thanks, proceeding')).toBeVisible();
  });

  test('case detail QC lists inspections and records a verdict', async ({ page, request }) => {
    const org = await seedOrg(request, 'w73qc');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await page.route('**/api/v1/cases/case-1', async (route) => {
      if (route.request().method() !== 'GET') { await route.continue(); return; }
      await route.fulfill({ json: CASE_DETAIL });
    });
    await page.route('**/api/v1/cases/case-1/tasks*', (route) =>
      route.fulfill({ json: { items: TASKS, total: TASKS.length } }));
    const inspections = [
      { inspectionId: 'insp-1', caseId: 'case-1', taskId: null, verdict: 'Fail', reason: 'Shade off', inspectorMembershipId: 'm-1', createdAtUtc: '2026-10-02T10:00:00Z' },
    ];
    await page.route('**/api/v1/cases/case-1/inspections', async (route) => {
      if (route.request().method() === 'POST') {
        await route.fulfill({ json: {} });
        return;
      }
      await route.fulfill({ json: inspections });
    });
    await page.route('**/api/v1/orgs/*/members', (route) =>
      route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
    await page.route('**/api/v1/orgs/*/skills', (route) => route.fulfill({ json: [] }));
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/cases/case-1`);

    await expect(page.getByText('Shade off')).toBeVisible();
    await page.getByRole('combobox', { name: 'Record inspection' }).selectOption('Pass');
    await Promise.all([
      page.waitForResponse((r) => r.url().endsWith('/cases/case-1/inspections') && r.request().method() === 'POST'),
      page.getByRole('button', { name: 'Record inspection' }).click(),
    ]);
  });
});
