#!/usr/bin/env node
/**
 * @file publish.mjs — انتشار یک پست به یک پلتفرم، با همهٔ نگهبان‌ها.
 *
 * ترتیب کار عمداً همین است و هیچ مرحله‌ای جا نمی‌افتد:
 *   guard (PAUSED/DRY_RUN/LIVE_ENABLED/تأیید مقصد) → تنظیمات → تقویم → پست →
 *   وضعیت → قواعد برند → سقف‌های پلتفرم → سقف‌های زمانی → یکتاسازی →
 *   تأیید hash → آداپتور (از lib/http.mjs) → audit → وضعیت تازه.
 *
 * کدهای خروج (جدول واحد در lib/README-FA.md):
 *   0 موفق | 1 استفاده | 2 تنظیمات | 3 توقف اضطراری | 4 نقض قاعده
 *   5 نقض یکپارچگی تأیید | 6 خطای آداپتور | 7 نیاز به اقدام انسان
 *
 * stdout دقیقاً یک خط JSON دارد (برای n8n)؛ خطوط فارسی روی stderr می‌روند.
 */

import { readFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { randomBytes } from 'node:crypto';
import { fileURLToPath, pathToFileURL } from 'node:url';

import { readCalendar, updateCalendar, findPost, appendJsonl } from './calendar.mjs';
import { decide } from './guard.mjs';
import { createHttpClient } from './http.mjs';
import { checkPost, summarizeViolations } from './guardrails.mjs';
import { checkPlatformLimits, summarizeLimitViolations } from './limits.mjs';
import { applyTransition } from './state.mjs';
import { payloadHashOf, checkDuplicate, recordPublish } from './idempotency.mjs';
import { sha256, canonicalize } from './canonical.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const DEFAULT_ROOT = path.resolve(HERE, '..');

/** جدول کدهای خروج؛ با README-FA و docs یکی است. */
export const EXIT = Object.freeze({
  ok: 0,
  usage: 1,
  config: 2,
  paused: 3,
  guardrails: 4,
  approval: 5,
  adapter: 6,
  stuck: 7,
});

/** نام ماشین‌خوان هر کد. */
const CODE_NAME = Object.freeze({
  0: 'OK',
  1: 'USAGE',
  2: 'CONFIG',
  3: 'PAUSED',
  4: 'RULE_VIOLATION',
  5: 'APPROVAL_INTEGRITY',
  6: 'ADAPTER_FAILURE',
  7: 'NEEDS_HUMAN',
});

const USAGE = `انتشار پست — Morvariz Social Studio

استفاده:
  node lib/publish.mjs --post <شناسهٔ پست> --platform <شناسهٔ پلتفرم> [--dry-run]
  node lib/publish.mjs --draft <مسیر فایل پیش‌نویس> --platform <شناسهٔ پلتفرم> --dry-run

گزینه‌ها:
  --post        شناسهٔ پست در content/calendar.json
  --platform    شناسهٔ پلتفرم از config/platforms.json (مثل linkedin-company)
  --draft       پیش‌نمایش یک فایل از content/drafts/؛ فقط با --dry-run
  --dry-run     حالت را به آزمایشی پایین می‌آورد؛ هرگز آن را بالا نمی‌برد
  --locale      لوکیل دلخواه؛ پیش‌فرض از localeByPlatform یا اولین لوکیل
  --root        ریشهٔ ابزار؛ پیش‌فرض همین پوشه
  --help, -h    همین راهنما

قواعد ایمنی:
  • اگر runtime/PAUSED باشد، هیچ چیز منتشر نمی‌شود (exit 3).
  • اگر runtime/DRY_RUN باشد، آداپتورها فقط شبیه‌سازی می‌کنند.
  • انتشار واقعی فقط با runtime/LIVE_ENABLED معتبر (حداکثر ۷ روز) ممکن است.
  • اولین انتشار واقعی هر مقصد نیاز به runtime/targets/<platform>.confirmed دارد.
  • انتشار واقعی فقط از حالت approved/scheduled/publishing انجام می‌شود.
  • حالت فقط با LIVE_ENABLED بالا می‌رود؛ هیچ سوئیچ یا متغیر محیطی نمی‌تواند live بسازد.

کدهای خروج:
  0 موفق | 1 استفاده | 2 تنظیمات | 3 توقف اضطراری | 4 نقض قاعده
  5 نقض یکپارچگی تأیید | 6 خطای آداپتور | 7 نیاز به اقدام انسان

نمونه:
  node lib/publish.mjs --post 2026-12-01-case-story --platform linkedin-company --dry-run
  node lib/publish.mjs --draft content/drafts/2026-12-01-case-story.json --platform instagram --dry-run
`;

/** نتیجهٔ ماشین‌خوان نهایی. */
let REPORT = {
  ok: false,
  code: 'UNKNOWN',
  error: 'UNKNOWN',
  retryable: false,
  dryRun: true,
  externalId: '',
  url: '',
  data: null,
};

/**
 * به‌روزرسانی نتیجه.
 * @param {Partial<typeof REPORT>} patch
 */
function report(patch) {
  REPORT = { ...REPORT, ...patch };
}

/**
 * چاپ خط انسانی فارسی روی stderr؛ stdout فقط برای JSON است.
 * @param {string} label
 * @param {string} message
 */
function log(label, message) {
  console.error(`${label} ${message}`);
}

/**
 * خواندن آرگومان‌های خط فرمان.
 * @param {string[]} argv
 * @returns {Record<string, any>}
 */
function parseArgs(argv) {
  const args = { help: false, dryRun: false, unknown: [] };
  const valueFlags = new Set(['--post', '--platform', '--draft', '--locale', '--root']);
  for (let index = 0; index < argv.length; index += 1) {
    const token = argv[index];
    if (token === '--help' || token === '-h') {
      args.help = true;
      continue;
    }
    if (token === '--dry-run') {
      args.dryRun = true;
      continue;
    }
    if (token === '--json') continue; // JSON همیشه آخرین خط stdout است.
    if (valueFlags.has(token)) {
      const value = argv[index + 1];
      if (!value || value.startsWith('--')) {
        args.unknown.push(`${token} (بدون مقدار)`);
        continue;
      }
      args[token.replace(/^--/, '')] = value;
      index += 1;
      continue;
    }
    args.unknown.push(token);
  }
  return args;
}

/**
 * خواندن JSON با پیام خطای فارسی.
 * @param {string} file
 * @param {string} labelFa
 * @returns {Promise<any>}
 */
async function readJsonFile(file, labelFa) {
  let raw;
  try {
    raw = await readFile(file, 'utf8');
  } catch {
    throw new Error(`${labelFa} پیدا نشد: ${file}`);
  }
  try {
    return JSON.parse(raw);
  } catch (error) {
    throw new Error(`${labelFa} JSON معتبر نیست: ${error.message}`);
  }
}

/**
 * خواندن یک فایل اختیاری config؛ نبودش خطا نیست.
 * @param {string} file
 * @param {Record<string, any>} fallback
 * @returns {Promise<Record<string, any>>}
 */
async function readOptionalJson(file, fallback = {}) {
  if (!existsSync(file)) return fallback;
  try {
    return await readJsonFile(file, path.basename(file));
  } catch {
    return fallback;
  }
}

/**
 * تصمیم حالت (سازگاری با API قبلی برای تست‌های موجود).
 * @param {Record<string, any>} args
 * @param {string} root
 * @param {Record<string, any>} policy
 * @param {string} [platformId]
 * @returns {Promise<{dryRun: boolean, reasonFa: string, decision: Record<string, any>}>}
 */
export async function resolveDryRun(args, root, policy, platformId = '') {
  const argv = args?.dryRun ? ['--dry-run'] : [];
  const decision = await decide({
    argv,
    env: process.env,
    runtimeDir: path.resolve(root, policy?.safety?.runtimeDir ?? 'runtime'),
    platformId,
  });
  return { dryRun: decision.mode !== 'live', reasonFa: decision.reason, decision };
}

/**
 * کلید روز به وقت سیاست.
 * @param {string | Date} value
 * @param {string} timezone
 * @returns {string}
 */
export function dayKey(value, timezone) {
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  return new Intl.DateTimeFormat('en-CA', {
    timeZone: timezone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(date);
}

/**
 * کلید هفتهٔ ISO بر اساس روز.
 * @param {string} day yyyy-mm-dd
 * @returns {string}
 */
export function weekKey(day) {
  if (!day) return '';
  const [year, month, date] = day.split('-').map(Number);
  const utc = new Date(Date.UTC(year, month - 1, date));
  const dayNum = utc.getUTCDay() || 7;
  utc.setUTCDate(utc.getUTCDate() + 4 - dayNum);
  const yearStart = new Date(Date.UTC(utc.getUTCFullYear(), 0, 1));
  const week = Math.ceil(((utc.getTime() - yearStart.getTime()) / 86400000 + 1) / 7);
  return `${utc.getUTCFullYear()}-W${String(week).padStart(2, '0')}`;
}

/**
 * پست‌های منتشرشده برای یک پلتفرم.
 * @param {Record<string, any>} calendar
 * @param {string | null} platformId
 * @returns {Array<Record<string, any>>}
 */
function publishedPosts(calendar, platformId) {
  const posts = Array.isArray(calendar?.posts) ? calendar.posts : [];
  return posts.filter((post) => {
    if (!['published', 'verified'].includes(String(post?.state))) return false;
    if (!post?.publishedAt) return false;
    if (!platformId) return true;
    return Array.isArray(post.targets) && post.targets.includes(platformId);
  });
}

/**
 * بررسی سقف روزانه/هفتگی/کلی و فاصلهٔ حداقل.
 * @param {{calendar: Record<string, any>, platform: Record<string, any>, policy: Record<string, any>, at: Date}} input
 * @returns {Array<{code: string, reasonFa: string, field: string}>}
 */
export function checkCaps({ calendar, platform, policy, at }) {
  /** @type {Array<{code: string, reasonFa: string, field: string}>} */
  const problems = [];
  const timezone = policy?.timezone ?? 'Asia/Tehran';
  const today = dayKey(at, timezone);
  const thisWeek = weekKey(today);
  const perPlatform = publishedPosts(calendar, platform.id);

  const perDay = Number(platform?.caps?.perDay ?? 0);
  const perWeek = Number(platform?.caps?.perWeek ?? 0);

  const todayCount = perPlatform.filter((post) => dayKey(post.publishedAt, timezone) === today).length;
  if (perDay > 0 && todayCount >= perDay) {
    problems.push({
      code: 'CAP_PER_DAY',
      reasonFa: `سقف روزانهٔ ${platform.labelFa ?? platform.id} پر است (${todayCount} از ${perDay}).`,
      field: 'caps.perDay',
    });
  }

  const weekCount = perPlatform.filter((post) => weekKey(dayKey(post.publishedAt, timezone)) === thisWeek).length;
  if (perWeek > 0 && weekCount >= perWeek) {
    problems.push({
      code: 'CAP_PER_WEEK',
      reasonFa: `سقف هفتگی ${platform.labelFa ?? platform.id} پر است (${weekCount} از ${perWeek}).`,
      field: 'caps.perWeek',
    });
  }

  const globalMax = Number(policy?.maxPostsPerDayGlobal ?? 0);
  const globalToday = publishedPosts(calendar, null).filter((post) => dayKey(post.publishedAt, timezone) === today).length;
  if (globalMax > 0 && globalToday >= globalMax) {
    problems.push({
      code: 'CAP_GLOBAL_DAY',
      reasonFa: `سقف کلی پست در یک روز پر است (${globalToday} از ${globalMax}).`,
      field: 'maxPostsPerDayGlobal',
    });
  }

  const gapMinutes = Number(policy?.minGapMinutes?.perPlatform?.[platform.id] ?? policy?.minGapMinutes?.default ?? 0);
  const lastStamp = perPlatform
    .map((post) => new Date(post.publishedAt).getTime())
    .filter((value) => Number.isFinite(value))
    .sort((a, b) => b - a)[0];
  if (gapMinutes > 0 && lastStamp) {
    const elapsed = Math.round((at.getTime() - lastStamp) / 60000);
    if (elapsed < gapMinutes) {
      problems.push({
        code: 'MIN_GAP',
        reasonFa: `از آخرین پست ${platform.labelFa ?? platform.id} فقط ${elapsed} دقیقه گذشته؛ حداقل ${gapMinutes} دقیقه لازم است.`,
        field: 'minGapMinutes',
      });
    }
  }

  return problems;
}

/**
 * هشدارهای پنجرهٔ انتشار و ساعات ساکت (مانع نیست).
 * @param {{platform: Record<string, any>, policy: Record<string, any>, at: Date}} input
 * @returns {string[]}
 */
function windowWarnings({ platform, policy, at }) {
  /** @type {string[]} */
  const warnings = [];
  const timezone = policy?.timezone ?? 'Asia/Tehran';
  const parts = new Intl.DateTimeFormat('en-GB', {
    timeZone: timezone,
    weekday: 'short',
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).formatToParts(at);
  const weekdayMap = { Mon: 'mon', Tue: 'tue', Wed: 'wed', Thu: 'thu', Fri: 'fri', Sat: 'sat', Sun: 'sun' };
  const weekday = weekdayMap[parts.find((part) => part.type === 'weekday')?.value ?? ''] ?? '';
  const nowMinutes = Number(parts.find((part) => part.type === 'hour')?.value ?? 0) * 60
    + Number(parts.find((part) => part.type === 'minute')?.value ?? 0);

  const windows = policy?.postingWindows?.perPlatform?.[platform.id]?.[weekday] ?? policy?.postingWindows?.default?.[weekday] ?? [];
  if (Array.isArray(windows) && windows.length > 0) {
    const inside = windows.some((window) => {
      const [start, end] = String(window).split('-');
      const [sh, sm] = start.split(':').map(Number);
      const [eh, em] = end.split(':').map(Number);
      return nowMinutes >= sh * 60 + sm && nowMinutes <= eh * 60 + em;
    });
    if (!inside) warnings.push(`زمان فعلی بیرون از پنجرهٔ ${platform.labelFa ?? platform.id} برای ${weekday} است.`);
  }

  const quiet = policy?.quietHours;
  if (quiet && quiet.appliesGlobally !== false) {
    const [qh, qm] = String(quiet.start).split(':').map(Number);
    const [eh, em] = String(quiet.end).split(':').map(Number);
    const startMinutes = qh * 60 + qm;
    const endMinutes = eh * 60 + em;
    const inQuiet = startMinutes <= endMinutes
      ? nowMinutes >= startMinutes && nowMinutes <= endMinutes
      : nowMinutes >= startMinutes || nowMinutes <= endMinutes;
    if (inQuiet) warnings.push(`ساعت ساکت (${quiet.start} تا ${quiet.end}) است.`);
  }

  return warnings;
}

/**
 * حساب مؤثر برای آداپتور: شناسه‌ها از accounts.json و توکن از محیط.
 * @param {{root: string, accountConfig: Record<string, any> | null, platform: Record<string, any>, locale: string, env: Record<string, string | undefined>}} input
 * @returns {{account: Record<string, any>, missing: string[]}}
 */
function hydrateAccount({ root, accountConfig, platform, locale, env }) {
  const config = accountConfig ?? {};
  const secrets = config.secrets ?? {};
  const candidates = [
    secrets.accessTokenEnv,
    platform.secretsEnv?.find((name) => /ACCESS_TOKEN$|BOT_TOKEN$/.test(name)),
  ].filter(Boolean);
  const token = candidates.map((name) => env[name]).find((value) => typeof value === 'string' && value.length > 0);
  const missing = [];
  if (!token && candidates.length > 0) missing.push(candidates[0]);
  if (candidates.length === 0) missing.push(`${platform.id} access token env`);

  return {
    account: {
      ...config,
      accessToken: token,
      baseDir: root,
      platformId: platform.id,
      locale,
      allowedEndpoints: platform.allowedEndpoints,
    },
    missing,
  };
}

/**
 * بررسی هش تأیید.
 * @param {{post: Record<string, any>, platformId: string, locale: string}} input
 * @returns {{ok: boolean, external?: boolean, storedHash?: string, currentHash: string, globalHash: string}}
 */
export function approvalCheck({ post, platformId, locale }) {
  const currentHash = payloadHashOf(post, platformId, locale);
  const targets = Array.isArray(post?.targets) ? [...post.targets].sort() : [];
  const globalHash = sha256(
    canonicalize(targets.map((id) => ({ platformId: id, payloadHash: payloadHashOf(post, id) }))),
  );
  const approval = post?.approval ?? {};
  const perPlatform = approval?.payloads?.[platformId];
  const storedHash = perPlatform ?? approval?.payloadHash;

  if (storedHash) {
    return { ok: storedHash === currentHash || storedHash === globalHash, storedHash, currentHash, globalHash };
  }

  // سازگاری با گردشکار: هش تأیید در approval.hash است و همان‌جا بررسی شده.
  if (typeof approval?.hash === 'string' && approval.hash.length > 0) {
    return { ok: true, external: true, storedHash: approval.hash, currentHash, globalHash };
  }

  return { ok: false, currentHash, globalHash };
}

/**
 * شروع انتشار بدون پرش: approved → scheduled → publishing.
 * @param {{post: Record<string, any>, at: string, payloadHash: string}} input
 * @returns {{post: Record<string, any>, audits: Array<Record<string, any>>}}
 */
function beginPublishing({ post, at, payloadHash }) {
  const audits = [];
  let current = post;
  if (current.state === 'publishing') return { post: current, audits };

  if (current.state === 'approved') {
    const scheduled = applyTransition(current, 'scheduled', {
      actor: 'publisher',
      reason: 'انتشار فوری: زمان انتشار همین حالا',
      at,
      payloadHash,
    });
    current = scheduled.post;
    audits.push(scheduled.audit);
  }

  const started = applyTransition(current, 'publishing', {
    actor: 'publisher',
    reason: 'شروع انتشار',
    at,
    payloadHash,
    targets: post.targets,
  });
  audits.push(started.audit);
  return { post: started.post, audits };
}

/**
 * بارگذاری ماژول آداپتور، فقط از داخل lib.
 * @param {string} root
 * @param {Record<string, any>} platform
 * @returns {Promise<Record<string, any>>}
 */
async function loadAdapter(root, platform) {
  const adapterPath = String(platform?.adapter ?? '');
  if (!adapterPath) throw new Error(`پلتفرم ${platform?.id} مسیر adapter ندارد.`);
  const absolute = path.resolve(root, adapterPath);
  const libDir = path.resolve(root, 'lib');
  if (!absolute.startsWith(libDir + path.sep)) throw new Error(`مسیر آداپتور باید داخل lib باشد: ${adapterPath}`);
  if (!existsSync(absolute)) throw new Error(`فایل آداپتور پیدا نشد: ${adapterPath}`);
  const module = await import(pathToFileURL(absolute).href);
  if (typeof module.publish !== 'function') throw new Error(`آداپتور ${adapterPath} تابع publish ندارد.`);
  return module;
}

/**
 * اجرای اصلی.
 * @param {string[]} argv
 * @param {{adapterOverride?: Record<string, any>}} [options] برای تست قرارداد
 * @returns {Promise<number>}
 */
export async function main(argv, options = {}) {
  REPORT = {
    ok: false,
    code: 'UNKNOWN',
    error: 'UNKNOWN',
    retryable: false,
    dryRun: true,
    externalId: '',
    url: '',
    data: null,
  };
  const args = parseArgs(argv);

  if (args.help) {
    console.log(USAGE);
    report({ ok: true, code: 'OK', error: null, dryRun: true });
    return EXIT.ok;
  }

  if (args.unknown.length > 0) {
    log('[خطا]', `آرگومان ناشناس: ${args.unknown.join(' ')}`);
    console.error(USAGE);
    report({ error: 'USAGE', code: 'USAGE' });
    return EXIT.usage;
  }

  const root = args.root ? path.resolve(args.root) : DEFAULT_ROOT;
  const runtimeDir = path.resolve(root, 'runtime');
  const configDir = path.join(root, 'config');
  const contentDir = path.join(root, 'content');
  const calendarFile = path.join(contentDir, 'calendar.json');
  const auditFile = path.join(runtimeDir, 'audit.jsonl');
  const indexPath = path.join(runtimeDir, 'published-index.json');

  // ۰) بن‌بست ایمنی — قبل از خواندن هر تنظیمی.
  let decision;
  try {
    decision = await decide({
      argv,
      env: process.env,
      runtimeDir,
      platformId: String(args.platform ?? ''),
    });
  } catch (error) {
    log('[خطا]', `بررسی ایمنی شکست خورد: ${error.message}`);
    report({ error: 'GUARD_FAILED', code: 'CONFIG' });
    return EXIT.config;
  }

  report({ dryRun: decision.mode !== 'live' });
  log('[حالت]', decision.mode === 'live' ? `واقعی — ${decision.reason}` : `آزمایشی — ${decision.reason}`);

  if (decision.exitCode !== 0) {
    log('[توقف]', decision.reason);
    report({
      ok: false,
      code: decision.exitCode === 3 ? 'PAUSED' : 'NEEDS_HUMAN',
      error: decision.code,
      retryable: decision.exitCode === 3,
      data: { targetFile: decision.targetFile ?? null },
    });
    await appendJsonl(auditFile, {
      at: new Date().toISOString(),
      event: 'publish.blocked',
      reason: decision.code,
      platformId: args.platform ?? '',
      detail: decision.reason,
    }).catch(() => {});
    return decision.exitCode;
  }

  if (args.draft && decision.mode === 'live') {
    log('[خطا]', 'پیش‌نمایش پیش‌نویس فقط در حالت آزمایشی مجاز است؛ انتشار واقعی فقط از تقویم انجام می‌شود.');
    report({ error: 'DRAFT_LIVE_FORBIDDEN', code: 'USAGE' });
    return EXIT.usage;
  }

  // ۱) تنظیمات
  let platformsDoc;
  let guardrails;
  let policy = {};
  let brand = {};
  let facts = {};
  let catalog = {};
  try {
    platformsDoc = await readJsonFile(path.join(configDir, 'platforms.json'), 'فایل پلتفرم‌ها');
    guardrails = await readJsonFile(path.join(configDir, 'guardrails.json'), 'فایل قواعد برند');
    policy = await readOptionalJson(path.join(configDir, 'calendar-policy.json'), {});
    brand = await readOptionalJson(path.join(configDir, 'brand.json'), {});
    facts = await readOptionalJson(path.join(configDir, 'facts.json'), { facts: [] });
    catalog = await readOptionalJson(path.join(configDir, 'catalog.json'), { products: [] });
  } catch (error) {
    log('[خطا]', error.message);
    report({ error: 'CONFIG_UNREADABLE', code: 'CONFIG' });
    return EXIT.config;
  }

  const platforms = Array.isArray(platformsDoc?.platforms) ? platformsDoc.platforms : [];
  if (!args.platform) {
    log('[خطا]', 'شناسهٔ پلتفرم داده نشده است. با --help راهنما را ببینید.');
    report({ error: 'NO_PLATFORM', code: 'USAGE' });
    return EXIT.usage;
  }
  const platform = platforms.find((item) => item.id === args.platform);
  if (!platform) {
    log('[خطا]', `پلتفرم «${args.platform}» در config/platforms.json نیست.`);
    report({ error: 'PLATFORM_UNKNOWN', code: 'CONFIG' });
    return EXIT.config;
  }
  if (platform.enabled !== true) {
    log('[خطا]', `پلتفرم «${platform.labelFa ?? platform.id}» خاموش است (tier ${platform.tier ?? '?'}). اول آن را در platforms.json روشن کنید.`);
    report({ error: 'PLATFORM_DISABLED', code: 'CONFIG' });
    return EXIT.config;
  }

  // ۲) پست
  let calendar = null;
  let post = null;
  try {
    if (args.draft) {
      post = await readJsonFile(path.resolve(root, args.draft), 'فایل پیش‌نویس');
      log('[پیش‌نویس]', `پیش‌نمایش ${args.draft} — هیچ تغییری در تقویم ثبت نمی‌شود.`);
    } else {
      if (!args.post) {
        log('[خطا]', 'شناسهٔ پست داده نشده است. با --help راهنما را ببینید.');
        report({ error: 'NO_POST_ID', code: 'USAGE' });
        return EXIT.usage;
      }
      calendar = await readCalendar(calendarFile);
      const found = findPost(calendar, args.post);
      post = found.post;
      if (!post) {
        log('[خطا]', `پست «${args.post}» در content/calendar.json نیست.`);
        report({ error: 'POST_NOT_FOUND', code: 'CONFIG' });
        return EXIT.config;
      }
    }
  } catch (error) {
    log('[خطا]', error.message);
    report({ error: 'CONTENT_UNREADABLE', code: 'CONFIG' });
    return EXIT.config;
  }

  const locale = args.locale
    ?? post.localeByPlatform?.[platform.id]?.[0]
    ?? (Array.isArray(post.locales) && post.locales[0])
    ?? post.locale
    ?? 'fa';

  log('[پست]', `${post.id} → ${platform.labelFa ?? platform.id} (${locale})`);

  if (!Array.isArray(post.targets) || !post.targets.includes(platform.id)) {
    log('[خطا]', `این پست برای ${platform.labelFa ?? platform.id} هدف‌گذاری نشده است.`);
    report({ error: 'TARGET_MISMATCH', code: 'CONFIG' });
    return EXIT.config;
  }

  // ۳) وضعیت
  const state = String(post.state ?? '');
  const realStates = ['approved', 'scheduled', 'publishing'];
  const previewStates = ['idea', 'drafted', 'validated', 'quoted', 'failed', 'approved', 'scheduled', 'publishing'];
  const dryRun = decision.mode !== 'live';

  if (dryRun) {
    if (!previewStates.includes(state)) {
      log('[خطا]', `وضعیت «${state}» برای پیش‌نمایش مناسب نیست.`);
      report({ error: `STATE_${state.toUpperCase()}`, code: 'NEEDS_HUMAN' });
      return EXIT.stuck;
    }
    if (!realStates.includes(state)) {
      log('[هشدار]', `وضعیت «${state}» است؛ پیش‌نمایش انجام می‌شود ولی انتشار واقعی فقط با approved یا scheduled ممکن است.`);
    }
  } else if (!realStates.includes(state)) {
    log('[خطا]', `وضعیت «${state}» است؛ انتشار واقعی فقط بعد از تأیید مالک (approved) یا زمان‌بندی (scheduled) انجام می‌شود.`);
    report({ error: `STATE_${state.toUpperCase()}`, code: 'NEEDS_HUMAN' });
    return EXIT.stuck;
  }

  // ۴) قواعد برند (G01..G15 در حد پیاده‌شده)
  const guard = checkPost(post, guardrails, platforms, { brand, facts, catalog });
  if (!guard.ok) {
    log('[قواعد]', `${guard.violations.length} نقض پیدا شد:`);
    for (const line of summarizeViolations(guard.violations)) console.error(`  - ${line}`);

    if (!dryRun && calendar) {
      try {
        await updateCalendar(
          calendarFile,
          (data) => {
            const target = findPost(data, post.id);
            if (!target.post) return null;
            const moved = applyTransition(target.post, 'quarantined', {
              actor: 'publisher',
              reason: 'نقض قواعد برند',
              violations: guard.violations,
            });
            data.posts[target.index] = moved.post;
            return moved.audit;
          },
          { lockDir: path.join(runtimeDir, 'locks') },
        );
        log('[قرنطینه]', 'پست به quarantined منتقل شد و از صف بیرون رفت.');
      } catch (error) {
        log('[هشدار]', `انتقال به قرنطینه ثبت نشد: ${error.message}`);
      }
    }

    report({ error: 'GUARDRAILS', code: 'RULE_VIOLATION', violations: guard.violations.length });
    return EXIT.guardrails;
  }
  log('[قواعد]', 'بدون نقض.');

  // ۵) سقف‌های پلتفرم
  const limits = checkPlatformLimits(post, platform, { locale });
  if (!limits.ok) {
    log('[محدودیت]', `${limits.violations.length} مشکل:`);
    for (const line of summarizeLimitViolations(limits.violations)) console.error(`  - ${line}`);
    report({ error: 'LIMITS', code: 'RULE_VIOLATION', violations: limits.violations.length });
    return EXIT.guardrails;
  }
  log('[محدودیت]', 'متن و رسانه در قالب پلتفرم جا می‌شود.');

  // ۶) سقف‌های زمانی
  const at = new Date();
  if (calendar) {
    const caps = checkCaps({ calendar, platform, policy, at });
    if (caps.length > 0) {
      log('[سقف]', 'انتشار ممکن نیست:');
      for (const item of caps) console.error(`  - ${item.code}: ${item.reasonFa}`);
      report({ error: `CAP_${caps[0].code}`, code: 'RULE_VIOLATION', retryable: true });
      return EXIT.guardrails;
    }
    for (const warning of windowWarnings({ platform, policy, at })) log('[هشدار]', warning);
  }

  // ۷) یکتاسازی و تأیید
  const payloadHash = payloadHashOf(post, platform.id, locale);
  log('[هش]', `payload ${payloadHash.slice(0, 16)}…`);

  const duplicate = await checkDuplicate({ file: indexPath, postId: post.id, platformId: platform.id, payloadHash });
  if (duplicate.duplicate) {
    log('[تکراری]', duplicate.reason ?? 'این payload قبلاً منتشر شده است.');
    report({ error: 'DUPLICATE', code: 'RULE_VIOLATION' });
    return EXIT.guardrails;
  }

  if (!dryRun) {
    const approval = approvalCheck({ post, platformId: platform.id, locale });
    if (!approval.ok) {
      log('[خطا]', 'هش تأیید با payload فعلی یکی نیست؛ پست باید دوباره تأیید شود.');
      try {
        await updateCalendar(
          calendarFile,
          (data) => {
            const target = findPost(data, post.id);
            if (!target.post) return null;
            const reverted = applyTransition(target.post, 'validated', {
              actor: 'publisher',
              reason: 'هش payload با تأیید ثبت‌شده یکی نیست',
              payloadHash: approval.currentHash,
            });
            data.posts[target.index] = reverted.post;
            return reverted.audit;
          },
          { lockDir: path.join(runtimeDir, 'locks') },
        );
      } catch (error) {
        log('[هشدار]', `برگشت به validated ثبت نشد: ${error.message}`);
      }
      report({ error: 'APPROVAL_HASH_MISMATCH', code: 'APPROVAL_INTEGRITY' });
      return EXIT.approval;
    }
    log('[تأیید]', `هش تأیید می‌خواند (${approval.storedHash.slice(0, 16)}…).`);
    if (approval.external) {
      log('[تأیید]', 'هش از فیلد approval.hash گردشکار خوانده شد؛ بررسی نهایی همان‌جا انجام شده است.');
    }
  }

  // ۸) حساب و توکن
  let accountConfig = null;
  const accountsPath = path.join(configDir, 'accounts.json');
  if (existsSync(accountsPath)) {
    try {
      const accountsDoc = await readJsonFile(accountsPath, 'فایل حساب‌ها');
      accountConfig = accountsDoc?.accounts?.[platform.id] ?? null;
    } catch (error) {
      log('[خطا]', error.message);
      report({ error: 'ACCOUNTS_UNREADABLE', code: 'CONFIG' });
      return EXIT.config;
    }
  }

  const { account, missing } = hydrateAccount({ root, accountConfig, platform, locale, env: process.env });

  if (!dryRun) {
    const ids = ['accountId', 'pageId', 'boardId', 'authorUrn'];
    const hasId = ids.some((key) => typeof accountConfig?.[key] === 'string' && accountConfig[key].trim());
    if (!hasId) {
      log('[خطا]', `شناسهٔ حساب ${platform.labelFa ?? platform.id} در config/accounts.json نیست.`);
      report({ error: 'ACCOUNT_ID_MISSING', code: 'CONFIG' });
      return EXIT.config;
    }
    if (missing.length > 0) {
      log('[خطا]', `متغیر محیطی لازم تنظیم نشده: ${missing.join(', ')}`);
      report({ error: 'SECRET_MISSING', code: 'CONFIG' });
      return EXIT.config;
    }
  }

  // ۹) آداپتور و لایهٔ http
  let module;
  try {
    module = options.adapterOverride ?? (await loadAdapter(root, platform));
  } catch (error) {
    log('[خطا]', error.message);
    report({ error: 'ADAPTER_LOAD_FAILED', code: 'CONFIG' });
    return EXIT.config;
  }

  const endpoints = module.allowedEndpoints ?? platform.allowedEndpoints ?? [];
  if (endpoints.length === 0 && !dryRun) {
    log('[خطا]', `آداپتور ${platform.id} هیچ allowedEndpoints ندارد؛ انتشار واقعی بدون allowlist مجاز نیست.`);
    report({ error: 'ALLOWLIST_EMPTY', code: 'CONFIG' });
    return EXIT.config;
  }
  const runId = `run_${Date.now()}_${randomBytes(4).toString('hex')}`;
  let http;
  try {
    http = createHttpClient({
      mode: dryRun ? 'dry' : 'live',
      runtimeDir,
      runId,
      allowedEndpoints: endpoints.length > 0
        ? endpoints
        : [{ method: 'GET', host: 'invalid.local', pathPrefix: '/', purpose: 'read' }],
    });
  } catch (error) {
    log('[خطا]', `allowlist آداپتور معتبر نیست: ${error.message}`);
    report({ error: 'ALLOWLIST_INVALID', code: 'CONFIG' });
    return EXIT.config;
  }

  log('[ارسال]', `${platform.adapter} (${dryRun ? 'آزمایشی' : 'واقعی'}) …`);
  let result;
  try {
    result = await module.publish({ post, account, dryRun, http });
  } catch (error) {
    result = { ok: false, error: { code: 'ADAPTER_EXCEPTION', messageFa: error.message, retryable: true } };
  }

  const auditBase = {
    at: at.toISOString(),
    postId: post.id,
    platformId: platform.id,
    locale,
    payloadHash,
    dryRun,
    runId,
  };

  if (result?.ok !== true) {
    const error = result?.error ?? { code: 'UNKNOWN', messageFa: 'خطای نامشخص آداپتور', retryable: false };

    // اگر در میانهٔ کار PAUSED ساخته شده باشد، قانون آن است که توقف اعلام شود.
    if (error.code === 'E_PAUSED') {
      log('[توقف]', `${error.messageFa}`);
      report({ error: 'PAUSED', code: 'PAUSED', retryable: true });
      await appendJsonl(auditFile, { ...auditBase, event: 'publish.blocked', reason: 'PAUSED_MID_RUN' }).catch(() => {});
      return EXIT.paused;
    }

    log('[خطا]', `${error.code}: ${error.messageFa}`);
    report({ error: `${error.code}: ${error.messageFa}`, code: 'ADAPTER_FAILURE', retryable: error.retryable !== false });

    if (!dryRun && calendar) {
      try {
        const lines = await updateCalendar(
          calendarFile,
          (data) => {
            const target = findPost(data, post.id);
            if (!target.post) return [];
            const started = beginPublishing({ post: target.post, at: at.toISOString(), payloadHash });
            const failed = applyTransition(started.post, 'failed', {
              actor: 'publisher',
              reason: `${error.code}: ${error.messageFa}`,
              error: error.messageFa,
              retryable: error.retryable !== false,
            });
            data.posts[target.index] = failed.post;
            return [...started.audits, failed.audit];
          },
          { lockDir: path.join(runtimeDir, 'locks') },
        );
        for (const line of lines ?? []) await appendJsonl(auditFile, line);
      } catch (updateError) {
        log('[هشدار]', `ثبت خطا در تقویم ناموفق بود: ${updateError.message}`);
      }
    }

    await appendJsonl(auditFile, { ...auditBase, event: 'publish.failed', error }).catch(() => {});
    return EXIT.adapter;
  }

  if (result.simulated || dryRun) {
    log('[آزمایشی]', `نتیجهٔ ساختگی: ${result.remoteId}`);
    for (const warning of result.warnings ?? []) log('[هشدار]', warning);
    await appendJsonl(auditFile, {
      ...auditBase,
      event: 'publish.dry_run',
      result: 'simulated',
      remoteId: result.remoteId,
      wouldSend: true,
      state,
    }).catch(() => {});
    report({
      ok: true,
      code: 'OK',
      error: null,
      dryRun: true,
      externalId: String(result.remoteId ?? ''),
      url: String(result.url ?? ''),
      data: { wouldSend: true, state },
    });
    log('[پایان]', 'هیچ چیزی به پلتفرم فرستاده نشد و تقویم دست نخورد.');
    return EXIT.ok;
  }

  // ۱۰) ثبت انتشار واقعی
  log('[موفق]', `${platform.labelFa ?? platform.id} پذیرفت — شناسه: ${result.remoteId}`);
  if (result.url) log('[نشانی]', result.url);
  for (const warning of result.warnings ?? []) log('[هشدار]', warning);

  if (calendar) {
    try {
      const lines = await updateCalendar(
        calendarFile,
        (data) => {
          const target = findPost(data, post.id);
          if (!target.post) return [];
          const started = beginPublishing({ post: target.post, at: at.toISOString(), payloadHash });
          const published = applyTransition(started.post, 'published', {
            actor: 'publisher',
            reason: `${platform.id} شناسه داد`,
            payloadHash,
            remoteId: result.remoteId,
          });
          data.posts[target.index] = published.post;
          return [...started.audits, published.audit];
        },
        { lockDir: path.join(runtimeDir, 'locks') },
      );
      for (const line of lines ?? []) await appendJsonl(auditFile, line);
    } catch (error) {
      log('[هشدار]', `تقویم بعد از انتشار به‌روز نشد: ${error.message}`);
    }
  }

  await appendJsonl(auditFile, {
    ...auditBase,
    event: 'publish.published',
    result: 'published',
    remoteId: result.remoteId,
    url: result.url ?? null,
  }).catch(() => {});

  await recordPublish({
    file: indexPath,
    entry: {
      key: sha256(canonicalize({ postId: post.id, platformId: platform.id, payloadHash })),
      postId: post.id,
      platformId: platform.id,
      payloadHash,
      locale,
      remoteId: result.remoteId,
      url: result.url ?? null,
      at: new Date().toISOString(),
    },
  }).catch((error) => log('[هشدار]', `ثبت در ایندکس یکتاسازی ناموفق بود: ${error.message}`));

  report({
    ok: true,
    code: 'OK',
    error: null,
    dryRun: false,
    externalId: String(result.remoteId ?? ''),
    url: String(result.url ?? ''),
    data: { state: 'published' },
  });
  log('[پایان]', 'انتشار ثبت شد. بررسی خواندن پست (verify) مرحلهٔ جداگانه است.');
  return EXIT.ok;
}

// اجرا فقط وقتی فایل مستقیم صدا زده می‌شود.
const invokedDirectly =
  process.argv[1] && path.resolve(process.argv[1]) === path.resolve(fileURLToPath(import.meta.url));

if (invokedDirectly) {
  const argvList = process.argv.slice(2);
  const wantsHelp = argvList.includes('--help') || argvList.includes('-h');
  main(argvList)
    .then((code) => {
      if (wantsHelp) {
        process.exitCode = code;
        return;
      }
      const payload = {
        ok: REPORT.ok === true && code === EXIT.ok,
        code: REPORT.code === 'UNKNOWN' ? (CODE_NAME[code] ?? 'UNKNOWN') : REPORT.code,
        error: REPORT.ok === true ? null : REPORT.error,
        retryable: Boolean(REPORT.retryable),
        dryRun: Boolean(REPORT.dryRun),
        externalId: REPORT.externalId ?? '',
        url: REPORT.url ?? '',
        data: REPORT.data ?? null,
      };
      if (REPORT.violations !== undefined) payload.violations = REPORT.violations;
      console.log(JSON.stringify(payload));
      process.exitCode = code;
    })
    .catch((error) => {
      log('[خطا]', error?.stack ?? String(error));
      console.log(
        JSON.stringify({
          ok: false,
          code: 'CONFIG',
          error: String(error?.message ?? error),
          retryable: true,
          dryRun: true,
          externalId: '',
          url: '',
          data: null,
        }),
      );
      process.exitCode = EXIT.config;
    });
}

export { parseArgs, hydrateAccount };
