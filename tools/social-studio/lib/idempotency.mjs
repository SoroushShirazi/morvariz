/**
 * @file idempotency.mjs — کلید یکتاسازی و جلوگیری از انتشار تکراری.
 *
 * قاعدهٔ BRIEF: sha256(postId + platform + payloadHash). همان payload نباید
 * دو بار به همان حساب برود. ایندکس انتشار در runtime/published-index.json است.
 */

import { canonicalize, sha256 } from './canonical.mjs';
import { readJsonIfExists, writeJsonAtomic, appendJsonl } from './calendar.mjs';

/**
 * payloadی که واقعاً به پلتفرم می‌رود.
 * فقط فیلدهای مؤثر در انتشار هش می‌شوند، نه تاریخ ساخت یا تاریخچه.
 *
 * @param {Record<string, any>} post
 * @param {string} platformId
 * @param {string} [locale] اگر خالی باشد، اولین لوکیل پست استفاده می‌شود
 * @returns {Record<string, any>}
 */
export function buildPayload(post, platformId, locale) {
  const locales = Array.isArray(post?.locales) ? post.locales : [];
  const chosen = locale
    ?? post?.localeByPlatform?.[platformId]?.[0]
    ?? locales[0]
    ?? post?.locale
    ?? Object.keys(post?.text ?? {})[0]
    ?? 'fa';
  const entry = post?.texts?.[chosen] ?? post?.text?.[chosen];
  const rootTags = post?.hashtags;
  const rootAlt = post?.altText;

  /** @type {{text: string, hashtags: string[], altText: string}} */
  let content = { text: '', hashtags: [], altText: '' };
  if (typeof entry === 'string') content = { text: entry, hashtags: [], altText: '' };
  else if (entry && typeof entry === 'object') {
    content = {
      text: typeof entry.text === 'string' ? entry.text : '',
      hashtags: Array.isArray(entry.hashtags) ? entry.hashtags.map(String) : [],
      altText: typeof entry.altText === 'string' ? entry.altText : '',
    };
  }

  // شکل گردشکار: متن در text[locale]، هشتگ و altText در ریشهٔ پست.
  if (content.hashtags.length === 0) {
    if (Array.isArray(rootTags)) content.hashtags = rootTags.map(String);
    else if (rootTags && typeof rootTags === 'object' && Array.isArray(rootTags[chosen])) {
      content.hashtags = rootTags[chosen].map(String);
    }
  }
  if (!content.altText) {
    if (typeof rootAlt === 'string') content.altText = rootAlt;
    else if (rootAlt && typeof rootAlt === 'object' && typeof rootAlt[chosen] === 'string') {
      content.altText = rootAlt[chosen];
    }
  }

  const assets = Array.isArray(post?.assets)
    ? post.assets.map((asset) => ({
        type: asset?.type ?? 'file',
        filePath: asset?.filePath ?? null,
        publicUrl: asset?.publicUrl ?? null,
        aspect: asset?.aspect ?? null,
        sha256: asset?.sha256 ?? null,
      }))
    : [];

  return {
    platformId,
    locale: chosen,
    text: content.text,
    hashtags: content.hashtags,
    altText: content.altText,
    link: post?.link ?? null,
    assets,
  };
}

/**
 * هش payload یک پلتفرم.
 * @param {Record<string, any>} post
 * @param {string} platformId
 * @param {string} [locale]
 * @returns {string}
 */
export function payloadHashOf(post, platformId, locale) {
  return sha256(buildPayload(post, platformId, locale));
}

/**
 * کلید یکتاسازی: sha256(postId + platform + payloadHash).
 * @param {string} postId
 * @param {string} platformId
 * @param {string} payloadHash
 * @returns {string}
 */
export function key(postId, platformId, payloadHash) {
  if (!postId || !platformId || !payloadHash) {
    throw new Error('کلید یکتاسازی بدون شناسهٔ پست، پلتفرم و هش ساخته نمی‌شود.');
  }
  return sha256(canonicalize({ postId, platformId, payloadHash }));
}

/**
 * ساختار خالی ایندکس.
 * @returns {{version: number, entries: Array<Record<string, any>>}}
 */
export function emptyIndex() {
  return { version: 1, entries: [] };
}

/**
 * خواندن ایندکس انتشار.
 * @param {string} file
 * @returns {Promise<{version: number, entries: Array<Record<string, any>>}>}
 */
export async function readIndex(file) {
  const data = await readJsonIfExists(file, emptyIndex());
  if (!data || typeof data !== 'object' || !Array.isArray(data.entries)) return emptyIndex();
  return data;
}

/**
 * آیا این کلید قبلاً منتشر شده است؟
 * @param {{version: number, entries: Array<Record<string, any>>}} index
 * @param {string} keyValue
 * @returns {Record<string, any> | undefined}
 */
export function findEntry(index, keyValue) {
  return (index?.entries ?? []).find((entry) => entry?.key === keyValue);
}

/**
 * بررسی تکراری بودن پیش از انتشار.
 * سه چیز را می‌سنجد: کلید کامل، همین payloadHash روی همین پلتفرم، و وضعیت published.
 *
 * @param {{file: string, postId: string, platformId: string, payloadHash: string}} input
 * @returns {Promise<{duplicate: boolean, key: string, reason?: string, entry?: Record<string, any>}>}
 */
export async function checkDuplicate({ file, postId, platformId, payloadHash }) {
  const keyValue = key(postId, platformId, payloadHash);
  const index = await readIndex(file);
  const exact = findEntry(index, keyValue);
  if (exact) {
    return { duplicate: true, key: keyValue, reason: 'همین payload قبلاً با همین کلید منتشر شده است.', entry: exact };
  }
  const samePayload = (index.entries ?? []).find(
    (entry) => entry?.platformId === platformId && entry?.payloadHash === payloadHash,
  );
  if (samePayload) {
    return {
      duplicate: true,
      key: keyValue,
      reason: 'همین متن و رسانه قبلاً به همین پلتفرم رفته است، حتی اگر شناسهٔ پست عوض شده باشد.',
      entry: samePayload,
    };
  }
  return { duplicate: false, key: keyValue };
}

/**
 * ثبت یک انتشار موفق در ایندکس (و در فایل JSONL برای بازبینی).
 * نوشتن اتمیک است تا ایندکس نصفه نماند.
 *
 * @param {{file: string, entry: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function recordPublish({ file, entry }) {
  if (!entry?.key) throw new Error('ثبت انتشار بدون کلید ممکن نیست.');
  const index = await readIndex(file);
  if (findEntry(index, entry.key)) return index.entries.find((item) => item.key === entry.key);
  index.entries.push({ ...entry, at: entry.at ?? new Date().toISOString() });
  await writeJsonAtomic(file, index);
  return entry;
}

/**
 * افزودن یک خط قابل خواندن به لاگ انتشار (اختیاری، برای عیب‌یابی).
 * @param {string} file
 * @param {Record<string, any>} entry
 * @returns {Promise<void>}
 */
export async function appendPublishLog(file, entry) {
  await appendJsonl(file, entry);
}
