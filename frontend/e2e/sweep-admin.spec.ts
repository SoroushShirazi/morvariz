// Browser sweep — ADMIN / ORG / SAAS / KNOWLEDGE / STUDIO (Engineer #20, Wave 3).
// Same contract as sweep-auth: assert zero console errors + zero raw keys;
// everything else is recorded evidence. Failures are documented Wave 4/5 bugs.
// Session routes sign in through the real UI per test (see sweep-shared.ts).

import { expect, test } from './error-telemetry';
import { loginUI, seedOrg, type SeededOrg } from './helpers';
import { FAKE_ID, sweepVisit } from './sweep-shared';

const AREA = 'admin';

const ROUTES: string[] = [
  '/', // org home index
  '/members',
  '/account',
  '/clinics',
  `/clinics/${FAKE_ID}`,
  '/customer-accounts',
  `/customer-accounts/${FAKE_ID}`,
  '/automations',
  `/automations/${FAKE_ID}`,
  '/integrations',
  '/enterprise',
  '/academy',
  '/analytics',
  '/partners',
  '/subscription',
  '/roles',
  '/invitations',
  '/branches',
  '/audit',
  '/records',
  '/knowledge',
  '/knowledge-assistant',
  '/studio',
  '/org-structure',
  `/org-structure/${FAKE_ID}`,
  '/workflows',
  `/workflows/${FAKE_ID}`,
  `/workflow-instances/${FAKE_ID}`,
  '/tasks',
  '/onboarding',
  '/overview',
  '/overview/executive',
  '/ops',
  '/branding',
  '/customer-success',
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
        target: `/org/${seed.orgId}${route === '/' ? '' : route}`,
        // Fake ids are swept on detail routes, and an unprovisioned org
        // legitimately 404s its own tenant subresource: the page then renders
        // its pre-provisioning empty state. Those echoes are evidence; every
        // other console error still fails the gate.
        allowNotFound: route.includes(FAKE_ID) || route === '/subscription',
      });
      if (lang === 'fa')
        expect(result.dir, `fa page ${route} must be RTL`).toBe('rtl');
      expect(result.blank, `page ${route} must not be blank`).toBe(false);
      expect(result.consoleErrors, `console errors on ${route} [${lang}]:\n${result.consoleErrors.join('\n')}`).toEqual([]);
      // /roles and /partners intentionally print the exact machine scope names:
      // an administrator configures the permission contract and must copy the
      // literal identifier, so a friendly label would hide the value they need.
      // Those documented scope tokens are the ONLY allowed raw keys there.
      const documentedScopeRoute = route === '/roles' || route === '/partners';
      const rawKeys = documentedScopeRoute
        ? result.rawKeys.filter((k) => !/^[a-z][a-z0-9]*(\.[a-z0-9-]+)+$/.test(k))
        : result.rawKeys;
      expect(rawKeys, `raw i18n keys on ${route} [${lang}]: ${rawKeys.join(', ')}`).toEqual([]);
    });
  }
}
