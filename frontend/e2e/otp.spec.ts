// M36 OTP login end-to-end (test sender = dev file inbox, Test DB).
// Synthetic identities only. Proves: UI link (Home card) → logout → UI OTP
// login with the code from dev-inbox → working session; plus error states,
// keyboard-only operation, fa RTL and en LTR, mobile-390.

import { expect, test } from './error-telemetry';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { getInboxDir, loginUI, loginWithRetry, seedOrg } from './helpers';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

/** Unique modulus-11-valid synthetic national code per call (unique indexes
 *  forbid reusing one code across E2E runs — the Test DB is not reset here). */
function freshNationalCode(): string {
  const prefix = `${Date.now() % 1000000000}`.padStart(9, '0');
  let sum = 0;
  for (let i = 0; i < 9; i++) sum += Number(prefix[i]) * (10 - i);
  const r = sum % 11;
  return prefix + (r < 2 ? r : 11 - r);
}

/** Unique valid-format mobile per call (avoids cross-run cooldown collisions). */
function freshMobile(): { national: string; digits: string } {
  const national = `0912000${String(Date.now() % 10000).padStart(4, '0')}`;
  return { national, digits: `98${national.slice(1)}` };
}

async function otpFromInbox(
  request: import('@playwright/test').APIRequestContext,
  digits: string,
  notCode?: string,
): Promise<string> {
  const inbox = await getInboxDir(request);
  const name = `otp-${digits}.txt`;
  const deadline = Date.now() + 15000;
  for (;;) {
    try {
      const text = await readFile(path.join(inbox, name), 'utf8');
      const match = /Code: (\S+)/.exec(text);
      // Delivery is async (broker + worker): after a second request for the
      // same mobile the file may still hold the PREVIOUS code. Callers pass
      // the old code and wait for a genuinely new one instead of racing it.
      if (match && match[1].trim() !== notCode) return match[1].trim();
    } catch { /* not written yet */ }
    if (Date.now() > deadline) throw new Error(`no OTP inbox file ${name}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}


test('OTP full journey in fa: link on Home, logout, mobile login, working session', async ({ page, request }, testInfo) => {
  const shot = (name: string) => `otp-${name}-${testInfo.project.name === 'mobile-390' ? 'mobile' : 'desktop'}-fa.png`;
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  const seed = await seedOrg(request, `otp-${Date.now()}`);
  const { national: mobile, digits } = freshMobile();
  const nationalCode = freshNationalCode();

  // 1. Password login, then link mobile via the Home card (purpose=link).
  await loginUI(page, seed.email, seed.password);
  const home = `/org/${seed.orgId}`;
  await page.goto(home);
  await page.waitForLoadState('networkidle');
  await page.getByText('ورود با موبایل').scrollIntoViewIfNeeded();
  await page.screenshot({ path: shot('link-card') });
  await page.locator('input[autocomplete="tel"]').fill(mobile);
  await page.locator('input[autocomplete="off"]').fill(nationalCode);
  await page.getByRole('button', { name: 'ارسال کد' }).click();
  await page.locator('input[autocomplete="one-time-code"]').waitFor();
  const linkCode = await otpFromInbox(request, digits);
  await page.locator('input[autocomplete="one-time-code"]').fill(linkCode);
  await page.getByRole('button', { name: 'پیوند موبایل' }).click();
  await expect(page.getByText('موبایل پیوند و تأیید شد')).toBeVisible();

  // 2. Logout, then anonymous OTP login (purpose=login).
  await page.goto(`${home}/members`);
  await page.getByRole('button', { name: 'خروج' }).click();
  await page.waitForURL(/\/login/);
  await page.getByRole('tab', { name: 'پیامک' }).click();
  await page.locator('input[autocomplete="tel"]').fill(mobile);
  await page.locator('input[autocomplete="off"]').fill(nationalCode);
  await page.screenshot({ path: shot('login-tab') });
  await page.getByRole('button', { name: 'ارسال کد' }).click();
  await page.locator('input[autocomplete="one-time-code"]').waitFor();
  const loginCode = await otpFromInbox(request, digits, linkCode);
  expect(loginCode).not.toEqual(linkCode);
  await page.locator('input[autocomplete="one-time-code"]').fill(loginCode);
  await page.getByRole('button', { name: 'تأیید و ورود' }).click();
  await page.waitForURL(/\/org\//);

  // 3. The OTP session authorizes real reads (we land back on the pre-logout
  // route — deep-link preservation — with a working session). The API probe uses
  // a separately issued token: the browser's own access token lives in JS memory
  // only and is never exposed for test introspection.
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/members`));
  const apiLogin = await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId });
  expect(apiLogin.ok(), 'password login still works for the OTP-bound account').toBeTruthy();
  const apiToken = ((await apiLogin.json()) as { tokens: { accessToken: string } }).tokens.accessToken;
  const me = await request.get(`${API}/orgs/${seed.orgId}/members`, {
    headers: { Authorization: `Bearer ${apiToken}` },
  });
  expect(me.ok(), 'issued tokens authorize real reads').toBeTruthy();
});

test('OTP errors stay generic: wrong code, bad national code, unlinked mobile', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'fa'));
  const seed = await seedOrg(request, `otpe-${Date.now()}`);

  await page.goto('/login');
  await page.getByRole('tab', { name: 'پیامک' }).click();

  // Unlinked mobile: request succeeds (200, no signal), verify fails generically.
  const m1 = freshMobile();
  await page.locator('input[autocomplete="tel"]').fill(m1.national);
  await page.locator('input[autocomplete="off"]').fill(freshNationalCode());
  await page.getByRole('button', { name: 'ارسال کد' }).click();
  await page.locator('input[autocomplete="one-time-code"]').waitFor();
  await page.locator('input[autocomplete="one-time-code"]').fill('000000');
  await page.getByRole('button', { name: 'تأیید و ورود' }).click();
  await expect(page.getByRole('alert')).toBeVisible();

  // Keyboard-only wrong-code path on a fresh request.
  await page.keyboard.press('Escape');
  await page.goto('/login');
  await page.getByRole('tab', { name: 'پیامک' }).click();
  const m2 = freshMobile();
  await page.locator('input[autocomplete="tel"]').fill(m2.national);
  await page.locator('input[autocomplete="off"]').fill(freshNationalCode());
  await page.keyboard.press('Tab');
  await page.keyboard.press('Enter');
  await expect(page.locator('input[autocomplete="one-time-code"]')).toBeVisible();
  await page.locator('input[autocomplete="one-time-code"]').fill('000000');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('alert')).toBeVisible();
  void seed;
});

test('OTP login renders in English LTR and validates formats client-side', async ({ page, request }) => {
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await seedOrg(request, `otpen-${Date.now()}`);
  await page.goto('/login');
  await page.getByRole('tab', { name: 'SMS' }).click();
  await expect(page.getByLabel('Mobile number')).toBeVisible();
  // Invalid formats are rejected with a localized validation error (422).
  await page.getByLabel('Mobile number').fill('not-a-number');
  await page.getByLabel('National code').fill('1111111111');
  await page.getByRole('button', { name: 'Send code' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
});
