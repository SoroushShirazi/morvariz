// Case notes through the real UI + API: a technician records progress on a case,
// the note persists across reload, empty text is refused, and the history stays intact.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');


test('production note is recorded, listed and survives reload', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `notes-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const token = (await login.json()).tokens.accessToken as string;
  const auth = { Authorization: `Bearer ${token}` };

  const clinic = await (await request.post(`${API}/orgs/${seed.orgId}/clinics`, {
    headers: auth,
    data: { name: `Notes Clinic ${Date.now()}`, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null },
  })).json();
  const item = await (await request.post(`${API}/orgs/${seed.orgId}/catalog/items`, {
    headers: auth,
    data: { code: `NT${String(Date.now()).slice(-6)}`, name: 'Notes Crown', category: 'Crown', unit: 'unit', basePrice: 10, currency: 'USD', description: null },
  })).json();
  const created = await (await request.post(`${API}/orgs/${seed.orgId}/cases`, {
    headers: auth,
    data: {
      clinicId: clinic.clinicId, dentistId: null, patientRef: `NT-${Date.now()}`, priority: 'Normal',
      dueDate: new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10), notes: null,
      lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
    },
  })).json();
  const caseId = created.caseId as string;

  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);

  await expect(page.getByRole('heading', { name: 'Notes' })).toBeVisible();
  await expect(page.getByText('No notes recorded yet.')).toBeVisible();

  const noteText = `Crown seated ${Date.now()}, margins verified under loupe.`;
  await page.getByLabel('Add note').fill(noteText);
  await page.getByRole('button', { name: 'Add note' }).click();
  await expect(page.getByText(noteText)).toBeVisible();

  // Second note: ordering is chronological and both survive a reload.
  const second = `Shade check passed ${Date.now()}.`;
  await page.getByLabel('Add note').fill(second);
  await page.getByRole('button', { name: 'Add note' }).click();
  await expect(page.getByText(second)).toBeVisible();

  await page.reload();
  await expect(page.getByText(noteText)).toBeVisible();
  await expect(page.getByText(second)).toBeVisible();

  // The API agrees: two notes, same bodies, chronological order.
  const listed = await (await request.get(`${API}/cases/${caseId}/notes`, { headers: auth })).json();
  expect(listed.length).toBe(2);
  expect(listed[0].body).toBe(noteText);
  expect(listed[1].body).toBe(second);

  // Empty submit is refused by the server contract (validation, not silent success).
  expect((await request.post(`${API}/cases/${caseId}/notes`, {
    headers: auth, data: { body: '   ' },
  })).status()).toBe(422);
});
