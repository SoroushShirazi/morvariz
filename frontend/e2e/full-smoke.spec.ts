// FULL AUTHENTICATED ROUTE SMOKE
// ==============================
// Seeds one org through the real API, signs in once through the real form, then
// opens every non-parameterized route mounted under `/org/:orgId` in App.tsx.
//
// Per route, collected into ONE test per route (a failure never hides the rest):
//   - no uncaught pageerror,
//   - no console error (benign browser/offline noise is filtered below),
//   - documentElement.scrollWidth <= window.innerWidth + 1 (no horizontal overflow),
//   - a real page inside #main-content (visible heading or page landmark, never
//     the route error boundary and never a blank shell),
//   - one 1440x900 screenshot under test-results/full-smoke/.
// A second pass repeats the same checks at 390x844 over six key routes.
//
// PARAMETERIZED ROUTES (not covered here): they need a real clinic/case/asset/
// workflow id, which a fresh org has none of. The focused specs that seed those
// fixtures cover them; the skipped patterns are listed at the bottom.
//
// AUTH MODEL NOTE: the access token lives in memory only and the refresh token
// is an HttpOnly cookie that ROTATES on every refresh; reusing a rotated token
// revokes the whole family (see docs on the refresh endpoint). Rebuilding
// storageState per test would therefore lock the suite out mid-sweep. One
// browser context is kept for the whole file, so every boot refresh rotates the
// cookie inside the same context and later routes inherit the live session.

import path from 'node:path';
import { mkdir } from 'node:fs/promises';
import type { BrowserContext, Page } from '@playwright/test';
import { expect, test } from './error-telemetry';
import { loginUI, seedOrg } from './helpers';

// A slow lazy chunk plus the bounded surface poll can legitimately approach the
// default 60s per-test budget; give each route room to report its own failures.
test.setTimeout(120_000);

const DESKTOP_VIEWPORT = { width: 1440, height: 900 } as const;
const MOBILE_VIEWPORT = { width: 390, height: 844 } as const;
const SHOT_DIR = path.join('test-results', 'full-smoke');
const MOBILE_KEYS = ['home', 'cases', 'queue', 'finance', 'studio', 'account'] as const;

interface OrgRoute {
  /** Path relative to `/org/:orgId`; '' is the workspace home. */
  path: string;
  /** Unique, filename-safe label used in test titles and screenshots. */
  label: string;
}

interface ViewportPreset {
  name: 'desktop' | 'mobile';
  size: { width: number; height: number };
}

const DESKTOP: ViewportPreset = { name: 'desktop', size: DESKTOP_VIEWPORT };
const MOBILE: ViewportPreset = { name: 'mobile', size: MOBILE_VIEWPORT };

// Every non-parameterized child route of `/org/:orgId` in App.tsx (64 routes).
// Keep this list in sync with the router.
const ORG_ROUTES: OrgRoute[] = [
  { path: '', label: 'home' },
  { path: 'members', label: 'members' },
  { path: 'account', label: 'account' },
  { path: 'clinics', label: 'clinics' },
  { path: 'customer-accounts', label: 'customer-accounts' },
  { path: 'catalog', label: 'catalog' },
  { path: 'cases', label: 'cases' },
  { path: 'intake', label: 'intake' },
  { path: 'workflow', label: 'workflow' },
  { path: 'queue', label: 'queue' },
  { path: 'production', label: 'production' },
  { path: 'control-tower', label: 'control-tower' },
  { path: 'scheduling', label: 'scheduling' },
  { path: 'cadcam', label: 'cadcam' },
  { path: 'copilot', label: 'copilot' },
  { path: 'shipments', label: 'shipments' },
  { path: 'procurement', label: 'procurement' },
  { path: 'finance', label: 'finance' },
  { path: 'reports', label: 'reports' },
  { path: 'exceptions', label: 'exceptions' },
  { path: 'quality', label: 'quality' },
  { path: 'desk', label: 'desk' },
  { path: 'release', label: 'release' },
  { path: 'imports', label: 'imports' },
  { path: 'assets', label: 'assets' },
  { path: 'documents', label: 'documents' },
  { path: 'forecasting', label: 'forecasting' },
  { path: 'notifications', label: 'notifications' },
  { path: 'work', label: 'work' },
  { path: 'overview', label: 'overview' },
  { path: 'overview/executive', label: 'overview-executive' },
  { path: 'ops', label: 'ops' },
  { path: 'price-lists', label: 'price-lists' },
  { path: 'commercial', label: 'commercial' },
  { path: 'branding', label: 'branding' },
  { path: 'customer-success', label: 'customer-success' },
  { path: 'inventory', label: 'inventory' },
  { path: 'inventory-center', label: 'inventory-center' },
  { path: 'execution-center', label: 'execution-center' },
  { path: 'equipment', label: 'equipment' },
  { path: 'equipment-center', label: 'equipment-center' },
  { path: 'knowledge', label: 'knowledge' },
  { path: 'knowledge-assistant', label: 'knowledge-assistant' },
  { path: 'automations', label: 'automations' },
  { path: 'integrations', label: 'integrations' },
  { path: 'quality-center', label: 'quality-center' },
  { path: 'quality-intelligence', label: 'quality-intelligence' },
  { path: 'enterprise', label: 'enterprise' },
  { path: 'academy', label: 'academy' },
  { path: 'analytics', label: 'analytics' },
  { path: 'partners', label: 'partners' },
  { path: 'subscription', label: 'subscription' },
  { path: 'roles', label: 'roles' },
  { path: 'invitations', label: 'invitations' },
  { path: 'branches', label: 'branches' },
  { path: 'audit', label: 'audit' },
  { path: 'records', label: 'records' },
  { path: 'studio', label: 'studio' },
  { path: 'reviews/new', label: 'reviews-new' },
  { path: 'org-structure', label: 'org-structure' },
  { path: 'workflows', label: 'workflows' },
  { path: 'tasks', label: 'tasks' },
  { path: 'onboarding', label: 'onboarding' },
  { path: 'search', label: 'search' },
];

const MOBILE_ROUTES: OrgRoute[] = MOBILE_KEYS.map((label) => {
  const route = ORG_ROUTES.find((candidate) => candidate.label === label);
  if (!route) throw new Error(`Mobile key route "${label}" is missing from ORG_ROUTES.`);
  return route;
});

interface CapturedErrors {
  pageerrors: string[];
  consoleErrors: string[];
}

interface SurfaceState {
  ok: boolean;
  reason: string;
}

let context: BrowserContext | null = null;
let sharedPage: Page | null = null;
let orgId = '';
let capture: CapturedErrors | null = null;

/**
 * Browser-console noise that is not a product failure. Everything else fails.
 * 4xx resource messages are expected on a brand-new org (permission gates,
 * optional modules, empty file lookups); a 5xx still fails. External CDN
 * fetches are known-offline by design (see playwright.config.ts).
 */
function isBenignConsoleError(text: string, location: string): boolean {
  if (
    /Failed to load resource: the server responded with a status of (401|403|404|409|422|429)\b/i.test(
      text,
    )
  ) {
    return true;
  }
  if (/net::ERR_ABORTED\b/i.test(text)) return true;
  if (/ResizeObserver loop (limit exceeded|completed with undelivered notifications)/i.test(text)) {
    return true;
  }
  if (/WebGL|THREE\.WebGLRenderer|context lost|SwiftShader|GPU stall/i.test(text)) return true;
  if (/favicon|Download the React DevTools/i.test(text)) return true;

  const local = /^https?:\/\/(127\.0\.0\.1|localhost)([:/]|$)/i.test(location);
  if (
    !local &&
    location.length > 0 &&
    /Failed to load resource|net::ERR_|CORS|Content Security Policy/i.test(text)
  ) {
    return true;
  }
  return false;
}

function messageOf(error: unknown): string {
  if (error instanceof Error) return error.stack ?? error.message;
  return String(error);
}

function titlePath(route: OrgRoute): string {
  return route.path ? `/org/:orgId/${route.path}` : '/org/:orgId (home)';
}

async function readSurface(page: Page): Promise<SurfaceState> {
  try {
    return await page.evaluate<SurfaceState>(() => {
      const main = document.getElementById('main-content');
      if (!main) return { ok: false, reason: 'no #main-content landmark' };

      const mainRect = main.getBoundingClientRect();
      if (mainRect.width < 1 || mainRect.height < 1) {
        return { ok: false, reason: '#main-content has no layout box' };
      }

      const text = (main.textContent ?? '').replace(/\s+/g, ' ').trim();

      // The RouteErrorBoundary owns an alert whose heading is the generic
      // "Something went wrong" copy. Page-level ErrorBox alerts have no <h1>,
      // so a recoverable panel error is evidence, not a failed surface.
      const boundaryCopy =
        /Something went wrong\. Try again\.|مشکلی پیش آمد|حدثت مشكلة|Etwas ist schiefgelaufen/;
      const boundary = Array.from(main.querySelectorAll('[role="alert"]')).some((alert) => {
        const heading = alert.querySelector('h1');
        return !!heading && boundaryCopy.test(heading.textContent ?? '');
      });
      if (boundary) {
        return { ok: false, reason: 'route error boundary is showing' };
      }

      const visible = (element: Element): boolean => {
        const rect = element.getBoundingClientRect();
        if (rect.width < 1 || rect.height < 1) return false;
        const style = getComputedStyle(element);
        return style.display !== 'none' && style.visibility !== 'hidden';
      };

      const headings = Array.from(
        main.querySelectorAll('h1, h2, h3, [role="heading"]'),
      ).filter(visible);
      if (headings.length > 0) return { ok: true, reason: 'heading visible' };

      // Some surfaces are intentionally heading-light (dashboard canvas,
      // empty setup stage); a visible page landmark with real copy is honest.
      const landmarks = Array.from(
        main.querySelectorAll(
          'section, article, table, form, canvas, [role="region"], [role="tablist"], [role="table"]',
        ),
      ).filter(visible);
      if (landmarks.length > 0 && text.length >= 24) {
        return { ok: true, reason: 'page landmark visible' };
      }

      return {
        ok: false,
        reason:
          text.length < 24
            ? `main content is still empty (${text.length} chars)`
            : 'no visible heading or page landmark',
      };
    });
  } catch (error) {
    return { ok: false, reason: `surface read failed: ${messageOf(error)}` };
  }
}

/**
 * Polls for the page body instead of demanding one fixed heading: pages own
 * their copy, but every real surface must expose a heading or a page landmark.
 *
 * "No #main-content yet" is NOT a failure: the session boot renders its own
 * <main> while the silent refresh settles, so keep polling. Only the route
 * error boundary (which cannot recover by itself) and a redirect out of the
 * workspace end the wait early.
 */
async function waitForSurface(page: Page): Promise<string | null> {
  const deadline = Date.now() + 20_000;
  let reason = 'page never rendered';
  while (Date.now() < deadline) {
    try {
      const pathname = new URL(page.url()).pathname;
      if (!pathname.startsWith('/org/')) return `left the workspace (now ${pathname})`;
    } catch {
      /* keep polling; the URL can be transient during a client redirect */
    }

    const state = await readSurface(page);
    if (state.ok) return null;
    reason = state.reason;
    if (reason === 'route error boundary is showing') return reason;
    await page.waitForTimeout(250);
  }
  return reason;
}

/** Waits briefly for late data/layout, then returns the persisted overflow. */
async function measureOverflow(page: Page): Promise<{
  scrollWidth: number;
  innerWidth: number;
  delta: number;
}> {
  const read = async (): Promise<{ scrollWidth: number; innerWidth: number }> => {
    try {
      return await page.evaluate(() => ({
        scrollWidth: document.documentElement.scrollWidth,
        innerWidth: window.innerWidth,
      }));
    } catch {
      return { scrollWidth: 0, innerWidth: 0 };
    }
  };

  let measured = await read();
  for (let attempt = 0; attempt < 12 && measured.scrollWidth - measured.innerWidth > 1; attempt += 1) {
    await page.waitForTimeout(250);
    measured = await read();
  }
  return { ...measured, delta: measured.scrollWidth - measured.innerWidth };
}

/**
 * Opens one route and returns every failure it produced, so a single test can
 * report all of them together. The screenshot is always captured, including
 * for a broken route (evidence matters most there).
 */
async function openRoute(preset: ViewportPreset, route: OrgRoute): Promise<string[]> {
  if (!sharedPage || !orgId) {
    throw new Error('Shared authenticated page is unavailable (beforeAll did not complete).');
  }
  const page = sharedPage;
  const failures: string[] = [];
  capture = { pageerrors: [], consoleErrors: [] };

  await page.setViewportSize(preset.size);
  const url = `/org/${orgId}${route.path ? `/${route.path}` : ''}`;

  try {
    const response = await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 30_000 });
    if (!response) failures.push('navigation produced no response');
    else if (response.status() >= 400) failures.push(`navigation HTTP ${response.status()}`);
  } catch (error) {
    failures.push(`navigation failed: ${messageOf(error)}`);
  }

  // "Network idle-ish": background pollers may keep the connection busy, so
  // this is a bounded settle rather than a gate. The surface poll below still
  // waits for the lazy route chunk and its first data render.
  await page.waitForLoadState('networkidle', { timeout: 15_000 }).catch(() => {});
  await page.waitForTimeout(300);

  try {
    const pathname = new URL(page.url()).pathname;
    if (!pathname.startsWith(`/org/${orgId}`)) {
      failures.push(`left the workspace (now ${pathname}); expected ${url}`);
    }
  } catch {
    failures.push(`unreadable page URL: ${page.url()}`);
  }

  const surfaceProblem = await waitForSurface(page);
  if (surfaceProblem) failures.push(`blank/failed surface: ${surfaceProblem}`);

  const overflow = await measureOverflow(page);
  if (overflow.delta > 1) {
    failures.push(
      `horizontal overflow: scrollWidth ${overflow.scrollWidth} > innerWidth ${overflow.innerWidth}`,
    );
  }

  try {
    await page.screenshot({
      path: path.join(SHOT_DIR, `${preset.name}-${route.label}.png`),
      animations: 'disabled',
    });
  } catch (error) {
    failures.push(`screenshot failed: ${messageOf(error)}`);
  }

  // Let the last frame settle so late runtime errors land in this route's test.
  await page.waitForTimeout(200);
  const captured = capture;
  capture = null;
  if (captured?.pageerrors.length) {
    failures.push(`uncaught pageerror:\n${captured.pageerrors.join('\n---\n')}`);
  }
  if (captured?.consoleErrors.length) {
    failures.push(`console error:\n${captured.consoleErrors.join('\n---\n')}`);
  }

  return failures;
}

test.beforeAll(async ({ browser, request }) => {
  const seed = await seedOrg(request, `full-smoke-${Date.now()}`);
  orgId = seed.orgId;
  await mkdir(SHOT_DIR, { recursive: true });

  const baseURL =
    test.info().project.use.baseURL ??
    process.env.E2E_WEB_URL ??
    'http://127.0.0.1:5173';

  context = await browser.newContext({
    baseURL,
    viewport: DESKTOP_VIEWPORT,
    colorScheme: 'light',
    reducedMotion: 'reduce',
    locale: 'en-US',
  });
  await context.addInitScript(() => {
    try {
      localStorage.setItem('dl.lang', 'en');
    } catch {
      /* storage can be unavailable on about:blank; every real page retries */
    }
  });

  const page = await context.newPage();
  sharedPage = page;

  page.on('pageerror', (error) => {
    capture?.pageerrors.push(messageOf(error).slice(0, 2000));
  });
  page.on('console', (message) => {
    if (message.type() !== 'error') return;
    const text = message.text();
    const location = message.location()?.url ?? '';
    if (isBenignConsoleError(text, location)) return;
    capture?.consoleErrors.push(
      `${text.slice(0, 500)}${location ? ` (${location.slice(0, 200)})` : ''}`,
    );
  });

  // The real UI login: register → confirm → sign in with the seeded password.
  // Full-suite bursts are handled inside loginUI's bounded 429 retry.
  await loginUI(page, seed.email, seed.password);
  await page.waitForURL(new RegExp(`/org/${orgId}(/|$)`), { timeout: 20_000 });
  await expect(page.getByRole('heading', { level: 1 }).first()).toBeVisible({ timeout: 20_000 });
});

test.afterAll(async () => {
  capture = null;
  sharedPage = null;
  await context?.close();
  context = null;
});

test.describe('authenticated workspace routes · desktop 1440x900', () => {
  for (const route of ORG_ROUTES) {
    test(`${route.label} (${titlePath(route)}) renders clean`, async () => {
      const failures = await openRoute(DESKTOP, route);
      expect(
        failures,
        `route ${route.path || '(home)'} [${route.label}] failures:\n${failures.join('\n')}`,
      ).toEqual([]);
    });
  }
});

test.describe('authenticated workspace routes · mobile 390x844', () => {
  for (const route of MOBILE_ROUTES) {
    test(`${route.label} (${titlePath(route)}) fits mobile`, async () => {
      const failures = await openRoute(MOBILE, route);
      expect(
        failures,
        `mobile route ${route.path || '(home)'} [${route.label}] failures:\n${failures.join('\n')}`,
      ).toEqual([]);
    });
  }
});

// Parameterized children of `/org/:orgId` that require a seeded real id and are
// covered by their focused specs instead:
//   clinics/:clinicId, customer-accounts/:accountId, catalog/:itemId,
//   cases/:caseId, cases/:caseId/presentation, cases/:caseId/chart,
//   cases/:caseId/job-pack, intake/:caseId, scheduling/:planId,
//   documents/:documentId, equipment-center/:equipmentId, automations/:automationId,
//   design/:caseId, assets/:assetId/intelligence, cases/:caseId/measure/:assetId,
//   assets/:assetId/compare, reviews/:sessionId, org-structure/:unitId,
//   workflows/:definitionId, workflow-instances/:instanceId.
// `/portal*` is the clinic-audience shell and `/orgs/new` is memberless
// onboarding; both need a different principal, so they are out of this sweep.
