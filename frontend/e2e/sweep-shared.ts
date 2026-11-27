// Shared harness for the browser sweep (Wave 3, Engineer #20).
//
// WHY THE SWEEP LOGS IN PER TEST (not via a reused storageState):
// The app's real session credential is a single-use, ROTATING refresh token held
// in an HttpOnly `dl.refresh` cookie scoped to `/api/v1/auth` (see
// src/DentalLab.Api/Identity/AuthCookies.cs and src/auth/session.tsx). `dl.session`
// in localStorage is only non-credential UI metadata (membership ids), never a
// token. A `context.storageState()` snapshot *does* capture both, but replaying it
// across many browser contexts is impossible by design: each context's boot
// silent-refresh ROTATES the cookie, so the second replay presents an already-used
// token and the server revokes the whole family (`Refresh` = "reuse revokes the
// family"). The honest, non-faked fix is to sign in through the real UI once per
// test — exactly what the other E2E specs do — instead of cloning one cookie.
//
// Each test therefore runs: addInitScript(dl.lang) → loginUI (session routes only)
// → sweepVisit(target). Assertions stay strict: ZERO console errors and ZERO raw
// i18n keys (plus RTL for fa). Everything else (failed API calls, overflowX, blank,
// sub-44px submit buttons) is captured as evidence and never weakened to pass.

import type { Page } from '@playwright/test';

export const FAKE_ID = '00000000-0000-0000-0000-000000000001';

export interface SweepResult {
  url: string;
  dir: string;
  textLen: number;
  overflowX: boolean;
  blank: boolean;
  consoleErrors: string[];
  /** 404 echoes expected on intentionally nonexistent detail ids (evidence only). */
  notFoundEchoes: string[];
  failedApi: string[];
  rawKeys: string[];
  smallSubmit: string[];
}

/** Detects i18n dictionary keys that leaked to the DOM un-translated. Emails,
 *  URLs, versions and decimals are stripped first; dotted camelCase tokens that
 *  carry a digit or are abbreviations are ignored. */
export function findRawKeys(text: string): string[] {
  const stripped = text
    .replace(/[\w.+-]+@[\w-]+\.[\w.]+/g, ' ') // emails
    .replace(/https?:\/\/\S+/g, ' ') // urls
    .replace(/\d+(\.\d+)+/g, ' '); // versions, decimals
  const hits = new Set<string>();
  const keyRe = /\b[a-z][a-zA-Z0-9]*(?:\.[a-zA-Z][a-zA-Z0-9]*)+/g;
  let m: RegExpExecArray | null;
  while ((m = keyRe.exec(stripped)) !== null) {
    const tok = m[0];
    if (/\d/.test(tok)) continue;
    if (/^(e\.g|i\.e|a\.m|p\.m)$/i.test(tok)) continue;
    hits.add(tok);
  }
  if (/\{\{\s*\w/.test(text)) hits.add('mustache-leftover {{...}}');
  return [...hits].slice(0, 20);
}

function screenshotSafe(route: string): string {
  const trimmed = route === '/' ? 'root' : route;
  return trimmed.replace(/^\/+/, '').replaceAll('/', '_').replace(/[^A-Za-z0-9_.-]/g, '_');
}

/**
 * Navigate to `target`, wait for the network to settle, and capture the
 * evidence the sweep reports on. Console errors and raw keys are returned for
 * the caller's strict assertions; the rest is logged + screenshotted.
 */
export async function sweepVisit(opts: {
  page: Page;
  area: string;
  lang: 'fa' | 'en';
  route: string;
  target: string;
  /**
   * Minimum body-text length to wait for before capturing evidence. Slow
   * viewports (mobile emulation) can snapshot the boot loading screen
   * otherwise; the wait never fails the visit, it just stops early capture.
   */
  waitForText?: number;
  /**
   * Detail routes are visited with a deliberately nonexistent id so every
   * permissioned page can be swept without seeding dozens of records. Chrome
   * logs each 404 response as a console error; that echo is expected evidence
   * for an honest not-found state, not a product defect, so those specific
   * messages are recorded separately instead of failing the strict gate.
   */
  allowNotFound?: boolean;
}): Promise<SweepResult> {
  const { page, area, lang, route, target, waitForText, allowNotFound } = opts;
  const consoleErrors: string[] = [];
  const failedApi: string[] = [];
  page.on('console', (msg) => {
    if (msg.type() === 'error') consoleErrors.push(msg.text().slice(0, 300));
  });
  page.on('response', (res) => {
    const url = res.url();
    if (url.includes('/api/') && res.status() >= 400) failedApi.push(`${res.status()} ${url.slice(0, 160)}`);
  });

  await page.goto(target, { waitUntil: 'domcontentloaded' });
  await page.waitForLoadState('networkidle', { timeout: 15000 }).catch(() => {});
  if (waitForText) {
    await page
      .waitForFunction((min) => document.body.innerText.trim().length >= min, waitForText, {
        timeout: 20000,
      })
      .catch(() => {});
  }

  const htmlDir = (await page.evaluate(() => document.documentElement.getAttribute('dir'))) ?? '';
  const bodyText = await page.locator('body').innerText().catch(() => '');
  const rawKeys = findRawKeys(bodyText);
  const overflowX = await page.evaluate(
    () => document.documentElement.scrollWidth > document.documentElement.clientWidth + 1,
  );
  const smallSubmit = await page.evaluate(() => {
    const btns = [...document.querySelectorAll('button[type="submit"]')].filter((b) => {
      const r = (b as HTMLElement).getBoundingClientRect();
      return r.width > 0 && r.height > 0;
    });
    return btns
      .filter((b) => (b as HTMLElement).getBoundingClientRect().height < 44)
      .map((b) => `${(b.textContent ?? '').trim().slice(0, 40)} h=${Math.round((b as HTMLElement).getBoundingClientRect().height)}`);
  });
  const blank = bodyText.trim().length < 20;

  // A nonexistent-id detail route legitimately produces 404 responses; Chrome
  // echoes each as a console error. Those specific messages are evidence, not
  // defects, so they are split out — every other console error stays fatal.
  const notFoundEchoes = allowNotFound
    ? consoleErrors.filter((e) => /Failed to load resource.*404|404 \(Not Found\)/.test(e))
    : [];
  const fatalConsoleErrors = consoleErrors.filter((e) => !notFoundEchoes.includes(e));

  console.log(
    `[sweep:${area}] ${route} [${lang}] url=${page.url()} dir=${htmlDir} ` +
      `textLen=${bodyText.trim().length} overflowX=${overflowX} blank=${blank} ` +
      `failedApi=${JSON.stringify(failedApi.slice(0, 10))} smallSubmit=${JSON.stringify(smallSubmit.slice(0, 5))}`,
  );

  try {
    await page.screenshot({
      path: `screenshots/sweep/${area}/${lang}/${screenshotSafe(route)}.png`,
      fullPage: false,
    });
  } catch (err) {
    console.log(`[sweep:${area}] screenshot failed for ${route}: ${String(err)}`);
  }

  return {
    url: page.url(),
    dir: htmlDir,
    textLen: bodyText.trim().length,
    overflowX,
    blank,
    consoleErrors: fatalConsoleErrors,
    notFoundEchoes,
    failedApi,
    rawKeys,
    smallSubmit,
  };
}
