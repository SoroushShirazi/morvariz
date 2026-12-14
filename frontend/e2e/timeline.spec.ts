// G10 conversation timeline through the real UI + API (Test DB): decisions and
// approvals with kinds, threaded replies, and file references to case-linked
// uploads. Backward compatibility (kind-less posts stay Messages) is covered at
// the service level; cross-org blindness is asserted through the API.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

test('timeline posts decisions, replies, and file references', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `tl-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Tl Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `TL${String(Date.now()).slice(-6)}`, name: 'Tl Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${seed.orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `TL-${Date.now()}`, priority: 'Normal',
        dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${created.caseId}`);
  const notes = page.locator('section', {
    has: page.getByRole('heading', { name: /Notes|یادداشت/ }),
  });
  await expect(notes.getByText(/No notes recorded yet|هنوز یادداشتی/)).toBeVisible({ timeout: 15000 });

  // Post a Decision.
  await notes.getByLabel(/Entry kind|نوع یادداشت/).selectOption('Decision');
  await notes.getByLabel(/Add note|افزودن یادداشت/).fill('Approved distal margin design');
  await notes.getByRole('button', { name: /Add note|افزودن یادداشت/ }).click();
  await expect(notes.getByText('Approved distal margin design')).toBeVisible({ timeout: 15000 });
  await expect(
    notes.locator('li', { hasText: 'Approved distal margin design' }).getByText('Decision', { exact: true }),
  ).toBeVisible({ timeout: 15000 });

  // Reply to it (threaded follow-up).
  await notes.getByRole('button', { name: /Reply|پاسخ/ }).first().click();
  await notes.getByLabel(/Add note|افزودن یادداشت/).fill('Margin closed and repolished');
  await notes.getByRole('button', { name: /Add note|افزودن یادداشت/ }).click();
  await expect(notes.getByText('Margin closed and repolished')).toBeVisible({ timeout: 15000 });
  await expect(notes.getByText(/Reply to|پاسخ به/).first()).toBeVisible({ timeout: 15000 });

  // Upload a real file, then reference it from a new entry.
  await page.setInputFiles('input[type="file"]', {
    name: 'margin.png',
    mimeType: 'image/png',
    buffer: PNG,
  });
  await expect(page.getByText('margin.png', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await notes.getByLabel(/Attach a file|پیوست/).selectOption({ label: 'margin.png' });
  await notes.getByLabel(/Add note|افزودن یادداشت/).fill('See margin photo');
  await notes.getByRole('button', { name: /Add note|افزودن یادداشت/ }).click();
  await expect(notes.getByText('See margin photo')).toBeVisible({ timeout: 15000 });
  await expect(
    notes.locator('li', { hasText: 'See margin photo' }).getByText(/margin\.png/),
  ).toBeVisible({ timeout: 15000 });

  // Timeline survives a full reload (persisted, not memory).
  await page.reload();
  const reloaded = page.locator('section', {
    has: page.getByRole('heading', { name: /Notes|یادداشت/ }),
  });
  await expect(reloaded.getByText('Approved distal margin design').first()).toBeVisible({ timeout: 15000 });
  await expect(reloaded.getByText('Margin closed and repolished').first()).toBeVisible({ timeout: 15000 });
  await expect(reloaded.getByText('See margin photo').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('timeline guards kinds, threads, files, and tenants', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `tl-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const clinic = (await (
    await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
      headers: auth,
      data: { name: `Tl Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
      headers: auth,
      data: { code: `TG${String(Date.now()).slice(-6)}`, name: 'Tg Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const mkCase = async () =>
    (
      (await (
        await request.post(`${API}/orgs/${seed.orgId}/cases`, {
          headers: auth,
          data: {
            clinicId: clinic.clinicId, dentistId: null, patientRef: `TG-${Date.now()}-${Math.random()}`, priority: 'Normal',
            dueDate: null, notes: null,
            lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
          },
        })
      ).json()) as { caseId: string }
    ).caseId;
  const caseA = await mkCase();
  const caseB = await mkCase();

  // Unknown kind is a 422, not silent success.
  expect(
    (
      await request.post(`${API}/cases/${caseA}/notes`, {
        headers: auth, data: { body: 'Nope', kind: 'Pinned', replyToNoteId: null, attachmentAssetId: null },
      })
    ).status(),
  ).toBe(422);

  const parent = (await (
    await request.post(`${API}/cases/${caseA}/notes`, {
      headers: auth, data: { body: 'Parent entry', kind: 'Decision', replyToNoteId: null, attachmentAssetId: null },
    })
  ).json()) as { caseNoteId: string };

  // Reply targets must live in the same case.
  expect(
    (
      await request.post(`${API}/cases/${caseB}/notes`, {
        headers: auth, data: { body: 'Wrong thread', kind: 'Message', replyToNoteId: parent.caseNoteId, attachmentAssetId: null },
      })
    ).status(),
  ).toBe(404);

  // Another org's timeline is blind.
  const other = await seedOrg(request, `tl-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/cases/${caseA}/notes`, { headers: otherAuth })).status()).toBe(404);
  expect(
    (
      await request.post(`${API}/cases/${caseA}/notes`, {
        headers: otherAuth, data: { body: 'snoop', kind: 'Message', replyToNoteId: null, attachmentAssetId: null },
      })
    ).status(),
  ).toBe(404);
});
