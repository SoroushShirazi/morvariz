// Executive view (/org/:orgId/overview/executive) through the real UI + API.
//
// The page reads five existing endpoints (production control, customer success,
// finance summary, workcells, automations) and must never present an unreadable
// figure as zero. These tests cover:
//   1. reachability from the Overview header + heading structure,
//   2. the four real section headings,
//   3. the KPI value contract (number, or em dash WITH a named reason),
//   4. drill-down hrefs resolved against the org route map in App.tsx,
//   5. responsive widths (1440 / 390) and the fa RTL switch.
//
// The unavailable-state test aborts the page's reads at the network layer (the
// same technique mp29-evidence uses for a stale/error read). It does not fake
// response bodies or seed synthetic metrics — it only makes the real reads fail,
// which is the state that must render an em dash instead of 0.

import { readFile } from 'node:fs/promises';
import type { Page } from '@playwright/test';
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg, type SeededOrg } from './helpers';

// English section headings from the real dictionaries (strings.ts): the
// component renders `t.attention`, `t.an_throughput`, `t.finOverview` and
// `t.forecastTargetCapacity`. The user-facing names are not "delivery" or
// "money at risk" — those are the concepts, not the copy.
const SECTIONS_EN = ['Needs attention', 'Throughput', 'Financial overview', 'Capacity'] as const;

// Reasons a KpiTile may render when its value is `null` (unavailable). These are
// the exact dictionary strings passed as `missingHint` in Executive.tsx.
const MISSING_REASONS = [
  'Some metrics are limited by missing data.', // t.ctPartial
  'You do not have access to this view.', // t.ctNoAccess (+ named scope)
  'Insufficient history', // t.forecastInsufficientHistory
] as const;

interface KpiSnapshot {
  label: string;
  value: string;
  hint: string;
  href: string;
}

/**
 * Load the org-scoped route map from the app's router rather than duplicating a
 * hand-written list. Everything between the `:orgId` wrapper route and the
 * catch-all is a real child route pattern.
 */
async function loadOrgRoutePatterns(): Promise<string[]> {
  const source = await readFile(new URL('../src/App.tsx', import.meta.url), 'utf8');
  const start = source.indexOf('path="/org/:orgId"');
  if (start < 0) throw new Error('App.tsx: org route wrapper not found');
  const catchAll = source.indexOf('path="*"', start);
  if (catchAll < 0) throw new Error('App.tsx: catch-all route not found after the org wrapper');
  const scope = source.slice(start, catchAll);
  const patterns = [...scope.matchAll(/<Route\s+path="([^"]+)"/g)].map((match) => match[1]);
  if (patterns.length === 0) throw new Error('App.tsx: no child routes parsed for the org wrapper');
  return ['', ...patterns];
}

/** Resolve an href against the parsed route map (`:param` matches one segment). */
function resolvesInOrg(
  href: string,
  orgId: string,
  patterns: readonly string[],
): boolean {
  const { pathname } = new URL(href, 'http://e2e.local');
  const prefix = `/org/${orgId}`;
  if (pathname === prefix) return patterns.includes('');
  if (!pathname.startsWith(`${prefix}/`)) return false;
  const actual = pathname
    .slice(prefix.length + 1)
    .split('/')
    .filter(Boolean);
  return patterns.some((pattern) => {
    const expected = pattern === '' ? [] : pattern.split('/');
    return (
      expected.length === actual.length &&
      expected.every((segment, index) =>
        segment.startsWith(':') ? actual[index] !== '' : segment === actual[index],
      )
    );
  });
}

/** Suffix after `/org/:orgId/` (query/hash excluded) for human-readable assertions. */
function routeSuffix(href: string): string {
  return new URL(href, 'http://e2e.local').pathname
    .replace(/^\/org\/[^/]+\/?/, '')
    .replace(/\/$/, '');
}

function section(page: Page, name: string) {
  return page.locator('section', {
    has: page.getByRole('heading', { level: 2, name, exact: true }),
  });
}

function kpiTiles(page: Page) {
  return page.locator('section a:has(> span[dir="ltr"])');
}

async function waitForKpisSettled(page: Page) {
  // Every KpiTile carries aria-busy while its read is in flight; the skeleton
  // deliberately has no value span, so wait for all reads to settle first.
  await expect(page.locator('a[aria-busy]')).toHaveCount(0, { timeout: 30000 });
}

async function snapshotKpis(page: Page): Promise<KpiSnapshot[]> {
  return page.locator('section a:has(> span[dir="ltr"])').evaluateAll((nodes) =>
    nodes.map((node) => {
      const valueEl = node.querySelector(':scope > span[dir="ltr"]');
      const hintEl = node.querySelector(':scope > span.st-faint');
      const labelEl = node.querySelector(':scope > span.flex > span');
      return {
        label: (labelEl?.textContent ?? '').trim(),
        value: (valueEl?.textContent ?? '').trim(),
        hint: (hintEl?.textContent ?? '').trim(),
        href: node.getAttribute('href') ?? '',
      };
    }),
  );
}

async function horizontalOverflow(page: Page): Promise<number> {
  return page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
}

let seed: SeededOrg;

test.describe('executive view', () => {
  test.beforeAll(async ({ request }) => {
    seed = await seedOrg(request, `exec-${Date.now()}`);
  });

  test.beforeEach(async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('dl.lang', 'en'));
    await loginUI(page, seed.email, seed.password);
  });

  test('opens from the Overview header link, one h1, four real section headings', async ({
    page,
  }) => {
    await page.goto(`/org/${seed.orgId}/overview`);
    await expect(page.getByRole('heading', { level: 1, name: 'Governance' })).toBeVisible({
      timeout: 20000,
    });

    // The only link to this surface is the Overview header action.
    const executiveLink = page
      .getByRole('main')
      .getByRole('link', { name: 'Executive', exact: true });
    await expect(executiveLink).toBeVisible();
    await executiveLink.click();

    await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/overview/executive$`));
    await expect(page.locator('h1')).toHaveCount(1);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText('Executive');

    for (const name of SECTIONS_EN) {
      await expect(
        page.getByRole('heading', { level: 2, name, exact: true }),
      ).toBeVisible();
    }
    await expect(page.getByRole('heading', { level: 2 })).toHaveCount(SECTIONS_EN.length);

    await waitForKpisSettled(page);
  });

  test('every KPI is a number or an em dash with a named reason; drill-downs are real org routes', async ({
    page,
  }) => {
    await page.goto(`/org/${seed.orgId}/overview/executive`);
    await expect(page.getByRole('heading', { level: 1, name: 'Executive' })).toBeVisible({
      timeout: 20000,
    });
    await waitForKpisSettled(page);

    // Section shape: 4 attention + 4 throughput + >=1 finance + 3 capacity.
    await expect(
      section(page, 'Needs attention').locator('a:has(> span[dir="ltr"])'),
    ).toHaveCount(4);
    await expect(
      section(page, 'Throughput').locator('a:has(> span[dir="ltr"])'),
    ).toHaveCount(4);
    await expect(
      section(page, 'Capacity').locator('a:has(> span[dir="ltr"])'),
    ).toHaveCount(3);
    expect(
      await section(page, 'Financial overview')
        .locator('a:has(> span[dir="ltr"])')
        .count(),
      'finance section always renders at least the invoices KPI',
    ).toBeGreaterThanOrEqual(1);

    const tiles = await snapshotKpis(page);
    expect(tiles.length, 'KPI tiles on a fresh org').toBeGreaterThanOrEqual(12);

    const routePatterns = await loadOrgRoutePatterns();

    for (const tile of tiles) {
      // 3a. A KPI is either a value containing a digit or the explicit em dash.
      if (tile.value === '—') {
        expect(tile.hint, `${tile.label}: em dash must name a reason`).not.toBe('');
        expect(
          MISSING_REASONS.some((reason) => tile.hint.includes(reason)),
          `${tile.label}: em dash reason must be one of the dictionary reasons, got "${tile.hint}"`,
        ).toBe(true);
      } else {
        expect(tile.value, `${tile.label}: value must be present`).not.toBe('');
        expect(tile.value, `${tile.label}: value must carry a digit`).toMatch(/\d/);
        expect(tile.value, `${tile.label}: a shown value is never the em dash`).not.toContain('—');
      }

      // 4. Drill-downs stay inside this org and resolve against App.tsx routes.
      expect(tile.href, `${tile.label}: href present`).not.toBe('');
      expect(
        new URL(tile.href, 'http://e2e.local').pathname,
        `${tile.label}: link must stay inside /org/${seed.orgId}`,
      ).toMatch(new RegExp(`^/org/${seed.orgId}(/|$)`));
      expect(
        resolvesInOrg(tile.href, seed.orgId, routePatterns),
        `${tile.label}: ${tile.href} must resolve to a route in the org route map`,
      ).toBe(true);
    }

    // Every drill-down destination the component declares is present, and each
    // resolves above. This documents the actual link set without pinning the
    // exact number of currency tiles (which depends on real invoices).
    const suffixes = tiles.map((tile) => routeSuffix(tile.href));
    for (const expected of [
      'control-tower',
      'quality-center',
      'automations',
      'cases',
      'shipments',
      'customer-success',
      'queue',
      'finance',
      'equipment-center',
    ]) {
      expect(suffixes, `drill-down to ${expected}`).toContain(expected);
    }

    // Prove at least one drill-down actually routes (the rest are resolved
    // statically against the same map the tests just read from App.tsx).
    await Promise.all([
      page.waitForURL(new RegExp(`/org/${seed.orgId}/control-tower$`)),
      section(page, 'Needs attention')
        .getByRole('link', { name: /^Overdue\b/ })
        .click(),
    ]);
    await expect(page.getByRole('heading', { level: 1 })).toHaveCount(1);
  });

  test('failed reads render em dashes with reasons — never a bare 0', async ({ page }) => {
    // Fault injection only: abort the real reads; no response body is mocked.
    const endpoints = [
      '**/production-control/overview*',
      '**/analytics/customer-success/overview*',
      '**/analytics/finance/summary*',
      '**/enterprise/workcells*',
      '**/automations*',
    ];
    for (const pattern of endpoints) {
      await page.route(pattern, (route) => route.abort());
    }

    await page.goto(`/org/${seed.orgId}/overview/executive`);
    await expect(page.getByRole('heading', { level: 1, name: 'Executive' })).toBeVisible({
      timeout: 20000,
    });
    await waitForKpisSettled(page);

    // The page still renders its four sections and every tile.
    for (const name of SECTIONS_EN) {
      await expect(
        page.getByRole('heading', { level: 2, name, exact: true }),
      ).toBeVisible();
    }

    const tiles = await snapshotKpis(page);
    expect(tiles.length, 'all KPI tiles still render when reads fail').toBe(12);

    for (const tile of tiles) {
      expect(
        tile.value,
        `${tile.label}: an unavailable read must not render 0`,
      ).not.toBe('0');
      expect(tile.value, `${tile.label}: unavailable read renders an em dash`).toBe('—');
      expect(tile.hint, `${tile.label}: em dash names its reason`).not.toBe('');
      expect(
        MISSING_REASONS.some((reason) => tile.hint.includes(reason)),
        `${tile.label}: reason must be a dictionary reason, got "${tile.hint}"`,
      ).toBe(true);
    }
  });

  test('no horizontal overflow at 1440/390 and the fa switch keeps the page (RTL)', async ({
    page,
  }) => {
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.goto(`/org/${seed.orgId}/overview/executive`);
    await expect(page.getByRole('heading', { level: 1, name: 'Executive' })).toBeVisible({
      timeout: 20000,
    });
    await waitForKpisSettled(page);
    expect(await horizontalOverflow(page), 'overflow at 1440px').toBeLessThanOrEqual(1);

    await page.setViewportSize({ width: 390, height: 844 });
    await page.reload();
    await expect(page.getByRole('heading', { level: 1, name: 'Executive' })).toBeVisible({
      timeout: 20000,
    });
    await waitForKpisSettled(page);
    expect(await horizontalOverflow(page), 'overflow at 390px').toBeLessThanOrEqual(1);
    await expect(page.getByRole('heading', { level: 2 })).toHaveCount(4);

    // Language switch through the real header control, then a reload to prove
    // the preference persists and the surface renders in RTL Persian.
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.getByRole('button', { name: 'Language' }).click();
    await page.getByRole('menuitemradio', { name: 'فارسی' }).click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.locator('html')).toHaveAttribute('lang', 'fa');

    await page.reload();
    await expect(page).toHaveURL(new RegExp(`/org/${seed.orgId}/overview/executive$`));
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.locator('html')).toHaveAttribute('lang', 'fa');
    await expect(page.locator('h1')).toHaveCount(1);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(/[\u0600-\u06FF]/);
    await waitForKpisSettled(page);
    await expect(page.getByRole('heading', { level: 2 })).toHaveCount(4);
    for (const heading of await page.locator('h2').allTextContents()) {
      expect(heading, `fa section heading is localized: "${heading}"`).toMatch(/[\u0600-\u06FF]/);
      expect(heading, 'no raw dictionary key').not.toMatch(/^[a-z]+_/i);
    }
    expect(await kpiTiles(page).count()).toBeGreaterThanOrEqual(12);

    await page.setViewportSize({ width: 390, height: 844 });
    expect(await horizontalOverflow(page), 'fa overflow at 390px').toBeLessThanOrEqual(1);
  });
});
