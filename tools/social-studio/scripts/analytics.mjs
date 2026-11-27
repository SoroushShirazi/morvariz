#!/usr/bin/env node
/**
 * @file analytics.mjs — شمارش‌های عملیاتی از audit و تقویم.
 *
 * چه چیزی می‌شمارد (هیچ عددی ساختگی نیست؛ اگر داده نباشد صفر می‌دهد):
 *   • انتشار به تفکیک مقصد      (از تقویم، از طریق buildReport در report-weekly)
 *   • dry-run به تفکیک مقصد     (از runtime/audit.jsonl)
 *   • خطاها به تفکیک کد         (از publish.failed در audit)
 *   • مسدودشده‌ها به تفکیک دلیل  (از publish.blocked در audit)
 *   • دلیل قرنطینه              (از تقویم + کدهای نقض)
 *   • میانگین تأخیر تأیید       (از تقویم)
 *
 * محاسبهٔ انتشار/قرنطینه/تأخیر در `report-weekly.mjs` نوشته شده و همان‌جا
 * تست می‌شود؛ این‌جا دوباره پیاده نمی‌شود، فقط import می‌شود.
 *
 * اجرا:
 *   node scripts\analytics.mjs
 *   node scripts\analytics.mjs --days 7 --json
 *
 * کد خروج: 0 موفق | 1 خطای استفاده | 2 خطای پیکربندی
 */

import path from 'node:path';

import { humanBytes } from './_cli.mjs';
import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  loadCalendar,
  loadPlatforms,
  loadPolicy,
  num,
  ok,
  parseArgv,
  pathsFor,
  readAudit,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `آمار عملیاتی — Morvariz Social Studio

استفاده:
  node scripts/analytics.mjs [--days N] [--json]

گزینه‌ها:
  --days <n>   پنجرهٔ گزارش به روز (پیش‌فرض ۳۰)
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی می‌شمارد:
  • انتشار هر مقصد
  • dry-run هر مقصد
  • خطاها به تفکیک کد (مثل E_RATE_LIMIT)
  • مسدودشده‌ها به تفکیک دلیل (مثل PAUSED)
  • دلیل قرنطینه و کدهای نقض
  • میانگین تأخیر تأیید

فقط می‌خواند: هیچ فایلی نوشته نمی‌شود.

کد خروج: 0 موفق | 1 خطای استفاده | 2 خطای پیکربندی
`;

/**
 * شمردن یک کلید در یک نقشه.
 * @param {Map<string, number>} map
 * @param {string} key
 */
function bump(map, key) {
  const safe = String(key || 'نامشخص');
  map.set(safe, (map.get(safe) ?? 0) + 1);
}

/**
 * @param {Map<string, number>} map
 * @returns {Array<[string, number]>}
 */
function sorted(map) {
  return [...map.entries()].sort((a, b) => b[1] - a[1] || a[0].localeCompare(b[0]));
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['days'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const days = args.values.days === undefined ? 30 : Number(args.values.days);
  if (!Number.isFinite(days) || days <= 0 || !Number.isInteger(days)) {
    bad('مقدار --days باید عدد صحیح مثبت باشد.');
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const platforms = loadPlatforms();
  if (!platforms.ok) {
    bad(platforms.error);
    return finish(EXIT_CODES.config, { ok: false, error: platforms.error });
  }
  const calendar = loadCalendar();
  if (!calendar.ok && !calendar.missing) {
    bad(calendar.error);
    return finish(EXIT_CODES.config, { ok: false, error: calendar.error });
  }
  const policy = loadPolicy();
  const audit = readAudit(Infinity);
  const now = new Date();
  const from = now.getTime() - days * 86400000;

  /** برچسب فارسی مقصد. */
  const label = (platformId) => {
    const platform = platforms.byId.get(String(platformId).split(':')[0]);
    return platform ? String(platform.labelFa ?? platformId) : String(platformId);
  };

  // ---- بخش مشترک با گزارش هفتگی (بدون کپی منطق) ----
  const { buildReport } = await import('./report-weekly.mjs');
  const report = buildReport({
    now,
    days,
    platforms,
    posts: calendar.posts,
    audit,
    timezone: String(policy?.timezone ?? 'Asia/Tehran'),
  });

  // ---- شمارش‌های مخصوص audit ----
  /** @type {Map<string, number>} */
  const dryByPlatform = new Map();
  /** @type {Map<string, number>} */
  const failByCode = new Map();
  /** @type {Map<string, number>} */
  const blockedByReason = new Map();
  let windowEvents = 0;
  let publishedEvents = 0;

  for (const line of audit.lines) {
    const at = Date.parse(String(line?.at ?? ''));
    if (!Number.isFinite(at) || at < from || at > now.getTime()) continue;
    windowEvents += 1;
    const event = String(line.event ?? line.action ?? '');

    if (event === 'publish.dry_run') {
      bump(dryByPlatform, String(line.platformId ?? 'نامشخص'));
      continue;
    }
    if (event === 'publish.published') {
      publishedEvents += 1;
      continue;
    }
    if (event === 'publish.failed') {
      bump(failByCode, String(line.error?.code ?? line.reason ?? 'UNKNOWN'));
      continue;
    }
    if (event === 'publish.blocked') {
      bump(blockedByReason, String(line.reason ?? 'UNKNOWN'));
      continue;
    }
    if (event === 'reconcile.resolved') {
      bump(blockedByReason, `reconcile:${String(line.decision ?? 'UNKNOWN')}`);
    }
  }

  // ---- قرنطینه با کدهای نقض (از تقویم) ----
  /** @type {Map<string, number>} */
  const quarantineCodes = new Map();
  for (const post of calendar.posts) {
    if (String(post?.state) !== 'quarantined') continue;
    const changed = Date.parse(String(post?.stateChangedAt ?? post?.updatedAt ?? ''));
    if (Number.isFinite(changed) && changed < from) continue;
    const violations = Array.isArray(post?.quarantine?.violations) ? post.quarantine.violations : [];
    if (violations.length === 0) bump(quarantineCodes, 'بدون کد ثبت‌شده');
    for (const violation of violations) bump(quarantineCodes, String(violation?.code ?? 'UNKNOWN'));
  }

  // ---- خروجی ----
  head(`آمار ${days} روز اخیر (${policy?.timezone ?? 'Asia/Tehran'})`);
  info(`از ${new Date(from).toISOString().slice(0, 10)} تا ${now.toISOString().slice(0, 10)}`);
  info(`رویدادهای audit در این بازه: ${num(windowEvents)} از ${num(audit.total)} خط`);
  if (audit.badLines > 0) warn(`${num(audit.badLines)} خط خراب در audit.jsonl؛ اعداد ممکن است کم باشند.`);
  if (calendar.missing) warn('تقویم وجود ندارد؛ اعداد تقویمی صفر است.');

  head('۱) انتشار به تفکیک مقصد (از تقویم)');
  const published = Object.entries(report.data.published ?? {});
  if (published.length === 0) {
    info('هیچ انتشاری ثبت نشده است.');
  } else {
    for (const [platformId, count] of published.sort((a, b) => b[1] - a[1])) {
      ok(`${label(platformId)}: ${num(count)}`);
    }
    info(`جمع: ${num(report.data.publishedTotal)}`);
  }

  head('۲) dry-run به تفکیک مقصد (از audit)');
  if (dryByPlatform.size === 0) {
    info('هیچ dry-run در این بازه ثبت نشده است.');
  } else {
    for (const [platformId, count] of sorted(dryByPlatform)) {
      info(`${label(platformId)}: ${num(count)}`);
    }
  }

  head('۳) خطاها به تفکیک کد (از audit)');
  if (failByCode.size === 0) {
    ok('هیچ خطای انتشار ثبت نشده است.');
  } else {
    for (const [code, count] of sorted(failByCode)) bad(`${code}: ${num(count)}`);
  }

  head('۴) مسدودشده‌ها به تفکیک دلیل (از audit)');
  if (blockedByReason.size === 0) {
    ok('هیچ انتشارى در این بازه مسدود نشده است.');
  } else {
    for (const [reason, count] of sorted(blockedByReason)) warn(`${reason}: ${num(count)}`);
  }

  head('۵) قرنطینه');
  if (report.data.quarantined.length === 0) {
    ok('هیچ پستی در این بازه قرنطینه نشده است.');
  } else {
    for (const item of report.data.quarantined) bad(`${item.postId}: ${item.reason || 'بدون دلیل'}`);
    if (quarantineCodes.size > 0) {
      info('کدهای نقض:');
      for (const [code, count] of sorted(quarantineCodes)) info(`  ${code}: ${num(count)}`);
    }
  }

  head('۶) تأخیر تأیید');
  const latency = report.data.approvalLatency ?? { count: 0, averageHours: null };
  if (latency.count === 0 || latency.averageHours === null) {
    info('در این بازه تأییدی ثبت نشده است.');
  } else {
    info(`میانگین: ${latency.averageHours} ساعت روی ${num(latency.count)} پست`);
  }

  head('۷) حجم شواهد');
  const paths = pathsFor();
  try {
    const fs = await import('node:fs');
    if (fs.existsSync(paths.audit)) {
      info(`audit.jsonl: ${humanBytes(fs.statSync(paths.audit).size)}`);
    } else {
      info('audit.jsonl هنوز ساخته نشده است.');
    }
  } catch {
    /* اندازه‌گیری حجم اختیاری است */
  }
  info(`پست‌های در صف تأیید: ${num(report.data.waitingApproval)}`);

  return finish(EXIT_CODES.ok, {
    ok: true,
    days,
    from: new Date(from).toISOString(),
    to: now.toISOString(),
    audit: { total: audit.total, inWindow: windowEvents, badLines: audit.badLines },
    publishedByPlatform: report.data.published ?? {},
    publishedTotal: report.data.publishedTotal ?? 0,
    publishedEvents,
    dryRunByPlatform: Object.fromEntries(dryByPlatform),
    failuresByCode: Object.fromEntries(failByCode),
    blockedByReason: Object.fromEntries(blockedByReason),
    quarantine: report.data.quarantined ?? [],
    quarantineCodes: Object.fromEntries(quarantineCodes),
    approvalLatency: latency,
    waitingApproval: report.data.waitingApproval ?? 0,
  });
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X]   خطای پیش‌بینی‌نشده: ${error?.stack ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}
