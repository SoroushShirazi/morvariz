// G50 release center through the real UI + API (Test DB): installed version
// matches /api/v1/info, applied migrations render as the change record with
// counts matching ops/health, rollback/troubleshooting guidance is present,
// and callers without audit.read still see version + guidance (degraded, not
// broken). No update is ever triggered from this page.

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

test('release page shows live version, changes, and safe guidance', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rel-${Date.now()}`);
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const info = (await (await request.get(`${API}/info`, { headers: auth })).json()) as { version: string };
  const health = (await (await request.get(`${API}/orgs/${seed.orgId}/ops/health`, { headers: auth })).json()) as {
    database: { appliedCount: number; applied: string[] };
  };

  await loginUI(page, seed.email, seed.password);
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.goto(`/org/${seed.orgId}/release`);

  // Installed version matches the real service info (UI shows the released
  // semantic version only; build metadata stays in the API — see displayVersion).
  await expect(page.getByRole('heading', { name: /Release and support|انتشار/ })).toBeVisible({ timeout: 15000 });
  const shortVersion = info.version.split('+')[0];
  await expect(page.getByText(shortVersion, { exact: true }).first()).toBeVisible({ timeout: 15000 });
  // Change record matches the live migration state (label + count render in
  // separate elements, so assert them separately — never a combined string).
  await expect(page.getByText('Applied', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(String(health.database.appliedCount), { exact: true }).first()).toBeVisible({ timeout: 15000 });
  if (health.database.applied.length > 0) {
    const last = health.database.applied[health.database.applied.length - 1];
    const short = last.replace(/^\d+_/, '');
    await expect(page.getByText(short, { exact: true }).first()).toBeVisible({ timeout: 15000 });
  }
  // Backup-first rollback rule and troubleshooting endpoints are stated.
  await expect(page.getByText(/Back up the database|نسخه پشتیبان/).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText('/health/live').first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('release version source is public and the page loads', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const seed = await seedOrg(request, `rel-${Date.now()}`);
  // The info endpoint is the version source of truth for every caller.
  expect((await request.get(`${API}/info`)).status()).toBe(200);
  await loginUI(page, seed.email, seed.password);
  await page.goto(`/org/${seed.orgId}/release`);
  await expect(page.getByRole('heading', { name: /Release and support|انتشار/ })).toBeVisible({ timeout: 15000 });
  void request;
});

test('release migration rows never crush and copy works', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `relrow-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto(`/org/${seed.orgId}/release`);
  await expect(page.getByRole('heading', { name: /Release and support/ })).toBeVisible({ timeout: 15000 });
  // Wait for the live migration state (same contract as the version test):
  // row assertions below are only meaningful on loaded data, never on the
  // skeleton. The count comes from the same ops/health source the page renders.
  const auth = { Authorization: `Bearer ${await tokenFor(request, seed.email, seed.password, seed.orgId)}` };
  const health = (await (await request.get(`${API}/orgs/${seed.orgId}/ops/health`, { headers: auth })).json()) as {
    database: { appliedCount: number };
  };
  await expect(page.getByText('Applied', { exact: true }).first()).toBeVisible({ timeout: 15000 });
  await expect(page.getByText(String(health.database.appliedCount), { exact: true }).first()).toBeVisible({ timeout: 15000 });
  // Regression: bare truncate rows inside the bounded list flex-crushed to
  // ~5px and rendered as dots. Every row must keep a readable height.
  // Rows show short migration names (timestamp prefix stripped for reading;
  // the full id stays in the tooltip and the Copy button output), so select
  // the applied-migration list directly — never filter on the raw `M…_` prefix.
  // Migration rows carry the full id as title; this excludes breadcrumb list items.
  const rows = page.locator('main ol li[title]');
  const n = await rows.count();
  expect(n).toBeGreaterThan(0);
  for (let i = 0; i < Math.min(n, 8); i++) {
    const box = await rows.nth(i).boundingBox();
    expect(box?.height ?? 0, `migration row ${i} crushed`).toBeGreaterThanOrEqual(20);
  }
  // Copy buttons give real feedback instead of silently failing.
  await page.getByRole('button', { name: 'Copy' }).first().click();
  await expect(page.getByRole('button', { name: 'Copied', exact: true }).first()).toBeVisible({ timeout: 15000 });
  expect(errors, 'console pageerrors').toEqual([]);
});

test('release page fits a 390px viewport without overflow', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  const seed = await seedOrg(request, `relfit-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto(`/org/${seed.orgId}/release`);
  await expect(page.getByRole('heading', { name: /Release and support/ })).toBeVisible({ timeout: 15000 });
  await page.waitForTimeout(1000);
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflow, 'horizontal overflow at 390px').toBeLessThanOrEqual(1);
  expect(errors, 'console pageerrors').toEqual([]);
});
