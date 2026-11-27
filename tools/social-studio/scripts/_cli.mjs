/**
 * @file _cli.mjs — ابزار مشترک خط فرمان برای اسکریپت‌های Social Studio.
 *
 * چرا این فایل هست: هر اسکریپت باید همان شکل پیام فارسی، همان مسیرها و
 * همان شمارش خطا/هشدار را داشته باشد. بدون وابستگی npm؛ فقط ماژول‌های داخلی نود.
 *
 * این فایل خودش اجرا نمی‌شود؛ فقط از اسکریپت‌های دیگر import می‌شود.
 */

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

/** مسیر پوشهٔ همین فایل (`scripts/`). */
export const SCRIPT_DIR = path.dirname(fileURLToPath(import.meta.url));

/** مسیر ریشهٔ `tools/social-studio/`. */
export const STUDIO = path.resolve(SCRIPT_DIR, '..');

/** مسیر ریشهٔ مخزن (`E:\Dental Lab Management`). */
export const REPO = path.resolve(STUDIO, '..', '..');

/**
 * همهٔ مسیرهایی که اسکریپت‌ها لازم دارند، یک‌جا و مطلق.
 * اگر جایی مسیر عوض شد، فقط همین‌جا اصلاح می‌شود.
 */
export const P = Object.freeze({
  studio: STUDIO,
  repo: REPO,
  scripts: SCRIPT_DIR,
  docs: path.join(STUDIO, 'docs'),
  config: path.join(STUDIO, 'config'),
  content: path.join(STUDIO, 'content'),
  drafts: path.join(STUDIO, 'content', 'drafts'),
  assets: path.join(STUDIO, 'content', 'assets'),
  calendar: path.join(STUDIO, 'content', 'calendar.json'),
  workflows: path.join(STUDIO, 'workflows'),
  review: path.join(STUDIO, 'review'),
  reviewPage: path.join(STUDIO, 'review', 'index.html'),
  runtime: path.join(STUDIO, 'runtime'),
  data: path.join(STUDIO, 'runtime', 'n8n'),
  backups: path.join(STUDIO, 'runtime', 'backups'),
  approvals: path.join(STUDIO, 'runtime', 'approvals'),
  audit: path.join(STUDIO, 'runtime', 'audit.jsonl'),
  paused: path.join(STUDIO, 'runtime', 'PAUSED'),
  dryRun: path.join(STUDIO, 'runtime', 'DRY_RUN'),
  n8nDir: path.join(REPO, 'tools', 'n8n', 'runtime'),
  n8nBin: path.join(REPO, 'tools', 'n8n', 'runtime', 'node_modules', 'n8n', 'bin', 'n8n'),
  n8nPkg: path.join(REPO, 'tools', 'n8n', 'runtime', 'node_modules', 'n8n', 'package.json'),
  n8nModules: path.join(REPO, 'tools', 'n8n', 'runtime', 'node_modules'),
});

/** پورت پیش‌فرض ویرایشگر n8n. */
export const N8N_PORT = 5678;

/** پورت پیش‌فرض task broker خود n8n (فقط برای هشدار). */
export const N8N_BROKER_PORT = 5679;

/**
 * حالت JSON: طبق ARCHITECTURE §۸.۳ وقتی `--json` داده می‌شود، stdout فقط
 * یک خط JSON دارد و همهٔ خطوط انسانی فارسی به stderr می‌روند.
 */
let JSON_MODE = false;

/**
 * روشن/خاموش کردن حالت JSON.
 * @param {boolean} value
 */
export function setJsonMode(value) {
  JSON_MODE = Boolean(value);
}

/** @returns {boolean} */
export function isJsonMode() {
  return JSON_MODE;
}

/** جریان خروجی پیام‌های انسانی (stdout در حالت عادی، stderr در حالت JSON). */
function out() {
  return JSON_MODE ? process.stderr : process.stdout;
}

/**
 * نوشتن یک خط ساده (بدون نشانه).
 * @param {string} text
 */
export function say(text = '') {
  out().write(`${text}\n`);
}

/**
 * نوشتن قرارداد ماشین‌خوان: دقیقاً یک خط JSON روی stdout.
 * @param {unknown} payload
 */
export function emitJson(payload) {
  process.stdout.write(`${JSON.stringify(payload)}\n`);
}

/**
 * خط عنوان بخش. بدون رنگ ANSI تا در cmd.exe قدیمی هم درست دیده شود.
 * @param {string} text
 */
export function head(text) {
  out().write(`\n=== ${text} ===\n`);
}

/**
 * یک خط وضعیت.
 * @param {'ok'|'warn'|'bad'|'info'} kind
 * @param {string} text
 */
export function line(kind, text) {
  const mark = { ok: '[OK]  ', warn: '[!]   ', bad: '[X]   ', info: '[i]   ' }[kind] ?? '[i]   ';
  out().write(`${mark}${text}\n`);
}

/** @param {string} text */
export const ok = (text) => line('ok', text);
/** @param {string} text */
export const warn = (text) => line('warn', text);
/** @param {string} text */
export const bad = (text) => line('bad', text);
/** @param {string} text */
export const info = (text) => line('info', text);

/**
 * شمارندهٔ نتیجه. هر اسکریپت یکی می‌سازد و در پایان `finish` صدا می‌زند.
 */
export function createReport() {
  return { errors: 0, warnings: 0, checks: 0 };
}

/**
 * خطای سخت ثبت می‌کند (تست شکست خورد و اجرا باید با کد ۱ تمام شود).
 * @param {{errors:number, warnings:number, checks:number}} report
 * @param {string} text
 */
export function fail(report, text) {
  report.errors += 1;
  report.checks += 1;
  bad(text);
  return false;
}

/**
 * هشدار ثبت می‌کند (اجرا ادامه می‌یابد).
 * @param {{errors:number, warnings:number, checks:number}} report
 * @param {string} text
 */
export function caution(report, text) {
  report.warnings += 1;
  report.checks += 1;
  warn(text);
  return true;
}

/**
 * تست موفق.
 * @param {{errors:number, warnings:number, checks:number}} report
 * @param {string} text
 */
export function pass(report, text) {
  report.checks += 1;
  ok(text);
  return true;
}

/**
 * خلاصهٔ پایانی + کد خروج پیشنهادی.
 * @param {{errors:number, warnings:number, checks:number}} report
 * @param {string} title
 * @returns {number} 0 اگر خطای سختی نبود، وگرنه 1
 */
export function finish(report, title) {
  const code = report.errors > 0 ? 1 : 0;
  head(`نتیجهٔ ${title}`);
  out().write(
    `بررسی‌شده: ${report.checks} مورد | خطای سخت: ${report.errors} | هشدار: ${report.warnings}\n`,
  );
  if (code === 0) {
    out().write('نتیجه: همه‌چیز درست است. ✅\n');
  } else {
    out().write('نتیجه: خطا وجود دارد. ❌ تا رفع نشود ادامه نده.\n');
  }
  return code;
}

/**
 * آیا این فایل مستقیم با `node file.mjs` اجرا شده؟ (برای import شدن بی‌عارضه)
 * @param {string} importMetaUrl مقدار `import.meta.url` همان فایل
 * @returns {boolean}
 */
export function isMain(importMetaUrl) {
  const entry = process.argv[1];
  if (!entry) return false;
  const self = fileURLToPath(importMetaUrl);
  const norm = (p) => path.resolve(p).replace(/\\/g, '/').toLowerCase();
  return norm(self) === norm(entry);
}

/**
 * فایل وجود دارد؟
 * @param {string} target
 * @returns {boolean}
 */
export function exists(target) {
  try {
    fs.accessSync(target, fs.constants.F_OK);
    return true;
  } catch {
    return false;
  }
}

/**
 * پوشه را می‌سازد اگر نبود.
 * @param {string} dir
 */
export function ensureDir(dir) {
  fs.mkdirSync(dir, { recursive: true });
}

/**
 * JSON را امن می‌خواند؛ هیچ‌وقت throw نمی‌کند.
 * @param {string} file
 * @returns {{ok: true, value: any} | {ok: false, error: string, missing: boolean}}
 */
export function readJsonSafe(file) {
  let raw;
  try {
    raw = fs.readFileSync(file, 'utf8');
  } catch (error) {
    const missing = /** @type {NodeJS.ErrnoException} */ (error).code === 'ENOENT';
    return {
      ok: false,
      missing,
      error: missing ? 'فایل وجود ندارد' : `خواندن فایل ممکن نشد: ${error.message}`,
    };
  }
  if (raw.charCodeAt(0) === 0xfeff) raw = raw.slice(1);
  try {
    return { ok: true, value: JSON.parse(raw) };
  } catch (error) {
    return { ok: false, missing: false, error: `JSON معتبر نیست: ${error.message}` };
  }
}

/**
 * حجم خوانا برای انسان.
 * @param {number} bytes
 * @returns {string}
 */
export function humanBytes(bytes) {
  if (!Number.isFinite(bytes) || bytes < 0) return '؟';
  if (bytes < 1024) return `${bytes} بایت`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} کیلوبایت`;
  if (bytes < 1024 * 1024 * 1024) return `${(bytes / 1024 / 1024).toFixed(1)} مگابایت`;
  return `${(bytes / 1024 / 1024 / 1024).toFixed(2)} گیگابایت`;
}

/**
 * همهٔ فایل‌های زیر یک پوشه، بازگشتی.
 * @param {string} root
 * @returns {string[]} مسیرهای مطلق
 */
export function walkFiles(root) {
  /** @type {string[]} */
  const out = [];
  if (!exists(root)) return out;
  /** @param {string} dir */
  const walk = (dir) => {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) walk(full);
      else if (entry.isFile()) out.push(full);
    }
  };
  walk(root);
  return out;
}

/**
 * آیا `child` واقعاً داخل `parent` است؟ (محافظ پاک‌نکردن بیرون از پوشهٔ پشتیبان)
 * @param {string} child
 * @param {string} parent
 * @returns {boolean}
 */
export function isInside(child, parent) {
  const rel = path.relative(path.resolve(parent), path.resolve(child));
  return rel !== '' && !rel.startsWith('..') && !path.isAbsolute(rel);
}

/**
 * گرفتن آرگومان‌های ساده `--key=value` و `--flag`.
 * @param {string[]} argv
 * @returns {{flags: Record<string, string|boolean>, rest: string[]}}
 */
export function parseArgs(argv) {
  /** @type {Record<string, string|boolean>} */
  const flags = {};
  /** @type {string[]} */
  const rest = [];
  for (const token of argv.slice(2)) {
    if (token.startsWith('--')) {
      const eq = token.indexOf('=');
      if (eq === -1) flags[token.slice(2)] = true;
      else flags[token.slice(2, eq)] = token.slice(eq + 1);
    } else {
      rest.push(token);
    }
  }
  return { flags, rest };
}

/**
 * ساخت timestamp برای نام پوشه/فایل: `YYYY-MM-DD-HHmm` به وقت محلی ماشین.
 * @param {Date} [date]
 * @returns {string}
 */
export function stamp(date = new Date()) {
  const pad = (n) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}-${pad(date.getHours())}${pad(date.getMinutes())}`;
}

/**
 * عدد را با جداکنندهٔ هزارگان نشان می‌دهد.
 * @param {number} n
 * @returns {string}
 */
export function num(n) {
  return Number(n).toLocaleString('en-US');
}

/**
 * اجرای تابع اصلی با گرفتن همهٔ خطاها؛ پیام فارسی و کد خروج ۱.
 * @param {() => Promise<number>|number} run
 * @returns {() => void}
 */
export function catchAll(run) {
  return () => {
    Promise.resolve()
      .then(run)
      .then((code) => {
        process.exitCode = typeof code === 'number' ? code : 0;
      })
      .catch((error) => {
        process.stdout.write('\n');
        bad('اجرا با خطای پیش‌بینی‌نشده متوقف شد.');
        if (error && error.message) process.stdout.write(`  جزئیات: ${error.message}\n`);
        if (error && error.stack) {
          process.stdout.write('  --- برای پیگیری ---\n');
          process.stdout.write(`${error.stack}\n`);
        }
        process.stdout.write('  اگر تکرار شد، خروجی کامل این پنجره را برای پشتیبانی بفرست.\n');
        process.exitCode = 1;
      });
  };
}
