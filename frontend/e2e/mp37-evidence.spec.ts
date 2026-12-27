// Feature 37 evidence: the real customer tracking journey against the actual
// backend (Test DB only). Production/quality/shipment states come from the
// authoritative source endpoints; the portal renders the tracking projection.
// Screenshots are genuine captures of the running application.

import { execSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { expect, test } from './error-telemetry';
import { approveQualityRelease, loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/evidence/interactive-case-tracking/screenshots';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=',
  'base64',
);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function tokenFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
}

async function createClinic(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, name: string): Promise<string> {
  const clinic = await (await request.post(`${API}/orgs/${orgId}/clinics`, {
    headers: auth,
    data: {
      name, contactName: null, email: null, phone: null, address: null,
      preferences: null, contactConsent: true, preferredChannel: null,
    },
  })).json() as { clinicId: string };
  return clinic.clinicId;
}

async function createAcceptedCase(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, clinicId: string, tag: string,
  dueDate: string | null): Promise<{ caseId: string; caseNumber: string }> {
  const item = await (await request.post(`${API}/orgs/${orgId}/catalog/items`, {
    headers: auth,
    data: { code: `F37${tag}`, name: 'F37 Tracking Crown', category: 'Crown', unit: 'unit', basePrice: 120, currency: 'USD', description: null },
  })).json() as { itemId: string };
  const created = await (await request.post(`${API}/orgs/${orgId}/cases`, {
    headers: auth,
    data: {
      clinicId, dentistId: null, patientRef: `F37-${tag}`, priority: 'Normal',
      dueDate, notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '21', shade: 'B1', material: null, quantity: 1, notes: null }],
    },
  })).json() as { caseId: string };
  expect((await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).ok()).toBeTruthy();
  expect((await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).ok()).toBeTruthy();
  const detail = await (await request.get(`${API}/cases/${created.caseId}`, { headers: auth })).json() as { caseNumber: string };
  return { caseId: created.caseId, caseNumber: detail.caseNumber };
}

async function invitePortalDentist(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, clinicId: string,
  email: string, password: string): Promise<void> {
  await request.post(`${API}/clinics/${clinicId}/dentists`, {
    headers: auth, data: { fullName: 'F37 Portal Dentist', email, phone: null, specialty: null },
  });
  const roles = await (await request.get(`${API}/orgs/${orgId}/roles`, { headers: auth })).json() as { roleId: string; name: string }[];
  const dentistRole = roles.find((r) => r.name === 'Dentist')!.roleId;
  const invitation = await (await request.post(`${API}/orgs/${orgId}/invitations`, {
    headers: auth, data: { email, roleIds: [dentistRole], clinicId },
  })).json() as { invitationId: string };
  const invitePrefix = `invite-${invitation.invitationId.replace(/-/g, '')}`;
  const { text: inviteText } = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith(invitePrefix) && /Accept-Token: (\S+)/.test(body) ? body : null);
  const inviteToken = /Accept-Token: (\S+)/.exec(inviteText)?.[1];
  expect(inviteToken).toBeTruthy();
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: { token: inviteToken, userName: `f37dent${Date.now() % 100000}`, password },
  });
  expect(accepted.status()).toBe(201);
}

async function publishSchedule(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, tag: string): Promise<void> {
  const workcell = await (await request.post(`${API}/orgs/${orgId}/enterprise/workcells`, {
    headers: auth, data: { name: `Mill ${tag}`, code: `W${tag}`, category: null, branchId: null },
  })).json() as { workcellId: string };
  expect(workcell.workcellId).toBeTruthy();
  const plan = await (await request.post(`${API}/orgs/${orgId}/scheduling/plans`, {
    headers: auth,
    data: { name: `F37 Plan ${tag}`, branchId: null, assumptionMinutes: 90, windowStartMinute: 480, windowEndMinute: 1020, horizonDays: 7, workdays: [1, 2, 3, 4, 5] },
  })).json() as { planId: string };
  expect((await request.post(`${API}/orgs/${orgId}/scheduling/plans/${plan.planId}/optimize`, { headers: auth })).ok()).toBeTruthy();
  expect((await request.post(`${API}/orgs/${orgId}/scheduling/plans/${plan.planId}/submit`, { headers: auth })).ok()).toBeTruthy();
  expect((await request.post(`${API}/orgs/${orgId}/scheduling/plans/${plan.planId}/decision`, {
    headers: auth, data: { decision: 'Approve', note: null },
  })).ok()).toBeTruthy();
  const published = await (await request.post(`${API}/orgs/${orgId}/scheduling/plans/${plan.planId}/publish`, {
    headers: auth, data: {},
  })).json() as { status: string };
  expect(published.status).toBe('Published');
}

async function createTask(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, orgId: string, caseId: string, ownerEmail: string): Promise<string> {
  const members = await (await request.get(`${API}/orgs/${orgId}/members`, { headers: auth })).json() as { membershipId: string; email: string }[];
  const owner = members.find((m) => m.email.toLowerCase() === ownerEmail.toLowerCase());
  const task = await (await request.post(`${API}/cases/${caseId}/tasks`, {
    headers: auth,
    data: {
      title: 'Internal laboratory step', notes: null,
      assignedMembershipId: owner?.membershipId ?? null,
      dueDate: null, requiredSkillId: null, priority: 'Normal',
    },
  })).json() as { taskId: string };
  return task.taskId;
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(180_000);

test('mp37 evidence: production journey, timeline, comments, attachment, live update and dispatch', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp37-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinicId = await createClinic(request, auth, seed.orgId, `F37 Clinic ${tag}`);
  const { caseId, caseNumber } = await createAcceptedCase(request, auth, seed.orgId, clinicId, tag, null);
  const taskId = await createTask(request, auth, seed.orgId, caseId, seed.email);
  await publishSchedule(request, auth, seed.orgId, tag);
  expect((await request.post(`${API}/tasks/${taskId}/start`, { headers: auth })).ok()).toBeTruthy();

  const dentistEmail = `f37-${tag}@clinic.test`;
  await invitePortalDentist(request, auth, seed.orgId, clinicId, dentistEmail, seed.password);

  await page.addInitScript(() => {
    if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en');
  });
  await loginUI(page, dentistEmail, seed.password);
  await expect(page).toHaveURL(/\/portal\/?$/, { timeout: 20_000 });
  await page.goto(`/portal/cases/${caseId}`);
  await expect(page.getByText('Case tracking', { exact: true })).toBeVisible({ timeout: 20_000 });

  // Actual production status: a started source task projects to InProduction.
  await expect(page.getByText('In production', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Planned, not a delivery guarantee', { exact: true })).toBeVisible({ timeout: 20_000 });
  // Milestones reflect real sources, never a fabricated percentage.
  await expect(page.getByText('Case milestones', { exact: true })).toBeVisible();
  await expect(page.getByText('Laboratory acceptance', { exact: true })).toBeVisible();
  // Timeline events come from real source records; internal task titles never leak.
  await expect(page.getByText('Order submitted to the laboratory', { exact: true })).toBeVisible();
  await expect(page.getByText('Production started', { exact: true })).toBeVisible();
  await expect(page.getByText('Internal laboratory step', { exact: true })).toHaveCount(0);
  await shot(page, 'tracking-in-production-en.png');

  // Customer comment through the existing portal notes workflow.
  await page.getByPlaceholder('Write your reply…').fill('Please confirm the shade before finishing.');
  await page.getByRole('button', { name: 'Send' }).click();
  await expect(page.getByText('Please confirm the shade before finishing.')).toBeVisible({ timeout: 20_000 });

  // Authorized attachment through the existing Digital Asset pipeline.
  await page.locator('input[type="file"]').setInputFiles({
    name: 'shade-photo.png', mimeType: 'image/png', buffer: PNG,
  });
  await expect(page.getByText('shade-photo.png', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Document added to the case', { exact: true })).toBeVisible({ timeout: 20_000 });

  // Verified real-time update: the laboratory replies through the source API;
  // the open page must update without a reload.
  const reply = await request.post(`${API}/cases/${caseId}/notes`, {
    headers: auth, data: { body: 'Shade confirmed by the laboratory.', kind: 'Message' },
  });
  expect(reply.ok()).toBeTruthy();
  await expect(page.getByText('Shade confirmed by the laboratory.')).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Updates' }).click();
  await expect(page.getByText('Laboratory reply recorded', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'tracking-comments-files-live-en.png');

  // Dispatch journey through the authoritative sources; the page follows live.
  expect((await request.post(`${API}/tasks/${taskId}/complete`, {
    headers: auth, data: { reason: 'Work recorded by the technician.' },
  })).ok()).toBeTruthy();
  const inspection = await (await request.post(`${API}/cases/${caseId}/inspections`, {
    headers: auth, data: { taskId, verdict: 'Pass', reason: null },
  })).json() as { inspectionId: string };
  expect(inspection.inspectionId).toBeTruthy();
  await approveQualityRelease(request, auth, seed.orgId, caseId);
  expect((await request.post(`${API}/cases/${caseId}/complete`, { headers: auth })).ok()).toBeTruthy();
  const draft = await (await request.post(`${API}/orgs/${seed.orgId}/shipments`, {
    headers: auth, data: { caseId },
  })).json() as { shipmentId: string };
  expect((await request.post(`${API}/shipments/${draft.shipmentId}/ready`, { headers: auth })).ok()).toBeTruthy();
  expect((await request.post(`${API}/shipments/${draft.shipmentId}/handover`, {
    headers: auth, data: { method: 'CourierManual', trackingRef: `TRK-F37-${tag}` },
  })).ok()).toBeTruthy();

  await expect(page.getByText('Dispatched', { exact: true }).first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('Case dispatched', { exact: true })).toBeVisible({ timeout: 20_000 });
  await page.getByText('Case milestones', { exact: true }).scrollIntoViewIfNeeded();
  await shot(page, 'tracking-dispatched-en.png');
  await expect(page.getByText(`${caseNumber}`, { exact: true }).first()).toBeVisible();
});

test('mp37 evidence: honest unavailable estimate, delay, RTL, mobile and cross-clinic denial', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp37d-${Date.now()}`);
  const auth = await tokenFor(request, seed.email, seed.password, seed.orgId);
  const tag = String(Date.now() % 100000);
  const clinicA = await createClinic(request, auth, seed.orgId, `F37 Delay Clinic ${tag}`);
  const clinicB = await createClinic(request, auth, seed.orgId, `F37 Other Clinic ${tag}`);
  const tomorrow = new Date(Date.now() + 86400_000).toISOString().slice(0, 10);
  const mine = await createAcceptedCase(request, auth, seed.orgId, clinicA, `${tag}A`, tomorrow);
  const other = await createAcceptedCase(request, auth, seed.orgId, clinicB, `${tag}B`, null);
  await createTask(request, auth, seed.orgId, mine.caseId, seed.email);
  // Real target-date breach: the due date moves into the past on the Test DB.
  execSync(
    `sqlcmd -S localhost -E -I -b -d ${DB} -Q "UPDATE cases.Cases SET DueDate='2020-01-01' WHERE CaseId='${mine.caseId}'"`,
    { stdio: 'pipe' },
  );

  const dentistEmail = `f37d-${tag}@clinic.test`;
  await invitePortalDentist(request, auth, seed.orgId, clinicA, dentistEmail, seed.password);

  await page.addInitScript(() => {
    if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en');
  });
  await loginUI(page, dentistEmail, seed.password);
  await page.goto(`/portal/cases/${mine.caseId}`);
  await expect(page.getByText('Case tracking', { exact: true })).toBeVisible({ timeout: 20_000 });

  // Honest unavailable state: no published schedule covers the open step.
  await expect(page.getByText('Planned completion', { exact: true })).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('The published schedule does not cover every active production step yet.', { exact: true })).toBeVisible({ timeout: 20_000 });
  // Verified delay from the authoritative due date; no invented estimate.
  await expect(page.getByText('The target date has passed and the case is still open.', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'tracking-delay-unavailable-en.png');

  // Persian RTL: chronological order stays oldest-first while the layout flips.
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.reload();
  await expect(page.getByText('پیگیری پرونده', { exact: true })).toBeVisible({ timeout: 20_000 });
  const dir = await page.evaluate(() => document.documentElement.dir);
  expect(dir).toBe('rtl');
  await expect(page.getByText('تاریخ هدف گذشته و پرونده هنوز باز است.', { exact: true })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'tracking-delay-fa.png');

  // Narrow mobile viewport stays usable without horizontal overflow.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(1);
  await shot(page, 'tracking-mobile-fa.png');

  // Cross-clinic denial: another clinic's case is a blind 404 for this user.
  expect((await request.get(`${API}/portal/cases/${other.caseId}/tracking`, {
    headers: await tokenFor(request, dentistEmail, seed.password, seed.orgId),
  })).status()).toBe(404);
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.goto(`/portal/cases/${other.caseId}`);
  await expect(page.getByText('Case tracking', { exact: true })).toHaveCount(0);
  await shot(page, 'tracking-cross-clinic-denied-en.png');
});
