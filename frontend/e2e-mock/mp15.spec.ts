// MP15 mocked UI regression: provenance, stale/superseded states, metadata edit,
// archive, comparison, and computed section profile. Real geometry/persistence is
// proven separately in e2e/precision-measurement.spec.ts.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const BOUNDS_DETAIL = JSON.stringify({ sizeX: 65.6, sizeY: 57, sizeZ: 57.4 });

function measurement(over: Record<string, unknown>) {
  return {
    measurementId: 'm-1', caseId: 'case-1', assetId: 'asset-1', assetFileName: 'mesh.stl', assetVersion: 1,
    sourceSha256: 'a'.repeat(64), type: 'distance', method: 'euclidean-3d',
    name: 'Span', resultValue: 12.5, resultDetailJson: null,
    unitState: 'unknown', unitLabel: 'coordinate units', coordinateSpace: 'mesh-local',
    algorithmVersion: 'mp15.1', featureKey: 'span', note: null, tooth: '11',
    anchors: [{ x: 0, y: 0, z: 0 }, { x: 12.5, y: 0, z: 0 }], path: [],
    createdByMembershipId: 'membership-1', createdAtUtc: '2026-11-06T10:00:00Z',
    stale: false, superseded: false, archived: false,
    ...over,
  };
}

test('precision workspace renders provenance, comparison, archive, and section profile', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp15m');
  let renamed = false;
  let archived = false;
  let compared = false;
  let unitDeclared = false;

  const rows = () => [
    measurement({ measurementId: 'm-1', name: renamed ? 'Span renamed' : 'Span', superseded: true }),
    measurement({ measurementId: 'm-2', type: 'angle', method: 'three-point-angle', name: 'Cusp angle', resultValue: 63.4, featureKey: null, resultDetailJson: null }),
    measurement({ measurementId: 'm-3', type: 'bounds', method: 'local-aabb', name: 'Mesh bounds', resultValue: 107.3, resultDetailJson: BOUNDS_DETAIL, featureKey: null, anchors: [], archived: true }),
    measurement({ measurementId: 'm-4', name: 'Span old', resultValue: 12.1, stale: true }),
  ];

  await page.route('**/api/v1/cases/case-1/precision-measurements?assetId=asset-1', (route) => route.fulfill({
    json: {
      caseId: 'case-1', assetId: 'asset-1', fileName: 'mesh.stl', contentType: 'model/stl',
      sizeBytes: 2048, version: 1, sha256: 'a'.repeat(64), supersedesAssetId: null,
      unitState: unitDeclared ? 'declared' : 'unknown', unitLabel: unitDeclared ? 'mm' : 'coordinate units', coordinateSpace: 'mesh-local',
      canCreate: true, canRead: true, canDownload: false, superseded: false,
      unitDeclared, unitDeclaration: unitDeclared ? {
        declarationId: 'u-1', assetId: 'asset-1', assetVersion: 1, sourceSha256: 'a'.repeat(64),
        unit: 'mm', unitState: 'declared', note: 'CAD export is millimetres.',
        declaredByMembershipId: 'membership-1', declaredAtUtc: '2026-11-06T10:05:00Z',
      } : null,
      measurements: rows(),
      relatedMeasurements: [],
      versions: [{ assetId: 'asset-1', version: 1, fileName: 'mesh.stl', sizeBytes: 2048, sha256: 'a'.repeat(64), supersedesAssetId: null, createdAtUtc: '2026-11-06T09:00:00Z' }],
    },
  }));
  await page.route('**/api/v1/cases/case-1/precision-measurements/m-1', async (route) => {
    if (route.request().method() === 'PATCH') {
      const body = route.request().postDataJSON() as { name: string };
      expect(body.name).toBe('Span renamed');
      renamed = true;
      await route.fulfill({ json: rows()[0] });
      return;
    }
    await route.fulfill({ json: rows()[0] });
  });
  await page.route('**/api/v1/cases/case-1/precision-measurements/m-1/archive', async (route) => {
    archived = true;
    await route.fulfill({ json: { ...rows()[3], archived: true } });
  });
  await page.route('**/api/v1/cases/case-1/precision-measurements/compare', async (route) => {
    compared = true;
    await route.fulfill({
      json: {
        earlierId: 'm-4', laterId: 'm-1', earlierValue: 12.1, laterValue: 12.5,
        difference: 0.4, relativeDifference: 0.03305785123966942,
        type: 'distance', method: 'euclidean-3d', unitLabel: 'coordinate units',
        sameSourceGeometry: true, correspondence: 'user-declared feature key',
        note: 'Both records reference the same source geometry.',
      },
    });
  });
  await page.route('**/api/v1/cases/case-1/precision-measurements/unit-declaration', async (route) => {
    unitDeclared = true;
    await route.fulfill({ json: { declarationId: 'u-1', assetId: 'asset-1', assetVersion: 1, sourceSha256: 'a'.repeat(64), unit: 'mm', unitState: 'declared', note: 'CAD export is millimetres.', declaredByMembershipId: 'membership-1', declaredAtUtc: '2026-11-06T10:05:00Z' } });
  });
  await page.route('**/api/v1/cases/case-1/precision-measurements/section-axis', (route) => route.fulfill({
    json: {
      assetId: 'asset-1', assetVersion: 1, sourceSha256: 'a'.repeat(64),
      originX: 0, originY: 5, originZ: 0, normalX: 0, normalY: 1, normalZ: 0,
      coordinateSpace: 'mesh-local', unitState: 'unknown', unitLabel: 'coordinate units',
      segmentCount: 3, totalLength: 9.5, truncated: false,
      segments: [
        { ax: 0, ay: 5, az: 0, bx: 1, by: 5, bz: 0 },
        { ax: 1, ay: 5, az: 0, bx: 1, by: 5, bz: 1 },
        { ax: 2, ay: 5, az: 2, bx: 3, by: 5, bz: 2 },
      ],
    },
  }));

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/cases/case-1/measure/asset-1`);
  await expect(page.getByRole('heading', { name: 'Precision measurement' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('Raw coordinate units', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('Unimplemented methods')).toBeVisible();
  await expect(page.getByRole('button', { name: /^Span Successor version exists/ })).toBeVisible();
  await expect(page.getByText('Stale', { exact: true })).toBeVisible();
  await expect(page.getByText('Archived', { exact: true })).toBeVisible();

  await page.getByRole('button', { name: 'Declare millimetres for this version' }).click();
  await expect(page.getByText(/Coordinates of this version will be interpreted as millimetres/)).toBeVisible();
  await page.getByRole('button', { name: 'Declare millimetres for this version' }).last().click();
  await expect(page.getByText('Operator-declared millimetres').first()).toBeVisible();

  await page.getByRole('button', { name: /^Span Successor version exists/ }).click();
  await expect(page.getByText('euclidean-3d')).toBeVisible();
  await expect(page.getByText('mp15.1')).toBeVisible();
  await expect(page.getByText('Successor version exists')).toBeVisible();

  await page.getByLabel('Name').last().fill('Span renamed');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect.poll(() => renamed).toBeTruthy();

  await page.getByRole('button', { name: 'Archive', exact: true }).click();
  await expect(page.getByText('Archive measurement')).toBeVisible();
  await page.getByRole('button', { name: 'Archive', exact: true }).last().click();
  await expect.poll(() => archived).toBeTruthy();

  await page.getByLabel('Base measurement').selectOption({ label: 'Span old (v1)' });
  await page.getByLabel('Compare with').selectOption({ label: 'Span renamed (v1)' });
  await page.getByRole('button', { name: 'Compare', exact: true }).click();
  await expect(page.getByText('Difference', { exact: true })).toBeVisible();
  await expect.poll(() => compared).toBeTruthy();

  await page.getByRole('button', { name: 'Cross-section' }).click();
  await page.getByLabel('Plane axis').selectOption('y');
  await page.getByRole('button', { name: 'Compute axis section' }).click();
  await expect(page.getByText('Section result')).toBeVisible();
  await expect(page.getByRole('img', { name: 'Computed section profile' })).toBeVisible();
});
