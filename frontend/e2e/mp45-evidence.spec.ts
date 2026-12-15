// Feature 45 evidence: real SaaS subscription workflows against the running
// app (Test DB only). Prices are seeded through the platform API; the checkout,
// sandbox settlement, plan-change request/approval and screenshots are driven
// through the UI. No real payment network is contacted.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-45-saas-subscription-entitlements/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

async function shot(page: import('@playwright/test').Page, file: string) {
  await page.mouse.move(2, 2);
  await page.waitForTimeout(350);
  await page.screenshot({ path: `${EVIDENCE}/${file}`, fullPage: false });
}

async function authFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return { Authorization: `Bearer ${body.tokens.accessToken}` };
}

test.skip(({ viewport }) => (viewport?.width ?? 0) < 640, 'Captured on desktop.');
test.setTimeout(240_000);

test('mp45 evidence: provision, checkout, plan approval, quotas, RTL and responsive', async ({ page, request }) => {
  mkdirSync(EVIDENCE, { recursive: true });
  const seed = await seedOrg(request, `mp45-${Date.now()}`);
  const auth = await authFor(request, seed.email, seed.password, seed.orgId);
  const orgUrl = `/org/${seed.orgId}`;

  // Seed the commercial price book through the platform API (operators are
  // configured by the test-only lab.test domain). Idempotent across reruns:
  // a matching effective row is reused; a stale amount is superseded by a
  // new effective row (the publisher closes the previous window).
  const pricesResponse = await request.get(`${API}/platform/saas/prices`, { headers: auth });
  const pricesBody = (await pricesResponse.json()) as unknown;
  if (!Array.isArray(pricesBody)) {
    throw new Error(`GET /platform/saas/prices → ${pricesResponse.status()}: ${JSON.stringify(pricesBody).slice(0, 300)}`);
  }
  const existingPrices = pricesBody as
    Array<{ planCode: string; interval: string; currency: string; amount: number; effectiveToUtc?: string | null }>;
  for (const [plan, amount, members, branches] of [
    ['starter', 120, 3, 1],
    ['growth', 240, 20, 5],
  ] as const) {
    const current = existingPrices.find((p) => p.planCode === plan && p.interval === 'Monthly'
      && p.currency === 'USD' && !p.effectiveToUtc);
    if (current && current.amount === amount) continue;
    const published = await request.post(`${API}/platform/saas/prices`, {
      headers: auth,
      data: {
        planCode: plan, interval: 'Monthly', currency: 'USD', amount,
        trialDays: 0, graceDays: 3, memberLimit: members, branchLimit: branches,
        storageLimitBytes: null, effectiveFromUtc: null,
      },
    });
    expect(published.status()).toBe(201);
  }

  // Empty tenant state, then idempotent provisioning through the UI.
  await page.addInitScript(() => { if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'en'); });
  await loginUI(page, seed.email, seed.password);
  await page.goto(`${orgUrl}/subscription`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByRole('button', { name: 'Provision tenant' })).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-empty-en.png');
  await page.getByRole('button', { name: 'Provision tenant' }).click();
  await expect(page.getByText('Draft').first()).toBeVisible({ timeout: 20_000 });

  // Checkout: creates a pending intent; only the signed sandbox event activates.
  await page.getByRole('tab', { name: 'Billing', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Start checkout' })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Start checkout' }).click();
  await expect(page.getByRole('button', { name: 'Simulate successful payment' })).toBeVisible({ timeout: 20_000 });
  await page.getByRole('button', { name: 'Simulate successful payment' }).click();
  await expect(page.getByText('Active').first()).toBeVisible({ timeout: 30_000 });
  await expect(page.getByText('$120.00').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-billing-en.png');

  await page.getByRole('tab', { name: 'Subscription', exact: true }).click();
  await expect(page.getByText('starter').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-subscription-active-en.png');

  // Plan change: organization requests, platform operator approves.
  await page.getByRole('tab', { name: 'Plans', exact: true }).click();
  await expect(page.getByText('Growth', { exact: true })).toBeVisible({ timeout: 20_000 });
  const growth = page.locator('li').filter({ hasText: 'Growth' }).first();
  await growth.getByRole('button', { name: 'Request plan change' }).click();
  await growth.getByLabel('Effective').selectOption('Immediate');
  await growth.getByLabel('Reason (required)').fill('Need branch analytics for the new site');
  await growth.getByRole('button', { name: 'Request plan change' }).click();
  await expect(page.getByText('Plan-change request submitted; it awaits platform approval.')).toBeVisible({ timeout: 20_000 });

  await page.getByRole('tab', { name: 'Platform admin', exact: true }).click();
  await expect(page.getByText('Organizations').first()).toBeVisible({ timeout: 20_000 });
  const requestRow = page.locator('li').filter({ hasText: seed.orgId.slice(0, 8) });
  const approveOrg = requestRow.getByRole('button', { name: 'Approve', exact: true });
  await expect(approveOrg).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-platform-en.png');
  await approveOrg.click();
  await expect(requestRow).toHaveCount(0, { timeout: 20_000 });

  await page.getByRole('tab', { name: 'Subscription', exact: true }).click();
  await page.reload();
  await expect(page.getByText('growth').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('$240.00').first()).toBeVisible({ timeout: 20_000 });

  // Usage shows real limits from the commercial snapshot.
  await page.getByRole('tab', { name: 'Usage', exact: true }).click();
  await expect(page.getByText('Limit', { exact: false }).first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-usage-en.png');

  // The quota snapshot carries the approved growth limits (read back via API).
  const quota = (await (await request.get(`${API}/orgs/${seed.orgId}/saas/quota`, { headers: auth })).json()) as {
    subscriptionStatus: string; meters: Array<{ meterKey: string; limit?: number | null }>;
  };
  expect(quota.subscriptionStatus).toBe('Active');
  expect(quota.meters.find((m) => m.meterKey === 'members.active')?.limit).toBe(20);
  expect(quota.meters.find((m) => m.meterKey === 'branches.total')?.limit).toBe(5);

  // Persian RTL.
  await page.evaluate(() => localStorage.setItem('dl.lang', 'fa'));
  await page.goto(`${orgUrl}/subscription?tab=billing`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await expect(page.getByText('تاریخچه پرداخت').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-fa.png');

  // Wide desktop.
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.evaluate(() => localStorage.setItem('dl.lang', 'en'));
  await page.goto(`${orgUrl}/subscription?tab=plans`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-wide-en.png');

  // Tablet and mobile.
  await page.setViewportSize({ width: 768, height: 1024 });
  await page.goto(`${orgUrl}/subscription`);
  await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
  await shot(page, 'saas-tablet-en.png');

  await page.setViewportSize({ width: 390, height: 844 });
  await page.waitForTimeout(400);
  await shot(page, 'saas-mobile-en.png');
});
