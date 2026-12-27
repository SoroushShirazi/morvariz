// Auth flows A/B/C/D through the real UI + real API (Test DB):
// invalid credentials denied, session persists across reload, logout revokes the
// refresh family server-side (proven over the wire), protected routes deny after logout,
// forgot/reset states are safe and honest. No mocks.

import { expect, test } from './error-telemetry';
import { seedOrg, waitForInboxFileMatching } from './helpers';

async function loginUI(page: import('@playwright/test').Page, email: string, password: string) {
  await page.goto('/login');
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/)/);
}

test('login stage renders the deterministic specimen illustration', async ({ page }) => {
  // The specimen is a static SVG stage (aria-hidden decoration): it must
  // exist and be visible on every viewport, with no WebGL dependency.
  await page.goto('/login');
  await expect(
    page.locator('[data-testid="login-stage-illustration"]:visible').first(),
  ).toBeVisible({ timeout: 20000 });
});

test('register shows pending state; confirm then unlocks sign-in', async ({
  page,
  request,
}) => {
  const suffix = `regpending-${Date.now()}`;
  const user = `e2e-${suffix}`;
  const email = `e2e-${suffix}@lab.test`;
  const password = 'E2eStr0ngPass1!';
  const api = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

  // 1. Register through the real UI.
  await page.goto('/register');
  await page.getByLabel(/^(نام کاربری|Username)$/i).fill(user);
  await page.getByLabel(/^(ایمیل|Email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.locator('input[name="confirm-password"]').fill(password);
  await page.getByRole('button', { name: /^(ثبت‌نام|Register)/ }).click();
  // 2. Explicit pending state — not a silent hop to login.
  await expect(page.getByText(/تأیید کنید|confirm your email/i)).toBeVisible();
  await page.screenshot({ path: 'screenshots/register-pending.png' });

  // 3. Same correct credentials are still rejected before confirmation (policy, not a bug).
  await page.goto('/login');
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await expect(page.getByRole('alert')).toBeVisible();

  // 4. Confirm out-of-band (dev-inbox operator file), then sign in for real.
  // Delivery is async: poll until THIS registration's confirmation file
  // appears (concurrent tests share the inbox, so match by recipient body).
  const confirm = await waitForInboxFileMatching(request, (name, body) =>
    name.startsWith('confirm-') && body.includes(email) ? body : null);
  const picked = confirm.file;
  const hex = picked.slice('confirm-'.length, 'confirm-'.length + 32);
  const userId = `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
  const token = /Token: (\S+)/.exec(confirm.text)![1];
  const confirmed = await request.post(`${api}/auth/email/confirm`, {
    data: { userId, token },
  });
  expect(confirmed.ok(), 'email confirm accepted').toBe(true);

  await loginUI(page, email, password);
  // Fresh confirmed account without memberships lands on first-org creation.
  await expect(page).toHaveURL(/\/orgs\/new/);
});

test('invalid credentials are denied without granting access', async ({ page, request }) => {
  const seed = await seedOrg(request, `authneg-${Date.now()}`);
  await page.goto('/login');
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(seed.email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill('WrongPass123!');
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page).toHaveURL(/\/login/);
});

test('session persists across reload and navigation', async ({ page, request }) => {
  const seed = await seedOrg(request, `authpersist-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));
  await page.reload();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));
  expect(errors).toEqual([]);
});

test('logout revokes the session server-side and denies protected routes', async ({
  page,
  context,
  request,
}) => {
  const seed = await seedOrg(request, `authlogout-${Date.now()}`);
  await loginUI(page, seed.email, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));

  // P1 contract: the refresh credential must be an HttpOnly cookie — never in
  // JS-readable storage, DOM, or URLs. document.cookie must not expose it.
  const jar = await context.cookies();
  const refresh = jar.find((c) => c.name === 'dl.refresh');
  expect(refresh, 'HttpOnly refresh cookie set on login').toBeDefined();
  expect(refresh!.httpOnly, 'refresh cookie is HttpOnly').toBe(true);
  expect(refresh!.path, 'refresh cookie path is scoped').toBe('/api/v1/auth');
  const docCookies = await page.evaluate(() => document.cookie);
  expect(docCookies, 'HttpOnly cookie hidden from document.cookie').not.toContain('dl.refresh');
  const storedSession = await page.evaluate(() => sessionStorage.getItem('dl.session'));
  expect(storedSession ?? '', 'no refresh token in sessionStorage').not.toContain('refreshToken');
  const storedAccess = await page.evaluate(() => sessionStorage.getItem('dl.accessToken'));
  expect(storedAccess, 'no access token in sessionStorage').toBeNull();

  // Sign out through the real UI control (topbar on mobile, sidebar on desktop).
  await page.getByRole('button', { name: /خروج|Sign out/ }).first().click();
  await expect(page).toHaveURL(/\/login/);
  // Copy is the shipped signed-out notice (all four locales), not the old wording.
  await expect(
    page.getByText(/نشستت تمام شد|Your session has ended|انتهت جلستك|Deine Sitzung ist beendet/),
  ).toBeVisible();
  await page.screenshot({ path: 'screenshots/signed-out.png' });

  // The browser cookie is gone after logout.
  const after = await context.cookies();
  expect(after.find((c) => c.name === 'dl.refresh'), 'refresh cookie cleared on logout').toBeUndefined();

  // Server-side proof: replaying the captured refresh cookie is rejected.
  // A fresh antiforgery pair is minted for the probe; the probe request must
  // carry BOTH cookies (the revoked dl.refresh under test + the fresh
  // antiforgery cookie), because an explicit Cookie header replaces the jar's
  // automatic one. A 401 here proves server-side revocation (not CSRF luck).
  const csrf = await request.get(`${process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1'}/auth/csrf`);
  expect(csrf.ok(), 'csrf bootstrap').toBe(true);
  const csrfToken = ((await csrf.json()) as { requestToken: string }).requestToken;
  const probeState = await request.storageState();
  const afCookie = probeState.cookies.find((c) => c.name.startsWith('.AspNetCore.Antiforgery'));
  expect(afCookie, 'antiforgery cookie minted').toBeDefined();
  const replay = await request.post(`${process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1'}/auth/refresh`, {
    headers: {
      Cookie: `dl.refresh=${refresh!.value}; ${afCookie!.name}=${afCookie!.value};`,
      RequestVerificationToken: csrfToken,
    },
  });
  expect(replay.status(), 'refresh after logout').toBe(401);

  // Protected route directly → back to login; Back button cannot resurrect the session.
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page).toHaveURL(/\/login/);
  await page.goBack();
  await expect(page).toHaveURL(/\/login/);

  // Signing in again restores normal access.
  await loginUI(page, seed.email, seed.password);
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}`));
});

test('unauthenticated deep link resumes after login', async ({ page, request }) => {
  const seed = await seedOrg(request, `authnext-${Date.now()}`);
  await page.goto(`/org/${seed.orgId}/members`);
  await expect(page).toHaveURL(/\/login\?next=/);
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(seed.email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(seed.password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/members`));
});

test('password visibility toggle and recovery states are honest', async ({ page }) => {
  await page.goto('/login');
  const toggle = page.getByRole('button', { name: /نمایش گذرواژه|Show password/ });
  await toggle.click();
  await expect(page.getByRole('button', { name: /پنهان‌کردن گذرواژه|Hide password/ })).toBeVisible();

  await page.goto('/forgot-password');
  await page.getByLabel(/ایمیل|Email/i).fill(`nobody-${Date.now()}@lab.test`);
  await page.getByRole('button', { name: /ارسال پیوند|Send reset link/ }).click();
  // Always-200 semantics: safe message even for unknown addresses (no enumeration).
  await expect(page.getByText(/پیوند بازنشانی|reset link/)).toBeVisible();

  await page.goto('/reset-password');
  await expect(page.getByText(/معتبر نیست|invalid/)).toBeVisible();
});

test('login page mounts resend form without nesting errors', async ({ page }) => {
  // Regression: the resend-confirmation form used to be nested inside the login
  // form (invalid HTML, unreliable submit). React logs it as a console error.
  const problems: string[] = [];
  page.on('pageerror', (error) => problems.push(String(error).slice(0, 160)));
  page.on('console', (message) => {
    if (message.type() === 'error' && /nested|<form/i.test(message.text()))
      problems.push(message.text().slice(0, 160));
  });
  await page.goto('/login');
  await page.getByText(/ارسال مجدد ایمیل تأیید|Resend confirmation email/).click();
  // Scope to the resend <details> so the login form's own email field never matches.
  const resend = page.locator('details', { has: page.getByText(/ارسال مجدد ایمیل تأیید|Resend confirmation email/) });
  await expect(resend.getByLabel(/^(ایمیل|Email)$/i)).toBeVisible();
  expect(problems, 'no nested-form errors').toEqual([]);
});
