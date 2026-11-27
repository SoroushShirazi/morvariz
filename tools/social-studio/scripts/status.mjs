#!/usr/bin/env node
/**
 * @file status.mjs — یک صفحه وضعیت فارسی: ایمنی، صف، سقف‌ها، گیرکرده‌ها، audit.
 *
 * این اسکریپت هیچ چیزی را تغییر نمی‌دهد. حتی وقتی `runtime/PAUSED` هست هم
 * کار می‌کند (SAFETY.md بند K3: در حالت توقف هم مالک باید ببیند چه خبر است).
 *
 * اجرا:
 *   node scripts\status.mjs
 *   node scripts\status.mjs --json
 *
 * کد خروج: 0 همیشه (مگر خطای استفاده یا خرابی config)، 2 اگر پیکربندی خوانده نشود.
 */

import path from 'node:path';
import {
  EXIT_CODES,
  P,
  ageFa,
  applyJsonMode,
  faDate,
  finish,
  guardSnapshot,
  head,
  info,
  loadCalendar,
  loadPlatforms,
  loadPolicy,
  num,
  ok,
  parseArgv,
  readAudit,
  showHelp,
  warn,
  bad,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { dayKey, weekKey } from '../lib/publish.mjs';
import { STATES } from '../lib/state.mjs';

const HELP = `وضعیت — Morvariz Social Studio

استفاده:
  node scripts/status.mjs [--json]

گزینه‌ها:
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی نشان می‌دهد:
  • وضعیت PAUSED / DRY_RUN / LIVE_ENABLED همراه با انقضا
  • تعداد پست‌ها به تفکیک وضعیت
  • پست‌های منتظر تأیید
  • تعداد انتشار امروز و این هفته در هر پلتفرم، در مقابل سقف
  • پست‌هایی که در وضعیت publishing گیر کرده‌اند و مدت آن
  • پنج رویداد آخر runtime/audit.jsonl

کد خروج:
  0 موفق | 1 خطای استفاده | 2 پیکربندی خوانده نشد
`;

/** آستانهٔ گیرکردن در publishing (ARCHITECTURE §۹.۱: کل انتشار ۱۰ دقیقه). */
const DEFAULT_STUCK_MINUTES = 10;

/**
 * شمارش انتشار یک پلتفرم.
 * تعریف دقیقاً همان تعریف `publishedPosts` در lib/publish.mjs است تا عددی که
 * این‌جا می‌بینی با عددی که انتشارکننده می‌سنجد یکی باشد.
 *
 * @param {Array<Record<string, any>>} posts
 * @param {string} platformId
 * @returns {Array<Record<string, any>>}
 */
function publishedPosts(posts, platformId) {
  return posts.filter((post) => {
    if (!['published', 'verified'].includes(String(post?.state))) return false;
    if (!post?.publishedAt) return false;
    return Array.isArray(post?.targets) && post.targets.includes(platformId);
  });
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { flags: [] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const now = new Date();
  const platforms = loadPlatforms();
  if (!platforms.ok) {
    bad(platforms.error);
    return finish(EXIT_CODES.config, { ok: false, error: platforms.error });
  }

  const calendar = loadCalendar();
  const policy = loadPolicy();
  const timezone = String(policy.timezone ?? 'Asia/Tehran');
  const stuckMinutes = Number(policy.publishingTimeoutMinutes ?? DEFAULT_STUCK_MINUTES);
  const guard = await guardSnapshot();
  const audit = readAudit(5);

  const posts = calendar.posts;

  // ---- ۱) کلیدهای ایمنی ----
  head('۱) کلیدهای ایمنی');
  if (guard.paused) {
    warn(`PAUSED فعال است — هیچ انتشار واقعی انجام نمی‌شود. ${guard.pausedReason}`);
  } else {
    ok('PAUSED نیست — سیستم اجازهٔ انتشار دارد (به شرط تأیید پست).');
  }
  if (guard.dryRun) {
    ok('DRY_RUN فعال است — آداپتورها فقط شبیه‌سازی می‌کنند.');
  } else {
    info('DRY_RUN نیست.');
  }
  if (guard.live.valid) {
    const expires = Date.parse(String(guard.live.expiresAt ?? ''));
    const days = Number.isFinite(expires)
      ? Math.max(0, Math.ceil((expires - now.getTime()) / 86400000))
      : null;
    ok(`LIVE_ENABLED معتبر است${days !== null ? ` — ${days} روز مانده (تا ${faDate(guard.live.expiresAt)})` : ''}.`);
  } else {
    info(`LIVE_ENABLED معتبر نیست (${guard.live.code}) — ${guard.live.reason}`);
  }

  // ---- ۲) پست‌ها به تفکیک وضعیت ----
  head('۲) پست‌ها');
  /** @type {Record<string, number>} */
  const byState = Object.fromEntries(STATES.map((state) => [state, 0]));
  for (const post of posts) {
    const state = String(post?.state ?? 'نامشخص');
    byState[state] = (byState[state] ?? 0) + 1;
  }
  if (posts.length === 0) {
    info(calendar.missing ? 'تقویم هنوز ساخته نشده است.' : 'تقویم خالی است.');
  } else {
    info(`${num(posts.length)} پست در تقویم${calendar.missing ? ' (تقویم وجود ندارد)' : ''}.`);
    for (const state of STATES) {
      const value = byState[state] ?? 0;
      if (value === 0) continue;
      const bar = '█'.repeat(Math.min(24, value));
      info(`  ${state.padEnd(11, ' ')} ${String(value).padStart(3, ' ')}  ${bar}`);
    }
    for (const [state, value] of Object.entries(byState)) {
      if (!STATES.includes(state) && value > 0) warn(`  وضعیت ناشناخته «${state}»: ${value}`);
    }
  }
  if (!calendar.ok && !calendar.missing) bad(calendar.error);

  // ---- ۳) صف تأیید ----
  head('۳) صف تأیید');
  const waiting = posts.filter((post) => String(post?.state) === 'validated');
  if (waiting.length === 0) {
    info('هیچ پستی در وضعیت validated منتظر تأیید نیست.');
  } else {
    warn(`${num(waiting.length)} پست منتظر تأیید است:`);
    for (const post of waiting.slice(0, 10)) {
      info(`  ${post.id}  —  زبان‌ها: ${Array.isArray(post.locales) ? post.locales.join('/') : '؟'}  —  ${faDate(post.scheduledAt ?? post.publishAt)}`);
    }
    if (waiting.length > 10) info(`  ... و ${waiting.length - 10} پست دیگر`);
  }

  // ---- ۴) سقف انتشار ----
  head(`۴) سقف انتشار (${timezone})`);
  const today = dayKey(now, timezone);
  const thisWeek = weekKey(today);
  const targetIds = new Set();
  for (const post of posts) {
    for (const target of Array.isArray(post?.targets) ? post.targets : []) targetIds.add(String(target));
  }
  /** @type {Array<Record<string, any>>} */
  const capRows = [];
  for (const platform of platforms.list) {
    if (platform?.enabled !== true) continue;
    if (!targetIds.has(String(platform.id))) continue;
    const perDay = Number(platform?.caps?.perDay ?? 0);
    const perWeek = Number(platform?.caps?.perWeek ?? 0);
    const platformPosts = publishedPosts(posts, String(platform.id));
    const todayCount = platformPosts.filter((post) => dayKey(post.publishedAt, timezone) === today).length;
    const weekCount = platformPosts.filter((post) => weekKey(dayKey(post.publishedAt, timezone)) === thisWeek).length;
    const row = {
      platformId: String(platform.id),
      labelFa: String(platform.labelFa ?? platform.id),
      today: todayCount,
      perDay,
      week: weekCount,
      perWeek,
      atCap: (perDay > 0 && todayCount >= perDay) || (perWeek > 0 && weekCount >= perWeek),
    };
    capRows.push(row);
  }
  if (capRows.length === 0) {
    info('هیچ مقصدی در تقویم نیست، پس سقفی برای شمردن نیست.');
  } else {
    for (const row of capRows) {
      const dayText = `${row.today}/${row.perDay || '∞'}`;
      const weekText = `${row.week}/${row.perWeek || '∞'}`;
      if (row.atCap) warn(`  ${row.labelFa}: امروز ${dayText} — این هفته ${weekText}  (سقف پر است)`);
      else info(`  ${row.labelFa}: امروز ${dayText} — این هفته ${weekText}`);
    }
  }
  const globalMax = Number(policy.maxPostsPerDayGlobal ?? 0);
  if (globalMax > 0) {
    const globalToday = posts.filter(
      (post) =>
        ['published', 'verified'].includes(String(post?.state)) &&
        post?.publishedAt &&
        dayKey(post.publishedAt, timezone) === today,
    ).length;
    info(`  سقف کل روز: ${globalToday}/${globalMax}`);
  }

  // ---- ۵) گیرکرده در publishing ----
  head('۵) گیرکرده در publishing');
  const stuck = posts.filter((post) => {
    if (String(post?.state) !== 'publishing') return false;
    const started = Date.parse(String(post?.publishingAt ?? post?.stateChangedAt ?? ''));
    if (!Number.isFinite(started)) return true;
    return now.getTime() - started > stuckMinutes * 60000;
  });
  if (stuck.length === 0) {
    ok('هیچ پستی در publishing گیر نکرده است.');
  } else {
    for (const post of stuck) {
      const since = String(post?.publishingAt ?? post?.stateChangedAt ?? '');
      bad(`  ${post.id} — ${ageFa(since, now)} در publishing (آستانه ${stuckMinutes} دقیقه). reconcile لازم است.`);
    }
    info('برای دیدن توکن حل:  node scripts\\reconcile.mjs');
  }

  // ---- ۶) audit ----
  head('۶) آخرین رویدادها');
  if (audit.missing) {
    info('runtime/audit.jsonl هنوز ساخته نشده است.');
  } else if (audit.lines.length === 0) {
    info('audit خالی است.');
  } else {
    for (const event of audit.lines.slice().reverse()) {
      const name = String(event.event ?? event.action ?? '—');
      const parts = [
        faDate(event.at),
        name.padEnd(18, ' '),
        event.platformId ? String(event.platformId) : '',
        event.postId ? String(event.postId) : '',
        event.reason ? `(${event.reason})` : '',
      ].filter(Boolean);
      info(`  ${parts.join('  ')}`);
    }
    info(`  جمع خطوط audit: ${num(audit.total)}${audit.badLines > 0 ? ` — ${audit.badLines} خط خراب` : ''}`);
    if (audit.badLines > 0) warn('خط خراب در audit یعنی کسی فایل را دست‌کاری کرده یا نوشتن نصفه مانده.');
  }

  // ---- خلاصهٔ ماشین‌خوان ----
  const payload = {
    ok: calendar.ok || calendar.missing,
    at: now.toISOString(),
    timezone,
    paused: guard.paused,
    dryRun: guard.dryRun,
    live: {
      valid: guard.live.valid,
      code: guard.live.code,
      reason: guard.live.reason,
      expiresAt: guard.live.expiresAt ?? null,
    },
    calendar: {
      present: !calendar.missing,
      readable: calendar.ok,
      total: posts.length,
      byState,
    },
    waitingApproval: waiting.map((post) => String(post.id)),
    caps: capRows,
    stuckPublishing: stuck.map((post) => ({
      postId: String(post.id),
      since: String(post.publishingAt ?? post.stateChangedAt ?? ''),
    })),
    audit: { total: audit.total, badLines: audit.badLines, last: audit.lines },
  };

  const code = !calendar.ok && !calendar.missing ? EXIT_CODES.config : EXIT_CODES.ok;
  return finish(code, payload);
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X]   خطای پیش‌بینی‌نشده: ${error?.message ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}
