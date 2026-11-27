/**
 * @file _util.mjs — ابزارهای مشترک آداپتورها (بدون وابستگی بیرونی).
 *
 * هر آداپتور همین قرارداد را دارد:
 *   publish({ post, account, dryRun, http }) → { ok, remoteId, url, ... }
 *   verify({ remoteId, account, http })      → { ok, verified, remoteId }
 *
 * قاعدهٔ امنیتی: dryRun پیش‌فرض true است. در حالت آزمایشی هیچ درخواست شبکه‌ای
 * زده نمی‌شود و نتیجهٔ ساختگی با پیشوند dryrun- برمی‌گردد.
 * هیچ آداپتوری `fetch` ندارد؛ همه‌چیز از کلاینت `lib/http.mjs` می‌گذرد.
 */

import { readFile } from 'node:fs/promises';
import path from 'node:path';
import { canonicalize, sha256 } from '../canonical.mjs';

/**
 * نتیجهٔ خطا با پیام فارسی.
 * @param {string} code
 * @param {string} messageFa
 * @param {boolean} [retryable]
 * @param {Record<string, any>} [extra]
 * @returns {{ok: false, error: {code: string, messageFa: string, retryable: boolean}, warnings?: string[]}}
 */
export function fail(code, messageFa, retryable = false, extra = {}) {
  return { ok: false, error: { code, messageFa, retryable }, ...extra };
}

/**
 * نتیجهٔ ساختگی حالت آزمایشی؛ هیچ تماس شبکه‌ای انجام نمی‌شود.
 * @param {string} kind
 * @param {Record<string, any>} post
 * @param {string} locale
 * @param {Record<string, any>} [extra]
 * @returns {Record<string, any>}
 */
export function simulated(kind, post, locale, extra = {}) {
  const fingerprint = sha256(
    canonicalize({
      postId: post?.id ?? null,
      kind,
      locale,
      text: post?.texts?.[locale]?.text ?? '',
      assets: post?.assets ?? [],
    }),
  ).slice(0, 12);
  return {
    ok: true,
    simulated: true,
    remoteId: `dryrun-${kind}-${fingerprint}`,
    url: null,
    warnings: ['حالت آزمایشی: هیچ درخواستی به پلتفرم فرستاده نشد.'],
    ...extra,
  };
}

/**
 * لوکیل مؤثر برای این انتشار.
 * @param {Record<string, any>} post
 * @param {Record<string, any>} account
 * @returns {string}
 */
export function localeOf(post, account) {
  if (account?.locale) return String(account.locale);
  if (Array.isArray(post?.locales) && post.locales.length > 0) return String(post.locales[0]);
  return 'fa';
}

/**
 * متن و هشتگ‌های یک لوکیل.
 * @param {Record<string, any>} post
 * @param {string} locale
 * @returns {{text: string, hashtags: string[], altText: string}}
 */
export function contentFor(post, locale) {
  const value = post?.texts?.[locale] ?? post?.text?.[locale];
  const rootTags = post?.hashtags;
  const rootAlt = post?.altText;

  const hashtags = Array.isArray(value?.hashtags)
    ? value.hashtags.map(String)
    : Array.isArray(rootTags)
      ? rootTags.map(String)
      : rootTags && typeof rootTags === 'object' && Array.isArray(rootTags[locale])
        ? rootTags[locale].map(String)
        : [];

  const altText = typeof value?.altText === 'string' && value.altText.trim()
    ? value.altText
    : typeof rootAlt === 'string'
      ? rootAlt
      : rootAlt && typeof rootAlt === 'object' && typeof rootAlt[locale] === 'string'
        ? rootAlt[locale]
        : '';

  if (typeof value === 'string') return { text: value, hashtags, altText };
  if (value && typeof value === 'object') {
    return {
      text: typeof value.text === 'string' ? value.text : '',
      hashtags,
      altText,
    };
  }
  return { text: '', hashtags, altText };
}

/**
 * کپشن نهایی: متن + یک خط خالی + هشتگ‌ها.
 * @param {Record<string, any>} post
 * @param {string} locale
 * @returns {string}
 */
export function caption(post, locale) {
  const { text, hashtags } = contentFor(post, locale);
  const tags = hashtags.filter((tag) => tag.trim().length > 0).join(' ');
  return tags ? `${text.trim()}\n\n${tags}` : text.trim();
}

/**
 * رسانه‌های پست.
 * @param {Record<string, any>} post
 * @param {'image'|'video'} [type]
 * @returns {Array<Record<string, any>>}
 */
export function mediaOf(post, type) {
  const assets = Array.isArray(post?.assets) ? post.assets : [];
  return assets.filter((asset) => (type ? asset?.type === type : asset?.type === 'image' || asset?.type === 'video'));
}

/**
 * مسیر مطلق فایل محلی یک دارایی.
 * @param {Record<string, any>} asset
 * @param {Record<string, any>} account
 * @returns {string | null}
 */
export function resolveFile(asset, account) {
  if (!asset?.filePath) return null;
  if (path.isAbsolute(asset.filePath)) return asset.filePath;
  const base = account?.baseDir ?? process.cwd();
  return path.resolve(base, asset.filePath);
}

/**
 * خواندن بایت‌های یک دارایی: از فایل محلی، یا از URL عمومی.
 * URL عمومی هم از همان لایهٔ http رد می‌شود (allowlist + PAUSED).
 * @param {Record<string, any>} asset
 * @param {Record<string, any>} account
 * @param {Record<string, any>} http کلاینت lib/http.mjs
 * @returns {Promise<{ok: true, bytes: Buffer, contentType: string, fileName: string} | {ok: false, error: Record<string, any>}>}
 */
export async function assetBytes(asset, account, http) {
  const file = resolveFile(asset, account);
  if (file) {
    try {
      const bytes = await readFile(file);
      return {
        ok: true,
        bytes,
        contentType: asset.contentType ?? guessContentType(file),
        fileName: path.basename(file),
      };
    } catch (error) {
      return fail('ASSET_READ_FAILED', `خواندن فایل دارایی ناموفق بود: ${file} (${error.code ?? error.message})`);
    }
  }
  if (asset?.publicUrl) {
    if (!http || typeof http.request !== 'function') {
      return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
    }
    try {
      const response = await http.request({
        url: String(asset.publicUrl),
        method: 'GET',
        step: 'assetFetch',
        binary: true,
        timeoutMs: 180000,
      });
      if (!response.ok) return fail('ASSET_FETCH_FAILED', `دریافت دارایی از URL ناموفق بود (${response.status}).`);
      return {
        ok: true,
        bytes: response.bytes,
        contentType: asset.contentType ?? response.headers.get('content-type') ?? 'application/octet-stream',
        fileName: path.basename(new URL(asset.publicUrl).pathname) || 'asset',
      };
    } catch (error) {
      return fail('ASSET_FETCH_FAILED', `دریافت دارایی از URL ناموفق بود: ${error.message}`);
    }
  }
  return fail('ASSET_SOURCE_MISSING', 'دارایی نه مسیر فایل محلی دارد نه URL عمومی؛ آداپتور نمی‌تواند آن را بفرستد.');
}

/**
 * حدس نوع محتوا از پسوند.
 * @param {string} file
 * @returns {string}
 */
function guessContentType(file) {
  const ext = path.extname(file).toLowerCase();
  if (ext === '.jpg' || ext === '.jpeg') return 'image/jpeg';
  if (ext === '.png') return 'image/png';
  if (ext === '.webp') return 'image/webp';
  if (ext === '.mp4') return 'video/mp4';
  if (ext === '.mov') return 'video/quicktime';
  if (ext === '.webm') return 'video/webm';
  return 'application/octet-stream';
}

/**
 * درخواست HTTP از طریق لایهٔ مرکزی. هیچ fetch مستقیمی اینجا نیست.
 * @param {Record<string, any>} http کلاینت lib/http.mjs
 * @param {string} url
 * @param {{step?: string, method?: string, headers?: Record<string, string>, body?: any, timeoutMs?: number}} [options]
 * @returns {Promise<{ok: boolean, status: number, headers: Headers, data: any, text: string, bytes: Buffer, dryRun: boolean, error?: Record<string, any>}>}
 */
export async function request(http, url, options = {}) {
  if (!http || typeof http.request !== 'function') {
    return {
      ok: false,
      status: 0,
      headers: new Headers(),
      data: null,
      text: '',
      bytes: Buffer.alloc(0),
      dryRun: true,
      error: {
        code: 'E_HTTP_CLIENT_MISSING',
        messageFa: 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.',
        retryable: false,
      },
    };
  }
  return http.request({
    url,
    method: options.method ?? 'GET',
    headers: options.headers ?? {},
    body: options.body,
    timeoutMs: options.timeoutMs,
    step: options.step ?? 'request',
    binary: options.binary === true,
  });
}

/**
 * پوشش Response-مانند روی لایهٔ http، برای کدهایی که با fetch نوشته شده‌اند.
 * این تابع فقط برای سازگاری داخلی آداپتورهاست و هیچ سوکتی باز نمی‌کند.
 * @param {Record<string, any>} http
 * @param {string} url
 * @param {{method?: string, headers?: Record<string, string>, body?: any, timeoutMs?: number}} [init]
 * @returns {Promise<{ok: boolean, status: number, headers: Headers, text: () => Promise<string>, json: () => Promise<any>, arrayBuffer: () => Promise<Buffer>}>}
 */
export async function httpFetch(http, url, init = {}) {
  const result = await request(http, url, {
    method: init.method ?? 'GET',
    headers: init.headers,
    body: init.body,
    timeoutMs: init.timeoutMs,
    step: init.step,
  });
  return {
    ok: Boolean(result.ok),
    status: Number(result.status ?? 0),
    headers: result.headers ?? new Headers(),
    text: async () => String(result.text ?? ''),
    json: async () => result.data,
    arrayBuffer: async () => result.bytes ?? Buffer.alloc(0),
  };
}

/**
 * خطای پلتفرم را به پیام فارسی تبدیل می‌کند.
 * @param {{status: number, data: any, text: string}} result
 * @param {string} code
 * @param {string} labelFa
 * @param {boolean} [retryable]
 * @returns {{ok: false, error: {code: string, messageFa: string, retryable: boolean, status: number}}}
 */
export function apiFailure(result, code, labelFa, retryable = false) {
  const detail =
    result?.data?.error?.message ??
    result?.data?.error_description ??
    result?.data?.message ??
    result?.data?.detail ??
    (typeof result?.data === 'string' ? result.data.slice(0, 200) : '') ??
    '';
  const retry = retryable || result?.status === 429 || result?.status >= 500;
  return {
    ok: false,
    error: {
      code,
      messageFa: `${labelFa} خطا برگرداند (HTTP ${result?.status ?? '؟'})${detail ? `: ${detail}` : '.'}`,
      retryable: retry,
      status: result?.status ?? 0,
    },
  };
}

/**
 * هدر استاندارد احراز هویت Bearer.
 * @param {Record<string, any>} account
 * @param {string} nameFa
 * @returns {{ok: true, headers: Record<string, string>} | {ok: false, error: Record<string, any>}}
 */
export function bearer(account, nameFa) {
  const token = account?.accessToken;
  if (!token) {
    return fail('MISSING_TOKEN', `توکن دسترسی ${nameFa} در متغیر محیطی پیدا نشد.`, false);
  }
  return { ok: true, headers: { Authorization: `Bearer ${token}` } };
}

/**
 * آدرس پایهٔ API، با امکان بازنویسی برای نمونه‌های سازگار (بله، ایتا).
 * @param {Record<string, any>} account
 * @param {string} fallback
 * @returns {string}
 */
export function apiBase(account, fallback) {
  const base = typeof account?.apiBase === 'string' && account.apiBase.trim() ? account.apiBase.trim() : fallback;
  return base.replace(/\/+$/, '');
}

/**
 * پارامترهای مشترک لاگ.
 * @param {Record<string, any>} post
 * @param {string} locale
 * @returns {{postId: string, locale: string}}
 */
export function logContext(post, locale) {
  return { postId: String(post?.id ?? ''), locale };
}
