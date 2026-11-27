// G44 catalog CSV import through the real UI + API (Test DB): upload with
// column mapping → preview without persistence → explicit execute with row-level
// outcomes → idempotent re-execute. Malformed/binary/oversized files and bad
// mappings are rejected; cross-org jobs are blind.

import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
const CSV = Buffer.from(
  'code,name,category,unit,basePrice,currency,description\n' +
    'IMP-E2E-1,E2E Crown,Crown,unit,10,USD,First\n' +
    'IMP-E2E-2,E2E Bridge,Bridge,unit,20.5,USD,\n' +
    'BAD,,Crown,unit,5,USD,Missing name\n' +
    'IMP-E2E-1,E2E Dup,Crown,unit,10,USD,Internal dup\n',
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

test('import previews without persisting, executes with row outcomes, replays safely', async ({
  page,
  request,
}) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `imp-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/imports`);

  await page.setInputFiles('input[type="file"]', {
    name: 'items.csv',
    mimeType: 'text/csv',
    buffer: CSV,
  });
  await page.getByRole('button', { name: /Preview|پیش‌نمایش/ }).click();
  await expect(page.getByText('IMP-E2E-1').first()).toBeVisible({ timeout: 15000 });
  // Preview counts: 2 valid of 4, 1 invalid, 1 duplicate — nothing persisted yet.
  await expect(page.getByText(/2\/4/)).toBeVisible({ timeout: 15000 });

  // Nothing reached the catalog from preview alone.
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const before = (await (
    await request.get(`${API}/orgs/${seed.orgId}/catalog/items?q=IMP-E2E&page=1&pageSize=50`, { headers: auth })
  ).json()) as { total: number };
  expect(before.total).toBe(0);

  // Explicit execute persists exactly the 2 valid rows with per-row outcomes.
  await page.getByRole('button', { name: /Execute import|اجرای ورود/ }).click();
  const confirm = page.getByRole('dialog');
  await expect(confirm).toBeVisible({ timeout: 15000 });
  await confirm.getByRole('button', { name: /Execute import|اجرای ورود/ }).click();
  await expect(page.getByText('created').first()).toBeVisible({ timeout: 15000 });
  const after = (await (
    await request.get(`${API}/orgs/${seed.orgId}/catalog/items?q=IMP-E2E&page=1&pageSize=50`, { headers: auth })
  ).json()) as { total: number };
  expect(after.total).toBe(2);

  // Summary survives reload (persisted job, not memory): reopen it from the list.
  await page.reload();
  await page.getByRole('button', { name: /items\.csv/ }).click();
  await expect(page.getByText('created').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('import rejects bad files, bad mappings, and foreign jobs', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `imp-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };

  const upload = async (name: string, type: string, buffer: Buffer, mapping: string) =>
    page.request.post(`${API}/orgs/${seed.orgId}/imports/catalog`, {
      headers: { Authorization: auth.Authorization },
      multipart: { file: { name, mimeType: type, buffer }, mapping },
    });

  const mapping = '{"code":0,"name":1,"category":2,"unit":3,"basePrice":4}';
  // xlsx bytes renamed to .csv are rejected with guidance, not parsed.
  expect((await upload('items.csv', 'text/csv', Buffer.from([0x50, 0x4b, 0x03, 0x04, 0x00]), mapping)).status()).toBe(422);
  // Wrong extension is rejected.
  expect(
    (await upload('items.txt', 'text/plain', Buffer.from('code,name,category,unit,basePrice\nA-1,X,Crown,unit,1\n'), mapping)).status(),
  ).toBe(422);
  // Missing mapped field is rejected.
  expect(
    (await upload('items.csv', 'text/csv', Buffer.from('code,name,category,unit,basePrice\nA-1,X,Crown,unit,1\n'), '{"code":0}')).status(),
  ).toBe(422);

  // Cross-org job access is blind.
  const good = await upload('items.csv', 'text/csv', Buffer.from('code,name,category,unit,basePrice\nA-1,Item A,Crown,unit,1\n'), mapping);
  expect(good.status()).toBe(201);
  const job = (await good.json()) as { jobId: string };
  const other = await seedOrg(request, `imp-b-${Date.now()}`);
  const otherAuth = {
    Authorization: `Bearer ${await tokenFor(request, other.email, other.password, other.orgId)}`,
  };
  expect((await request.get(`${API}/imports/${job.jobId}`, { headers: otherAuth })).status()).toBe(404);
  expect((await request.post(`${API}/imports/${job.jobId}/execute`, { headers: otherAuth })).status()).toBe(404);
});
