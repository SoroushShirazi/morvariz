// Journey C — multilingual errors: every supported locale gets a fully translated failure
// (backend title via Accept-Language + frontend message from the stable code), language
// switches update messages + direction without stale copy, network loss has a localized
// fallback, and no raw exception text ever reaches the UI. Real API + real Test DB.

import { expect, test } from './error-telemetry';
import { seedOrg } from './helpers';

interface LangCase {
  lang: string;
  dir: 'rtl' | 'ltr';
  auth: string;
  notFound: string;
  network: string;
}

const CASES: LangCase[] = [
  {
    lang: 'fa',
    dir: 'rtl',
    auth: 'ورود ناموفق بود. نام کاربری و گذرواژه‌ات را بررسی کن.',
    notFound: 'مورد درخواستی یافت نشد.',
    network: 'اتصالی نیست. شبکه‌ات را بررسی کن و دوباره تلاش کن.',
  },
  {
    lang: 'en',
    dir: 'ltr',
    auth: 'Sign-in failed. Check your credentials.',
    notFound: 'The requested item was not found.',
    network: 'No connection. Check your network and try again.',
  },
  {
    lang: 'ar',
    dir: 'rtl',
    auth: 'فشل تسجيل الدخول. تحقق من بيانات الاعتماد.',
    notFound: 'العنصر المطلوب غير موجود.',
    network: 'لا يوجد اتصال. تحقق من الشبكة وحاول مجددًا.',
  },
  {
    lang: 'de',
    dir: 'ltr',
    auth: 'Anmeldung fehlgeschlagen. Prüfe deine Zugangsdaten.',
    notFound: 'Das angeforderte Element wurde nicht gefunden.',
    network: 'Keine Verbindung. Prüfe dein Netzwerk und versuch es noch einmal.',
  },
];

const LANG_LABEL: Record<string, string> = { fa: 'زبان', en: 'Language', ar: 'اللغة', de: 'Sprache' };

for (const c of CASES) {
  test(`login failure speaks ${c.lang} with correct direction`, async ({ page }) => {
    await page.addInitScript((lang) => localStorage.setItem('dl.lang', lang), c.lang);
    await page.goto('/login');
    await expect(page.locator('html')).toHaveAttribute('dir', c.dir);
    await expect(page.locator('html')).toHaveAttribute('lang', c.lang);

    await page.locator('form input[autocomplete="username"]').fill('ghost@lab.test');
    await page.locator('form input[type="password"]').fill('WrongPass1!');
    await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();

    const alert = page.getByRole('alert');
    await expect(alert).toContainText(c.auth, { timeout: 15000 });
    // No raw backend prose or internals leak into the UI.
    await expect(alert).not.toContainText('Authentication failed');
    await expect(page.locator('body')).not.toContainText(/NullReference|SqlException|stack trace/i);
  });
}

test('missing case reports localized not-found and follows live language switches', async ({
  page,
  request,
}) => {
  const seed = await seedOrg(request, `err-${Date.now()}`);
  await page.goto('/login');
  await page.locator('form input[autocomplete="username"]').fill(seed.email);
  await page.locator('form input[type="password"]').fill(seed.password);
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  const bogus = `/org/${seed.orgId}/cases/00000000-0000-0000-0000-000000000000`;
  await page.goto(bogus);
  const alert = page.getByRole('alert').first();
  await expect(alert).toContainText(CASES[0].notFound, { timeout: 15000 });
  await expect(alert).not.toContainText('was not found');

  // Viewport-aware language switching (desktop sidebar vs mobile More drawer).
  const isMobile = (page.viewportSize()?.width ?? 1280) < 768;
  async function closeDrawer() {
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
  }
  async function setLanguage(code: string, currentLabel: string, moreName: string) {
    // Language lives in the topbar globe popover on desktop and in the same
    // popover as a drawer sheet on mobile — never as a sidebar footer select
    // (removed in Phase 62). Escape-first keeps popover state deterministic.
    const NATIVE: Record<string, string> = { fa: 'فارسی', en: 'English', ar: 'العربية', de: 'Deutsch' };
    await page.keyboard.press('Escape');
    if (!isMobile) {
      await page.getByRole('button', { name: currentLabel }).click();
      await page.getByRole('menuitemradio', { name: NATIVE[code] }).click();
      await page.keyboard.press('Escape');
      return;
    }
    await page.getByRole('button', { name: moreName }).click();
    const dialog = page.getByRole('dialog');
    await expect(dialog).toBeVisible();
    await dialog.getByRole('button', { name: currentLabel }).click();
    await dialog.getByRole('menuitemradio', { name: NATIVE[code] }).click();
    await closeDrawer();
  }

  // Switch to German through the real control: message + direction update, nothing stale.
  await setLanguage('de', LANG_LABEL.fa, 'بیشتر');
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  await expect(alert).toContainText(CASES[3].notFound);

  // Switch to Arabic: RTL returns and the message follows.
  await setLanguage('ar', LANG_LABEL.de, 'Mehr');
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(alert).toContainText(CASES[2].notFound);
  await expect(page.locator('body')).not.toContainText(/NullReference|SqlException|stack trace/i);
});

test('offline queue failure falls back to a localized message and recovers', async ({
  page,
  request,
  context,
}) => {
  const seed = await seedOrg(request, `erroff-${Date.now()}`);
  await page.goto('/login');
  await page.locator('form input[autocomplete="username"]').fill(seed.email);
  await page.locator('form input[type="password"]').fill(seed.password);
  await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
  await page.waitForURL(new RegExp(`/org/${seed.orgId}`));

  await page.goto(`/org/${seed.orgId}/queue`);
  // The status filter is the select offering the Accepted option (scoped, viewport-independent).
  const statusSelect = page.locator('select', { has: page.locator('option[value="Accepted"]') });
  await expect(statusSelect).toBeVisible({ timeout: 15000 });
  await context.setOffline(true);
  // Force a refetch while offline: changing the status filter re-queries the server.
  await statusSelect.selectOption('Accepted');
  const alert = page.getByRole('alert').first();
  await expect(alert).toContainText(CASES[0].network, { timeout: 15000 });

  await context.setOffline(false);
  await alert.getByRole('button', { name: /تلاش مجدد|Retry/ }).click();
  await expect(alert).toBeHidden({ timeout: 15000 });
});
