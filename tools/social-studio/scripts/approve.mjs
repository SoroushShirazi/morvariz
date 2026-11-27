#!/usr/bin/env node
/**
 * @file approve.mjs — تأیید یک پست از خط فرمان، گره‌خورده به هش payload.
 *
 * چرا این‌جا و نه در یک نود n8n: تأیید باید هم از تلگرام، هم از صفحهٔ مرور و
 * هم از خط فرمان ممکن باشد؛ هر سه مسیر باید **همان** هش را بسازند.
 *
 * refuse می‌کند وقتی:
 *   • پست در وضعیت validated نباشد (exit 3)
 *   • payload واقعی نداشته باشد یا ناقص باشد (exit 3)
 *   • مقصدهای payload با مقصدهای پست یکی نباشد (exit 5)
 *   • متن پست و payload با هم نخوانند (exit 5)
 *   • هویت حساب معلوم نباشد، پس تأیید مقصد را قفل نکند (exit 3)
 *
 * اجرا:
 *   node scripts\approve.mjs --post <id> --approver "owner:hiroy"
 *   node scripts\approve.mjs --post <id> --approver "owner:hiroy" --note "قیمت چک شد"
 *
 * کد خروج: 0 موفق | 1 استفاده | 2 پیکربندی | 3 مسدود | 5 یکپارچگی تأیید
 */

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
import { approvePost } from './_approve-core.mjs';

const HELP = `تأیید پست — Morvariz Social Studio

استفاده:
  node scripts/approve.mjs --post <شناسهٔ پست> --approver <نام> [--note <متن>] [--json]

گزینه‌ها:
  --post <id>       شناسهٔ پست در content/calendar.json (باید validated باشد)
  --approver <name> نام تأییدکننده؛ در رکورد و audit ثبت می‌شود
  --note <text>     یادداشت اختیاری برای دلیل تأیید
  --json            یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h        همین راهنما

چه چیزی ثبت می‌شود:
  • رکورد تأیید داخل همان پست تقویم: approvalId، approverId، approvedAt،
    expiresAt، payloadHash، hashVersion، targets، note
  • یک خط approval.granted در runtime/audit.jsonl
  • وضعیت پست از validated به approved می‌رود (lib/state.mjs)

هش روی همان payloadی زده می‌شود که منتشر می‌شود (SAFETY.md بند A1).
اگر متن یا رسانه یا مقصد بعد از تأیید عوض شود، هش نمی‌خواند و پست برمی‌گردد.

کد خروج:
  0 موفق | 1 خطای استفاده | 2 پیکربندی | 3 مسدود | 5 یکپارچگی تأیید
`;

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['post', 'approver', 'note'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const postId = String(args.values.post ?? '').trim();
  const approver = String(args.values.approver ?? process.env.SOCIAL_STUDIO_APPROVER ?? '').trim();
  if (!postId) {
    bad('شناسهٔ پست لازم است: --post <id>');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (!approver) {
    bad('نام تأییدکننده لازم است: --approver <name>');
    info('می‌توانی یک‌بار متغیر محیطی SOCIAL_STUDIO_APPROVER را هم بگذاری.');
    return showHelp(HELP, EXIT_CODES.usage);
  }

  head(`تأیید ${postId}`);
  const result = await approvePost({
    postId,
    approver,
    note: args.values.note ?? '',
    channel: 'review-local',
  });

  if (!result.ok) {
    bad(result.message);
    if (result.code === 'NO_PAYLOAD' || result.code === 'PAYLOAD_INCOMPLETE') {
      info('تأیید فقط روی محتوای واقعی معنا دارد. اول متن چهارزبانه و payload را بساز.');
    }
    if (result.code === 'STATE_VALIDATED') {
      info('این پیام نباید دیده شود؛ اگر دیدی یک باگ است.');
    }
    if (String(result.code).startsWith('STATE_')) {
      info('ترتیب درست: idea → drafted → validated → quoted → approved.');
    }
    return finish(result.exit, { ok: false, error: result.code, message: result.message, postId });
  }

  const record = result.record ?? {};
  const fingerprint = String(record.payloadHash ?? '').replace(/^sha256:/, '').slice(0, 12);
  ok('تأیید ثبت شد.');
  info(`شناسهٔ تأیید: ${record.approvalId}`);
  info(`تأییدکننده: ${record.approverId}`);
  info(`اثر انگشت هش: ${fingerprint}…`);
  info(`مقصدها: ${(result.targets ?? []).join(', ')}`);
  info(`زبان‌ها: ${(result.locales ?? []).join(', ')}`);
  info(`اعتبار تا: ${record.expiresAt}`);
  if (record.payloads) {
    info('هش هر مقصد هم ثبت شد تا انتشارکننده بتواند همان را بسنجد.');
  } else {
    warn('متن پست (texts) وجود ندارد، پس فقط هش payload ثبت شد؛ انتشارکننده باید همین payload را بفرستد.');
  }
  info('خط audit: approval.granted در runtime/audit.jsonl');

  return finish(EXIT_CODES.ok, {
    ok: true,
    postId,
    record,
  });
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
