#!/usr/bin/env node
/**
 * @file console.mjs — کنسول مجوز مورواریز (اپراتور).
 *
 * یک برنامهٔ تکی Node با ماژول‌های داخلی؛ بدون build و بدون وابستگی npm.
 * روی 127.0.0.1:7788 یک رابط فارسی (RTL) سرو می‌کند و با API مورواریز
 * صحبت می‌کند. کلید خصوصی امضا فقط بیرون از مخزن نگه داشته می‌شود:
 *
 *   %APPDATA%\Morvariz\license-console\private.pem
 *
 * حالت‌های اجرا:
 *   node console.mjs                     رابط وب را بالا می‌آورد
 *   node console.mjs --port=7789         پورت دیگر
 *   node console.mjs --open              بعد از listen مرورگر را باز می‌کند
 *   node console.mjs --verify <file.lic> یک فایل .lic را بررسی می‌کند
 *   node console.mjs --print-key         کلید عمومی و خط پیکربندی
 *   node console.mjs --selftest          آزمون رفت‌وبرگشت امضا (بدون نوشتن فایل)
 *
 * قواعد ثابت (docs/licensing/BRIEF.md + هم‌سازی با بک‌اند):
 *   - پاکت: {"v":1,"alg":"ECDSA-P256","payload":"<b64 canonical json>","signature":"<b64>"}
 *   - امضا: ECDSA روی P-256 (prime256v1)، هش SHA-256، قالب خام r||s (IEEE P1363، ۶۴ بایت)
 *   - JSON کانونیک: کلیدها صعودی، بدون فاصله، null حفظ می‌شود، ترتیب آرایه حفظ می‌شود
 *   - امضا روی بایت‌های decode‌شدهٔ payload است، نه روی متن base64
 *   - توکن اپراتور فقط از محیط خوانده می‌شود و هیچ‌جا چاپ یا ذخیره نمی‌شود
 */

import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { createServer } from 'node:http';
import { spawn } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const REPO_ROOT = path.resolve(HERE, '..', '..');

const DEFAULT_PORT = 7788;
const DEFAULT_API_BASE = 'http://127.0.0.1:5199/api/v1';
const MAX_BODY_BYTES = 256 * 1024;
const PROBE_TIMEOUT_MS = 4000;
const ACTION_TIMEOUT_MS = 10000;
const CONFIRM_REVOKE = 'لغو';
const CONFIRM_ROTATE = 'چرخش';
/** الگوریتم امضا — دقیقاً همان رشته‌ای که برنامه می‌پذیرد. */
const SIGN_ALG = 'ECDSA-P256';
const CURVE = 'prime256v1';
const SIGNATURE_BYTES = 64;

const API_BASE = String(process.env.MORVARIZ_API_URL ?? DEFAULT_API_BASE).replace(/\/+$/, '');
const OPERATOR_TOKEN = String(process.env.MORVARIZ_OPERATOR_TOKEN ?? '').trim();

/**
 * مسیرهای قرارداد API. مسیر عملیات اپراتور در بک‌اند فعلی
 * `src/DentalLab.Api/Endpoints/LicenseEndpoints.cs` این است:
 *   GET  /license/status
 *   GET  /platform/licenses?orgId=&cap=
 *   POST /platform/licenses
 *   POST /platform/licenses/{id}/renew
 *   POST /platform/licenses/{id}/revoke
 *   GET  /platform/licenses/{id}/file   (فایل امضاشدهٔ سمت سرور)
 *
 * برای «چه کسی داخل است» هنوز endpoint ای وجود ندارد؛ تا ساخته‌شدنش صفحه
 * صادقانه حالت انتظار نشان می‌دهد.
 */
const EP = {
  status: ['/license/status'],
  list: ['/platform/licenses?cap=500', '/platform/licenses/?cap=500'],
  create: ['/platform/licenses', '/platform/licenses/'],
  renew: (id) => [`/platform/licenses/${encodeURIComponent(id)}/renew`],
  revoke: (id) => [`/platform/licenses/${encodeURIComponent(id)}/revoke`],
  sessions: ['/license/sessions/active?minutes=15', '/sessions/active?minutes=15'],
};

/** کدهای طرح در Domain/licensing/LicensePlans.cs — هیچ کد دیگری پذیرفته نمی‌شود. */
const PLAN_CODES = new Set(['Demo24h', 'Demo7d', 'Trial30d', 'Lab1y', 'Enterprise']);

const PLAN_PRESETS = [
  {
    code: 'Demo24h',
    label: 'دمو ۲۴ ساعت',
    hours: 24,
    seats: 3,
    note: 'یک سازمان؛ بعد از پایان فقط خواندن و خروجی‌گرفتن.',
  },
  { code: 'Demo7d', label: 'دمو ۷ روز', hours: 168, seats: 3, note: '' },
  { code: 'Trial30d', label: 'آزمایشی ۳۰ روز', hours: 720, seats: 10, note: '' },
  { code: 'Lab1y', label: 'یک‌ساله', hours: 8760, seats: 25, note: '' },
  {
    code: 'Enterprise',
    label: 'سازمانی',
    hours: 8760,
    seats: 0,
    note: 'بدون محدودیت تعداد اعضا؛ مدت یک سال.',
  },
  {
    code: 'Custom',
    label: 'سفارشی',
    hours: 0,
    seats: 0,
    custom: true,
    baseCode: 'Lab1y',
    note: 'تاریخ پایان را خودت انتخاب می‌کنی؛ طرح پایه هم باید یکی از طرح‌های معتبر باشد.',
  },
];

/** وضعیت جاری کلیدها؛ در startup پر می‌شود. */
const state = { keys: null, startedAt: Date.now(), probe: { at: 0, value: null } };

// ---------------------------------------------------------------------------
// ۰) ابزار پایه
// ---------------------------------------------------------------------------

class StartupError extends Error {}

/** @param {string} text */
function say(text) {
  process.stdout.write(`${text}\n`);
}
/** @param {string} text */
function okLine(text) {
  process.stdout.write(`[OK]  ${text}\n`);
}
/** @param {string} text */
function warnLine(text) {
  process.stdout.write(`[!]   ${text}\n`);
}
/** @param {string} text */
function badLine(text) {
  process.stdout.write(`[X]   ${text}\n`);
}
/** @param {string} text */
function infoLine(text) {
  process.stdout.write(`[i]   ${text}\n`);
}
/** @param {string} text */
function headLine(text) {
  process.stdout.write(`\n=== ${text} ===\n`);
}

const FA_NUM = new Intl.NumberFormat('fa-IR');
const FA_DATE = new Intl.DateTimeFormat('fa-IR', {
  timeZone: 'Asia/Tehran',
  dateStyle: 'medium',
  timeStyle: 'short',
});
const FA_DATE_ONLY = new Intl.DateTimeFormat('fa-IR', {
  timeZone: 'Asia/Tehran',
  dateStyle: 'medium',
});

/** @param {number} value */
function faNum(value) {
  return FA_NUM.format(value);
}

/**
 * @param {string|null} iso
 * @returns {string}
 */
function faDate(iso) {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  try {
    return FA_DATE.format(date);
  } catch {
    return date.toISOString();
  }
}

/**
 * @param {string|null} iso
 * @returns {string}
 */
function faDateOnly(iso) {
  if (!iso) return '—';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '—';
  try {
    return FA_DATE_ONLY.format(date);
  } catch {
    return date.toISOString();
  }
}

/**
 * «چقدر مانده» به فارسی، با دقت روز/ساعت/دقیقه.
 * @param {number} ms ساعت منفی یعنی گذشته.
 * @returns {string}
 */
function remainingText(ms) {
  if (!Number.isFinite(ms)) return '—';
  if (ms <= 0) return 'منقضی شده';
  let seconds = Math.floor(ms / 1000);
  const days = Math.floor(seconds / 86400);
  seconds -= days * 86400;
  const hours = Math.floor(seconds / 3600);
  seconds -= hours * 3600;
  const minutes = Math.floor(seconds / 60);
  seconds -= minutes * 60;
  /** @type {string[]} */
  const parts = [];
  if (days > 0) parts.push(`${faNum(days)} روز`);
  if (hours > 0) parts.push(`${faNum(hours)} ساعت`);
  if (days === 0) parts.push(`${faNum(minutes)} دقیقه`);
  if (days === 0 && hours === 0) parts.push(`${faNum(seconds)} ثانیه`);
  return parts.join(' و ');
}

/**
 * @param {string|null} iso
 * @returns {string}
 */
function remainingFromIso(iso) {
  if (!iso) return '—';
  const time = new Date(iso).getTime();
  if (Number.isNaN(time)) return '—';
  return remainingText(time - Date.now());
}

/** @param {unknown} value @returns {string} */
function escapeHtml(value) {
  return String(value ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

/** @param {unknown} value @returns {string} */
function asString(value) {
  return typeof value === 'string' ? value.trim() : '';
}

/**
 * @param {Record<string, unknown>} obj
 * @param {string[]} names
 * @returns {unknown}
 */
function pick(obj, names) {
  if (!obj || typeof obj !== 'object') return undefined;
  for (const name of names) {
    if (Object.prototype.hasOwnProperty.call(obj, name) && obj[name] !== undefined) return obj[name];
  }
  const lowered = new Map(Object.keys(obj).map((key) => [key.toLowerCase(), key]));
  for (const name of names) {
    const key = lowered.get(name.toLowerCase());
    if (key !== undefined && obj[key] !== undefined) return obj[key];
  }
  return undefined;
}

/**
 * @param {unknown} value
 * @param {string[]} extra
 * @returns {string}
 */
function firstMessage(value, extra = []) {
  if (!value || typeof value !== 'object') return '';
  /** @type {Record<string, unknown>} */
  const record = /** @type {any} */ (value);
  const direct = pick(record, ['error', 'message', 'detail', 'title', 'errorMessage', ...extra]);
  if (typeof direct === 'string' && direct.trim() !== '') return direct.trim();
  const errors = pick(record, ['errors']);
  if (errors && typeof errors === 'object') {
    /** @type {string[]} */
    const flat = [];
    for (const item of Object.values(/** @type {any} */ (errors))) {
      if (Array.isArray(item)) flat.push(...item.map(String));
      else if (typeof item === 'string') flat.push(item);
    }
    if (flat.length > 0) return flat.slice(0, 4).join(' / ');
  }
  return '';
}

/** @param {unknown} value @param {number} fallback */
function toNumber(value, fallback) {
  if (typeof value === 'number' && Number.isFinite(value)) return value;
  if (typeof value === 'string' && value.trim() !== '') {
    const parsed = Number(value);
    if (Number.isFinite(parsed)) return parsed;
  }
  return fallback;
}

/** @param {string} value @returns {string|null} */
function isoOrNull(value) {
  if (typeof value !== 'string' || value.trim() === '') return null;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return null;
  return date.toISOString();
}

const UUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/**
 * @param {string} value
 * @returns {boolean}
 */
function looksLikeUuid(value) {
  return UUID_PATTERN.test(value);
}

/**
 * @param {string} text
 * @returns {boolean}
 */
function isBase64(text) {
  return typeof text === 'string' && text.length > 0 && /^[A-Za-z0-9+/]+={0,2}$/.test(text) && text.length % 4 === 0;
}

// ---------------------------------------------------------------------------
// ۱) محل کلید — بیرون از مخزن، قابل نوشتن
// ---------------------------------------------------------------------------

/**
 * @param {string} target
 * @returns {boolean}
 */
function isInsideRepo(target) {
  const rel = path.relative(REPO_ROOT, target);
  return rel === '' || (!rel.startsWith('..') && !path.isAbsolute(rel));
}

/**
 * @returns {string} مسیر پوشهٔ کلید
 */
function keyDirectory() {
  const appData = asString(process.env.APPDATA);
  if (!appData) {
    throw new StartupError(
      'متغیر محیطی APPDATA پیدا نشد. کنسول کلید خصوصی را فقط بیرون از مخزن نگه می‌دارد و بدون آن شروع نمی‌کند.',
    );
  }
  const dir = path.join(appData, 'Morvariz', 'license-console');
  if (isInsideRepo(dir)) {
    throw new StartupError(
      `مسیر کلید داخل مخزن است (${dir}). این خلاف قاعدهٔ «کلید خصوصی هرگز داخل مخزن نباشد» است؛ کنسول شروع نمی‌کند.`,
    );
  }
  return dir;
}

/**
 * پوشه را می‌سازد و با نوشتن یک فایل آزمون مطمئن می‌شود قابل نوشتن است.
 * @param {string} dir
 */
function assertWritable(dir) {
  try {
    fs.mkdirSync(dir, { recursive: true });
  } catch (error) {
    throw new StartupError(`ساختن پوشهٔ کلید ممکن نشد: ${dir}\n${error.message}`);
  }
  const probe = path.join(dir, `.write-probe-${process.pid}-${Date.now()}`);
  try {
    fs.writeFileSync(probe, 'ok', 'utf8');
    const back = fs.readFileSync(probe, 'utf8');
    if (back !== 'ok') throw new Error('محتوای آزمون برنگشت');
    fs.unlinkSync(probe);
  } catch (error) {
    try {
      fs.unlinkSync(probe);
    } catch {
      /* پاک‌سازی اختیاری */
    }
    throw new StartupError(
      `پوشهٔ کلید قابل نوشتن نیست: ${dir}\n${error.message}\n` +
        'کنسول بدون محل امن برای کلید خصوصی شروع نمی‌کند. دسترسی پوشه را درست کن یا APPDATA را اصلاح کن.',
    );
  }
  try {
    fs.accessSync(dir, fs.constants.W_OK);
  } catch (error) {
    throw new StartupError(`پوشهٔ کلید قابل نوشتن نیست: ${dir}\n${error.message}`);
  }
}

/**
 * SPKI DER کلید عمومی (همان چیزی که برنامه در Licensing:PublicKey می‌خواند).
 * @param {crypto.KeyObject} publicKey
 * @returns {Buffer}
 */
function spkiDer(publicKey) {
  return Buffer.from(/** @type {Buffer} */ (publicKey.export({ format: 'der', type: 'spki' })));
}

/**
 * کلید باید ECDSA روی P-256 باشد؛ وگرنه امضای ۶۴ بایتی P1363 ساخته نمی‌شود.
 * @param {crypto.KeyObject} keyObject
 * @param {string} label
 */
function assertP256(keyObject, label) {
  const type = keyObject.asymmetricKeyType;
  if (type !== 'ec') {
    throw new Error(`${label} از نوع «${type ?? 'نامشخص'}» است، نه ECDSA. این نسخه فقط P-256 را می‌پذیرد.`);
  }
  const curve = keyObject.asymmetricKeyDetails?.namedCurve;
  if (curve && !['prime256v1', 'secp256r1'].includes(curve)) {
    throw new Error(`${label} روی منحنی «${curve}» است، نه P-256 (prime256v1).`);
  }
}

/**
 * @returns {{privateKey: crypto.KeyObject, publicKey: crypto.KeyObject, pem: string}}
 */
function generateP256KeyPair() {
  const { privateKey, publicKey } = crypto.generateKeyPairSync('ec', { namedCurve: CURVE });
  return {
    privateKey,
    publicKey,
    pem: privateKey.export({ format: 'pem', type: 'pkcs8' }),
  };
}

/**
 * ورودی کاربر می‌تواند base64 از SPKI DER، PEM، یا مسیر فایل باشد.
 * @param {string} input
 * @returns {{publicKey: crypto.KeyObject, source: string}}
 */
function parsePublicKeyInput(input) {
  const text = asString(input);
  if (!text) throw new Error('کلید عمومی خالی است.');
  if (text.includes('-----BEGIN')) {
    const publicKey = crypto.createPublicKey(text);
    assertP256(publicKey, 'کلید عمومی');
    return { publicKey, source: 'PEM' };
  }
  const maybeFile = /[\\/]/.test(text) || /\.(pem|txt|base64)$/i.test(text);
  if (maybeFile && fs.existsSync(text)) {
    const fileText = fs.readFileSync(text, 'utf8').trim();
    if (fileText.includes('-----BEGIN')) {
      const publicKey = crypto.createPublicKey(fileText);
      assertP256(publicKey, 'کلید عمومی');
      return { publicKey, source: path.basename(text) };
    }
    const inner = parsePublicKeyInput(fileText);
    return { ...inner, source: path.basename(text) };
  }
  const compact = text.replace(/\s+/g, '');
  if (!isBase64(compact)) throw new Error('کلید عمومی نه PEM معتبر است و نه base64 از SPKI DER.');
  const decoded = Buffer.from(compact, 'base64');
  try {
    const publicKey = crypto.createPublicKey({ key: decoded, format: 'der', type: 'spki' });
    assertP256(publicKey, 'کلید عمومی');
    return { publicKey, source: 'base64 SPKI' };
  } catch (error) {
    throw new Error(
      `کلید عمومی SPKI DER معتبر P-256 نیست (${decoded.length} بایت). ${error.message}`,
    );
  }
}

/**
 * بارگذاری یا ساخت کلید. اگر فایل کلید خراب باشد، هرگز بازنویسی نمی‌شود.
 * @param {{create?: boolean, rotate?: boolean}} [options]
 */
function openKeyStore(options = {}) {
  const create = options.create !== false;
  const rotate = options.rotate === true;
  const dir = keyDirectory();
  const privatePath = path.join(dir, 'private.pem');
  const publicPath = path.join(dir, 'public-key.base64');
  if (rotate && !create) {
    throw new StartupError('چرخش کلید بدون اجازهٔ ساخت کلید جدید ممکن نیست.');
  }
  // مسیر فقط‌خواندنی (مثلاً --verify) نباید پوشه بسازد یا به نوشتن اصرار کند.
  if (!create && !rotate && !fs.existsSync(privatePath)) return null;
  if (create || rotate) assertWritable(dir);

  if (rotate) {
    if (!fs.existsSync(privatePath)) {
      throw new StartupError('کلید خصوصی‌ای برای چرخش وجود ندارد. اول یک‌بار کنسول را اجرا کن تا ساخته شود.');
    }
    const stamp = new Date().toISOString().replace(/[-:]/g, '').replace(/\..+$/, '');
    const backup = path.join(dir, `private.pem.bak-${stamp}`);
    try {
      fs.copyFileSync(privatePath, backup, fs.constants.COPYFILE_EXCL);
    } catch (error) {
      throw new StartupError(`پشتیبان‌گیری از کلید قدیمی ممکن نشد؛ چرخش انجام نشد.\n${error.message}`);
    }
    // کلید جدید اول در فایل موقت نوشته و بعد جایگزین می‌شود؛ اگر هر مرحله شکست
    // بخورد کلید فعلی دست‌نخورده می‌ماند.
    const fresh = generateP256KeyPair();
    const tempPath = path.join(dir, `.private.pem.new-${process.pid}`);
    try {
      fs.writeFileSync(tempPath, fresh.pem, { encoding: 'utf8', mode: 0o600 });
      fs.renameSync(tempPath, privatePath);
    } catch (error) {
      try {
        fs.unlinkSync(tempPath);
      } catch {
        /* پاک‌سازی اختیاری */
      }
      throw new StartupError(`نوشتن کلید جدید ممکن نشد؛ کلید قبلی دست‌نخورده ماند.\n${error.message}`);
    }
    try {
      fs.writeFileSync(publicPath, `${spkiDer(fresh.publicKey).toString('base64')}\n`, 'utf8');
    } catch {
      /* فایل کمکی کلید عمومی؛ خود کلید در private.pem امن است */
    }
    okLine(`پشتیبان کلید قدیمی: ${backup}`);
  }

  if (!fs.existsSync(privatePath)) {
    if (!create) return null;
    const fresh = generateP256KeyPair();
    fs.writeFileSync(privatePath, fresh.pem, { encoding: 'utf8', mode: 0o600 });
    fs.writeFileSync(publicPath, `${spkiDer(fresh.publicKey).toString('base64')}\n`, 'utf8');
  }

  /** @returns {crypto.KeyObject} */
  const loadPrivate = () => crypto.createPrivateKey(fs.readFileSync(privatePath, 'utf8'));

  let privateKey;
  try {
    privateKey = loadPrivate();
  } catch (error) {
    throw new StartupError(
      `کلید خصوصی خوانده نشد: ${privatePath}\n${error.message}\n` +
        'فایل را دستکاری نکن. اگر مطمئنی خراب است، خودت جابه‌جا کن و کنسول را دوباره اجرا کن؛ کنسول کلید را بی‌اجازه بازنویسی نمی‌کند.',
    );
  }

  // کلیدهای قدیمی Ed25519 با الگوریتم جدید کار نمی‌کنند. کنسول هرگز بی‌پشتیبان
  // جایگزین نمی‌کند؛ کلید قبلی آرشیو می‌شود و هشدار صریح چاپ می‌شود.
  const curve = privateKey.asymmetricKeyDetails?.namedCurve;
  const isP256 =
    privateKey.asymmetricKeyType === 'ec' &&
    (!curve || curve === 'prime256v1' || curve === 'secp256r1');
  if (!isP256) {
    if (!create) {
      throw new StartupError(
        `کلید موجود (${privateKey.asymmetricKeyType ?? 'نامشخص'}) با الگوریتم ${SIGN_ALG} نمی‌خواند.\n` +
          'برای بررسی فایل با کلید P-256 از --public-key=<base64 SPKI|PEM> استفاده کن، یا کنسول را یک‌بار اجرا کن تا کلید تازه ساخته شود.',
      );
    }
    const stamp = new Date().toISOString().replace(/[-:]/g, '').replace(/\..+$/, '');
    const archive = path.join(dir, `private.pem.${privateKey.asymmetricKeyType ?? 'unknown'}-bak-${stamp}`);
    fs.renameSync(privatePath, archive);
    warnLine(
      `کلید قبلی (${privateKey.asymmetricKeyType ?? 'نامشخص'}) با الگوریتم ${SIGN_ALG} نمی‌خواند؛ به «${path.basename(
        archive,
      )}» منتقل شد.`,
    );
    warnLine('فایل‌های .lic قبلی و مقدار قدیمی Licensing:PublicKey دیگر معتبر نیستند؛ دوباره صادر/پیکربندی کن.');
    const fresh = generateP256KeyPair();
    fs.writeFileSync(privatePath, fresh.pem, { encoding: 'utf8', mode: 0o600 });
    privateKey = loadPrivate();
  }

  const publicKey = crypto.createPublicKey(privateKey);
  assertP256(publicKey, 'کلید عمومی');
  const spki = spkiDer(publicKey);
  // فایل کمکی کلید عمومی همیشه با کلید خصوصی هم‌خوان می‌شود (اگر قابل نوشتن باشد).
  try {
    fs.writeFileSync(publicPath, `${spki.toString('base64')}\n`, 'utf8');
  } catch {
    /* فایل کمکی حیاتی نیست */
  }
  let createdAt = null;
  try {
    createdAt = fs.statSync(privatePath).mtime.toISOString();
  } catch {
    createdAt = null;
  }
  const fingerprint = crypto.createHash('sha256').update(spki).digest('base64').slice(0, 22);
  return {
    dir,
    privatePath,
    publicPath,
    privateKey,
    publicKey,
    spki,
    spkiBase64: spki.toString('base64'),
    createdAt,
    fingerprint,
  };
}

// ---------------------------------------------------------------------------
// ۲) JSON کانونیک و پاکت .lic
// ---------------------------------------------------------------------------

/**
 * JSON کانونیک: کلیدها صعودی، بدون فاصله، null حفظ، آرایه به ترتیب.
 * طبق قرارداد مشترک: یک شیء با کلیدهای مرتب ساخته می‌شود و همان یک‌بار
 * JSON.stringify می‌شود؛ هیچ post-processing روی رشته انجام نمی‌شود.
 * @param {unknown} value
 * @returns {string}
 */
function canonicalJson(value) {
  /** @param {unknown} input @returns {unknown} */
  const sortKeys = (input) => {
    if (Array.isArray(input)) return input.map(sortKeys);
    if (input && typeof input === 'object') {
      /** @type {Record<string, unknown>} */
      const sorted = {};
      for (const key of Object.keys(/** @type {object} */ (input)).sort()) {
        const item = /** @type {any} */ (input)[key];
        if (item === undefined) {
          throw new Error(`کلید «${key}» مقدار undefined دارد؛ در JSON کانونیک مجاز نیست.`);
        }
        sorted[key] = sortKeys(item);
      }
      return sorted;
    }
    if (typeof input === 'number' && !Number.isFinite(input)) {
      throw new Error('عدد نامتناهی در JSON کانونیک مجاز نیست.');
    }
    return input;
  };
  return JSON.stringify(sortKeys(value));
}

/**
 * payload امضاشدنی از یک رکورد مجوز. هیچ فیلد گم‌شده‌ای حدس زده نمی‌شود.
 * تاریخ‌ها همان رشتهٔ ISO ای هستند که API برگردانده (بدون بازقالب‌بندی).
 * @param {{licenseId?:string|null, orgId?:string|null, deviceId?:string|null, planCode?:string|null,
 *   seats?:number|null, features?:string[]|null, issuedAt?:string|null, expiresAt?:string|null,
 *   issuedAtRaw?:string|null, expiresAtRaw?:string|null}} license
 * @returns {{ok:true, payload:any, canonical:string, bytes:Buffer} | {ok:false, missing:string[]}}
 */
function signablePayload(license) {
  /** @type {string[]} */
  const missing = [];
  if (!license.licenseId) missing.push('licenseId');
  if (!license.orgId) missing.push('orgId');
  if (!license.planCode) missing.push('planCode');
  // برای امضا اولویت با رشتهٔ خام API است تا بایت‌به‌بایت همان چیزی باشد
  // که سرور ثبت کرده؛ فقط اگر خام نبود، ISO نرمال‌شدهٔ نمایش استفاده می‌شود.
  const issuedAt = license.issuedAtRaw ?? license.issuedAt;
  const expiresAt = license.expiresAtRaw ?? license.expiresAt;
  const issuedValid = typeof issuedAt === 'string' && !Number.isNaN(new Date(issuedAt).getTime());
  const expiresValid = typeof expiresAt === 'string' && !Number.isNaN(new Date(expiresAt).getTime());
  if (!issuedValid) missing.push('issuedAt');
  if (!expiresValid) missing.push('expiresAt');
  if (issuedValid && expiresValid && new Date(expiresAt).getTime() <= new Date(issuedAt).getTime()) {
    return { ok: false, missing: ['expiresAt (باید بعد از issuedAt باشد)'] };
  }
  if (license.seats === undefined) missing.push('seats');
  if (license.seats !== undefined && license.seats !== null && !Number.isFinite(license.seats)) {
    missing.push('seats');
  }
  if (!Array.isArray(license.features)) missing.push('features');
  if (missing.length > 0) return { ok: false, missing };

  const payload = {
    v: 1,
    licenseId: license.licenseId,
    orgId: license.orgId,
    deviceId: license.deviceId ? license.deviceId : null,
    planCode: license.planCode,
    seats: license.seats === null ? null : license.seats,
    features: /** @type {string[]} */ (license.features).map(String),
    issuedAt,
    expiresAt,
  };
  const canonical = canonicalJson(payload);
  return { ok: true, payload, canonical, bytes: Buffer.from(canonical, 'utf8') };
}

/**
 * @param {Buffer} payloadBytes
 * @param {crypto.KeyObject} privateKey
 * @returns {{v:number, alg:string, payload:string, signature:string}}
 */
function buildEnvelope(payloadBytes, privateKey) {
  const signature = crypto.sign('sha256', payloadBytes, {
    key: privateKey,
    dsaEncoding: 'ieee-p1363',
  });
  if (signature.length !== SIGNATURE_BYTES) {
    throw new Error(
      `طول امضای ساخته‌شده ${signature.length} بایت است، نه ${SIGNATURE_BYTES} بایت P1363.`,
    );
  }
  return {
    v: 1,
    alg: SIGN_ALG,
    payload: payloadBytes.toString('base64'),
    signature: signature.toString('base64'),
  };
}

/**
 * بایت‌های فایل: پاکت دقیقاً با ترتیب v، alg، payload، signature و بدون فاصله.
 * @param {{v:number, alg:string, payload:string, signature:string}} envelope
 * @returns {Buffer}
 */
function serializeEnvelope(envelope) {
  return Buffer.from(
    JSON.stringify({
      v: envelope.v,
      alg: envelope.alg,
      payload: envelope.payload,
      signature: envelope.signature,
    }),
    'utf8',
  );
}

/**
 * @typedef {{label:string, ok:boolean, level:'error'|'warn'|'info'|'ok', detail:string}} VerifyCheck
 */

/**
 * @param {string} text
 * @param {crypto.KeyObject} publicKey
 * @returns {{ok:boolean, envelope:any, payload:any, checks:VerifyCheck[], state:any, error:string|null}}
 */
function verifyLicenseText(text, publicKey) {
  /** @type {VerifyCheck[]} */
  const checks = [];
  /**
   * @param {string} label
   * @param {boolean} ok
   * @param {string} detail
   * @param {'error'|'warn'|'info'|'ok'} [level]
   */
  const add = (label, ok, detail, level) => {
    checks.push({ label, ok, detail, level: level ?? (ok ? 'ok' : 'error') });
  };

  let envelope;
  try {
    envelope = JSON.parse(text);
  } catch (error) {
    add('JSON', false, `فایل JSON معتبر نیست: ${error.message}`);
    return { ok: false, envelope: null, payload: null, checks, state: null, error: 'JSON نامعتبر' };
  }
  if (!envelope || typeof envelope !== 'object' || Array.isArray(envelope)) {
    add('ساختار', false, 'ریشهٔ فایل باید یک شیء JSON باشد.');
    return { ok: false, envelope: null, payload: null, checks, state: null, error: 'ساختار نامعتبر' };
  }
  if (typeof envelope.payload !== 'string' && typeof envelope.licenseId === 'string') {
    add(
      'نوع فایل',
      false,
      'این فایل payload خام است، نه پاکت امضاشده. فایل .lic باید کلیدهای v/alg/payload/signature داشته باشد.',
    );
    return { ok: false, envelope: null, payload: null, checks, state: null, error: 'پاکت نیست' };
  }

  add('نسخهٔ پاکت', envelope.v === 1, envelope.v === 1 ? 'v = 1' : `v = ${String(envelope.v)} (انتظار: 1)`);
  add(
    'الگوریتم',
    envelope.alg === SIGN_ALG,
    envelope.alg === SIGN_ALG ? SIGN_ALG : `alg = ${String(envelope.alg)} (انتظار: ${SIGN_ALG})`,
  );

  const payloadB64 = typeof envelope.payload === 'string' ? envelope.payload : '';
  const signatureB64 = typeof envelope.signature === 'string' ? envelope.signature : '';
  const payloadOk = isBase64(payloadB64);
  add('base64 پِیلود', payloadOk, payloadOk ? 'معتبر' : 'رشتهٔ base64 معتبر نیست.');
  const signatureOk = isBase64(signatureB64);
  add('base64 امضا', signatureOk, signatureOk ? 'معتبر' : 'رشتهٔ base64 معتبر نیست.');
  if (!payloadOk || !signatureOk) {
    return { ok: false, envelope, payload: null, checks, state: null, error: 'base64 نامعتبر' };
  }

  const payloadBytes = Buffer.from(payloadB64, 'base64');
  let payload;
  try {
    payload = JSON.parse(payloadBytes.toString('utf8'));
  } catch (error) {
    add('JSON پِیلود', false, `پِیلود داخل پاکت JSON معتبر نیست: ${error.message}`);
    return { ok: false, envelope, payload: null, checks, state: null, error: 'پِیلود نامعتبر' };
  }
  add('JSON پِیلود', true, `${payloadBytes.length} بایت UTF-8`);

  let canonicalMatches = false;
  try {
    canonicalMatches = canonicalJson(payload) === payloadBytes.toString('utf8');
  } catch {
    canonicalMatches = false;
  }
  add(
    'کانونیک بودن',
    canonicalMatches,
    canonicalMatches
      ? 'بایت‌های پِیلود دقیقاً JSON کانونیک است.'
      : 'پِیلود JSON کانونیک نیست (کلید مرتب/بدون فاصله نیست). امضا ممکن است معتبر باشد، ولی قرارداد BRIEF این را نمی‌پذیرد.',
    canonicalMatches ? 'ok' : 'warn',
  );

  const signatureBytes = Buffer.from(signatureB64, 'base64');
  add(
    'طول امضا',
    signatureBytes.length === SIGNATURE_BYTES,
    `${faNum(signatureBytes.length)} بایت${
      signatureBytes.length === SIGNATURE_BYTES ? ' — قالب خام P1363 (r||s)' : ` (انتظار: ${faNum(SIGNATURE_BYTES)})`
    }`,
  );

  let signatureValid = false;
  try {
    signatureValid = crypto.verify(
      'sha256',
      payloadBytes,
      { key: publicKey, dsaEncoding: 'ieee-p1363' },
      signatureBytes,
    );
  } catch (error) {
    add('امضا', false, `بررسی امضا خطا داد: ${error.message}`);
  }
  if (!checks.some((check) => check.label === 'امضا')) {
    add(
      'امضا',
      signatureValid,
      signatureValid
        ? 'امضا با کلید عمومی داده‌شده و قالب P1363 معتبر است.'
        : 'امضا با کلید عمومی داده‌شده نمی‌خواند.',
    );
  }

  /** @type {string[]} */
  const missing = [];
  if (payload?.v !== 1) missing.push('v=1');
  for (const field of ['licenseId', 'orgId', 'planCode', 'issuedAt', 'expiresAt']) {
    if (typeof payload?.[field] !== 'string' || payload[field] === '') missing.push(field);
  }
  if (!Object.prototype.hasOwnProperty.call(payload ?? {}, 'seats')) missing.push('seats');
  if (payload && payload.seats !== null && !Number.isFinite(payload.seats)) missing.push('seats');
  if (!Array.isArray(payload?.features)) missing.push('features');
  if (!Object.prototype.hasOwnProperty.call(payload ?? {}, 'deviceId')) missing.push('deviceId');
  add(
    'فیلدهای لازم',
    missing.length === 0,
    missing.length === 0 ? 'همهٔ فیلدهای BRIEF حاضرند.' : `غایب/نامعتبر: ${missing.join(', ')}`,
  );

  const stateInfo = licenseState({
    expiresAt: isoOrNull(payload?.expiresAt),
    status: 'Active',
    revokedAt: null,
  });
  add(
    'وضعیت زمانی',
    stateInfo.key === 'active' || stateInfo.key === 'soon',
    `${stateInfo.label} — ${remainingFromIso(isoOrNull(payload?.expiresAt))}`,
    stateInfo.key === 'active' || stateInfo.key === 'soon' ? 'info' : 'warn',
  );

  const ok = checks.every((check) => check.level !== 'error');
  return {
    ok,
    envelope,
    payload,
    checks,
    state: stateInfo,
    error: ok ? null : checks.find((check) => check.level === 'error')?.detail ?? 'بررسی ناموفق',
  };
}

// ---------------------------------------------------------------------------
// ۳) کلاینت API
// ---------------------------------------------------------------------------

/**
 * @typedef {{ok?:boolean, kind?:string, status?:number|null, data?:any, raw?:string,
 *   endpoint?:string, message?:string, attempts?:Array<{path:string, status?:number|null, kind?:string}>,
 *   paths?:string[], label?:string}} ApiResult
 */

/**
 * یک درخواست؛ هرگز توکن را در پیام خطا نمی‌گذارد.
 * @param {string} method
 * @param {string} apiPath
 * @param {{body?:unknown, timeoutMs?:number}} [options]
 * @returns {Promise<ApiResult>}
 */
async function apiRequest(method, apiPath, options = {}) {
  if (!OPERATOR_TOKEN) {
    return { kind: 'no-token', message: 'MORVARIZ_OPERATOR_TOKEN تنظیم نشده است.' };
  }
  const timeoutMs = options.timeoutMs ?? ACTION_TIMEOUT_MS;
  const url = `${API_BASE}${apiPath}`;
  /** @type {Record<string,string>} */
  const headers = { Accept: 'application/json' };
  if (options.body !== undefined) headers['Content-Type'] = 'application/json';
  headers.Authorization = `Bearer ${OPERATOR_TOKEN}`;
  let response;
  try {
    response = await fetch(url, {
      method,
      headers,
      body: options.body === undefined ? undefined : JSON.stringify(options.body),
      signal: AbortSignal.timeout(timeoutMs),
      redirect: 'manual',
    });
  } catch (error) {
    const isTimeout = error?.name === 'TimeoutError' || error?.name === 'AbortError';
    return {
      kind: isTimeout ? 'timeout' : 'unreachable',
      message: isTimeout ? 'پاسخ API در زمان مقرر نرسید.' : error?.message ?? 'خطای شبکه',
      endpoint: apiPath,
    };
  }
  let raw = '';
  try {
    raw = await response.text();
  } catch {
    raw = '';
  }
  let data = null;
  if (raw !== '') {
    try {
      data = JSON.parse(raw);
    } catch {
      data = null;
    }
  }
  return {
    ok: response.ok,
    status: response.status,
    data,
    raw,
    endpoint: apiPath,
    message: response.ok ? '' : firstMessage(data) || '',
  };
}

/**
 * چند مسیر کاندید را به ترتیب امتحان می‌کند؛ 404/405 = «ساخته نشده».
 * @param {string} method
 * @param {string[]} paths
 * @param {{body?:unknown, timeoutMs?:number}} [options]
 * @returns {Promise<ApiResult>}
 */
async function tryCandidates(method, paths, options = {}) {
  /** @type {Array<{path:string, status?:number|null, kind?:string}>} */
  const attempts = [];
  for (const apiPath of paths) {
    const result = await apiRequest(method, apiPath, options);
    if (result.kind) {
      attempts.push({ path: apiPath, kind: result.kind });
      return { ...result, attempts, paths };
    }
    if (result.status === 401 || result.status === 403) {
      attempts.push({ path: apiPath, status: result.status });
      return { ...result, kind: 'unauthorized', attempts, paths };
    }
    if (result.status === 404 || result.status === 405) {
      attempts.push({ path: apiPath, status: result.status });
      continue;
    }
    attempts.push({ path: apiPath, status: result.status });
    return { ...result, attempts, paths };
  }
  return { kind: 'not-implemented', attempts, paths, status: 404 };
}

/**
 * @param {ApiResult} result
 * @returns {{tone:string, text:string}}
 */
function apiPill(result) {
  switch (result.kind) {
    case 'no-token':
      return { tone: 'warn', text: 'API: توکن تنظیم نشده' };
    case 'unreachable':
      return { tone: 'bad', text: 'API: در دسترس نیست' };
    case 'timeout':
      return { tone: 'bad', text: 'API: بی‌پاسخ' };
    case 'unauthorized':
      return { tone: 'bad', text: 'API: توکن رد شد' };
    case 'not-implemented':
      return { tone: 'warn', text: 'API: endpoint مجوز نیست' };
    case 'ok':
      return { tone: 'ok', text: 'API: متصل' };
    default:
      if (result.ok) return { tone: 'ok', text: 'API: متصل' };
      return { tone: 'bad', text: `API: خطای ${result.status ?? 'نامشخص'}` };
  }
}

/** بررسی سبک اتصال برای نشان بالای صفحه (با کش کوتاه). */
async function probeApi() {
  if (Date.now() - state.probe.at < 2500 && state.probe.value) return state.probe.value;
  const result = await tryCandidates('GET', [...EP.status, EP.list[0]], {
    timeoutMs: PROBE_TIMEOUT_MS,
  });
  /** @type {ApiResult} */
  const value = { ...result };
  if (value.ok) value.kind = 'ok';
  else if (!value.kind) value.kind = 'http';
  state.probe = { at: Date.now(), value };
  return value;
}

/**
 * @param {ApiResult} result
 * @returns {string}
 */
function apiFailureHtml(result) {
  const pill = apiPill(result);
  /** @type {string[]} */
  const lines = [];
  if (result.kind === 'no-token') {
    lines.push(
      'پیش از اجرای کنسول، توکن اپراتور را در محیط تنظیم کن:',
      '<code class="mono">$env:MORVARIZ_OPERATOR_TOKEN = "&lt;توکن&gt;"</code>',
      'بعد همین پنجره را ببند و کنسول را دوباره اجرا کن. توکن هیچ‌جا ذخیره یا نمایش داده نمی‌شود.',
    );
  } else if (result.kind === 'unreachable' || result.kind === 'timeout') {
    lines.push(
      `آدرس فعلی API: <code class="mono">${escapeHtml(API_BASE)}</code>`,
      '۱) مطمئن شو API مورواریز بالا است (پیش‌فرض روی پورت ۵۱۹۹).',
      '۲) اگر آدرس دیگری داری: <code class="mono">MORVARIZ_API_URL</code> را تنظیم کن و کنسول را دوباره اجرا کن.',
      '۳) اگر API بالا است ولی پاسخ نمی‌دهد، فایروال یا پورت اشغال را بررسی کن.',
      'کلیدها و ساخت فایل محلی به API نیاز ندارند؛ بقیهٔ صفحه‌ها تا اتصال درست شود کار نمی‌کنند.',
    );
  } else if (result.kind === 'unauthorized') {
    lines.push(
      `API درخواست را رد کرد (${result.status}).`,
      'یعنی توکن هست ولی معتبر نیست یا اجازهٔ اپراتور ندارد.',
      'توکن را از مدیر پلتفرم بگیر و <code class="mono">MORVARIZ_OPERATOR_TOKEN</code> را با مقدار درست تنظیم کن. تا آن موقع هیچ عملیاتی انجام نمی‌شود.',
    );
  } else if (result.kind === 'not-implemented') {
    lines.push(
      'API پاسخ می‌دهد، ولی هیچ‌یک از مسیرهای مجوز را ندارد. این یعنی بخش لایسنس در بک‌اند هنوز ساخته نشده است؛ کنسول دادهٔ ساختگی نشان نمی‌دهد.',
      `مسیرهای آزمایش‌شده: ${(result.paths ?? []).map((item) => `<code class="mono">${escapeHtml(item)}</code>`).join(' ، ')}`,
    );
  } else {
    lines.push(
      `API با وضعیت ${result.status ?? 'نامشخص'} پاسخ داد.`,
      result.message ? `پیام سرور: ${escapeHtml(result.message)}` : 'سرور پیام خوانایی برنگرداند.',
    );
  }
  if (result.raw && !result.data && result.raw.trim() !== '') {
    lines.push(`پاسخ خام (کوتاه‌شده): <code class="mono">${escapeHtml(result.raw.slice(0, 240))}</code>`);
  }
  return `<div class="banner ${pill.tone}" role="status">
    <div class="banner-title">${escapeHtml(pill.text.replace('API: ', 'اتصال API — '))}</div>
    <ul class="plain">${lines.map((line) => `<li>${line}</li>`).join('')}</ul>
  </div>`;
}

// ---------------------------------------------------------------------------
// ۴) نرمال‌سازی مجوز
// ---------------------------------------------------------------------------

/**
 * @typedef {{
 *   id:string|null, licenseId:string|null, orgId:string|null, orgName:string|null,
 *   deviceId:string|null, planCode:string|null, seats:number|null,
 *   features:string[]|null, issuedAt:string|null, expiresAt:string|null,
 *   issuedAtRaw:string|null, expiresAtRaw:string|null,
 *   status:string|null, mode:string|null, code:string|null, source:string|null,
 *   notes:string|null, issuedBy:string|null,
 *   revokedAt:string|null, revokeReason:string|null,
 *   lastSeenAt:string|null, lastSignInAt:string|null, raw:any
 * }} NormalizedLicense
 */

/**
 * @param {unknown} raw
 * @returns {NormalizedLicense|null}
 */
function normalizeLicense(raw) {
  if (!raw || typeof raw !== 'object' || Array.isArray(raw)) return null;
  const source = /** @type {any} */ (pick(/** @type {any} */ (raw), ['license', 'record']) ?? raw);
  if (!source || typeof source !== 'object') return null;
  const licenseId = asString(pick(source, ['licenseId', 'license_id', 'id'])) || null;
  const featuresRaw = pick(source, ['features', 'entitlements']);
  const seatsRaw = pick(source, ['seats', 'seatCount', 'seat_limit']);
  const issuedRaw = asString(
    pick(source, ['issuedAtUtc', 'issuedAt', 'issued_at', 'createdAt']),
  ) || null;
  const expiresRaw = asString(
    pick(source, ['expiresAtUtc', 'expiresAt', 'expires_at', 'expiry']),
  ) || null;
  return {
    id: licenseId,
    licenseId,
    orgId: asString(pick(source, ['orgId', 'organizationId', 'org_id'])) || null,
    orgName: asString(pick(source, ['orgName', 'organizationName', 'org_name'])) || null,
    deviceId: asString(pick(source, ['deviceId', 'installationId', 'device_id'])) || null,
    planCode: asString(pick(source, ['planCode', 'plan', 'plan_code'])) || null,
    seats: seatsRaw === null || seatsRaw === undefined ? null : toNumber(seatsRaw, 0),
    features: Array.isArray(featuresRaw) ? featuresRaw.map(String) : null,
    issuedAt: isoOrNull(issuedRaw),
    expiresAt: isoOrNull(expiresRaw),
    // رشتهٔ خام API برای payload امضا؛ بازقالب‌بندی نمی‌شود.
    issuedAtRaw: issuedRaw,
    expiresAtRaw: expiresRaw,
    status: asString(pick(source, ['status', 'state'])) || null,
    mode: asString(pick(source, ['mode'])) || null,
    code: asString(pick(source, ['code'])) || null,
    source: asString(pick(source, ['source', 'origin'])) || null,
    notes: asString(pick(source, ['notes', 'note'])) || null,
    issuedBy: asString(pick(source, ['issuedBy', 'issued_by'])) || null,
    revokedAt: isoOrNull(/** @type {any} */ (pick(source, ['revokedAtUtc', 'revokedAt', 'revoked_at']))),
    revokeReason: asString(pick(source, ['revokeReason', 'revocationReason'])) || null,
    lastSeenAt: isoOrNull(/** @type {any} */ (pick(source, ['lastSeenAtUtc', 'lastSeenAt', 'last_seen_at']))),
    lastSignInAt: isoOrNull(/** @type {any} */ (pick(source, ['lastSignInAt', 'lastSignIn', 'last_login_at']))),
    raw,
  };
}

/**
 * @param {unknown} data
 * @returns {NormalizedLicense[]|null}
 */
function extractLicenseArray(data) {
  if (Array.isArray(data)) {
    return data.map(normalizeLicense).filter((item) => Boolean(item));
  }
  if (!data || typeof data !== 'object') return null;
  for (const key of ['items', 'licenses', 'data', 'results', 'rows']) {
    const value = pick(/** @type {any} */ (data), [key]);
    if (Array.isArray(value)) {
      return value.map(normalizeLicense).filter((item) => Boolean(item));
    }
  }
  return null;
}

/**
 * وضعیت نمایشی. اگر سرور یکی از هفت حالت BRIEF را داده باشد همان را نشان می‌دهیم؛
 * وگرنه از تاریخ پایان محاسبه می‌شود (هیچ‌وقت کلمهٔ خام انگلیسی چاپ نمی‌شود).
 * @param {{expiresAt:string|null, status:string|null, revokedAt:string|null}} license
 * @returns {{key:'active'|'soon'|'expired'|'revoked'|'readonly'|'tampered'|'mismatch'|'unknown',
 *   label:string, tone:string}}
 */
function licenseState(license) {
  const serverStatus = (license.status ?? '').toLowerCase();
  const known = {
    active: { key: 'active', label: 'فعال', tone: 'ok' },
    expiringsoon: { key: 'soon', label: 'نزدیک انقضا', tone: 'warn' },
    readonly: { key: 'readonly', label: 'فقط خواندن', tone: 'warn' },
    expired: { key: 'expired', label: 'منقضی', tone: 'bad' },
    revoked: { key: 'revoked', label: 'لغو شده', tone: 'bad' },
    tampered: { key: 'tampered', label: 'ساعت دستکاری شده', tone: 'bad' },
    devicemismatch: { key: 'mismatch', label: 'دستگاه ناهمخوان', tone: 'bad' },
  };
  if (license.revokedAt) return known.revoked;
  if (Object.prototype.hasOwnProperty.call(known, serverStatus)) return known[serverStatus];
  if (!license.expiresAt) return { key: 'unknown', label: 'بدون تاریخ انقضا', tone: 'muted' };
  const remaining = new Date(license.expiresAt).getTime() - Date.now();
  if (!Number.isFinite(remaining)) return { key: 'unknown', label: 'تاریخ نامعتبر', tone: 'muted' };
  if (remaining <= 0) return known.expired;
  if (remaining <= 72 * 3600 * 1000) return known.expiringsoon;
  return known.active;
}

/**
 * @param {string|null} source
 * @returns {string}
 */
function sourceLabel(source) {
  if (!source) return 'نامعلوم';
  const normalized = source.toLowerCase();
  if (normalized === 'online') return 'آنلاین';
  if (normalized === 'file') return 'فایل';
  return source;
}

/**
 * @param {number|null} seats
 * @returns {string}
 */
function seatsLabel(seats) {
  if (seats === null || seats === undefined) return 'نامعلوم';
  if (seats === 0) return 'بدون محدودیت';
  return faNum(seats);
}

// ---------------------------------------------------------------------------
// ۵) قالب HTML
// ---------------------------------------------------------------------------

const CSS = `
:root{
  --porcelain:#f6f7f9; --paper:#ffffff; --navy:#0f2233; --blue:#1d5fd0;
  --teal:#0f8a80; --line:#dfe4ea; --line-strong:#c8d1db; --muted:#5b6b7a;
  --danger:#b3261e; --danger-bg:#fdeeed; --warn:#8a5a00; --warn-bg:#fdf6e6;
  --ok:#0b5f57; --ok-bg:#eef7f4; --blue-bg:#eef4fd;
}
*{box-sizing:border-box}
[hidden]{display:none !important}
html{background:var(--porcelain);color:var(--navy)}
body{margin:0;font-family:"Vazirmatn","Segoe UI",Tahoma,Arial,sans-serif;font-size:16px;
  line-height:1.75;letter-spacing:0}
h1,h2,h3{margin:0;line-height:1.5;font-weight:650;letter-spacing:0}
h1{font-size:22px}
h2{font-size:18px}
h3{font-size:16px}
p{margin:0 0 10px}
p:last-child{margin-block-end:0}
a{color:var(--blue);text-decoration-thickness:1px;text-underline-offset:3px}
code,kbd,.mono{font-family:"Cascadia Mono",Consolas,"Courier New",monospace;font-size:.875em;
  letter-spacing:0;direction:ltr;unicode-bidi:embed}
code{background:#eef1f5;border:1px solid var(--line);border-radius:6px;padding:1px 6px;
  display:inline-block;max-width:100%;overflow-wrap:anywhere}
.mono-block{display:block;background:#f7f9fb;border:1px solid var(--line);border-radius:10px;
  padding:10px 12px;margin:8px 0;direction:ltr;text-align:left;white-space:pre-wrap;
  overflow-wrap:anywhere;font-family:"Cascadia Mono",Consolas,monospace;font-size:13px;line-height:1.7}
.top{background:var(--paper);border-block-end:1px solid var(--line)}
.top-in{max-width:1160px;margin:0 auto;padding:16px 20px;display:flex;gap:16px;
  justify-content:space-between;align-items:flex-start;flex-wrap:wrap}
.brand{display:flex;gap:12px;align-items:flex-start}
.mark{width:40px;height:40px;border-radius:10px;background:var(--navy);color:#fff;
  display:grid;place-items:center;font-weight:700;font-size:18px;flex:0 0 auto}
.sub{color:var(--muted);font-size:13.5px}
.pill{font-size:13px;border-radius:999px;padding:6px 14px;border:1px solid var(--line);
  background:#fbfcfd;color:var(--muted);white-space:nowrap;min-height:32px;display:inline-flex;
  align-items:center;gap:6px}
.pill::before{content:"";width:8px;height:8px;border-radius:50%;background:currentColor;opacity:.65}
.pill.ok{border-color:#bfe0da;background:var(--ok-bg);color:var(--ok)}
.pill.warn{border-color:#eddcae;background:var(--warn-bg);color:var(--warn)}
.pill.bad{border-color:#e7bcb9;background:var(--danger-bg);color:var(--danger)}
.pill.muted{border-color:var(--line);background:#fbfcfd;color:var(--muted)}
.tabs{max-width:1160px;margin:0 auto;padding:0 12px 12px;display:flex;gap:6px;flex-wrap:wrap}
.tab{min-height:44px;display:inline-flex;align-items:center;padding:8px 16px;border-radius:10px;
  border:1px solid transparent;color:var(--navy);text-decoration:none;font-size:14.5px}
.tab:hover{background:#f2f5f8}
.tab[aria-current="page"]{background:var(--navy);color:#fff}
.tab:focus-visible,.btn:focus-visible,summary:focus-visible,input:focus-visible,
  select:focus-visible,textarea:focus-visible,a:focus-visible{outline:3px solid #9dbdf0;
  outline-offset:2px}
.wrap{max-width:1160px;margin:0 auto;padding:8px 20px 72px}
.card{background:var(--paper);border:1px solid var(--line);border-radius:14px;padding:20px;
  margin-block-start:16px}
.card-head{display:flex;justify-content:space-between;align-items:flex-start;gap:12px;
  flex-wrap:wrap;border-block-end:1px solid var(--line);padding-block-end:12px;margin-block-end:16px}
.card-head h2{font-size:17px}
.card-head .sub{margin-block-start:2px}
.banner{border:1px solid var(--line);border-radius:14px;padding:14px 18px;margin-block-start:16px;
  background:var(--paper)}
.banner.ok{border-color:#bfe0da;background:var(--ok-bg)}
.banner.warn{border-color:#eddcae;background:var(--warn-bg)}
.banner.bad{border-color:#e7bcb9;background:var(--danger-bg)}
.banner-title{font-weight:650;margin-block-end:6px;font-size:15px}
.banner.ok .banner-title{color:var(--ok)}
.banner.warn .banner-title{color:var(--warn)}
.banner.bad .banner-title{color:var(--danger)}
ul.plain{margin:0;padding-inline-start:20px;font-size:14px}
ul.plain li{margin-block:4px}
ul.plain li code{font-size:12.5px}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:14px}
.field{display:flex;flex-direction:column;gap:6px;margin-block-end:14px}
.field label{font-size:14px;font-weight:600}
.field .hint{font-size:12.5px;color:var(--muted);line-height:1.6}
input[type=text],input[type=password],input[type=number],input[type=datetime-local],select,textarea{
  min-height:44px;border:1px solid var(--line-strong);border-radius:10px;padding:8px 12px;
  font:inherit;font-size:15px;background:#fff;color:var(--navy);width:100%}
textarea{min-height:88px;resize:vertical;line-height:1.8}
input[type=number]{max-width:180px}
input:disabled,select:disabled,textarea:disabled{background:#f2f4f7;color:var(--muted)}
.btn{min-height:44px;min-width:44px;padding:9px 20px;border-radius:10px;font:inherit;font-size:15px;
  cursor:pointer;border:1px solid transparent;display:inline-flex;align-items:center;
  justify-content:center;gap:8px;text-decoration:none}
.btn.primary{background:var(--blue);color:#fff}
.btn.primary:hover{background:#1750b0}
.btn.secondary{background:var(--paper);color:var(--navy);border-color:var(--line-strong)}
.btn.secondary:hover{background:#f2f4f7}
.btn.danger{background:var(--danger);color:#fff}
.btn.danger:hover{background:#931f18}
.btn.small{min-height:36px;padding:5px 12px;font-size:13.5px;border-radius:8px}
.btn[disabled]{opacity:.55;cursor:not-allowed}
.actions{display:flex;gap:10px;flex-wrap:wrap;align-items:center;margin-block-start:6px}
.actions.end{justify-content:flex-end}
.flash{margin-block-start:16px}
.preview{margin-block-start:16px;border:1px dashed var(--line-strong);border-radius:12px;
  padding:14px 16px;background:#fbfcfd;display:grid;gap:6px}
.preview .row{display:flex;gap:10px;flex-wrap:wrap;align-items:baseline;font-size:14px}
.preview .key{color:var(--muted);min-width:96px}
.preview strong{font-size:15px}
.table-wrap{overflow-x:auto;border:1px solid var(--line);border-radius:12px;margin-block-start:14px}
.tbl{width:100%;border-collapse:collapse;font-size:14px;min-width:1040px}
.tbl th,.tbl td{padding:10px 12px;text-align:start;vertical-align:top;border-block-end:1px solid var(--line)}
.tbl thead th{background:#f7f9fb;font-weight:650;font-size:13px;color:#31424f;white-space:nowrap;
  position:sticky;top:0}
.tbl tbody tr:last-child td{border-block-end:0}
.tbl tbody tr:hover{background:#fbfcfd}
.tbl td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
.tbl .count{min-width:150px;font-variant-numeric:tabular-nums}
.muted{color:var(--muted)}
.small{font-size:12.5px}
.badge{display:inline-flex;align-items:center;gap:6px;font-size:12.5px;border-radius:999px;
  padding:3px 10px;border:1px solid var(--line);background:#fbfcfd;color:var(--muted);
  white-space:nowrap}
.badge.ok{border-color:#bfe0da;background:var(--ok-bg);color:var(--ok)}
.badge.warn{border-color:#eddcae;background:var(--warn-bg);color:var(--warn)}
.badge.bad{border-color:#e7bcb9;background:var(--danger-bg);color:var(--danger)}
.badge.blue{border-color:#c3d6f5;background:var(--blue-bg);color:#124a9f}
details.danger{margin-block-start:8px;border:1px solid var(--line);border-radius:10px;
  background:#fbfcfd;padding:0 10px}
details.danger[open]{padding-block-end:12px}
details.danger summary{min-height:44px;display:flex;align-items:center;cursor:pointer;
  font-size:13.5px;color:var(--danger);font-weight:600;list-style-position:inside}
details.danger .field{margin-block:10px 8px}
details.danger .field label{font-size:13px;font-weight:500;color:#3c4d5c}
form.inline{display:flex;gap:6px;align-items:center;flex-wrap:wrap}
form.inline select{width:auto;min-width:104px;font-size:13.5px;padding:4px 8px;min-height:36px}
.empty{border:1px dashed var(--line-strong);border-radius:14px;padding:22px;background:var(--paper);
  margin-block-start:16px}
.empty h2{font-size:17px;margin-block-end:6px}
.errbox{border:1px solid #e7bcb9;background:var(--danger-bg);border-radius:14px;padding:18px 20px;
  margin-block-start:16px}
.errbox h2{font-size:17px;color:var(--danger);margin-block-end:6px}
.foot{margin-block-start:28px;border-block-start:1px solid var(--line);padding-block-start:14px;
  color:var(--muted);font-size:13px;display:grid;gap:4px}
.foot code{font-size:12px}
.checklist{list-style:none;margin:10px 0 0;padding:0;display:grid;gap:8px}
.check{display:grid;grid-template-columns:24px 1fr;gap:8px;align-items:start;font-size:14px;
  border:1px solid var(--line);border-radius:10px;padding:8px 12px;background:#fbfcfd}
.check .mark2{font-weight:700;line-height:1.6}
.check.ok .mark2{color:var(--ok)}
.check.error .mark2{color:var(--danger)}
.check.warn .mark2{color:var(--warn)}
.check.info .mark2{color:var(--blue)}
.check .label{font-weight:600}
.check .detail{color:var(--muted);font-size:13px;overflow-wrap:anywhere}
.sr{position:absolute;width:1px;height:1px;margin:-1px;padding:0;overflow:hidden;
  clip-path:inset(50%);white-space:nowrap;border:0}
.split{display:flex;gap:24px;flex-wrap:wrap}
.split>div{flex:1 1 320px;min-width:0}
.kv{display:grid;grid-template-columns:minmax(110px,auto) 1fr;gap:6px 14px;font-size:14px;
  margin:10px 0 0}
.kv dt{color:var(--muted)}
.kv dd{margin:0;overflow-wrap:anywhere}
.status-text{font-size:13px;color:var(--muted);min-height:22px;margin-block-start:8px}
.status-text.ok{color:var(--ok)}
.status-text.bad{color:var(--danger)}
@media (max-width:640px){
  .wrap{padding:8px 12px 56px}
  .card{padding:14px}
  .top-in{padding:12px 12px}
  .tabs{padding:0 8px 10px}
  h1{font-size:19px}
}
@media (prefers-reduced-motion:reduce){*{transition:none !important;animation:none !important}}
`;

/**
 * @param {{active:string, title:string, probe:ApiResult|null, body:string}} model
 * @returns {string}
 */
function layout(model) {
  const pill = model.probe ? apiPill(model.probe) : { tone: 'muted', text: 'API: بررسی نشده' };
  /** @type {Array<[string,string]>} */
  const tabs = [
    ['issue', '/', 'ایجاد مجوز'],
    ['licenses', '/licenses', 'فهرست مجوزها'],
    ['sessions', '/sessions', 'چه کسی داخل است'],
    ['keys', '/keys', 'کلیدها'],
    ['verify', '/verify', 'بررسی فایل .lic'],
  ];
  const nav = tabs
    .map(
      ([key, href, label]) =>
        `<a class="tab" href="${href}"${model.active === key ? ' aria-current="page"' : ''}>${label}</a>`,
    )
    .join('');
  return `<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="light">
<title>${escapeHtml(model.title)} — کنسول مجوز مورواریز</title>
<style>${CSS}</style>
</head>
<body>
<header class="top">
  <div class="top-in">
    <div class="brand">
      <span class="mark" aria-hidden="true">م</span>
      <div>
        <h1>کنسول مجوز مورواریز</h1>
        <div class="sub">ابزار اپراتور — فقط روی ۱۲۷.۰.۰.۱ اجرا می‌شود؛ توکن هیچ‌جا نمایش داده نمی‌شود.</div>
      </div>
    </div>
    <span class="pill ${pill.tone}" role="status">${escapeHtml(pill.text)}</span>
  </div>
  <nav class="tabs" aria-label="بخش‌ها">${nav}</nav>
</header>
<main class="wrap">
${model.body}
<div class="foot">
  <span>API: <code>${escapeHtml(API_BASE)}</code></span>
  <span>کلید خصوصی: <code>${escapeHtml(state.keys?.privatePath ?? '—')}</code></span>
  <span>فقط مجوزهای واقعی نمایش داده می‌شوند؛ جایی که API داده ندارد، «نامعلوم» یا حالت انتظار نشان داده می‌شود.</span>
</div>
</main>
<script>${CLIENT_SCRIPT}</script>
</body>
</html>`;
}

/**
 * @param {string} title
 * @param {string} message
 * @param {{bullets?:string[], back?:string, backLabel?:string}} [options]
 * @returns {string}
 */
function errorCard(title, message, options = {}) {
  const bullets = options.bullets ?? [];
  return `<div class="errbox" role="alert">
    <h2>${escapeHtml(title)}</h2>
    <p>${escapeHtml(message)}</p>
    ${bullets.length > 0 ? `<ul class="plain">${bullets.map((item) => `<li>${escapeHtml(item)}</li>`).join('')}</ul>` : ''}
    ${options.back ? `<p style="margin-block-start:12px"><a href="${escapeHtml(options.back)}">${escapeHtml(options.backLabel ?? 'بازگشت')}</a></p>` : ''}
  </div>`;
}

/**
 * @param {string} tone
 * @param {string} title
 * @param {string} bodyHtml
 * @returns {string}
 */
function flashCard(tone, title, bodyHtml) {
  return `<div class="banner ${tone} flash" role="status">
    <div class="banner-title">${escapeHtml(title)}</div>
    <div>${bodyHtml}</div>
  </div>`;
}

/**
 * @param {string} text
 * @returns {string}
 */
function codeBlock(text) {
  return `<div class="mono-block">${escapeHtml(text)}</div>`;
}

// ---------------------------------------------------------------------------
// ۶) صفحه‌ها
// ---------------------------------------------------------------------------

/**
 * @param {number} status
 * @param {string} title
 * @param {string} message
 * @param {string[]} [bullets]
 * @returns {string}
 */
function pageErrorBody(title, message, bullets = []) {
  return errorCard(title, message, { bullets, back: '/licenses', backLabel: 'بازگشت به فهرست مجوزها' });
}

/**
 * صفحهٔ ایجاد مجوز.
 * @param {ApiResult} probe
 * @param {{values?:Record<string,string>, error?:string, errorDetail?:ApiResult|null}} [options]
 * @returns {string}
 */
function issuePageBody(probe, options = {}) {
  const values = options.values ?? {};
  const selectedPlan = values.planCode ?? 'Demo24h';
  const plan = PLAN_PRESETS.find((item) => item.code === selectedPlan) ?? PLAN_PRESETS[0];
  const seatsValue = values.seats ?? String(plan.seats);
  const planOptions = PLAN_PRESETS.map((item) => {
    const attrs = [
      `value="${escapeHtml(item.code)}"`,
      `data-hours="${item.hours}"`,
      `data-seats="${item.seats}"`,
      item.custom ? 'data-custom="1"' : '',
      item.code === selectedPlan ? 'selected' : '',
    ]
      .filter(Boolean)
      .join(' ');
    return `<option ${attrs}>${escapeHtml(item.label)}</option>`;
  }).join('');

  const basePlan = values.basePlanCode ?? plan.baseCode ?? 'Lab1y';
  const baseOptions = PLAN_PRESETS.filter((item) => !item.custom)
    .map(
      (item) =>
        `<option value="${escapeHtml(item.code)}"${item.code === basePlan ? ' selected' : ''}>${escapeHtml(
          item.label,
        )} (${escapeHtml(item.code)})</option>`,
    )
    .join('');

  const errorBlock = options.error
    ? `<div class="errbox" role="alert">
        <h2>مجوز ساخته نشد</h2>
        <p>${escapeHtml(options.error)}</p>
        ${options.errorDetail ? apiFailureHtml(options.errorDetail) : ''}
      </div>`
    : '';

  const presetTable = PLAN_PRESETS.map(
    (item) =>
      `<tr><td>${escapeHtml(item.label)}</td><td><code>${escapeHtml(
        item.custom ? 'طرح پایه' : item.code,
      )}</code></td><td class="num">${
        item.custom ? 'دستی' : `${faNum(item.hours)} ساعت`
      }</td><td>${item.custom ? 'دلخواه' : seatsLabel(item.seats)}</td></tr>`,
  ).join('');

  return `${probe.kind === 'ok' ? '' : apiFailureHtml(probe)}
${errorBlock}
<div class="card">
  <div class="card-head">
    <div>
      <h2>ایجاد مجوز</h2>
      <div class="sub">مجوز آنلاین بلافاصله در API ثبت می‌شود؛ فایل <code>.lic</code> هم برای نصب آفلاین از همان رکورد امضا می‌شود.</div>
    </div>
    <span class="badge blue">امضا: ECDSA P-256 / SHA-256</span>
  </div>

  <form method="post" action="/console/issue" id="issue-form" novalidate>
    <div class="grid">
      <div class="field">
        <label for="orgId">شناسهٔ سازمان <span class="muted small">(الزامی)</span></label>
        <input id="orgId" name="orgId" type="text" required autocomplete="off" spellcheck="false"
          placeholder="00000000-0000-0000-0000-000000000000" value="${escapeHtml(values.orgId ?? '')}"
          aria-describedby="org-help" style="direction:ltr;text-align:left">
        <span class="hint" id="org-help">UUID سازمان در مورواریز. مجوز به همین سازمان بسته می‌شود.</span>
      </div>
      <div class="field">
        <label for="planCode">طرح</label>
        <select id="planCode" name="planCode" aria-describedby="plan-help">${planOptions}</select>
        <span class="hint" id="plan-help">${escapeHtml(plan.note || 'مدت و صندلی پیش‌فرض طرح انتخاب می‌شود؛ قابل تغییر است.')}</span>
      </div>
      <div class="field">
        <label for="seats">تعداد صندلی</label>
        <input id="seats" name="seats" type="number" min="0" max="100000" step="1"
          value="${escapeHtml(seatsValue)}" aria-describedby="seats-help">
        <span class="hint" id="seats-help">۰ یعنی بدون محدودیت؛ در این حالت به API مقدار <code>null</code> فرستاده می‌شود.</span>
      </div>
      <div class="field">
        <label for="deviceId">شناسهٔ دستگاه <span class="muted small">(برای نصب واقعی پر کن)</span></label>
        <input id="deviceId" name="deviceId" type="text" autocomplete="off" spellcheck="false"
          placeholder="مثلاً نام رایانه یا شناسهٔ نصب" value="${escapeHtml(values.deviceId ?? '')}"
          aria-describedby="device-help" style="direction:ltr;text-align:left">
        <span class="hint" id="device-help"><strong>اگر خالی بماند، مجوز به هیچ دستگاهی بسته نیست.</strong>
          برای دمو اشکالی ندارد، ولی نصب واقعی می‌تواند آن را رد کند. شناسهٔ نصب را از خود برنامه بگیر.</span>
      </div>
    </div>

    <div class="field" id="base-plan-wrap" ${plan.custom ? '' : 'hidden'}>
      <label for="basePlanCode">طرح پایهٔ مجوز سفارشی</label>
      <select id="basePlanCode" name="basePlanCode" aria-describedby="base-plan-help">${baseOptions}</select>
      <span class="hint" id="base-plan-help">API فقط پنج کد طرح را می‌پذیرد. «سفارشی» یعنی همین طرح با تاریخ پایان دلخواه؛ کد طرح در رکورد همان طرح پایه است.</span>
    </div>

    <div class="field" id="custom-wrap" ${plan.custom ? '' : 'hidden'}>
      <label for="custom-expires">تاریخ و ساعت پایان <span class="muted small">(برای طرح سفارشی)</span></label>
      <input id="custom-expires" name="customExpires" type="datetime-local" value="${escapeHtml(values.customExpires ?? '')}"
        aria-describedby="custom-help">
      <span class="hint" id="custom-help">به وقت محلی همین رایانه خوانده می‌شود و به UTC تبدیل می‌شود.</span>
    </div>

    <div class="field">
      <label for="notes">یادداشت <span class="muted small">(اختیاری)</span></label>
      <textarea id="notes" name="notes" maxlength="500" placeholder="مثلاً: دمو برای نمایشگاه؛ پیگیری با آقای …">${escapeHtml(values.notes ?? '')}</textarea>
      <span class="hint">در رکورد مجوز ذخیره می‌شود؛ اطلاعات حساس ننویس.</span>
    </div>

    <div class="preview" aria-live="polite">
      <div class="row"><span class="key">تاریخ پایان</span><strong id="preview-expiry">—</strong></div>
      <div class="row"><span class="key">چقدر مانده</span><strong id="preview-left">—</strong></div>
      <div class="row"><span class="key">اتصال دستگاه</span><strong id="preview-device">—</strong></div>
      <div class="row"><span class="key">کلیدهای ویژگی</span><span class="muted">از طرح در API خوانده می‌شود؛ طرح‌های فعلی: <code>core</code></span></div>
    </div>

    <div class="actions">
      <button class="btn primary" type="submit">ایجاد مجوز</button>
      <span class="sub">فایل <code>.lic</code> بعد از ساخت، از فهرست مجوزها قابل دانلود است.</span>
    </div>
  </form>
</div>

<div class="card">
  <h2>طرح‌های آماده</h2>
  <p class="sub">این جدول همان چیزی است که کنسول به API می‌فرستد. هیچ مقدار دیگری حدس زده نمی‌شود.</p>
  <div class="table-wrap">
    <table class="tbl" style="min-width:560px">
      <thead><tr><th>طرح</th><th>کد</th><th>مدت</th><th>صندلی پیش‌فرض</th></tr></thead>
      <tbody>${presetTable}</tbody>
    </table>
  </div>
  <p class="small muted" style="margin-block-start:10px">بعد از پایان مجوز: ورود و خواندن و خروجی‌گرفتن باز می‌ماند، نوشتن با خطای <code>license-read-only</code> رد می‌شود.</p>
</div>`;
}

/**
 * @param {NormalizedLicense} license
 * @returns {string}
 */
function licenseRow(license) {
  const status = licenseState(license);
  const id = license.licenseId ?? '';
  const download = id ? `/console/licenses/${encodeURIComponent(id)}/license.lic` : '';
  const orgLabel = license.orgName
    ? `<div>${escapeHtml(license.orgName)}</div><div class="small muted mono">${escapeHtml(license.orgId ?? '—')}</div>`
    : `<span class="mono">${escapeHtml(license.orgId ?? '—')}</span>`;

  const canAct = Boolean(id);
  const actions = [
    canAct
      ? `<form class="inline" method="post" action="/console/renew">
          <input type="hidden" name="licenseId" value="${escapeHtml(id)}">
          <label class="sr" for="days-${escapeHtml(id)}">مدت تمدید</label>
          <select id="days-${escapeHtml(id)}" name="days">
            <option value="1">۱ روز</option>
            <option value="7">۷ روز</option>
            <option value="30" selected>۳۰ روز</option>
            <option value="365">۱ سال</option>
          </select>
          <button class="btn secondary small" type="submit">تمدید</button>
        </form>`
      : '<span class="small muted">بدون شناسه؛ تمدید ممکن نیست</span>',
    download
      ? `<a class="btn secondary small" href="${escapeHtml(download)}" download>دانلود <span class="mono">.lic</span></a>`
      : '<span class="small muted">فایل .lic نیست</span>',
  ].join('');

  const revoke = canAct
    ? `<details class="danger">
        <summary>لغو مجوز…</summary>
        <form method="post" action="/console/revoke" class="revoke-form">
          <input type="hidden" name="licenseId" value="${escapeHtml(id)}">
          <div class="field">
            <label for="reason-${escapeHtml(id)}">دلیل لغو (اختیاری)</label>
            <input id="reason-${escapeHtml(id)}" name="reason" type="text" maxlength="200" autocomplete="off"
              placeholder="مثلاً: پایان قرارداد">
          </div>
          <div class="field">
            <label for="confirm-${escapeHtml(id)}">برای تأیید واژهٔ <strong>${CONFIRM_REVOKE}</strong> را تایپ کن</label>
            <input id="confirm-${escapeHtml(id)}" name="confirm" type="text" autocomplete="off"
              data-confirm-word="${CONFIRM_REVOKE}" aria-describedby="revoke-help-${escapeHtml(id)}">
            <span class="hint" id="revoke-help-${escapeHtml(id)}">لغو فقط ثبت می‌شود؛ داده‌ها پاک نمی‌شوند و خروجی‌گرفتن همیشه باز می‌ماند.</span>
          </div>
          <button class="btn danger small" type="submit">ثبت لغو</button>
        </form>
      </details>`
    : '';

  const serverNote =
    license.status && /^(Active|Revoked)$/i.test(license.status) && status.key === 'expired'
      ? `<div class="small muted">سرور: ${escapeHtml(license.status)} — کنسول با تاریخ پایان «منقضی» نشان می‌دهد.</div>`
      : '';

  const deviceCell = license.deviceId
    ? `<code class="small">${escapeHtml(license.deviceId)}</code>`
    : `<span class="badge warn" title="بدون deviceId؛ نصب واقعی می‌تواند این مجوز را رد کند">بدون قفل دستگاه</span>
       <div class="small muted">به هیچ نصبی بسته نیست؛ نصب واقعی می‌تواند رد کند.</div>`;

  return `<tr>
    <td>${orgLabel}</td>
    <td><code>${escapeHtml(license.planCode ?? '—')}</code></td>
    <td class="num">${escapeHtml(seatsLabel(license.seats))}</td>
    <td>${deviceCell}</td>
    <td class="num"><span title="${escapeHtml(license.issuedAt ?? '')}">${escapeHtml(faDateOnly(license.issuedAt))}</span></td>
    <td class="num"><span title="${escapeHtml(license.expiresAt ?? '')}">${escapeHtml(faDate(license.expiresAt))}</span></td>
    <td class="count"><span data-countdown data-expires="${escapeHtml(license.expiresAt ?? '')}">${escapeHtml(
      remainingFromIso(license.expiresAt),
    )}</span></td>
    <td><span class="badge ${status.tone}" data-state-badge data-expires="${escapeHtml(
      license.expiresAt ?? '',
    )}" data-revoked="${license.revokedAt ? '1' : '0'}">${escapeHtml(status.label)}</span>${serverNote}</td>
    <td>${escapeHtml(sourceLabel(license.source))}</td>
    <td class="num small">${escapeHtml(faDate(license.lastSeenAt ?? license.lastSignInAt))}</td>
    <td>${actions}${revoke}</td>
  </tr>`;
}

/**
 * @param {ApiResult} probe
 * @param {{flash?:string, issuedId?:string, renewedId?:string, revokedId?:string, api?:ApiResult|null}} [options]
 * @returns {Promise<string>}
 */
async function licensesPageBody(probe, options = {}) {
  const result = await tryCandidates('GET', EP.list, { timeoutMs: ACTION_TIMEOUT_MS });
  let flash = '';
  if (options.flash === 'issued') {
    const id = options.issuedId ?? '';
    flash = flashCard(
      'ok',
      'مجوز ساخته شد',
      `<p>رکورد آنلاین همین حالا فعال است. برای نصب بدون اینترنت، فایل امضاشده را دانلود کن.</p>
       <div class="actions">
         <a class="btn primary" href="/console/licenses/${encodeURIComponent(id)}/license.lic" download>دانلود فایل <span class="mono">.lic</span></a>
         <span class="small muted mono">${escapeHtml(id)}</span>
       </div>`,
    );
  } else if (options.flash === 'renewed') {
    flash = flashCard('ok', 'تمدید ثبت شد', '<p>تاریخ پایان جدید از پاسخ API خوانده می‌شود؛ اگر جدول هنوز قدیمی است، صفحه را دوباره بار کن.</p>');
  } else if (options.flash === 'revoked') {
    flash = flashCard('ok', 'لغو ثبت شد', '<p>مجوز از این پس فقط اجازهٔ خواندن و خروجی‌گرفتن می‌دهد. داده‌ای پاک نشده است.</p>');
  }

  const header = `<div class="card">
    <div class="card-head">
      <div>
        <h2>فهرست مجوزها</h2>
        <div class="sub">همهٔ ردیف‌ها از API خوانده می‌شوند. شمارندهٔ «چقدر مانده» هر ثانیه به‌روز می‌شود.</div>
      </div>
      <a class="btn secondary small" href="/licenses">به‌روزرسانی</a>
    </div>
    <p class="small muted">وضعیت با تاریخ پایان محاسبه می‌شود: زیر ۷۲ ساعت «نزدیک انقضا»، گذشته «منقضی»، و رکورد لغوشده «لغو شده».</p>
  </div>`;

  if (!result.ok) {
    const notImpl = result.kind === 'not-implemented';
    return `${flash}
      <div class="card"><h2>فهرست مجوزها</h2></div>
      ${apiFailureHtml(result)}
      ${notImpl ? '' : ''}`;
  }

  const list = extractLicenseArray(result.data);
  if (!list) {
    return `${flash}${header}${errorCard(
      'پاسخ API قابل خواندن نبود',
      'پاسخ دریافت شد ولی آرایهٔ مجوزها در آن پیدا نشد. کنسول حدس نمی‌زند.',
      {
        bullets: [
          'ساختار مورد انتظار: آرایه، یا { items: [] }، یا { licenses: [] }.',
          `مسیر: ${result.endpoint ?? '—'}`,
        ],
      },
    )}`;
  }

  if (list.length === 0) {
    return `${flash}${header}
      <div class="empty">
        <h2>هیچ مجوزی ثبت نشده است</h2>
        <p>API پاسخ داد و فهرست خالی بود. این یک حالت سالم است، نه خطا.</p>
        <p><a class="btn primary" href="/">ایجاد اولین مجوز</a></p>
      </div>`;
  }

  return `${flash}${header}
    <div class="table-wrap">
      <table class="tbl" style="min-width:1160px">
        <thead>
          <tr>
            <th>سازمان</th><th>طرح</th><th>صندلی</th><th>دستگاه</th><th>صادر</th><th>انقضا</th>
            <th>چقدر مانده</th><th>وضعیت</th><th>منبع</th><th>آخرین بازدید</th><th>اقدام‌ها</th>
          </tr>
        </thead>
        <tbody>${list.map(licenseRow).join('')}</tbody>
      </table>
    </div>
    <p class="small muted" style="margin-block-start:10px">${faNum(list.length)} مجوز از <code>${escapeHtml(
      result.endpoint ?? '',
    )}</code> خوانده شد.${
      list.length >= 500
        ? ' سقف نمایش ۵۰۰ ردیف است؛ اگر مجوز بیشتری داری، فهرست را با فیلتر سازمان از API بگیر.'
        : ''
    }</p>`;
}

/**
 * @param {ApiResult} probe
 * @returns {Promise<string>}
 */
async function sessionsPageBody(probe) {
  const result = await tryCandidates('GET', EP.sessions, { timeoutMs: ACTION_TIMEOUT_MS });
  const intro = `<div class="card">
    <div class="card-head">
      <div>
        <h2>چه کسی داخل است</h2>
        <div class="sub">نشست‌هایی که در ۱۵ دقیقهٔ گذشته فعال بوده‌اند. منبع: API.</div>
      </div>
      <a class="btn secondary small" href="/sessions">به‌روزرسانی</a>
    </div>
  </div>`;

  if (!result.ok && result.kind === 'not-implemented') {
    return `${intro}
      <div class="empty">
        <h2>این بخش منتظر endpoint است</h2>
        <p>API مورواریز هنوز هیچ مسیری برای «نشست‌های فعال» ندارد؛ پس این صفحه هیچ داده‌ای نشان نمی‌دهد.</p>
        <p class="small muted">مسیرهای آزمایش‌شده:</p>
        ${codeBlock((result.paths ?? []).join('\n'))}
        <p class="small muted">قرارداد مورد انتظار: پاسخ آرایه‌ای از نشست‌ها با فیلدهای سازمان، کاربر، دستگاه و زمان شروع/آخرین فعالیت.</p>
        <p class="small muted">تا ساخته‌شدن آن endpoint، از گزارش‌های خود API یا لاگ ورود استفاده کن؛ این صفحه حدس نمی‌زند.</p>
      </div>`;
  }

  if (!result.ok) {
    return `${intro}${apiFailureHtml(result)}`;
  }

  const rows = Array.isArray(result.data)
    ? result.data
    : Array.isArray(pick(/** @type {any} */ (result.data), ['items', 'sessions', 'data']))
      ? /** @type {any[]} */ (pick(/** @type {any} */ (result.data), ['items', 'sessions', 'data']))
      : null;

  if (!rows) {
    return `${intro}${errorCard('پاسخ API قابل خواندن نبود', 'آرایهٔ نشست‌ها در پاسخ پیدا نشد.', {
      bullets: ['ساختار مورد انتظار: آرایه یا { items: [] } یا { sessions: [] }.'],
    })}`;
  }

  if (rows.length === 0) {
    return `${intro}
      <div class="empty">
        <h2>کسی در ۱۵ دقیقهٔ گذشته فعال نبوده است</h2>
        <p>API پاسخ داد و فهرست خالی بود. اگر انتظار کاربر داری، بازه یا ساعت سرور را بررسی کن.</p>
      </div>`;
  }

  const rendered = rows
    .map((raw) => {
      const session = /** @type {any} */ (raw ?? {});
      const org = asString(pick(session, ['orgName', 'organizationName'])) || asString(pick(session, ['orgId'])) || '—';
      const member =
        asString(pick(session, ['memberName', 'displayName', 'userName', 'email', 'memberId'])) || '—';
      const device = asString(pick(session, ['deviceId', 'installationId'])) || '—';
      const started = isoOrNull(/** @type {any} */ (pick(session, ['startedAt', 'signedInAt', 'createdAt'])));
      const lastSeen = isoOrNull(/** @type {any} */ (pick(session, ['lastSeenAt', 'lastActivityAt'])));
      const ageMs = started ? Date.now() - new Date(started).getTime() : NaN;
      return `<tr>
        <td>${escapeHtml(org)}</td>
        <td>${escapeHtml(member)}</td>
        <td class="mono small">${escapeHtml(device)}</td>
        <td class="num small">${escapeHtml(faDate(started))}</td>
        <td class="num">${escapeHtml(Number.isFinite(ageMs) ? remainingText(ageMs) : '—')}</td>
        <td class="num small">${escapeHtml(faDate(lastSeen))}</td>
      </tr>`;
    })
    .join('');

  return `${intro}
    <div class="table-wrap">
      <table class="tbl" style="min-width:760px">
        <thead><tr><th>سازمان</th><th>کاربر</th><th>دستگاه</th><th>شروع نشست</th><th>سن نشست</th><th>آخرین فعالیت</th></tr></thead>
        <tbody>${rendered}</tbody>
      </table>
    </div>
    <p class="small muted" style="margin-block-start:10px">${faNum(rows.length)} نشست از <code>${escapeHtml(
      result.endpoint ?? '',
    )}</code>.</p>`;
}

/**
 * @param {ApiResult} probe
 * @param {{flash?:string}} [options]
 * @returns {string}
 */
function keysPageBody(probe, options = {}) {
  const keys = state.keys;
  if (!keys) {
    return errorCard('کلید بارگذاری نشده', 'کنسول بدون کلید امضا شروع نمی‌شود. کنسول را دوباره اجرا کن.');
  }
  const configJson = `"Licensing": {\n  "PublicKey": "${keys.spkiBase64}"\n}`;
  const configEnv = `Licensing__PublicKey=${keys.spkiBase64}`;
  const flash =
    options.flash === 'rotated'
      ? flashCard(
          'warn',
          'کلید چرخید',
          '<p>کلید عمومی جدید همین حالا فعال است. فایل‌های <code>.lic</code> قبلی با این کلید تأیید نمی‌شوند و باید دوباره صادر شوند. پشتیبان کلید قدیمی در همان پوشهٔ کلیدها مانده است.</p>',
        )
      : '';

  return `${probe.kind === 'ok' ? '' : apiFailureHtml(probe)}
${flash}
<div class="split">
  <div class="card">
    <div class="card-head">
      <div>
        <h2>کلید عمومی</h2>
        <div class="sub">این مقدار داخل برنامه می‌رود؛ کلید خصوصی هیچ‌وقت از این رایانه بیرون نمی‌رود.</div>
      </div>
      <span class="badge ok">ECDSA P-256</span>
    </div>
    <label class="field" for="public-key">
      <span class="small muted">کلید عمومی — base64 از SPKI DER (همان مقدار <code>Licensing:PublicKey</code>)</span>
      <textarea id="public-key" readonly rows="3" class="mono" style="min-height:76px;font-size:12.5px">${escapeHtml(
        keys.spkiBase64,
      )}</textarea>
    </label>
    <div class="actions">
      <button class="btn secondary small" type="button" data-copy-target="public-key">کپی کلید عمومی</button>
      <span class="status-text" data-copy-status role="status" aria-live="polite"></span>
    </div>
    <dl class="kv">
      <dt>اثر انگشت</dt><dd><code>SHA-256:${escapeHtml(keys.fingerprint)}…</code></dd>
      <dt>الگوریتم</dt><dd>ECDSA P-256 / SHA-256 — امضای ۶۴ بایتی P1363</dd>
      <dt>ساخته‌شده</dt><dd>${escapeHtml(faDate(keys.createdAt))}</dd>
      <dt>کلید خصوصی</dt><dd><code>${escapeHtml(keys.privatePath)}</code></dd>
    </dl>
  </div>

  <div class="card">
    <h2>خط پیکربندی برنامه</h2>
    <p>برنامه کلید را به شکل <strong>base64 از SPKI DER</strong> (یا PEM) می‌خواند؛ این همان مقدار بالاست.</p>
    <h3 style="margin-block-start:14px">appsettings.json</h3>
    ${codeBlock(configJson)}
    <h3 style="margin-block-start:14px">متغیر محیطی (PowerShell)</h3>
    ${codeBlock(`$env:Licensing__PublicKey = "${keys.spkiBase64}"`)}
    <h3 style="margin-block-start:14px">متغیر محیطی (بدون نقل‌قول)</h3>
    ${codeBlock(configEnv)}
    <div class="actions">
      <button class="btn secondary small" type="button" data-copy-text="${escapeHtml(
        keys.spkiBase64,
      )}">کپی مقدار پیکربندی</button>
      <span class="status-text" data-copy-status role="status" aria-live="polite"></span>
    </div>
    <p class="small muted" style="margin-block-start:10px">بعد از تغییر کلید، API را دوباره راه‌اندازی کن؛ مقدار قدیمی تا restart خوانده می‌شود.</p>
  </div>
</div>

<div class="card">
  <div class="card-head">
    <div>
      <h2>الگوریتم امضا</h2>
      <div class="sub">همان الگوریتمی که برنامه بررسی می‌کند؛ فایل با هر مقدار دیگری رد می‌شود.</div>
    </div>
    <span class="badge ok">هم‌خوان</span>
  </div>
  <ul class="plain">
    <li>الگوریتم: <code>ECDSA</code> روی منحنی <code>P-256</code> (prime256v1)، هش <code>SHA-256</code>.</li>
    <li>امضا در قالب خام <code>r||s</code> (IEEE P1363) و دقیقاً ۶۴ بایت است، نه DER.</li>
    <li>در پاکت مقدار <code>"alg":"ECDSA-P256"</code> نوشته می‌شود؛ هر مقدار دیگری رد می‌شود.</li>
    <li>برنامه فقط کلید عمومی را می‌خواهد (base64 از SPKI DER یا PEM)؛ کلید خصوصی روی همین رایانه می‌ماند.</li>
    <li>پیش از تحویل فایل به مشتری، همان فایل را در صفحهٔ «بررسی فایل .lic» بینداز و مطمئن شو «امضا معتبر است».</li>
  </ul>
</div>

<div class="card">
  <div class="card-head">
    <div>
      <h2>چرخش کلید</h2>
      <div class="sub">فقط وقتی لازم است که کلید خصوصی لو رفته باشد یا سیاست چرخش دوره‌ای داشته باشی.</div>
    </div>
    <span class="badge bad">عملیات حساس</span>
  </div>
  <ul class="plain" style="margin-block-end:14px">
    <li>کلید خصوصی فعلی در همان پوشه با نام <code>private.pem.bak-…</code> پشتیبان می‌شود؛ چیزی پاک نمی‌شود.</li>
    <li>همهٔ فایل‌های <code>.lic</code> قبلی با کلید جدید تأیید نمی‌شوند و باید دوباره صادر شوند.</li>
    <li>رکوردهای آنلاین دست نمی‌خورند؛ فقط مسیر فایل آفلاین عوض می‌شود.</li>
  </ul>
  <form method="post" action="/console/rotate">
    <div class="field" style="max-width:420px">
      <label for="rotate-confirm">برای تأیید واژهٔ <strong>${CONFIRM_ROTATE}</strong> را تایپ کن</label>
      <input id="rotate-confirm" name="confirm" type="text" autocomplete="off"
        data-confirm-word="${CONFIRM_ROTATE}">
    </div>
    <button class="btn danger" type="submit">چرخش کلید</button>
  </form>
</div>`;
}

/**
 * @param {ApiResult} probe
 * @returns {string}
 */
function verifyPageBody(probe) {
  return `${probe.kind === 'ok' ? '' : apiFailureHtml(probe)}
<div class="card">
  <div class="card-head">
    <div>
      <h2>بررسی فایل <code>.lic</code></h2>
      <div class="sub">فایل را اینجا بریز یا محتوایش را بچسبان. امضا با کلید عمومی همین کنسول بررسی می‌شود.</div>
    </div>
    <span class="badge blue">بدون ارسال به API</span>
  </div>

  <form id="verify-form">
    <div class="field">
      <label for="verify-file">فایل <code>.lic</code></label>
      <input id="verify-file" type="file" accept=".lic,.json,application/json" style="min-height:44px">
    </div>
    <div class="field">
      <label for="verify-text">یا محتوای فایل</label>
      <textarea id="verify-text" rows="6" spellcheck="false" class="mono"
        placeholder='{"v":1,"alg":"ECDSA-P256","payload":"...","signature":"..."}'></textarea>
    </div>
    <div class="field">
      <label for="verify-key">کلید عمومی دیگر <span class="muted small">(اختیاری)</span></label>
      <input id="verify-key" type="text" autocomplete="off" spellcheck="false" style="direction:ltr;text-align:left"
        placeholder="base64 از SPKI DER یا PEM — خالی یعنی کلید همین کنسول">
      <span class="hint">اگر فایل را کنسول دیگری صادر کرده، کلید عمومی P-256 همان نصب را اینجا بگذار.</span>
    </div>
    <div class="actions">
      <button class="btn primary" type="submit">بررسی امضا</button>
      <button class="btn secondary" type="reset">پاک کردن</button>
    </div>
    <p class="status-text" id="verify-status" role="status" aria-live="polite"></p>
  </form>
  <div id="verify-result" aria-live="polite"></div>
</div>

<div class="card">
  <h2>کلید عمومی این کنسول</h2>
  <p class="small muted">مقدار پیکربندی (base64 از SPKI DER):</p>
  ${codeBlock(state.keys?.spkiBase64 ?? '—')}
  <p class="small muted">الگوریتم: ECDSA P-256 با SHA-256، امضای ۶۴ بایتی P1363. اگر خروجی «امضا نامعتبر» بود، اول مطمئن شو فایل با همین کلید صادر شده است؛ بعد به دستکاری فایل شک کن.</p>
</div>`;
}

// ---------------------------------------------------------------------------
// ۷) سرور
// ---------------------------------------------------------------------------

/**
 * @param {import('node:http').IncomingMessage} req
 * @param {import('node:http').ServerResponse} res
 * @param {number} status
 * @param {string} html
 * @param {Record<string,string>} [extra]
 */
function sendHtml(req, res, status, html, extra = {}) {
  const body = Buffer.from(html, 'utf8');
  res.writeHead(status, {
    'Content-Type': 'text/html; charset=utf-8',
    'Content-Length': body.length,
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
    'Referrer-Policy': 'no-referrer',
    'Content-Security-Policy':
      "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src data:; form-action 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'",
    ...extra,
  });
  if (req.method === 'HEAD') {
    res.end();
    return;
  }
  res.end(body);
}

/**
 * @param {import('node:http').IncomingMessage} req
 * @param {import('node:http').ServerResponse} res
 * @param {number} status
 * @param {unknown} payload
 */
function sendJson(req, res, status, payload) {
  const body = Buffer.from(JSON.stringify(payload), 'utf8');
  res.writeHead(status, {
    'Content-Type': 'application/json; charset=utf-8',
    'Content-Length': body.length,
    'Cache-Control': 'no-store',
    'X-Content-Type-Options': 'nosniff',
  });
  if (req.method === 'HEAD') {
    res.end();
    return;
  }
  res.end(body);
}

/**
 * @param {import('node:http').ServerResponse} res
 * @param {string} location
 */
function redirect(res, location) {
  res.writeHead(303, { Location: location, 'Cache-Control': 'no-store' });
  res.end();
}

/**
 * @param {import('node:http').IncomingMessage} req
 * @param {number} limit
 * @returns {Promise<Buffer>}
 */
function readBody(req, limit = MAX_BODY_BYTES) {
  return new Promise((resolve, reject) => {
    /** @type {Buffer[]} */
    const chunks = [];
    let size = 0;
    req.on('data', (chunk) => {
      size += chunk.length;
      if (size > limit) {
        reject(new Error('بدنهٔ درخواست بیش از حد بزرگ است.'));
        req.destroy();
        return;
      }
      chunks.push(chunk);
    });
    req.on('end', () => resolve(Buffer.concat(chunks)));
    req.on('error', reject);
  });
}

/**
 * @param {Buffer} buffer
 * @returns {Record<string,string>}
 */
function parseForm(buffer) {
  const params = new URLSearchParams(buffer.toString('utf8'));
  /** @type {Record<string,string>} */
  const output = {};
  for (const [key, value] of params.entries()) output[key] = value;
  return output;
}

/**
 * @param {import('node:http').IncomingMessage} req
 * @param {number} port
 * @returns {boolean}
 */
function sameOrigin(req, port) {
  const origin = req.headers.origin;
  if (!origin) return true;
  const allowed = new Set([`http://127.0.0.1:${port}`, `http://localhost:${port}`]);
  return allowed.has(String(origin));
}

/**
 * @param {NormalizedLicense} license
 * @returns {{ok:true, envelope:any, bytes:Buffer, payload:any} | {ok:false, missing:string[]}}
 */
function signLicenseRecord(license) {
  const signable = signablePayload(license);
  if (!signable.ok) return { ok: false, missing: signable.missing };
  const envelope = buildEnvelope(signable.bytes, state.keys.privateKey);
  return { ok: true, envelope, bytes: serializeEnvelope(envelope), payload: signable.payload };
}

/**
 * @param {string} licenseId
 * @returns {Promise<{ok:true, license:NormalizedLicense, endpoint:string} | {ok:false, api:ApiResult|null, reason:string}>}
 */
async function loadLicense(licenseId) {
  // بک‌اند فعلی GET تک‌مجوز ندارد؛ فهرست با سقف بالا خوانده و ردیف پیدا می‌شود.
  const list = await tryCandidates('GET', EP.list, { timeoutMs: ACTION_TIMEOUT_MS });
  if (list.ok) {
    const items = extractLicenseArray(list.data);
    const found = items?.find((item) => item.licenseId === licenseId) ?? null;
    if (found) return { ok: true, license: found, endpoint: list.endpoint ?? '' };
    return { ok: false, api: list, reason: 'این شناسهٔ مجوز در فهرست API پیدا نشد.' };
  }
  return { ok: false, api: list, reason: 'خواندن مجوز از API ممکن نشد.' };
}

/**
 * صفحهٔ عمومی با نشان وضعیت API.
 * @param {import('node:http').IncomingMessage} req
 * @param {import('node:http').ServerResponse} res
 * @param {{active:string, title:string, body:string, status?:number}} page
 */
async function sendPage(req, res, page) {
  const probe = await probeApi();
  sendHtml(req, res, page.status ?? 200, layout({ active: page.active, title: page.title, probe, body: page.body }));
}

/**
 * @param {Record<string,string>} form
 * @returns {{ok:true, body:any, expiresAt:string} | {ok:false, error:string}}
 */
function buildIssueRequest(form) {
  const orgId = asString(form.orgId);
  if (!orgId) return { ok: false, error: 'شناسهٔ سازمان الزامی است.' };
  if (!looksLikeUuid(orgId)) {
    return { ok: false, error: 'شناسهٔ سازمان باید UUID باشد (مثل 00000000-0000-4000-8000-000000000000).' };
  }
  const presetCode = asString(form.planCode) || 'Demo24h';
  const preset = PLAN_PRESETS.find((item) => item.code === presetCode);
  if (!preset) {
    return { ok: false, error: `طرح «${presetCode}» در فهرست طرح‌های کنسول نیست.` };
  }
  // «سفارشی» کد طرح نیست؛ API فقط پنج کد واقعی را می‌شناسد.
  const planCode = preset.custom ? asString(form.basePlanCode) || 'Lab1y' : preset.code;
  if (!PLAN_CODES.has(planCode)) {
    return { ok: false, error: `کد طرح پایه «${planCode}» معتبر نیست.` };
  }

  const rawSeats = asString(form.seats);
  const seatsNumber = rawSeats === '' ? (preset.custom ? 0 : preset.seats) : Number(rawSeats);
  if (!Number.isFinite(seatsNumber) || seatsNumber < 0 || seatsNumber > 100000 || Math.floor(seatsNumber) !== seatsNumber) {
    return { ok: false, error: 'تعداد صندلی باید عدد صحیح بین ۰ تا ۱۰۰٬۰۰۰ باشد.' };
  }
  // ۰ در رابط = بدون محدودیت؛ API برای «بدون محدودیت» مقدار null می‌خواهد.
  const seats = seatsNumber === 0 ? null : seatsNumber;

  const deviceId = asString(form.deviceId);
  const notes = asString(form.notes).slice(0, 500);
  const now = new Date();

  let expiresAtUtc;
  if (preset.custom) {
    const raw = asString(form.customExpires);
    if (!raw) return { ok: false, error: 'برای طرح سفارشی، تاریخ و ساعت پایان را انتخاب کن.' };
    const parsed = new Date(raw);
    if (Number.isNaN(parsed.getTime())) {
      return { ok: false, error: 'تاریخ پایان خوانده نشد. از انتخابگر تاریخ استفاده کن.' };
    }
    if (parsed.getTime() <= now.getTime()) {
      return { ok: false, error: 'تاریخ پایان باید بعد از الان باشد.' };
    }
    expiresAtUtc = parsed.toISOString();
  } else {
    expiresAtUtc = new Date(now.getTime() + preset.hours * 3600 * 1000).toISOString();
  }

  // دقیقاً همان DTO بک‌اند (IssueLicenseRequestDto).
  const body = {
    orgId,
    planCode,
    deviceId: deviceId === '' ? null : deviceId,
    seats,
    notes,
    expiresAtUtc,
  };
  return { ok: true, body, expiresAt: expiresAtUtc };
}

/**
 * @param {import('node:http').IncomingMessage} req
 * @param {import('node:http').ServerResponse} res
 * @param {number} port
 */
async function handleRequest(req, res, port) {
  const url = new URL(req.url ?? '/', `http://127.0.0.1:${port}`);
  const method = req.method ?? 'GET';
  const pathname = url.pathname;

  if (method === 'GET' || method === 'HEAD') {
    if (pathname === '/favicon.ico') {
      res.writeHead(204, { 'Cache-Control': 'no-store' });
      res.end();
      return;
    }
    if (pathname === '/healthz') {
      res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store' });
      res.end('ok');
      return;
    }
    if (pathname === '/' || pathname === '/issue') {
      const probe = await probeApi();
      await sendPage(req, res, {
        active: 'issue',
        title: 'ایجاد مجوز',
        body: issuePageBody(probe),
      });
      return;
    }
    if (pathname === '/licenses') {
      const probe = await probeApi();
      const body = await licensesPageBody(probe, {
        flash: asString(url.searchParams.get('flash')) || undefined,
        issuedId: asString(url.searchParams.get('id')) || undefined,
      });
      await sendPage(req, res, { active: 'licenses', title: 'فهرست مجوزها', body });
      return;
    }
    if (pathname === '/sessions') {
      const probe = await probeApi();
      const body = await sessionsPageBody(probe);
      await sendPage(req, res, { active: 'sessions', title: 'چه کسی داخل است', body });
      return;
    }
    if (pathname === '/keys') {
      const probe = await probeApi();
      await sendPage(req, res, {
        active: 'keys',
        title: 'کلیدها',
        body: keysPageBody(probe, { flash: asString(url.searchParams.get('flash')) || undefined }),
      });
      return;
    }
    if (pathname === '/verify') {
      const probe = await probeApi();
      await sendPage(req, res, { active: 'verify', title: 'بررسی فایل .lic', body: verifyPageBody(probe) });
      return;
    }
    const downloadMatch = pathname.match(/^\/console\/licenses\/([^/]+)\/license\.lic$/);
    if (downloadMatch) {
      const licenseId = decodeURIComponent(downloadMatch[1]);
      const loaded = await loadLicense(licenseId);
      if (!loaded.ok) {
        const probe = await probeApi();
        const body = `${loaded.api ? apiFailureHtml(loaded.api) : ''}${errorCard(
          'فایل .lic ساخته نشد',
          loaded.reason,
          {
            bullets: [
              'فایل فقط از رکورد واقعی API امضا می‌شود؛ کنسول داده نمی‌سازد.',
              'اگر API فیلدهای لازم (features، seats، issuedAt، expiresAt) را برنگرداند، امضا ممکن نیست.',
            ],
            back: '/licenses',
            backLabel: 'بازگشت به فهرست',
          },
        )}`;
        sendHtml(req, res, 404, layout({ active: 'licenses', title: 'فایل ساخته نشد', probe, body }));
        return;
      }
      const signed = signLicenseRecord(loaded.license);
      if (!signed.ok) {
        const probe = await probeApi();
        const body = errorCard(
          'این رکورد برای امضا کامل نیست',
          'فیلدهای لازم در پاسخ API نبود؛ کنسول مقدار جایگزین نمی‌سازد.',
          {
            bullets: [`فیلدهای غایب: ${signed.missing.join(', ')}`, 'پاسخ API را کامل کن و دوباره تلاش کن.'],
            back: '/licenses',
            backLabel: 'بازگشت به فهرست',
          },
        );
        sendHtml(req, res, 409, layout({ active: 'licenses', title: 'فایل ساخته نشد', probe, body }));
        return;
      }
      const safeName = (value) => String(value ?? '').replace(/[^A-Za-z0-9._-]+/g, '-').slice(0, 48);
      const fileName = `morvariz-${safeName(loaded.license.planCode) || 'license'}-${safeName(
        licenseId.slice(0, 8),
      )}.lic`;
      res.writeHead(200, {
        'Content-Type': 'application/json; charset=utf-8',
        'Content-Length': signed.bytes.length,
        'Content-Disposition': `attachment; filename="${fileName}"`,
        'Cache-Control': 'no-store',
        'X-Content-Type-Options': 'nosniff',
      });
      res.end(signed.bytes);
      return;
    }
    sendHtml(req, res, 404, layout({
      active: '',
      title: 'پیدا نشد',
      probe: await probeApi(),
      body: errorCard('این صفحه وجود ندارد', 'مسیر خواسته‌شده در کنسول تعریف نشده است.', {
        back: '/',
        backLabel: 'بازگشت به ایجاد مجوز',
      }),
    }));
    return;
  }

  if (method === 'POST') {
    if (!sameOrigin(req, port)) {
      sendJson(req, res, 403, { ok: false, error: 'درخواست از مبدأ ناشناخته رد شد.' });
      return;
    }
    const contentType = String(req.headers['content-type'] ?? '');
    let buffer;
    try {
      buffer = await readBody(req);
    } catch (error) {
      sendJson(req, res, 413, { ok: false, error: error.message });
      return;
    }

    if (pathname === '/api/verify') {
      let input;
      try {
        input = JSON.parse(buffer.toString('utf8') || '{}');
      } catch {
        sendJson(req, res, 400, { ok: false, error: 'بدنهٔ JSON معتبر نیست.' });
        return;
      }
      const fileText = typeof input?.file === 'string' ? input.file : '';
      if (!fileText.trim()) {
        sendJson(req, res, 400, { ok: false, error: 'محتوای فایل خالی است.' });
        return;
      }
      let publicKeyObject;
      let keyLabel;
      try {
        if (asString(input?.publicKey)) {
          const parsed = parsePublicKeyInput(input.publicKey);
          publicKeyObject = parsed.publicKey;
          keyLabel = parsed.source;
        } else {
          if (!state.keys) throw new Error('کلید محلی بارگذاری نشده است.');
          publicKeyObject = state.keys.publicKey;
          keyLabel = 'کلید همین کنسول';
        }
      } catch (error) {
        sendJson(req, res, 400, { ok: false, error: `کلید عمومی خوانده نشد: ${error.message}` });
        return;
      }
      const verified = verifyLicenseText(fileText, publicKeyObject);
      const payload = verified.payload ?? {};
      sendJson(req, res, 200, {
        ok: verified.ok,
        error: verified.error,
        keyLabel,
        checks: verified.checks,
        state: verified.state,
        payload: verified.payload
          ? {
              licenseId: payload.licenseId ?? null,
              orgId: payload.orgId ?? null,
              deviceId: payload.deviceId ?? null,
              planCode: payload.planCode ?? null,
              seats: payload.seats ?? null,
              features: Array.isArray(payload.features) ? payload.features : null,
              issuedAt: payload.issuedAt ?? null,
              expiresAt: payload.expiresAt ?? null,
            }
          : null,
      });
      return;
    }

    if (contentType.includes('application/x-www-form-urlencoded')) {
      const form = parseForm(buffer);

      if (pathname === '/console/issue') {
        const built = buildIssueRequest(form);
        if (!built.ok) {
          const probe = await probeApi();
          sendHtml(req, res, 400, layout({
            active: 'issue',
            title: 'ایجاد مجوز',
            probe,
            body: issuePageBody(probe, { values: form, error: built.error }),
          }));
          return;
        }
        const created = await tryCandidates('POST', EP.create, {
          body: built.body,
          timeoutMs: ACTION_TIMEOUT_MS,
        });
        if (!created.ok) {
          const probe = await probeApi();
          sendHtml(req, res, created.kind === 'unauthorized' ? 403 : 502, layout({
            active: 'issue',
            title: 'ایجاد مجوز',
            probe,
            body: issuePageBody(probe, {
              values: form,
              error:
                created.kind === 'not-implemented'
                  ? 'API هیچ مسیر ساخت مجوزی ندارد؛ این بخش در بک‌اند ساخته نشده است.'
                  : 'API مجوز را نساخت. پیام دقیق پایین آمده است.',
              errorDetail: created,
            }),
          }));
          return;
        }
        const license = normalizeLicense(created.data);
        if (!license || !license.licenseId) {
          const probe = await probeApi();
          sendHtml(req, res, 502, layout({
            active: 'issue',
            title: 'ایجاد مجوز',
            probe,
            body: issuePageBody(probe, {
              values: form,
              error:
                'API پاسخ موفق داد ولی شناسهٔ مجوز را برنگرداند؛ بدون شناسه نه دانلود .lic ممکن است نه تمدید/لغو.',
            }),
          }));
          return;
        }
        okLine(`مجوز ساخته شد: ${license.licenseId} — سازمان ${built.body.orgId}`);
        redirect(res, `/licenses?flash=issued&id=${encodeURIComponent(license.licenseId)}`);
        return;
      }

      if (pathname === '/console/renew') {
        const licenseId = asString(form.licenseId);
        const days = toNumber(form.days, NaN);
        const probe = await probeApi();
        if (!licenseId || !Number.isFinite(days) || days < 1 || days > 3650) {
          sendHtml(req, res, 400, layout({
            active: 'licenses',
            title: 'تمدید',
            probe,
            body: errorCard('درخواست تمدید ناقص است', 'شناسهٔ مجوز و مدت تمدید (۱ تا ۳۶۵۰ روز) لازم است.', {
              back: '/licenses',
              backLabel: 'بازگشت به فهرست',
            }),
          }));
          return;
        }
        const current = await loadLicense(licenseId);
        if (!current.ok || !current.license.expiresAt) {
          sendHtml(req, res, 502, layout({
            active: 'licenses',
            title: 'تمدید',
            probe,
            body: `${current.api ? apiFailureHtml(current.api) : ''}${errorCard(
              'تمدید انجام نشد',
              'برای محاسبهٔ تاریخ جدید باید انقضای فعلی را از API بخوانم؛ این خواندن ممکن نشد.',
              {
                bullets: [
                  current.reason ?? 'خواندن رکورد مجوز ناموفق بود.',
                  'هیچ تغییری در مجوز ثبت نشد.',
                ],
                back: '/licenses',
                backLabel: 'بازگشت به فهرست',
              },
            )}`,
          }));
          return;
        }
        const currentExpiry = new Date(current.license.expiresAt).getTime();
        const base = Math.max(Date.now(), currentExpiry);
        const expiresAtUtc = new Date(base + days * 86400 * 1000).toISOString();
        const renewed = await tryCandidates('POST', EP.renew(licenseId), {
          // دقیقاً DTO بک‌اند: فقط تاریخ جدید (و در صورت نیاز صندلی/یادداشت).
          body: { expiresAtUtc },
          timeoutMs: ACTION_TIMEOUT_MS,
        });
        if (!renewed.ok) {
          sendHtml(req, res, 502, layout({
            active: 'licenses',
            title: 'تمدید',
            probe,
            body: `${apiFailureHtml(renewed)}${errorCard('تمدید ثبت نشد', 'API درخواست تمدید را نپذیرفت.', {
              back: '/licenses',
              backLabel: 'بازگشت به فهرست',
            })}`,
          }));
          return;
        }
        okLine(`تمدید ثبت شد: ${licenseId} (+${days} روز)`);
        redirect(res, '/licenses?flash=renewed');
        return;
      }

      if (pathname === '/console/revoke') {
        const licenseId = asString(form.licenseId);
        const confirm = asString(form.confirm);
        const reason = asString(form.reason).slice(0, 200) || 'لغو توسط اپراتور';
        const probe = await probeApi();
        if (!licenseId) {
          sendHtml(req, res, 400, layout({
            active: 'licenses',
            title: 'لغو',
            probe,
            body: errorCard('شناسهٔ مجوز نیامد', 'درخواست لغو بدون شناسه معتبر نیست.', {
              back: '/licenses',
              backLabel: 'بازگشت به فهرست',
            }),
          }));
          return;
        }
        if (confirm !== CONFIRM_REVOKE) {
          sendHtml(req, res, 400, layout({
            active: 'licenses',
            title: 'لغو',
            probe,
            body: errorCard('تأیید لغو ناقص است', `برای لغو باید دقیقاً واژهٔ «${CONFIRM_REVOKE}» را تایپ کنی.`, {
              back: '/licenses',
              backLabel: 'بازگشت به فهرست (هیچ چیزی لغو نشد)',
            }),
          }));
          return;
        }
        const revoked = await tryCandidates('POST', EP.revoke(licenseId), {
          body: { reason },
          timeoutMs: ACTION_TIMEOUT_MS,
        });
        if (!revoked.ok) {
          sendHtml(req, res, 502, layout({
            active: 'licenses',
            title: 'لغو',
            probe,
            body: `${apiFailureHtml(revoked)}${errorCard('لغو ثبت نشد', 'API درخواست لغو را نپذیرفت.', {
              back: '/licenses',
              backLabel: 'بازگشت به فهرست',
            })}`,
          }));
          return;
        }
        okLine(`لغو ثبت شد: ${licenseId} — ${reason}`);
        redirect(res, '/licenses?flash=revoked');
        return;
      }

      if (pathname === '/console/rotate') {
        const confirm = asString(form.confirm);
        const probe = await probeApi();
        if (confirm !== CONFIRM_ROTATE) {
          sendHtml(req, res, 400, layout({
            active: 'keys',
            title: 'چرخش کلید',
            probe,
            body: errorCard('تأیید چرخش ناقص است', `برای چرخش باید دقیقاً واژهٔ «${CONFIRM_ROTATE}» را تایپ کنی. کلید عوض نشد.`, {
              back: '/keys',
              backLabel: 'بازگشت به کلیدها',
            }),
          }));
          return;
        }
        try {
          state.keys = openKeyStore({ create: true, rotate: true });
          okLine(`کلید چرخید. کلید عمومی جدید (SPKI base64): ${state.keys.spkiBase64}`);
          redirect(res, '/keys?flash=rotated');
        } catch (error) {
          sendHtml(req, res, 500, layout({
            active: 'keys',
            title: 'چرخش کلید',
            probe,
            body: errorCard('چرخش کلید انجام نشد', error.message, {
              bullets: ['کلید فعلی دست‌نخورده مانده است.'],
              back: '/keys',
              backLabel: 'بازگشت به کلیدها',
            }),
          }));
        }
        return;
      }
    }

    sendJson(req, res, 404, { ok: false, error: 'مسیر POST وجود ندارد.' });
    return;
  }

  sendJson(req, res, 405, { ok: false, error: 'متد مجاز نیست.' });
}

// ---------------------------------------------------------------------------
// ۸) اسکریپت سمت مرورگر
// ---------------------------------------------------------------------------

const CLIENT_SCRIPT = `
(function () {
  "use strict";
  var NF = new Intl.NumberFormat("fa-IR");
  function n(value) { return NF.format(value); }
  function pad(value) { return value < 10 ? "0" + value : String(value); }
  function remainingText(ms) {
    if (!isFinite(ms)) return "—";
    if (ms <= 0) return "منقضی شده";
    var s = Math.floor(ms / 1000);
    var d = Math.floor(s / 86400); s -= d * 86400;
    var h = Math.floor(s / 3600); s -= h * 3600;
    var m = Math.floor(s / 60); s -= m * 60;
    var parts = [];
    if (d > 0) parts.push(n(d) + " روز");
    if (h > 0) parts.push(n(h) + " ساعت");
    if (d === 0) parts.push(n(m) + " دقیقه");
    if (d === 0 && h === 0) parts.push(n(s) + " ثانیه");
    return parts.join(" و ");
  }
  function fmt(iso) {
    var date = new Date(iso);
    if (isNaN(date.getTime())) return "—";
    try {
      return new Intl.DateTimeFormat("fa-IR", {
        timeZone: "Asia/Tehran", dateStyle: "medium", timeStyle: "short"
      }).format(date);
    } catch (error) { return date.toISOString(); }
  }
  function tick() {
    var now = Date.now();
    document.querySelectorAll("[data-countdown]").forEach(function (el) {
      var iso = el.getAttribute("data-expires");
      if (!iso) { el.textContent = "—"; return; }
      var target = new Date(iso).getTime();
      el.textContent = isNaN(target) ? "—" : remainingText(target - now);
    });
    document.querySelectorAll("[data-state-badge]").forEach(function (el) {
      if (el.getAttribute("data-revoked") === "1") return;
      var iso = el.getAttribute("data-expires");
      if (!iso) return;
      var target = new Date(iso).getTime();
      if (isNaN(target)) return;
      if (target <= now) {
        el.textContent = "منقضی";
        el.className = "badge bad";
      }
    });
  }
  tick();
  window.setInterval(tick, 1000);

  var form = document.getElementById("issue-form");
  if (form) {
    var plan = document.getElementById("planCode");
    var seats = document.getElementById("seats");
    var customWrap = document.getElementById("custom-wrap");
    var baseWrap = document.getElementById("base-plan-wrap");
    var customInput = document.getElementById("custom-expires");
    var deviceInput = document.getElementById("deviceId");
    var outExpiry = document.getElementById("preview-expiry");
    var outLeft = document.getElementById("preview-left");
    var outDevice = document.getElementById("preview-device");
    function currentPreset() {
      if (!plan) return null;
      return plan.options[plan.selectedIndex] || null;
    }
    function recompute() {
      var option = currentPreset();
      if (!option) return;
      if (outDevice) {
        var bound = deviceInput && deviceInput.value.trim() ? deviceInput.value.trim() : "";
        outDevice.textContent = bound
          ? "به دستگاه «" + bound + "» بسته می‌شود"
          : "بدون اتصال به دستگاه — نصب واقعی می‌تواند رد کند";
        outDevice.className = bound ? "" : "muted";
      }
      var isCustom = option.getAttribute("data-custom") === "1";
      if (customWrap) customWrap.hidden = !isCustom;
      if (baseWrap) baseWrap.hidden = !isCustom;
      var target = null;
      if (isCustom) {
        if (customInput && customInput.value) target = new Date(customInput.value).getTime();
      } else {
        target = Date.now() + Number(option.getAttribute("data-hours") || "0") * 3600000;
      }
      if (target === null || !isFinite(target)) {
        if (outExpiry) outExpiry.textContent = "—";
        if (outLeft) outLeft.textContent = "تاریخ پایان را انتخاب کن";
        return;
      }
      if (outExpiry) outExpiry.textContent = fmt(new Date(target).toISOString());
      if (outLeft) outLeft.textContent = remainingText(target - Date.now());
    }
    if (plan) {
      plan.addEventListener("change", function () {
        var option = currentPreset();
        if (option && option.getAttribute("data-custom") !== "1" && seats) {
          seats.value = option.getAttribute("data-seats") || seats.value;
        }
        recompute();
      });
    }
    if (customInput) customInput.addEventListener("input", recompute);
    if (deviceInput) deviceInput.addEventListener("input", recompute);
    recompute();
    window.setInterval(recompute, 30000);
  }

  document.querySelectorAll("form").forEach(function (formEl) {
    var input = formEl.querySelector("[data-confirm-word]");
    if (!input) return;
    var button = formEl.querySelector('button[type="submit"]');
    if (!button) return;
    var word = input.getAttribute("data-confirm-word");
    function refresh() { button.disabled = input.value.trim() !== word; }
    input.addEventListener("input", refresh);
    refresh();
  });

  function copyText(text, label) {
    var done = function (ok) {
      document.querySelectorAll("[data-copy-status]").forEach(function (el) {
        el.textContent = ok ? "کپی شد." : "کپی نشد؛ دستی انتخاب و کپی کن.";
        el.className = "status-text " + (ok ? "ok" : "bad");
      });
    };
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(function () { done(true); }, function () { done(false); });
      return;
    }
    try {
      var area = document.createElement("textarea");
      area.value = text;
      document.body.appendChild(area);
      area.select();
      var ok = document.execCommand("copy");
      document.body.removeChild(area);
      done(ok);
    } catch (error) { done(false); }
  }
  document.querySelectorAll("[data-copy-target]").forEach(function (button) {
    button.addEventListener("click", function () {
      var target = document.getElementById(button.getAttribute("data-copy-target"));
      if (target) copyText(target.value, "public");
    });
  });
  document.querySelectorAll("[data-copy-text]").forEach(function (button) {
    button.addEventListener("click", function () {
      copyText(button.getAttribute("data-copy-text") || "", "text");
    });
  });

  var verifyForm = document.getElementById("verify-form");
  if (verifyForm) {
    var fileInput = document.getElementById("verify-file");
    var textArea = document.getElementById("verify-text");
    var keyInput = document.getElementById("verify-key");
    var statusEl = document.getElementById("verify-status");
    var resultEl = document.getElementById("verify-result");
    if (fileInput && textArea) {
      fileInput.addEventListener("change", function () {
        var file = fileInput.files && fileInput.files[0];
        if (!file) return;
        var reader = new FileReader();
        reader.onload = function () {
          textArea.value = String(reader.result || "");
          if (statusEl) { statusEl.textContent = "فایل خوانده شد: " + file.name; statusEl.className = "status-text ok"; }
        };
        reader.onerror = function () {
          if (statusEl) { statusEl.textContent = "خواندن فایل ممکن نشد."; statusEl.className = "status-text bad"; }
        };
        reader.readAsText(file);
      });
    }
    verifyForm.addEventListener("submit", function (event) {
      event.preventDefault();
      if (!textArea || !resultEl) return;
      var text = textArea.value.trim();
      if (!text) {
        if (statusEl) { statusEl.textContent = "اول محتوای فایل .lic را بده."; statusEl.className = "status-text bad"; }
        return;
      }
      if (statusEl) { statusEl.textContent = "در حال بررسی…"; statusEl.className = "status-text"; }
      resultEl.textContent = "";
      fetch("/api/verify", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ file: text, publicKey: keyInput ? keyInput.value : "" })
      })
        .then(function (response) { return response.json(); })
        .then(function (data) {
          if (statusEl) {
            statusEl.textContent = data.ok ? "امضا معتبر است." : "بررسی ناموفق: " + (data.error || "دلیل نامشخص");
            statusEl.className = "status-text " + (data.ok ? "ok" : "bad");
          }
          renderVerify(data);
        })
        .catch(function (error) {
          if (statusEl) { statusEl.textContent = "خطای شبکه: " + error.message; statusEl.className = "status-text bad"; }
        });
    });
    function row(label, value) {
      var div = document.createElement("div");
      div.className = "row";
      var key = document.createElement("span");
      key.className = "key";
      key.textContent = label;
      var val = document.createElement("span");
      val.textContent = value === null || value === undefined || value === "" ? "—" : String(value);
      div.appendChild(key);
      div.appendChild(val);
      return div;
    }
    function renderVerify(data) {
      if (!resultEl) return;
      resultEl.textContent = "";
      var card = document.createElement("div");
      card.className = "card";
      var title = document.createElement("h3");
      title.textContent = data.ok ? "این فایل معتبر است" : "این فایل معتبر نیست";
      card.appendChild(title);
      var keyNote = document.createElement("p");
      keyNote.className = "small muted";
      keyNote.textContent = "کلید بررسی: " + (data.keyLabel || "—");
      card.appendChild(keyNote);

      if (data.payload) {
        var preview = document.createElement("div");
        preview.className = "preview";
        var payload = data.payload;
        preview.appendChild(row("شناسهٔ مجوز", payload.licenseId));
        preview.appendChild(row("سازمان", payload.orgId));
        preview.appendChild(row("طرح", payload.planCode));
        preview.appendChild(row("صندلی", payload.seats === null || payload.seats === 0 ? "بدون محدودیت" : payload.seats));
        preview.appendChild(row("دستگاه", payload.deviceId || "هر دستگاه"));
        preview.appendChild(row("ویژگی‌ها", (payload.features || []).join(", ")));
        preview.appendChild(row("صادر", fmt(payload.issuedAt)));
        preview.appendChild(row("انقضا", fmt(payload.expiresAt)));
        if (data.state) preview.appendChild(row("وضعیت", data.state.label));
        card.appendChild(preview);
      }

      var list = document.createElement("ul");
      list.className = "checklist";
      (data.checks || []).forEach(function (check) {
        var li = document.createElement("li");
        li.className = "check " + (check.ok ? "ok" : check.level || "error");
        var mark = document.createElement("span");
        mark.className = "mark2";
        mark.textContent = check.ok ? "✓" : (check.level === "warn" ? "!" : "×");
        var body = document.createElement("div");
        var label = document.createElement("div");
        label.className = "label";
        label.textContent = check.label;
        var detail = document.createElement("div");
        detail.className = "detail";
        detail.textContent = check.detail;
        body.appendChild(label);
        body.appendChild(detail);
        li.appendChild(mark);
        li.appendChild(body);
        list.appendChild(li);
      });
      card.appendChild(list);
      resultEl.appendChild(card);
    }
  }
})();
`;

// ---------------------------------------------------------------------------
// ۹) راه‌اندازی و خط فرمان
// ---------------------------------------------------------------------------

/**
 * @param {string} url
 */
function openBrowser(url) {
  try {
    const command = process.platform === 'win32' ? 'cmd' : process.platform === 'darwin' ? 'open' : 'xdg-open';
    const args = process.platform === 'win32' ? ['/c', 'start', '', url] : [url];
    const child = spawn(command, args, { detached: true, stdio: 'ignore', windowsHide: true });
    child.unref();
  } catch (error) {
    warnLine(`باز کردن مرورگر ممکن نشد: ${error.message}`);
    infoLine(`خودت این آدرس را باز کن: ${url}`);
  }
}

/**
 * @param {number} port
 * @returns {Promise<import('node:http').Server>}
 */
function startServer(port) {
  const server = createServer((req, res) => {
    handleRequest(req, res, port).catch((error) => {
      badLine(`خطای پیش‌بینی‌نشده در درخواست ${req.method} ${req.url}: ${error.message}`);
      if (res.headersSent) {
        try {
          res.end();
        } catch {
          /* پاسخ قبلاً بسته شده */
        }
        return;
      }
      const probe = state.probe.value ?? null;
      const body = errorCard('خطای داخلی کنسول', error.message, {
        bullets: ['اگر تکرار شد، کنسول را ببند و دوباره اجرا کن.', 'هیچ داده‌ای از این خطا به API فرستاده نشد.'],
        back: '/',
        backLabel: 'بازگشت',
      });
      try {
        sendHtml(req, res, 500, layout({ active: '', title: 'خطای داخلی', probe, body }));
      } catch {
        try {
          res.writeHead(500, { 'Content-Type': 'text/plain; charset=utf-8' });
          res.end('internal error');
        } catch {
          /* دیگر کاری نمی‌شود کرد */
        }
      }
    });
  });
  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', () => resolve(server));
  });
}

/**
 * @param {string[]} argv
 * @returns {{flags: Record<string, string|boolean>, rest: string[]}}
 */
function parseArgs(argv) {
  /** @type {Record<string, string|boolean>} */
  const flags = {};
  /** @type {string[]} */
  const rest = [];
  for (let index = 0; index < argv.length; index += 1) {
    const token = argv[index];
    if (token.startsWith('--')) {
      const eq = token.indexOf('=');
      if (eq !== -1) {
        flags[token.slice(2, eq)] = token.slice(eq + 1);
      } else {
        const next = argv[index + 1];
        if (next !== undefined && !next.startsWith('--')) {
          flags[token.slice(2)] = next;
          index += 1;
        } else {
          flags[token.slice(2)] = true;
        }
      }
    } else {
      rest.push(token);
    }
  }
  return { flags, rest };
}

function printUsage() {
  say('کنسول مجوز مورواریز — بدون وابستگی npm');
  say('');
  say('  node console.mjs                     رابط وب روی 127.0.0.1:7788');
  say('  node console.mjs --port=7789         پورت دیگر');
  say('  node console.mjs --open              باز کردن مرورگر بعد از بالا آمدن');
  say('  node console.mjs --verify <file.lic> بررسی امضا و چاپ مجوز');
  say('  node console.mjs --verify <file> --public-key=<base64|PEM|path>');
  say('  node console.mjs --print-key         کلید عمومی و خط پیکربندی');
  say('  node console.mjs --selftest          آزمون رفت‌وبرگشت امضا (بدون نوشتن)');
  say('');
  say('متغیرهای محیطی:');
  say('  MORVARIZ_API_URL          پیش‌فرض http://127.0.0.1:5199/api/v1');
  say('  MORVARIZ_OPERATOR_TOKEN   لازم برای تماس با API؛ هرگز چاپ نمی‌شود');
  say('  MORVARIZ_CONSOLE_PORT     همان --port');
  say('');
}

/**
 * @param {string} file
 * @param {string|undefined} publicKeyInput
 * @returns {number}
 */
function verifyCli(file, publicKeyInput) {
  headLine('بررسی فایل .lic');
  const target = path.isAbsolute(file) ? file : path.resolve(process.cwd(), file);
  if (!fs.existsSync(target)) {
    badLine(`فایل پیدا نشد: ${target}`);
    return 1;
  }
  let publicKeyObject;
  try {
    if (publicKeyInput) {
      publicKeyObject = parsePublicKeyInput(publicKeyInput).publicKey;
      infoLine('کلید از ورودی --public-key خوانده شد.');
    } else {
      const keys = openKeyStore({ create: false });
      if (!keys) {
        badLine('کلید محلی وجود ندارد. با --public-key=<base64|PEM|path> کلید بده.');
        return 1;
      }
      publicKeyObject = keys.publicKey;
      infoLine(`کلید محلی: ${keys.publicPath}`);
    }
  } catch (error) {
    badLine(`کلید عمومی خوانده نشد: ${error.message}`);
    return 1;
  }
  const text = fs.readFileSync(target, 'utf8');
  const result = verifyLicenseText(text, publicKeyObject);
  for (const check of result.checks) {
    const marker = check.ok ? '[OK]' : check.level === 'warn' ? '[!] ' : '[X] ';
    say(`${marker} ${check.label}: ${check.detail}`);
  }
  if (!result.payload) {
    badLine(result.error ?? 'پِیلود خوانده نشد.');
    return 1;
  }
  const payload = result.payload;
  headLine('محتوای مجوز');
  say(`شناسهٔ مجوز : ${payload.licenseId ?? '—'}`);
  say(`سازمان      : ${payload.orgId ?? '—'}`);
  say(`طرح         : ${payload.planCode ?? '—'}`);
  say(`صندلی       : ${payload.seats === null || payload.seats === 0 ? 'بدون محدودیت' : String(payload.seats)}`);
  say(`دستگاه      : ${payload.deviceId ?? 'هر دستگاه'}`);
  say(`ویژگی‌ها     : ${Array.isArray(payload.features) ? payload.features.join(', ') : '—'}`);
  say(`صادر        : ${faDate(payload.issuedAt)}  (${payload.issuedAt ?? '—'})`);
  say(`انقضا       : ${faDate(payload.expiresAt)}  (${payload.expiresAt ?? '—'})`);
  say(`مانده       : ${remainingFromIso(payload.expiresAt)}`);
  if (!result.ok) {
    badLine('این فایل قابل اتکا نیست.');
    return 1;
  }
  okLine('امضا معتبر است و فیلدهای لازم کامل‌اند.');
  return 0;
}

/**
 * آزمون رفت‌وبرگشت canonical + امضا، کاملاً در حافظه.
 * @returns {number}
 */
function selfTest() {
  headLine('آزمون خودکار امضا');
  const { privateKey, publicKey } = generateP256KeyPair();
  const signable = signablePayload({
    licenseId: '5f1c1c2e-9d1a-4c3e-8a4b-1f2e3d4c5b6a',
    orgId: '0b8f7f5e-1c2d-4e3f-9a8b-7c6d5e4f3a2b',
    deviceId: null,
    planCode: 'Demo24h',
    seats: 3,
    features: ['core'],
    issuedAt: '2026-11-25T08:00:00.000Z',
    expiresAt: '2026-11-26T08:00:00.000Z',
  });
  if (!signable.ok) {
    badLine(`ساخت پِیلود ممکن نشد: ${signable.missing.join(', ')}`);
    return 1;
  }
  const envelope = buildEnvelope(signable.bytes, privateKey);
  const bytes = serializeEnvelope(envelope);
  const verified = verifyLicenseText(bytes.toString('utf8'), publicKey);
  say('پِیلود کانونیک:');
  say(signable.canonical);
  say('');
  say('پاکت .lic:');
  say(bytes.toString('utf8'));
  say('');
  if (!verified.ok) {
    badLine(`بازبینی ناموفق: ${verified.error}`);
    return 1;
  }
  const check = verified.checks.find((item) => item.label === 'امضا');
  if (!check || !check.ok) {
    badLine('امضا معتبر نیست.');
    return 1;
  }
  okLine('پِیلود کانونیک است، امضا درست است و فیلدها کامل‌اند.');
  infoLine(`الگوریتم: ${envelope.alg}، طول امضا: ${Buffer.from(envelope.signature, 'base64').length} بایت (P1363)`);
  infoLine(`طول فایل پاکت: ${bytes.length} بایت`);
  return 0;
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  if (args.flags.help) {
    printUsage();
    return 0;
  }
  if (args.flags.selftest) {
    return selfTest();
  }
  if (args.flags['print-key']) {
    try {
      const keys = openKeyStore({ create: true });
      headLine('کلید عمومی');
      say(`base64 از SPKI DER (مقدار پیکربندی): ${keys.spkiBase64}`);
      say('');
      say('خط پیکربندی:');
      say(`"Licensing": { "PublicKey": "${keys.spkiBase64}" }`);
      say(`Licensing__PublicKey=${keys.spkiBase64}`);
      infoLine(`کلید خصوصی (داخل مخزن نیست): ${keys.privatePath}`);
      return 0;
    } catch (error) {
      badLine(error.message);
      return 1;
    }
  }
  if (args.flags.verify) {
    const target = typeof args.flags.verify === 'string' ? args.flags.verify : args.rest[0];
    if (!target) {
      badLine('نام فایل را بده: node console.mjs --verify path\\to\\morvariz.lic');
      return 1;
    }
    const publicKeyInput = typeof args.flags['public-key'] === 'string' ? args.flags['public-key'] : undefined;
    return verifyCli(target, publicKeyInput);
  }

  const port = Number(args.flags.port ?? process.env.MORVARIZ_CONSOLE_PORT ?? DEFAULT_PORT) || DEFAULT_PORT;
  if (!Number.isInteger(port) || port < 1 || port > 65535) {
    badLine('پورت نامعتبر است. مثلاً --port=7789');
    return 1;
  }

  say('Morvariz — کنسول مجوز (اپراتور)');
  headLine('۱) کلید امضا');
  try {
    state.keys = openKeyStore({ create: true });
  } catch (error) {
    badLine(error instanceof StartupError ? error.message : `آماده‌سازی کلید ممکن نشد: ${error.message}`);
    return 1;
  }
  okLine(`کلید عمومی (SPKI base64): ${state.keys.spkiBase64}`);
  infoLine(`کلید خصوصی: ${state.keys.privatePath}`);
  infoLine('این مسیر بیرون از مخزن است؛ فایل کلید را در گیت نگذار.');

  headLine('۲) اتصال API');
  if (!OPERATOR_TOKEN) {
    warnLine('MORVARIZ_OPERATOR_TOKEN تنظیم نشده است. صفحه‌ها بالا می‌آیند ولی هیچ درخواستی به API نمی‌رود.');
    infoLine('توکن را در همان پنجره تنظیم کن و کنسول را دوباره اجرا کن.');
  } else {
    okLine('توکن اپراتور از محیط خوانده شد (مقدارش نمایش داده نمی‌شود).');
  }
  infoLine(`آدرس API: ${API_BASE}`);

  headLine('۳) سرور محلی');
  let server;
  try {
    server = await startServer(port);
  } catch (error) {
    badLine(`سرور بالا نیامد: ${error.message}`);
    if (error.code === 'EADDRINUSE') {
      infoLine(`پورت ${port} اشغال است. پورت دیگری بده: --port=<پورت دیگر> یا برنامهٔ قبلی را ببند.`);
    }
    return 1;
  }
  const url = `http://127.0.0.1:${port}/`;
  okLine(`کنسول روی ${url} آماده است.`);
  infoLine('برای توقف: Ctrl+C در همین پنجره.');
  if (args.flags.open && process.env.MORVARIZ_CONSOLE_NO_OPEN !== '1') {
    openBrowser(url);
  }

  const shutdown = () => {
    infoLine('کنسول بسته شد.');
    server.close(() => process.exit(0));
    setTimeout(() => process.exit(0), 1200).unref();
  };
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
  return new Promise(() => {
    /* تا Ctrl+C */
  });
}

const invokedDirectly = (() => {
  const entry = process.argv[1];
  if (!entry) return false;
  const norm = (value) => path.resolve(value).replace(/\\/g, '/').toLowerCase();
  return norm(entry) === norm(fileURLToPath(import.meta.url));
})();

if (invokedDirectly) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      badLine('اجرا با خطای پیش‌بینی‌نشده متوقف شد.');
      say(String(error?.stack ?? error));
      process.exitCode = 1;
    });
}

export {
  canonicalJson,
  signablePayload,
  buildEnvelope,
  serializeEnvelope,
  verifyLicenseText,
  normalizeLicense,
  licenseState,
  openKeyStore,
  main,
};
