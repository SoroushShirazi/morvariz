/**
 * @file http.mjs — تنها لایهٔ شبکهٔ مجاز.
 *
 * هیچ آداپتور یا اسکریپتی نباید `fetch` را مستقیم صدا بزند. این فایل
 * سه کار انجام می‌دهد و هر سه اجباری‌اند:
 *   ۱) allowlist: متد + هاست + پیشوند مسیر؛ هر چیز دیگر رد می‌شود.
 *   ۲) کیل‌سوئیچ: قبل از هر درخواست و بعد از هر انتظار backoff، PAUSED
 *      تازه خوانده می‌شود (بدون کش).
 *   ۳) dry-run: هیچ سوکتی باز نمی‌شود؛ پاسخ مصنوعی با dryRun:true برمی‌گردد.
 *
 * همچنین backoff نمایی با jitter، احترام به Retry-After، و timeout سخت
 * برای هر تلاش را همین‌جا پیاده می‌کنیم تا در هر آداپتور تکرار نشود.
 */

import { appendFile, mkdir } from 'node:fs/promises';
import path from 'node:path';
import { setTimeout as sleepMs } from 'node:timers/promises';
import { sha256 } from './canonical.mjs';
import { isPaused } from './guard.mjs';

/** متدهای مجاز. PUT فقط برای آپلود امضاشده مجاز است. */
const ALLOWED_METHODS = new Set(['GET', 'POST', 'PUT']);

/** مسیرهایی که هرگز فرستاده نمی‌شوند (حذف/ویرایش/تبلیغات). */
export const FORBIDDEN_PATH = /(^|\/)(delete|remove|update|edit|promote|ads?|billing|subscribe)(\/|$)/i;

/** پیش‌فرض‌های backoff، مطابق SAFETY.md. */
const DEFAULTS = Object.freeze({
  timeoutMs: 30_000,
  uploadTimeoutMs: 180_000,
  maxAttempts: 5,
  baseBackoffMs: 30_000,
  maxBackoffMs: 30 * 60_000,
  jitterRatio: 0.2,
});

/**
 * خطای لایهٔ شبکه با کد ماشین‌خوان.
 */
export class HttpError extends Error {
  /**
   * @param {string} code
   * @param {string} messageFa
   * @param {{retryable?: boolean, status?: number, retryAfterMs?: number}} [meta]
   */
  constructor(code, messageFa, meta = {}) {
    super(messageFa);
    this.name = 'HttpError';
    this.code = code;
    this.retryable = meta.retryable === true;
    this.status = meta.status ?? 0;
    this.retryAfterMs = meta.retryAfterMs ?? null;
  }
}

/**
 * ساخت قاعده‌های allowlist و بررسی معتبر بودنشان.
 * قاعده: { method, host?, hostSuffix?, hostPattern?, pathPrefix?, pathPattern?, purpose? }
 * @param {Array<Record<string, any>>|undefined} rules
 * @returns {Array<Record<string, any>>}
 */
export function normalizeEndpointRules(rules) {
  if (!Array.isArray(rules) || rules.length === 0) return [];
  return rules.map((rule, index) => {
    if (!rule || typeof rule !== 'object') {
      throw new HttpError('E_ENDPOINT_RULE_INVALID', `قاعدهٔ ${index} در allowedEndpoints شیء نیست.`, { retryable: false });
    }
    const method = String(rule.method ?? '').toUpperCase();
    if (!ALLOWED_METHODS.has(method)) {
      throw new HttpError('E_ENDPOINT_METHOD_INVALID', `متد ${method || '(خالی)'} در allowlist مجاز نیست.`, { retryable: false });
    }
    const hasHost = typeof rule.host === 'string' && rule.host.trim() !== '';
    const hasSuffix = typeof rule.hostSuffix === 'string' && rule.hostSuffix.trim() !== '';
    const hasPattern = typeof rule.hostPattern === 'string' && rule.hostPattern.trim() !== '';
    if (!hasHost && !hasSuffix && !hasPattern) {
      throw new HttpError('E_ENDPOINT_HOST_MISSING', `قاعدهٔ ${index} هاست ندارد؛ allowlist بدون هاست معنا ندارد.`, { retryable: false });
    }
    if (!rule.pathPrefix && !rule.pathPattern) {
      throw new HttpError('E_ENDPOINT_PATH_MISSING', `قاعدهٔ ${index} مسیر ندارد؛ پیشوند یا الگوی مسیر لازم است.`, { retryable: false });
    }
    if (rule.pathPattern) {
      try {
        // فقط برای اعتبارسنجی زودهنگام؛ در تطبیق استفاده می‌شود.
        new RegExp(String(rule.pathPattern));
      } catch {
        throw new HttpError('E_ENDPOINT_PATTERN_INVALID', `الگوی مسیر قاعدهٔ ${index} معتبر نیست.`, { retryable: false });
      }
    }
    return {
      method,
      host: hasHost ? String(rule.host).toLowerCase() : undefined,
      hostSuffix: hasSuffix ? String(rule.hostSuffix).toLowerCase() : undefined,
      hostPattern: hasPattern ? String(rule.hostPattern) : undefined,
      pathPrefix: rule.pathPrefix ? String(rule.pathPrefix) : undefined,
      pathPattern: rule.pathPattern ? String(rule.pathPattern) : undefined,
      purpose: rule.purpose ? String(rule.purpose) : 'create',
    };
  });
}

/**
 * تطبیق یک درخواست با allowlist.
 * @param {{method: string, url: string}} call
 * @param {Array<Record<string, any>>} rules
 * @returns {{allowed: boolean, rule?: Record<string, any>, reason?: string, parsed?: URL}}
 */
export function matchEndpoint(call, rules) {
  let parsed;
  try {
    parsed = new URL(String(call.url));
  } catch {
    return { allowed: false, reason: 'آدرس درخواست معتبر نیست.' };
  }

  if (parsed.protocol !== 'https:') {
    return { allowed: false, reason: 'فقط https مجاز است.', parsed };
  }

  const method = String(call.method ?? 'GET').toUpperCase();
  if (!ALLOWED_METHODS.has(method)) {
    return { allowed: false, reason: `متد ${method} در این سیستم مجاز نیست (حذف/ویرایش ممنوع).`, parsed };
  }

  const host = parsed.hostname.toLowerCase();
  const route = `${parsed.pathname}${parsed.search}`;
  if (FORBIDDEN_PATH.test(parsed.pathname)) {
    return { allowed: false, reason: `مسیر ${parsed.pathname} شامل واژهٔ ممنوع (حذف/ویرایش/تبلیغ) است.`, parsed };
  }

  const rule = rules.find((candidate) => {
    if (candidate.method !== method) return false;
    if (candidate.host && candidate.host !== host) return false;
    if (candidate.hostSuffix && !host.endsWith(candidate.hostSuffix)) return false;
    if (candidate.hostPattern && !new RegExp(candidate.hostPattern, 'i').test(host)) return false;
    if (candidate.pathPrefix && !parsed.pathname.startsWith(candidate.pathPrefix)) return false;
    if (candidate.pathPattern && !new RegExp(candidate.pathPattern, 'i').test(route)) return false;
    return true;
  });

  if (!rule) {
    return { allowed: false, reason: `درخواست ${method} ${host}${parsed.pathname} در allowlist این آداپتور نیست.`, parsed };
  }
  return { allowed: true, rule, parsed };
}

/**
 * بدنه را به شکل قابل هش و ثبت تبدیل می‌کند.
 * @param {unknown} body
 * @returns {{bodySha256: string, bodyBytes: number, preview: string}}
 */
function describeBody(body) {
  if (body === undefined || body === null) return { bodySha256: sha256(''), bodyBytes: 0, preview: '' };
  if (typeof body === 'string') {
    return { bodySha256: sha256(body), bodyBytes: Buffer.byteLength(body, 'utf8'), preview: body.slice(0, 200) };
  }
  if (Buffer.isBuffer(body)) {
    return { bodySha256: sha256(body.toString('base64')), bodyBytes: body.length, preview: `<binary ${body.length}B>` };
  }
  if (typeof FormData !== 'undefined' && body instanceof FormData) {
    const parts = [];
    for (const [key, value] of body.entries()) {
      if (typeof value === 'string') parts.push(`${key}=${value}`);
      else parts.push(`${key}=<file:${value?.name ?? 'blob'}:${value?.size ?? '?'}>`);
    }
    const joined = parts.join('&');
    return { bodySha256: sha256(joined), bodyBytes: Buffer.byteLength(joined, 'utf8'), preview: joined.slice(0, 200) };
  }
  try {
    const json = JSON.stringify(body);
    return { bodySha256: sha256(json), bodyBytes: Buffer.byteLength(json, 'utf8'), preview: json.slice(0, 200) };
  } catch {
    return { bodySha256: sha256(String(body)), bodyBytes: 0, preview: '<unserializable>' };
  }
}

/**
 * محاسبهٔ انتظار: Retry-After مقدم است، بعد backoff نمایی با jitter.
 * @param {{attempt: number, retryAfterMs: number|null, baseMs: number, maxMs: number, jitterRatio: number, random: () => number}} input
 * @returns {number}
 */
export function backoffDelay({ attempt, retryAfterMs, baseMs, maxMs, jitterRatio, random }) {
  if (Number.isFinite(retryAfterMs) && retryAfterMs >= 0) {
    return Math.min(maxMs, retryAfterMs);
  }
  const raw = Math.min(maxMs, baseMs * 2 ** Math.max(0, attempt - 1));
  const jitter = raw * jitterRatio * (random() * 2 - 1);
  return Math.max(0, Math.round(raw + jitter));
}

/**
 * خواندن Retry-After از هدرها (ثانیه یا تاریخ HTTP).
 * @param {Headers | undefined} headers
 * @param {number} nowMs
 * @returns {number | null}
 */
export function parseRetryAfter(headers, nowMs = Date.now()) {
  if (!headers || typeof headers.get !== 'function') return null;
  const raw = headers.get('retry-after') ?? headers.get('x-rate-limit-reset');
  if (!raw) return null;
  const trimmed = String(raw).trim();
  if (/^\d+(\.\d+)?$/.test(trimmed)) return Math.max(0, Math.round(Number(trimmed) * 1000));
  const date = Date.parse(trimmed);
  if (Number.isFinite(date)) return Math.max(0, date - nowMs);
  return null;
}

/**
 * ساخت کلاینت HTTP.
 *
 * @param {{
 *   mode?: 'live'|'dry',
 *   runtimeDir?: string,
 *   allowedEndpoints: Array<Record<string, any>>,
 *   fetchImpl?: typeof fetch,
 *   timeoutMs?: number,
 *   maxAttempts?: number,
 *   baseBackoffMs?: number,
 *   maxBackoffMs?: number,
 *   jitterRatio?: number,
 *   random?: () => number,
 *   now?: () => number,
 *   sleep?: (ms: number) => Promise<any>,
 *   runId?: string,
 *   onRecord?: (record: Record<string, any>) => void,
 * }} options
 */
export function createHttpClient(options) {
  const mode = options?.mode === 'live' ? 'live' : 'dry';
  const rules = normalizeEndpointRules(options?.allowedEndpoints);
  if (rules.length === 0) {
    throw new HttpError('E_ALLOWLIST_EMPTY', 'allowlist خالی است؛ هیچ درخواستی مجاز نیست.', { retryable: false });
  }

  const fetchImpl = options.fetchImpl ?? globalThis.fetch;
  const timeoutMs = Number(options.timeoutMs ?? DEFAULTS.timeoutMs);
  const maxAttempts = Math.max(1, Number(options.maxAttempts ?? DEFAULTS.maxAttempts));
  const baseBackoffMs = Number(options.baseBackoffMs ?? DEFAULTS.baseBackoffMs);
  const maxBackoffMs = Number(options.maxBackoffMs ?? DEFAULTS.maxBackoffMs);
  const jitterRatio = Number(options.jitterRatio ?? DEFAULTS.jitterRatio);
  const random = options.random ?? Math.random;
  const now = options.now ?? (() => Date.now());
  const sleep = options.sleep ?? ((ms) => sleepMs(ms));
  const runtimeDir = options.runtimeDir ? path.resolve(options.runtimeDir) : '';
  const runId = options.runId ? String(options.runId) : '';
  const onRecord = typeof options.onRecord === 'function' ? options.onRecord : null;

  /**
   * ثبت درخواست (شبیه‌سازی‌شده یا واقعی) برای اثبات dry-run.
   * @param {Record<string, any>} record
   */
  async function record(record) {
    if (onRecord) onRecord(record);
    if (!runtimeDir || !runId) return;
    const file = path.join(runtimeDir, 'runs', runId, 'requests.jsonl');
    try {
      await mkdir(path.dirname(file), { recursive: true });
      await appendFile(file, `${JSON.stringify(record)}\n`, 'utf8');
    } catch {
      // ثبت شواهد نباید انتشار را بشکند؛ فقط قابلیت ممیزی را کم می‌کند.
    }
  }

  /**
   * بررسی تازهٔ PAUSED؛ هیچ کشی ندارد.
   * @param {string} step
   */
  async function ensureNotPaused(step) {
    const state = await isPaused(runtimeDir || '.');
    if (state.paused) {
      throw new HttpError('E_PAUSED', `${state.reason} (مرحله: ${step})`, { retryable: false });
    }
  }

  /**
   * یک درخواست با allowlist، backoff و تایم‌اوت.
   * @param {{step?: string, method?: string, url: string, headers?: Record<string, string>, body?: any, timeoutMs?: number, maxAttempts?: number}} call
   * @returns {Promise<Record<string, any>>}
   */
  async function request(call) {
    const step = String(call?.step ?? 'request');
    const method = String(call?.method ?? 'GET').toUpperCase();
    const match = matchEndpoint({ method, url: call?.url }, rules);
    const bodyInfo = describeBody(call?.body);

    if (!match.allowed) {
      await record({
        at: new Date(now()).toISOString(),
        runId: runId || null,
        step,
        method,
        url: String(call?.url ?? ''),
        allowed: false,
        reason: match.reason,
        simulated: true,
        wouldSend: false,
      });
      throw new HttpError('E_ENDPOINT_NOT_ALLOWED', match.reason ?? 'درخواست خارج از allowlist است.', { retryable: false });
    }

    // حالت dry: هیچ سوکتی باز نمی‌شود.
    if (mode !== 'live') {
      await record({
        at: new Date(now()).toISOString(),
        runId: runId || null,
        step,
        method,
        url: String(call.url),
        allowed: true,
        bodySha256: bodyInfo.bodySha256,
        bodyBytes: bodyInfo.bodyBytes,
        simulated: true,
        wouldSend: true,
      });
      return {
        ok: true,
        status: 200,
        headers: new Headers(),
        data: { simulated: true, step },
        text: '',
        bytes: Buffer.alloc(0),
        dryRun: true,
        simulated: true,
        attempts: 0,
        retryAfterMs: null,
        allowed: true,
        wouldSend: true,
      };
    }

    const perCallTimeout = Number(call?.timeoutMs ?? timeoutMs);
    const attemptsAllowed = Math.max(1, Number(call?.maxAttempts ?? maxAttempts));
    let lastError = null;

    for (let attempt = 1; attempt <= attemptsAllowed; attempt += 1) {
      await ensureNotPaused(step);

      let response;
      try {
        const init = { method, headers: call.headers ?? {} };
        if (call.body !== undefined) init.body = call.body;
        init.signal = AbortSignal.timeout(perCallTimeout);
        response = await fetchImpl(String(call.url), init);
      } catch (error) {
        const isTimeout = error?.name === 'AbortError' || error?.name === 'TimeoutError';
        lastError = new HttpError(
          isTimeout ? 'E_TIMEOUT' : 'E_NETWORK',
          isTimeout ? `درخواست ${step} در ${perCallTimeout}ms پاسخ نداد.` : `خطای شبکه در ${step}: ${error?.message ?? error}`,
          { retryable: true },
        );
        if (attempt < attemptsAllowed) {
          await sleep(backoffDelay({ attempt, retryAfterMs: null, baseMs: baseBackoffMs, maxMs: maxBackoffMs, jitterRatio, random }));
          // بعد از هر انتظار، PAUSED دوباره و تازه بررسی می‌شود.
          await ensureNotPaused(step);
          continue;
        }
        break;
      }

      const wantsBytes = call?.binary === true || call?.responseType === 'buffer';
      let text = '';
      let data = null;
      let bytes = Buffer.alloc(0);
      if (wantsBytes) {
        const buffer = Buffer.from(await response.arrayBuffer());
        bytes = buffer;
      } else {
        text = await response.text();
        if (text) {
          try {
            data = JSON.parse(text);
          } catch {
            data = text;
          }
        }
      }

      const result = {
        ok: response.ok,
        status: response.status,
        headers: response.headers,
        data,
        text,
        bytes,
        dryRun: false,
        simulated: false,
        attempts: attempt,
        retryAfterMs: parseRetryAfter(response.headers, now()),
        allowed: true,
      };

      await record({
        at: new Date(now()).toISOString(),
        runId: runId || null,
        step,
        method,
        url: String(call.url),
        status: response.status,
        ok: response.ok,
        attempt,
        allowed: true,
        bodySha256: bodyInfo.bodySha256,
        bodyBytes: bodyInfo.bodyBytes,
        simulated: false,
        wouldSend: true,
      });

      const retryableStatus = response.status === 429 || response.status >= 500;
      if (retryableStatus && attempt < attemptsAllowed) {
        await sleep(
          backoffDelay({
            attempt,
            retryAfterMs: result.retryAfterMs,
            baseMs: baseBackoffMs,
            maxMs: maxBackoffMs,
            jitterRatio,
            random,
          }),
        );
        await ensureNotPaused(step);
        continue;
      }

      return result;
    }

    // همهٔ تلاش‌ها شکست خوردند.
    return {
      ok: false,
      status: lastError?.status ?? 0,
      headers: new Headers(),
      data: null,
      text: '',
      bytes: Buffer.alloc(0),
      dryRun: false,
      simulated: false,
      attempts: attemptsAllowed,
      retryAfterMs: lastError?.retryAfterMs ?? null,
      allowed: true,
      error: {
        code: lastError?.code ?? 'E_NETWORK',
        messageFa: lastError?.message ?? 'درخواست ناموفق بود.',
        retryable: lastError?.retryable !== false,
      },
    };
  }

  /**
   * دانلود بایت‌های یک دارایی (برای آپلود یا ارسال).
   * @param {{step?: string, url: string, headers?: Record<string, string>, timeoutMs?: number}} call
   * @returns {Promise<Record<string, any>>}
   */
  async function fetchBytes(call) {
    const result = await request({ ...call, method: 'GET', binary: true });
    if (!result.ok) return result;
    return result;
  }

  return {
    mode,
    request,
    fetchBytes,
    rules,
    /** برای تست: آیا این درخواست مجاز است؟ */
    allows: (method, url) => matchEndpoint({ method, url }, rules).allowed,
  };
}

/**
 * کلاینت پیش‌فرض dry برای زمانی که هیچ کلاینتی ساخته نشده (مثلاً تست واحد).
 * allowlist خالی ندارد؛ یک قاعدهٔ بستهٔ «هیچ‌چیز» می‌سازد.
 * @param {Record<string, any>} [options]
 */
export function createInertClient(options = {}) {
  return createHttpClient({
    mode: 'dry',
    allowedEndpoints: [{ method: 'GET', host: 'invalid.local', pathPrefix: '/', purpose: 'read' }],
    ...options,
  });
}
