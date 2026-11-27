// Browser sweep — CASES + INTAKE + CLINICAL + DOCS (Engineer #20, Wave 3).
// Same contract as sweep-auth: assert zero console errors + zero raw keys;
// everything else is recorded evidence. Failures are documented Wave 4/5 bugs.
// Session routes sign in through the real UI per test (see sweep-shared.ts).

import { expect, test } from './error-telemetry';
import { loginUI, seedOrg, type SeededOrg } from './helpers';
import { FAKE_ID, sweepVisit } from './sweep-shared';

const AREA = 'cases';

const ROUTES: string[] = [
  '/cases',
  '/intake',
  `/intake/${FAKE_ID}`,
  `/cases/${FAKE_ID}`,
  `/cases/${FAKE_ID}/presentation`,
  `/cases/${FAKE_ID}/chart`,
  `/cases/${FAKE_ID}/job-pack`,
  `/cases/${FAKE_ID}/measure/${FAKE_ID}`,
  `/assets/${FAKE_ID}/compare`,
  `/assets/${FAKE_ID}/intelligence`,
  `/design/${FAKE_ID}`,
  '/documents',
  `/documents/${FAKE_ID}`,
  '/imports',
  '/queue',
  '/workflow',
  '/search',
  '/notifications',
  '/desk',
  '/work',
  '/reviews/new',
  `/reviews/${FAKE_ID}`,
];

let seed!: SeededOrg;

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
    test(`${AREA}: /org/:id${route} [${lang}] has no console errors or raw keys`, async ({ page }) => {
      await page.addInitScript((l) => localStorage.setItem('dl.lang', l), lang);
      await loginUI(page, seed.email, seed.password);
      const result = await sweepVisit({
        page,
        area: AREA,
        lang,
        route,
        target: `/org/${seed.orgId}${route}`,
        allowNotFound: route.includes(FAKE_ID),
      });
      if (lang === 'fa')
        expect(result.dir, `fa page ${route} must be RTL`).toBe('rtl');
      expect(result.consoleErrors, `console errors on ${route} [${lang}]:\n${result.consoleErrors.join('\n')}`).toEqual([]);
      expect(result.rawKeys, `raw i18n keys on ${route} [${lang}]: ${result.rawKeys.join(', ')}`).toEqual([]);
    });
  }
}
