// MP13 Restoration Design Workspace — real UI + API against the isolated Test stack.
// Proves persisted brief, real asset inspection, observations, immutable spec
// revisions + comparison, version-bound decisions/pin, and governed handoff.
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

const STL = Buffer.from(
  'solid design\nfacet normal 0 0 1\nouter loop\nvertex 0 0 0\nvertex 10 0 0\nvertex 0 10 3\nendloop\nendfacet\nendsolid design\n',
  'utf8',
);

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const seedOrgData = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: seedOrgData.email, password: seedOrgData.password, organizationId: seedOrgData.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${seedOrgData.orgId}/clinics`, {
    headers: auth,
    data: { name: `Design Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seedOrgData.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `DS${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json();
  const groupId = crypto.randomUUID();
  const created = await (await request.post(`${API}/orgs/${seedOrgData.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `DS-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [
        { catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: 'Verify mesial contact.' },
        { catalogItemId: item.itemId, tooth: '14', shade: 'A2', material: null, quantity: 1, notes: null, prosthesisGroupId: groupId, unitRole: 'abutment' },
      ],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/cases/${caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${caseId}/accept`, { headers: auth });
  const upload = await request.post(`${API}/orgs/${seedOrgData.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'design.stl', mimeType: 'model/stl', buffer: STL } },
  });
  const asset = await upload.json();
  await request.post(`${API}/cases/${caseId}/attachments/${asset.assetId}/role`, {
    headers: auth,
    data: { role: 'upper-arch' },
  });
  return { seed: seedOrgData, caseId, assetId: asset.assetId as string, auth };
}

async function openWorkspace(page: import('@playwright/test').Page, seedData: Awaited<ReturnType<typeof seed>>) {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seedData.seed.email, seedData.seed.password);
  await page.waitForURL(new RegExp(`/org/${seedData.seed.orgId}`));
  await page.goto(`/org/${seedData.seed.orgId}/design/${seedData.caseId}`);
  await expect(page.getByRole('heading', { name: 'Restoration design' })).toBeVisible({ timeout: 15000 });
}

test('design workspace persists specs, inspects the real mesh, and links the anatomy chart', async ({ page, request }) => {
  const seeded = await seed(request, `mp13a-${Date.now()}`);
  await openWorkspace(page, seeded);

  // Overview is case-linked and honest.
  await expect(page.getByText('No design brief recorded yet.')).toBeVisible();
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await expect(page.getByText('Prescription (read-only)')).toBeVisible();
  await expect(page.getByText('Zirconia Crown').first()).toBeVisible();
  await expect(page.getByText('A2').first()).toBeVisible();

  // Save a real brief and prove persistence after reload.
  await page.getByLabel('Design objective').fill('Full-contour zirconia with light contacts.');
  await page.getByLabel('Constraints and technical notes').fill('Keep mesial contact slightly open.');
  await page.getByLabel('Handoff notes').fill('Check occlusion before handoff.');
  await page.getByLabel('Working source file').selectOption(seeded.assetId);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByText('Design brief saved.', { exact: true })).toBeVisible();
  await page.reload();
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await expect(page.getByLabel('Design objective')).toHaveValue('Full-contour zirconia with light contacts.');
  await expect(page.getByLabel('Constraints and technical notes')).toHaveValue('Keep mesial contact slightly open.');

  // Real mesh loads in the existing viewport and reports measured geometry.
  await page.getByRole('tab', { name: 'Design canvas' }).click();
  await expect(page.getByText('Triangles').first()).toBeVisible();
  await expect(page.locator('canvas')).toBeVisible({ timeout: 15000 });
  const triangles = page.getByText('Triangles', { exact: true }).locator('..').locator('span').nth(1);
  await expect.poll(async () => Number((await triangles.textContent())?.replace(/[^\d]/g, '') ?? ''),
    { timeout: 15000 }).toBeGreaterThan(0);

  // Anatomy tab reuses the MP12 chart and details, without claiming 2D↔3D mapping.
  await page.getByRole('tab', { name: 'Anatomy' }).click();
  await expect(page.getByText('No 2D-to-3D tooth mapping is claimed.')).toBeVisible();
  await page.getByRole('button', { name: /FDI 14/ }).click();
  await expect(page.getByText('abutment').first()).toBeVisible();
});

test('observations, revisions, decisions, pin, and handoff are persisted and governed', async ({ page, request }) => {
  const seeded = await seed(request, `mp13b-${Date.now()}`);
  await openWorkspace(page, seeded);

  // Brief first (revisions require it).
  await page.getByRole('tab', { name: 'Specifications' }).click();
  await page.getByLabel('Design objective').fill('Initial contour plan.');
  await page.getByLabel('Working source file').selectOption(seeded.assetId);
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByText('Design brief saved.', { exact: true })).toBeVisible();

  // Observation anchored to the exact file version and tooth 11.
  await page.getByRole('tab', { name: 'Observations' }).click();
  await page.getByLabel('Anchored file version').selectOption(seeded.assetId);
  await page.getByLabel('Tooth (optional)').selectOption('11');
  await page.getByLabel('Observation').fill('Check mesial contact on 11.');
  await page.getByRole('button', { name: 'Add observation' }).click();
  await expect(page.getByText('Observation recorded.', { exact: true })).toBeVisible();
  await expect(page.getByText('Check mesial contact on 11.')).toBeVisible();
  await page.getByRole('button', { name: 'Resolve / Reject' }).click();
  await page.getByLabel('Resolution note').fill('Contact opened by 0.1 mm in the design review.');
  await page.getByRole('button', { name: 'Resolve', exact: true }).click();
  await expect(page.getByText('Observation updated.', { exact: true })).toBeVisible();
  await expect(page.getByText('Resolved', { exact: true })).toBeVisible();

  // Two immutable specification revisions + a real field comparison.
  await page.getByRole('tab', { name: 'Revisions' }).click();
  await page.getByLabel('Change summary').fill('Initial design brief for review.');
  await page.getByRole('button', { name: 'Save revision' }).click();
  await expect(page.getByText('Revision created.', { exact: true })).toBeVisible();
  await expect(page.getByText('r1').first()).toBeVisible();

  await page.getByRole('tab', { name: 'Specifications' }).click();
  await page.getByLabel('Constraints and technical notes').fill('Mesial contact opened by 0.1 mm.');
  await page.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(page.getByText('Design brief saved.', { exact: true })).toBeVisible();
  await page.getByRole('tab', { name: 'Revisions' }).click();
  await page.getByLabel('Change summary').fill('Opened mesial contact after review.');
  await page.getByRole('button', { name: 'Save revision' }).click();
  await expect(page.getByText('Revision created.', { exact: true })).toBeVisible();

  await page.getByLabel('Base').selectOption({ index: 2 });
  await page.getByLabel('Compare with').selectOption({ index: 1 });
  await expect(page.getByText('Specification and asset-version comparison only')).toBeVisible();
  await expect(page.getByText('Mesial contact opened by 0.1 mm.')).toBeVisible();

  // Version-bound decision + explicit pin.
  await page.getByRole('tab', { name: 'Review' }).click();
  await page.getByLabel('Anchored file version').selectOption(seeded.assetId);
  await page.getByLabel('Reason').fill('Reviewed against the mesial contact correction.');
  await page.getByRole('button', { name: 'Record decision' }).click();
  await expect(page.getByText('Decision recorded.', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Pin', exact: true }).click();
  await expect(page.getByText('Pin updated.', { exact: true })).toBeVisible();
  await expect(page.getByText('Pinned')).toBeVisible();

  // Governed handoff of the exact file version.
  await page.getByRole('tab', { name: 'Handoff' }).click();
  await page.getByLabel('File version').selectOption(seeded.assetId);
  await page.getByLabel('Handoff note').fill('Reviewed design for production planning.');
  await page.getByRole('button', { name: 'Create handoff' }).click();
  await expect(page.getByText('Handoff created.', { exact: true })).toBeVisible();
  await expect(page.getByText('Reviewed design for production planning.')).toBeVisible();
});
