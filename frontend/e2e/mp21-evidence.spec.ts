// MP21 visual/behavioural evidence: real deterministic copilot over a seeded
// case with a blocked task, inspection, hold, asset, material lot and equipment.
// Isolated Test DB, synthetic fixtures, no external model.

import { expect, test } from './error-telemetry';
import { mkdirSync, readFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { loginUI, loginWithRetry, seedOrg, waitForInboxFileMatching } from './helpers';

const API = process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1';
const EVIDENCE = '../docs/evidence/copilot';
const STL = readFileSync('public/models/bodyParts3D-teeth.stl');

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
  const token = (await login.json()).tokens.accessToken as string;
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
    name: `Copilot Clinic ${tag}`,
    contactName: null, email: null, phone: null, address: null,
    preferences: null, contactConsent: true, preferredChannel: null,
  });
  const item = await api<{ itemId: string }>('POST', `/orgs/${s.orgId}/catalog/items`, {
    code: `CP${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown',
    unit: 'unit', basePrice: 120, currency: 'USD', description: null,
  });
  const created = await api<{ caseId: string }>('POST', `/orgs/${s.orgId}/cases`, {
    clinicId: clinic.clinicId, dentistId: null, patientRef: `CP-${tag}`, priority: 'Rush',
    dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10),
    notes: 'Full contour zirconia; verify shade before sintering.',
    lines: [{ catalogItemId: item.itemId, tooth: '16', shade: 'A2', material: 'Zirconia', quantity: 1, notes: 'lingual contact' }],
  });
  const caseId = created.caseId;
  await api('POST', `/cases/${caseId}/submit`);
  await api('POST', `/cases/${caseId}/accept`);
  const detail = await api<{ caseNumber: string }>('GET', `/cases/${caseId}`);

  const members = await api<{ membershipId: string; userName: string }[]>(
    'GET', `/orgs/${s.orgId}/members`);
  const task = await api<{ taskId: string }>('POST', `/cases/${caseId}/tasks`, {
    title: 'Mill zirconia crown', notes: 'CAM strategy',
    assignedMembershipId: members[0].membershipId, dueDate: null, requiredSkillId: null,
  });
  await api('POST', `/tasks/${task.taskId}/block`, { reason: 'Waiting for shade confirmation.' });
  await api('POST', `/cases/${caseId}/inspections`, {
    taskId: task.taskId, verdict: 'Pass', reason: 'Margins verified under loupe.',
  });
  await api('POST', `/orgs/${s.orgId}/quality/holds`, {
    scopeKind: 'Case', scopeId: caseId, reason: 'Awaiting shade confirmation.',
  });

  const upload = await request.post(`${API}/orgs/${s.orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'crown-16.stl', mimeType: 'model/stl', buffer: STL } },
  });
  expect(upload.ok()).toBeTruthy();

  const stock = await api<{ itemId: string }>('POST', `/orgs/${s.orgId}/inventory/items`, {
    sku: `CPL-${String(Date.now()).slice(-6)}`, name: 'Zirconia Disc', description: null,
    category: 'Ceramic', unit: 'pc', supplier: null, reorderThreshold: null,
  });
  const loc = await api<{ locationId: string }>('POST', `/orgs/${s.orgId}/inventory/locations`, {
    name: `Copilot Shelf ${tag}`,
  });
  await api('POST', `/orgs/${s.orgId}/inventory/receipts`, {
    itemId: stock.itemId, locationId: loc.locationId, quantity: 10, unit: 'pc',
    lot: 'LOT-CP21', unitCost: null, currency: null, reference: null, opKey: `cp21-${Date.now()}`,
  });
  await api('POST', `/orgs/${s.orgId}/inventory/reservations`, {
    itemId: stock.itemId, locationId: loc.locationId, quantity: 1,
    caseId, taskId: task.taskId, opKey: null, note: 'crown', lot: 'LOT-CP21', expiryDate: null,
  });
  await api('POST', `/orgs/${s.orgId}/equipment`, {
    name: 'Milling Unit CP21', model: 'Ceramill', serial: `SN-CP21-${Date.now()}`, location: 'Room A',
  });

  // A second membership with cases.read but no ai.read, for the permission state.
  const role = await api<{ roleId: string }>('POST', `/orgs/${s.orgId}/roles`, {
    name: `Copilot Reader ${Date.now()}`,
  });
  await request.put(`${API}/roles/${role.roleId}/permissions`, {
    headers: auth, data: { permissions: ['cases.read', 'notifications.read'] },
  });
  const restrictedEmail = `copilot-restricted-${tag}@lab.test`;
  const invitation = await api<{ invitationId: string }>('POST', `/orgs/${s.orgId}/invitations`, {
    email: restrictedEmail, roleIds: [role.roleId], clinicId: null,
  });
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: {
      token: await inviteToken(request, invitation.invitationId),
      userName: `cp21r${String(Date.now()).slice(-7)}`,
      password: s.password,
    },
  });
  expect(accepted.status()).toBe(201);

  return {
    s, auth, caseId, caseNumber: detail.caseNumber, taskId: task.taskId,
    restrictedEmail,
  };
}


async function shot(page: import('@playwright/test').Page, file: string) {
  // Clear transient native hover/autofill chrome before evidence capture.
  await page.mouse.move(720, 520);
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/${file}` });
}

async function ask(page: import('@playwright/test').Page, text: string, title: string) {
  const before = await page.locator('article').count();
  await page.getByLabel('Ask the copilot').fill(text);
  await page.getByRole('button', { name: 'Send', exact: true }).click();
  await expect(page.locator('article')).toHaveCount(before + 1, { timeout: 20000 });
  await expect(page.locator('article').last().getByRole('heading', { name: title, exact: true }))
    .toBeVisible({ timeout: 20000 });
  return page.locator('article').last();
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Copilot evidence is captured on desktop, with an explicit mobile pass.');

test.setTimeout(150_000);

test('mp21 evidence: grounded copilot, sources, denial, mobile and RTL', async ({ page, browser, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp21-${Date.now()}`);

  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));

  // Global entry is real navigation, not a hidden URL.
  await expect(page.getByRole('link', { name: 'Copilot', exact: true }).first()).toBeVisible({ timeout: 20000 });
  await page.getByRole('link', { name: 'Copilot', exact: true }).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seeded.s.orgId}/copilot$`), { timeout: 20000 });
  await expect(page.getByRole('heading', { level: 1, name: 'Laboratory Copilot' })).toBeVisible();
  await expect(page.getByText('Local deterministic engine').first()).toBeVisible();
  await shot(page, 'cop-entry-global-en.png');
  await shot(page, 'cop-first-use-en.png');

  // Capability discovery from the empty state.
  await page.getByRole('button', { name: 'What can you do?' }).click();
  await expect(page.locator('article').last().getByRole('heading', { name: 'What I can answer' })).toBeVisible({ timeout: 20000 });
  await shot(page, 'cop-capabilities-en.png');

  // Contextual entry from the case header.
  await page.goto(`/org/${seeded.s.orgId}/cases/${seeded.caseId}`);
  await expect(page.getByRole('link', { name: 'Ask Copilot' })).toBeVisible({ timeout: 20000 });
  await page.getByRole('link', { name: 'Ask Copilot' }).click();
  await expect(page).toHaveURL(new RegExp(`/copilot\\?caseId=${seeded.caseId}`), { timeout: 20000 });
  await shot(page, 'cop-case-context-en.png');

  // Case summary.
  await page.getByRole('button', { name: 'Summarize this case' }).click();
  const summary = page.locator('article').last();
  await expect(summary.getByRole('heading', { name: 'Case summary' })).toBeVisible({ timeout: 20000 });
  await expect(summary.getByText(seeded.caseNumber).first()).toBeVisible();
  await expect(summary.getByText('Sources')).toBeVisible();
  await expect(summary.getByRole('link', { name: 'Open' }).first()).toBeVisible();
  await summary.evaluate((el) => el.scrollIntoView({ block: 'start' }));
  await shot(page, 'cop-case-summary-en.png');

  // Source navigation opens the real record.
  await summary.getByRole('link', { name: 'Open' }).first().click();
  await expect(page).toHaveURL(new RegExp(`/org/${seeded.s.orgId}/cases/${seeded.caseId}$`), { timeout: 20000 });
  await shot(page, 'cop-source-open-en.png');

  // Back to the contextual copilot and ask operational questions.
  await page.goto(`/org/${seeded.s.orgId}/copilot?caseId=${seeded.caseId}`);
  const blocked = await ask(page, 'Why is this production job blocked?', 'Production status');
  await expect(blocked.getByText(/Task blocked|blocked/i).first()).toBeVisible();
  await expect(blocked.getByText('Mill zirconia crown').first()).toBeVisible();
  await shot(page, 'cop-production-blocked-en.png');

  const quality = await ask(page, 'Show the quality records for this case', 'Quality records');
  await expect(quality.getByText('Margins verified under loupe.').first()).toBeVisible();
  await expect(quality.getByText('Awaiting shade confirmation.').first()).toBeVisible();
  await shot(page, 'cop-quality-en.png');

  const assets = await ask(page, 'Find the manufacturing files for this case', 'Digital assets');
  await expect(assets.getByText(/crown-16\.stl/).first()).toBeVisible();
  await shot(page, 'cop-assets-en.png');

  const materials = await ask(page, 'Which material lots are linked to this case?', 'Materials and lots');
  await expect(materials.getByText(/LOT-CP21/).first()).toBeVisible();
  await shot(page, 'cop-materials-en.png');

  const navigation = await ask(page, 'Where do I find material lots?', 'Where to find it');
  await expect(navigation.getByRole('link', { name: 'Open' }).first()).toBeVisible();
  await shot(page, 'cop-navigation-en.png');

  // Feedback is persisted as an audit event, never as training ground truth.
  await page.locator('article').last().getByRole('button', { name: 'Helpful', exact: true }).click();
  await expect(page.locator('article').last().getByText('Recorded')).toBeVisible({ timeout: 15000 });
  await shot(page, 'cop-feedback-en.png');

  // Security: a second organization cannot read the case through the copilot.
  const other = await seedOrg(request, `mp21-other-${Date.now()}`);
  const otherLogin = await loginWithRetry(request, {
    userOrEmail: other.email, password: other.password, organizationId: other.orgId,
  });
  const otherToken = (await otherLogin.json()).tokens.accessToken as string;
  const otherAuth = { Authorization: `Bearer ${otherToken}` };
  const cross = await request.post(`${API}/orgs/${other.orgId}/copilot/ask`, {
    headers: otherAuth,
    data: { question: 'Summarize this case', lang: 'en', contextKind: 'case', contextId: seeded.caseId },
  });
  expect(cross.status()).toBe(200);
  const crossText = await cross.text();
  expect(crossText).not.toContain(seeded.caseNumber);
  expect(crossText).not.toContain(seeded.caseId);
  const wrongOrg = await request.post(`${API}/orgs/${seeded.s.orgId}/copilot/ask`, {
    headers: otherAuth,
    data: { question: 'What needs attention today?', lang: 'en' },
  });
  expect(wrongOrg.status()).toBe(403);

  // A member without ai.read sees a real permission state.
  const restricted = await browser.newContext();
  const denied = await restricted.newPage();
  await denied.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(denied, seeded.restrictedEmail, seeded.s.password);
  await denied.goto(`/org/${seeded.s.orgId}/copilot`);
  await expect(denied.getByText('Permission required')).toBeVisible({ timeout: 20000 });
  await shot(denied, 'cop-permission-denied-en.png');
  await restricted.close();

  // Mobile and Persian RTL.
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seeded.s.orgId}/copilot?caseId=${seeded.caseId}`);
  await expect(page.getByRole('heading', { level: 1, name: 'Laboratory Copilot' })).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(400);
  await shot(page, 'cop-mobile-en.png');

  await page.setViewportSize({ width: 1280, height: 900 });
  await page.goto(`/org/${seeded.s.orgId}/copilot?caseId=${seeded.caseId}`);
  await page.getByRole('button', { name: 'Language' }).click();
  await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
  await expect(page.getByRole('heading', { level: 1, name: /دستیار/ })).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'این پرونده را خلاصه کن' }).click();
  await expect(page.locator('article').last().getByRole('heading', { name: 'خلاصه پرونده' })).toBeVisible({ timeout: 20000 });
  await page.locator('article').last().evaluate((el) => el.scrollIntoView({ block: 'start' }));
  await shot(page, 'cop-rtl-fa.png');
  await page.setViewportSize({ width: 390, height: 844 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(400);
  await shot(page, 'cop-mobile-rtl-fa.png');
});
