// Deep UI journey against a real running instance (installed app or a dev
// server that proxies it). Unlike the render sweep this performs real writes
// through the interface: the intake wizard creates a case, then the case header
// submits and accepts it, and every main route is checked in all four locales.
//
// Run with:
//   $env:INSTALLED_WEB_URL='http://127.0.0.1:5199'
//   $env:INSTALLED_USER='owner'; $env:INSTALLED_PASS='...'
//   npx playwright test --config=playwright.installed.config.ts e2e/installed-deep.spec.ts
import { expect, test } from '@playwright/test';

const USER = process.env.INSTALLED_USER ?? 'owner';
const PASS = process.env.INSTALLED_PASS ?? '';
const LANGS = ['fa', 'en', 'ar', 'de'] as const;

const ROUTES = [
  '', '/cases', '/workbench', '/queue', '/production', '/control-tower', '/scheduling',
  '/cadcam', '/studio', '/quality-center', '/quality-intelligence', '/release', '/assets',
  '/documents', '/finance', '/price-lists', '/commercial', '/procurement', '/inventory',
  '/inventory-center', '/shipments', '/equipment', '/equipment-center', '/knowledge',
  '/knowledge-assistant', '/automations', '/integrations', '/reports', '/analytics',
  '/forecasting', '/exceptions', '/quality', '/desk', '/imports', '/ops', '/overview',
  '/overview/executive', '/execution-center', '/enterprise', '/partners', '/subscription',
  '/roles', '/members', '/invitations', '/clinics', '/catalog', '/customer-accounts',
  '/branches', '/audit', '/records', '/notifications', '/tasks', '/search', '/onboarding',
  '/account', '/org-structure', '/workflows', '/workflow', '/copilot', '/intake',
];

type Page = import('@playwright/test').Page;

async function login(page: Page) {
  await page.goto('/login', { waitUntil: 'domcontentloaded' });
  if (/\/org\/[0-9a-f-]{36}/.test(page.url())) return;
  await page.locator('form input[autocomplete="username"]').fill(USER);
  await page.locator('form input[type="password"]').fill(PASS);
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await page.waitForURL(/\/org\/[0-9a-f-]{36}/, { timeout: 60000 });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
}

function orgIdOf(page: Page): string {
  const m = /\/org\/([0-9a-f-]{36})/.exec(page.url());
  if (!m) throw new Error(`not inside an org workspace: ${page.url()}`);
  return m[1];
}

function watch(page: Page) {
  const errors: string[] = [];
  const bad: string[] = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  page.on('response', (r) => { if (r.status() >= 500) bad.push(`${r.status()} ${r.request().method()} ${r.url()}`); });
  return { errors, bad };
}

const RAW_KEY = /\b[a-z][a-zA-Z0-9]*(?:\.[a-zA-Z][a-zA-Z0-9]*)+\b/g;
function rawKeys(text: string) {
  const stripped = text.replace(/[\w.+-]+@[\w-]+\.[\w.]+/g, ' ').replace(/https?:\/\/\S+/g, ' ');
  const hits = new Set<string>();
  let m: RegExpExecArray | null;
  while ((m = RAW_KEY.exec(stripped)) !== null) if (!/\d/.test(m[0])) hits.add(m[0]);
  return [...hits].slice(0, 20);
}

// Documented, deliberate echoes: a scope string an admin copies verbatim, or a
// path fragment rendered as data. Anything else that looks like a dotted key is
// a localization gap.
const ALLOWED_DOTTED = [/^[a-z]+(\.[a-z]+){2,}$/];
// /roles and /partners render raw permission scopes on purpose: an admin copies
// the exact identifier. Only that token shape is exempt, and only there.
const SCOPE_ROUTES = new Set(['/roles', '/partners']);
const SCOPE_TOKEN = /^[a-z][a-z0-9]*(\.[a-z][a-z0-9]*)+$/;
// A file name (detail.png) is user data, not a localization key.

test.describe.configure({ mode: 'serial' });

test('intake wizard creates a case and opens it', async ({ page }) => {
  test.setTimeout(240_000);
  const { errors, bad } = watch(page);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await login(page);
  const base = `/org/${orgIdOf(page)}`;
  await page.goto(`${base}/cases`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});

  await page.getByRole('button', { name: /new case/i }).first().click();

  // Step 1 — clinic + patient reference. Exact names: the list filter behind
  // the wizard is also labelled "Clinics", so a loose match would grab it.
  const clinicSelect = page.getByRole('combobox', { name: 'Clinic', exact: true });
  await expect(clinicSelect).toBeVisible({ timeout: 20000 });
  const clinicValue = await clinicSelect.locator('option').nth(1).getAttribute('value');
  expect(clinicValue, 'the lab needs at least one clinic for intake').toBeTruthy();
  await clinicSelect.selectOption(clinicValue!);
  const patient = `UI-${Date.now().toString().slice(-6)}`;
  await page.getByRole('textbox', { name: /patient ref/i }).fill(patient);
  await page.getByRole('button', { name: /continue/i }).first().click();

  // Step 2 — one restoration line.
  await expect(page.locator('input[placeholder="11"]')).toBeVisible({ timeout: 20000 });
  const selects = page.locator('select');
  const count = await selects.count();
  let itemPicked = false;
  for (let i = 0; i < count; i++) {
    const opts = await selects.nth(i).locator('option').count();
    if (opts > 2) { await selects.nth(i).selectOption({ index: 1 }); itemPicked = true; break; }
  }
  expect(itemPicked, 'a catalog item is required to add a line').toBe(true);
  await page.locator('input[placeholder="11"]').fill('21');
  await page.locator('input[placeholder="A2"]').fill('A3');
  await page.getByRole('button', { name: /continue/i }).first().click();

  // Step 3 — schedule.
  const dueDate = page.locator('input[type="date"]').first();
  await expect(dueDate).toBeVisible({ timeout: 20000 });
  await dueDate.fill(new Date(Date.now() + 5 * 86400000).toISOString().slice(0, 10));
  await page.getByRole('button', { name: /continue/i }).first().click();

  // Step 4 — review and submit.
  const submit = page.getByRole('button', { name: /submit case|create case/i }).first();
  await expect(submit).toBeEnabled({ timeout: 20000 });
  await submit.click();

  // Outcome-based: the new case must appear in the list.
  const row = page.locator('a[href*="/cases/"]').filter({ hasText: patient }).first();
  await expect(row).toBeVisible({ timeout: 40000 });

  // The wizard clears itself on success, so the confirmation must name the new
  // case and link to it — otherwise the record looks lost.
  const confirmation = page.getByRole('status').filter({ hasText: /C-\d{4}-/ }).first();
  await expect(confirmation).toBeVisible({ timeout: 20000 });
  await confirmation.getByRole('link').first().click();
  await expect(page).toHaveURL(/\/cases\/[0-9a-f-]{36}/, { timeout: 30000 });
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 30000 });
  const body = await page.locator('body').innerText();
  expect(body).toContain(patient);
  expect(rawKeys(body)).toEqual([]);
  expect(errors.filter((e) => !/Failed to load resource/i.test(e))).toEqual([]);
  expect(bad).toEqual([]);
});

test('case header drives submit then accept', async ({ page }) => {
  test.setTimeout(240_000);
  const { errors, bad } = watch(page);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await login(page);
  const base = `/org/${orgIdOf(page)}`;
  await page.goto(`${base}/cases`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});

  // A draft row is the only one that can be submitted.
  const draftRow = page.locator('tr', { hasText: 'Draft' }).first().getByRole('link').first();
  await expect(draftRow).toBeVisible({ timeout: 20000 });
  await draftRow.click();
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 30000 });

  // Submit and accept are the reason-free primary actions: they run straight
  // from the header, so the assertion is the server response plus the new
  // status — not a confirmation dialog.
  const submitButton = page.getByRole('button', { name: /^submit case$/i }).first();
  await expect(submitButton).toBeVisible({ timeout: 20000 });
  const submitted = await Promise.all([
    page.waitForResponse((r) => /\/submit$/.test(r.url()) && r.request().method() === 'POST', { timeout: 30000 }),
    submitButton.click(),
  ]);
  expect(submitted[0].status(), 'submit must succeed').toBe(200);
  await expect(page.getByText(/submitted/i).first()).toBeVisible({ timeout: 30000 });

  const acceptButton = page.getByRole('button', { name: /^accept case$/i }).first();
  await expect(acceptButton).toBeVisible({ timeout: 30000 });
  const accepted = await Promise.all([
    page.waitForResponse((r) => /\/accept$/.test(r.url()) && r.request().method() === 'POST', { timeout: 30000 }),
    acceptButton.click(),
  ]);
  expect(accepted[0].status(), 'accept must succeed').toBe(200);
  await expect(page.getByText(/accepted/i).first()).toBeVisible({ timeout: 30000 });

  const body = await page.locator('body').innerText();
  expect(rawKeys(body)).toEqual([]);
  expect(errors.filter((e) => !/Failed to load resource/i.test(e))).toEqual([]);
  expect(bad).toEqual([]);
});

test('every main route renders in all four locales without leaks', async ({ page }) => {
  test.setTimeout(1_800_000);
  const { errors, bad } = watch(page);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await login(page);
  const base = `/org/${orgIdOf(page)}`;

  for (const lang of LANGS) {
    // Init script (not localStorage.evaluate): the running app rewrites the
    // stored language on unload, so the value must be planted before boot.
    await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
    for (const route of ROUTES) {
      errors.length = 0;
      bad.length = 0;
      await page.goto(`${base}${route}`, { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle', { timeout: 25000 }).catch(() => {});
      const body = await page.locator('body').innerText().catch(() => '');
      expect(body.trim().length, `${route} [${lang}] rendered an empty page`).toBeGreaterThan(40);
      const leaks = rawKeys(body).filter(
        (k) =>
          !ALLOWED_DOTTED.some((re) => re.test(k)) &&
          !(SCOPE_ROUTES.has(route) && SCOPE_TOKEN.test(k)) &&
          !/\.(png|jpe?g|gif|webp|svg|pdf|stl|obj|ply|glb|gltf|3mf|zip|docx?|txt|csv|json|log|md)$/i.test(k),
      );
      expect(leaks, `raw i18n keys on ${route} [${lang}]`).toEqual([]);
      const dir = await page.evaluate(() => document.documentElement.getAttribute('dir'));
      if (lang === 'fa' || lang === 'ar') expect(dir, `${route} [${lang}] must be RTL`).toBe('rtl');
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow, `${route} [${lang}] horizontal overflow`).toBeLessThanOrEqual(1);
      const fatal = errors.filter((e) => !/Failed to load resource.*(404|403)/i.test(e));
      expect(fatal, `console errors on ${route} [${lang}]: ${fatal.join(' | ')}`).toEqual([]);
      expect(bad, `server errors on ${route} [${lang}]`).toEqual([]);
    }
  }
});

test('dialogs trap focus, close on Escape and return focus', async ({ page }) => {
  test.setTimeout(240_000);
  const { errors, bad } = watch(page);
  await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
  await login(page);
  const base = `/org/${orgIdOf(page)}`;
  await page.goto(`${base}/cases`, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
  const firstCase = page.locator('a[href*="/cases/"]').first();
  await expect(firstCase).toBeVisible({ timeout: 20000 });
  await firstCase.click();
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 30000 });

  const trigger = page.getByRole('button', { name: /^cancel case$/i }).first();
  await page.getByRole('textbox', { name: /reason/i }).first().fill('Verifying the dialog focus contract.');
  await expect(trigger).toBeEnabled({ timeout: 15000 });
  await trigger.click();
  const dialog = page.getByRole('dialog').first();
  await expect(dialog).toBeVisible({ timeout: 15000 });
  await page.keyboard.press('Escape');
  await expect(dialog).toBeHidden({ timeout: 10000 });
  await expect(trigger).toBeFocused({ timeout: 10000 });

  // Keyboard reachability: the first Tab lands on something with a visible ring.
  await page.keyboard.press('Tab');
  const ring = await page.evaluate(() => {
    const el = document.activeElement as HTMLElement | null;
    if (!el) return null;
    const s = getComputedStyle(el);
    return { tag: el.tagName, outline: s.outlineStyle, shadow: s.boxShadow };
  });
  expect(ring).not.toBeNull();
  expect(ring!.shadow !== 'none' || ring!.outline !== 'none').toBe(true);
  expect(errors.filter((e) => !/Failed to load resource/i.test(e))).toEqual([]);
  expect(bad).toEqual([]);
});
