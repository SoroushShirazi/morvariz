#!/usr/bin/env node
/**
 * @file report-weekly.mjs — خلاصهٔ هفتگی فارسی برای مالک.
 *
 * چه چیزی می‌گوید (همه از تقویم و audit، هیچ عدد ساختگی):
 *   • هر مقصد چند پست منتشر شد
 *   • خطاها و دلیلشان
 *   • میانگین فاصلهٔ «ساخته شد» تا «تأیید شد»
 *   • چند پست در قرنطینه رفت
 *   • هفتهٔ آینده چه چیزی زمان‌بندی شده
 *
 * اجرا:
 *   node scripts\report-weekly.mjs
 *   node scripts\report-weekly.mjs --days 14 --out runtime\reports\weekly.md
 *
 * کد خروج: 0 موفق | 1 خطای استفاده | 2 پیکربندی
 */

import fs from 'node:fs';
import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  ageFa,
  bad,
  faDate,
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
import { dayKey } from '../lib/publish.mjs';

const HELP = `گزارش هفتگی — Morvariz Social Studio

استفاده:
  node scripts/report-weekly.mjs [--days N] [--out مسیر] [--json]

گزینه‌ها:
  --days <n>   پنجرهٔ گزارش به روز (پیش‌فرض ۷)
  --out <path> گزارش را در این فایل هم بنویس (پیش‌فرض: فقط stdout)
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی در گزارش است:
  • انتشار به تفکیک مقصد
  • خطاها با دلیل فارسی
  • میانگین تأخیر تأیید
  • تعداد قرنطینه
  • موارد زمان‌بندی‌شدهٔ هفتهٔ آینده

کد خروج: 0 موفق | 1 خطای استفاده | 2 پیکربندی
`;

/**
 * بازهٔ زمانی پست.
 * @param {Record<string, any>} post
 * @returns {string}
 */
function postTime(post) {
  return String(post?.publishedAt ?? post?.publishAt ?? post?.scheduledAt ?? post?.stateChangedAt ?? '');
}

/**
 * @param {string} iso
 * @param {number} from
 * @param {number} to
 * @returns {boolean}
 */
function inWindow(iso, from, to) {
  const at = Date.parse(iso);
  return Number.isFinite(at) && at >= from && at <= to;
}

/**
 * گزارش را به متن فارسی تبدیل می‌کند.
 * @param {{
 *   now: Date, days: number, platforms: ReturnType<typeof loadPlatforms>,
 *   posts: Array<Record<string, any>>, audit: ReturnType<typeof readAudit>, timezone: string
 * }} input
 * @returns {{text: string, data: Record<string, any>}}
 */
export function buildReport(input) {
  const from = input.now.getTime() - input.days * 86400000;
  const to = input.now.getTime();
  const lines = [];

  // ---- انتشار ----
  /** @type {Map<string, number>} */
  const published = new Map();
  /** @type {Array<{postId: string, platformId: string, at: string}>} */
  const publishedRows = [];
  for (const post of input.posts) {
    const rows = Array.isArray(post?.publishes) ? post.publishes : [];
    if (rows.length > 0) {
      for (const row of rows) {
        if (String(row?.state) !== 'published') continue;
        const at = String(row?.publishedAt ?? post?.publishedAt ?? postTime(post));
        if (!inWindow(at, from, to)) continue;
        const platformId = String(row?.platformId ?? 'نامشخص');
        published.set(platformId, (published.get(platformId) ?? 0) + 1);
        publishedRows.push({ postId: String(post.id), platformId, at });
      }
    } else if (['published', 'verified'].includes(String(post?.state))) {
      const at = postTime(post);
      if (!inWindow(at, from, to)) continue;
      for (const platformId of Array.isArray(post?.targets) ? post.targets : ['نامشخص']) {
        published.set(String(platformId), (published.get(String(platformId)) ?? 0) + 1);
        publishedRows.push({ postId: String(post.id), platformId: String(platformId), at });
      }
    }
  }
  const totalPublished = publishedRows.length;

  // ---- خطاها ----
  /** @type {Array<{postId: string, platformId: string, reason: string, at: string}>} */
  const failures = [];
  for (const post of input.posts) {
    const error = post?.lastError;
    if (String(post?.state) === 'failed' && error) {
      const at = String(error.at ?? postTime(post));
      if (!inWindow(at, from, to)) continue;
      failures.push({
        postId: String(post.id),
        platformId: Array.isArray(post?.targets) ? post.targets.join('، ') : '—',
        reason: String(error.message ?? 'بدون دلیل'),
        at,
      });
    }
    for (const row of Array.isArray(post?.publishes) ? post.publishes : []) {
      if (String(row?.state) !== 'failed') continue;
      const at = String(row?.at ?? postTime(post));
      if (!inWindow(at, from, to)) continue;
      failures.push({
        postId: String(post.id),
        platformId: String(row?.platformId ?? '—'),
        reason: String(row?.error?.messageFa ?? row?.error?.code ?? 'بدون دلیل'),
        at,
      });
    }
  }
  for (const line of input.audit.lines) {
    if (String(line.event) !== 'publish.failed') continue;
    if (!inWindow(String(line.at ?? ''), from, to)) continue;
    const reasonText = line.error?.messageFa ?? line.error?.code ?? line.reason ?? 'بدون دلیل';
    if (failures.some((item) => item.postId === line.postId && item.reason === String(reasonText))) continue;
    failures.push({
      postId: String(line.postId ?? '—'),
      platformId: String(line.platformId ?? '—'),
      reason: String(reasonText),
      at: String(line.at ?? ''),
    });
  }

  // ---- تأخیر تأیید ----
  /** @type {number[]} */
  const latencies = [];
  for (const post of input.posts) {
    const approvedAt = Date.parse(String(post?.approval?.approvedAt ?? ''));
    if (!Number.isFinite(approvedAt) || !inWindow(post.approval.approvedAt, from, to)) continue;
    const created = Date.parse(String(post?.createdAt ?? ''));
    if (!Number.isFinite(created) || approvedAt < created) continue;
    latencies.push((approvedAt - created) / 3600000);
  }
  const avgLatency =
    latencies.length > 0 ? latencies.reduce((sum, value) => sum + value, 0) / latencies.length : null;

  // ---- قرنطینه ----
  const quarantined = input.posts.filter(
    (post) => String(post?.state) === 'quarantined' && inWindow(String(post?.stateChangedAt ?? postTime(post)), from, to),
  );

  // ---- هفتهٔ آینده ----
  const nextFrom = to;
  const nextTo = to + 7 * 86400000;
  const upcoming = input.posts
    .filter((post) => ['approved', 'scheduled', 'quoted'].includes(String(post?.state)))
    .map((post) => ({ post, at: postTime(post) }))
    .filter((item) => inWindow(item.at, nextFrom, nextTo))
    .sort((a, b) => Date.parse(a.at) - Date.parse(b.at));
  const waitingApproval = input.posts.filter((post) => String(post?.state) === 'validated').length;

  // ---- متن ----
  const label = (platformId) => {
    const platform = input.platforms.byId.get(String(platformId).split(':')[0]);
    return platform ? String(platform.labelFa ?? platformId) : String(platformId);
  };

  lines.push(`گزارش هفتگی Social Studio — ${input.days} روز اخیر`);
  lines.push(`پنجره: ${faDate(new Date(from).toISOString())} تا ${faDate(new Date(to).toISOString())} (${input.timezone})`);
  lines.push('');

  lines.push(`۱) انتشار — جمعاً ${num(totalPublished)} پست روی مقصدها`);
  if (published.size === 0) {
    lines.push('   هیچ انتشاری در این بازه ثبت نشده است.');
  } else {
    for (const [platformId, count] of [...published.entries()].sort((a, b) => b[1] - a[1])) {
      lines.push(`   ${label(platformId)}: ${num(count)}`);
    }
  }
  lines.push('');

  lines.push(`۲) خطاها — ${num(failures.length)} مورد`);
  if (failures.length === 0) {
    lines.push('   خطایی ثبت نشده است.');
  } else {
    for (const failure of failures.slice(0, 15)) {
      lines.push(`   ${failure.postId} → ${label(failure.platformId)}: ${failure.reason} (${faDate(failure.at)})`);
    }
  }
  lines.push('');

  lines.push('۳) تأخیر تأیید');
  if (avgLatency === null) {
    lines.push('   در این بازه تأییدی ثبت نشده است.');
  } else {
    lines.push(`   میانگین: ${avgLatency.toFixed(1)} ساعت روی ${num(latencies.length)} پست`);
    lines.push(`   کمترین: ${Math.min(...latencies).toFixed(1)} ساعت — بیشترین: ${Math.max(...latencies).toFixed(1)} ساعت`);
  }
  lines.push('');

  lines.push(`۴) قرنطینه — ${num(quarantined.length)} پست`);
  for (const post of quarantined.slice(0, 10)) {
    const reason = String(post?.quarantine?.reason ?? 'بدون دلیل ثبت‌شده');
    lines.push(`   ${post.id}: ${reason}`);
  }
  lines.push('');

  lines.push(`۵) هفتهٔ آینده — ${num(upcoming.length)} پست زمان‌بندی‌شده`);
  if (upcoming.length === 0) {
    lines.push('   هیچ پستی برای هفتهٔ آینده در وضعیت approved یا scheduled نیست.');
  } else {
    for (const item of upcoming) {
      lines.push(`   ${item.at.slice(0, 16).replace('T', ' ')} — ${item.post.id} (${item.post.state})`);
    }
  }
  if (waitingApproval > 0) {
    lines.push(`   ${num(waitingApproval)} پست هم در صف تأیید منتظر است.`);
  }
  lines.push('');
  lines.push(`آخرین به‌روزرسانی: ${faDate(input.now.toISOString())}`);
  if (input.audit.badLines > 0) {
    lines.push(`هشدار: ${num(input.audit.badLines)} خط خراب در audit.jsonl؛ گزارش ممکن است ناقص باشد.`);
  }

  return {
    text: `${lines.join('\n')}\n`,
    data: {
      days: input.days,
      timezone: input.timezone,
      from: new Date(from).toISOString(),
      to: new Date(to).toISOString(),
      published: Object.fromEntries(published),
      publishedTotal: totalPublished,
      failures,
      approvalLatency: {
        count: latencies.length,
        averageHours: avgLatency === null ? null : Number(avgLatency.toFixed(2)),
      },
      quarantined: quarantined.map((post) => ({
        postId: String(post.id),
        reason: String(post?.quarantine?.reason ?? ''),
      })),
      upcoming: upcoming.map((item) => ({ postId: String(item.post.id), at: item.at, state: item.post.state })),
      waitingApproval,
    },
  };
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['days', 'out'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const days = args.values.days === undefined ? 7 : Number(args.values.days);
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

  const report = buildReport({
    now: new Date(),
    days,
    platforms,
    posts: calendar.posts,
    audit,
    timezone: String(policy.timezone ?? 'Asia/Tehran'),
  });

  // گزارش انسانی روی stdout (یا stderr در حالت JSON).
  process.stdout.write(`\n${report.text}`);

  if (args.values.out) {
    const outPath = path.isAbsolute(args.values.out)
      ? args.values.out
      : path.resolve(process.cwd(), args.values.out);
    try {
      fs.mkdirSync(path.dirname(outPath), { recursive: true });
      fs.writeFileSync(outPath, report.text, 'utf8');
      info(`گزارش نوشته شد: ${outPath}`);
    } catch (error) {
      bad(`نوشتن گزارش ممکن نشد: ${error.message}`);
      return finish(EXIT_CODES.config, { ok: false, error: 'OUT_WRITE_FAILED', message: error.message });
    }
  } else {
    const defaultOut = path.join(pathsFor().runtime, 'reports', `weekly-${dayKey(new Date(), 'Asia/Tehran')}.md`);
    info(`برای ذخیره: --out "${defaultOut}"`);
  }

  if (calendar.missing) warn('تقویم وجود ندارد؛ گزارش خالی است.');
  ok('گزارش آماده است.');

  return finish(EXIT_CODES.ok, { ok: true, report: report.data });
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
