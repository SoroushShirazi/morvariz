// Typed API client: same-origin '/api/v1' by default (VITE_API_URL overrides at build time).
// Access token lives ONLY in runtime memory (never web storage); the refresh token
// lives ONLY in the HttpOnly `dl.refresh` cookie (never JS-readable). Silent refresh
// rotation on 401 with single-flight; antiforgery token bootstrapped per session.
// problem+json errors surfaced with code + correlationId.

import { readPref } from '../theme/prefs';

const BASE: string = (import.meta.env.VITE_API_URL as string | undefined) ?? '';

const CSRF_HEADER = 'RequestVerificationToken';
let csrfToken: string | null = null;
// Access token: runtime memory only. Deliberately NOT persisted (see TOKEN_LIFECYCLE.md):
// a silent refresh on boot restores the session from the HttpOnly cookie instead.
let memoryAccessToken: string | null = null;

/** Seed or clear the in-memory access token when the session owner (the auth
 * provider) receives fresh credentials (email+password login / boot restore) or
 * signs out. The API client never reads tokens from storage; without this
 * call every request would go out bearer-less until the first 401-triggered
 * refresh — and memberless flows (which have no cookie to refresh) would
 * break outright. */
export function setAccessToken(token: string | null): void {
  memoryAccessToken = token;
}

/** Read-only access to the in-memory bearer for non-auth uses (e.g. deriving a
 * stable per-user storage scope). Never sent anywhere by callers of this getter. */
export function getAccessToken(): string | null {
  return memoryAccessToken;
}

/** Absolute API URL for streaming clients that cannot use the JSON helper. */
export function apiUrl(path: string): string {
  return `${BASE}/api/v1${path}`;
}

export interface Problem {
  code: string;
  title: string;
  status: number;
  detail?: string;
  locale?: string;
  correlationId?: string;
  /** Structured per-field validation failures (property → messages), when the server provides them. */
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  problem: Problem;
  constructor(problem: Problem) {
    super(problem.detail ?? problem.title);
    this.problem = problem;
  }
}

const LANGS = new Set(['fa', 'en', 'ar', 'de', 'ru']);

/** Request locale = the same user-scoped preference the language provider reads
 * (`readPref`), so after sign-in the server receives the persisted account
 * language instead of the pre-login device default. Validated allowlist. */
function readLang(): string {
  const stored = readPref('lang');
  return stored !== null && LANGS.has(stored) ? stored : 'fa';
}

function authHeaders(): Record<string, string> {
  const token = memoryAccessToken;
  return token ? { Authorization: `Bearer ${token}` } : {};
}

function localeHeaders(): Record<string, string> {
  // The user's selected language drives backend problem+json titles (explicit request-level
  // locale — highest precedence after ?locale=). Validated allowlist, never a raw passthrough.
  return { 'Accept-Language': readLang() };
}

function clearSession() {
  memoryAccessToken = null;
  csrfToken = null;
  try {
    // Both keys: the per-tab copy is gone in current builds, but clearing it as
    // well prevents an old tab from restoring metadata after a logout elsewhere.
    localStorage.removeItem('dl.session');
    sessionStorage.removeItem('dl.session');
  } catch {
    /* storage may be unavailable; memory is the source of truth */
  }
  window.dispatchEvent(new CustomEvent('dl:unauthorized'));
}

// Antiforgery request token for cookie-authenticated mutations (refresh/logout).
// Bootstrapped lazily and kept in memory; re-minted when the server rejects it
// (e.g. after a server restart rotates data-protection keys).
async function ensureCsrfToken(): Promise<string | null> {
  if (csrfToken) return csrfToken;
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 10_000);
  try {
    const response = await fetch(`${BASE}/api/v1/auth/csrf`, {
      headers: { ...localeHeaders() },
      credentials: 'include',
      signal: controller.signal,
    });
    if (!response.ok) return null;
    const body = (await response.json()) as { requestToken?: string };
    csrfToken = typeof body.requestToken === 'string' && body.requestToken ? body.requestToken : null;
    return csrfToken;
  } catch {
    return null;
  } finally {
    clearTimeout(timer);
  }
}

// Single-flight refresh: concurrent 401s share one rotation (reuse of an already-rotated
// refresh token would kill the whole family server-side).
let refreshFlight: Promise<boolean> | null = null;

async function tryRefresh(): Promise<boolean> {
  if (refreshFlight) return refreshFlight;

  const rotate = async (): Promise<boolean> => {
    try {
      // The refresh credential travels ONLY in the HttpOnly cookie (sent automatically).
      // Never read it from JS, never put it in a body or URL.
      for (let attempt = 0; attempt < 2; attempt++) {
        const csrf = await ensureCsrfToken();
        if (!csrf) return false;
        const controller = new AbortController();
        const timer = setTimeout(() => controller.abort(), 15_000);
        try {
          const response = await fetch(`${BASE}/api/v1/auth/refresh`, {
            method: 'POST',
            headers: {
              'Content-Type': 'application/json',
              ...localeHeaders(),
              [CSRF_HEADER]: csrf,
            },
            credentials: 'include',
            signal: controller.signal,
          });
          if (response.status === 400 && attempt === 0) {
            // Stale antiforgery pair (e.g. server restarted and rotated
            // data-protection keys): re-mint once and retry.
            csrfToken = null;
            continue;
          }
          if (!response.ok) return false;
          const rotated = (await response.json()) as {
            accessToken?: string;
            expiresAtUtc?: string;
          };
          if (!rotated.accessToken) return false;
          memoryAccessToken = rotated.accessToken;
          window.dispatchEvent(
            new CustomEvent('dl:refreshed', { detail: { accessToken: rotated.accessToken } }),
          );
          return true;
        } finally {
          clearTimeout(timer);
        }
      }
      return false;
    } catch {
      return false;
    } finally {
      refreshFlight = null;
    }
  };

  // Cross-tab single flight. Without the Web Lock, two tabs that boot together
  // present the same rotating refresh token: one wins, the other gets 401 and
  // signs the user out even though the session was just renewed. The lock makes
  // the second tab wait and then rotate the *new* cookie.
  // Typed locally because lib.dom models the callback as returning T, while the
  // browser actually awaits a promise returned by it.
  type RefreshLockManager = {
    request(
      name: string,
      options: { mode: 'exclusive' },
      callback: () => Promise<boolean>,
    ): Promise<boolean>;
  };
  const locks = (navigator as unknown as { locks?: RefreshLockManager }).locks;
  const flight: Promise<boolean> = locks
    ? locks.request('dl.auth.refresh', { mode: 'exclusive' }, rotate)
    : rotate();
  refreshFlight = flight;
  return flight;
}

/**
 * Compose a caller's cancellation with the client's bounded timeout.
 *
 * The caller signal used to be overwritten by our own controller (so a hook
 * could not cancel an in-flight read). Now both abort sources reach the same
 * controller: the timeout is reported as the localized `timeout` problem,
 * while a caller abort stays an AbortError that hooks ignore as cancellation.
 */
function boundedSignal(callerSignal: AbortSignal | null | undefined, timeoutMs: number) {
  const controller = new AbortController();
  let timedOut = false;
  const forward = () => controller.abort(callerSignal?.reason);
  if (callerSignal) {
    if (callerSignal.aborted) controller.abort(callerSignal.reason);
    else callerSignal.addEventListener('abort', forward, { once: true });
  }
  const timer = setTimeout(() => {
    timedOut = true;
    controller.abort();
  }, timeoutMs);
  return {
    signal: controller.signal,
    timedOut: () => timedOut,
    dispose: () => {
      clearTimeout(timer);
      callerSignal?.removeEventListener('abort', forward);
    },
  };
}

/** Stable cancellation predicate for hooks: a caller abort is not an error. */
export function isAbortError(error: unknown): boolean {
  return error instanceof DOMException && error.name === 'AbortError';
}

/** Map the abort we caused to the stable `timeout` problem; rethrow everything
 *  else (including a caller abort) untouched. */
function timeoutProblem(error: unknown, timedOut: boolean): unknown {
  if (timedOut && isAbortError(error))
    return new ApiError({ code: 'timeout', title: 'Request timeout.', status: 408 });
  return error;
}

async function problemOf(response: Response): Promise<Problem> {
  try {
    const body = (await response.json()) as Record<string, unknown>;
    const errors =
      body.errors && typeof body.errors === 'object' && !Array.isArray(body.errors)
        ? (body.errors as Record<string, string[]>)
        : undefined;
    return {
      code: typeof body.code === 'string' ? body.code : 'unexpected',
      title: typeof body.title === 'string' ? body.title : response.statusText,
      status: response.status,
      detail: typeof body.detail === 'string' ? body.detail : undefined,
      locale: typeof body.locale === 'string' ? body.locale : undefined,
      correlationId: typeof body.correlationId === 'string' ? body.correlationId : undefined,
      errors,
    };
  } catch {
    return { code: 'unexpected', title: response.statusText, status: response.status };
  }
}

/**
 * Run one fetch attempt and its body read under the same timeout budget.
 * Disposing the timeout before the body is consumed used to leave slow/large
 * response bodies unbounded, so a stalled body could hang the UI forever.
 * When `allowRefresh` is set, a 401 rotates the session once and retries with
 * a fresh budget (single-flight refresh).
 */
async function runBounded<T>(
  path: string,
  buildInit: () => RequestInit,
  timeoutMs: number,
  allowRefresh: boolean,
  consume: (response: Response) => Promise<T>,
): Promise<T> {
  const callerSignal = buildInit().signal ?? null;
  const url = `${BASE}/api/v1${path}`;
  for (let attempt = 0; attempt < 2; attempt++) {
    const attemptInit = buildInit();
    const bound = boundedSignal(callerSignal, timeoutMs);
    try {
      let response: Response;
      try {
        // Rebuild headers per attempt so the retry after a successful refresh
        // carries the rotated access token instead of the stale bearer.
        response = await fetch(url, { ...attemptInit, signal: bound.signal });
      } catch (error) {
        throw timeoutProblem(error, bound.timedOut());
      }
      if (response.status === 401 && allowRefresh && attempt === 0) {
        void response.body?.cancel().catch(() => {});
        if (await tryRefresh()) continue;
        clearSession();
      }
      return await consume(response);
    } catch (error) {
      throw timeoutProblem(error, bound.timedOut());
    } finally {
      bound.dispose();
    }
  }
  throw new ApiError({ code: 'unexpected', title: 'Request failed.', status: 500 });
}

async function consumeJson<T>(response: Response): Promise<T> {
  if (!response.ok) throw new ApiError(await problemOf(response));
  if (response.status === 204) return undefined as T;
  // Empty 200 (Results.Ok with no body) is success with no content — never json-parse it.
  const text = await response.text();
  if (!text) return undefined as T;
  try {
    return JSON.parse(text) as T;
  } catch {
    // A truncated/proxied 2xx body must surface as an honest API error, not a
    // raw SyntaxError that bypasses error localization.
    throw new ApiError({ code: 'unexpected', title: 'Invalid server response.', status: response.status });
  }
}

export async function api<T>(path: string, init?: RequestInit & { timeoutMs?: number }): Promise<T> {
  const authPaths = ['/auth/login', '/auth/refresh', '/auth/register'];
  const isAuthCall = authPaths.some((p) => path.startsWith(p));
  // Phase 12: every request races a bounded client-side timeout (fail-fast
  // instead of hanging a skeleton forever). Per-attempt: the 401-refresh
  // retry below gets a fresh budget. Callers with legitimately slow
  // responses (exports) pass a larger timeoutMs explicitly.
  const timeoutMs = init?.timeoutMs ?? 30_000;

  const { timeoutMs: _ignored, ...fetchInit } = init ?? {};
  return runBounded(
    path,
    () => ({
      ...fetchInit,
      credentials: 'include',
      // Never attach a bearer to anonymous auth calls. Rebuilt per attempt so
      // the 401-refresh retry uses the freshly rotated access token.
      headers: {
        'Content-Type': 'application/json',
        ...localeHeaders(),
        ...(isAuthCall ? {} : authHeaders()),
        ...(init?.headers as Record<string, string> | undefined),
      },
    }),
    timeoutMs,
    !isAuthCall,
    consumeJson<T>,
  );
}

export interface Tokens {
  accessToken: string;
  expiresAtUtc?: string;
}

/** Silent session restore on boot: no stored credential exists, so the only
 * question is whether the HttpOnly cookie still yields a rotation. Returns the
 * fresh access token, or null when there is no session (logged-out state). */
export async function silentRefresh(): Promise<{ accessToken: string; expiresAtUtc?: string } | null> {
  const started = await tryRefresh();
  if (!started || !memoryAccessToken) return null;
  return { accessToken: memoryAccessToken };
}

/** Logout without the 401-refresh dance: revoking must never rotate first
 * (that would orphan a live family). Returns true when the server confirmed. */
export async function logoutRequest(): Promise<boolean> {
  try {
    const csrf = await ensureCsrfToken();
    if (!csrf) return false;
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 10_000);
    try {
      const response = await fetch(`${BASE}/api/v1/auth/logout`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          ...localeHeaders(),
          [CSRF_HEADER]: csrf,
        },
        credentials: 'include',
        body: '{}',
        signal: controller.signal,
      });
      return response.ok;
    } finally {
      clearTimeout(timer);
    }
  } catch {
    return false;
  }
}

// Multipart upload: FormData sets its own boundary, so the JSON content type must NOT be sent.
// Uploads carry larger bodies over slow links: bounded but generous budget.
export async function apiUpload<T>(path: string, form: FormData, timeoutMs = 120_000): Promise<T> {
  return runBounded(
    path,
    () => ({
      method: 'POST',
      headers: { ...localeHeaders(), ...authHeaders() },
      credentials: 'include',
      body: form,
    }),
    timeoutMs,
    true,
    consumeJson<T>,
  );
}

// Private downloads cannot use a plain <a href> (the bearer must be sent), so fetch + blob.
// Full-history exports stream up to 2000 rows server-side: bounded but generous budget.
export async function apiDownload(path: string, timeoutMs = 120_000): Promise<Blob> {
  return runBounded(
    path,
    () => ({
      headers: { ...localeHeaders(), ...authHeaders() },
      credentials: 'include',
    }),
    timeoutMs,
    true,
    async (response) => {
      if (!response.ok) throw new ApiError(await problemOf(response));
      return response.blob();
    },
  );
}
export interface MembershipSummary {
  membershipId: string;
  orgId: string;
  orgName: string;
  branchId?: string | null;
  roles: string[];
  portalClinicId?: string | null;
}
export interface LoginResponse {
  requiresSelection: boolean;
  tokens?: Tokens | null;
  memberships: MembershipSummary[];
}
