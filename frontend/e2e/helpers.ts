/**
 * E2E SETUP — VERIFIED ISOLATED DATABASE (FAIL CLOSED)
 * ====================================================
 * Every helper here seeds the REAL API, so the suite refuses to run unless the
 * API is certifiably on the dedicated E2E database. The gate lives in
 * `frontend/scripts/e2e-db-guard.mjs` (also wired as Playwright `globalSetup`)
 * and requires BOTH:
 *
 *   E2E_DB_NAME  set and matching ^DentalLabOs_Test_E2E(_|$) (case-insensitive)
 *                (e.g. DentalLabOs_Test_E2E or DentalLabOs_Test_E2E_<tag>),
 *   AND the database the API process actually uses equals that value.
 *
 * Exact commands (repo root = "Dental Lab Management"):
 *
 *   # 1. dedicated DB (create only if missing, then migrate) — never Dev/Test
 *   powershell -ExecutionPolicy Bypass -File scripts/setup-e2e-db.ps1
 *
 *   # 2. start API + web on conflict-free ports; the API uses DentalLabOs_Test_E2E
 *   powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
 *
 *   # 3. in the shell that runs Playwright
 *   $env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'      # or DentalLabOs_Test_E2E_<tag>
 *   $env:E2E_API_URL = 'http://127.0.0.1:5299/api/v1'
 *   $env:E2E_WEB_URL = 'http://127.0.0.1:5290'
 *
 *   # 4. prove the guard (prints "verified isolated database — safe to run")
 *   cd frontend
 *   node scripts/e2e-db-guard.mjs
 *
 *   # 5. run the suite (globalSetup re-runs the same gate first)
 *   npx playwright test --project=desktop-1280
 *
 * A missing or mismatched E2E_DB_NAME aborts BEFORE any test with the expected
 * variable, the convention, and the observed database in the message. There is
 * no fallback: the old implicit default (E2E_API_URL → :5199, the installed app
 * on DentalLabOs_Dev) is exactly what this gate must reject.
 *
 * CLEANUP SCOPING: this file performs no implicit DB cleanup. Any future cleanup
 * MUST take its target from `verifiedE2eDatabaseName()` below — never from a
 * default, a literal, or the raw env var — so it can only touch the database
 * this guard approved.
 *
 * No mocks: register → confirm (dev-inbox written by the API) → login → org.
 * Mirrors the documented first-org flow.
 */

import { mkdir, readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import type { APIRequestContext, Locator, Page } from '@playwright/test';
import { assertIsolatedE2eDatabase, expectedE2eDatabaseName } from '../scripts/e2e-db-guard.mjs';

const API = (process.env.E2E_API_URL ?? 'http://127.0.0.1:5199/api/v1');

let verifiedDatabase: Promise<string> | null = null;

/**
 * Fail-closed guard: proves the API behind `E2E_API_URL` runs in Development and
 * is connected to exactly the database named by `E2E_DB_NAME`. Cached per worker
 * process so a suite run pays for the check once; a failure is never cached, so
 * the next call re-verifies instead of quietly proceeding.
 */
export function ensureE2eDatabase(): Promise<string> {
  verifiedDatabase ??= assertIsolatedE2eDatabase({ apiBaseUrl: API })
    .then((evidence) => evidence.expected)
    .catch((error) => {
      verifiedDatabase = null;
      throw error;
    });
  return verifiedDatabase;
}

/**
 * The ONLY allowed source of a database name for cleanup/maintenance work.
 * Returns the name that was verified against the live API and re-checks that
 * `E2E_DB_NAME` was not mutated after verification, so a later cleanup can
 * never be redirected at another database by a changed environment.
 */
export async function verifiedE2eDatabaseName(): Promise<string> {
  const verified = await ensureE2eDatabase();
  const declared = expectedE2eDatabaseName();
  if (declared.toLowerCase() !== verified.toLowerCase()) {
    throw new Error(
      `E2E_DB_NAME changed after verification ("${verified}" → "${declared}"). ` +
        'Refusing: cleanup must target only the database the guard verified.',
    );
  }
  return verified;
}

async function ensureInboxDir(directory: string): Promise<string> {
  await mkdir(directory, { recursive: true });
  return directory;
}

let inboxDirPromise: Promise<string> | undefined;

/**
 * Directory the running API writes dev email/SMS tokens to.
 *
 * `E2E_INBOX_DIR` is the explicit override (use an absolute path). Without it we
 * ask the Development-only `GET /dev/inbox` endpoint, which reports the host's
 * real path — bin/Debug, bin/Release, a published folder, or the installed app
 * — so no `%LOCALAPPDATA%\Programs\...` copy or manual junction is needed.
 * The directory is created on demand by the API and by this helper.
 */
export function getInboxDir(request: APIRequestContext): Promise<string> {
  const override = process.env.E2E_INBOX_DIR;
  if (override) return ensureInboxDir(path.resolve(override));

  inboxDirPromise ??= (async () => {
    const response = await request.get(`${API}/dev/inbox`);
    if (!response.ok()) {
      throw new Error(
        `GET ${API}/dev/inbox → ${response.status()}; cannot locate the API dev inbox. ` +
          'Run the current API build (Development, DevTools enabled) or set E2E_INBOX_DIR.',
      );
    }
    const body = (await response.json()) as { directory?: string };
    if (!body.directory) throw new Error(`GET ${API}/dev/inbox returned no directory.`);
    return ensureInboxDir(body.directory);
  })().catch((error) => {
    // Never cache a failure: the next test gets a fresh resolution attempt.
    inboxDirPromise = undefined;
    throw error;
  });

  return inboxDirPromise;
}

async function post(request: APIRequestContext, url: string, body: unknown) {
  // Narrowly-scoped setup reliability: the API rate-limits auth endpoints per
  // IP (120/min fixed window). A full E2E suite seeds ~170 isolated accounts
  // back-to-back from the same loopback IP, so bursts can legitimately trip
  // 429 during SEEDING ONLY. Retry the setup call with short, capped waits
  // (5s/10s/20s — never the full 60s Retry-After, which would always exceed
  // the 60s per-test timeout and turn a recoverable burst into a timeout).
  // Only 429 retries (max 3); any other status still throws immediately, and
  // exhausted retries throw the last 429 — never masking a product failure.
  const waitsMs = [5000, 10000, 20000];
  let attempt = 0;
  for (;;) {
    const response = await request.post(`${API}${url}`, { data: body });
    const text = await response.text();
    if (response.status() === 429 && attempt < waitsMs.length) {
      const waitMs = waitsMs[attempt];
      attempt += 1;
      console.log(`[e2e-setup] 429 on POST ${url} (attempt ${attempt}/3), waiting ${waitMs}ms`);
      await new Promise((r) => setTimeout(r, waitMs));
      continue;
    }
    if (!response.ok()) {
      throw new Error(`POST ${url} → ${response.status()}: ${text.slice(0, 300)}`);
    }
    return (text ? JSON.parse(text) : {}) as Record<string, unknown>;
  }
}

/**
 * Org-scoped login with the same bounded 429 retry as {@link post}.
 *
 * Dozens of specs acquire org tokens directly (`tokenFor` helpers); without a
 * retry a full-suite burst trips the per-IP `auth-login` window (120/min) and
 * the test dies on `undefined.tokens` instead of the product behavior under
 * test. Returns the full parsed login body spread with response-shaped
 * `ok()` / `json()` shims, so every existing call-site idiom keeps working
 * unchanged (`body.tokens…`, `login.ok()`, `await login.json()`).
 * Any non-429 failure throws immediately — never masked, never retried.
 */
export async function loginWithRetry(
  request: APIRequestContext,
  data: Record<string, unknown>,
): Promise<{ ok: () => boolean; json: () => Promise<any> } & Record<string, any>> {
  const waitsMs = [5000, 10000, 20000];
  let attempt = 0;
  for (;;) {
    const response = await request.post(`${API}/auth/login`, { data });
    if (response.status() === 429 && attempt < waitsMs.length) {
      const waitMs = waitsMs[attempt];
      attempt += 1;
      console.log(`[e2e-setup] 429 on POST /auth/login (attempt ${attempt}/3), waiting ${waitMs}ms`);
      await new Promise((r) => setTimeout(r, waitMs));
      continue;
    }
    if (!response.ok()) {
      const text = await response.text();
      throw new Error(`POST /auth/login → ${response.status()}: ${text.slice(0, 300)}`);
    }
    const body = (await response.json()) as Record<string, any>;
    if (!body?.tokens?.accessToken) throw new Error('POST /auth/login → 200 without tokens');
    return { ...body, ok: () => true, json: async () => body };
  }
}

/**
 * Latest token for a prefix from the dev file inbox. Delivery is async now
 * (broker + worker poll), so this polls with a bounded deadline instead of a
 * single read: 30s cap, 250ms steps — far above the dev poll interval, far
 * below the 60s per-test timeout. Same error shape on timeout.
 */
const inboxDeadlineMs = Number(process.env.E2E_INBOX_TIMEOUT_MS ?? 30000);

async function tokenFromInbox(
  request: APIRequestContext,
  prefix: string,
): Promise<{ file: string; token: string }> {
  const inbox = await getInboxDir(request);
  const deadline = Date.now() + inboxDeadlineMs;
  for (;;) {
    const files = (await readdir(inbox)).filter((f) => f.startsWith(prefix)).sort();
    if (files.length > 0) {
      const file = files[files.length - 1];
      const text = await readFile(path.join(inbox, file), 'utf8');
      const match = /Token: (\S+)/.exec(text);
      if (!match) throw new Error(`No token in ${file}`);
      return { file, token: match[1] };
    }
    if (Date.now() >= deadline) throw new Error(`No dev-inbox file for ${prefix} in ${inbox}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}

/** Latest file for a prefix from the dev inbox, polling because delivery is
 *  async (broker + worker). Used by tests that need the raw invite body. */
export async function waitForInboxFile(
  request: APIRequestContext,
  prefix: string,
): Promise<{ file: string; text: string }> {
  return waitForInboxFileMatching(request, (name, text) =>
    name.startsWith(prefix) ? text : null);
}

/** Polls the dev inbox until a file's body matches; returns the first match.
 *  Needed because token delivery is asynchronous (broker + worker poll) and
 *  concurrent tests share the inbox. */
export async function waitForInboxFileMatching(
  request: APIRequestContext,
  match: (name: string, text: string) => string | null,
): Promise<{ file: string; text: string }> {
  const inbox = await getInboxDir(request);
  const deadline = Date.now() + inboxDeadlineMs;
  for (;;) {
    const files = (await readdir(inbox)).sort();
    for (const file of files) {
      const text = await readFile(path.join(inbox, file), 'utf8');
      const hit = match(file, text);
      if (hit !== null) return { file, text: hit };
    }
    if (Date.now() >= deadline) throw new Error(`No matching dev-inbox file in ${inbox}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}

/** Latest email-OTP code for an address from the dev file inbox. Mirrors the
 *  server-side safe-name transform in FileEmailInbox (lowercase alphanumerics,
 *  max 80 chars) so the lookup matches the written file exactly. Polls like
 *  {@link tokenFromInbox}: delivery is async (broker + worker poll). */
export async function emailCodeFromInbox(request: APIRequestContext, email: string): Promise<string> {
  const inbox = await getInboxDir(request);
  const safe = email.toLowerCase().replace(/[^a-z0-9]/g, '').slice(0, 80);
  const deadline = Date.now() + inboxDeadlineMs;
  for (;;) {
    const files = (await readdir(inbox)).filter((f) => f === `emailotp-${safe}.txt`);
    if (files.length > 0) {
      const text = await readFile(path.join(inbox, files[0]), 'utf8');
      const match = /Code: (\d{4,10})/.exec(text);
      if (!match) throw new Error(`No code in ${files[0]}`);
      return match[1];
    }
    if (Date.now() >= deadline) throw new Error(`No email-otp file for ${email} in ${inbox}`);
    await new Promise((r) => setTimeout(r, 250));
  }
}

export interface SeededOrg {
  email: string;
  password: string;
  orgId: string;
  userId: string;
}

export async function seedOrg(
  request: APIRequestContext,
  suffix: string,
): Promise<SeededOrg> {
  // Fail closed BEFORE the first write: globalSetup already ran this gate, but a
  // direct helper import (seed script, single spec with --no-deps) must not skip it.
  await ensureE2eDatabase();
  // Batch73 T1: run-tag namespacing (E2E_RUN_TAG from run-e2e.ps1 -Tag).
  // Fixtures from different runs never share identities. The tag is APPENDED
  // (never prepended) so existing startsWith('e2e-<suffix>') matches in specs
  // keep working unchanged.
  const tag = process.env.E2E_RUN_TAG;
  const effective = tag ? `${suffix}-${tag}-${Date.now()}` : suffix;
  const email = `e2e-${effective}@lab.test`;
  const user = `e2e-${effective}`;
  const password = 'E2eStr0ngPass1!';
  const registered = await post(request, '/auth/register', { userName: user, email, password });
  const userId = registered.userId as string;
  const confirm = await tokenFromInbox(request, `confirm-${userId.replace(/-/g, '')}`);
  await post(request, '/auth/email/confirm', { userId, token: confirm.token });
  const login = await post(request, '/auth/login', { userOrEmail: user, password });
  const memberless = (login.tokens as { accessToken: string }).accessToken;
  const created = await (
    await request.post(`${API}/orgs`, {
      data: { legalName: `E2E Lab ${effective}`, timeZone: 'UTC' },
      headers: { Authorization: `Bearer ${memberless}` },
    })
  ).json() as Record<string, unknown>;
  return { email, password, orgId: created.orgId as string, userId };
}

/**
 * Shared UI login with bounded 429-aware retry (replaces the per-spec
 * `loginUI` duplicates).
 *
 * Fills the language-independent form fields, submits, and waits for the
 * workspace redirect. Full-suite bursts can trip the per-IP `auth-login`
 * window (120/min) exactly as with API logins: if the redirect times out AND
 * the login form shows the localized rate-limit message, waits 5s/10s/20s and
 * retries (max 3 attempts). Any other outcome — wrong credentials, a product
 * regression, a missing redirect — throws immediately, never masked.
 */
export async function loginUI(page: Page, email: string, password: string): Promise<void> {
  const rateLimited =
    /Too many requests|درخواست‌ها بیش از حد مجاز است|عدد كبير من الطلبات|Zu viele Anfragen/;
  const waitsMs = [5000, 10000, 20000];
  let attempt = 0;
  for (;;) {
    await page.goto('/login');
    await page.locator('form input[autocomplete="username"]').fill(email);
    await page.locator('form input[type="password"]').fill(password);
    await page
      .locator('form', { has: page.locator('input[type="password"]') })
      .locator('button[type="submit"]')
      .click();
    try {
      await page.waitForURL(/\/(orgs\/new|gate|org\/|portal)/, { timeout: 15000 });
      return;
    } catch (err) {
      const limited = await page
        .getByRole('alert')
        .getByText(rateLimited)
        .count()
        .catch(() => 0);
      if (limited > 0 && attempt < waitsMs.length) {
        const waitMs = waitsMs[attempt];
        attempt += 1;
        console.log(`[e2e-setup] login UI rate-limited (attempt ${attempt}/3), waiting ${waitMs}ms`);
        await new Promise((r) => setTimeout(r, waitMs));
        continue;
      }
      throw err;
    }
  }
}

/**
 * Reload with session recovery for persistence assertions.
 *
 * A loaded suite occasionally drops the session on reload (the auth gate
 * returns to /login instead of restoring the page). To tell a dropped
 * session from a still-booting page, wait for network quiescence first and
 * *then* read the URL: if the gate redirected to /login, sign back in and
 * return to the exact pre-reload URL. The persistence assertion stays
 * meaningful because the restored state must come from the URL/server,
 * never from page memory. The capped wait keeps the happy path as fast as
 * the boot actually is.
 */
export async function reloadWithSession(page: Page, login: () => Promise<void>): Promise<void> {
  const url = page.url();
  await page.reload();
  await page.waitForLoadState('networkidle', { timeout: 20000 }).catch(() => {});
  if (new URL(page.url()).pathname === '/login') {
    await login();
    await page.goto(url);
  }
}

/** Record an approved quality release (inspection -> observation -> review ->
 *  release request -> approve). Physical shipment creation/dispatch requires
 *  this chain on the server, so journey specs that complete a case and ship it
 *  must record the same evidence a real user does. */
export async function pickDate(page: Page, trigger: Locator, iso: string): Promise<void> {
  await trigger.click();
  const panel = page
    .locator('[role="dialog"]')
    .filter({ has: page.locator('button[data-date]') })
    .last();
  await panel.waitFor({ state: 'visible', timeout: 15000 });
  const target = panel.locator(`button[data-date="${iso}"]`);
  for (let i = 0; i < 240 && (await target.count()) === 0; i += 1) {
    const dates = await panel.locator('button[data-date]').evaluateAll((els) =>
      els.map((el) => el.getAttribute('data-date') ?? '').filter(Boolean),
    );
    if (dates.length === 0) throw new Error('Date picker has no day cells.');
    const sorted = [...dates].sort();
    const first = sorted[0];
    const last = sorted[sorted.length - 1];
    const nav = panel.locator(':scope > div').first().getByRole('button');
    if (iso < first) await nav.first().click();
    else if (iso > last) await nav.last().click();
    else break;
  }
  await target.first().click();
}

export async function approveQualityRelease(
  request: APIRequestContext,
  auth: Record<string, string>,
  orgId: string,
  caseId: string,
): Promise<void> {
  const post = async (url: string, data: unknown): Promise<Record<string, unknown>> => {
    const res = await request.post(`${API}${url}`, {
      headers: { ...auth, 'Content-Type': 'application/json' },
      data: JSON.stringify(data),
    });
    if (!res.ok()) throw new Error(`POST ${url} -> ${res.status()}: ${(await res.text()).slice(0, 300)}`);
    const text = await res.text();
    return text ? (JSON.parse(text) as Record<string, unknown>) : {};
  };
  const designPng = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==',
    'base64',
  );
  const uploaded = await request.post(`${API}/orgs/${orgId}/files?caseId=${caseId}`, {
    headers: auth,
    multipart: { file: { name: 'design.png', mimeType: 'image/png', buffer: designPng } },
  });
  if (uploaded.status() !== 201) {
    throw new Error(`Design upload -> ${uploaded.status()}: ${(await uploaded.text()).slice(0, 300)}`);
  }
  const assetId = String(((await uploaded.json()) as { assetId: string }).assetId);
  await post(`/cases/${caseId}/approvals`, {
    assetId, decision: 'Approved', reason: 'E2E design approved before release',
  });
  const inspection = await post(`/cases/${caseId}/inspections`, {
    taskId: null, verdict: 'Pass', reason: 'E2E final conformity check',
    templateId: null, templateRevisionNumber: null,
  });
  const inspectionId = String(inspection.inspectionId);
  await post(`/cases/${caseId}/inspections/${inspectionId}/observations`, {
    item: 'final-conformity', observedValue: 'Visual and dimensional check complete',
    unit: null, reference: 'E2E synthetic fixture - not a laboratory requirement',
    result: 'Pass', evidenceAssetId: null,
  });
  await post(`/quality/inspections/${inspectionId}/review`, {
    decision: 'Approve', note: 'Independent review: result and evidence verified.',
  });
  const release = await post(`/cases/${caseId}/quality-releases`, { note: 'E2E release request' });
  await post(`/quality/releases/${String(release.releaseId)}/decision`, {
    decision: 'Approve', note: 'E2E release approved',
  });
}
