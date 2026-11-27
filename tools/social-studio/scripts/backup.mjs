/**
 * @file backup.mjs — پشتیبان‌گیری از محتوا و گزارش ممیزی.
 *
 * چه چیزی کپی می‌شود: همهٔ `content/` (تقویم، پیش‌نویس‌ها، دارایی‌ها) و
 * `runtime/audit.jsonl`. مقصد: `runtime/backups/YYYY-MM-DD-HHmm/`.
 * نگه‌داری: ۱۴ پشتیبان تازه‌تر می‌مانند، بقیه پاک می‌شوند.
 *
 * قاعدهٔ ایمنی: این اسکریپت فقط داخل `runtime/backups/` پاک می‌کند و هیچ
 * فایل دیگری را حتی لمس نمی‌کند. اگر مسیر خروجی درست نباشد، به‌جای حدس زدن
 * با خطا متوقف می‌شود.
 *
 * اجرا:
 *   node tools\social-studio\scripts\backup.mjs
 *   node tools\social-studio\scripts\backup.mjs --keep=30
 *
 * وابستگی خارجی: هیچ.
 */

import fs from 'node:fs';
import path from 'node:path';
import {
  P,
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

/** چند پشتیبان نگه داشته شود (طبق قرارداد: ۱۴). */
export const DEFAULT_KEEP = 14;

/** الگوی نام پوشهٔ پشتیبان. */
const NAME_PATTERN = /^\d{4}-\d{2}-\d{2}-\d{4}(-\d+)?$/;

/**
 * همهٔ پوشه‌های پشتیبان، از قدیمی به جدید.
 * @returns {Array<{name: string, dir: string, at: number}>}
 */
export function listBackups() {
  if (!exists(P.backups)) return [];
  return fs
    .readdirSync(P.backups, { withFileTypes: true })
    .filter((entry) => entry.isDirectory() && NAME_PATTERN.test(entry.name))
    .map((entry) => {
      const dir = path.join(P.backups, entry.name);
      return { name: entry.name, dir, at: fs.statSync(dir).mtimeMs };
    })
    .sort((a, b) => a.name.localeCompare(b.name));
}

/**
 * یک نام یکتا برای پشتیبان امروز می‌سازد (اگر همان دقیقه یکی باشد، پسوند می‌گیرد).
 * @param {Date} [now]
 * @returns {string}
 */
function uniqueName(now = new Date()) {
  const base = stamp(now);
  let name = base;
  let counter = 2;
  while (exists(path.join(P.backups, name))) {
    name = `${base}-${counter}`;
    counter += 1;
  }
  return name;
}

/**
 * پشتیبان می‌سازد و پشتیبان‌های قدیمی را هرس می‌کند.
 * این تابع هم از CLI و هم از restore.mjs استفاده می‌شود.
 *
 * @param {{keep?: number, quiet?: boolean}} [options]
 * @returns {{ok: boolean, name?: string, dir?: string, files: number, bytes: number, pruned: string[], skipped: string[]}}
 */
export function createBackup(options = {}) {
  const keep = Number.isInteger(options.keep) && options.keep > 0 ? options.keep : DEFAULT_KEEP;
  const quiet = options.quiet === true;
  /** @type {string[]} */
  const skipped = [];
  /** @type {string[]} */
  const pruned = [];
  let files = 0;
  let bytes = 0;

  // ۱) محافظ: پوشهٔ پشتیبان باید واقعاً زیر runtime باشد.
  const runtimeRoot = path.resolve(P.runtime);
  const backupRoot = path.resolve(P.backups);
  if (backupRoot !== path.join(runtimeRoot, 'backups')) {
    throw new Error(`مسیر پشتیبان غیرمنتظره است و برای ایمنی متوقف شدم: ${backupRoot}`);
  }

  ensureDir(P.backups);
  const name = uniqueName();
  const target = path.join(P.backups, name);
  if (!isInside(target, P.backups)) {
    throw new Error(`مسیر مقصد خارج از پوشهٔ پشتیبان است: ${target}`);
  }
  ensureDir(target);

  // ۲) content/ — اگر نبود، پشتیبان بدون آن ساخته می‌شود ولی صریح می‌گوییم.
  if (exists(P.content)) {
    const sourceFiles = walkFiles(P.content);
    const destContent = path.join(target, 'content');
    ensureDir(destContent);
    for (const file of sourceFiles) {
      const relative = path.relative(P.content, file);
      const dest = path.join(destContent, relative);
      ensureDir(path.dirname(dest));
      fs.copyFileSync(file, dest);
      files += 1;
      bytes += fs.statSync(file).size;
    }
    if (!quiet) info(`content/ کپی شد — ${num(sourceFiles.length)} فایل، ${humanBytes(bytes)}`);
  } else {
    skipped.push('content/ (وجود ندارد)');
    if (!quiet) caution('پوشهٔ content وجود ندارد؛ پشتیبان فقط گزارش ممیزی را دارد.');
  }

  // ۳) runtime/audit.jsonl
  if (exists(P.audit)) {
    const destAudit = path.join(target, 'audit.jsonl');
    fs.copyFileSync(P.audit, destAudit);
    const size = fs.statSync(destAudit).size;
    files += 1;
    bytes += size;
    if (!quiet) info(`runtime/audit.jsonl کپی شد — ${humanBytes(size)}`);
  } else {
    skipped.push('runtime/audit.jsonl (وجود ندارد)');
    if (!quiet) caution('audit.jsonl وجود ندارد؛ فقط محتوا پشتیبان شد.');
  }

  // ۴) فهرست پشتیبان (برای restore و برای اینکه بدانی چه چیزی داخلش است)
  const manifest = {
    schemaVersion: 1,
    createdAt: new Date().toISOString(),
    name,
    source: P.studio,
    items: {
      content: exists(path.join(target, 'content')),
      audit: exists(path.join(target, 'audit.jsonl')),
    },
    files,
    bytes,
    skipped,
  };
  fs.writeFileSync(path.join(target, 'manifest.json'), `${JSON.stringify(manifest, null, 2)}\n`, 'utf8');

  // ۵) هرس: فقط پوشه‌های پشتیبان، فقط داخل runtime/backups.
  const all = listBackups();
  const excess = all.length - keep;
  if (excess > 0) {
    for (const entry of all.slice(0, excess)) {
      if (!isInside(entry.dir, P.backups)) {
        // هرگز بیرون از پوشهٔ پشتیبان پاک نمی‌کنیم.
        continue;
      }
      fs.rmSync(entry.dir, { recursive: true, force: true });
      pruned.push(entry.name);
    }
  }

  return { ok: true, name, dir: target, files, bytes, pruned, skipped };
}

/**
 * چک اصلی CLI.
 * @returns {Promise<number>}
 */
async function main() {
  const { flags } = parseArgs(process.argv);
  const keep = flags.keep ? Number(flags.keep) : DEFAULT_KEEP;
  const report = createReport();

  process.stdout.write('Social Studio — پشتیبان‌گیری\n');
  info(`مقصد: ${P.backups}`);
  info(`نگه‌داری: ${keep} پشتیبان تازه‌تر`);

  head('۱) بررسی ورودی‌ها');
  if (!exists(P.content) && !exists(P.audit)) {
    fail(report, 'نه content هست و نه audit.jsonl؛ چیزی برای پشتیبان‌گیری نیست.');
    return finish(report, 'پشتیبان‌گیری');
  }
  pass(report, 'ورودی‌ها بررسی شد.');

  head('۲) کپی');
  let result;
  try {
    result = createBackup({ keep });
  } catch (error) {
    fail(report, error.message);
    return finish(report, 'پشتیبان‌گیری');
  }
  pass(report, `پشتیبان ساخته شد: ${result.dir}`);
  info(`جمع: ${num(result.files)} فایل، ${humanBytes(result.bytes)}`);
  for (const item of result.skipped) info(`رد شد: ${item}`);

  head('۳) هرس پشتیبان‌های قدیمی');
  if (result.pruned.length === 0) {
    info(`چیزی برای حذف نبود (کمتر از ${keep} پشتیبان داری).`);
  } else {
    for (const name of result.pruned) info(`حذف شد: ${name}`);
    pass(report, `${result.pruned.length} پشتیبان قدیمی پاک شد.`);
  }

  const remaining = listBackups();
  info(`پشتیبان‌های موجود: ${remaining.length}`);
  if (remaining.length > 0) info(`تازه‌ترین: ${remaining[remaining.length - 1].name}`);

  return finish(report, 'پشتیبان‌گیری');
}

if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { main };
