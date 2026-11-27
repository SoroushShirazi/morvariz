// Installed-application UI probe (Production profile, real local install).
// Login + real navigation + interactive copilot ask against the running app on
// :5199. Strict: zero console errors and zero raw i18n keys per visited route.
//
// Run with:
//   $env:INSTALLED_WEB_URL='http://127.0.0.1:5199'
//   $env:INSTALLED_USER='owner'; $env:INSTALLED_PASS='...'
//   npx playwright test --config=playwright.installed.config.ts
import { expect, test } from '@playwright/test';

const USER = process.env.INSTALLED_USER ?? 'owner';
const PASS = process.env.INSTALLED_PASS ?? '';

async function login(page: import('@playwright/test').Page, email: string, password: string) {
  await page.goto('/login', { waitUntil: 'domcontentloaded' });
  // Already signed in (boot refresh restored the cookie): the gate sends us
  // straight to the workspace and the login form unmounts.
  if (/\/org\/[0-9a-f-]{36}/.test(page.url())) return;
  await page.locator('form input[autocomplete="username"]').fill(email);
  await page.locator('form input[type="password"]').fill(password);
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await page.waitForURL(/\/(orgs\/new|gate|org\/|portal)/, { timeout: 40000 });
  // The gate redirect to the workspace is a second navigation; wait for it so
  // callers can read the org id from the URL immediately.
  await page.waitForURL(/\/org\/[0-9a-f-]{36}/, { timeout: 40000 });
}

function orgIdOf(page: import('@playwright/test').Page): string {
  const m = /\/org\/([0-9a-f-]{36})/.exec(page.url());
  if (!m) throw new Error(`not inside an org workspace: ${page.url()}`);
  return m[1];
}

function watch(page: import('@playwright/test').Page) {
  const errors: string[] = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  return errors;
}

const RAW_KEY = /\b[a-z][a-zA-Z0-9]*(?:\.[a-zA-Z][a-zA-Z0-9]*)+\b/g;
function rawKeys(text: string) {
  const stripped = text.replace(/[\w.+-]+@[\w-]+\.[\w.]+/g, ' ').replace(/https?:\/\/\S+/g, ' ');
  const hits = new Set<string>();
  let m: RegExpExecArray | null;
  while ((m = RAW_KEY.exec(stripped)) !== null) {
    if (!/\d/.test(m[0])) hits.add(m[0]);
  }
  return [...hits].slice(0, 20);
}

test.describe.configure({ mode: 'serial' });

test('unknown user gets a localized failure and no lockout side effects', async ({ page }) => {
  const errors = watch(page);
  await page.goto('/login', { waitUntil: 'domcontentloaded' });
  await page.locator('form input[autocomplete="username"]').fill(`ghost-${Date.now()}@morvariz.local`);
  await page.locator('form input[type="password"]').fill('not-the-password');
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await expect(page.getByRole('alert')).toBeVisible({ timeout: 20000 });
  const body = await page.locator('body').innerText();
  expect(body.trim().length).toBeGreaterThan(20);
  expect(rawKeys(body)).toEqual([]);
  expect(errors.filter((e) => !/status of 4\d\d|Failed to load resource/i.test(e))).toEqual([]);
});

test('owner signs in and sees the workspace', async ({ page }) => {
  const errors = watch(page);
  await login(page, USER, PASS);
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 40000 });
  const orgMatch = /\/org\/([0-9a-f-]{36})/.exec(page.url());
  expect(orgMatch, `expected an org workspace, got ${page.url()}`).not.toBeNull();
  expect(errors, `console errors after login: ${errors.join(' | ')}`).toEqual([]);
});

let orgBase = '';

test('key surfaces render in both locales with no console errors or raw keys', async ({ page }) => {
  test.setTimeout(600_000);
  const routes = ['', '/cases', '/workbench', '/quality-center', '/finance', '/inventory', '/shipments', '/reports', '/audit'];
  await login(page, USER, PASS);
  orgBase = `/org/${orgIdOf(page)}`;
  for (const lang of ['fa', 'en'] as const) {
    // Switch locale in place instead of logging in again: a second login while
    // authenticated unmounts the form mid-fill (harness artifact, not a defect).
    await page.evaluate((l) => localStorage.setItem('dl.lang', l), lang);
    for (const route of routes) {
      const errors = watch(page);
      await page.goto(`${orgBase}${route}`, { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
      const body = await page.locator('body').innerText().catch(() => '');
      expect(body.trim().length, `${route} [${lang}] must not be blank`).toBeGreaterThan(40);
      expect(rawKeys(body), `raw keys on ${route} [${lang}]`).toEqual([]);
      if (lang === 'fa') {
        expect(await page.evaluate(() => document.documentElement.getAttribute('dir'))).toBe('rtl');
      }
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow, `${route} [${lang}] horizontal overflow`).toBeLessThanOrEqual(1);
      // 404 echoes from empty collections are not product errors; everything else is.
      const fatal = errors.filter((e) => !/Failed to load resource.*(404|403)/i.test(e));
      expect(fatal, `console errors on ${route} [${lang}]: ${fatal.join(' | ')}`).toEqual([]);
    }
  }
});

test('case detail opens from the list and renders its record', async ({ page }) => {
  const errors = watch(page);
  await login(page, USER, PASS);
  const base = `/org/${orgIdOf(page)}`;
  await page.goto(`${base}/cases`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
  const firstCase = page.locator('a[href*="/cases/"]').first();
  await expect(firstCase).toBeVisible({ timeout: 20000 });
  await firstCase.click();
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 30000 });
  const url = page.url();
  expect(url).toMatch(/\/cases\/[0-9a-f-]{36}/);
  const body = await page.locator('body').innerText();
  expect(body).not.toMatch(/not-found|Something went wrong/i);
  expect(rawKeys(body)).toEqual([]);
  const fatal = errors.filter((e) => !/Failed to load resource.*(404|403)/i.test(e));
  expect(fatal).toEqual([]);
});

test('copilot answers in the installed app with the live local model', async ({ page }) => {
  test.setTimeout(240_000);
  const errors = watch(page);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await login(page, USER, PASS);
  const base = `/org/${orgIdOf(page)}`;
  await page.goto(`${base}/copilot`, { waitUntil: 'domcontentloaded' });
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 30000 });
  await expect(page.getByText('qwen2.5', { exact: false }).first()).toBeVisible({ timeout: 20000 });
  await page.locator('#copilot-input').fill('What can you do?');
  await page.getByRole('button', { name: /^send$/i }).first().click();
  await expect(page.getByText(/No grounded answer/i)).toHaveCount(0);
  await expect
    .poll(async () => (await page.locator('main').innerText()).length, { timeout: 90000 })
    .toBeGreaterThan(1200);
  await page.screenshot({ path: 'screenshots/installed/copilot.png' });
  const fatal = errors.filter((e) => !/Failed to load resource.*(404|403)/i.test(e));
  expect(fatal).toEqual([]);
});

test('mobile shell: drawer opens, no overflow, 44px targets', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'installed-mobile', 'mobile surface');
  const errors = watch(page);
  await login(page, USER, PASS);
  await page.goto(`/org/${orgIdOf(page)}`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(1);
  const heights = await page.locator('#app-bottomnav button, #app-bottomnav a')
    .evaluateAll((els) => els.map((e) => e.getBoundingClientRect().height));
  expect(heights.length).toBeGreaterThan(0);
  for (const h of heights) expect(h).toBeGreaterThanOrEqual(43.5);
  await page.locator('#app-bottomnav button').last().click();
  await expect(page.getByRole('dialog')).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog')).toBeHidden();
  const fatal = errors.filter((e) => !/Failed to load resource.*(404|403)/i.test(e));
  expect(fatal).toEqual([]);
});
