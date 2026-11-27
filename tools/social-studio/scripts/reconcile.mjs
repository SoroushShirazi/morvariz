#!/usr/bin/env node
/**
 * @file reconcile.mjs — حل‌کردن پست‌هایی که در وضعیت `publishing` گیر کرده‌اند.
 *
 * چرا: اگر فرایند وسط انتشار بمیرد، ما نمی‌دانیم پست روی پلتفرم رفته یا نه.
 * حدس زدن ممنوع است: ممکن است پست تکراری منتشر شود. پس سیستم فقط نشان
 * می‌دهد و مالک با یک توکن مشتق از هش تصمیم می‌گیرد (SAFETY.md بند R3).
 *
 * توکن: `sha256("not-published:" + postId + ":" + minuteBucket)` و هشت
 * کاراکتر اول. یعنی نمی‌شود «با عادت» تأیید کرد؛ باید خروجی را خواند.
 * توکن ۱۵ دقیقهٔ اخیر پذیرفته می‌شود تا کپی‌کردن دستی سخت نباشد.
 *
 * اجرا:
 *   node scripts\reconcile.mjs
 *   node scripts\reconcile.mjs --post <id>
 *   node scripts\reconcile.mjs --resolve <id> --token <t> --outcome not-published --yes
 *   node scripts\reconcile.mjs --resolve <id> --token <t> --outcome published --remote-id urn:li:share:1 --yes
 *
 * کد خروج: 0 موفق | 1 استفاده | 2 پیکربندی | 3 چیزی گیر نکرده | 5 توکن نادرست
 */

import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  faDate,
  finish,
  head,
  info,
  loadCalendar,
  loadPolicy,
  ok,
  parseArgv,
  pathsFor,
  showHelp,
  warn,
  ageFa,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { appendJsonl, findPost, updateCalendar } from '../lib/calendar.mjs';
import { canonicalize, sha256 } from '../lib/canonical.mjs';
import { applyTransition } from '../lib/state.mjs';

const HELP = `حل پست گیرکرده — Morvariz Social Studio

استفاده:
  node scripts/reconcile.mjs [--post <id>] [--timeout-minutes N]
  node scripts/reconcile.mjs --resolve <id> --token <توکن> --outcome not-published --yes
  node scripts/reconcile.mjs --resolve <id> --token <توکن> --outcome published --remote-id <شناسهٔ پلتفرم> --yes

گزینه‌ها:
  --post <id>                     فقط همین پست را بررسی کن
  --timeout-minutes <n>           آستانهٔ گیرکردن (پیش‌فرض: calendar-policy یا ۱۰)
  --resolve <id>                  تصمیم را اعمال کن (همان --post)
  --token <t>                     توکنی که در اجرای قبلی چاپ شد
  --outcome not-published|published
  --remote-id <id>                برای outcome=published الزامی است
  --force-after-repeated-unknown   اگر تلاش دوم یا بیشتر است، لازم است
  --yes                           تأیید نهایی نوشتن
  --json                          یک خط JSON روی stdout
  --help, -h                      همین راهنما

آنچه اتفاق می‌افتد:
  outcome=not-published → وضعیت failed با retryable=true، attempt += 1،
                          publishingSince پاک، خط reconcile.resolved
  outcome=published     → وضعیت published با remoteId، خط reconcile.resolved
  (lib/state.mjs گذار publishing→approved را مجاز نمی‌داند؛ بنابراین
   «برنگشت» به failed می‌رود، نه approved. این تفاوت را عمداً چاپ می‌کنیم.)

کد خروج:
  0 موفق | 1 خطای استفاده | 2 پیکربندی | 3 چیزی گیر نکرده | 5 توکن نادرست
`;

/** آستانهٔ پیش‌فرض: ARCHITECTURE §۹.۱ — کل یک انتشار ۱۰ دقیقه. */
const DEFAULT_TIMEOUT_MINUTES = 10;

/** چند دقیقهٔ اخیر توکن معتبر باشد. */
const TOKEN_WINDOW_MINUTES = 15;

/**
 * شمارهٔ تلاش انجام‌شده برای این پست.
 * @param {Record<string, any>} post
 * @returns {number}
 */
export function attemptCount(post) {
  const explicit = Number(post?.attempt ?? 0);
  const publishes = Array.isArray(post?.publishes)
    ? post.publishes.reduce((max, item) => Math.max(max, Number(item?.attempt ?? 0)), 0)
    : 0;
  const history = Array.isArray(post?.history)
    ? post.history.filter((entry) => String(entry?.to ?? '') === 'publishing').length
    : 0;
  return Math.max(explicit, publishes, history, 1);
}

/**
 * لحظهٔ شروع انتشار.
 * @param {Record<string, any>} post
 * @returns {string}
 */
export function publishingSince(post) {
  return String(post?.publishingSince ?? post?.publishingAt ?? post?.stateChangedAt ?? '');
}

/**
 * توکن برای یک بازهٔ زمانی مشخص.
 * @param {string} postId
 * @param {number} bucket دقیقهٔ یونیکس
 * @returns {string}
 */
export function tokenForBucket(postId, bucket) {
  return sha256(canonicalize({ scope: 'not-published', postId: String(postId), bucket: Number(bucket) })).slice(0, 8);
}

/**
 * توکن‌های معتبر همین لحظه (بازهٔ اخیر).
 * @param {string} postId
 * @param {Date} now
 * @returns {string[]}
 */
export function validTokens(postId, now) {
  const bucket = Math.floor(now.getTime() / 60000);
  const tokens = [];
  for (let offset = 0; offset <= TOKEN_WINDOW_MINUTES; offset += 1) {
    tokens.push(tokenForBucket(postId, bucket - offset));
  }
  return tokens;
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), {
    values: ['post', 'resolve', 'token', 'outcome', 'remote-id', 'timeout-minutes', 'confirm-not-published'],
    flags: ['yes', 'force-after-repeated-unknown'],
  });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const now = new Date();
  const postId = String(args.values.resolve ?? args.values.post ?? '').trim();
  const token = String(args.values.token ?? args.values['confirm-not-published'] ?? '').trim();

  const calendar = loadCalendar();
  if (!calendar.ok) {
    bad(calendar.error);
    return finish(EXIT_CODES.config, { ok: false, error: calendar.error });
  }
  const policy = loadPolicy();
  const timeoutMinutes = Number(
    args.values['timeout-minutes'] ?? policy.publishingTimeoutMinutes ?? DEFAULT_TIMEOUT_MINUTES,
  );

  /** @param {Record<string, any>} post */
  const isStuck = (post) => {
    if (String(post?.state) !== 'publishing') return false;
    const started = Date.parse(publishingSince(post));
    if (!Number.isFinite(started)) return true;
    return now.getTime() - started > timeoutMinutes * 60000;
  };

  const candidates = postId
    ? calendar.posts.filter((post) => String(post?.id) === postId)
    : calendar.posts.filter(isStuck);

  // ---- حالت نمایشی ----
  if (!args.values.resolve) {
    head(`پست‌های گیرکرده در publishing (آستانه ${timeoutMinutes} دقیقه)`);
    if (candidates.length === 0) {
      ok('هیچ پستی گیر نکرده است.');
      return finish(EXIT_CODES.ok, { ok: true, stuck: 0, timeoutMinutes });
    }
    for (const post of candidates) {
      const since = publishingSince(post);
      if (String(post.state) !== 'publishing') {
        warn(`${post.id}: وضعیت «${post.state}» است، نه publishing. چیزی برای حل نیست.`);
        continue;
      }
      const attempts = attemptCount(post);
      const tokens = validTokens(post.id, now);
      bad(`${post.id} — ${ageFa(since, now)} در publishing (از ${faDate(since)})`);
      info(`  تلاش انجام‌شده: ${attempts}${attempts >= 2 ? '  ← نیاز به --force-after-repeated-unknown' : ''}`);
      info(`  توکن (۱۵ دقیقه معتبر): ${tokens[0]}`);
      info('  اگر مطمئنی پست روی پلتفرم نیست:');
      info(`    node scripts\\reconcile.mjs --resolve ${post.id} --token ${tokens[0]} --outcome not-published${attempts >= 2 ? ' --force-after-repeated-unknown' : ''} --yes`);
      info('  اگر می‌دانی پست منتشر شده و شناسه‌اش را داری:');
      info(`    node scripts\\reconcile.mjs --resolve ${post.id} --token ${tokens[0]} --outcome published --remote-id <شناسه> --yes`);
    }
    return finish(EXIT_CODES.ok, {
      ok: true,
      stuck: candidates.length,
      timeoutMinutes,
      posts: candidates.map((post) => ({
        postId: String(post.id),
        attempts: attemptCount(post),
        since: publishingSince(post),
        token: validTokens(post.id, now)[0],
      })),
    });
  }

  // ---- حالت حل ----
  head(`حل ${postId}`);
  const found = findPost(calendar.data, postId);
  const post = found.post;
  if (!post) {
    bad(`پست «${postId}» در تقویم نیست.`);
    return finish(EXIT_CODES.config, { ok: false, error: 'POST_NOT_FOUND', postId });
  }
  if (String(post.state) !== 'publishing') {
    bad(`پست در وضعیت «${post.state}» است، نه publishing.`);
    info('حل‌کردن فقط برای پست گیرکرده در publishing معنا دارد.');
    return finish(EXIT_CODES.usage, { ok: false, error: 'NOT_PUBLISHING', postId, state: post.state });
  }

  const attempts = attemptCount(post);
  const outcome = String(args.values.outcome ?? '').trim();
  if (outcome !== 'not-published' && outcome !== 'published') {
    bad('مقدار --outcome باید not-published یا published باشد.');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (outcome === 'published' && !String(args.values['remote-id'] ?? '').trim()) {
    bad('برای outcome=published شناسهٔ پست در پلتفرم لازم است: --remote-id <id>');
    info('بدون شناسه، «منتشر شد» یک ادعا است، نه یک واقعیت.');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (!token) {
    bad('توکن لازم است: --token <t>  (از اجرای قبلی همین اسکریپت)');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const accepted = validTokens(postId, now);
  if (!accepted.includes(token)) {
    bad('توکن نادرست یا منقضی است.');
    info(`توکن معتبر همین حالا: ${accepted[0]}`);
    info('توکن از هش پست و دقیقه ساخته می‌شود؛ عمداً باید از خروجی خوانده شود.');
    return finish(EXIT_CODES.approval, { ok: false, error: 'BAD_TOKEN', postId });
  }
  if (attempts >= 2 && !args.flags.has('force-after-repeated-unknown')) {
    bad(`این ${attempts}امین تلاش است؛ دو بار «نمی‌دانم» یعنی یک الگوی خراب.`);
    info('اگر واقعاً بررسی کردی، --force-after-repeated-unknown را اضافه کن.');
    return finish(EXIT_CODES.approval, { ok: false, error: 'REPEATED_UNKNOWN', postId, attempts });
  }
  if (!args.flags.has('yes')) {
    warn('بدون --yes چیزی نوشته نشد. برای اعمال:');
    info(`  node scripts\\reconcile.mjs --resolve ${postId} --token ${token} --outcome ${outcome}${outcome === 'published' ? ` --remote-id ${args.values['remote-id']}` : ''} --yes`);
    return finish(EXIT_CODES.usage, { ok: false, error: 'NEED_YES', postId });
  }

  const remoteId = String(args.values['remote-id'] ?? '').trim();
  /** @type {Record<string, any>} */
  let audit = {};
  try {
    await updateCalendar(
      pathsFor().calendar,
      (data) => {
        const target = findPost(data, postId);
        if (!target.post) throw new Error('پست در حین حل از تقویم حذف شد.');
        const transition =
          outcome === 'published'
            ? applyTransition(target.post, 'published', {
                actor: 'owner:reconcile',
                reason: 'reconcile: مالک تأیید کرد پست منتشر شده است',
                remoteId,
              })
            : applyTransition(target.post, 'failed', {
                actor: 'owner:reconcile',
                reason: 'reconcile: مالک تأیید کرد پست منتشر نشده است',
                error: 'reconcile: not-published',
                retryable: true,
              });
        const next = transition.post;
        next.attempt = attempts + 1;
        delete next.publishingSince;
        delete next.publishingAt;
        data.posts[target.index] = next;
        audit = transition.audit;
        return transition.audit;
      },
      { lockDir: path.join(pathsFor().runtime, 'locks') },
    );
  } catch (error) {
    bad(`نوشتن تقویم ممکن نشد: ${error?.message ?? error}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'CALENDAR_WRITE_FAILED', postId });
  }

  await appendJsonl(pathsFor().audit, {
    ...audit,
    event: 'reconcile.resolved',
    decision: outcome,
    tokenUsed: token,
    remoteId: remoteId || null,
    attempts: attempts + 1,
  });

  ok(outcome === 'published' ? 'پست به published منتقل شد.' : 'پست به failed منتقل شد (retryable).');
  info(`تلاش ثبت‌شده: ${attempts + 1}`);
  info('خط audit: reconcile.resolved');
  if (outcome === 'not-published') {
    info('نکته: SAFETY R3 می‌گوید به approved برگردد، اما lib/state.mjs گذار publishing→approved را مجاز نمی‌داند.');
    info('پس failed ثبت شد؛ برای تلاش دوباره، گذار failed→publishing در ماشین حالت مجاز است.');
  }

  return finish(EXIT_CODES.ok, {
    ok: true,
    postId,
    outcome,
    attempts: attempts + 1,
    remoteId: remoteId || null,
    audit,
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
