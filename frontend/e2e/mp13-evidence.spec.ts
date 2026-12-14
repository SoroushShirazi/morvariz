// MP13 visual evidence: real app against the isolated Test stack, synthetic STL
// (single triangular facet, never patient geometry), seeded org/case. Captures
// the workspace areas at desktop/tablet/mobile and FA/EN locales.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';
import { readFileSync } from 'node:fs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/restoration-design/evidence';
const TEETH_STL = readFileSync('public/models/bodyParts3D-teeth.stl');

const STL = Buffer.from(
  'solid design\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 12 0 0\nvertex 0 9 4\nendloop\nendfacet\nendsolid design\n',
  'utf8',
);

async function seed(request: import('@playwright/test').APIRequestContext, tag: string, withAssets: boolean, bytes = STL, assetName = 'design.stl') {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${s.orgId}/clinics`, {
    headers: auth,
    data: { name: `Design Lab ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${s.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `RD${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json();
  const groupId = crypto.randomUUID();
  const created = await (await request.post(`${API}/orgs/${s.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `RD-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [
        { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: 'Verify mesial contact.' },
        { catalogItemId: item.itemId, tooth: '14', shade: 'A2', material: null, quantity: 1, notes: null, prosthesisGroupId: groupId, unitRole: 'abutment' },
        { catalogItemId: item.itemId, tooth: '15', shade: 'A2', material: null, quantity: 1, notes: null, prosthesisGroupId: groupId, unitRole: 'pontic' },
      ],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/cases/${caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${caseId}/accept`, { headers: auth });
  let assetId: string | null = null;
  if (withAssets) {
    const up = await request.post(`${API}/orgs/${s.orgId}/files?caseId=${caseId}`, {
      headers: auth,
      multipart: { file: { name: assetName, mimeType: 'model/stl', buffer: bytes } },
    });
    const asset = await up.json();
    assetId = asset.assetId as string;
    await request.post(`${API}/cases/${caseId}/attachments/${assetId}/role`, { headers: auth, data: { role: 'upper-arch' } });
  }
  return { s, auth, caseId, assetId };
}

async function seedDesignState(request: import('@playwright/test').APIRequestContext, seeded: Awaited<ReturnType<typeof seed>>) {
  const { auth, caseId, assetId } = seeded;
  await request.put(`${API}/cases/${caseId}/design`, {
    headers: auth,
    data: {
      objective: 'Full-contour zirconia with light mesial contacts and a verified occlusal scheme.',
      constraints: 'Keep the mesial contact slightly open; verify occlusion before production handoff.',
      handoffNotes: 'Use the upper-arch scan as the working source.',
      sourceAssetId: assetId,
      expectedRowVersion: null,
    },
  });
  await request.post(`${API}/cases/${caseId}/design/revisions`, {
    headers: auth,
    data: { changeSummary: 'Initial design brief approved for review.', sourceAssetId: assetId },
  });
  await request.put(`${API}/cases/${caseId}/design`, {
    headers: auth,
    data: {
      objective: 'Full-contour zirconia with light mesial contacts and a verified occlusal scheme.',
      constraints: 'Mesial contact opened by 0.1 mm after review.',
      handoffNotes: 'Use the upper-arch scan as the working source.',
      sourceAssetId: assetId,
      expectedRowVersion: (await (await request.get(`${API}/cases/${caseId}/design-workspace`, { headers: auth })).json()).design.rowVersion,
    },
  });
  await request.post(`${API}/cases/${caseId}/design/revisions`, {
    headers: auth,
    data: { changeSummary: 'Opened mesial contact after review.', sourceAssetId: assetId },
  });
  const observation = await (await request.post(`${API}/cases/${caseId}/revision-requests`, {
    headers: auth,
    data: { assetId, body: 'Check mesial contact on 11.', tooth: '11' },
  })).json();
  await request.post(`${API}/cases/${caseId}/revision-requests/${observation.requestId}/resolve`, {
    headers: auth,
    data: { resolutionNote: 'Contact opened by 0.1 mm in the design review.' },
  });
  const approval = await (await request.post(`${API}/cases/${caseId}/approvals`, {
    headers: auth,
    data: { assetId, decision: 'Approved', reason: 'Reviewed against the mesial contact correction.' },
  })).json();
  await request.post(`${API}/cases/${caseId}/approvals/pin`, { headers: auth, data: { approvalId: approval.approvalId } });
  await request.post(`${API}/cases/${caseId}/handoffs`, {
    headers: auth,
    data: { assetId, assetVersion: 1, taskId: null, supersedesHandoffId: null, note: 'Reviewed design for production planning.', sourceRevisionNumber: null },
  });
}

async function open(page: import('@playwright/test').Page, seeded: Awaited<ReturnType<typeof seed>>, lang = 'en') {
  await page.addInitScript((language) => {
    localStorage.setItem('dl.lang', language);
    localStorage.setItem('dl.theme', 'light');
  }, lang);
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/design/${seeded.caseId}`);
  await expect(page.getByRole('tab', { name: lang === 'fa' ? 'نمای کلی' : 'Overview' })).toBeVisible({ timeout: 15000 });
}

test('mp13 evidence: desktop areas', async ({ page, request }) => {
  const seeded = await seed(request, `mp13ev-${Date.now()}`, true, TEETH_STL, 'bodyParts3D-teeth.stl');
  await request.post(`${API}/assets/${seeded.assetId}/mesh-analysis`, { headers: seeded.auth });
  await seedDesignState(request, seeded);
  await open(page, seeded);
  await expect(page.getByText('Full-contour zirconia with light mesial contacts')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-overview-desktop-en.png` });

  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await expect(page.locator('canvas')).toBeVisible({ timeout: 15000 });
  await page.locator('canvas').evaluate((el) => el.scrollIntoView({ block: 'center' }));
  await page.waitForTimeout(200);
  await page.screenshot({ path: `${EVIDENCE}/design-canvas-desktop-en.png` });
  await page.getByText('Mesh intelligence', { exact: true }).last().scrollIntoViewIfNeeded();
  await page.screenshot({ path: `${EVIDENCE}/design-mesh-integration-en.png` });

  await page.getByRole('tab', { name: 'Specifications' }).click();
  await expect(page.getByText('Prescription (read-only)')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-specs-desktop-en.png` });

  await page.getByRole('tab', { name: 'Observations' }).click();
  await expect(page.getByText('Check mesial contact on 11.')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-observations-desktop-en.png` });

  await page.getByRole('tab', { name: 'Revisions' }).click();
  await page.getByLabel('Base').selectOption({ index: 2 });
  await page.getByLabel('Compare with').selectOption({ index: 1 });
  await expect(page.getByText('Specification and asset-version comparison only')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-revisions-desktop-en.png` });

  await page.getByRole('tab', { name: 'Review' }).click();
  await expect(page.getByText('Pinned')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-review-desktop-en.png` });

  await page.getByRole('tab', { name: 'Handoff' }).click();
  await expect(page.getByText('Reviewed design for production planning.')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-handoff-desktop-en.png` });
});

test('mp13 evidence: empty asset state is honest', async ({ page, request }) => {
  const seeded = await seed(request, `mp13empty-${Date.now()}`, false);
  await open(page, seeded);
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await expect(page.getByText('Select a source file to inspect it.')).toBeVisible();
  await expect(page.getByText('No supported 3D file is linked to this case.')).toBeVisible();
  await page.screenshot({ path: `${EVIDENCE}/design-empty-canvas-en.png` });
});

test('mp13 evidence: FA RTL desktop', async ({ page, request }) => {
  const seeded = await seed(request, `mp13fa-${Date.now()}`, true);
  await seedDesignState(request, seeded);
  await open(page, seeded, 'fa');
  await page.screenshot({ path: `${EVIDENCE}/design-overview-desktop-fa.png` });
  await page.getByRole('tab', { name: 'مشخصات' }).click();
  await page.screenshot({ path: `${EVIDENCE}/design-specs-desktop-fa.png` });
});

test('mp13 evidence: tablet and mobile', async ({ page, request }) => {
  const seeded = await seed(request, `mp13small-${Date.now()}`, true, TEETH_STL, 'bodyParts3D-teeth.stl');
  await seedDesignState(request, seeded);
  await page.setViewportSize({ width: 1180, height: 820 });
  await open(page, seeded);
  await page.screenshot({ path: `${EVIDENCE}/design-overview-tablet-en.png` });
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await page.screenshot({ path: `${EVIDENCE}/design-specs-tablet-en.png` });

  await page.setViewportSize({ width: 390, height: 844 });
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await page.locator('canvas').evaluate((el) => el.scrollIntoView({ block: 'center' }));
  await page.waitForTimeout(200);
  await page.screenshot({ path: `${EVIDENCE}/design-canvas-mobile-en.png` });
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await page.screenshot({ path: `${EVIDENCE}/design-specs-mobile-en.png` });
});
