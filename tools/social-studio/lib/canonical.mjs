/**
 * @file canonical.mjs — سریال‌سازی کانونیک و هش SHA-256.
 *
 * چرا لازم است: هش تأیید و کلید یکتاسازی باید در همهٔ ماشین‌ها یکی باشد.
 * پس ترتیب کلیدها ثابت، فاصله‌ها حذف و مقادیر تعریف‌نشده دور ریخته می‌شوند.
 * بدون این کار، دو بار سریال‌سازی یک شیء می‌تواند دو هش متفاوت بدهد.
 */

import { createHash } from 'node:crypto';

/**
 * یک مقدار را به شکل کانونیک تبدیل می‌کند: کلیدهای شیء مرتب‌شده،
 * بدون undefined، و تاریخ‌ها به شکل ISO.
 * @param {unknown} value
 * @returns {unknown}
 */
function normalize(value) {
  if (value === null) return null;

  if (value instanceof Date) {
    if (Number.isNaN(value.getTime())) throw new TypeError('تاریخ نامعتبر در payload');
    return value.toISOString();
  }

  if (Array.isArray(value)) return value.map(normalize);

  if (typeof value === 'object') {
    const sorted = {};
    for (const key of Object.keys(value).sort()) {
      const normalized = normalize(value[key]);
      // undefined معنایی ندارد؛ حذفش می‌کنیم تا هش به‌خاطر یک کلید خالی عوض نشود.
      if (normalized !== undefined) sorted[key] = normalized;
    }
    return sorted;
  }

  if (typeof value === 'number' && !Number.isFinite(value)) {
    throw new TypeError('عدد نامعتبر (NaN یا بی‌نهایت) در payload');
  }

  if (typeof value === 'bigint') throw new TypeError('bigint در payload پشتیبانی نمی‌شود');
  if (typeof value === 'function' || typeof value === 'symbol') {
    throw new TypeError('تابع یا symbol در payload پشتیبانی نمی‌شود');
  }

  return value;
}

/**
 * JSON کانونیک: بدون فاصله، کلیدهای مرتب، پایدار بین اجراها.
 * @param {unknown} value
 * @returns {string}
 */
export function canonicalize(value) {
  return JSON.stringify(normalize(value));
}

/**
 * هش SHA-256 به شکل hex.
 * اگر رشته بدهی، همان را هش می‌کند؛ اگر شیء بدهی، اول کانونیک می‌کند.
 * @param {string | unknown} input
 * @returns {string} 64 کاراکتر hex
 */
export function sha256(input) {
  const body = typeof input === 'string' ? input : canonicalize(input);
  return createHash('sha256').update(body, 'utf8').digest('hex');
}

/**
 * هش یک payload (نام مستعار خوانا برای استفاده در تأیید و یکتاسازی).
 * @param {unknown} payload
 * @returns {string}
 */
export function hashPayload(payload) {
  return sha256(payload);
}

/**
 * برش کوتاه هش برای لاگ و شناسهٔ آزمایشی.
 * @param {string} hash
 * @param {number} [length]
 * @returns {string}
 */
export function shortHash(hash, length = 12) {
  const text = String(hash ?? '');
  return text.slice(0, Math.max(1, length));
}

/**
 * آیا دو payload هش یکسان دارند؟ (مقایسهٔ امن، بدون مقایسهٔ بیت‌به‌بیت دستی)
 * @param {unknown} a
 * @param {unknown} b
 * @returns {boolean}
 */
export function samePayload(a, b) {
  return sha256(a) === sha256(b);
}
