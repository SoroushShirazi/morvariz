// MP22 evidence: real clinic submission through the existing portal wizard,
// deterministic text extraction over submitted Case documents, candidate
// conflict/review/apply, clinic clarification, acceptance, and the resulting
// case. Isolated Test DB; synthetic text only (PDF is intentionally not OCRed).

import { expect, test } from './error-telemetry';
import { mkdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';
const EVIDENCE = '../docs/evidence/intake';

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

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Intake evidence is captured on desktop, with an explicit mobile/RTL pass.');

test.setTimeout(180_000);

test('mp22 evidence: clinic intake, extraction, conflict, clarification and acceptance', async ({ page, browser, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const tag = `${Date.now()}`;
  const seed = await seedOrg(request, `mp22-${tag}`);
  const ownerLogin = await loginWithRetry(request, {
    userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId,
  });
  const ownerBody = await ownerLogin.json();
  const auth = { Authorization: `Bearer ${ownerBody.tokens.accessToken as string}` };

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

  const clinic = await api<{ clinicId: string }>('POST', `/orgs/${seed.orgId}/clinics`, {
    name: `Intake Clinic ${tag}`, contactName: null, email: null, phone: null,
    address: null, preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string; code: string }>('POST', `/orgs/${seed.orgId}/catalog/items`, {
    code: `I${tag.slice(-5)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 120, currency: 'USD', description: null,
  });
  const dentistEmail = `intake-dentist-${tag}@clinic.test`;
  await api('POST', `/clinics/${clinic.clinicId}/dentists`, {
    fullName: 'Intake Dentist', email: dentistEmail, phone: null, specialty: 'Prosthodontics',
  });
  const roles = await api<{ roleId: string; name: string }[]>('GET', `/orgs/${seed.orgId}/roles`);
  const dentistRole = roles.find((r) => r.name === 'Dentist')!;
  const invitation = await api<{ invitationId: string }>('POST', `/orgs/${seed.orgId}/invitations`, {
    email: dentistEmail, roleIds: [dentistRole.roleId], clinicId: clinic.clinicId,
  });
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: {
      token: await inviteToken(request, invitation.invitationId),
      userName: `intaked${tag.slice(-7)}`, password: seed.password,
    },
  });
  expect(accepted.status()).toBe(201);

  const patientRef = `P-INTAKE-${tag}`;
  const dueDate = new Date(Date.now() + 12 * 86400000).toISOString().slice(0, 10);
  const textA = Buffer.from(
    `patient_ref: ${patientRef}\npriority: Rush\ndue_date: ${dueDate}\nnotes: Please preserve the incisal edge.\nunknown_reference: ZX-42\n`,
  );
  const textB = Buffer.from('priority: Normal\nshade_system: Vita Classical\n');

  // Clinic: real portal wizard, draft files, and submission.
  const clinicContext = await browser.newContext();
  const clinicPage = await clinicContext.newPage();
  await clinicPage.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(clinicPage, dentistEmail, seed.password);
  await expect(clinicPage).toHaveURL(/\/portal\/?$/, { timeout: 20000 });
  await shot(clinicPage, 'intake-clinic-entry-en.png');
  await clinicPage.getByRole('button', { name: 'New order' }).click();
  await expect(clinicPage).toHaveURL(/\/portal\/order/, { timeout: 15000 });

  await clinicPage.getByLabel('Patient ref').fill(patientRef);
  await clinicPage.getByLabel('Priority').selectOption('Normal');
  await clinicPage.getByLabel('Due date').fill(dueDate);
  await clinicPage.getByLabel('Note').fill('Clinic prescription attached.');
  await shot(clinicPage, 'intake-clinic-step1-en.png');
  await clinicPage.getByRole('button', { name: 'Continue', exact: true }).click();

  await clinicPage.locator('select').first().selectOption(item.itemId);
  await clinicPage.getByLabel('Tooth').first().fill('16');
  await clinicPage.getByLabel('Shade').first().fill('A2');
  await clinicPage.getByLabel('Material').first().fill('Zirconia');
  await clinicPage.getByLabel('Qty').first().fill('1');
  await shot(clinicPage, 'intake-clinic-lines-en.png');
  await clinicPage.getByRole('button', { name: 'Save and continue' }).click();

  await expect(clinicPage.getByText('Draft saved.')).toBeVisible({ timeout: 20000 });
  await clinicPage.locator('input[type="file"]').setInputFiles([
    { name: 'prescription-a.txt', mimeType: 'text/plain', buffer: textA },
    { name: 'prescription-b.txt', mimeType: 'text/plain', buffer: textB },
  ]);
  await expect(clinicPage.getByText('prescription-a.txt')).toBeVisible({ timeout: 20000 });
  await expect(clinicPage.getByText('prescription-b.txt')).toBeVisible({ timeout: 20000 });
  await shot(clinicPage, 'intake-clinic-files-en.png');
  await clinicPage.getByRole('button', { name: 'Continue', exact: true }).click();
  await expect(clinicPage.getByRole('button', { name: 'Submit order' })).toBeVisible({ timeout: 15000 });
  await shot(clinicPage, 'intake-clinic-review-en.png');
  await clinicPage.getByRole('button', { name: 'Submit order' }).click();
  await expect(clinicPage.getByText('Order submitted.').first()).toBeVisible({ timeout: 20000 });
  await shot(clinicPage, 'intake-clinic-submitted-en.png');

  const clinicLogin = await loginWithRetry(request, {
    userOrEmail: dentistEmail, password: seed.password,
  });
  const clinicToken = (await clinicLogin.json()).tokens.accessToken as string;
  const caseList = await (await request.get(`${API}/portal/cases?page=1&pageSize=50`, {
    headers: { Authorization: `Bearer ${clinicToken}` },
  })).json() as { items: { caseId: string; caseNumber: string; patientRef: string }[] };
  const caseRow = caseList.items.find((c) => c.patientRef === patientRef);
  expect(caseRow).toBeTruthy();
  const caseId = caseRow!.caseId;
  const caseNumber = caseRow!.caseNumber;

  // Laboratory queue and detail.
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/intake`);
  await expect(page.getByText(caseNumber).first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-queue-en.png');
  await page.locator('a', { hasText: caseNumber }).first().click();
  await expect(page).toHaveURL(new RegExp(`/intake/${caseId}`), { timeout: 20000 });
  await expect(page.getByRole('heading', { level: 1, name: caseNumber })).toBeVisible();
  await shot(page, 'intake-detail-en.png');

  await page.getByRole('button', { name: 'Analyze documents' }).click();
  await expect(page.getByText('Documents analyzed.')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('prescription-a.txt').first()).toBeVisible();
  await expect(page.getByText('Priority', { exact: true }).first()).toBeVisible();
  await shot(page, 'intake-candidates-en.png');

  const rushCard = page.locator('li', { hasText: 'Priority' }).filter({ hasText: 'Rush' }).first();
  await expect(rushCard).toBeVisible();
  await rushCard.getByRole('button', { name: 'Confirm', exact: true }).click();
  await expect(page.getByText('Saved.')).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-conflict-en.png');

  await page.getByRole('button', { name: 'Apply verified changes' }).filter({ visible: true }).first().click();
  await expect(page.getByText('Verified changes applied to the case.')).toBeVisible({ timeout: 20000 });
  const afterApply = await request.get(`${API}/cases/${caseId}`, { headers: auth });
  expect((await afterApply.json()).priority).toBe('Rush');
  expect((await afterApply.json()).status).toBe('Submitted');

  await expect(page.getByText('Revisions: 1')).toBeVisible({ timeout: 20000 });
  await page.getByLabel('Note', { exact: true }).fill('Header note verified during intake review.');
  await expect(page.getByLabel('Note', { exact: true })).toHaveValue('Header note verified during intake review.');
  await page.getByLabel('Correction reason (optional)').fill('Header correction confirmed by the reviewer');
  await page.getByRole('button', { name: 'Apply verified changes' }).filter({ visible: true }).first().click();
  await expect(page.getByText('Verified changes applied to the case.')).toBeVisible({ timeout: 20000 });
  const afterHeader = await (await request.get(`${API}/cases/${caseId}`, { headers: auth })).json();
  expect(afterHeader.notes).toBe('Header note verified during intake review.');
  expect(afterHeader.revisionCount).toBe(2);

  await page.getByRole('button', { name: 'Send question' }).click();
  await page.getByRole('dialog').getByLabel('Question').fill('Please confirm the shade system for tooth 16.');
  await page.getByRole('dialog').getByLabel('Related fields').fill('shade, tooth');
  await page.getByRole('dialog').getByRole('button', { name: 'Send question' }).click();
  await expect(page.getByText('Clarification sent.')).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-clarification-en.png');

  // Clinic responds to the precise question through the portal.
  await clinicPage.goto(`/portal/cases/${caseId}`);
  await expect(clinicPage.getByRole('heading', { name: 'Laboratory clarification requests' })).toBeVisible({ timeout: 20000 });
  await clinicPage.getByPlaceholder('Write the requested clarification…').fill('Vita Classical A2.');
  await clinicPage.getByRole('button', { name: 'Send response' }).click();
  await expect(clinicPage.getByText('Vita Classical A2.')).toBeVisible({ timeout: 20000 });
  await shot(clinicPage, 'intake-clinic-response-en.png');

  // Laboratory resolves the answered clarification and accepts.
  await page.reload();
  await expect(page.getByText('Vita Classical A2.')).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Resolve', exact: true }).click();
  await expect(page.getByText('Resolved', { exact: true }).first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-resolved-en.png');
  await page.getByRole('button', { name: 'Accept case' }).filter({ visible: true }).first().click();
  await page.getByRole('button', { name: 'Confirm acceptance' }).filter({ visible: true }).first().click();
  await expect(page.getByText('Case accepted.')).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-accepted-en.png');

  await page.getByRole('link', { name: 'Open case' }).click();
  await expect(page).toHaveURL(new RegExp(`/cases/${caseId}$`), { timeout: 20000 });
  await expect(page.getByText('Accepted').first()).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-case-en.png');

  // Cross-org intake access is denied.
  const other = await seedOrg(request, `mp22-other-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, {
    userOrEmail: other.email, password: other.password, organizationId: other.orgId,
  });
  const otherAuth = { Authorization: `Bearer ${(await otherLogin.json()).tokens.accessToken as string}` };
  expect((await request.get(`${API}/orgs/${other.orgId}/intake/${caseId}`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.get(`${API}/orgs/${seed.orgId}/intake/${caseId}`, { headers: otherAuth })).status()).toBe(403);

  // Mobile and Persian RTL laboratory review.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/intake/${caseId}`);
  await expect(page.getByRole('heading', { level: 1, name: caseNumber })).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await shot(page, 'intake-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await page.reload();
  await expect(page.getByRole('heading', { level: 1, name: caseNumber })).toBeVisible({ timeout: 20000 });
  await shot(page, 'intake-rtl-fa.png');

  const clinicFaContext = await browser.newContext();
  const clinicFa = await clinicFaContext.newPage();
  await clinicFa.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  await loginUI(clinicFa, dentistEmail, seed.password);
  await expect(clinicFa).toHaveURL(/\/portal\/?$/, { timeout: 20000 });
  await clinicFa.goto(`/portal/cases/${caseId}`);
  const faClarification = clinicFa.getByRole('heading', { name: /درخواست/ });
  await expect(faClarification).toBeVisible({ timeout: 20000 });
  await faClarification.scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await shot(clinicFa, 'intake-clinic-rtl-fa.png');
  await clinicFaContext.close();

  await clinicContext.close();
});
