// Batch82 mocked-interaction coverage: design→production handoff panel.
// Preflight gating, confirm success, duplicate-submit 409 surfacing,
// cancel lifecycle, review-context display. Real auth on isolated Test API,
// page data from route mocks (Batch67+ pattern).
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

function tetraStl(name: string): { name: string; mimeType: string; buffer: Buffer } {
  const text = `solid ${name}
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 10 0 0
vertex 0 10 0
endloop
endfacet
endsolid ${name}`;
  return { name, mimeType: 'model/stl', buffer: Buffer.from(text, 'utf8') };
}

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', clinicName: 'Mock Clinic',
  patientRef: 'P-9', priority: 'Normal', dueDate: null, notes: null,
  assignedMembershipId: null, workflowVersion: 1, hasSnapshot: false,
  lineCount: 1, revisionCount: 0, createdAtUtc: '2026-10-01T10:00:00Z',
};

const ATTACHMENTS = [
  { assetId: 'va-1', fileName: 'v1.stl', contentType: 'model/stl', sizeBytes: 500, createdAtUtc: '2026-10-01T10:00:00Z', version: 1, supersedesAssetId: null },
];

const TASKS = [
  { taskId: 'task-1', caseId: 'case-9', kind: 'Standard', title: 'Mill crown', status: 'Open' },
];

let handoffs: { handoffId: string; assetVersion: number; taskId: string | null; status: string; note: string | null; createdAtUtc: string }[] = [];
// Race-path toggle: when true, preflight reports a stale ready:true snapshot
// even after a handoff exists (simulates preflight→POST race). Default false.
let staleReady = false;

async function mockHandoff(page: import('@playwright/test').Page) {
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/attachments', (route) => route.fulfill({ json: ATTACHMENTS }));
  await page.route('**/api/v1/cases/case-9/measurements*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/notes', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/tasks', (route) => route.fulfill({ json: TASKS }));
  await page.route('**/api/v1/cases/case-9/handoffs/preflight*', async (route) => {
    const url = new URL(route.request().url());
    const v = url.searchParams.get('assetVersion');
    const dup = handoffs.length > 0;
    const ok = v === '1';
    await route.fulfill({
      json: {
        caseId: 'case-9', assetId: 'va-1', assetVersion: 1,
        ready: staleReady ? ok : ok && !dup,
        checks: [
          { name: 'case-accepted', passed: true, detail: 'Case C-9001 is Accepted.' },
          { name: 'asset-available', passed: true, detail: 'v1.stl is available.' },
          { name: 'asset-linked', passed: true, detail: 'Asset is linked to this case.' },
          { name: 'version-exact', passed: ok, detail: ok ? 'Version 1 is the current stored version.' : 'Stale version.' },
          { name: 'org-writable', passed: true, detail: 'Organization can receive production input.' },
          { name: 'no-duplicate', passed: staleReady ? true : !dup, detail: !dup ? 'No active handoff for this exact version.' : 'An active handoff already transfers this exact version (duplicate blocked).' },
          { name: 'task-ready', passed: true, detail: "Receiving task 'Mill crown' (Open)." },
        ],
        existingActive: dup ? { handoffId: handoffs[0].handoffId } : null,
        latestApproval: 'Approved v1', openReviews: 0,
      },
    });
  });
  await page.route('**/api/v1/cases/case-9/handoffs', async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: handoffs });
      return;
    }
    if (handoffs.length > 0) {
      await route.fulfill({ status: 409, json: { title: 'Conflict', detail: 'duplicate handoff' } });
      return;
    }
    const body = route.request().postDataJSON() as { taskId?: string; note?: string };
    const row = { handoffId: 'h-1', assetVersion: 1, taskId: body.taskId ?? null, status: 'Active', note: body.note ?? null, createdAtUtc: '2026-10-04T10:00:00Z' };
    handoffs.push(row);
    await route.fulfill({ json: row, status: 201 });
  });
  await page.route('**/api/v1/cases/case-9/handoffs/*/cancel', async (route) => {
    handoffs = handoffs.map((h) => ({ ...h, status: 'Cancelled' }));
    await route.fulfill({ json: { ...handoffs[0], status: 'Cancelled' } });
  });
  await page.route('**/api/v1/orgs/*/members', (route) =>
    route.fulfill({ json: [{ membershipId: 'm-1', userName: 'Tech' }] }));
  await page.route('**/api/v1/orgs/*/assets*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/files/va-1/content', (route) =>
    route.fulfill({ body: tetraStl('v1.stl').buffer, contentType: 'model/stl' }));
  await page.route('**/api/v1/orgs/*/cases*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
}

test.describe('batch82 design handoff (mocked API)', () => {
  test('preflight gates confirm; success lists; re-preflight disables on duplicate', async ({ page, request }) => {
    handoffs = [];
    staleReady = false;
    const org = await seedOrg(request, 'b82h');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockHandoff(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    await expect(page.getByRole('heading', { name: 'Design handoff' })).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Pinned version').first()).toBeVisible();
    // Review context from preflight is displayed, not hidden.
    await expect(page.getByText(/Latest review/).first()).toBeVisible();
    // Confirm enabled only when the server reports ready.
    const confirm = page.getByRole('button', { name: 'Confirm handoff' });
    await expect(confirm).toBeEnabled({ timeout: 15000 });
    await confirm.click();
    await expect(page.getByText('Handoff recorded').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Active').first()).toBeVisible({ timeout: 15000 });
    // Re-preflight sees the new handoff: duplicate blocked, confirm disabled.
    await expect(confirm).toBeDisabled({ timeout: 15000 });
    await expect(page.getByText(/duplicate blocked/).first()).toBeVisible();
  });

  test('stale-ready race surfaces the server 409 instead of silent success', async ({ page, request }) => {
    handoffs = [];
    staleReady = true;
    const org = await seedOrg(request, 'b82r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockHandoff(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    const confirm = page.getByRole('button', { name: 'Confirm handoff' });
    await expect(confirm).toBeEnabled({ timeout: 15000 });
    await confirm.click();
    await expect(page.getByText('Handoff recorded').first()).toBeVisible({ timeout: 15000 });
    // Stale ready:true lets a second submit through; the server 409 surfaces honestly.
    await confirm.click();
    await expect(page.getByRole('alert').first()).toBeVisible({ timeout: 15000 });
    staleReady = false;
  });

  test('cancel moves the handoff to Cancelled without deleting history', async ({ page, request }) => {
    handoffs = [];
    staleReady = false;
    const org = await seedOrg(request, 'b82c');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockHandoff(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9&assetId=va-1`);
    const confirm = page.getByRole('button', { name: 'Confirm handoff' });
    await expect(confirm).toBeEnabled({ timeout: 15000 });
    await confirm.click();
    await expect(page.getByText('Handoff recorded').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Cancel handoff' }).click();
    await expect(page.getByText('Cancelled').first()).toBeVisible({ timeout: 15000 });
  });
});
