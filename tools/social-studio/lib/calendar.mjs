/**
 * @file calendar.mjs — تنها نویسندهٔ content/calendar.json.
 *
 * سه قاعده‌ای که این فایل رعایت می‌کند (ARCHITECTURE I4 و بند ۷.۲):
 *   ۱) نوشتن اتمیک: فایل موقت در همان پوشه → fsync → rename. فایل نصفه نمی‌ماند.
 *   ۲) قفل فایل با pid و TTL؛ فرایند دوم صبر می‌کند و قفل کهنه شکسته می‌شود.
 *   ۳) فیلد ناشناخته از بین نمی‌رود: کلیدهای قبل و بعد مقایسه می‌شوند.
 *
 * روی ویندوز اگر فایل تقویم در ویرایشگر باز باشد، rename ممکن است EPERM
 * بدهد. سه تلاش با ۱۰۰ms انجام می‌شود و بعد پیام فارسی روشن.
 *
 * `queue.mjs` فقط یک re-export از همین فایل است تا کد قدیمی نشکند.
 */

import { mkdir, open, readFile, rename, stat, unlink, appendFile } from 'node:fs/promises';
import path from 'node:path';
import { randomBytes } from 'node:crypto';
import { setTimeout as sleep } from 'node:timers/promises';

/** تعداد تلاش rename و فاصلهٔ بین تلاش‌ها (بند ۷.۲). */
const RENAME_ATTEMPTS = 3;
const RENAME_RETRY_MS = 100;

/** خطاهایی که تلاش دوبارهٔ rename را توجیه می‌کنند. */
const RENAME_RETRY_CODES = new Set(['EPERM', 'EACCES', 'EBUSY']);

/**
 * اطمینان از وجود پوشه.
 * @param {string} dir
 * @returns {Promise<void>}
 */
export async function ensureDir(dir) {
  await mkdir(dir, { recursive: true });
}

/**
 * خواندن JSON با مقدار پیش‌فرض اگر فایل نبود.
 * @param {string} file
 * @param {unknown} fallback
 * @returns {Promise<any>}
 */
export async function readJsonIfExists(file, fallback = null) {
  try {
    const raw = await readFile(file, 'utf8');
    return JSON.parse(raw);
  } catch (error) {
    if (error?.code === 'ENOENT') return fallback;
    throw error;
  }
}

/**
 * rename با تلاش دوباره روی ویندوز (EPERM/EACCES/EBUSY).
 * @param {string} from
 * @param {string} to
 * @returns {Promise<void>}
 */
export async function renameWithRetry(from, to) {
  let lastError;
  for (let attempt = 1; attempt <= RENAME_ATTEMPTS; attempt += 1) {
    try {
      await rename(from, to);
      return;
    } catch (error) {
      lastError = error;
      if (!RENAME_RETRY_CODES.has(error?.code) || attempt === RENAME_ATTEMPTS) break;
      await sleep(RENAME_RETRY_MS);
    }
  }
  throw new Error(
    `فایل تقویم توسط برنامهٔ دیگری باز است و جای‌گذاری انجام نشد (${lastError?.code ?? 'خطا'}). فایل موقت حفظ شد: ${from}`,
  );
}

/**
 * نوشتن JSON به شکل اتمیک (موقت + fsync + rename).
 * @param {string} file
 * @param {unknown} data
 * @returns {Promise<void>}
 */
export async function writeJsonAtomic(file, data) {
  const dir = path.dirname(file);
  await ensureDir(dir);
  const tmp = path.join(dir, `.${path.basename(file)}.${process.pid}.${randomBytes(4).toString('hex')}.tmp`);
  const body = `${JSON.stringify(data, null, 2)}\n`;
  let handle;
  try {
    handle = await open(tmp, 'w');
    await handle.writeFile(body, 'utf8');
    await handle.sync();
  } finally {
    if (handle) await handle.close();
  }
  try {
    await renameWithRetry(tmp, file);
  } catch (error) {
    // فایل موقت را دور نمی‌ریزیم؛ شاهدِ نوشتن ناتمام است.
    throw error;
  }
}

/**
 * گرفتن قفل فایل و اجرای یک تابع، بعد آزاد کردن قفل.
 * قفل کهنه (پیش‌فرض ۳۰ ثانیه) خودکار آزاد می‌شود تا پروسهٔ مرده قفل را نگه ندارد.
 *
 * @template T
 * @param {string} file فایل اصلی؛ نام قفل از آن ساخته می‌شود
 * @param {() => Promise<T>} fn
 * @param {{timeoutMs?: number, staleMs?: number, pollMs?: number, lockDir?: string}} [options]
 * @returns {Promise<T>}
 */
export async function withLock(file, fn, options = {}) {
  const timeoutMs = Number(options.timeoutMs ?? 15000);
  const staleMs = Number(options.staleMs ?? 30000);
  const pollMs = Number(options.pollMs ?? 100);
  const lockDir = options.lockDir ? path.resolve(options.lockDir) : path.dirname(file);
  const lockName = options.lockDir ? 'calendar.lock' : `${path.basename(file)}.lock`;
  const lockFile = path.join(lockDir, lockName);
  await ensureDir(lockDir);

  const started = Date.now();
  let handle;
  for (;;) {
    try {
      handle = await open(lockFile, 'wx');
      await handle.writeFile(
        JSON.stringify({
          pid: process.pid,
          at: new Date().toISOString(),
          host: process.env.COMPUTERNAME ?? '',
          ttlMs: staleMs,
        }),
        'utf8',
      );
      break;
    } catch (error) {
      if (error?.code !== 'EEXIST') throw error;
      try {
        const info = await stat(lockFile);
        if (Date.now() - info.mtimeMs > staleMs) {
          await unlink(lockFile);
          continue;
        }
      } catch {
        continue;
      }
      if (Date.now() - started > timeoutMs) {
        throw new Error(`قفل فایل آزاد نشد: ${lockFile}. یک فرایند دیگر در حال نوشتن است.`);
      }
      await sleep(pollMs);
    }
  }

  try {
    return await fn();
  } finally {
    if (handle) await handle.close().catch(() => {});
    await unlink(lockFile).catch(() => {});
  }
}

/**
 * همهٔ مسیرهای کلید یک ساختار را جمع می‌کند (برای تشخیص گم شدن فیلد).
 * @param {unknown} value
 * @param {string} prefix
 * @param {Set<string>} out
 * @returns {Set<string>}
 */
function keyPaths(value, prefix = '', out = new Set()) {
  if (Array.isArray(value)) {
    out.add(prefix || '$');
    value.forEach((item, index) => keyPaths(item, `${prefix}[${index}]`, out));
    return out;
  }
  if (value && typeof value === 'object') {
    out.add(prefix || '$');
    for (const key of Object.keys(value)) {
      keyPaths(value[key], prefix ? `${prefix}.${key}` : key, out);
    }
  }
  return out;
}

/**
 * اگر بعد از تغییر، کلیدی که قبلاً بود نمانده باشد، خطا می‌دهد.
 * این نگهبان جلوی «پاک شدن فیلد ناشناخته» را می‌گیرد.
 * @param {unknown} before
 * @param {unknown} after
 */
export function assertNoFieldLoss(before, after) {
  const oldPaths = keyPaths(before);
  const newPaths = keyPaths(after);
  const missing = [];
  for (const key of oldPaths) {
    if (!newPaths.has(key)) missing.push(key);
  }
  if (missing.length > 0) {
    throw new Error(`نوشتن متوقف شد: این فیلدها گم می‌شدند → ${missing.slice(0, 10).join(', ')}`);
  }
}

/**
 * خواندن تقویم و بررسی حداقل ساختار.
 * @param {string} file
 * @returns {Promise<Record<string, any>>}
 */
export async function readCalendar(file) {
  const raw = await readFile(file, 'utf8');
  const data = JSON.parse(raw);
  if (!data || typeof data !== 'object' || !Array.isArray(data.posts)) {
    throw new Error('calendar.json باید یک شیء با آرایهٔ posts باشد.');
  }
  return data;
}

/**
 * نوشتن کل تقویم؛ همیشه اتمیک و پشت قفل.
 * @param {string} file
 * @param {Record<string, any>} data
 * @param {{lockDir?: string}} [options]
 * @returns {Promise<void>}
 */
export async function writeCalendar(file, data, options = {}) {
  if (!data || !Array.isArray(data.posts)) throw new Error('نوشتن تقویم بدون آرایهٔ posts ممکن نیست.');
  await withLock(file, () => writeJsonAtomic(file, data), options);
}

/**
 * تغییر امن تقویم: قفل، خواندن، تغییر، بررسی گم نشدن فیلد، نوشتن اتمیک.
 * @template T
 * @param {string} file
 * @param {(data: Record<string, any>) => T | Promise<T>} mutate
 * @param {{lockDir?: string}} [options]
 * @returns {Promise<T>}
 */
export async function updateCalendar(file, mutate, options = {}) {
  return withLock(
    file,
    async () => {
      const before = await readCalendar(file);
      const after = structuredClone(before);
      const result = await mutate(after);
      assertNoFieldLoss(before, after);
      await writeJsonAtomic(file, after);
      return result;
    },
    options,
  );
}

/**
 * پیدا کردن پست با شناسه.
 * @param {Record<string, any>} calendar
 * @param {string} id
 * @returns {{post: Record<string, any> | undefined, index: number}}
 */
export function findPost(calendar, id) {
  const posts = Array.isArray(calendar?.posts) ? calendar.posts : [];
  const index = posts.findIndex((item) => item?.id === id);
  return { post: index >= 0 ? posts[index] : undefined, index };
}

/**
 * جایگزینی یک پست با نسخهٔ تازه، بدون دست زدن به بقیهٔ تقویم.
 * @param {Record<string, any>} calendar
 * @param {Record<string, any>} post
 * @returns {boolean}
 */
export function upsertPost(calendar, post) {
  const { index } = findPost(calendar, post?.id);
  if (index < 0) return false;
  calendar.posts[index] = post;
  return true;
}

/**
 * افزودن یک خط JSONL (برای audit و ایندکس انتشار).
 * @param {string} file
 * @param {Record<string, any>} line
 * @returns {Promise<void>}
 */
export async function appendJsonl(file, line) {
  await ensureDir(path.dirname(file));
  await appendFile(file, `${JSON.stringify(line)}\n`, 'utf8');
}

/**
 * خواندن همهٔ خطوط JSONL؛ خط خراب نادیده گرفته نمی‌شود، خطا می‌دهد.
 * @param {string} file
 * @returns {Promise<Array<Record<string, any>>>}
 */
export async function readJsonl(file) {
  try {
    const raw = await readFile(file, 'utf8');
    return raw
      .split(/\r?\n/)
      .filter((line) => line.trim().length > 0)
      .map((line) => JSON.parse(line));
  } catch (error) {
    if (error?.code === 'ENOENT') return [];
    throw error;
  }
}
