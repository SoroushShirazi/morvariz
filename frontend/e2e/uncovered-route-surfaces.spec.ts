// Focused coverage for route surfaces that had no dedicated spec: the full-page
// dental chart, the manufacturing job pack, org structure, the workflow
// authoring/runtime pages, the CAD/CAM queue, the model viewer routes, and the
// clinic-audience case presentation.
//
// Every fixture is seeded through the real API. Assertions read the English
// dictionary copy the pages actually render; no expected value is invented.
// The model-viewer assertions intentionally accept either a mounted canvas or
// the page's own WebGL/download fallback, so a headless GPU-less runner proves
// the honest fallback instead of demanding WebGL.

import { readFile } from 'node:fs/promises';
import path from 'node:path';
import type { APIRequestContext, Page } from '@playwright/test';
import { expect, test } from './error-telemetry';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';

// A small ASCII STL with two triangles: enough for the real mesh loaders and
// fast enough that the viewer routes stay focused on their fallback states.
const STL = Buffer.from(`solid quad
facet normal 0 0 1
outer loop
vertex 0 0 0
vertex 1 0 0
vertex 0 1 0
endloop
endfacet
facet normal 0 0 1
outer loop
vertex 1 0 0
vertex 1 1 0
vertex 0 1 0
endloop
endfacet
endsolid quad
`, 'utf8');

interface LabSession {
  orgId: string;
  email: string;
  password: string;
  auth: { Authorization: string };
}

async function seedLab(request: APIRequestContext, tag: string): Promise<LabSession> {
  const seed = await seedOrg(request, tag);
  const login = await loginWithRetry(request, {
    userOrEmail: seed.email,
    password: seed.password,
    organizationId: seed.orgId,
  });
  const token = (await login.json()).tokens.accessToken as string;
  return {
    orgId: seed.orgId,
    email: seed.email,
    password: seed.password,
    auth: { Authorization: `Bearer ${token}` },
  };
}

async function apiJson<T>(
  request: APIRequestContext,
  session: LabSession,
  method: 'GET' | 'POST' | 'PATCH',
  url: string,
  data?: unknown,
): Promise<T> {
  const response = await request.fetch(`${API}${url}`, {
    method,
    headers: { ...session.auth, 'Content-Type': 'application/json' },
    data: data === undefined ? undefined : JSON.stringify(data),
  });
  if (!response.ok()) {
    throw new Error(`${method} ${url} → ${response.status()}: ${(await response.text()).slice(0, 400)}`);
  }
  const text = await response.text();
  return (text ? JSON.parse(text) : {}) as T;
}

interface CaseFixture {
  caseId: string;
  caseNumber: string;
  clinicId: string;
}

async function createCase(
  request: APIRequestContext,
  session: LabSession,
  tag: string,
  lines = 1,
): Promise<CaseFixture> {
  const stamp = `${tag}-${Date.now()}`;
  const clinic = await apiJson<{ clinicId: string }>(request, session, 'POST', `/orgs/${session.orgId}/clinics`, {
    name: `E2E Clinic ${stamp}`,
    contactName: null,
    email: null,
    phone: null,
    address: null,
    preferences: null,
    contactConsent: true,
    preferredChannel: null,
  });
  const item = await apiJson<{ itemId: string }>(request, session, 'POST', `/orgs/${session.orgId}/catalog/items`, {
    code: `E2E${String(Date.now()).slice(-6)}`,
    name: 'Zirconia Crown',
    category: 'Crown',
    unit: 'unit',
    basePrice: 120,
    currency: 'USD',
    description: null,
  });
  const teeth = ['11', '36', '21', '46'].slice(0, Math.max(1, Math.min(4, lines)));
  const created = await apiJson<{ caseId: string }>(request, session, 'POST', `/orgs/${session.orgId}/cases`, {
    clinicId: clinic.clinicId,
    dentistId: null,
    patientRef: stamp,
    priority: 'Normal',
    dueDate: null,
    notes: null,
    lines: teeth.map((tooth) => ({
      catalogItemId: item.itemId,
      tooth,
      shade: 'A2',
      material: 'Zirconia',
      quantity: 1,
      notes: null,
    })),
  });
  const detail = await apiJson<{ caseNumber: string }>(request, session, 'GET', `/cases/${created.caseId}`);
  return { caseId: created.caseId, caseNumber: detail.caseNumber, clinicId: clinic.clinicId };
}

async function uploadStl(
  request: APIRequestContext,
  session: LabSession,
  fileName: string,
  caseId?: string,
): Promise<string> {
  const query = caseId ? `?caseId=${caseId}` : '';
  const response = await request.post(`${API}/orgs/${session.orgId}/files${query}`, {
    headers: session.auth,
    multipart: { file: { name: fileName, mimeType: 'model/stl', buffer: STL } },
  });
  if (!response.ok()) {
    throw new Error(`POST /files → ${response.status()}: ${(await response.text()).slice(0, 400)}`);
  }
  const asset = (await response.json()) as { assetId: string };
  return asset.assetId;
}

/** Sign in through the real form, then land directly on an org-scoped route. */
async function openLabRoute(page: Page, session: LabSession, route: string): Promise<void> {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, session.email, session.password);
  await page.waitForURL(new RegExp(`/org/${session.orgId}`));
  await page.goto(`/org/${session.orgId}${route}`);
}

/**
 * A viewer stage is honest when it either mounts a canvas or renders its own
 * explicit fallback (WebGL unavailable, download permission, unsupported file).
 * Never require WebGL in headless runs.
 */
async function expectModelStageNotBlank(page: Page): Promise<void> {
  await expect
    .poll(async () => {
      const canvases = page.locator('canvas');
      for (let i = 0; i < (await canvases.count()); i += 1) {
        if (await canvases.nth(i).isVisible()) return true;
      }
      return await page
        .getByText(/3D viewport unavailable in this browser|isn't a supported 3D model|don't have permission to download case files|You need asset download permission/i)
        .first()
        .isVisible()
        .catch(() => false);
    }, { timeout: 20_000 })
    .toBe(true);
}

async function inviteDentist(
  request: APIRequestContext,
  session: LabSession,
  clinicId: string,
  email: string,
): Promise<void> {
  await apiJson(request, session, 'POST', `/clinics/${clinicId}/dentists`, {
    fullName: 'Portal Presentation Dentist',
    email,
    phone: null,
    specialty: null,
  });
  const roles = await apiJson<{ roleId: string; name: string }[]>(request, session, 'GET', `/orgs/${session.orgId}/roles`);
  const dentistRole = roles.find((role) => role.name === 'Dentist');
  if (!dentistRole) throw new Error('Dentist role not found in seeded org');
  const invite = await apiJson<{ invitationId: string }>(request, session, 'POST', `/orgs/${session.orgId}/invitations`, {
    email,
    roleIds: [dentistRole.roleId],
    clinicId,
  });
  const inbox = await getInboxDir(request);
  const file = `invite-${invite.invitationId.replace(/-/g, '')}.txt`;
  const text = await readFile(path.join(inbox, file), 'utf8');
  const token = /Accept-Token: (\S+)/.exec(text)?.[1];
  if (!token) throw new Error(`No accept token in ${file}`);
  await apiJson(request, session, 'POST', '/invitations/accept', {
    token,
    userName: `e2eportal${Date.now() % 1_000_000}`,
    password: session.password,
  });
}

test.describe('uncovered route surfaces', () => {
  test('case chart page renders the persisted odontogram', async ({ page, request }) => {
    const session = await seedLab(request, `route-chart-${Date.now()}`);
    const kase = await createCase(request, session, 'chart', 2);
    await openLabRoute(page, session, `/cases/${kase.caseId}/chart`);

    await expect(page.getByRole('heading', { level: 1, name: 'Dental chart', exact: true })).toBeVisible();
    // The count is derived by the server from the two real case lines.
    await expect(page.getByText('2 teeth with items', { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: /FDI 11/ })).toBeVisible();
    const back = page.getByRole('link', { name: 'Back to case' });
    await expect(back).toHaveAttribute('href', `/org/${session.orgId}/cases/${kase.caseId}`);
  });

  test('job pack readiness never reports QC green without an inspection', async ({ page, request }) => {
    const session = await seedLab(request, `route-jobpack-${Date.now()}`);
    const kase = await createCase(request, session, 'jobpack');
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/submit`);
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/accept`);
    await openLabRoute(page, session, `/cases/${kase.caseId}/job-pack`);

    await expect(page.getByRole('heading', { level: 1, name: 'Manufacturing job pack', exact: true })).toBeVisible();

    const readiness = page.locator('section').filter({
      has: page.getByRole('heading', { level: 2, name: 'Production readiness', exact: true }),
    });
    await expect(readiness.getByRole('listitem')).toHaveCount(4);
    await expect(readiness.getByText('Pinned design', { exact: true })).toBeVisible();
    await expect(readiness.getByText('QC result', { exact: true })).toBeVisible();

    // Zero inspections is "N/A" (mute), never the green "No failures" state.
    const qcReadiness = readiness.getByRole('listitem').filter({ hasText: 'QC result' });
    await expect(qcReadiness.getByText('N/A', { exact: true })).toBeVisible();
    await expect(readiness.getByText('No failures', { exact: true })).toHaveCount(0);

    const qcSection = page.locator('section').filter({
      has: page.getByRole('heading', { level: 2, name: 'QC result', exact: true }),
    });
    await expect(qcSection.getByText('No inspections recorded yet.', { exact: true })).toBeVisible();
  });

  test('org structure renders the created unit tree, and the unit route resolves', async ({ page, request }) => {
    const session = await seedLab(request, `route-org-${Date.now()}`);
    const stamp = Date.now();
    const parent = await apiJson<{ orgUnitId: string }>(request, session, 'POST', `/orgs/${session.orgId}/org-units`, {
      name: `E2E Studio ${stamp}`,
      kind: 'Team',
      description: null,
      sortOrder: 0,
      isActive: true,
    });
    const child = await apiJson<{ orgUnitId: string }>(request, session, 'POST', `/orgs/${session.orgId}/org-units`, {
      name: `E2E Finishing ${stamp}`,
      kind: 'Department',
      parentId: parent.orgUnitId,
      description: null,
      sortOrder: 0,
      isActive: true,
    });

    await openLabRoute(page, session, '/org-structure');
    await expect(page.getByRole('heading', { level: 1, name: 'Organization Structure', exact: true })).toBeVisible();

    const units = page.locator('section').filter({
      has: page.getByRole('heading', { level: 2, name: 'Units', exact: true }),
    });
    await expect(units.getByText(`E2E Studio ${stamp}`, { exact: true })).toBeVisible();
    await expect(units.getByText('Team', { exact: true })).toBeVisible();
    await expect(units.getByText(`E2E Finishing ${stamp}`, { exact: true })).toBeVisible();
    await expect(units.getByText('Department', { exact: true })).toBeVisible();

    // `/org-structure/:unitId` currently resolves to the same tree page; this
    // asserts the route renders the tree rather than a blank detail surface.
    await page.goto(`/org/${session.orgId}/org-structure/${child.orgUnitId}`);
    await expect(page.getByRole('heading', { level: 1, name: 'Organization Structure', exact: true })).toBeVisible();
    await expect(page.getByText(`E2E Studio ${stamp}`, { exact: true })).toBeVisible();
  });

  test('workflow list opens the builder with the definition name in the h1', async ({ page, request }) => {
    const session = await seedLab(request, `route-workflows-${Date.now()}`);
    const name = `E2E Flow ${Date.now()}`;
    const definition = await apiJson<{ definition: { workflowDefinitionId: string } }>(
      request, session, 'POST', `/orgs/${session.orgId}/workflow-definitions`,
      { name, description: 'Seeded by route coverage', category: 'General' },
    );
    const definitionId = definition.definition.workflowDefinitionId;

    await openLabRoute(page, session, '/workflows');
    await expect(page.getByRole('heading', { level: 1, name: 'Workflow Management', exact: true })).toBeVisible();
    await expect(page.getByText(name, { exact: true })).toBeVisible();

    const open = page.getByRole('link', { name: 'Open', exact: true });
    await expect(open).toHaveAttribute('href', `/org/${session.orgId}/workflows/${definitionId}`);
    await open.click();

    const builderHeading = page.getByRole('heading', { level: 1 });
    await expect(builderHeading).toContainText('Workflow Builder');
    await expect(builderHeading).toContainText(name);
    // A created definition is seeded with Start → Process → End, so the builder
    // must show the real default graph rather than an empty placeholder.
    await expect(page.getByText('Process', { exact: true })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Add stage', exact: true })).toBeVisible();
  });

  test('workflow instance view shows the running stage', async ({ page, request }) => {
    const session = await seedLab(request, `route-instance-${Date.now()}`);
    const kase = await createCase(request, session, 'instance');
    const name = `E2E Runtime ${Date.now()}`;
    const definition = await apiJson<{ definition: { workflowDefinitionId: string } }>(
      request, session, 'POST', `/orgs/${session.orgId}/workflow-definitions`,
      { name, description: null, category: 'General' },
    );
    const definitionId = definition.definition.workflowDefinitionId;
    await apiJson(request, session, 'POST', `/orgs/${session.orgId}/workflow-definitions/${definitionId}/publish`);
    const started = await apiJson<{ instance: { workflowInstanceId: string } }>(
      request, session, 'POST', `/orgs/${session.orgId}/cases/${kase.caseId}/workflow-instances`,
      { workflowDefinitionId: definitionId },
    );

    await openLabRoute(page, session, `/workflow-instances/${started.instance.workflowInstanceId}`);
    await expect(page.getByRole('heading', { level: 1, name, exact: true })).toBeVisible();
    await expect(page.getByText('Current stage: Process', { exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { level: 2, name: 'Stages and tasks', exact: true })).toBeVisible();
    await expect(page.getByText('Process', { exact: true }).first()).toBeVisible();
  });

  test('CAD/CAM queue shows an explicit empty state for a new org', async ({ page, request }) => {
    const session = await seedLab(request, `route-cadcam-${Date.now()}`);
    await openLabRoute(page, session, '/cadcam');

    await expect(page.getByRole('heading', { level: 1, name: 'CAD/CAM Production', exact: true })).toBeVisible();
    const jobs = page.getByRole('region', { name: 'Production jobs', exact: true });
    await expect(jobs).toBeVisible();
    await expect(jobs.getByText('No production job matches these filters.', { exact: true })).toBeVisible();
  });

  test('mesh intelligence shows the no-analysis state, not a blank stage', async ({ page, request }) => {
    const session = await seedLab(request, `route-mesh-${Date.now()}`);
    const assetId = await uploadStl(request, session, 'route-quad.stl');
    await openLabRoute(page, session, `/assets/${assetId}/intelligence`);

    await expect(page.getByRole('heading', { level: 1, name: 'Mesh intelligence', exact: true })).toBeVisible();
    await expect(page.getByText('No analysis recorded for this asset version.', { exact: true })).toBeVisible();
    await expect(page.getByRole('tab', { name: 'Overview', exact: true })).toBeVisible();
    await expectModelStageNotBlank(page);
  });

  test('model comparison loads with an explicit no-comparison fallback', async ({ page, request }) => {
    const session = await seedLab(request, `route-compare-${Date.now()}`);
    const assetId = await uploadStl(request, session, 'route-compare.stl');
    await openLabRoute(page, session, `/assets/${assetId}/compare`);

    await expect(page.getByRole('heading', { level: 1, name: 'Model comparison', exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { level: 2, name: 'Comparison setup', exact: true })).toBeVisible();
    // One version means no reference to compare: the page states that instead
    // of presenting an empty result.
    await expect(page.getByRole('heading', { level: 2, name: 'No comparison loaded', exact: true })).toBeVisible();
    await expect(
      page.getByText('After running, file identity, metadata, structure, and surface differences are shown separately.', { exact: true }),
    ).toBeVisible();
    await expectModelStageNotBlank(page);
  });

  test('precision measurement loads with an empty history and a real stage fallback', async ({ page, request }) => {
    const session = await seedLab(request, `route-measure-${Date.now()}`);
    const kase = await createCase(request, session, 'measure');
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/submit`);
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/accept`);
    const assetId = await uploadStl(request, session, 'route-measure.stl', kase.caseId);

    await openLabRoute(page, session, `/cases/${kase.caseId}/measure/${assetId}`);
    await expect(page.getByRole('heading', { level: 1, name: 'Precision measurement', exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { level: 2, name: 'Source', exact: true })).toBeVisible();
    await expect(page.getByText('No precision measurements are saved for this asset version.', { exact: true }).first()).toBeVisible();
    await expectModelStageNotBlank(page);
  });

  test('clinic presentation renders the clinic projection without lab-internal sections', async ({ page, request }) => {
    const session = await seedLab(request, `route-present-${Date.now()}`);
    const kase = await createCase(request, session, 'present');
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/submit`);
    await apiJson(request, session, 'POST', `/cases/${kase.caseId}/accept`);
    const dentistEmail = `e2e-present-${Date.now()}@clinic.test`;
    await inviteDentist(request, session, kase.clinicId, dentistEmail);

    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, dentistEmail, session.password);
    await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 15_000 });
    await page.goto(`/portal/cases/${kase.caseId}/presentation`);

    await expect(page.getByRole('heading', { level: 1, name: kase.caseNumber, exact: true })).toBeVisible();
    const sections = page.getByRole('navigation', { name: 'Sections', exact: true });
    await expect(sections).toBeVisible();
    await expect(sections.getByRole('button', { name: 'Production', exact: true })).toHaveCount(0);
    await expect(sections.getByRole('button', { name: 'Quality', exact: true })).toHaveCount(0);
    await expect(
      page.getByText('This clinic view includes only clinic-authorized records. Internal laboratory sections are not included.', { exact: true }).first(),
    ).toBeVisible();
    await expect(page.getByText('Laboratory view', { exact: true })).toHaveCount(0);
  });
});
