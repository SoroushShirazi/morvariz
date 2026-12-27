// G37 service desk through the real UI + API (Test DB): create a complaint on
// a real case → assign/start/wait/resume/resolve/close through the UI with
// measured times → desk page filters find it → reload persists. Permission
// gates and cross-org blindness via API; no parallel case file is created.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


async function tokenFor(
  request: import('@playwright/test').APIRequestContext,
  email: string,
  password: string,
  orgId: string,
): Promise<string> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  return ((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
}

async function seedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: { Authorization: string },
  orgId: string,
  suffix: string,
): Promise<{ clinicId: string; caseId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: { name: `Desk Clinic ${suffix}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: { code: `DSK${suffix}`, name: 'Desk Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
    })
  ).json()) as { itemId: string };
  const kase = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `DSK-${suffix}`, priority: 'Normal',
        dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  return { clinicId: clinic.clinicId, caseId: kase.caseId };
}

test('desk ticket runs the full lifecycle from real records', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `desk-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await seedCase(request, auth, seed.orgId, String(Date.now()).slice(-6));
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  const desk = page.locator('section', {
    has: page.getByRole('heading', { name: /Service desk|میز خدمت/ }),
  });
  await expect(desk).toBeVisible({ timeout: 15000 });

  // Create a Rush complaint assigned to me.
  const title = `Shade mismatch ${Date.now()}`;
  await desk.getByLabel(/Category|دسته/).selectOption('Complaint');
  await desk.getByLabel(/Priority|اولویت/).selectOption('Rush');
  await desk.getByLabel(/Ticket title|عنوان درخواست/).fill(title);
  await desk.getByLabel(/Description|شرح/).fill('Patient unhappy with A2');
  await desk.getByRole('button', { name: /New ticket|درخواست جدید/ }).click();
  await expect(desk.getByText(title).first()).toBeVisible({ timeout: 15000 });
  await expect(desk.getByText('Open').first()).toBeVisible({ timeout: 15000 });

  // Assign to me, then start (first response is stamped).
  const card = desk.locator('li', { hasText: title });
  await card.getByLabel(/Assign|ارجاع/).selectOption({ index: 1 });
  await expect(card.getByText(/Response time/).first()).toBeVisible({ timeout: 15000 });
  await card.getByRole('button', { name: /Start|شروع/ }).click();
  await expect(card.getByText('In progress').first()).toBeVisible({ timeout: 15000 });

  // Wait on the clinic with a reason, then resume.
  await card.getByRole('button', { name: /Wait on clinic|انتظار کلینیک/ }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await dialog.getByLabel(/Reason|دلیل/).fill('Need a shade photo from the clinic');
  await dialog.getByRole('button', { name: /Wait on clinic|انتظار کلینیک/ }).click();
  await expect(card.getByText('Waiting on clinic').first()).toBeVisible({ timeout: 15000 });
  await card.getByRole('button', { name: /Resume|ادامه/ }).click();
  await expect(card.getByText('In progress').first()).toBeVisible({ timeout: 15000 });

  // Resolve with a resolution note, then close.
  await card.getByRole('button', { name: /Resolve|حل/ }).click();
  const resolveDialog = page.getByRole('dialog');
  await expect(resolveDialog).toBeVisible({ timeout: 15000 });
  await resolveDialog.getByLabel(/Resolution|نتیجه نهایی/).fill('Remade in A3; clinic confirmed fit');
  await resolveDialog.getByRole('button', { name: /^Resolve$|^حل$/ }).click();
  await expect(card.getByText('Resolved').first()).toBeVisible({ timeout: 15000 });
  await card.getByRole('button', { name: /Close|بستن/ }).click();
  const closeDialog = page.getByRole('dialog');
  await expect(closeDialog).toBeVisible({ timeout: 15000 });
  await closeDialog.getByRole('button', { name: /^Close$/ }).click();
  await expect(card.getByText('Closed').first()).toBeVisible({ timeout: 15000 });

  // The desk page finds it via the instant-apply status pills; reload persists everything via the URL.
  await page.goto(`/org/${seed.orgId}/desk`);
  await page.getByRole('button', { name: 'Closed', exact: true }).click();
  await expect(page).toHaveURL(/status=Closed/, { timeout: 15000 });
  await expect(page.getByText(title).first()).toBeVisible({ timeout: 15000 });
  await page.reload();
  await expect(page).toHaveURL(/status=Closed/, { timeout: 15000 });
  await expect(page.getByText(title).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('desk rejects bad transitions, bad owners, and foreign tickets', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `desk-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const { caseId } = await seedCase(request, auth, seed.orgId, String(Date.now()).slice(-6));

  const create = (body: unknown) =>
    request.post(`${API}/cases/${caseId}/tickets`, { headers: auth, data: body });
  // Unknown category/priority and blank titles are rejected.
  expect((await create({ category: 'Plumbing', priority: 'Normal', title: 'T', description: null, ownerMembershipId: null, shipmentId: null, dueDate: null })).status()).toBe(422);
  expect((await create({ category: 'Request', priority: 'Normal', title: '', description: null, ownerMembershipId: null, shipmentId: null, dueDate: null })).status()).toBe(422);
  const good = await create({ category: 'Request', priority: 'Normal', title: 'Real ticket', description: null, ownerMembershipId: null, shipmentId: null, dueDate: null });
  expect(good.status()).toBe(201);
  const ticket = (await good.json()) as { ticketId: string };
  // Start without an owner is a conflict, not a silent success.
  expect((await request.post(`${API}/tickets/${ticket.ticketId}/start`, { headers: auth })).status()).toBe(409);
  // Unknown owners are rejected.
  expect(
    (await request.post(`${API}/tickets/${ticket.ticketId}/assign`, { headers: auth, data: { ownerMembershipId: '00000000-0000-0000-0000-000000000000' } })).status(),
  ).toBe(422);

  // Cross-org access is blind; anonymous is rejected.
  const other = await seedOrg(request, `desk-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/tickets/${ticket.ticketId}`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.get(`${API}/tickets/${ticket.ticketId}`)).status()).toBe(401);
  expect((await request.get(`${API}/orgs/${seed.orgId}/tickets`, { headers: otherAuth })).status()).toBe(403);
  void page;
});
