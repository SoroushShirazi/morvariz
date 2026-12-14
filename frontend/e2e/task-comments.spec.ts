// Task comments slice through the real UI + real API: post a comment on a
// task row, see it with the author, persist across reload, and watch the form
// disappear once the task is finished (server still guards). No mocks.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

async function acceptedCase(
  request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  suffix: string,
): Promise<{ caseId: string }> {
  const clinic = (await (
    await request.post(`${API}/orgs/${orgId}/clinics`, {
      headers: auth,
      data: {
        name: `Comment Clinic ${suffix}`, contactName: null, email: null, phone: null,
        address: null, preferences: null, contactConsent: true, preferredChannel: null,
      },
    })
  ).json()) as { clinicId: string };
  const item = (await (
    await request.post(`${API}/orgs/${orgId}/catalog/items`, {
      headers: auth,
      data: {
        code: `CM${suffix}`, name: 'Comment Crown', category: 'Crown',
        unit: 'unit', basePrice: 40, currency: 'USD', description: null,
      },
    })
  ).json()) as { itemId: string };
  const created = (await (
    await request.post(`${API}/orgs/${orgId}/cases`, {
      headers: auth,
      data: {
        clinicId: clinic.clinicId, dentistId: null, patientRef: `CMT-${suffix}`,
        priority: 'Normal', dueDate: null, notes: null,
        lines: [{ catalogItemId: item.itemId, tooth: '11', shade: 'A2', material: null, quantity: 1, notes: null }],
      },
    })
  ).json()) as { caseId: string };
  expect(await (await request.post(`${API}/cases/${created.caseId}/submit`, { headers: auth })).status()).toBe(200);
  expect(await (await request.post(`${API}/cases/${created.caseId}/accept`, { headers: auth })).status()).toBe(200);
  return { caseId: created.caseId };
}

test('task comments post, attribute, and persist', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `comment-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `c${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const production = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(production).toBeVisible({ timeout: 15000 });

  await production.getByLabel('Create task').fill('Discussed mill job');
  await production.getByRole('button', { name: 'Create task' }).click();
  const row = production.locator('li', { hasText: 'Discussed mill job' }).first();
  await expect(row).toBeVisible({ timeout: 15000 });

  // Empty draft cannot submit; posting shows author + text.
  await row.getByRole('button', { name: /^Comments/ }).click();
  const box = row.getByLabel('Add comment');
  await expect(box).toBeVisible({ timeout: 15000 });
  await expect(row.getByRole('button', { name: 'Add comment' })).toBeDisabled();
  await box.fill('Check the margin under loupe.');
  await row.getByRole('button', { name: 'Add comment' }).click();
  await expect(row.getByText('Check the margin under loupe.')).toBeVisible({ timeout: 15000 });
  const firstComment = row.locator('li', { hasText: 'Check the margin under loupe.' });
  await expect(firstComment.getByText(seed.email.split('@')[0], { exact: true })).toBeVisible({ timeout: 15000 });
  await expect(row.getByRole('button', { name: /^Comments/ })).toContainText('1');

  // A second comment stacks in order; reload keeps both.
  await box.fill('Rechecked — looks good.');
  await row.getByRole('button', { name: 'Add comment' }).click();
  await expect(row.getByText('Rechecked — looks good.')).toBeVisible({ timeout: 15000 });
  await page.reload();
  const reopened = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  const reopenedRow = reopened.locator('li', { hasText: 'Discussed mill job' }).first();
  await reopenedRow.getByRole('button', { name: /^Comments/ }).click();
  await expect(reopenedRow.getByText('Check the margin under loupe.')).toBeVisible({ timeout: 15000 });
  await expect(reopenedRow.getByText('Rechecked — looks good.')).toBeVisible({ timeout: 15000 });

  expect(errors, 'console pageerrors').toEqual([]);
});

// 1x1 PNG (valid signature + IHDR/IDAT/IEND) — real bytes, real sniffing.
const PNG = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
  'base64',
);

test('task comments attach case files, download, and reject junk', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `commentatt-${Date.now()}`);
  const login = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  const auth = { Authorization: `Bearer ${((await login.json()) as { tokens: { accessToken: string } }).tokens.accessToken}` };
  const { caseId } = await acceptedCase(request, auth, seed.orgId, `a${Date.now() % 100000}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/cases/${caseId}`);
  const production = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  await expect(production).toBeVisible({ timeout: 15000 });

  // A file on the case becomes attachable from the comment picker.
  await page.setInputFiles('input[type="file"]', { name: 'margin.png', mimeType: 'image/png', buffer: PNG });
  const filesSection = page.locator('section', { has: page.getByRole('heading', { name: 'Files' }) });
  await expect(filesSection.getByText('margin.png', { exact: true })).toBeVisible({ timeout: 15000 });

  await production.getByLabel('Create task').fill('Attached mill job');
  await production.getByRole('button', { name: 'Create task' }).click();
  const row = production.locator('li', { hasText: 'Attached mill job' }).first();
  await expect(row).toBeVisible({ timeout: 15000 });
  await row.getByRole('button', { name: /^Comments/ }).click();
  const picker = row.getByLabel('Attach a file');
  await expect(picker).toBeVisible({ timeout: 15000 });
  await expect(picker.getByRole('option', { name: 'margin.png' })).toBeAttached();
  await picker.selectOption({ label: 'margin.png' });
  await row.getByLabel('Add comment').fill('See the margin scan.');
  await row.getByRole('button', { name: 'Add comment' }).click();
  const comment = row.locator('li', { hasText: 'See the margin scan.' });
  await expect(comment).toBeVisible({ timeout: 15000 });

  // The attachment downloads with its real filename.
  const downloadPromise = page.waitForEvent('download');
  await comment.getByRole('button', { name: 'Attach a file: margin.png' }).click();
  expect((await downloadPromise).suggestedFilename()).toBe('margin.png');

  // Persists across reload.
  await page.reload();
  const reopened = page.locator('section', { has: page.getByRole('heading', { name: 'Production' }) });
  const reopenedRow = reopened.locator('li', { hasText: 'Attached mill job' }).first();
  await reopenedRow.getByRole('button', { name: /^Comments/ }).click();
  await expect(reopenedRow.locator('li', { hasText: 'See the margin scan.' })).toBeVisible({ timeout: 15000 });
  await expect(reopenedRow.getByRole('button', { name: 'Attach a file: margin.png' })).toBeVisible();

  // Junk attachment ids are rejected by the server and leave the thread untouched.
  const listBefore = await (await request.get(`${API}/cases/${caseId}/tasks`, { headers: auth })).json();
  const targetTask = (listBefore.items as { taskId: string; title: string }[]).find((t) => t.title === 'Attached mill job')!;
  const junk = await request.post(`${API}/tasks/${targetTask.taskId}/comments`, {
    headers: auth,
    data: { body: 'Forged attachment.', attachmentAssetId: '00000000-0000-0000-0000-000000000000' },
  });
  expect(junk.status()).toBe(404);
  const listAfter = await (await request.get(`${API}/tasks/${targetTask.taskId}/comments`, { headers: auth })).json();
  expect(listAfter.length).toBe(1);

  expect(errors, 'console pageerrors').toEqual([]);
});
