// MP14 mocked UI regression: initial state, analysis run contract, metrics,
// unsupported checks, human review, and version comparison. Real persistence is
// proven in e2e/mesh-intelligence.spec.ts.
import { expect, test } from '../e2e/error-telemetry';
import { loginUI, seedOrg } from './helpers';

const METRICS = {
  vertexCount: 39728, triangleCount: 39728, edgeCount: 119184,
  duplicateVertexCount: 12, duplicateFaceCount: 0, degenerateTriangleCount: 2,
  boundaryEdgeCount: 48, nonManifoldEdgeCount: 0, windingInconsistentEdgeCount: 0,
  componentCount: 32, largestComponentTriangles: 1200, smallestComponentTriangles: 900,
  objectCount: 0, surfaceAreaRaw: 1234.56, bounds: null,
  sizeX: 65.6, sizeY: 57, sizeZ: 57.4,
  unitsKnown: false, unitLabel: 'coordinate units',
  unitSource: 'the source format does not declare trustworthy units',
  volumeAvailable: false, volumeRaw: null,
  volumeNote: 'Volume requires verified units and a closed, consistently wound mesh.',
};

const CHECKS = [
  { code: 'file.parse', status: 'passed', detail: 'Parsed as STL (binary).' },
  { code: 'geometry.metrics', status: 'passed', detail: '39728 vertices, 39728 triangles.' },
  { code: 'geometry.self-intersection', status: 'unsupported', detail: 'Self-intersection is not implemented.' },
  { code: 'geometry.volume', status: 'unsupported', detail: 'Volume requires verified units.' },
];

const FINDING = {
  findingId: 'f-1', code: 'topology.boundary-edges', category: 'topology', severity: 'info',
  title: 'Open boundary edges', detail: 'Edges incident to exactly one triangle.', evidence: '48 boundary edges.',
  disposition: 'Open', reviewNote: null, reviewedByMembershipId: null, reviewedAtUtc: null,
};

const DETAIL = {
  analysisId: 'a-1', assetId: 'asset-1', assetVersion: 1, fileName: 'mesh.stl', format: 'STL (binary)',
  status: 'Completed', analyzerVersion: 'mp14.1', sourceSha256: 'a'.repeat(64), fileSizeBytes: 2048,
  createdByMembershipId: 'm-1', createdAtUtc: '2026-11-06T10:00:00Z', completedAtUtc: '2026-11-06T10:00:01Z',
  errorCode: null, errorMessage: null, metrics: METRICS, checks: CHECKS,
  metadata: { encoding: 'binary', header: 'synthetic' }, findings: [FINDING], stale: false, canReview: true,
  derived: [], canDerive: true,
};

const DERIVED = {
  derivedId: 'd-1', sourceAssetId: 'asset-1', sourceVersion: 1, derivedAssetId: 'asset-2',
  derivedVersion: 2, operation: 'drop-degenerate-triangles', algorithmVersion: 'mp14.derive.1',
  removedTriangleCount: 2, remainingTriangleCount: 39726, createdAtUtc: '2026-11-06T10:05:00Z',
};

test('mesh intelligence renders, runs analysis, shows unsupported checks, and reviews a finding', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp14m');
  let analyzed = false;
  let reviewed = false;
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await page.route('**/api/v1/assets/asset-1/mesh-analysis', async (route) => {
    if (route.request().method() === 'POST') {
      analyzed = true;
      await route.fulfill({ status: 201, json: DETAIL });
      return;
    }
    const history = {
      assetId: 'asset-1', fileName: 'mesh.stl', contentType: 'model/stl', sizeBytes: 2048,
      version: 1, supersedesAssetId: null, sha256: 'a'.repeat(64), createdAtUtc: '2026-11-06T09:00:00Z',
      items: analyzed ? [{
        analysisId: 'a-1', assetId: 'asset-1', assetVersion: 1, fileName: 'mesh.stl',
        format: 'STL (binary)', status: 'Completed', analyzerVersion: 'mp14.1',
        sourceSha256: 'a'.repeat(64), fileSizeBytes: 2048, createdAtUtc: '2026-11-06T10:00:00Z',
        completedAtUtc: '2026-11-06T10:00:01Z', errorCode: null, errorMessage: null,
        findingCount: 1, stale: false,
      }] : [],
      versions: [{ assetId: 'asset-1', version: 1, fileName: 'mesh.stl', sizeBytes: 2048, createdAtUtc: '2026-11-06T09:00:00Z', supersedesAssetId: null, latestAnalysisId: analyzed ? 'a-1' : null, latestAnalysisStatus: analyzed ? 'Completed' : null, latestAnalyzedAtUtc: analyzed ? '2026-11-06T10:00:01Z' : null }],
      canRun: true, canReview: true, canDownload: false, canDerive: true,
    };
    await route.fulfill({ json: history });
  });
  await page.route('**/api/v1/assets/asset-1/mesh-analysis/a-1/derived', async (route) => {
    const body = route.request().postDataJSON() as { operation: string };
    expect(body.operation).toBe('drop-degenerate-triangles');
    await route.fulfill({ status: 201, json: DERIVED });
  });
  await page.route('**/api/v1/assets/asset-1/mesh-analysis/a-1', (route) => route.fulfill({
    json: reviewed
      ? { ...DETAIL, findings: [{ ...FINDING, disposition: 'Acknowledged', reviewNote: 'Intentional open scan.' }] }
      : DETAIL,
  }));
  await page.route('**/api/v1/assets/asset-1/mesh-analysis/a-1/findings/f-1', async (route) => {
    const body = route.request().postDataJSON() as { disposition: string; note: string };
    reviewed = true;
    await route.fulfill({ json: { ...FINDING, disposition: body.disposition, reviewNote: body.note } });
  });
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/assets/asset-1/intelligence`);
  await expect(page.getByRole('heading', { name: 'Mesh intelligence' })).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('No analysis recorded for this asset version.')).toBeVisible();
  await page.getByRole('button', { name: 'Analyze mesh' }).click();
  await expect(page.getByText('Completed', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('39,728').first()).toBeVisible();
  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText('geometry.self-intersection')).toBeVisible();
  await expect(page.getByText('Unsupported', { exact: true }).first()).toBeVisible();
  await expect(page.getByText('coordinate units').first()).toBeVisible();
  await expect(page.getByText('Derived geometry')).toBeVisible();
  await page.getByRole('button', { name: 'Remove degenerate triangles' }).click();
  await expect(page.getByText('A new STL version will be created with degenerate triangles removed.')).toBeVisible();
  await page.getByRole('button', { name: 'Create derived version' }).click();
  await expect(page.getByText('Derived version created:', { exact: false })).toBeVisible();
  await expect(page.getByRole('link', { name: 'v2', exact: true })).toHaveAttribute('href', `/org/${org.orgId}/assets/asset-2/intelligence`);
  await page.getByRole('tab', { name: 'Findings' }).click();
  await page.getByRole('button', { name: 'Review', exact: true }).first().click();
  await page.getByLabel('Review note').fill('Intentional open scan.');
  await page.getByRole('button', { name: 'Save review' }).click();
  await expect(page.getByText('Acknowledged').first()).toBeVisible();
});

test('unsupported analysis shows no fabricated metrics', async ({ page, request }) => {
  const org = await seedOrg(request, 'mp14u');
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await page.route('**/api/v1/assets/asset-1/mesh-analysis', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ status: 201, json: { ...DETAIL, status: 'Unsupported', metrics: null, findings: [], checks: [{ code: 'format.supported', status: 'unsupported', detail: 'GLB analysis is not implemented.' }], errorCode: 'unsupported-format', errorMessage: 'GLB analysis is not implemented.' } });
      return;
    }
    await route.fulfill({ json: { assetId: 'asset-1', fileName: 'model.glb', contentType: 'model/gltf-binary', sizeBytes: 12, version: 1, supersedesAssetId: null, sha256: 'b'.repeat(64), createdAtUtc: '2026-11-06T09:00:00Z', items: [], versions: [], canRun: true, canReview: true, canDownload: false } });
  });
  await page.route('**/api/v1/assets/asset-1/mesh-analysis/*', (route) => route.fulfill({ json: { ...DETAIL, status: 'Unsupported', metrics: null, findings: [], checks: [{ code: 'format.supported', status: 'unsupported', detail: 'GLB analysis is not implemented.' }] } }));
  await loginUI(page, org.email, org.password);
  await page.goto(`/org/${org.orgId}/assets/asset-1/intelligence`);
  await page.getByRole('button', { name: 'Analyze mesh' }).click();
  await expect(page.getByText('Unsupported', { exact: true }).first()).toBeVisible();
  await page.getByRole('tab', { name: 'Geometry' }).click();
  await expect(page.getByText('No geometric metrics were produced for this record.')).toBeVisible();
  await expect(page.getByText('39,728')).toHaveCount(0);
});
