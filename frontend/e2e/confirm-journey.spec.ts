// Real signup journey through the actual UI + real API (Test DB): register → pending state →
// development confirmation (local dev-inbox, no email provider) → confirm screen → sign in →
// first organization → authenticated workspace → refresh persistence → logout → denied.
// No mocks: every step hits the running API and persists in SQL Server.

import { expect, test } from './error-telemetry';

test('registration, local confirmation, login, session, logout', async ({ page, request }) => {
  const suffix = `journey-${Date.now()}`;
  const user = `e2e-${suffix}`;
  const email = `e2e-${suffix}@lab.test`;
  const password = 'E2eStr0ngPass1!';
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error).slice(0, 160)));

  // 1-3. Register through the real form.
  await page.goto('/register');
  await page.getByLabel(/^(نام کاربری|Username)$/i).fill(user);
  await page.getByLabel(/^(ایمیل|Email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.locator('input[name="confirm-password"]').fill(password);
  await page.getByRole('button', { name: /^(ثبت‌نام|Register)/ }).click();

  // 4-5. Truthful pending state + local-inbox explanation (no fake "email sent").
  await expect(page.getByText(/تأیید کنید|confirm your email/i)).toBeVisible();
  await expect(page.getByText(/dev-inbox|صندوق محلی توسعه/).first()).toBeVisible();

  // 6. Complete confirmation through the development mechanism.
  await page.getByRole('button', { name: /صندوق محلی توسعه|local dev inbox/ }).click();
  await expect(page).toHaveURL(/\/confirm-email/);
  await expect(page.getByText(/تأیید شد|confirmed/i).first()).toBeVisible();

  // 7-9. Sign in with the real credentials.
  await page.getByRole('button', { name: /بازگشت به ورود|Back to sign in/ }).click();
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/)/);

  // 10. First organization (memberless token → create → re-login for an org-scoped session).
  await page.waitForURL(/\/orgs\/new/);
  const orgName = `Journey Lab ${Date.now()}`;
  await page.getByLabel(/نام حقوقی|Legal name/i).fill(orgName);
  await page.getByRole('button', { name: /ایجاد|Create/ }).click();
  await expect(page).toHaveURL(/\/login/);

  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await page.waitForURL(/\/org\/[0-9a-f-]+$/);
  const orgId = /\/org\/([0-9a-f-]+)/.exec(page.url())![1];

  // 11. Authenticated application is usable.
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  // 12. Refresh keeps the session.
  await page.reload();
  await expect(page).toHaveURL(new RegExp(`/org/${orgId}`));
  await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

  // 13-14. Logout → protected route denied.
  await page.getByRole('button', { name: /خروج|Sign out/ }).first().click();
  await expect(page).toHaveURL(/\/login/);
  await page.goto(`/org/${orgId}/members`);
  await expect(page).toHaveURL(/\/login/);

  // 15. Signing in again still works.
  await page.getByLabel(/^(نام کاربری یا ایمیل|Username or email)$/i).fill(email);
  await page.getByLabel(/^(گذرواژه|Password)$/i).fill(password);
  await page.getByRole('button', { name: /ورود|Sign in/ }).click();
  await expect(page).toHaveURL(new RegExp(`/org/${orgId}`));

  expect(errors, 'console pageerrors').toEqual([]);
});
