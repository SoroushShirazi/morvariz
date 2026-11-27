/**
 * @file guard.mjs — تنها نقطهٔ تصمیم‌گیری ایمنی (بن‌بست مرکزی).
 *
 * این فایل قبل از هر کار دیگری صدا زده می‌شود و فقط یک جواب می‌دهد:
 * «حالت چیست و آیا اجازهٔ ادامه هست؟» هیچ ماژول دیگری نباید تصمیم بگیرد
 * که PAUSED/Dry-Run/Live یعنی چه؛ وگرنه دو منبع حقیقت ساخته می‌شود.
 *
 * ترتیب اولویت (SAFETY.md بند D1) بدون استثنا:
 *   ۱) runtime/PAUSED          → توقف کامل (exit 3)
 *   ۲) --dry-run یا DRY_RUN    → dry-run
 *   ۳) runtime/LIVE_ENABLED معتبر → live (فقط اگر مقصد تأیید شده باشد)
 *   ۴) هیچ‌کدام                 → dry-run (پیش‌فرض ایمن)
 *
 * چند قاعدهٔ سخت:
 *   • هر بررسی یک stat تازه است؛ هیچ نتیجه‌ای cache نمی‌شود.
 *   • خطای خواندن PAUSED (EPERM/EACCES/…) یعنی «متوقف»، نه «آزاد».
 *   • هیچ سوئیچ یا متغیر محیطی نمی‌تواند حالت را به live ببرد. فقط فایل
 *     LIVE_ENABLED این کار را می‌کند و آن هم با انقضای حداکثر ۷ روز.
 *   • اولین انتشار واقعی هر مقصد نیاز به فایل targets/<platformId>.confirmed دارد.
 */

import { readFile, stat } from 'node:fs/promises';
import path from 'node:path';

/** حداکثر عمر مجاز LIVE_ENABLED: هفت روز. */
export const LIVE_MAX_AGE_MS = 7 * 24 * 60 * 60 * 1000;

/** کدهای خروج تصمیم؛ با جدول CLI یکی هستند. */
export const GUARD_EXIT = Object.freeze({
  ok: 0,
  paused: 3,
  needsHuman: 7,
});

/**
 * مسیرهای امنیتی داخل runtime.
 * @param {string} runtimeDir
 * @returns {{paused: string, dryRun: string, liveEnabled: string, targetsDir: string}}
 */
export function runtimePaths(runtimeDir) {
  const base = path.resolve(String(runtimeDir ?? 'runtime'));
  return {
    paused: path.join(base, 'PAUSED'),
    dryRun: path.join(base, 'DRY_RUN'),
    liveEnabled: path.join(base, 'LIVE_ENABLED'),
    targetsDir: path.join(base, 'targets'),
  };
}

/**
 * آیا PAUSED وجود دارد؟ هر خطای خواندن به جز «فایل نیست» یعنی متوقف.
 *
 * @param {string} runtimeDir
 * @param {{statImpl?: (file: string) => Promise<any>}} [options] برای تست
 * @returns {Promise<{paused: boolean, reason: string, code: string, detail?: string}>}
 */
export async function isPaused(runtimeDir, options = {}) {
  const statImpl = options.statImpl ?? stat;
  const { paused: pausedFile } = runtimePaths(runtimeDir);
  try {
    const info = await statImpl(pausedFile);
    let detail = '';
    if (info && Number(info.size) > 0) {
      try {
        const raw = await readFile(pausedFile, 'utf8');
        detail = raw.trim().slice(0, 300);
      } catch {
        // محتوای فایل دلیل است، نه شرط؛ خواندنش شکست بخورد هم متوقف می‌مانیم.
      }
    }
    return {
      paused: true,
      code: 'PAUSED',
      reason: detail
        ? `توقف اضطراری فعال است: ${detail}`
        : 'فایل runtime/PAUSED وجود دارد؛ هیچ انتشار واقعی انجام نمی‌شود.',
      detail,
    };
  } catch (error) {
    if (error?.code === 'ENOENT') {
      return { paused: false, code: 'NOT_PAUSED', reason: 'فایل runtime/PAUSED نیست.' };
    }
    // EPERM/EACCES/EBUSY/… → fail closed. کیل‌سوئیچی که خوانده نشود، متوقف است.
    return {
      paused: true,
      code: 'E_GUARD_UNREADABLE',
      reason: `وضعیت runtime/PAUSED خوانده نشد (${error?.code ?? error?.message ?? 'خطای نامشخص'})؛ برای ایمنی، توقف تلقی می‌شود.`,
      detail: String(error?.code ?? ''),
    };
  }
}

/**
 * آیا فایل DRY_RUN هست؟ (خطای خواندن اینجا هم به سمت ایمنی می‌رود)
 * @param {string} runtimeDir
 * @returns {Promise<{present: boolean, reason: string}>}
 */
export async function isDryRunFile(runtimeDir) {
  const { dryRun } = runtimePaths(runtimeDir);
  try {
    await stat(dryRun);
    return { present: true, reason: 'فایل runtime/DRY_RUN وجود دارد.' };
  } catch (error) {
    if (error?.code === 'ENOENT') return { present: false, reason: 'فایل runtime/DRY_RUN نیست.' };
    return { present: true, reason: `وضعیت runtime/DRY_RUN خوانده نشد (${error?.code ?? 'خطا'})؛ برای ایمنی، dry-run تلقی می‌شود.` };
  }
}

/**
 * شناسهٔ پایهٔ مقصد: «linkedin-company:company» → «linkedin-company».
 * @param {string} platformId
 * @returns {string}
 */
export function basePlatformId(platformId) {
  return String(platformId ?? '').split(':')[0];
}

/**
 * آیا کلید در فهرست، همین مقصد را می‌رساند؟ (هم با اسلات، هم بدون آن)
 * @param {string} key
 * @param {string} platformId
 * @returns {boolean}
 */
function sameTarget(key, platformId) {
  if (!platformId) return false;
  return key === platformId || basePlatformId(key) === basePlatformId(platformId);
}

/**
 * خواندن و اعتبارسنجی runtime/LIVE_ENABLED.
 *
 * معتبر است اگر: JSON سالم باشد، expiresAt در آینده باشد، عمر مجاز از
 * grantedAt بیشتر از ۷ روز نباشد، identityHashes شیئی با دست‌کم یک مقدار
 * غیرخالی باشد، و اگر platformId داده شده باشد هم targets و هم
 * identityHashes آن مقصد را شامل شوند.
 *
 * @param {string} runtimeDir
 * @param {{platformId?: string, now?: Date}} [options]
 * @returns {Promise<{valid: boolean, code: string, reason: string, doc?: Record<string, any>, expiresAt?: string}>}
 */
export async function readLiveEnabled(runtimeDir, options = {}) {
  const { liveEnabled } = runtimePaths(runtimeDir);
  let raw;
  try {
    raw = await readFile(liveEnabled, 'utf8');
  } catch (error) {
    if (error?.code === 'ENOENT') {
      return { valid: false, code: 'NO_LIVE_KEY', reason: 'فایل runtime/LIVE_ENABLED وجود ندارد؛ حالت پیش‌فرض dry-run است.' };
    }
    return {
      valid: false,
      code: 'LIVE_KEY_UNREADABLE',
      reason: `فایل runtime/LIVE_ENABLED خوانده نشد (${error?.code ?? 'خطا'}); dry-run می‌مانیم.`,
    };
  }

  let doc;
  try {
    doc = JSON.parse(raw);
  } catch {
    return { valid: false, code: 'LIVE_KEY_MALFORMED', reason: 'فایل runtime/LIVE_ENABLED JSON معتبر نیست؛ dry-run می‌مانیم.' };
  }

  if (!doc || typeof doc !== 'object' || Array.isArray(doc)) {
    return { valid: false, code: 'LIVE_KEY_MALFORMED', reason: 'ساختار runtime/LIVE_ENABLED باید یک شیء JSON باشد.' };
  }

  const now = options.now instanceof Date ? options.now : new Date();
  const grantedAt = Date.parse(String(doc.grantedAt ?? ''));
  const expiresAt = Date.parse(String(doc.expiresAt ?? ''));

  if (!Number.isFinite(expiresAt)) {
    return { valid: false, code: 'LIVE_KEY_NO_EXPIRY', reason: 'LIVE_ENABLED فیلد expiresAt معتبر ندارد؛ dry-run می‌مانیم.' };
  }
  if (expiresAt <= now.getTime()) {
    return {
      valid: false,
      code: 'LIVE_KEY_EXPIRED',
      reason: `اعتبار LIVE_ENABLED در ${String(doc.expiresAt)} تمام شده است؛ برای انتشار واقعی باید دوباره صادر شود.`,
    };
  }

  const ageBase = Number.isFinite(grantedAt) ? grantedAt : now.getTime();
  if (expiresAt - ageBase > LIVE_MAX_AGE_MS) {
    return {
      valid: false,
      code: 'LIVE_KEY_TOO_LONG',
      reason: 'عمر LIVE_ENABLED بیش از ۷ روز است؛ فایل باید کوتاه‌عمر باشد.',
    };
  }

  const hashes = doc.identityHashes;
  const hashEntries = hashes && typeof hashes === 'object' && !Array.isArray(hashes) ? Object.entries(hashes) : [];
  if (hashEntries.length === 0 || hashEntries.some(([, value]) => typeof value !== 'string' || value.trim() === '')) {
    return {
      valid: false,
      code: 'LIVE_KEY_NO_IDENTITY',
      reason: 'LIVE_ENABLED باید identityHashes با مقدار غیرخالی داشته باشد؛ dry-run می‌مانیم.',
    };
  }

  const platformId = String(options.platformId ?? '');
  if (platformId) {
    const covered = hashEntries.some(([key]) => sameTarget(key, platformId));
    if (!covered) {
      return {
        valid: false,
        code: 'LIVE_KEY_IDENTITY_MISSING',
        reason: `LIVE_ENABLED برای مقصد ${platformId} هش هویت ندارد؛ dry-run می‌مانیم.`,
      };
    }
    const targets = Array.isArray(doc.targets) ? doc.targets.map(String) : [];
    if (!targets.some((target) => sameTarget(target, platformId))) {
      return {
        valid: false,
        code: 'LIVE_KEY_TARGET_MISSING',
        reason: `LIVE_ENABLED مقصد ${platformId} را در targets ندارد؛ dry-run می‌مانیم.`,
      };
    }
  }

  return {
    valid: true,
    code: 'LIVE_KEY_VALID',
    reason: `LIVE_ENABLED معتبر است (تا ${String(doc.expiresAt)}).`,
    doc,
    expiresAt: String(doc.expiresAt),
  };
}

/**
 * آیا اولین انتشار واقعی این مقصد قبلاً تأیید شده است؟
 * @param {string} runtimeDir
 * @param {string} platformId
 * @returns {Promise<{confirmed: boolean, file: string, reason: string}>}
 */
export async function isTargetConfirmed(runtimeDir, platformId) {
  const { targetsDir } = runtimePaths(runtimeDir);
  const id = String(platformId ?? '');
  // نام فایل با شناسهٔ پایه ساخته می‌شود تا با اسلات هم بخواند.
  const candidates = id.includes(':') ? [id, basePlatformId(id)] : [id];
  for (const candidate of candidates) {
    if (!candidate) continue;
    const file = path.join(targetsDir, `${candidate}.confirmed`);
    try {
      await stat(file);
      return { confirmed: true, file, reason: `مقصد ${candidate} قبلاً تأیید شده است.` };
    } catch (error) {
      if (error?.code !== 'ENOENT') {
        return { confirmed: false, file, reason: `تأیید مقصد خوانده نشد (${error?.code ?? 'خطا'}); برای ایمنی، تأییدنشده تلقی می‌شود.` };
      }
    }
  }
  return {
    confirmed: false,
    file: path.join(targetsDir, `${basePlatformId(id) || 'platform'}.confirmed`),
    reason: 'این مقصد برای اولین انتشار واقعی تأیید نشده است.',
  };
}

/**
 * تصمیم نهایی: حالت، دلیل فارسی، و کد خروج.
 *
 * @param {{argv?: string[], env?: Record<string, string | undefined>, runtimeDir: string, platformId?: string, now?: Date}} input
 * @returns {Promise<{
 *   mode: 'live'|'dry',
 *   reason: string,
 *   exitCode: number,
 *   code: string,
 *   liveKey?: Record<string, any>,
 *   targetFile?: string,
 * }>}
 */
export async function decide({ argv = [], env = {}, runtimeDir, platformId = '', now } = {}) {
  const argvList = Array.isArray(argv) ? argv.map(String) : String(argv).split(/\s+/).filter(Boolean);
  const cliDry = argvList.includes('--dry-run');

  // ۱) PAUSED مقدم است بر همه‌چیز، حتی بر --dry-run و LIVE_ENABLED.
  const paused = await isPaused(runtimeDir);
  if (paused.paused) {
    return {
      mode: 'dry',
      reason: paused.reason,
      exitCode: GUARD_EXIT.paused,
      code: paused.code,
    };
  }

  // ۲) پایین‌آوردن حالت: سوئیچ CLI، متغیر محیطی، یا فایل DRY_RUN.
  if (cliDry) {
    return {
      mode: 'dry',
      reason: 'سوئیچ --dry-run حالت را به dry-run پایین آورد.',
      exitCode: GUARD_EXIT.ok,
      code: 'CLI_DRY',
    };
  }
  if (String(env?.SOCIAL_STUDIO_FORCE_DRY ?? '') === '1') {
    return {
      mode: 'dry',
      reason: 'متغیر محیطی SOCIAL_STUDIO_FORCE_DRY=1 حالت را به dry-run پایین آورد.',
      exitCode: GUARD_EXIT.ok,
      code: 'ENV_FORCE_DRY',
    };
  }
  const dryFile = await isDryRunFile(runtimeDir);
  if (dryFile.present) {
    return {
      mode: 'dry',
      reason: `${dryFile.reason} تا وقتی این فایل هست، هیچ درخواست واقعی فرستاده نمی‌شود.`,
      exitCode: GUARD_EXIT.ok,
      code: 'DRY_RUN',
    };
  }

  // ۳) کلید زنده‌شدن: فقط فایل LIVE_ENABLED معتبر.
  const live = await readLiveEnabled(runtimeDir, { platformId, now });
  if (!live.valid) {
    return {
      mode: 'dry',
      reason: live.reason,
      exitCode: GUARD_EXIT.ok,
      code: live.code,
    };
  }

  // ۴) اولین انتشار واقعی هر مقصد تأیید جدا می‌خواهد.
  const target = await isTargetConfirmed(runtimeDir, platformId);
  if (!target.confirmed) {
    return {
      mode: 'dry',
      reason: [
        `⏸ ${target.reason}`,
        'برای ایمنی هیچ درخواستی فرستاده نمی‌شود.',
        `اول یک dry-run بگیرید و نتیجه را ببینید، بعد این فایل را بسازید: ${target.file}`,
      ].join(' '),
      exitCode: GUARD_EXIT.needsHuman,
      code: 'TARGET_UNCONFIRMED',
      liveKey: live.doc,
      targetFile: target.file,
    };
  }

  return {
    mode: 'live',
    reason: `کلید LIVE_ENABLED معتبر است و مقصد تأیید شده است (${live.expiresAt ?? ''}).`,
    exitCode: GUARD_EXIT.ok,
    code: 'LIVE',
    liveKey: live.doc,
  };
}
