/**
 * @file _validate-core.mjs — یک نقطهٔ اعتبارسنجی، مشترک بین validate و smoke.
 *
 * چرا جدا: `validate.mjs` برای انسان است و `smoke.mjs` برای اثبات زنجیره.
 * اگر هر کدام جداگانه قواعد را صدا بزنند، دو تعریف از «معتبر» ساخته می‌شود.
 * این فایل فقط قواعد موجود در `lib/` را کنار هم می‌گذارد؛ خودش قاعده ندارد.
 *
 * قواعد از این جا می‌آیند:
 *   • `lib/guardrails.mjs`  → قواعد برند (from config/guardrails.json)
 *   • `lib/limits.mjs`      → سقف‌های فنی پلتفرم (from config/platforms.json)
 *   • یک قاعدهٔ ساختاری اضافه: زمان‌بندی بومی پلتفرم ممنوع است
 *     (ARCHITECTURE §۸.۵ — همان چیزی که preflight هم رد می‌کند)
 */

import path from 'node:path';
import { readJsonSafe } from './_cli.mjs';

/**
 * منابع اختیاری قواعد (برند، فکت، کاتالوگ). نبودشان خطا نیست.
 * @param {string} configDir
 * @returns {{brand: Record<string, any>, facts: Record<string, any>, catalog: Record<string, any>, missing: string[]}}
 */
export function loadResources(configDir) {
  /** @type {string[]} */
  const missing = [];
  /**
   * @param {string} name
   * @param {Record<string, any>} fallback
   */
  const read = (name, fallback) => {
    const file = path.join(configDir, name);
    const parsed = readJsonSafe(file);
    if (!parsed.ok) {
      if (parsed.missing) missing.push(name);
      return fallback;
    }
    return parsed.value && typeof parsed.value === 'object' ? parsed.value : fallback;
  };
  return {
    brand: read('brand.json', {}),
    facts: read('facts.json', { facts: [] }),
    catalog: read('catalog.json', { products: [] }),
    missing,
  };
}

/**
 * فیلدهایی که اگر در payload باشند، زمان‌بندی بومی پلتفرم را فعال می‌کنند.
 * (ARCHITECTURE §۸.۵: عمداً ممنوع، چون کیل‌سوئیچ را بی‌اثر می‌کند.)
 */
const NATIVE_SCHEDULING_KEYS = ['scheduled_publish_time', 'publishAt', 'scheduledPublishTime'];

/**
 * جست‌وجوی بازگشتی کلیدهای زمان‌بندی بومی.
 * @param {unknown} value
 * @param {string} trail
 * @param {string[]} out
 * @returns {string[]}
 */
function findNativeScheduling(value, trail = '', out = []) {
  if (!value || typeof value !== 'object') return out;
  if (Array.isArray(value)) {
    value.forEach((item, index) => findNativeScheduling(item, `${trail}[${index}]`, out));
    return out;
  }
  for (const key of Object.keys(value)) {
    const here = trail ? `${trail}.${key}` : key;
    if (NATIVE_SCHEDULING_KEYS.includes(key)) out.push(here);
    findNativeScheduling(value[key], here, out);
  }
  return out;
}

/**
 * اعتبارسنجی کامل یک پست.
 *
 * @param {Record<string, any>} post
 * @param {{
 *   platforms: Array<Record<string, any>>,
 *   guardrails: Record<string, any>,
 *   resources?: {brand?: Record<string, any>, facts?: Record<string, any>, catalog?: Record<string, any>},
 *   now?: Date,
 * }} input
 * @returns {Promise<{ok: boolean, violations: Array<Record<string, any>>, bySeverity: {block: number, warn: number}}>}
 */
export async function validatePost(post, input) {
  const { checkPost } = await import('../lib/guardrails.mjs');
  const { checkLimits } = await import('../lib/limits.mjs');

  /** @type {Array<Record<string, any>>} */
  const violations = [];

  if (!post || typeof post !== 'object') {
    return {
      ok: false,
      violations: [{ code: 'POST_MISSING', reasonFa: 'پست داده نشده یا شیء نیست.', field: 'post', severity: 'block' }],
      bySeverity: { block: 1, warn: 0 },
    };
  }

  const guard = checkPost(post, input.guardrails, input.platforms, {
    brand: input.resources?.brand ?? {},
    facts: input.resources?.facts ?? {},
    catalog: input.resources?.catalog ?? {},
    now: input.now instanceof Date ? input.now : new Date(),
  });
  for (const violation of guard.violations ?? []) {
    violations.push({ ...violation, source: 'guardrails', severity: 'block' });
  }

  const limits = checkLimits(post, input.platforms);
  for (const violation of limits.violations ?? []) {
    violations.push({ ...violation, source: 'limits', severity: 'block' });
  }

  for (const where of findNativeScheduling(post?.payload)) {
    violations.push({
      code: 'E_NATIVE_SCHEDULING_FORBIDDEN',
      reasonFa: `زمان‌بندی بومی پلتفرم ممنوع است (${where}). انتشار فقط با زمان‌بند خودمان انجام می‌شود تا PAUSED همیشه کار کند.`,
      field: where,
      source: 'architecture',
      severity: 'block',
    });
  }

  const blocks = violations.filter((violation) => violation.severity !== 'warn').length;
  return { ok: violations.length === 0, violations, bySeverity: { block: blocks, warn: violations.length - blocks } };
}

/**
 * خلاصهٔ یک‌خطی فارسی برای چاپ در ترمینال.
 * @param {Record<string, any>} violation
 * @returns {string}
 */
export function describeViolation(violation) {
  const where = [violation.platformId, violation.field, violation.locale].filter(Boolean).join(' / ');
  const sample =
    Array.isArray(violation.sample) && violation.sample.length > 0
      ? ` — نمونه: «${violation.sample.slice(0, 2).join('»، «')}»`
      : '';
  return `${String(violation.code ?? 'UNKNOWN').padEnd(26, ' ')} ${violation.reasonFa ?? 'بدون دلیل'}${where ? ` [${where}]` : ''}${sample}`;
}
