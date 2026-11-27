#!/usr/bin/env node
/**
 * @file review-server.mjs — همان صفحهٔ مرور، سرو‌شده روی localhost.
 *
 * چرا این فایل: در حالت `file://` مرورگر اجازهٔ نوشتن فایل نمی‌دهد و دکمه‌ها
 * فقط می‌توانند `decisions.json` بدهند. با سرور محلی، هر دکمه مستقیم
 * `runtime/approvals/<postId>.json` را می‌نویسد.
 *
 * منطق صفحه و سرور در `review/review.mjs` است (`buildPage` و `servePage`)؛
 * این فایل فقط پورت و گزینه‌ها را می‌دهد. هیچ HTML یا مسیری این‌جا کپی نشده.
 *
 * اجرا:
 *   node scripts\review-server.mjs
 *   node scripts\review-server.mjs --port 8100
 *
 * کد خروج: 0 وقتی با Ctrl+C بسته شود | 2 اگر سرور یا صفحه بالا نیاید
 */

import {
  EXIT_CODES,
  bad,
  finish,
  head,
  info,
  ok,
  parseArgv,
  showHelp,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `سرور صفحهٔ مرور — Morvariz Social Studio

استفاده:
  node scripts/review-server.mjs [--port 8099] [--states validated] [--approver <نام>]

گزینه‌ها:
  --port <n>        پورت محلی (پیش‌فرض ۸۰۹۹)
  --states <list>   کدام وضعیت‌ها روی صفحه بیایند (پیش‌فرض: validated)
  --approver <نام>  نام پیش‌فرض تأییدکننده
  --help, -h        همین راهنما

آنچه می‌کند:
  ۱) صفحه را می‌سازد (review/index.html)
  ۲) آن را فقط روی 127.0.0.1 سرو می‌کند
  ۳) هر دکمهٔ تأیید/رد/تعویق مستقیم پرونده می‌نویسد:
     runtime\\approvals\\<postId>.json و یک خط در decisions.jsonl

برای توقف: Ctrl+C

کد خروج: 0 بسته‌شدن عادی | 2 خطای صفحه یا سرور
`;

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['port', 'states', 'approver'] });
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.config);
  }

  const port = args.values.port === undefined ? 8099 : Number(args.values.port);
  if (!Number.isInteger(port) || port <= 0 || port > 65535) {
    bad('مقدار --port باید عددی بین ۱ و ۶۵۵۳۵ باشد.');
    return showHelp(HELP, EXIT_CODES.config);
  }

  const statesRaw = String(args.values.states ?? 'validated')
    .split(',')
    .map((state) => state.trim())
    .filter(Boolean);
  const states = statesRaw.length > 0 ? statesRaw : ['validated'];
  const approver =
    String(args.values.approver ?? process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:review-page').trim() ||
    'owner:review-page';

  let review;
  try {
    review = await import('../review/review.mjs');
  } catch (error) {
    bad(`ماژول صفحهٔ مرور بارگذاری نشد: ${error?.message ?? error}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'REVIEW_MODULE_FAILED' });
  }

  head('۱) ساخت صفحه');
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

  // سرور تا Ctrl+C برنمی‌گردد؛ همان تابع مشترک با review\\review.mjs --serve.
  return review.servePage({ states, approver, port });
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      if (typeof code === 'number') process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X]   خطای پیش‌بینی‌نشده: ${error?.stack ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}
