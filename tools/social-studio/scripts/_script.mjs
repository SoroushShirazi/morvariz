/**
 * @file _script.mjs — زیرساخت مشترک اسکریپت‌های عملیاتی.
 *
 * چرا: یازده اسکریپت جدید باید یک قرارداد داشته باشند — همان قرارداد
 * ARCHITECTURE §۸.۳: خروجی انسانی فارسی روی stderr، یک خط JSON روی stdout
 * وقتی `--json` هست، و کد خروج از جدول `lib/publish.mjs`.
 *
 * این فایل هیچ منطق تجاری ندارد؛ فقط خواندن فایل، پارس آرگومان و چاپ.
 * قواعد ایمنی و تقویم از `lib/` می‌آیند و این‌جا تکرار نمی‌شوند.
 */

import fs from 'node:fs';
import path from 'node:path';

import {
  P,
  bad,
  emitJson,
  exists,
  head,
  info,
  isJsonMode,
  isMain,
  num,
  ok,
  readJsonSafe,
  say,
  setJsonMode,
  warn,
} from './_cli.mjs';

// جدول کد خروج از خودِ انتشارکننده می‌آید تا دو جدول نداشته باشیم.
export { EXIT } from '../lib/publish.mjs';

/** کد خروج، برای import در اسکریپت‌ها. */
export const EXIT_CODES = Object.freeze({
  ok: 0,
  usage: 1,
  config: 2,
  paused: 3,
  guardrails: 4,
  approval: 5,
  adapter: 6,
  stuck: 7,
});

/**
 * پارس آرگومان با پشتیبانی هم‌زمان `--key value` و `--key=value`.
 *
 * @param {string[]} argv
 * @param {{values?: string[], flags?: string[]}} spec
 *   values: سوئیچ‌هایی که مقدار می‌گیرند؛ flags: سوئیچ‌های بی‌مقدار.
 *   `--help`, `-h`, `--json` همیشه پذیرفته می‌شوند.
 * @returns {{values: Record<string, string>, flags: Set<string>, rest: string[], unknown: string[]}}
 */
export function parseArgv(argv, spec = {}) {
  const valueKeys = new Set(spec.values ?? []);
  const flagKeys = new Set(['help', 'json', ...(spec.flags ?? [])]);
  /** @type {Record<string, string>} */
  const values = {};
  const flags = new Set();
  /** @type {string[]} */
  const rest = [];
  /** @type {string[]} */
  const unknown = [];

  for (let index = 0; index < argv.length; index += 1) {
    const token = String(argv[index]);
    if (token === '-h') {
      flags.add('help');
      continue;
    }
    if (!token.startsWith('--')) {
      rest.push(token);
      continue;
    }
    const eq = token.indexOf('=');
    if (eq > 0) {
      const key = token.slice(2, eq);
      const value = token.slice(eq + 1);
      if (valueKeys.has(key)) values[key] = value;
      else if (flagKeys.has(key)) flags.add(key);
      else unknown.push(token);
      continue;
    }
    const key = token.slice(2);
    if (valueKeys.has(key)) {
      const next = argv[index + 1];
      if (next === undefined || String(next).startsWith('--')) {
        unknown.push(`${token} (مقدار ندارد)`);
        continue;
      }
      values[key] = String(next);
      index += 1;
      continue;
    }
    if (flagKeys.has(key)) flags.add(key);
    else unknown.push(token);
  }

  return { values, flags, rest, unknown };
}

/**
 * فعال‌کردن حالت JSON اگر `--json` داده شده باشد.
 * @param {{flags: Set<string>}} args
 */
export function applyJsonMode(args) {
  if (args.flags.has('json')) setJsonMode(true);
}

/**
 * چاپ راهنما و خروج با کد ۰.
 * @param {string} text
 * @param {number} [code]
 */
export function showHelp(text, code = 0) {
  // راهنما هم انسانی است؛ در حالت JSON به stderr می‌رود.
  (isJsonMode() ? process.stderr : process.stdout).write(`\n${text.trim()}\n\n`);
  process.exitCode = code;
  return code;
}

/**
 * پایان کار: در حالت JSON یک خط JSON روی stdout، همیشه کد خروج.
 * @param {number} code
 * @param {Record<string, any>} payload
 * @returns {number}
 */
export function finish(code, payload) {
  if (isJsonMode()) {
    emitJson({ code: codeName(code), exitCode: code, ...payload });
  }
  process.exitCode = code;
  return code;
}

/**
 * نام ماشین‌خوان کد خروج (هم‌نام با جدول publish.mjs).
 * @param {number} code
 * @returns {string}
 */
export function codeName(code) {
  return (
    {
      0: 'OK',
      1: 'USAGE',
      2: 'CONFIG',
      3: 'BLOCKED',
      4: 'RULE_VIOLATION',
      5: 'APPROVAL_INTEGRITY',
      6: 'ADAPTER_FAILURE',
      7: 'NEEDS_HUMAN',
    }[code] ?? 'UNKNOWN'
  );
}

/**
 * خواندن JSON با پیام فارسی؛ هیچ‌وقت throw نمی‌کند.
 * @param {string} file
 * @param {string} labelFa
 * @returns {{ok: true, value: any} | {ok: false, error: string, missing: boolean}}
 */
export function loadJson(file, labelFa) {
  const parsed = readJsonSafe(file);
  if (parsed.ok) return parsed;
  return {
    ok: false,
    missing: parsed.missing,
    error: parsed.missing ? `${labelFa} وجود ندارد: ${file}` : `${labelFa} خوانده نشد — ${parsed.error}`,
  };
}

/**
 * مسیرهای یک ریشهٔ ابزار. پیش‌فرض همان مخزن است، اما تست‌ها می‌توانند
 * روی یک کپی موقت کار کنند (smoke/prove).
 * @param {string} [root]
 * @returns {{
 *   studio: string, config: string, content: string, calendar: string,
 *   runtime: string, audit: string, approvals: string, workflows: string,
 *   paused: string, dryRun: string, liveEnabled: string, targets: string, locks: string
 * }}
 */
export function pathsFor(root = P.studio) {
  const studio = path.resolve(String(root));
  const runtime = path.join(studio, 'runtime');
  return {
    studio,
    config: path.join(studio, 'config'),
    content: path.join(studio, 'content'),
    calendar: path.join(studio, 'content', 'calendar.json'),
    runtime,
    audit: path.join(runtime, 'audit.jsonl'),
    approvals: path.join(runtime, 'approvals'),
    workflows: path.join(studio, 'workflows'),
    paused: path.join(runtime, 'PAUSED'),
    dryRun: path.join(runtime, 'DRY_RUN'),
    liveEnabled: path.join(runtime, 'LIVE_ENABLED'),
    targets: path.join(runtime, 'targets'),
    locks: path.join(runtime, 'locks'),
  };
}

/**
 * پلتفرم‌ها از config/platforms.json.
 * @param {string} [root]
 * @returns {{ok: boolean, error?: string, list: Array<Record<string, any>>, byId: Map<string, Record<string, any>>, doc: Record<string, any>}}
 */
export function loadPlatforms(root = P.studio) {
  const paths = pathsFor(root);
  const parsed = loadJson(path.join(paths.config, 'platforms.json'), 'فایل پلتفرم‌ها');
  if (!parsed.ok) return { ok: false, error: parsed.error, list: [], byId: new Map(), doc: {} };
  const list = Array.isArray(parsed.value?.platforms) ? parsed.value.platforms : [];
  return {
    ok: true,
    list,
    byId: new Map(list.filter((item) => item?.id).map((item) => [String(item.id), item])),
    doc: parsed.value,
  };
}

/**
 * سیاست زمان‌بندی؛ اگر نبود، پیش‌فرض ایمن.
 * @param {string} [root]
 * @returns {Record<string, any>}
 */
export function loadPolicy(root = P.studio) {
  const parsed = readJsonSafe(path.join(pathsFor(root).config, 'calendar-policy.json'));
  return parsed.ok && parsed.value && typeof parsed.value === 'object' ? parsed.value : {};
}

/**
 * حساب‌های واقعی. فقط `config/accounts.json`؛ فایل نمونه کافی نیست.
 * @param {string} [root]
 * @returns {{ok: boolean, error?: string, accounts: Record<string, Record<string, any>>, missing: boolean}}
 */
export function loadAccounts(root = P.studio) {
  const file = path.join(pathsFor(root).config, 'accounts.json');
  if (!exists(file)) {
    return {
      ok: false,
      missing: true,
      accounts: {},
      error: 'فایل config/accounts.json وجود ندارد. از config/accounts.example.json یک نسخه بساز و شناسهٔ حساب‌ها را پر کن.',
    };
  }
  const parsed = loadJson(file, 'فایل حساب‌ها');
  if (!parsed.ok) return { ok: false, missing: false, accounts: {}, error: parsed.error };
  const accounts = parsed.value?.accounts;
  if (!accounts || typeof accounts !== 'object' || Array.isArray(accounts)) {
    return { ok: false, missing: false, accounts: {}, error: 'config/accounts.json باید کلید accounts به شکل شیء داشته باشد.' };
  }
  return { ok: true, accounts, missing: false };
}

/**
 * تقویم؛ نبودن فایل خطا نیست (نصب تازه).
 * @param {string} [root]
 * @returns {{ok: boolean, missing: boolean, error?: string, data: Record<string, any>, posts: Array<Record<string, any>>}}
 */
export function loadCalendar(root = P.studio) {
  const paths = pathsFor(root);
  const parsed = readJsonSafe(paths.calendar);
  if (!parsed.ok) {
    return {
      ok: false,
      missing: parsed.missing,
      error: parsed.missing ? 'content/calendar.json وجود ندارد.' : `content/calendar.json خوانده نشد — ${parsed.error}`,
      data: { posts: [] },
      posts: [],
    };
  }
  const posts = Array.isArray(parsed.value?.posts) ? parsed.value.posts : null;
  if (!posts) {
    return {
      ok: false,
      missing: false,
      error: 'کلید posts در content/calendar.json آرایه نیست.',
      data: parsed.value,
      posts: [],
    };
  }
  return { ok: true, missing: false, data: parsed.value, posts };
}

/**
 * خواندن گزارش ممیزی با تحمل خطای یک خط خراب (برای نمایش وضعیت).
 * نوشتن همیشه از `lib/calendar.mjs#appendJsonl` است.
 * @param {number} [limit] فقط آخرین n خط
 * @param {string} [root]
 * @returns {{lines: Array<Record<string, any>>, total: number, badLines: number, missing: boolean}}
 */
export function readAudit(limit = Infinity, root = P.studio) {
  const { audit: auditFile } = pathsFor(root);
  if (!exists(auditFile)) return { lines: [], total: 0, badLines: 0, missing: true };
  let raw = '';
  try {
    raw = fs.readFileSync(auditFile, 'utf8');
  } catch {
    return { lines: [], total: 0, badLines: 0, missing: true };
  }
  const all = raw.split(/\r?\n/).filter((line) => line.trim() !== '');
  /** @type {Array<Record<string, any>>} */
  const lines = [];
  let badLines = 0;
  for (const line of all) {
    try {
      const parsed = JSON.parse(line);
      if (parsed && typeof parsed === 'object') lines.push(parsed);
      else badLines += 1;
    } catch {
      badLines += 1;
    }
  }
  const tail = limit === Infinity ? lines : lines.slice(Math.max(0, lines.length - limit));
  return { lines: tail, total: lines.length, badLines, missing: false };
}

/**
 * عکس فوری وضعیت ایمنی، از همان ماژول guard.
 * @param {string} [root]
 * @returns {Promise<{paused: boolean, pausedReason: string, dryRun: boolean, dryReason: string, live: Record<string, any>}>}
 */
export async function guardSnapshot(root = P.studio) {
  const guard = await import('../lib/guard.mjs');
  const runtimeDir = pathsFor(root).runtime;
  const paused = await guard.isPaused(runtimeDir);
  const dry = await guard.isDryRunFile(runtimeDir);
  const live = await guard.readLiveEnabled(runtimeDir);
  return {
    paused: paused.paused,
    pausedReason: paused.reason,
    dryRun: dry.present,
    dryReason: dry.reason,
    live,
  };
}

/**
 * تاریخ خوانا به وقت تهران؛ هر خطایی → همان رشتهٔ ورودی.
 * @param {string} iso
 * @returns {string}
 */
export function faDate(iso) {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return String(iso);
  try {
    return new Intl.DateTimeFormat('fa-IR', {
      timeZone: 'Asia/Tehran',
      dateStyle: 'short',
      timeStyle: 'short',
    }).format(date);
  } catch {
    return date.toISOString();
  }
}

/**
 * فاصلهٔ زمانی خوانا (فارسی) از یک لحظه تا حالا.
 * @param {string} iso
 * @param {Date} [now]
 * @returns {string}
 */
export function ageFa(iso, now = new Date()) {
  const started = Date.parse(String(iso ?? ''));
  if (!Number.isFinite(started)) return 'نامشخص';
  const minutes = Math.max(0, Math.round((now.getTime() - started) / 60000));
  if (minutes < 60) return `${minutes} دقیقه`;
  const hours = Math.floor(minutes / 60);
  const rest = minutes % 60;
  if (hours < 24) return `${hours} ساعت و ${rest} دقیقه`;
  const days = Math.floor(hours / 24);
  return `${days} روز و ${hours % 24} ساعت`;
}

/** @param {unknown} value */
export function isObject(value) {
  return Boolean(value) && typeof value === 'object' && !Array.isArray(value);
}

/**
 * شمارش فارسی برای جدول‌ها.
 * @param {number} value
 */
export function count(value) {
  return num(Number(value) || 0);
}

export { bad, head, info, isMain, num, ok, say, warn, P };

/**
 * اجرای یک تابع با خفه‌کردن stderr و گرفتن خطوطش.
 * برای تست‌هایی که یک اسکریپت دیگر را درون خودشان صدا می‌زنند.
 *
 * @param {() => Promise<any>} fn
 * @returns {Promise<{result: any, lines: string[]}>}
 */
export async function withQuietStderr(fn) {
  const original = process.stderr.write.bind(process.stderr);
  /** @type {string[]} */
  const lines = [];
  // eslint-disable-next-line no-param-reassign
  process.stderr.write = (chunk, ...rest) => {
    lines.push(String(chunk));
    if (typeof rest[rest.length - 1] === 'function') rest[rest.length - 1]();
    return true;
  };
  try {
    return { result: await fn(), lines };
  } finally {
    process.stderr.write = original;
  }
}
