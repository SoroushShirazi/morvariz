#!/usr/bin/env node
/**
 * @file build-review.mjs — نام مستندشدهٔ ساخت صفحهٔ مرور.
 *
 * منطق ساخت صفحه در `review/review.mjs` است و همان‌جا تست شده. این فایل
 * فقط آرگومان را می‌گیرد و همان توابع را صدا می‌زند (`buildPage` و
 * `ingestDecisions`). هیچ HTML یا قاعده‌ای این‌جا کپی نشده.
 *
 * اجرا:
 *   node scripts\build-review.mjs
 *   node scripts\build-review.mjs --from-file decisions.json
 *   node scripts\build-review.mjs --states validated,quoted --approver "owner:hiroy"
 *
 * کد خروج: 0 موفق | 1 ردیف ردشده در فایل تصمیم‌ها | 2 خطای پیکربندی
 */

import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  ok,
  parseArgv,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `ساخت صفحهٔ مرور — Morvariz Social Studio

استفاده:
  node scripts/build-review.mjs [--from-file <فایل>] [--states <فهرست>]
                                [--approver <نام>] [--json]

گزینه‌ها:
  --from-file <path>  تصمیم‌های دانلودشده از صفحه را وارد کن (همان
                      decisions.json) و بعد صفحه را بازسازی کن
  --states <list>     کدام وضعیت‌ها روی صفحه بیایند (پیش‌فرض: validated)
  --approver <نام>    نام پیش‌فرض تأییدکننده روی صفحه
  --json              یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h          همین راهنما

خروجی: review/index.html (همان فایلی که با file:// باز می‌شود)

این اسکریپت همان کاری را می‌کند که:
  node review\\review.mjs
و برای ورود تصمیم‌ها همان:
  node review\\review.mjs --from-file decisions.json

کد خروج: 0 موفق | 1 ردیف ردشده | 2 خطای پیکربندی
`;

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['from-file', 'states', 'approver'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  // ماژول صفحه؛ فقط از راه import — هیچ‌چیز این‌جا کپی نمی‌شود.
  let review;
  try {
    review = await import('../review/review.mjs');
  } catch (error) {
    bad(`ماژول صفحهٔ مرور بارگذاری نشد: ${error?.message ?? error}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'REVIEW_MODULE_FAILED' });
  }

  const statesRaw = String(args.values.states ?? 'validated')
    .split(',')
    .map((state) => state.trim())
    .filter(Boolean);
  const states = statesRaw.length > 0 ? statesRaw : ['validated'];
  const approver =
    String(args.values.approver ?? process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:review-page').trim() ||
    'owner:review-page';

  /** @type {{written: number, failed: number, errors: string[]}|null} */
  let ingest = null;

  // ۱) تصمیم‌های دانلودشده (اختیاری)
  if (args.values['from-file'] !== undefined) {
    const file = String(args.values['from-file']);
    head('۱) ورود تصمیم‌ها');
    info(`فایل: ${path.isAbsolute(file) ? file : path.resolve(process.cwd(), file)}`);
    try {
      ingest = review.ingestDecisions(file, { states, approver });
    } catch (error) {
      bad(`خواندن فایل تصمیم‌ها ممکن نشد: ${error?.message ?? error}`);
      return finish(EXIT_CODES.config, { ok: false, error: 'DECISIONS_READ_FAILED' });
    }
    for (const problem of ingest.errors) bad(problem);
    if (ingest.written > 0) ok(`${ingest.written} پروندهٔ تأیید نوشته شد.`);
    if (ingest.failed > 0) warn(`${ingest.failed} ردیف پذیرفته نشد.`);
    if (ingest.written === 0 && ingest.failed === 0) info('فایلی تصمیمی نداشت.');
  }

  // ۲) ساخت صفحه
  head('۲) ساخت صفحه');
  const built = review.buildPage({ states, approver });
  if (!built.ok) {
    bad(`نوشتن صفحه ممکن نشد: ${built.error}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'BUILD_FAILED', message: built.error });
  }
  ok(`صفحه ساخته شد: ${built.file}`);
  if (built.posts === 0) {
    info(built.found ? 'هیچ پستی در صف تأیید نیست؛ صفحه با حالت خالی ساخته شد.' : 'تقویم پیدا نشد؛ صفحه با حالت خطا ساخته شد.');
  } else {
    info(`${built.posts} پست در صف تأیید روی صفحه است.`);
  }
  info(`برای دیدن: ${built.file}`);
  info('برای تأیید با دکمه‌ها:  node scripts\\review-server.mjs');

  if (ingest && ingest.failed > 0) {
    return finish(EXIT_CODES.usage, {
      ok: false,
      file: built.file,
      posts: built.posts,
      ingest,
      error: 'DECISIONS_REJECTED',
    });
  }

  return finish(EXIT_CODES.ok, {
    ok: true,
    file: built.file,
    posts: built.posts,
    states,
    ingest,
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
