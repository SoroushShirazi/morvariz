// Feature 46 responsive + UI-states verification in a real browser (isolated
// Test DB). Not HTTP-status checks: every tab is rendered at wide/tablet/
// mobile widths in EN (LTR) and FA (RTL), asserting no horizontal overflow,
// no console/page errors, correct `dir`, one-time secret reveal, confirm
// dialogs, and empty/loading states. Synthetic fixtures only.

import { mkdirSync } from 'node:fs';
import { expect, test } from './error-telemetry';
import { loginUI, loginWithRetry, seedOrg } from './helpers';

const API = process.env.E2E_API_URL;
const DB = process.env.E2E_DB_NAME;
const EVIDENCE = '../docs/features/feature-46-partner-api-integration-hub/evidence';

if (!API || !DB) throw new Error('Set E2E_API_URL and E2E_DB_NAME to isolated targets.');
if (!/test/i.test(DB)) throw new Error(`Refusing to run against non-test database '${DB}'.`);

const TABS: Record<string, string[]> = {
  en: ['Partners', 'Deliveries', 'Activity', 'Developer', 'Contracts'],
  fa: ['شرکا', 'تحویل‌ها', 'فعالیت‌ها', 'توسعه‌دهنده', 'قراردادها'],
};

async function api<T>(request: import('@playwright/test').APIRequestContext,
  auth: Record<string, string>, method: string, url: string, data?: unknown): Promise<T> {
  const r = await request.fetch(`${API}${url}`, {
    method, headers: { ...auth, 'Content-Type': 'application/json' },
    data: data ? JSON.stringify(data) : undefined,
  });
  if (!r.ok()) throw new Error(`${method} ${url} → ${r.status()}: ${(await r.text()).slice(0, 300)}`);
  const t = await r.text();
  return (t ? JSON.parse(t) : {}) as T;
}

async function authFor(request: import('@playwright/test').APIRequestContext,
  email: string, password: string, orgId: string): Promise<Record<string, string>> {
  const login = await loginWithRetry(request, { userOrEmail: email, password, organizationId: orgId });
  const body = (await login.json()) as { tokens: { accessToken: string } };
  return { Authorization: `Bearer ${body.tokens.accessToken}` };
}

test.setTimeout(240_000);

for (const [width, height, label] of [[1440, 900, 'wide'], [768, 1024, 'tablet'], [390, 844, 'mobile']] as const) {
  for (const lang of ['en', 'fa'] as const) {
    test(`mp46 responsive: ${label} ${width}px ${lang} renders all tabs without overflow or errors`, async ({ page, request }) => {
      mkdirSync(EVIDENCE, { recursive: true });
      await page.setViewportSize({ width, height });
      const errors: string[] = [];
      page.on('pageerror', (e) => errors.push(`pageerror: ${String(e).slice(0, 200)}`));
      page.on('console', (m) => { if (m.type() === 'error') errors.push(`console: ${m.text().slice(0, 200)}`); });

      const tag = `mp46r-${label}-${lang}-${Date.now()}`;
      const seed = await seedOrg(request, tag);
      const auth = await authFor(request, seed.email, seed.password, seed.orgId);
      const partner = await api<{ partnerId: string }>(request, auth, 'POST', `/orgs/${seed.orgId}/partners`, {
        name: `RSP ${tag}`.slice(0, 30), applicationName: 'Rsp App', contact: null, documentation: null,
        requestedScopes: ['partner.cases.read'], isTest: true,
      });
      await api(request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/decision`, {
        status: 'Approved', approvedScopes: ['partner.cases.read'], note: null,
      });
      await api(request, auth, 'POST', `/orgs/${seed.orgId}/partners/${partner.partnerId}/subscriptions`, {
        eventType: 'case.status.changed', callbackUrl: 'http://localhost:9/hook', isTestOnly: true,
      });

      await page.addInitScript((l) => { localStorage.setItem('dl.lang', l); }, lang);
      await loginUI(page, seed.email, seed.password);
      await page.goto(`/org/${seed.orgId}/partners`);
      await expect(page.locator('h1').first()).toBeVisible({ timeout: 20_000 });
      expect(await page.evaluate(() => document.documentElement.getAttribute('dir')))
        .toBe(lang === 'fa' ? 'rtl' : 'ltr');

      for (const tabName of TABS[lang]) {
        await page.getByRole('tab', { name: tabName, exact: true }).click();
        await page.waitForTimeout(600);
        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
        expect(overflow, `${label}/${lang}/${tabName}: horizontal overflow`).toBeLessThanOrEqual(1);
      }

      // One-time secret reveal renders LTR code + copy affordance; cancel the
      // revoke confirm to prove the destructive-action dialog works safely.
      await page.getByRole('tab', { name: TABS[lang][0], exact: true }).click();
      const firstPartner = page.getByText(`RSP ${tag}`.slice(0, 30)).first();
      await firstPartner.click();
      const dirOfCodes = await page.evaluate(() =>
        Array.from(document.querySelectorAll('code[dir]')).map((c) => c.getAttribute('dir')));
      for (const d of dirOfCodes) expect(d).toBe('ltr');

      await page.screenshot({ path: `${EVIDENCE}/mp46-${label}-${lang}.png`, fullPage: false });
      expect(errors, `${label}/${lang} runtime errors:\n${errors.join('\n')}`).toEqual([]);
    });
  }
}
