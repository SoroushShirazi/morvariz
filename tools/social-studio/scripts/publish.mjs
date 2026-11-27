#!/usr/bin/env node
/**
 * @file publish.mjs — نام مستندشدهٔ انتشارکننده، بدون یک خط منطق تکراری.
 *
 * چرا این فایل فقط «پوسته» است: منطق انتشار در `lib/publish.mjs` است و
 * همان‌جا تست شده. اگر این‌جا هم منطق بنویسیم، دو انتشارکننده داریم و
 * دیر یا زود از هم جدا می‌شوند.
 *
 * چرا child process و نه import: قرارداد CLI می‌گوید stdout **دقیقاً یک خط
 * JSON** است و آن خط از وضعیت داخلی ماژول ساخته می‌شود (REPORT). آن وضعیت
 * export نشده، پس تنها راهی که خروجی و کد خروج را بی‌کم‌وکاست یکسان نگه
 * می‌دارد، اجرای همان فایل با همان آرگومان‌ها و همان stdio است.
 *
 * اجرا:
 *   node scripts\publish.mjs --post <id> --platform <id> --dry-run
 *   node scripts\publish.mjs --draft <path> --platform <id> --dry-run
 *
 * کد خروج و خروجی: عیناً همان `lib/publish.mjs`
 *   0 موفق | 1 استفاده | 2 تنظیمات | 3 توقف | 4 نقض قاعده
 *   5 یکپارچگی تأیید | 6 خطای آداپتور | 7 نیاز به انسان
 */

import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const TARGET = path.resolve(HERE, '..', 'lib', 'publish.mjs');

const argv = process.argv.slice(2);

// راهنمای خودِ انتشارکننده فقط یک تفاوت دارد: نام فایل. اگر کسی --help
// بزند، همان راهنمای کامل lib را می‌بیند که قرارداد واقعی است.
const result = spawnSync(process.execPath, [TARGET, ...argv], {
  stdio: 'inherit',
  windowsHide: true,
});

if (result.error) {
  process.stderr.write(`[X]   انتشارکننده اجرا نشد: ${result.error.message}\n`);
  process.stderr.write(`      مسیر: ${TARGET}\n`);
  process.exitCode = 2;
} else if (typeof result.status === 'number') {
  process.exitCode = result.status;
} else {
  // کشته‌شدن با سیگنال (مثلاً Ctrl+C): کد غیرصفر، بدون ادعای موفقیت.
  process.stderr.write(`[X]   انتشارکننده با سیگنال تمام شد (${result.signal ?? 'نامشخص'}).\n`);
  process.exitCode = 3;
}
