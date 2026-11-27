#!/usr/bin/env node
/**
 * @file schedule.mjs — چه چیزی همین حالا باید منتشر شود؟
 *
 * فقط می‌خواند و طبقه‌بندی می‌کند؛ هیچ چیزی را عوض نمی‌کند و هیچ پستی را
 * منتشر نمی‌کند. تصمیم نهایی و سقف‌ها همچنان در `lib/publish.mjs` است.
 *
 * سه پرسش را جواب می‌دهد:
 *   • چه پستی سررسید شده و باید همین حالا برود؟
 *   • چه پستی زود است (زمانش نرسیده یا پنجره‌اش باز نشده)؟
 *   • چه پستی از پنجره‌اش گذشته و دیگر نباید برود؟
 *
 * اجرا:
 *   node scripts\schedule.mjs
 *   node scripts\schedule.mjs --states approved,scheduled --json
 *
 * کد خروج: 0 همیشه (مگر تقویم خوانده نشود → 2)
 */

import {
  EXIT_CODES,
  ageFa,
  applyJsonMode,
  bad,
  faDate,
  finish,
  head,
  info,
  loadCalendar,
  loadPolicy,
  num,
  ok,
  parseArgv,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `زمان‌بند (فقط خواندن) — Morvariz Social Studio

استفاده:
  node scripts/schedule.mjs [--states approved] [--json]

گزینه‌ها:
  --states <list>  کدام وضعیت‌ها بررسی شوند (پیش‌فرض: approved)
  --json           یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h       همین راهنما

خروجی: سه فهرست
  • سررسید (due)        زمانش رسیده و پنجره‌اش باز است
  • زود است (early)     زمانش نرسیده، یا پنجره هنوز باز نشده
  • گذشته از پنجره      window.notAfter رد شده؛ نباید منتشر شود

هیچ چیزی نوشته نمی‌شود. سقف‌ها و انتشار واقعی کار lib/publish.mjs است.

کد خروج: 0 موفق | 2 اگر تقویم خوانده نشود
`;

/**
 * لحظهٔ هدف انتشار.
 * @param {Record<string, any>} post
 * @returns {string}
 */
function targetTime(post) {
  return String(post?.publishAt ?? post?.scheduledAt ?? '');
}

/**
 * طبقه‌بندی یک پست.
 * @param {Record<string, any>} post
 * @param {Date} now
 * @returns {{bucket: 'due'|'early'|'expired'|'undated', reason: string, at: string}}
 */
export function classify(post, now) {
  const at = targetTime(post);
  const atMs = Date.parse(at);
  const window = post?.window && typeof post.window === 'object' ? post.window : null;
  const notBefore = Date.parse(String(window?.notBefore ?? ''));
  const notAfter = Date.parse(String(window?.notAfter ?? ''));

  if (!Number.isFinite(atMs)) {
    return { bucket: 'undated', reason: 'زمان انتشار (publishAt/scheduledAt) ندارد.', at: '' };
  }
  if (Number.isFinite(notAfter) && now.getTime() > notAfter) {
    return {
      bucket: 'expired',
      reason: `پنجرهٔ انتشار در ${faDate(new Date(notAfter).toISOString())} بسته شده است.`,
      at,
    };
  }
  if (Number.isFinite(notBefore) && now.getTime() < notBefore) {
    return {
      bucket: 'early',
      reason: `پنجرهٔ انتشار از ${faDate(new Date(notBefore).toISOString())} باز می‌شود.`,
      at,
    };
  }
  if (atMs > now.getTime()) {
    return { bucket: 'early', reason: 'زمان انتشار نرسیده است.', at };
  }
  return { bucket: 'due', reason: 'زمانش رسیده و پنجره باز است.', at };
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['states'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const calendar = loadCalendar();
  if (!calendar.ok && !calendar.missing) {
    bad(calendar.error);
    return finish(EXIT_CODES.config, { ok: false, error: calendar.error });
  }

  const states = String(args.values.states ?? 'approved')
    .split(',')
    .map((state) => state.trim())
    .filter(Boolean);

  const policy = loadPolicy();
  const now = new Date();
  const timezone = String(policy?.timezone ?? 'Asia/Tehran');

  /** @type {Record<string, Array<Record<string, any>>>} */
  const buckets = { due: [], early: [], expired: [], undated: [] };

  for (const post of calendar.posts) {
    if (!states.includes(String(post?.state))) continue;
    const info0 = classify(post, now);
    const approvalExpires = Date.parse(String(post?.approval?.expiresAt ?? ''));
    buckets[info0.bucket].push({
      postId: String(post.id),
      state: String(post.state),
      targets: Array.isArray(post.targets) ? post.targets.map(String) : [],
      at: info0.at,
      atFa: info0.at ? faDate(info0.at) : '—',
      age: info0.at ? ageFa(info0.at, now) : null,
      reason: info0.reason,
      approvalExpired: Number.isFinite(approvalExpires) ? approvalExpires < now.getTime() : false,
      approvalExpiresAt: Number.isFinite(approvalExpires) ? new Date(approvalExpires).toISOString() : null,
    });
  }

  for (const bucket of Object.values(buckets)) {
    bucket.sort((a, b) => {
      const at = (item) => (Number.isFinite(Date.parse(item.at)) ? Date.parse(item.at) : Number.MAX_SAFE_INTEGER);
      return at(a) - at(b);
    });
  }

  head(`زمان‌بند — وضعیت‌های ${states.join(', ')} (${timezone})`);
  if (calendar.missing) warn('تقویم وجود ندارد؛ چیزی برای زمان‌بندی نیست.');

  head(`۱) سررسید — ${num(buckets.due.length)} پست`);
  if (buckets.due.length === 0) {
    info('هیچ پستی سررسید نشده است.');
  } else {
    for (const item of buckets.due) {
      ok(`${item.postId}  —  ${item.atFa}  (${ageFa(item.at, now)} پیش)  →  ${item.targets.join(', ')}`);
      if (item.approvalExpired) bad(`   تأیید در ${faDate(item.approvalExpiresAt ?? '')} منقضی شده؛ دوباره تأیید لازم است.`);
    }
  }

  head(`۲) زود است — ${num(buckets.early.length)} پست`);
  if (buckets.early.length === 0) {
    info('هیچ پستی «زود» نیست.');
  } else {
    for (const item of buckets.early) {
      info(`${item.postId}  —  ${item.atFa}  —  ${item.reason}`);
    }
  }

  head(`۳) گذشته از پنجره — ${num(buckets.expired.length)} پست`);
  if (buckets.expired.length === 0) {
    info('هیچ پستی از پنجره‌اش نگذشته است.');
  } else {
    for (const item of buckets.expired) {
      bad(`${item.postId}  —  ${item.atFa}  —  ${item.reason}`);
      info('   این پست نباید منتشر شود؛ یا پنجره‌اش را در تقویم درست کن یا بایگانی‌اش کن.');
    }
  }

  if (buckets.undated.length > 0) {
    head(`۴) بدون زمان — ${num(buckets.undated.length)} پست`);
    for (const item of buckets.undated) warn(`${item.postId}  —  ${item.reason}`);
  }

  info('این خروجی فقط گزارش است؛ سقف‌ها و انتشار در lib/publish.mjs بررسی می‌شوند.');

  return finish(EXIT_CODES.ok, {
    ok: true,
    at: now.toISOString(),
    timezone,
    states,
    counts: {
      due: buckets.due.length,
      early: buckets.early.length,
      expired: buckets.expired.length,
      undated: buckets.undated.length,
    },
    due: buckets.due,
    early: buckets.early,
    expired: buckets.expired,
    undated: buckets.undated,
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
