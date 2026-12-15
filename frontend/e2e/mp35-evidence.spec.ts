// Phase 35 evidence: real inspection review and explicit product quality release
// over the isolated test API. No mocked readiness or review responses.

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/quality-management-product-conformity/screenshots';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop with tablet/RTL passes.');
test.setTimeout(180_000);

async function tokenFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

test('mp35 evidence: inspection review, blocked release, approved release, RTL', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp35-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Q35 Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `Q35${tag}`, name: 'Q35 Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `Q35-${tag}`, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json() as { caseId: string };
  expect((await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  const caseDetail = await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json() as { caseNumber: string };
  const caseNumber = caseDetail.caseNumber;
  const inspection = await request.post(`${API}/cases/${created.caseId}/inspections`, {
    headers: auth,
    data: { taskId: null, verdict: 'Pass', reason: 'P35 synthetic final conformity check', templateId: null, templateRevisionNumber: null },
  });
  expect(inspection.status()).toBe(201);
  const inspectionRow = await inspection.json() as { inspectionId: string };
  // An approved Pass must carry at least one recorded result; a zero-evidence
  // Pass is the defect this fixture guards against.
  expect((await request.post(`${API}/cases/${created.caseId}/inspections/${inspectionRow.inspectionId}/observations`, {
    headers: auth,
    data: {
      item: 'final-conformity', observedValue: 'Visual and dimensional check complete', unit: null,
      reference: 'P35 synthetic fixture — not a laboratory requirement', result: 'Pass', evidenceAssetId: null,
    },
  })).status()).toBe(201);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'quality-center-en.png');

  // Release is blocked while the final inspection awaits review.
  await page.getByRole('tab', { name: 'Product release' }).click();
  await page.getByLabel('Case id').fill(created.caseId);
  await page.getByRole('button', { name: 'Evaluate readiness' }).click();
  await expect(page.getByText('Blocked', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('inspection-review', { exact: true }).first()).toBeVisible();
  await shot(page, 'quality-release-blocked-en.png');

  // Approve the recorded result through the inspection review queue.
  await page.getByRole('tab', { name: 'Inspection review' }).click();
  await expect(page.getByRole('button', { name: new RegExp(caseNumber) }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: new RegExp(caseNumber) }).first().click();
  await page.getByLabel('Review note').fill('Independent review: result and evidence verified.');
  await shot(page, 'quality-inspection-review-en.png');
  await page.getByRole('button', { name: 'Approve result' }).click();
  await expect(page.getByText('No inspection is awaiting review.', { exact: true })).toBeVisible({ timeout: 20_000 });

  // Explicit release request and approval.
  await page.getByRole('tab', { name: 'Product release' }).click();
  await page.getByLabel('Case id').fill(created.caseId);
  await page.getByRole('button', { name: 'Evaluate readiness' }).click();
  await expect(page.getByText('Ready with warnings', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByLabel('Decision note').fill('Final quality release approved.');
  await page.getByRole('button', { name: 'Request release' }).click();
  await expect(page.getByRole('button', { name: 'Approve release' })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Approve release' }).click();
  await expect(page.getByText('Approved', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'quality-release-approved-en.png');

  // Tablet release workspace.
  await page.setViewportSize({ width: 834, height: 1112 });
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await page.getByRole('tab', { name: 'Product release' }).click();
  await page.getByLabel('Case id').fill(created.caseId);
  await page.getByRole('button', { name: 'Evaluate readiness' }).click();
  await expect(page.getByText('Approved', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'quality-release-tablet-en.png');

  // Persian RTL inspection review surface.
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 20_000 });
  await page.getByRole('tab', { name: 'بازبینی بازرسی‌ها' }).click();
  await shot(page, 'quality-inspection-review-fa.png');
});

test('mp35 evidence: characteristics plan, measurement workspace and review approval', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp35c-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Q35C Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `Q35C${tag}`, name: 'Q35C Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `Q35C-${tag}`, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json() as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });
  const caseDetail = await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json() as { caseNumber: string };

  const template = await (await request.post(`${API}/orgs/${seed.orgId}/quality/templates`, {
    headers: auth, data: { title: `Criteria plan ${tag}`, category: 'Crown', stage: 'Final' },
  })).json() as { templateId: string };
  const itemsJson = JSON.stringify([{
    code: 'dim', text: 'Dimension', requiresEvidence: false, resultType: 'numeric',
    unit: 'mm', min: 1, max: 10, source: 'TEST FIXTURE — not a laboratory requirement',
  }]);
  expect((await request.post(`${API}/quality/templates/${template.templateId}/revisions`, {
    headers: auth, data: { title: null, itemsJson },
  })).status()).toBe(201);
  expect((await request.post(`${API}/quality/templates/${template.templateId}/submit`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/quality/templates/${template.templateId}/approve`, { headers: auth })).status()).toBe(200);
  expect((await request.post(`${API}/quality/templates/${template.templateId}/release`, { headers: auth })).status()).toBe(200);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await page.getByRole('tab', { name: 'Inspection execution' }).click();
  await page.getByLabel('Case id').fill(created.caseId);
  await page.getByRole('button', { name: 'Load inspections' }).click();
  // A zero-evidence Pass is not submittable: a verdict must be chosen and a
  // Pass needs the pinned released plan that review will evaluate.
  const createInspection = page.getByRole('button', { name: 'Create inspection' });
  await expect(createInspection).toBeDisabled();
  await expect(page.getByText('Overall verdict: Required', { exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Pass', exact: true }).click();
  await expect(page.getByText('This inspection is not linked to a characteristics plan.', { exact: true })).toBeVisible();
  await expect(createInspection).toBeDisabled();
  await page.getByLabel('Inspection plan').selectOption(template.templateId);
  await expect(createInspection).toBeEnabled();
  await page.getByLabel('Reason / note').fill('Criteria run for Phase 35 evidence');
  await createInspection.click();
  await expect(page.getByText('Characteristics and criteria', { exact: true })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('combobox', { name: /Characteristic/ }).selectOption('dim');
  await page.getByLabel('Observed value').fill('5');
  await page.getByRole('button', { name: 'Add observation' }).click();
  await expect(page.getByText('Conforming', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('dim', { exact: true }).first()).toBeVisible();
  await shot(page, 'quality-inspection-workspace-en.png');

  await page.getByRole('tab', { name: 'Inspection review' }).click();
  await page.getByRole('button', { name: new RegExp(caseDetail.caseNumber) }).first().click();
  await page.getByLabel('Review note').fill('Criterion, unit and value verified.');
  await page.getByRole('button', { name: 'Approve result' }).click();
  await expect(page.getByText('No inspection is awaiting review.', { exact: true })).toBeVisible({ timeout: 20_000 });
});

test('mp35 evidence: CAPA effectiveness review, independent review and close gating', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp35capa-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Q35 CAPA Clinic ${tag}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json() as { clinicId: string };
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `Q35CAPA${tag}`, name: 'Q35 CAPA Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: { clinicId: clinic.clinicId, dentistId: null, patientRef: `Q35CAPA-${tag}`, priority: 'Normal', dueDate: null, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }] },
  })).json() as { caseId: string };
  await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth });

  const failed = await (await request.post(`${API}/cases/${created.caseId}/inspections`, {
    headers: auth,
    data: { taskId: null, verdict: 'Fail', reason: 'Effectiveness evidence fixture', templateId: null, templateRevisionNumber: null },
  })).json() as { inspectionId: string };
  const ncr = await (await request.post(`${API}/cases/${created.caseId}/ncrs`, {
    headers: auth,
    data: { inspectionId: failed.inspectionId, category: 'Process', title: `CAPA ${tag}`,
      description: 'Effectiveness evidence fixture; no real clinical values are asserted.',
      evidenceAssetId: null, taskId: null, operationId: null, equipmentId: null, materialMovementId: null, opKey: null },
  })).json() as { ncrId: string };
  const investigation = await (await request.post(`${API}/quality/ncrs/${ncr.ncrId}/investigation`, {
    headers: auth, data: { ownerId: null },
  })).json() as { investigationId: string };
  const members = await (await request.get(`${API}/orgs/${seed.orgId}/members`, { headers: auth })).json() as
    { membershipId: string; userId: string }[];
  const owner = members.find((m) => m.userId === seed.userId) ?? members[0];
  const action = await (await request.post(`${API}/quality/investigations/${investigation.investigationId}/actions`, {
    headers: auth, data: { title: `CAPA action ${tag}`, responsibleId: owner.membershipId, dueDate: null },
  })).json() as { actionId: string };
  await request.post(`${API}/quality/actions/${action.actionId}/complete`, {
    headers: auth, data: { note: 'Implementation completed for the effectiveness fixture.', evidenceAssetId: null },
  });

  const role = await (await request.post(`${API}/orgs/${seed.orgId}/roles`, {
    headers: auth, data: { name: `Quality reviewer ${tag}` },
  })).json() as { roleId: string };
  expect((await request.put(`${API}/roles/${role.roleId}/permissions`, {
    headers: auth, data: { permissions: ['quality.read', 'quality.inspect', 'capa.manage'] },
  })).status()).toBe(200);

    async function invite(email: string, userName: string): Promise<void> {
    const invitation = await (await request.post(`${API}/orgs/${seed.orgId}/invitations`, {
      headers: auth, data: { email, roleIds: [role.roleId], clinicId: null },
    })).json() as { invitationId: string };
    const prefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
    const { text } = await waitForInboxFileMatching(request, (name, body) =>
      name.startsWith(prefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
    const token = /Accept-Token: (\S+)/.exec(text)?.[1];
    expect(token).toBeTruthy();
    expect((await request.post(`${API}/invitations/accept`, {
      data: { token, userName, password: seed.password },
    })).status()).toBe(201);
  }

  const verifierEmail = `mp35ver-${tag}@lab.test`;
  await invite(verifierEmail, `mp35ver-${tag}`);
  const verifierAuth = await tokenFor(request, verifierEmail, seed.password, seed.orgId);
  expect((await request.post(`${API}/quality/actions/${action.actionId}/verify`, {
    headers: verifierAuth, data: { result: 'Implementation record checked by an independent verifier.' },
  })).status()).toBe(200);

  // The implementation verifier cannot record effectiveness; a third member must.
  expect((await request.post(`${API}/quality/actions/${action.actionId}/effectiveness`, {
    headers: verifierAuth,
    data: { method: 'Verifier self-review attempt', windowStart: isoDaysAgo(5), windowEnd: isoDaysAgo(0), result: 'Effective', evidenceAssetId: null, note: 'Should be refused.' },
  })).status()).toBe(403);

  const reviewerEmail = `mp35rev-${tag}@lab.test`;
  await invite(reviewerEmail, `mp35rev-${tag}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, reviewerEmail, seed.password);
  await page.goto(`/org/${seed.orgId}/quality-center`);
  await page.getByRole('tab', { name: 'Nonconformances' }).click();
  await page.getByRole('button', { name: new RegExp(`CAPA ${tag}`) }).click();
  await expect(page.getByText(`CAPA action ${tag}`, { exact: true })).toBeVisible({ timeout: 20_000 });
  await page.getByLabel('Effectiveness method').fill('Review of rework records and recurrence reports');
  // The window is one accessible range control (inline calendar), not two
  // date inputs. Pick a deterministic past range in the previous month.
  const windowRange = page.getByRole('group', { name: 'Window start – Window end' });
  await windowRange.getByRole('button', { name: 'Previous month' }).click();
  await windowRange.getByRole('button', { name: '1', exact: true }).click();
  await windowRange.getByRole('button', { name: '2', exact: true }).click();
  await page.getByLabel('Effectiveness note').fill('No recurrence was recorded in the review window.');
  await page.getByRole('button', { name: 'Record effectiveness review' }).click();
  await expect(page.getByText('Review history', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Effective', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'quality-capa-effectiveness-en.png');
  await page.getByRole('button', { name: 'Close action' }).click();
  await expect(page.getByText('Closed', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
});

function isoDaysAgo(days: number): string {
  return new Date(Date.now() - days * 86_400_000).toISOString().slice(0, 10);
}

test('mp35 evidence: tenant isolation and unauthenticated refusal', async ({ request }) => {
  const seedA = await seedOrg(request, `mp35a-${Date.now()}`);
  const authA = await tokenFor(request, seedA.email, seedA.password, seedA.orgId);
  const seedB = await seedOrg(request, `mp35b-${Date.now()}`);
  const authB = await tokenFor(request, seedB.email, seedB.password, seedB.orgId);

  expect((await request.get(`${API}/orgs/${seedA.orgId}/quality/inspections/pending-review`, { headers: authB })).status()).toBe(403);
  expect((await request.get(`${API}/orgs/${seedA.orgId}/quality/releases/readiness?caseId=${crypto.randomUUID()}`, { headers: authB })).status()).toBe(403);
  expect((await request.get(`${API}/orgs/${seedB.orgId}/quality/inspections/pending-review`, { headers: authB })).status()).toBe(200);
  expect((await request.get(`${API}/orgs/${seedA.orgId}/quality/inspections/pending-review`)).status()).toBe(401);
});
