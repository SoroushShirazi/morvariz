// MP20 interactive case presentation evidence: internal and clinic audiences on
// one real case, the reused odontogram, real uploaded image/STL/PDF assets, the
// existing 3D preview, design handoff, production, quality, documents, timeline
// and the clinic conversation. Every fixture is synthetic and isolated in the
// Test DB; the image/PDF/STL are disclosed local fixtures, not patient data.

import { expect, test } from './error-telemetry';
import { mkdirSync, readFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';
const EVIDENCE = '../docs/evidence/case-presentation';
// Multi-section screenshot/3D evidence capture can exceed the 60s default.
test.setTimeout(240_000);
const STL = readFileSync('public/models/bodyParts3D-teeth.stl');
const IMAGE = readFileSync('public/og-cover.png');
const PDF = Buffer.from(
  '%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n'
  + '2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n'
  + '3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 200]>>endobj\n'
  + 'trailer<</Root 1 0 R>>\n%%EOF\n',
);

async function inviteToken(
  request: import('@playwright/test').APIRequestContext,
  invitationId: string,
): Promise<string> {
  const prefix = `invite-${invitationId.replace(/-/g, '')}`;
  const { text } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(prefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const match = /Accept-Token: (\S+)/.exec(text);
  if (!match) throw new Error(`No accept token in ${prefix}`);
  return match[1];
}

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, {
    userOrEmail: s.email, password: s.password, organizationId: s.orgId,
  });
  const body = await login.json();
  const token = body.tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  async function api<T>(method: string, url: string, data?: unknown): Promise<T> {
    const r = await request.fetch(`${API}${url}`, {
      method,
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: data === undefined ? undefined : JSON.stringify(data),
    });
    const text = await r.text();
    if (!r.ok()) throw new Error(`${method} ${url} -> ${r.status()}: ${text.slice(0, 300)}`);
    return (text ? JSON.parse(text) : {}) as T;
  }

  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${s.orgId}/clinics`, {
    name: `Presentation Clinic ${tag}`,
    contactName: null, email: null, phone: null, address: null,
    preferences: null, contactConsent: true, preferredChannel: null,
  });
  const zirconia = await api<{ itemId: string }>('POST', `/orgs/${s.orgId}/catalog/items`, {
    code: `CPZ${String(Date.now()).slice(-5)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 120, currency: 'USD', description: null,
  });
  const veneer = await api<{ itemId: string }>('POST', `/orgs/${s.orgId}/catalog/items`, {
    code: `CPV${String(Date.now()).slice(-5)}`, name: 'E.max Veneer', category: 'Veneer',
    unit: 'unit', basePrice: 95, currency: 'USD', description: null,
  });
  const created = await api<{ caseId: string }>('POST', `/orgs/${s.orgId}/cases`, {
    clinicId: clinic.clinicId,
    dentistId: null,
    patientRef: `CP-${tag}`,
    priority: 'Rush',
    dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10),
    notes: 'Full-arch aesthetic rehabilitation; verify shade and midline before sintering.',
    lines: [
      { catalogItemId: zirconia.itemId, tooth: '16', shade: 'A2', material: 'Zirconia', quantity: 1, notes: 'Occlusal clearance 1.8 mm' },
      { catalogItemId: veneer.itemId, tooth: '21', shade: 'A1', material: 'Lithium disilicate', quantity: 1, notes: 'Match central incisor midline' },
      { catalogItemId: zirconia.itemId, tooth: '36', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null },
    ],
  });
  const caseId = created.caseId;
  await api('POST', `/cases/${caseId}/submit`);
  await api('POST', `/cases/${caseId}/accept`);

  const members = await api<{ membershipId: string; userName: string }[]>(
    'GET', `/orgs/${s.orgId}/members`);
  const ownerMembershipId = members[0].membershipId;
  const task = await api<{ taskId: string }>('POST', `/cases/${caseId}/tasks`, {
    title: 'Mill zirconia crown 16', notes: 'CAM strategy: 0.6 mm margin',
    assignedMembershipId: ownerMembershipId, dueDate: null, requiredSkillId: null,
  });
  await api('POST', `/tasks/${task.taskId}/start`);

  async function upload(name: string, mimeType: string, buffer: Buffer) {
    const r = await request.post(`${API}/orgs/${s.orgId}/files?caseId=${caseId}`, {
      headers: auth,
      multipart: { file: { name, mimeType, buffer } },
    });
    const text = await r.text();
    if (!r.ok()) throw new Error(`upload ${name} -> ${r.status()}: ${text.slice(0, 300)}`);
    return JSON.parse(text) as { assetId: string; version: number };
  }

  const image = await upload('intraoral-fixture.png', 'image/png', IMAGE);
  const model = await upload('crown-16.stl', 'model/stl', STL);
  const document = await upload('prescription-fixture.pdf', 'application/pdf', PDF);

  await api('POST', `/cases/${caseId}/handoffs`, {
    assetId: model.assetId, assetVersion: model.version, taskId: task.taskId,
    supersedesHandoffId: null, note: 'CAM input for crown 16',
  });
  await api('POST', `/cases/${caseId}/inspections`, {
    taskId: task.taskId, verdict: 'Pass', reason: 'Margins verified under loupe.',
  });
  await api('POST', `/orgs/${s.orgId}/quality/holds`, {
    scopeKind: 'Case', scopeId: caseId, reason: 'Awaiting clinic shade confirmation.',
  });

  const dentistEmail = `cp-dentist-${tag}@clinic.test`;
  await api('POST', `/clinics/${clinic.clinicId}/dentists`, {
    fullName: 'Presentation Dentist', email: dentistEmail, phone: null, specialty: 'Prosthodontics',
  });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${s.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist');
  if (!dentistRole) throw new Error('Dentist role missing');
  const invitation = await api<{ invitationId: string }>('POST', `/orgs/${s.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole.roleId], clinicId: clinic.clinicId,
  });
  const accept = await request.post(`${API}/invitations/accept`, {
    data: {
      token: await inviteToken(request, invitation.invitationId),
      userName: `cpdent${String(Date.now()).slice(-8)}`,
      password: s.password,
    },
  });
  expect(accept.status()).toBe(201);

  return {
    orgId: s.orgId, email: s.email, password: s.password, auth, token, caseId,
    clinicId: clinic.clinicId, imageId: image.assetId, modelId: model.assetId,
    documentId: document.assetId, dentistEmail,
  };
}

async function visible(page: import('@playwright/test').Page, text: string) {
  await expect(page.getByText(text, { exact: false }).first()).toBeVisible({ timeout: 20000 });
}

async function goSection(
  page: import('@playwright/test').Page, name: string, key: string,
) {
  await page.getByRole('button', { name, exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`section=${key}`), { timeout: 15000 });
  await expect(page.getByRole('heading', { level: 2, name, exact: true })).toBeVisible({ timeout: 15000 });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Case presentation evidence is captured on desktop, with an explicit mobile pass.');

test('mp20 evidence: internal and clinic presentation on one real case', async ({ page, browser, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp20-${Date.now()}`);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.email, seeded.password);
  await page.waitForURL(new RegExp(`/org/${seeded.orgId}`));

  // Entry point is the normal case screen, not a hidden URL.
  await page.goto(`/org/${seeded.orgId}/cases/${seeded.caseId}`);
  await expect(page.getByRole('link', { name: 'Case presentation' })).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Due date', { exact: true }).first()).toBeVisible({ timeout: 20000 });
  await page.screenshot({ path: `${EVIDENCE}/cp-entry-case-detail-en.png` });
  await page.getByRole('link', { name: 'Case presentation' }).click();
  await expect(page).toHaveURL(new RegExp(`/cases/${seeded.caseId}/presentation$`), { timeout: 20000 });
  await visible(page, 'Laboratory view');
  await visible(page, 'Zirconia Crown');
  await page.waitForTimeout(400);
  await page.screenshot({ path: `${EVIDENCE}/cp-overview-desktop-en.png` });

  // Dental chart: reuse of the existing odontogram plus explicit tooth selection.
  await goSection(page, 'Dental chart', 'chart');
  await expect(page.locator('button[data-tooth="16"]')).toBeVisible({ timeout: 20000 });
  await page.locator('button[data-tooth="16"]').click();
  await expect(page.locator('button[data-tooth="16"]')).toHaveAttribute('aria-pressed', 'true');
  await visible(page, 'Occlusal clearance 1.8 mm');
  await page.waitForTimeout(300);
  await page.screenshot({ path: `${EVIDENCE}/cp-chart-tooth-desktop-en.png` });

  // Restorations reflect persisted case lines with their notes.
  await goSection(page, 'Restorations', 'restorations');
  await visible(page, 'Match central incisor midline');
  await page.screenshot({ path: `${EVIDENCE}/cp-restorations-desktop-en.png` });

  // Clinical media: protected thumbnail fetch + larger preview dialog.
  await goSection(page, 'Clinical media', 'media');
  await visible(page, 'intraoral-fixture.png');
  await page.waitForTimeout(600);
  await page.screenshot({ path: `${EVIDENCE}/cp-media-desktop-en.png` });
  await page.getByRole('button', { name: /intraoral-fixture\.png/ }).first().click();
  await expect(page.getByRole('dialog')).toBeVisible({ timeout: 15000 });
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${EVIDENCE}/cp-media-preview-desktop-en.png` });
  await page.keyboard.press('Escape');

  // Digital model: the existing Three.js preview, loaded on demand.
  await goSection(page, 'Digital models', 'models');
  await expect(page.getByText(/Triangles/).first()).toBeVisible({ timeout: 30000 });
  await expect(page.getByRole('link', { name: 'Open in Studio' }).first()).toBeVisible();
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${EVIDENCE}/cp-models-desktop-en.png` });

  // Design handoff, production context, quality evidence.
  await goSection(page, 'Design and revisions', 'design');
  await visible(page, 'CAM input for crown 16');
  await page.screenshot({ path: `${EVIDENCE}/cp-design-desktop-en.png` });

  await goSection(page, 'Production', 'production');
  await visible(page, 'Mill zirconia crown 16');
  await page.screenshot({ path: `${EVIDENCE}/cp-production-desktop-en.png` });

  await goSection(page, 'Quality', 'quality');
  await visible(page, 'Awaiting clinic shade confirmation.');
  await visible(page, 'Margins verified under loupe.');
  await page.screenshot({ path: `${EVIDENCE}/cp-quality-desktop-en.png` });

  // Documents use authorized delivery, then the timeline.
  await goSection(page, 'Documents', 'documents');
  await visible(page, 'prescription-fixture.pdf');
  await page.screenshot({ path: `${EVIDENCE}/cp-documents-desktop-en.png` });

  await goSection(page, 'Timeline', 'timeline');
  await visible(page, 'Case accepted');
  await page.screenshot({ path: `${EVIDENCE}/cp-timeline-desktop-en.png` });

  // Security: the clinic token is rejected for internal data and assets.
  const dentistLogin = await loginWithRetry(request, {
    userOrEmail: seeded.dentistEmail, password: seeded.password,
  });
  const dentistBody = await dentistLogin.json();
  const dentistToken = dentistBody.tokens.accessToken as string;
  const dentistAuth = { Authorization: `Bearer ${dentistToken}` };
  const internalAsClinic = await request.get(
    `${API}/orgs/${seeded.orgId}/cases/${seeded.caseId}/presentation`, { headers: dentistAuth });
  expect(internalAsClinic.status()).toBe(403);
  const internalAsset = await request.get(`${API}/files/${seeded.imageId}/content`, { headers: dentistAuth });
  expect(internalAsset.status()).toBe(403);

  // A second organization cannot reach the case, even with the right route.
  const other = await seedOrg(request, `mp20-other-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, {
    userOrEmail: other.email, password: other.password, organizationId: other.orgId,
  });
  const otherToken = (await otherLogin.json()).tokens.accessToken as string;
  const otherAuth = { Authorization: `Bearer ${otherToken}` };
  expect((await request.get(
    `${API}/orgs/${seeded.orgId}/cases/${seeded.caseId}/presentation`, { headers: otherAuth })).status()).toBe(403);
  expect((await request.get(
    `${API}/orgs/${other.orgId}/cases/${seeded.caseId}/presentation`, { headers: otherAuth })).status()).toBe(404);

  // Clinic presentation: separate authenticated session, clinic-safe sections.
  const clinicContext = await browser.newContext();
  const clinic = await clinicContext.newPage();
  await clinic.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(clinic, seeded.dentistEmail, seeded.password);
  await expect(clinic).toHaveURL(/\/portal\/?$/, { timeout: 20000 });
  await clinic.goto(`/portal/cases/${seeded.caseId}`);
  await expect(clinic.getByRole('link', { name: 'Case presentation' })).toBeVisible({ timeout: 20000 });
  await clinic.screenshot({ path: `${EVIDENCE}/cp-entry-portal-en.png` });
  await clinic.getByRole('link', { name: 'Case presentation' }).click();
  await expect(clinic).toHaveURL(new RegExp(`/portal/cases/${seeded.caseId}/presentation$`), { timeout: 20000 });
  await visible(clinic, 'Clinic view');
  await visible(clinic, 'Zirconia Crown');
  await expect(clinic.getByRole('button', { name: 'Production', exact: true })).toHaveCount(0);
  await expect(clinic.getByRole('button', { name: 'Quality', exact: true })).toHaveCount(0);
  await clinic.screenshot({ path: `${EVIDENCE}/cp-clinic-overview-desktop-en.png` });

  await goSection(clinic, 'Discussion', 'discussion');
  await clinic.getByPlaceholder('Write a reply or feedback...').fill('Shade confirmed; proceed with sintering.');
  await clinic.getByRole('button', { name: 'Send', exact: true }).click();
  await visible(clinic, 'Shade confirmed; proceed with sintering.');
  await clinic.waitForTimeout(300);
  await clinic.screenshot({ path: `${EVIDENCE}/cp-clinic-discussion-desktop-en.png` });

  // The laboratory sees the persisted clinic feedback in its own workflow.
  await page.goto(`/org/${seeded.orgId}/cases/${seeded.caseId}`);
  await visible(page, 'Shade confirmed; proceed with sintering.');

  // Mobile pass on the internal presentation.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seeded.orgId}/cases/${seeded.caseId}/presentation`);
  await expect(page.getByRole('heading', { level: 1 })).toContainText('C-2026-', { timeout: 20000 });
  await visible(page, 'Zirconia Crown');
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${EVIDENCE}/cp-mobile-overview-en.png` });

  // Persian RTL pass.
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  await page.goto(`/org/${seeded.orgId}/cases/${seeded.caseId}/presentation`);
  await expect(page.getByRole('heading', { level: 1 })).toContainText('C-2026-', { timeout: 20000 });
  await page.waitForTimeout(600);
  await page.screenshot({ path: `${EVIDENCE}/cp-rtl-desktop-fa.png` });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seeded.orgId}/cases/${seeded.caseId}/presentation`);
  await expect(page.getByRole('heading', { level: 1 })).toContainText('C-2026-', { timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(800);
  await page.screenshot({ path: `${EVIDENCE}/cp-mobile-rtl-fa.png` });

  await clinicContext.close();
});
