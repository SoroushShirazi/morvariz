// MP17 visual evidence: two independent authenticated browser contexts on one
// version-pinned review, real surface anchor, thread, presence polling, and a
// newer-version warning. Test stack only; synthetic STL fixture is disclosed.
import { expect, test } from './error-telemetry';
import { mkdirSync, readFileSync } from 'node:fs';
import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const EVIDENCE = '../docs/product/collaborative-review/evidence';
const STL = readFileSync('public/models/bodyParts3D-teeth.stl');

function translatedStl(source: Buffer, dx: number): Buffer {
  const out = Buffer.from(source);
  const triangles = out.readUInt32LE(80);
  for (let i = 0; i < triangles; i++) {
    const base = 84 + i * 50;
    for (let v = 0; v < 3; v++) {
      const offset = base + 12 + v * 12;
      out.writeFloatLE(out.readFloatLE(offset) + dx, offset);
    }
  }
  return out;
}

async function inboxToken(
  request: import('@playwright/test').APIRequestContext,
  prefix: string,
  email: string,
  marker: string,
): Promise<string> {
  const inbox = await getInboxDir(request);
  const files = (await readdir(inbox)).filter((f) => f.startsWith(prefix)).sort();
  for (let i = files.length - 1; i >= 0; i--) {
    const text = await readFile(path.join(inbox, files[i]), 'utf8');
    if (!text.includes(`To: ${email}`)) continue;
    const match = new RegExp(`${marker}: (\\S+)`).exec(text);
    if (match) return match[1];
  }
  throw new Error(`No ${prefix} token for ${email}`);
}

async function seed(request: import('@playwright/test').APIRequestContext, tag: string) {
  const s = await seedOrg(request, tag);
  const login = await loginWithRetry(request, { userOrEmail: s.email, password: s.password, organizationId: s.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };
  const clinic = await (await request.post(`${API}/orgs/${s.orgId}/clinics`, {
    headers: auth,
    data: { name: `RV Evidence ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${s.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `RV${String(Date.now()).slice(-6)}`, name: 'Zirconia Crown', category: 'Crown', unit: 'unit', basePrice: 100, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${s.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `RV-EV-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 6 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: 'Zirconia', quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;
  await request.post(`${API}/cases/${caseId}/submit`, { headers: auth });
  await request.post(`${API}/cases/${caseId}/accept`, { headers: auth });
  const upload = await request.post(`${API}/orgs/${s.orgId}/files?caseId=${caseId}`, {
    headers: auth, multipart: { file: { name: 'review-fixture.stl', mimeType: 'model/stl', buffer: STL } },
  });
  expect(upload.ok()).toBeTruthy();
  const asset = await upload.json();
  const measurementResponse = await request.post(`${API}/cases/${caseId}/precision-measurements`, {
    headers: auth,
    data: {
      type: 'distance', assetId: asset.assetId, name: 'Evidence span v1', note: null,
      featureKey: null, tooth: null,
      anchors: [{ x: 21.281, y: -138.766, z: 1481.415 }, { x: 31.281, y: -138.766, z: 1481.415 }],
    },
  });
  expect(measurementResponse.ok()).toBeTruthy();
  const measurement = await measurementResponse.json();
  const role = await (await request.post(`${API}/orgs/${s.orgId}/roles`, {
    headers: auth, data: { name: `Reviewer-${Date.now()}` },
  })).json();
  await request.put(`${API}/roles/${role.roleId}/permissions`, {
    headers: auth,
    data: { permissions: ['users.read', 'notifications.read', 'cases.read', 'design.review', 'assets.read', 'assets.download'] },
  });
  const memberEmail = `rv-${tag}-member@lab.test`;
  const memberUser = `rv${tag}member`;
  const invocation = await request.post(`${API}/orgs/${s.orgId}/invitations`, {
    headers: auth, data: { email: memberEmail, roleIds: [role.roleId], clinicId: null },
  });
  expect(invocation.ok()).toBeTruthy();
  const invitation = await invocation.json();
  const accepted = await request.post(`${API}/invitations/accept`, {
    data: { token: await inboxToken(request, 'invite-', memberEmail, 'Accept-Token'), userName: memberUser, password: s.password },
  });
  expect(accepted.status()).toBe(201);
  return {
    s, auth, caseId, assetId: asset.assetId as string,
    measurementId: measurement.measurementId as string, memberEmail, memberUser,
  };
}

async function loginSecond(browser: import('@playwright/test').Browser, email: string, password: string) {
  const context = await browser.newContext();
  const page = await context.newPage();
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, email, password);
  return { context, page };
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640,
  'Collaborative review evidence is captured in the desktop viewport, with an explicit mobile pass.');

test('mp17 evidence: two clients, spatial item, thread, presence, close, newer version', async ({ page, browser, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp17-${Date.now()}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));

  // Entry point from Digital Studio.
  await page.goto(`/org/${seeded.s.orgId}/studio?caseId=${seeded.caseId}&assetId=${seeded.assetId}`);
  await expect(page.getByRole('heading', { name: 'Digital Studio' })).toBeVisible({ timeout: 15000 });
  const reviewEntry = page.getByRole('link', { name: 'Collaborative review' }).first();
  await expect(reviewEntry).toBeVisible({ timeout: 20000 });
  await page.screenshot({ path: `${EVIDENCE}/rv-studio-entry-en.png` });
  const reviewHref = await reviewEntry.getAttribute('href');
  expect(reviewHref).toBeTruthy();

  // Create a version-pinned session from the real setup page.
  await page.goto(reviewHref!);
  await expect(page.getByRole('heading', { name: 'New review session' })).toBeVisible({ timeout: 15000 });
  await page.getByLabel('Session title').fill('Occlusal contact review');
  await page.getByLabel('Scope').fill('Check the mesial contact and confirm the observed surface area.');
  await page.locator('label', { hasText: seeded.memberUser }).locator('input[type="checkbox"]').check();
  await page.screenshot({ path: `${EVIDENCE}/rv-create-desktop-en.png` });
  await page.getByRole('button', { name: 'Create and open' }).click();
  await expect(page.getByRole('heading', { name: 'Occlusal contact review' })).toBeVisible({ timeout: 20000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Model loaded').first()).toBeVisible({ timeout: 20000 });
  await page.setViewportSize({ width: 1600, height: 1000 });
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/rv-workspace-desktop-en.png` });

  const second = await loginSecond(browser, seeded.memberEmail, seeded.s.password);
  await second.page.goto(`/org/${seeded.s.orgId}/notifications`);
  await expect(second.page.getByText('You were invited to a collaborative review').first()).toBeVisible({ timeout: 20000 });
  await second.page.getByText('You were invited to a collaborative review').first().click();
  const reviewNotifLink = second.page.getByRole('link', { name: 'Review session' }).first();
  await expect(reviewNotifLink).toBeVisible({ timeout: 15000 });
  await reviewNotifLink.scrollIntoViewIfNeeded();
  await second.page.waitForTimeout(250);
  await second.page.screenshot({ path: `${EVIDENCE}/rv-notification-invite-en.png` });
  await reviewNotifLink.click();
  await expect(second.page.getByRole('heading', { name: 'Occlusal contact review' })).toBeVisible({ timeout: 20000 });
  await second.page.screenshot({ path: `${EVIDENCE}/rv-second-client-desktop-en.png` });

  // Owner creates a real surface-anchored review item.
  await page.getByRole('button', { name: 'Pick a surface point' }).click();
  const canvas = page.locator('canvas').first();
  await canvas.scrollIntoViewIfNeeded();
  const box = await canvas.boundingBox();
  if (!box) throw new Error('review canvas not visible');
  await page.mouse.click(box.x + box.width * 0.5, box.y + box.height * 0.5);
  await expect(page.getByText('Surface point selected')).toBeVisible({ timeout: 15000 });
  await page.getByLabel('Title').fill('Mesial contact looks tight');
  await page.getByRole('textbox', { name: 'Observation' }).fill('The pointed area should be checked before release. This anchor is stored against v1.');
  await page.getByLabel('Link measurement').selectOption(seeded.measurementId);
  await page.getByRole('button', { name: 'Save item' }).click();
  await expect(page.getByText('Review item saved.')).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(500);
  await page.screenshot({ path: `${EVIDENCE}/rv-spatial-item-desktop-en.png` });
  await page.getByText('Evidence', { exact: true }).scrollIntoViewIfNeeded();
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/rv-evidence-desktop-en.png` });

  // Second client refreshes and sees the durable item, then replies.
  await second.page.reload();
  await expect(second.page.getByRole('button', { name: /Mesial contact looks tight/ }).first()).toBeVisible({ timeout: 20000 });
  await second.page.getByRole('button', { name: /Mesial contact looks tight/ }).first().click();
  await second.page.getByPlaceholder('Add technical context…').fill('Confirmed on the second client. I will check the opposing surface.');
  await second.page.getByRole('button', { name: 'Add comment' }).click();
  await expect(second.page.getByText('Comment added.')).toBeVisible({ timeout: 20000 });
  await second.page.screenshot({ path: `${EVIDENCE}/rv-thread-second-client-desktop-en.png` });

  // Owner sees the comment after refresh; presence polling is real (not WebSocket).
  await page.waitForTimeout(11_000);
  await page.reload();
  await expect(page.getByText('Confirmed on the second client.')).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Model loaded').first()).toBeVisible({ timeout: 20000 });
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/rv-presence-desktop-en.png` });

  // Resolve, close, then upload a newer version and verify the pin does not move.
  await page.getByLabel('Resolution note').fill('Contact reviewed and accepted for the next design revision.');
  await page.getByRole('button', { name: 'Resolve', exact: true }).click();
  await expect(page.getByText('Review item resolved.')).toBeVisible({ timeout: 20000 });
  await page.getByRole('button', { name: 'Close session' }).click();
  await expect(page.getByText('Session closed.')).toBeVisible({ timeout: 20000 });
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: `${EVIDENCE}/rv-closed-desktop-en.png` });

  const v2 = await request.post(`${API}/orgs/${seeded.s.orgId}/files?caseId=${seeded.caseId}&supersedesAssetId=${seeded.assetId}`, {
    headers: seeded.auth, multipart: { file: { name: 'review-fixture-v2.stl', mimeType: 'model/stl', buffer: translatedStl(STL, 0.25) } },
  });
  expect(v2.ok()).toBeTruthy();
  await page.reload();
  await expect(page.getByText('A newer version is available')).toBeVisible({ timeout: 20000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('Model loaded').first()).toBeVisible({ timeout: 20000 });
  await page.waitForTimeout(250);
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.screenshot({ path: `${EVIDENCE}/rv-newer-version-desktop-en.png` });
  await second.context.close();
});

test('mp17 evidence: Persian RTL and mobile review layout', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seeded = await seed(request, `mp17fa-${Date.now()}`);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  await loginUI(page, seeded.s.email, seeded.s.password);
  await page.waitForURL(new RegExp(`/org/${seeded.s.orgId}`));
  await page.goto(`/org/${seeded.s.orgId}/reviews/new?caseId=${seeded.caseId}&assetId=${seeded.assetId}`);
  await expect(page.getByRole('heading', { name: 'نشست بازبینی جدید' })).toBeVisible({ timeout: 15000 });
  await page.getByLabel('عنوان نشست').fill('بازبینی تماس اکلوزال');
  await page.getByLabel('دامنه').fill('بررسی تماس مزیال و سطح مشاهده‌شده.');
  await page.screenshot({ path: `${EVIDENCE}/rv-create-desktop-fa.png` });
  await page.getByRole('button', { name: 'ایجاد و باز کردن' }).click();
  await expect(page.getByRole('heading', { name: 'بازبینی تماس اکلوزال' })).toBeVisible({ timeout: 20000 });
  await expect(page.locator('canvas').first()).toBeVisible({ timeout: 20000 });
  await expect(page.getByText('مدل بارگذاری شد').first()).toBeVisible({ timeout: 20000 });
  await page.waitForTimeout(250);
  await page.screenshot({ path: `${EVIDENCE}/rv-workspace-desktop-fa.png` });
  await page.setViewportSize({ width: 390, height: 844 });
  await page.screenshot({ path: `${EVIDENCE}/rv-workspace-mobile-fa.png` });
});
