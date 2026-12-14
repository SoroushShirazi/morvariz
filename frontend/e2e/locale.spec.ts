// Locale excellence through the real browser: all four languages render fully translated
// UI with the correct direction, real local fonts, no raw translation keys, persisted choice,
// and a complete authenticated flow (German login → workspace → switch to Arabic → reload).

import { expect, test } from './error-telemetry';
import { loginWithRetry, seedOrg } from './helpers';

interface LangCase {
  code: 'fa' | 'en' | 'ar' | 'de';
  dir: 'rtl' | 'ltr';
  login: string;
  userOrEmail: string;
  cases: string;
}

const LANGS: LangCase[] = [
  { code: 'fa', dir: 'rtl', login: 'ورود', userOrEmail: 'نام کاربری یا ایمیل', cases: 'پرونده‌ها' },
  { code: 'en', dir: 'ltr', login: 'Sign in', userOrEmail: 'Username or email', cases: 'Cases' },
  { code: 'ar', dir: 'rtl', login: 'تسجيل الدخول', userOrEmail: 'اسم المستخدم أو البريد الإلكتروني', cases: 'الملفات' },
  { code: 'de', dir: 'ltr', login: 'Anmelden', userOrEmail: 'Benutzername oder E-Mail', cases: 'Fälle' },
];

const FONT_BY_LANG: Record<string, [string, string]> = {
  fa: ['Vazirmatn', 'ت'],
  ar: ['Noto Sans Arabic', 'ت'],
  en: ['Inter', 'A'],
  de: ['Inter', 'Ä'],
};

for (const lang of LANGS) {
  test(`landing + login render fully translated ${lang.code} (${lang.dir})`, async ({ page }) => {
    const errors: string[] = [];
    page.on('pageerror', (error) => errors.push(String(error)));
    await page.addInitScript((code) => localStorage.setItem('dl.lang', code), lang.code);

    await page.goto('/welcome');
    await expect(page.locator(`html[lang="${lang.code}"][dir="${lang.dir}"]`)).toBeAttached();
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();
    // Mobile hides the sign-in link behind the menu, so assert the primary CTA instead.
    await expect(page.locator('a[href="/register"]').first()).toBeVisible();
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow, 'horizontal overflow').toBeLessThanOrEqual(1);
    await page.screenshot({ path: `screenshots/locale-${lang.code}-landing.png` });

    await page.goto('/login');
    await expect(page.getByLabel(lang.userOrEmail)).toBeVisible();
    await expect(page.getByRole('button', { name: lang.login }).first()).toBeVisible();
    await page.screenshot({ path: `screenshots/locale-${lang.code}-login.png` });

    // The real local font for this language is actually usable by the browser.
    const [family, sample] = FONT_BY_LANG[lang.code];
    const loaded = await page.evaluate(
      async ([fam, text]) => {
        try {
          await document.fonts.load(`400 16px "${fam}"`, text);
          await document.fonts.load(`700 16px "${fam}"`, text);
        } catch {
          return false;
        }
        return document.fonts.check(`400 16px "${fam}"`, text);
      },
      [family, sample] as [string, string],
    );
    expect(loaded, `font ${family} loads`).toBe(true);
    expect(errors, 'console pageerrors').toEqual([]);
  });
}

test('no raw translation keys leak into the UI in any language', async ({ page }) => {
  const { strings } = await import('../src/i18n/strings');
  const keys = Object.keys(strings.en).filter((k) => /[A-Z]/.test(k) && k.length >= 10);
  expect(keys.length).toBeGreaterThan(40);
  for (const code of ['fa', 'en', 'ar', 'de'] as const) {
    await page.addInitScript((c) => localStorage.setItem('dl.lang', c), code);
    await page.goto('/login');
    const body = (await page.locator('body').innerText()).replace(/\s+/g, ' ');
    const leaked = keys.filter((k) => body.includes(k));
    expect(leaked, `raw keys visible in ${code}`).toEqual([]);
  }
});

test('full authenticated flow in German, switch to Arabic, choice survives reload', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `locale-${Date.now()}`);
  // Seed German only when nothing is stored (first visit); later reloads must keep the
  // user's own in-app choice, exactly like a real session.
  await page.addInitScript(() => {
    if (!localStorage.getItem('dl.lang')) localStorage.setItem('dl.lang', 'de');
  });
  const errors: string[] = [];
  page.on('pageerror', (error) => errors.push(String(error)));

  await page.goto('/login');
  await page.getByLabel('Benutzername oder E-Mail').fill(seed.email);
  await page.getByLabel('Passwort', { exact: true }).fill(seed.password);
  await page.getByRole('button', { name: 'Anmelden' }).click();
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  // German workspace: translated nav, no overflow with long German words.
  // (Mobile shows the bottom nav + drawer instead of the sidebar — decide by viewport,
  // not by element visibility, so the check cannot race the first render.)
  const isMobile = (page.viewportSize()?.width ?? 1280) < 768;
  async function closeDrawer() {
    await page.keyboard.press('Escape');
    // The drawer unmounts after its exit animation — wait for real detach.
    await expect(page.getByRole('dialog')).toHaveCount(0);
  }
  if (!isMobile) {
    await expect(page.getByRole('link', { name: 'Fälle' }).first()).toBeVisible();
  } else {
    await page.getByRole('button', { name: 'Mehr' }).click();
    await expect(page.getByRole('link', { name: 'Fälle' }).first()).toBeVisible();
    await closeDrawer();
  }
  await expect(page.getByText('Betriebsüberblick')).toBeVisible();
  const overflowDe = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflowDe, 'horizontal overflow in German').toBeLessThanOrEqual(1);
  await page.screenshot({ path: 'screenshots/locale-de-workspace.png' });

  // Switch to Arabic in-app: dir flips, Arabic strings appear, route is kept.
  // (On mobile the sidebar is hidden, so the drawer's selector is the real path.)
  async function setLanguage(code: string, label: string, drawerBtn?: string) {
    // Language lives in the topbar globe popover on desktop and in the same
    // popover as a drawer sheet on mobile — never as a sidebar footer select
    // (removed in Phase 62). Escape-first keeps popover state deterministic.
    const NATIVE: Record<string, string> = { fa: 'فارسی', en: 'English', ar: 'العربية', de: 'Deutsch' };
    await page.keyboard.press('Escape');
    if (!isMobile) {
      await page.getByRole('button', { name: label }).click();
      await page.getByRole('menuitemradio', { name: NATIVE[code] }).click();
      await page.keyboard.press('Escape');
      return;
    }
    await page.getByRole('button', { name: drawerBtn ?? label }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toBeVisible();
    await dialog.getByRole('button', { name: label }).click();
    await dialog.getByRole('menuitemradio', { name: NATIVE[code] }).click();
    await closeDrawer();
  }
  async function navLink(name: string, drawerName: string) {
    if (!isMobile) return page.getByRole('link', { name }).first();
    await page.getByRole('button', { name: drawerName }).click();
    // Scope to the drawer: page-level links (e.g. the Home hero) sit behind the overlay.
    return page.getByRole('dialog').getByRole('link', { name }).first();
  }
  await setLanguage('ar', 'Sprache', 'Mehr');
  await expect(page.locator('html[lang="ar"][dir="rtl"]')).toBeAttached();
  await expect(await navLink('الملفات', 'المزيد')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'نظرة على العمليات' })).toBeVisible();
  expect(page.url()).toContain(`/org/${seed.orgId}`);
  await closeDrawer();
  await page.screenshot({ path: 'screenshots/locale-ar-workspace.png' });

  // The choice survives a full reload (and back to Persian for the default product feel).
  await page.reload();
  await expect(page.locator('html[lang="ar"][dir="rtl"]')).toBeAttached();
  await expect(await navLink('الملفات', 'المزيد')).toBeVisible();
  await closeDrawer();

  // Audit page in Arabic: create auditable work through the Arabic invite form, wait for the
  // outbox relay (same pattern as workspace.spec.ts), then assert localized headers + dates.
  await (await navLink('الأعضاء', 'المزيد')).click();
  const inviteEmail = `locale-${Date.now()}@lab.test`;
  await page.getByLabel('البريد الإلكتروني للمدعو').fill(inviteEmail);
  await page.getByRole('button', { name: 'إرسال الدعوة' }).click();
  await expect(page.getByLabel('البريد الإلكتروني للمدعو')).toHaveValue('');

  const apiBase = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');
  let ready = false;
  for (let i = 0; i < 12 && !ready; i++) {
    const login = await (
      await loginWithRetry(request, { userOrEmail: seed.email, password: seed.password, organizationId: seed.orgId })
    ).json() as { tokens: { accessToken: string } };
    const res = await request.get(`${apiBase}/orgs/${seed.orgId}/audit?page=1&pageSize=5`, {
      headers: { Authorization: `Bearer ${login.tokens.accessToken}` },
    });
    const body = (await res.json()) as { items: unknown[] };
    ready = Array.isArray(body.items) && body.items.length > 0;
    if (!ready) await new Promise((r) => setTimeout(r, 2000));
  }
  expect(ready, 'audit relay delivered at least one entry').toBe(true);

  await (await navLink('سجل التدقيق', 'المزيد')).click();
  await expect(page.getByText('الإجمالي:')).toBeVisible();
  // Desktop shows the dense table; mobile shows the stacked records (same data, localized).
  const width = page.viewportSize()?.width ?? 1280;
  if (width >= 768) {
    await expect(page.getByText('الوقت')).toBeVisible();
  } else {
    await expect(page.getByText('ناجح').first()).toBeVisible();
  }
  await page.screenshot({ path: 'screenshots/locale-ar-audit.png' });
  expect(errors, 'console pageerrors').toEqual([]);
});
