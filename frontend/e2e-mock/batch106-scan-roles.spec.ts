// Batch106 mocked: scan-role assignment on case↔asset links — role groups,
// assignment persists via the role endpoint, unassigned bucket preserved.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const CASE = {
  caseId: 'case-9', caseNumber: 'C-9001', status: 'Accepted', clinicId: 'c-1',
  clinicName: 'Mock Clinic', dentistId: null, dentistName: null, patientRef: 'P-9',
  priority: 'Normal', dueDate: null, notes: null, assignedMembershipId: null,
  workflowVersion: 1, hasSnapshot: false, createdAtUtc: '2026-10-01T10:00:00Z',
  lineCount: 1, revisionCount: 0,
};

let attachments: { assetId: string; fileName: string; contentType: string; sizeBytes: number; createdAtUtc: string; version: number; role: string | null }[] = [];

async function mockStudio(page: import('@playwright/test').Page) {
  attachments = [
    { assetId: 'a-upper', fileName: 'upper.stl', contentType: 'model/stl', sizeBytes: 1024, createdAtUtc: '2026-10-01T10:00:00Z', version: 1, role: 'upper-arch' },
    { assetId: 'a-loose', fileName: 'loose.stl', contentType: 'model/stl', sizeBytes: 2048, createdAtUtc: '2026-10-01T10:00:00Z', version: 1, role: null },
  ];
  await page.route('**/api/v1/cases/case-9', (route) => route.fulfill({ json: CASE }));
  await page.route('**/api/v1/cases/case-9/attachments', async (route) => {
    if (route.request().method() === 'GET') {
      await route.fulfill({ json: attachments });
      return;
    }
    await route.fulfill({ json: {} });
  });
  await page.route('**/api/v1/cases/case-9/attachments/*/role', async (route) => {
    const parts = route.request().url().split('/attachments/')[1].split('/role');
    const id = parts[0];
    const body = route.request().postDataJSON() as { role: string | null } | null;
    const row = attachments.find((a) => a.assetId === id);
    if (!row) {
      await route.fulfill({ status: 404, json: { title: 'Not found' } });
      return;
    }
    row.role = body?.role ?? null;
    await route.fulfill({ json: {} });
  });
  await page.route('**/api/v1/cases/case-9/chart*', (route) => route.fulfill({ json: { teeth: [], unmappedLines: [] } }));
  await page.route('**/api/v1/cases/case-9/measurements*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/notes*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-9/handoffs*', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/orgs/*/members*', (route) => route.fulfill({ json: [] }));
}

test.describe('batch106 scan roles (mocked API)', () => {
  test('attachments group by role and reassignment persists', async ({ page, request }) => {
    const org = await seedOrg(request, 'b106r');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockStudio(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/studio?caseId=case-9`);
    await expect(page.getByText('Upper arch (1)').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Unassigned (1)').first()).toBeVisible();
    await page.getByLabel('Scan role: loose.stl').selectOption('lower-arch');
    await expect(page.getByText('Lower arch (1)').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Unassigned (1)')).toHaveCount(0);
  });
});
