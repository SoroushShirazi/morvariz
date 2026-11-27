// Browser sweep — AUTH + public shell + portal entry (Engineer #20, Wave 3).
// Visits every public and session route in fa + en. Asserts zero console errors
// and zero raw i18n keys per page; anything else (failed API calls, overflow,
// small buttons, blank screens) is recorded as evidence in stdout + screenshots.
// FAILURES HERE ARE DOCUMENTED BUGS for Wave 4/5 — do not weaken to pass.
//
// Session routes sign in through the real UI per test (see sweep-shared.ts for
// why a reused storageState cannot work with the rotating HttpOnly refresh token).

import { expect, test } from './error-telemetry';
import { loginUI, seedOrg, type SeededOrg } from './helpers';
import { FAKE_ID, sweepVisit } from './sweep-shared';

const AREA = 'auth';

const ROUTES: { path: string; session: boolean }[] = [
  { path: '/', session: false },
  { path: '/welcome', session: false },
  { path: '/login', session: false },
  { path: '/register', session: false },
  { path: '/forgot-password', session: false },
  { path: '/reset-password', session: false },
  { path: '/confirm-email', session: false },
  { path: '/gate', session: false },
  { path: '/invitations/accept', session: false },
  { path: '/orgs/new', session: true }, // RequireSession
  { path: '/portal', session: true }, // RequireSession
  { path: '/portal/order', session: true },
  { path: `/portal/cases/${FAKE_ID}`, session: true },
  { path: `/portal/cases/${FAKE_ID}/presentation`, session: true },
];

let seed: SeededOrg | null = null;

test.beforeAll(async ({ browser }) => {
  const ctx = await browser.newContext();
  try {
    seed = await seedOrg(ctx.request, `sweep-${AREA}-${Date.now()}`);
  } finally {
    await ctx.close();
  }
});

for (const route of ROUTES) {
  for (const lang of ['fa', 'en'] as const) {
    test(`${AREA}: ${route.path} [${lang}] has no console errors or raw keys`, async ({ page }) => {
      await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
      if (route.session && seed) await loginUI(page, seed.email, seed.password);
      const result = await sweepVisit({ page, area: AREA, lang, route: route.path, target: route.path });
      if (lang === 'fa')
        expect(result.dir, `fa page ${route.path} must be RTL`).toBe('rtl');
      expect(result.consoleErrors, `console errors on ${route.path} [${lang}]:\n${result.consoleErrors.join('\n')}`).toEqual([]);
      expect(result.rawKeys, `raw i18n keys on ${route.path} [${lang}]: ${result.rawKeys.join(', ')}`).toEqual([]);
    });
  }
}
