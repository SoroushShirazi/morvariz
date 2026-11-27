/**
 * @file limits.mjs — سقف‌های فنی هر پلتفرم، خوانده‌شده از platforms.json.
 *
 * این فایل دربارهٔ «درست بودن» محتوا حرفی نمی‌زند؛ فقط می‌گوید آیا متن و
 * رسانه در قالب آن پلتفرم جا می‌شود یا نه. قواعد برند جای دیگری بررسی می‌شود.
 */

import { countChars, describeMode } from './text-count.mjs';

/**
 * متن یک لوکیل را از پست بیرون می‌کشد.
 * هر دو شکل texts[locale] و text[locale] پشتیبانی می‌شود.
 * @param {Record<string, any>} post
 * @param {string} locale
 * @returns {{text: string, hashtags: string[], altText: string}}
 */
export function localeContent(post, locale) {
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
 * پلتفرم را از فهرست یا نقشه پیدا می‌کند.
 * @param {Array<Record<string, any>>|Record<string, any>} platforms
 * @param {string} id
 * @returns {Record<string, any> | undefined}
 */
function findPlatform(platforms, id) {
  if (Array.isArray(platforms)) return platforms.find((item) => item?.id === id);
  return platforms?.[id];
}

/**
 * لوکیل‌هایی که یک پلتفرم دریافت می‌کند.
 * اگر post.localeByPlatform تعریف شده باشد، همان اولویت دارد؛ وگرنه همهٔ لوکیل‌ها.
 * @param {Record<string, any>} post
 * @param {string} platformId
 * @returns {string[]}
 */
export function localesForPlatform(post, platformId) {
  const mapped = post?.localeByPlatform?.[platformId];
  if (Array.isArray(mapped) && mapped.length > 0) return mapped.map(String);
  if (Array.isArray(post?.locales) && post.locales.length > 0) return post.locales.map(String);
  return ['fa'];
}

/**
 * رسانه‌های پست، جدا از فایل‌های دیگر.
 * @param {Record<string, any>} post
 * @returns {Array<Record<string, any>>}
 */
export function mediaAssets(post) {
  const assets = Array.isArray(post?.assets) ? post.assets : [];
  return assets.filter((asset) => asset?.type === 'image' || asset?.type === 'video');
}

/**
 * بررسی یک پست در برابر سقف‌های یک پلتفرم.
 *
 * @param {Record<string, any>} post
 * @param {Record<string, any>} platform توصیف پلتفرم از platforms.json
 * @param {{locale?: string}} [options]
 * @returns {{ok: boolean, violations: Array<{code: string, reasonFa: string, field: string, platformId: string, locale?: string}>}}
 */
export function checkPlatformLimits(post, platform, options = {}) {
  /** @type {Array<Record<string, any>>} */
  const violations = [];
  const platformId = String(platform?.id ?? 'unknown');
  const limits = platform?.limits ?? {};
  const supports = platform?.supports ?? {};
  const media = mediaAssets(post);

  /**
   * @param {string} code
   * @param {string} reasonFa
   * @param {string} field
   * @param {string} [locale]
   */
  const add = (code, reasonFa, field, locale) => {
    violations.push({ code, reasonFa, field, platformId, ...(locale ? { locale } : {}) });
  };

  if (!platform || typeof platform !== 'object') {
    add('PLATFORM_UNKNOWN', 'پلتفرم در config/platforms.json پیدا نشد.', 'platform');
    return { ok: false, violations };
  }

  const locales = options.locale ? [options.locale] : localesForPlatform(post, platformId);
  const maxChars = Number(limits.chars ?? 0);
  const countingMode = limits.charsCounting ?? 'utf16';

  for (const locale of locales) {
    const content = localeContent(post, locale);
    const length = countChars(content.text, countingMode);

    if (maxChars > 0 && length > maxChars) {
      add(
        'E_CHARS_OVER',
        `متن ${locale} برای ${platform.labelFa ?? platformId} بلند است: ${length} از سقف ${maxChars} (${describeMode(countingMode)}).`,
        `texts.${locale}.text`,
        locale,
      );
    }
    if (length === 0 && supports.text !== false) {
      add('TEXT_EMPTY', `متن ${locale} خالی است.`, `texts.${locale}.text`, locale);
    }

    const hashtagMax = Number(limits.hashtagMax ?? 0);
    if (content.hashtags.length > hashtagMax) {
      add(
        'HASHTAG_LIMIT',
        `تعداد هشتگ ${locale} برای ${platform.labelFa ?? platformId} زیاد است: ${content.hashtags.length} از ${hashtagMax}.`,
        `texts.${locale}.hashtags`,
        locale,
      );
    }
  }

  const mediaCount = Number(limits.mediaCount ?? 0);
  if (media.length > mediaCount) {
    add(
      'MEDIA_LIMIT',
      `تعداد رسانه برای ${platform.labelFa ?? platformId} زیاد است: ${media.length} از ${mediaCount}.`,
      'assets',
    );
  }

  const images = media.filter((asset) => asset.type === 'image');
  const videos = media.filter((asset) => asset.type === 'video');

  if (images.length > 0 && supports.image !== true) {
    add('IMAGE_UNSUPPORTED', `${platform.labelFa ?? platformId} تصویر نمی‌پذیرد.`, 'assets');
  }
  if (videos.length > 0 && supports.video !== true) {
    add('VIDEO_UNSUPPORTED', `${platform.labelFa ?? platformId} ویدئو نمی‌پذیرد.`, 'assets');
  }
  if (images.length > 1 && supports.carousel !== true) {
    add(
      'CAROUSEL_UNSUPPORTED',
      `${platform.labelFa ?? platformId} کاروسل ندارد؛ بیش از یک تصویر در یک پست پذیرفته نمی‌شود.`,
      'assets',
    );
  }

  const maxVideoSeconds = Number(limits.videoSeconds ?? 0);
  for (const video of videos) {
    const seconds = Number(video.durationSeconds ?? 0);
    if (maxVideoSeconds > 0 && seconds > maxVideoSeconds) {
      add(
        'VIDEO_TOO_LONG',
        `مدت ویدئو برای ${platform.labelFa ?? platformId} زیاد است: ${seconds} ثانیه از ${maxVideoSeconds} ثانیه.`,
        'assets',
      );
    }
  }

  const allowedRatios = Array.isArray(limits.aspectRatios) ? limits.aspectRatios.map(String) : [];
  for (const asset of media) {
    if (!asset.aspect) continue;
    if (allowedRatios.length > 0 && !allowedRatios.includes(String(asset.aspect))) {
      add(
        'ASPECT_UNSUPPORTED',
        `نسبت تصویر ${asset.aspect} برای ${platform.labelFa ?? platformId} مجاز نیست. نسبت‌های مجاز: ${allowedRatios.join(', ')}.`,
        'assets',
      );
    }
  }

  if (post?.link && supports.link !== true) {
    add('LINK_UNSUPPORTED', `${platform.labelFa ?? platformId} لینک قابل کلیک در متن ندارد؛ لینک باید در بایو یا کپشن بیاید.`, 'link');
  }

  return { ok: violations.length === 0, violations };
}

/**
 * بررسی همهٔ پلتفرم‌های هدف یک پست.
 *
 * @param {Record<string, any>} post
 * @param {Array<Record<string, any>>|Record<string, any>} platforms
 * @returns {{ok: boolean, violations: Array<Record<string, any>>}}
 */
export function checkLimits(post, platforms) {
  /** @type {Array<Record<string, any>>} */
  const violations = [];
  const targets = Array.isArray(post?.targets) ? post.targets.map(String) : [];

  for (const id of targets) {
    const platform = findPlatform(platforms, id);
    if (!platform) {
      violations.push({
        code: 'PLATFORM_UNKNOWN',
        reasonFa: `پلتفرم «${id}» در config/platforms.json نیست.`,
        field: 'targets',
        platformId: id,
      });
      continue;
    }
    const result = checkPlatformLimits(post, platform);
    violations.push(...result.violations);
  }

  return { ok: violations.length === 0, violations };
}

/**
 * خلاصهٔ فارسی برای چاپ در ترمینال.
 * @param {Array<Record<string, any>>} violations
 * @returns {string[]}
 */
export function summarizeLimitViolations(violations) {
  return violations.map((item) => `${item.code} (${item.platformId}، ${item.field}) — ${item.reasonFa}`);
}
