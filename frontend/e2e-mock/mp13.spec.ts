// MP13 mocked UI regression: workspace shell, tabs, specification save contract,
// honest empty-asset state, and RTL/mobile containment. Real persistence is
// proven separately in e2e/design-workspace.spec.ts.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const LINE = {
  caseLineId: 'line-1', tooth: '11', catalogCode: 'CR', catalogName: 'Zirconia Crown',
  shade: 'A2', shadeSystem: null, material: 'Zirconia', quantity: 1, status: 'Active',
  prosthesisGroupId: null, unitRole: null, notes: null,
};

const ASSET = {
  assetId: 'asset-1', fileName: 'design.stl', contentType: 'model/stl', sizeBytes: 2048,
  version: 1, supersedesAssetId: null, role: 'upper-arch', createdAtUtc: '2026-11-01T10:00:00Z',
  sha256: 'a'.repeat(64),
};

function workspace(overrides: Record<string, unknown> = {}) {
  return {
    caseId: 'case-13', caseNumber: 'C-1300', caseStatus: 'Accepted', patientRef: 'P-13',
    clinicName: 'Mock Clinic', dentistName: 'Dr. Mock', priority: 'Normal', dueDate: null,
    assignedMembershipId: null, numberingSystem: 'FDI', caseNotes: null,
    lines: [LINE], assets: [ASSET], design: null, revisions: [], annotations: [],
    approvals: [], pinnedApprovalId: null, handoffs: [], measurements: [],
    canEdit: true, canReview: true, canHandoff: true, canDownloadAssets: true,
    ...overrides,
  };
}

async function mock(page: import('@playwright/test').Page, payload = workspace()) {
  await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: [{ membershipId: 'm-1', userName: 'E2E User' }] }));
  await page.route('**/api/v1/cases/case-13/tasks*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/cases/case-13/design-workspace', (route) => route.fulfill({ json: payload }));
  await page.route('**/api/v1/cases/case-13/design', async (route) => {
    if (route.request().method() === 'PUT') {
      await route.fulfill({ json: { ...payload.design, objective: 'Saved objective' } });
      return;
    }
    await route.fulfill({ json: payload });
  });
}

test('workspace renders case context, tabs, prescription, and empty states', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp13m');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await mock(page);
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/design/case-13`);
  await expect(page.getByRole('heading', { name: 'Restoration design' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('C-1300')).toBeVisible();
  await expect(page.getByText('No design brief recorded yet.')).toBeVisible();
  await expect(page.getByRole('tab', { name: 'Design canvas' })).toBeVisible();
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await expect(page.getByText('Prescription (read-only)')).toBeVisible();
  await expect(page.getByText('Zirconia Crown').first()).toBeVisible();
  await expect(page.getByText('Zirconia').first()).toBeVisible();
  await page.getByRole('tab', { name: 'Observations' }).click();
  await expect(page.getByText('No observations recorded.')).toBeVisible();
  await page.getByRole('tab', { name: 'Revisions' }).click();
  await expect(page.getByText('No specification revision yet.').first()).toBeVisible();
  await page.getByRole('tab', { name: 'Review' }).click();
  await expect(page.getByText('No design decision recorded.')).toBeVisible();
  await page.getByRole('tab', { name: 'Handoff' }).click();
  await expect(page.getByText('No active design handoff.')).toBeVisible();
});

test('specification save sends the brief and panel stays within a 390px viewport', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp13s');
  await page.setViewportSize({ width: 390, height: 844 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  let body: Record<string, unknown> | null = null;
  await page.route('**/api/v1/orgs/*/members', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/v1/cases/case-13/tasks*', (route) => route.fulfill({ json: { items: [], total: 0 } }));
  await page.route('**/api/v1/cases/case-13/design-workspace', (route) => route.fulfill({ json: workspace() }));
  await page.route('**/api/v1/cases/case-13/design', async (route) => {
    if (route.request().method() === 'PUT') {
      body = route.request().postDataJSON() as Record<string, unknown>;
      await route.fulfill({ json: { designId: 'd-1', objective: 'Full contour', constraints: '', handoffNotes: '', sourceAssetId: 'asset-1', sourceAssetVersion: 1, updatedByMembershipId: 'm-1', createdAtUtc: '2026-11-01T10:00:00Z', updatedAtUtc: '2026-11-01T10:00:00Z', rowVersion: 'AAAA' } });
      return;
    }
    await route.fulfill({ json: workspace() });
  });
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/design/case-13`);
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await page.getByLabel('Design objective').fill('Full contour');
  await page.getByLabel('Working source file').selectOption('asset-1');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect.poll(() => body?.objective).toBe('Full contour');
  expect(body?.expectedRowVersion).toBeNull();
  expect(body?.sourceAssetId).toBe('asset-1');
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(1);
});

test('missing 3D asset is stated honestly, not faked', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp13e');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await mock(page, workspace({ assets: [], canDownloadAssets: true }));
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/design/case-13`);
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await expect(page.getByText('Select a source file to inspect it.')).toBeVisible();
  await expect(page.getByText('No supported 3D file is linked to this case.')).toBeVisible();
});
