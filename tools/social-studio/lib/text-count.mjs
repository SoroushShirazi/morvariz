/**
 * @file text-count.mjs — شمارندهٔ مشترک کاراکتر برای همهٔ پلتفرم‌ها (G06).
 *
 * چرا یک فایل جدا: سقف کاراکتر هر پلتفرم با روش متفاوتی شمرده می‌شود.
 * اگر هر آداپتور خودش بشمارد، دو عدد متفاوت برای یک متن درمی‌آید و
 * اعتبارسنجی بی‌معنا می‌شود. اینجا یک تابع، سه حالت، و خروجی قطعی.
 *
 * حالت‌ها:
 *   utf16      → text.length (واحد UTF-16)؛ برای تلگرام، تیک‌تاک، پینترست…
 *   grapheme   → Intl.Segmenter؛ هر خوشهٔ گرافیمی یک کاراکتر (ایموجی، اعراب)
 *   x-weighted → URL ها ۲۳، کاراکترهای CJK وزن ۲، بقیه ۱ (قاعدهٔ X)
 */

/** حالت‌های مجاز شمارش. */
export const CHARS_MODES = Object.freeze(['utf16', 'grapheme', 'x-weighted']);

/** قاعدهٔ لینک در شمارش X: هر URL بیست‌وسه کاراکتر. */
const URL_WEIGHT = 23;

/** الگوی URL برای شمارش وزنی؛ www و پروتکل هر دو. */
const URL_PATTERN = /(?:https?:\/\/|www\.)[^\s<>"'`]+/giu;

/** بازه‌های CJK که X وزن ۲ می‌دهد. */
const CJK_PATTERN = /[\u1100-\u11FF\u2E80-\u303F\u3040-\u9FFF\uAC00-\uD7AF\uF900-\uFAFF\uFF00-\uFFEF]/u;

/**
 * نرمال‌سازی متن پیش از شمارش. NFC است؛ ZWNJ فارسی (U+200C) حفظ می‌شود،
 * چون حذفش معنای واژه را عوض می‌کند.
 * @param {string} text
 * @returns {string}
 */
export function normalizeText(text) {
  return String(text ?? '').normalize('NFC');
}

/**
 * شمارش کاراکتر بر اساس حالت خواسته‌شده.
 *
 * @param {string} text
 * @param {'utf16'|'grapheme'|'x-weighted'} [mode]
 * @returns {number}
 */
export function countChars(text, mode = 'utf16') {
  if (!CHARS_MODES.includes(mode)) {
    throw new TypeError(`حالت شمارش «${mode}» شناخته نیست. حالت‌های مجاز: ${CHARS_MODES.join(', ')}`);
  }

  const normalized = normalizeText(text);
  if (normalized.length === 0) return 0;

  if (mode === 'utf16') return normalized.length;

  if (mode === 'grapheme') {
    // Intl.Segmenter در Node 20+ هست؛ برای محیط بدون آن، به code point برمی‌گردیم.
    if (typeof Intl !== 'undefined' && typeof Intl.Segmenter === 'function') {
      const segmenter = new Intl.Segmenter('und', { granularity: 'grapheme' });
      let total = 0;
      for (const _ of segmenter.segment(normalized)) total += 1;
      return total;
    }
    return Array.from(normalized).length;
  }

  // x-weighted: اول URL ها را جدا می‌کنیم تا کاراکترهایشان دوباره شمرده نشوند.
  const withoutUrls = normalized.replace(URL_PATTERN, '');
  const urlCount = (normalized.match(URL_PATTERN) ?? []).length;
  let total = urlCount * URL_WEIGHT;
  for (const char of Array.from(withoutUrls)) {
    total += CJK_PATTERN.test(char) ? 2 : 1;
  }
  return total;
}

/**
 * شمارش برای یک پلتفرم مشخص، با خواندن `limits.charsCounting`.
 * @param {string} text
 * @param {Record<string, any>} platform
 * @returns {number}
 */
export function countForPlatform(text, platform) {
  const mode = platform?.limits?.charsCounting ?? 'utf16';
  return countChars(text, CHARS_MODES.includes(mode) ? mode : 'utf16');
}

/**
 * توضیح کوتاه فارسی برای لاگ و پیام خطا.
 * @param {string} mode
 * @returns {string}
 */
export function describeMode(mode) {
  if (mode === 'grapheme') return 'گرافیم';
  if (mode === 'x-weighted') return 'وزنی X (URL=۲۳، CJK=۲)';
  return 'UTF-16';
}
