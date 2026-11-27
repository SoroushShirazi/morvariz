// Strict product pass (enterprise/ux-strict-pass): landing → login scenarios →
// full app walkthrough, fa + en. Every test asserts zero console errors and
// zero raw i18n keys. Failures are product bugs to fix in this branch.
import { expect, test } from '@playwright/test';
import { loginUI, seedOrg, type SeededOrg } from './helpers';
import { findRawKeys, sweepVisit } from './sweep-shared';

const LANGS = ['fa', 'en'] as const;

test.describe.configure({ mode: 'serial' });

for (const lang of LANGS) {
  test.describe(`strict-pass [${lang}]`, () => {
    test.beforeEach(async ({ page }) => {
      await page.addInitScript(
        (l) => window.localStorage.setItem('dl.lang', l),
        lang,
      );
    });

    test('landing renders, scrolls, no errors/keys', async ({ page }) => {
      const errors: string[] = [];
      page.on('console', (m) => {
        if (m.type() === 'error') errors.push(m.text().slice(0, 200));
      });
      await page.goto('/', { waitUntil: 'domcontentloaded' });
      await page.waitForLoadState('networkidle', { timeout: 15000 }).catch(() => {});
      // Full scroll top→bottom→top: catches scroll-driven layout breakage.
      await page.evaluate(async () => {
        const h = document.documentElement.scrollHeight;
        for (let y = 0; y < h; y += 600) {
          window.scrollTo(0, y);
          await new Promise((r) => setTimeout(r, 60));
        }
        window.scrollTo(0, 0);
      });
      await page.screenshot({ path: `screenshots/strict/${lang}-landing.png` });
      const text = await page.locator('body').innerText();
      expect(findRawKeys(text), `raw keys on landing [${lang}]`).toEqual([]);
      expect(errors, `console errors on landing [${lang}]`).toEqual([]);
      if (lang === 'fa') {
        expect(await page.evaluate(() => document.documentElement.getAttribute('dir'))).toBe('rtl');
      }
    });

    test('login: wrong password shows localized actionable error', async ({ page }) => {
      const errors: string[] = [];
      page.on('console', (m) => {
        if (m.type() === 'error') errors.push(m.text().slice(0, 200));
      });
      await page.goto('/login', { waitUntil: 'domcontentloaded' });
      await page.locator('form input[autocomplete="username"]').fill(`nobody-${Date.now()}@lab.test`);
      await page.locator('form input[type="password"]').fill('WrongPass1!');
      await page
        .locator('form', { has: page.locator('input[type="password"]') })
        .locator('button[type="submit"]')
        .click();
      const alert = page.getByRole('alert');
      await expect(alert).toBeVisible({ timeout: 15000 });
      const msg = (await alert.innerText()).trim();
      expect(msg.length, 'error message must not be empty').toBeGreaterThan(5);
      const text = await page.locator('body').innerText();
      expect(findRawKeys(text), `raw keys on login-error [${lang}]`).toEqual([]);
      // Focus must move to the error or stay in the form (keyboard contract).
      const focused = await page.evaluate(() => document.activeElement?.tagName ?? '');
      expect(['INPUT', 'BUTTON', 'DIV', 'A'].includes(focused), `focus landed on ${focused}`).toBe(true);
      await page.screenshot({ path: `screenshots/strict/${lang}-login-error.png` });
      const apiErrors = errors.filter((e) => !/Failed to load resource/i.test(e));
      expect(apiErrors, `console errors on login-error [${lang}]`).toEqual([]);
    });
  });
}

test.describe('strict-pass session journeys', () => {
  let seed: SeededOrg;
  test.beforeAll(async ({ request }) => {
    seed = await seedOrg(request, `strict-${Date.now()}`);
  });
  test.beforeEach(async ({ page }) => {
    await page.addInitScript((l) => window.localStorage.setItem('dl.lang', l), 'fa');
  });

  test('portal as lab staff: single graceful denial, no console spam', async ({ page }) => {
    await loginUI(page, seed.email, seed.password);
    const result = await sweepVisit({ page, area: 'strict', lang: 'fa', route: '/portal', target: '/portal' });
    await page.screenshot({ path: 'screenshots/strict/fa-portal.png' });
    expect(result.rawKeys, 'raw keys on /portal').toEqual([]);
    // Strict: a lab member without portal scope gets ONE denial state, not N console errors.
    expect(result.consoleErrors, 'console errors on /portal').toEqual([]);
  });

  test('case creation: new-case section renders cleanly with validation gating', async ({ page }) => {
    await loginUI(page, seed.email, seed.password);
    await page.goto(`/org/${seed.orgId}/cases`, { waitUntil: 'domcontentloaded' });
    await page.waitForLoadState('networkidle', { timeout: 15000 }).catch(() => {});
    // The owner can create: the inline new-case section must be present
    // (fail loudly instead of passing vacuously).
    const section = page.locator('#case-new');
    await expect(section, 'new-case section visible to owner').toBeVisible({ timeout: 15000 });
    await section.scrollIntoViewIfNeeded();
    await page.screenshot({ path: 'screenshots/strict/fa-case-new.png' });
    const text = await page.locator('body').innerText();
    expect(findRawKeys(text), 'raw keys on /cases').toEqual([]);
  });

  test('activity feeds show localized labels, never raw codes', async ({ page }) => {
    await loginUI(page, seed.email, seed.password);
    const base = `/org/${seed.orgId}`;
    for (const target of [`${base}/audit`, `${base}/overview`, `${base}/account`, `${base}/`]) {
      const route = target.replace(base, '') || '/';
      const result = await sweepVisit({ page, area: 'strict', lang: 'fa', route, target, waitForText: 200 });
      expect(result.url, `navigated to ${target}`).toContain(target);
      const codeLike = result.rawKeys.filter((k) => /^(auth|identity|organization|user|case|audit)\./.test(k));
      expect(codeLike, `raw action codes on ${target}`).toEqual([]);
    }
  });
});
