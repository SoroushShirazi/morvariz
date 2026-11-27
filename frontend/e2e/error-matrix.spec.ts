// Comprehensive error-message matrix through the REAL login form:
// every HTTP error code the product can produce is intercepted on the wire and
// must render the SELECTED language's dictionary copy — never the backend's
// English title/detail, never the machine code, never raw exception text.
//
// This complements:
// - tests/DentalLab.IntegrationTests/ErrorLocalizationTests.cs (API titles × 4 locales)
// - frontend/src/i18n/errors.test.ts (all codes × 4 dictionaries, unit level)
// - e2e/errors-i18n.spec.ts (real 401 / not-found / offline + live switching)

import { expect, test } from './error-telemetry';
import { strings, type Lang } from '../src/i18n/strings';

const LANGS: Lang[] = ['fa', 'en', 'ar', 'de'];

const PROBLEMS = [
  { code: 'forbidden', status: 403, key: 'errForbidden' },
  { code: 'not-found', status: 404, key: 'errNotFound' },
  { code: 'conflict', status: 409, key: 'errConflict' },
  { code: 'validation', status: 422, key: 'errValidation', errors: { email: ['invalid'] } },
  { code: 'rate-limited', status: 429, key: 'errRateLimited' },
  { code: 'dependency-unavailable', status: 503, key: 'errDependency' },
  { code: 'unexpected', status: 500, key: 'errUnexpected' },
] as const;

for (const lang of LANGS) {
  test(`every error code renders ${lang} copy, never backend English`, async ({ page }) => {
    const dict = strings[lang];
    const seenAcceptLanguage: string[] = [];
    let index = 0;

    await page.addInitScript((code) => {
      try {
        localStorage.setItem('dl.lang', code);
        localStorage.setItem('dl.theme', 'light');
      } catch { /* storage unavailable */ }
    }, lang);

    await page.route('**/api/v1/auth/login', async (route) => {
      seenAcceptLanguage.push(route.request().headers()['accept-language'] ?? '');
      const problem = PROBLEMS[index % PROBLEMS.length];
      index += 1;
      await route.fulfill({
        status: problem.status,
        contentType: 'application/problem+json',
        body: JSON.stringify({
          type: `https://dentallab.local/problems/${problem.code}`,
          title: 'Backend English title must not be rendered',
          status: problem.status,
          code: problem.code,
          detail: 'Backend English detail must not be rendered',
          locale: lang,
          correlationId: '0123456789abcdef0123456789abcdef',
          ...(('errors' in problem) ? { errors: problem.errors } : {}),
        }),
      });
    });

    await page.goto('/login');
    await expect(page.locator('html')).toHaveAttribute('lang', lang);
    await page.locator('form input[autocomplete="username"]').fill('matrix@lab.test');
    await page.locator('form input[type="password"]').fill('WrongPass1!');
    const submit = page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]');
    const alert = page.getByRole('alert').first();

    for (const problem of PROBLEMS) {
      const expected = dict[problem.key];
      await expect(submit).toBeEnabled();
      await submit.click();
      await expect(alert).toContainText(expected, { timeout: 10_000 });
      await expect(alert).not.toContainText('Backend English');
      await expect(alert).not.toHaveText(problem.code);
      await expect(alert).not.toContainText(/NullReference|SqlException|stack trace/i);
      if (lang !== 'en') {
        await expect(alert).not.toContainText(strings.en[problem.key]);
      }
    }

    expect(index, 'one intercepted request per code').toBe(PROBLEMS.length);
    expect(new Set(seenAcceptLanguage)).toEqual(new Set([lang]));
  });
}

test('Arabic and Persian never show the English fallback for a server failure', async ({ page }) => {
  for (const lang of ['fa', 'ar'] as const) {
    await page.unroute('**/api/v1/auth/login').catch(() => {});
    await page.route('**/api/v1/auth/login', (route) =>
      route.fulfill({
        status: 500,
        contentType: 'application/problem+json',
        body: JSON.stringify({ code: 'unexpected', title: 'An unexpected error occurred.', status: 500 }),
      }));
    await page.addInitScript((code) => localStorage.setItem('dl.lang', code), lang);
    await page.goto('/login');
    await page.locator('form input[autocomplete="username"]').fill('matrix@lab.test');
    await page.locator('form input[type="password"]').fill('WrongPass1!');
    await page.locator('form', { has: page.locator('input[type="password"]') }).locator('button[type="submit"]').click();
    const alert = page.getByRole('alert').first();
    await expect(alert).toContainText(strings[lang].errUnexpected, { timeout: 10_000 });
    await expect(alert).not.toContainText(strings.en.errUnexpected);
  }
});
