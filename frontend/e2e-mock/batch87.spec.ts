// Batch87 mocked: genealogy explorer, NCR lifecycle, templates, holds.
import { expect, test } from '../e2e/error-telemetry';
import { seedOrg, loginUI } from './helpers';

const GENEALOGY = {
  caseId: 'case-1', caseNumber: 'C-9001', status: 'Accepted', clinicName: 'Mock Clinic',
  dentistName: null, patientRef: 'P-9', revisionCount: 1,
  lines: [{ lineId: 'l-1', tooth: '11', shade: 'A2', catalogName: 'Zirconia Crown', material: 'Zirconia', status: 'Active' }],
  revisions: [{ number: 1, reason: 'intake', at: '2026-10-01T10:00:00Z' }],
  assets: [{ assetId: 'a-1', fileName: 'arch.stl', version: 1, sha256: 'abc', sizeBytes: 134 }],
  measurements: [{ id: 'm-1', label: 'span', tooth: '11', distanceModelUnits: 5, scaleIsMillimetres: false, at: '2026-10-02T10:00:00Z' }],
  handoffs: [{ handoffId: 'h-1', assetVersion: 1, taskId: 't-1', status: 'Active', sourceRevision: 1, at: '2026-10-03T10:00:00Z' }],
  tasks: [{ taskId: 't-1', title: 'Mill crown', kind: 'Standard', status: 'Completed', sourceInspectionId: null, operations: [{ operationId: 'o-1', type: 'mill', status: 'Done', equipmentId: 'e-1', equipmentName: 'Mill 5', operatorId: null, startedAt: '2026-10-04T10:00:00Z', completedAt: '2026-10-04T11:00:00Z', outcome: 'ok' }] }],
  movements: [{ movementId: 'mv-1', itemSku: 'ZR-1', lot: 'LOT-7', quantity: 2, unit: 'pc', type: 'Consume', taskId: 't-1', at: '2026-10-04T10:00:00Z' }],
  inspections: [{ inspectionId: 'i-1', verdict: 'Fail', reason: 'chip', templateId: 'tp-1', templateRevision: 1, at: '2026-10-05T10:00:00Z', observations: [{ observationId: 'ob-1', item: 'Margin', observedValue: 'gap', unit: null, result: 'Fail' }], nonconformances: [{ ncrId: 'n-1', title: 'Chipped margin', status: 'Open', category: 'Surface', reworkTaskId: null, hasInvestigation: false }] }],
  shipments: [],
  packages: [{ packageId: 'p-1', direction: 'Export', assetVersion: 1, sha256: 'abc', at: '2026-10-06T10:00:00Z' }],
  holds: [],
  gaps: ['No shipment recorded (product not shipped or shipment elsewhere).'],
};

let templates: { templateId: string; title: string; category: string; stage?: string | null; status: string; currentRevisionId?: string | null; currentRevisionNumber?: number | null; revisionCount: number }[] = [];
let ncrs: { ncrId: string; title: string; status: string; category: string; description: string; caseId: string; inspectionId: string; reworkTaskId?: string | null }[] = [];
let holds: { holdId: string; scopeKind: string; scopeLabel: string; reason: string; status: string }[] = [];

async function mockQuality(page: import('@playwright/test').Page) {
  templates = [{ templateId: 'tp-1', title: 'Crown QC', category: 'Crown', stage: 'Final', status: 'Released', currentRevisionId: 'tr-1', currentRevisionNumber: 1, revisionCount: 1 }];
  ncrs = [{ ncrId: 'n-1', caseId: 'case-1', inspectionId: 'i-1', title: 'Chipped margin', description: 'chip', status: 'Open', category: 'Surface', reworkTaskId: null }];
  holds = [];
  await page.route('**/api/v1/cases/case-1/genealogy', (route) => route.fulfill({ json: GENEALOGY }));
  await page.route('**/api/v1/orgs/*/quality/templates*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { title: string } | null;
      const row = { templateId: 'tp-2', title: body?.title ?? 'New', category: 'General', stage: null, status: 'Draft', currentRevisionId: null, currentRevisionNumber: null, revisionCount: 0 };
      templates.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: templates });
  });
  await page.route('**/api/v1/quality/templates/**', async (route) => {
    const url = route.request().url();
    const id = url.split('/templates/')[1].split('/')[0];
    const row = templates.find((t) => t.templateId === id) ?? templates[0];
    if (url.includes('/revisions') && route.request().method() === 'POST') {
      row.currentRevisionNumber = (row.currentRevisionNumber ?? 0) + 1;
      row.revisionCount += 1;
      row.status = 'Draft';
      await route.fulfill({ json: { revisionId: 'tr-9', revisionNumber: row.currentRevisionNumber, title: row.title, items: [] }, status: 201 });
    } else if (url.includes('/revisions')) {
      await route.fulfill({ json: [{ revisionId: 'tr-1', revisionNumber: 1, title: row.title, items: [{ text: 'Check margin', requiresEvidence: true }] }] });
    } else if (url.endsWith('/submit') || url.endsWith('/request-changes') || url.endsWith('/archive') || url.endsWith('/supersede')) {
      row.status = url.endsWith('/submit') ? 'InReview' : url.endsWith('/archive') ? 'Archived' : 'Draft';
      await route.fulfill({ json: { ...row } });
    } else if (url.endsWith('/approve') || url.endsWith('/release')) {
      row.status = url.endsWith('/approve') ? 'Approved' : 'Released';
      await route.fulfill({ json: { ...row } });
    } else {
      await route.fulfill({ json: { ...row } });
    }
  });
  await page.route('**/api/v1/orgs/*/quality/ncrs/open', (route) => route.fulfill({ json: ncrs }));
  await page.route('**/api/v1/cases/*/ncrs', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { title: string; description: string } | null;
      const row = { ncrId: 'n-2', caseId: 'case-1', inspectionId: 'i-1', title: body?.title ?? 'New', description: body?.description ?? '', status: 'Open', category: 'Surface', reworkTaskId: null };
      ncrs.push(row);
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: ncrs });
  });
  await page.route('**/api/v1/quality/ncrs/**', async (route) => {
    const url = route.request().url();
    const id = url.split('/ncrs/')[1].split('/')[0];
    const row = ncrs.find((n) => n.ncrId === id) ?? ncrs[0];
    if (url.endsWith('/transitions')) {
      const body = route.request().postDataJSON() as { toStatus: string } | null;
      if (body?.toStatus) row.status = body.toStatus;
      await route.fulfill({ json: { ...row } });
    } else if (url.endsWith('/rework-link')) {
      row.reworkTaskId = 't-9';
      await route.fulfill({ json: { ...row } });
    } else if (url.endsWith('/investigation') && route.request().method() === 'POST') {
      await route.fulfill({ json: { investigationId: 'inv-1' }, status: 201 });
    } else if (url.endsWith('/investigation')) {
      await route.fulfill({ json: null });
    } else {
      await route.fulfill({ json: { ...row } });
    }
  });
  await page.route('**/api/v1/quality/investigations/*', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/quality/actions/*', (route) => route.fulfill({ json: {} }));
  await page.route('**/api/v1/orgs/*/quality/holds*', async (route) => {
    if (route.request().method() === 'POST') {
      const body = route.request().postDataJSON() as { scopeKind: string; scopeId: string; reason: string } | null;
      const row = { holdId: 'h-1', scopeKind: body?.scopeKind ?? 'Case', scopeLabel: 'C-9001', reason: body?.reason ?? '', status: 'Active' };
      holds = [row];
      await route.fulfill({ json: row, status: 201 });
      return;
    }
    await route.fulfill({ json: holds });
  });
  await page.route('**/api/v1/quality/holds/*/release', async (route) => {
    holds = holds.map((h) => ({ ...h, status: 'Released' }));
    await route.fulfill({ json: holds[0] ?? {} });
  });
  await page.route('**/api/v1/orgs/*/quality/metrics*', (route) => route.fulfill({
    json: [
      { key: 'inspections.total', label: 'Inspections recorded', value: '4', unit: 'inspections', basis: 'rows in QualityInspections (org scope)', window: 'last 30 day(s)', exclusions: 'capped at 200' },
      { key: 'inspections.fail-rate', label: 'Fail rate', value: '25.0%', unit: 'percent', basis: 'failed ÷ total inspections in window (denominator shown)', window: 'last 30 day(s)', exclusions: 'undefined when none' },
    ],
  }));
  await page.route('**/api/v1/orgs/*/quality/impact/**', (route) => route.fulfill({
    json: { itemLabel: 'ZR-1', lot: 'LOT-7', movements: [{ movementId: 'mv-1', type: 'Consume', quantity: 2, unit: 'pc', caseId: 'case-1', caseNumber: 'C-9001', taskId: 't-1', at: '2026-10-04T10:00:00Z' }], caseNumbers: ['C-9001'], inspectionIds: ['i-1'], ncrIds: [], shipmentNumbers: [], notes: ['Proven links only.'] },
  }));
}

test.describe('batch87 quality center (mocked API)', () => {
  test('genealogy reconstructs the chain and marks missing links', async ({ page, request }) => {
    const org = await seedOrg(request, 'b87g');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockQuality(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/quality-center`);
    await expect(page.getByRole('heading', { name: 'Quality center' })).toBeVisible({ timeout: 15000 });
    await page.getByPlaceholder('Case id…').fill('case-1');
    await page.getByRole('button', { name: 'Search', exact: true }).click();
    await expect(page.getByText('C-9001').first()).toBeVisible({ timeout: 15000 });
    await expect(page.getByText('Design handoffs').first()).toBeVisible();
    await expect(page.getByText('mill').first()).toBeVisible();
    await expect(page.getByText('LOT-7').first()).toBeVisible();
    await expect(page.getByText('Fail').first()).toBeVisible();
    await expect(page.getByText('Missing:').first()).toBeVisible();
  });

  test('nonconformance transitions, templates release, and holds', async ({ page, request }) => {
    const org = await seedOrg(request, 'b87n');
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await mockQuality(page);
    await loginUI(page, org.email, org.password);
    await page.goto(`/org/${org.orgId}/quality-center`);
    await expect(page.getByRole('heading', { name: 'Quality center' })).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Nonconformances' }).click();
    await expect(page.getByText('Chipped margin').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Chipped margin').first().click();
    await page.getByRole('button', { name: '→ UnderInvestigation' }).click();
    await expect(page.getByText('UnderInvestigation').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Templates' }).click();
    await expect(page.getByText('Crown QC').first()).toBeVisible({ timeout: 15000 });
    await page.getByText('Crown QC').first().click();
    await page.getByRole('button', { name: 'Submit for review' }).click();
    await expect(page.getByText('InReview').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('tab', { name: 'Holds' }).click();
    await page.getByLabel('Scope id').fill('case-1');
    await page.getByLabel('Reason').fill('suspect margin batch');
    await page.getByRole('button', { name: 'Place hold' }).click();
    await expect(page.getByText('suspect margin batch').first()).toBeVisible({ timeout: 15000 });
    await page.getByRole('button', { name: 'Release hold' }).click();
    await expect(page.getByText('Released').first()).toBeVisible({ timeout: 15000 });
  });
});
