/**
 * @file restore.mjs — برگرداندن یک پشتیبان به جای خودش.
 *
 * قاعده‌های ایمنی:
 *   ۱) بدون `--yes` هیچ کاری نمی‌کند؛ فقط فهرست پشتیبان‌ها را نشان می‌دهد.
 *   ۲) قبل از برگرداندن، از وضعیت فعلی یک پشتیبان ایمنی می‌گیرد.
 *   ۳) هیچ فایلی را پاک نمی‌کند. فایل‌های تازه‌تر که در پشتیبان نیستند
 *      سر جای خودشان می‌مانند (BRIEF: حذف فایل کاربر ممنوع).
 *   ۴) `audit.jsonl` فقط append می‌شود؛ پس به‌طور پیش‌فرض بازنویسی نمی‌شود و
 *      کنار فایل فعلی با نام تازه نوشته می‌شود.
 *
 * اجرا:
 *   node tools\social-studio\scripts\restore.mjs                 (فهرست)
 *   node tools\social-studio\scripts\restore.mjs 2026-11-25-1012 --yes
 *   node tools\social-studio\scripts\restore.mjs 2026-11-25-1012 --yes --replace-audit
 *
 * وابستگی خارجی: هیچ.
 */

import fs from 'node:fs';
import path from 'node:path';
import {
  P,
  bad,
  catchAll,
  caution,
  createReport,
  ensureDir,
  exists,
  fail,
  finish,
  head,
  humanBytes,
  info,
  isInside,
  isMain,
  num,
  parseArgs,
  pass,
  stamp,
  walkFiles,
} from './_cli.mjs';
import { createBackup, listBackups } from './backup.mjs';

/**
 * اندازه و تعداد فایل‌های یک پوشهٔ پشتیبان.
 * @param {string} dir
 * @returns {{files: number, bytes: number}}
 */
function measure(dir) {
  const files = walkFiles(dir);
  let bytes = 0;
  for (const file of files) bytes += fs.statSync(file).size;
  return { files: files.length, bytes };
}

/**
 * فهرست پشتیبان‌ها را چاپ می‌کند.
 * @returns {number} تعداد
 */
function printList() {
  const backups = listBackups();
  head('پشتیبان‌های موجود');
  if (backups.length === 0) {
    caution('هیچ پشتیبانی نیست. یک‌بار این را بزن:  node scripts\\backup.mjs');
    return 0;
  }
  for (const entry of [...backups].reverse()) {
    const { files, bytes } = measure(entry.dir);
    const hasContent = exists(path.join(entry.dir, 'content'));
    const hasAudit = exists(path.join(entry.dir, 'audit.jsonl'));
    const parts = [hasContent ? 'محتوا' : null, hasAudit ? 'ممیزی' : null].filter(Boolean);
    info(`${entry.name}  —  ${num(files)} فایل، ${humanBytes(bytes)}${parts.length ? `، شامل: ${parts.join(' + ')}` : ''}`);
  }
  info('برای برگرداندن:  node scripts\\restore.mjs <نام> --yes');
  return backups.length;
}

/**
 * چک اصلی.
 * @returns {Promise<number>}
 */
async function main() {
  const { flags, rest } = parseArgs(process.argv);
  const report = createReport();

  process.stdout.write('Social Studio — برگرداندن پشتیبان\n');

  const wanted = rest[0] ? String(rest[0]).trim() : '';
  if (!wanted) {
    printList();
    return 0;
  }

  // ۱) اعتبار نام (نه مسیر، فقط نام پوشه)
  if (wanted.includes('/') || wanted.includes('\\') || wanted.includes('..')) {
    fail(report, 'نام پشتیبان نباید مسیر داشته باشد. فقط همان نام پوشه را بده.');
    return finish(report, 'برگرداندن');
  }
  const source = path.join(P.backups, wanted);
  if (!exists(source) || !fs.statSync(source).isDirectory()) {
    fail(report, `پشتیبان «${wanted}» پیدا نشد.`);
    printList();
    return finish(report, 'برگرداندن');
  }
  if (!isInside(source, P.backups)) {
    fail(report, `مسیر «${source}» خارج از پوشهٔ پشتیبان است. متوقف شدم.`);
    return finish(report, 'برگرداندن');
  }

  head('۱) پشتیبان انتخاب‌شده');
  const { files, bytes } = measure(source);
  info(`${wanted} — ${num(files)} فایل، ${humanBytes(bytes)}`);
  const hasContent = exists(path.join(source, 'content'));
  const hasAudit = exists(path.join(source, 'audit.jsonl'));
  if (!hasContent && !hasAudit) {
    fail(report, 'این پشتیبان نه محتوا دارد نه ممیزی؛ چیزی برای برگرداندن نیست.');
    return finish(report, 'برگرداندن');
  }
  info(`محتوا: ${hasContent ? 'دارد' : 'ندارد'} | ممیزی: ${hasAudit ? 'دارد' : 'ندارد'}`);

  // ۲) قفل ایمنی
  if (flags.yes !== true) {
    head('۲) تأیید لازم است');
    bad(
      'بدون --yes چیزی عوض نمی‌شود. این کار پست‌های فعلی را با نسخهٔ پشتیبان جایگزین می‌کند.',
    );
    info(`اگر مطمئنی، دقیقاً همین را بزن:`);
    info(`  node scripts\\restore.mjs ${wanted} --yes`);
    return 1;
  }

  // ۳) پشتیبان ایمنی از وضعیت فعلی
  head('۲) پشتیبان ایمنی از وضعیت فعلی');
  try {
    const safety = createBackup({ quiet: false });
    pass(report, `پشتیبان ایمنی ساخته شد: ${safety.name}`);
  } catch (error) {
    fail(report, `پشتیبان ایمنی ساخته نشد و برگرداندن انجام نشد: ${error.message}`);
    return finish(report, 'برگرداندن');
  }

  // ۴) برگرداندن محتوا (فقط نوشتن/جایگزینی، هیچ حذفی)
  head('۳) برگرداندن محتوا');
  let restored = 0;
  let restoredBytes = 0;
  if (hasContent) {
    const backupContent = path.join(source, 'content');
    const filesInBackup = walkFiles(backupContent);
    ensureDir(P.content);
    for (const file of filesInBackup) {
      const relative = path.relative(backupContent, file);
      const dest = path.join(P.content, relative);
      if (!isInside(dest, P.content)) {
        caution(`مسیر مشکوک رد شد: ${relative}`);
        continue;
      }
      ensureDir(path.dirname(dest));
      fs.copyFileSync(file, dest);
      restored += 1;
      restoredBytes += fs.statSync(file).size;
    }
    pass(report, `${num(restored)} فایل برگردانده شد (${humanBytes(restoredBytes)}).`);
    info('فایل‌هایی که در پشتیبان نبودند پاک نشدند — دست‌نخورده سر جای خودشان‌اند.');
  } else {
    caution('این پشتیبان محتوا ندارد؛ فقط ممیزی بررسی می‌شود.');
  }

  // ۵) ممیزی: append-only
  head('۴) گزارش ممیزی');
  if (hasAudit) {
    const backupAudit = path.join(source, 'audit.jsonl');
    if (!exists(P.audit)) {
      ensureDir(P.runtime);
      fs.copyFileSync(backupAudit, P.audit);
      pass(report, 'audit.jsonl نبود؛ از پشتیبان بازگردانده شد.');
    } else if (flags['replace-audit'] === true) {
      const before = fs.statSync(P.audit).size;
      fs.copyFileSync(backupAudit, P.audit);
      caution(report, `audit.jsonl با نسخهٔ پشتیبان جایگزین شد (${humanBytes(before)} → ${humanBytes(fs.statSync(P.audit).size)}).`);
    } else {
      const side = path.join(P.runtime, `audit.restored-${stamp()}.jsonl`);
      fs.copyFileSync(backupAudit, side);
      caution(report, 'audit.jsonl فعلی دست‌نخورده ماند (قاعده: فقط append).');
      info(`نسخهٔ پشتیبان کنارش نوشته شد: ${side}`);
      info('اگر واقعاً می‌خواهی جایگزین شود، همان دستور را با --replace-audit تکرار کن.');
    }
  } else {
    info('این پشتیبان audit.jsonl ندارد؛ چیزی برای برگرداندن نبود.');
  }

  head('پایان');
  info('قدم بعدی: صفحهٔ مرور را بازسازی کن تا با محتوای برگشته بخواند:');
  info('  node review\\review.mjs');
  return finish(report, 'برگرداندن');
}

if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { main };
