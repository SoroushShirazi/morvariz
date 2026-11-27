/**
 * @file review.mjs — ساخت صفحهٔ مرور و تأیید آفلاین.
 *
 * هر پستی که در `content/calendar.json` حالت `validated` دارد در صفحه می‌آید.
 * صفحه یک فایل HTML ساده است: بدون بیلد، بدون شبکه، بدون وابستگی npm.
 *
 * سه حالت اجرا:
 *   node review\review.mjs
 *       صفحه را می‌سازد: review/index.html (با file:// هم باز می‌شود)
 *
 *   node review\review.mjs --serve
 *       صفحه را می‌سازد و روی 127.0.0.1:8099 سرو می‌کند؛ در این حالت
 *       دکمه‌ها مستقیم `runtime/approvals/<postId>.json` را می‌نویسند.
 *
 *   node review\review.mjs --from-file decisions.json
 *       فایل تصمیم‌های دانلودشده از حالت file:// را می‌خواند و همان
 *       پرونده‌های تأیید را می‌نویسد.
 *
 * وابستگی خارجی: هیچ (فقط ماژول‌های داخلی نود).
 */

import fs from 'node:fs';
import path from 'node:path';
import { createServer } from 'node:http';
import { createHash } from 'node:crypto';
import { fileURLToPath, pathToFileURL } from 'node:url';

// ---------------------------------------------------------------------------
// ۰) مسیرها و ابزار پایه
// ---------------------------------------------------------------------------

const HERE = path.dirname(fileURLToPath(import.meta.url));
const STUDIO = path.resolve(HERE, '..');

const P = {
  studio: STUDIO,
  content: path.join(STUDIO, 'content'),
  assets: path.join(STUDIO, 'content', 'assets'),
  calendar: path.join(STUDIO, 'content', 'calendar.json'),
  config: path.join(STUDIO, 'config'),
  runtime: path.join(STUDIO, 'runtime'),
  approvals: path.join(STUDIO, 'runtime', 'approvals'),
  decisionsLog: path.join(STUDIO, 'runtime', 'approvals', 'decisions.jsonl'),
  paused: path.join(STUDIO, 'runtime', 'PAUSED'),
  dryRun: path.join(STUDIO, 'runtime', 'DRY_RUN'),
  page: path.join(STUDIO, 'review', 'index.html'),
};

const DEFAULT_PORT = 8099;
const LOCALE_ORDER = ['fa', 'en', 'ar', 'de'];
const RTL_LOCALES = new Set(['fa', 'ar']);
const DEFAULT_APPROVER = 'owner:review-page';
const POST_ID_PATTERN = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/;
const MAX_BODY_BYTES = 64 * 1024;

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

/**
 * خواندن JSON بدون throw.
 * @param {string} file
 * @returns {{ok: true, value: any} | {ok: false, missing: boolean, error: string}}
 */
function readJson(file) {
  let raw;
  try {
    raw = fs.readFileSync(file, 'utf8');
  } catch (error) {
    const missing = /** @type {NodeJS.ErrnoException} */ (error).code === 'ENOENT';
    return { ok: false, missing, error: missing ? 'فایل وجود ندارد' : error.message };
  }
  if (raw.charCodeAt(0) === 0xfeff) raw = raw.slice(1);
  try {
    return { ok: true, value: JSON.parse(raw) };
  } catch (error) {
    return { ok: false, missing: false, error: error.message };
  }
}

/** @param {string} file @returns {boolean} */
function has(file) {
  try {
    fs.accessSync(file, fs.constants.F_OK);
    return true;
  } catch {
    return false;
  }
}

/**
 * هش SHA-256 روی JSON کانونیک. اگر `lib/canonical.mjs` در دسترس باشد از
 * همان استفاده می‌کنیم تا با بقیهٔ سیستم یکی باشد.
 * @param {unknown} value
 * @returns {string|null}
 */
let hashPayload = null;
try {
  const canonical = await import(pathToFileURL(path.join(STUDIO, 'lib', 'canonical.mjs')).href);
  if (typeof canonical.hashPayload === 'function') hashPayload = canonical.hashPayload;
} catch {
  hashPayload = null;
}

/** پیاده‌سازی پشتیبان، دقیقاً هم‌رفتار با lib/canonical.mjs. */
function fallbackHash(value) {
  /** @param {unknown} input @returns {unknown} */
  const normalize = (input) => {
    if (input === null) return null;
    if (input instanceof Date) return input.toISOString();
    if (Array.isArray(input)) return input.map(normalize);
    if (typeof input === 'object') {
      /** @type {Record<string, unknown>} */
      const sorted = {};
      for (const key of Object.keys(/** @type {object} */ (input)).sort()) {
        const next = normalize(/** @type {any} */ (input)[key]);
        if (next !== undefined) sorted[key] = next;
      }
      return sorted;
    }
    return input;
  };
  return createHash('sha256').update(JSON.stringify(normalize(value)), 'utf8').digest('hex');
}

/**
 * @param {unknown} value
 * @returns {string} هش ۶۴ کاراکتری
 */
function hashOf(value) {
  return hashPayload ? hashPayload(value) : fallbackHash(value);
}

// ---------------------------------------------------------------------------
// ۱) خواندن تقویم و تبدیل به مدل صفحه
// ---------------------------------------------------------------------------

/**
 * @param {any} post
 * @returns {string[]}
 */
function postTargets(post) {
  if (Array.isArray(post?.targets)) {
    return post.targets.map((target) => (typeof target === 'string' ? target : String(target?.platformId ?? ''))).filter(Boolean);
  }
  if (Array.isArray(post?.payload?.targets)) {
    return post.payload.targets.map((target) => String(target?.platformId ?? '')).filter(Boolean);
  }
  return [];
}

/**
 * @param {any} post
 * @returns {string[]}
 */
function primaryLocale(post) {
  if (typeof post?.locale === 'string') return post.locale;
  if (typeof post?.lang === 'string') return post.lang;
  if (Array.isArray(post?.locales) && typeof post.locales[0] === 'string') return post.locales[0];
  const map = post?.localeByPlatform;
  if (map && typeof map === 'object') {
    const values = Object.values(map).filter((value) => typeof value === 'string');
    if (values.length > 0) return String(values[0]);
  }
  const fromPayload = Array.isArray(post?.payload?.targets)
    ? post.payload.targets.map((target) => target?.locale).find((value) => typeof value === 'string')
    : null;
  if (fromPayload) return String(fromPayload);
  return 'fa';
}

/**
 * نمایهٔ دارایی‌ها: نام فایل (کوچک‌شده) → مسیر مطلق.
 * @returns {{byName: Map<string, string>}}
 */
function buildAssetIndex() {
  /** @type {Map<string, string>} */
  const byHash = new Map();
  if (!has(P.assets)) return { byName: byHash };
  /** @param {string} dir */
  const walk = (dir) => {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) {
        walk(full);
        continue;
      }
      byHash.set(entry.name.toLowerCase(), full);
    }
  };
  try {
    walk(P.assets);
  } catch {
    /* نمایهٔ ناقص هم کافی است */
  }
  return { byName: byHash };
}

/**
 * مسیر محلی یک رسانه را پیدا می‌کند: اول مسیر صریح، بعد هش داخل نام فایل.
 * @param {any} media
 * @param {{byName: Map<string, string>}} index
 * @returns {string|null} مسیر مطلق یا null
 */
function resolveMediaPath(media, index) {
  for (const key of ['path', 'localPath', 'file', 'localFile']) {
    if (typeof media?.[key] === 'string' && media[key].trim() !== '') {
      const candidate = path.isAbsolute(media[key]) ? media[key] : path.join(STUDIO, media[key]);
      if (has(candidate)) return candidate;
    }
  }
  const raw = String(media?.sha256 ?? media?.hash ?? '').replace(/^sha256:/i, '').toLowerCase();
  if (raw.length < 8) return null;
  for (const [name, full] of index.byName) {
    if (name.includes(raw.slice(0, 12)) || name.includes(raw)) return full;
  }
  return null;
}

/**
 * @param {string} iso
 * @returns {string}
 */
function faDate(iso) {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return String(iso);
  try {
    return new Intl.DateTimeFormat('fa-IR', {
      timeZone: 'Asia/Tehran',
      dateStyle: 'medium',
      timeStyle: 'short',
    }).format(date);
  } catch {
    return date.toISOString();
  }
}

/** @param {string} text @returns {string} */
function escapeHtml(text) {
  return String(text ?? '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

/**
 * پلتفرم‌های پیکربندی: platformId → نام فارسی.
 * @returns {Map<string, string>}
 */
function platformLabels() {
  /** @type {Map<string, string>} */
  const map = new Map();
  const parsed = readJson(path.join(P.config, 'platforms.json'));
  if (!parsed.ok) return map;
  for (const platform of parsed.value?.platforms ?? []) {
    if (typeof platform?.id === 'string') {
      map.set(platform.id, String(platform.labelFa ?? platform.labelEn ?? platform.id));
    }
  }
  return map;
}

/**
 * @returns {{expireHours: number, snoozeMinutes: number}}
 */
function approvalPolicy() {
  const parsed = readJson(path.join(P.config, 'calendar-policy.json'));
  const approval = parsed.ok ? parsed.value?.approval : null;
  return {
    expireHours: typeof approval?.expireHours === 'number' ? approval.expireHours : 72,
    snoozeMinutes: typeof approval?.snoozeMinutes === 'number' ? approval.snoozeMinutes : 60,
  };
}

/**
 * @typedef {{
 *   id: string, state: string, kind: string,
 *   publishAt: string, publishAtFa: string, locale: string, locales: string[],
 *   payloadHash: string|null, hashScope: string, hasText: boolean, brief: string,
 *   targets: Array<{platformId: string, labelFa: string, locale: string, text: string,
 *     hashtags: string[], link: string|null,
 *     media: Array<{role: string, sha256: string, mime: string, alt: string,
 *       fileUrl: string|null, httpUrl: string|null, pathLabel: string}>}>,
 *   warnings: string[]
 * }} ReviewPost
 */

/**
 * @param {any} raw
 * @param {{byName: Map<string, string>}} assetIndex
 * @param {Map<string, string>} labels
 * @returns {ReviewPost}
 */
function toReviewPost(raw, assetIndex, labels) {
  /** @type {string[]} */
  const warnings = [];
  const targets = postTargets(raw);
  const localeMap = raw?.localeByPlatform && typeof raw.localeByPlatform === 'object' ? raw.localeByPlatform : {};
  const payloadTargets = Array.isArray(raw?.payload?.targets) ? raw.payload.targets : [];
  const postLocales = Array.isArray(raw?.locales) ? raw.locales.map(String) : [];
  const brief = String(raw?.briefFa ?? raw?.brief ?? '').trim();
  // تقویم می‌تواند publishAt یا scheduledAt داشته باشد؛ هر دو را می‌پذیریم.
  const publishAt = String(raw?.publishAt ?? raw?.scheduledAt ?? raw?.publishTime ?? '');

  /** @type {ReviewPost['targets']} */
  const renderedTargets = [];
  for (const platformId of targets) {
    const fromPayload = payloadTargets.find((item) => String(item?.platformId ?? '') === platformId) ?? null;
    const locale = String(
      fromPayload?.locale ??
        localeMap[platformId] ??
        (typeof raw?.locale === 'string' ? raw.locale : null) ??
        postLocales[0] ??
        primaryLocale(raw),
    );
    const text = String(
      fromPayload?.text ?? raw?.text ?? raw?.caption ?? raw?.body ?? raw?.payload?.text ?? '',
    ).trim();
    const mediaList = Array.isArray(fromPayload?.media)
      ? fromPayload.media
      : Array.isArray(raw?.media)
        ? raw.media
        : Array.isArray(raw?.assets)
          ? raw.assets.map((entry, index) => (typeof entry === 'string' ? { path: entry, index } : entry))
          : [];
    const media = mediaList.map((item, index) => {
      const local = resolveMediaPath(item, assetIndex);
      const relative = local ? path.relative(STUDIO, local).replace(/\\/g, '/') : null;
      return {
        role: String(item?.role ?? 'image'),
        sha256: String(item?.sha256 ?? ''),
        mime: String(item?.mime ?? ''),
        alt: String(item?.alt ?? ''),
        fileUrl: relative ? `../${relative}` : null,
        httpUrl: relative ? `/${relative}` : null,
        pathLabel: relative ?? `پیدا نشد (${String(item?.sha256 ?? 'بدون هش').slice(0, 18)}…)`,
      };
    });
    if (media.some((item) => item.fileUrl === null)) {
      warnings.push(`برای مقصد ${platformId} فایل تصویر پیدا نشد؛ متن تأیید می‌شود، تصویر نه.`);
    }
    renderedTargets.push({
      platformId,
      labelFa: labels.get(platformId.split(':')[0]) ?? platformId,
      locale,
      text,
      hashtags: Array.isArray(fromPayload?.hashtags) ? fromPayload.hashtags.map(String) : [],
      link: typeof fromPayload?.link === 'string' ? fromPayload.link : null,
      media,
    });
  }

  if (renderedTargets.length === 0) {
    warnings.push('هیچ مقصدی برای این پست تعریف نشده است.');
  }

  const hasText = renderedTargets.some((target) => target.text !== '');
  if (!hasText) {
    warnings.push('این پست متن نهایی (payload) ندارد؛ فقط بریف ثبت شده است. تأیید بی‌متن را خودت قبول نکن.');
  }
  for (const target of renderedTargets) {
    if (!target.text && hasText) warnings.push(`متن مقصد ${target.platformId} خالی است.`);
  }

  const locales = hasText
    ? [...new Set(renderedTargets.map((target) => target.locale))]
    : postLocales.length > 0
      ? postLocales
      : [primaryLocale(raw)];

  const payloadHash =
    typeof raw?.payloadHash === 'string'
      ? raw.payloadHash
      : typeof raw?.approval?.payloadHash === 'string'
        ? raw.approval.payloadHash
        : raw?.payload
          ? `sha256:${hashOf(raw.payload)}`
          : null;

  return {
    id: String(raw?.id ?? ''),
    state: String(raw?.state ?? ''),
    kind: String(raw?.kind ?? raw?.contentType ?? 'single'),
    publishAt,
    publishAtFa: faDate(publishAt),
    locale: primaryLocale(raw),
    locales,
    hasText,
    brief,
    payloadHash,
    hashScope: typeof raw?.payloadHash === 'string' ? 'از تقویم' : raw?.payload ? 'محاسبه‌شده از payload' : 'ندارد',
    targets: renderedTargets,
    warnings,
  };
}

/**
 * @param {string[]} states
 * @returns {{ok: boolean, posts: ReviewPost[], error?: string, found: boolean}}
 */
function loadReviewPosts(states) {
  const parsed = readJson(P.calendar);
  if (!parsed.ok) {
    return {
      ok: false,
      found: !parsed.missing,
      posts: [],
      error: parsed.missing
        ? 'content/calendar.json ساخته نشده است.'
        : `content/calendar.json خراب است: ${parsed.error}`,
    };
  }
  const all = Array.isArray(parsed.value?.posts) ? parsed.value.posts : null;
  if (!all) {
    return { ok: false, found: true, posts: [], error: 'کلید posts در calendar.json آرایه نیست.' };
  }
  const assetIndex = buildAssetIndex();
  const labels = platformLabels();
  const wanted = new Set(states);
  const posts = all
    .filter((post) => wanted.has(String(post?.state)))
    .map((post) => toReviewPost(post, assetIndex, labels));
  return { ok: true, found: true, posts };
}

// ---------------------------------------------------------------------------
// ۲) ثبت تصمیم
// ---------------------------------------------------------------------------

/**
 * @typedef {{
 *   postId: string, decision: 'approved'|'rejected'|'snoozed',
 *   decidedAt: string, approver: string, note?: string
 * }} IncomingDecision
 */

/**
 * تصمیم را به پروندهٔ تأیید تبدیل و روی دیسک می‌نویسد.
 * @param {IncomingDecision} input
 * @param {{expireHours: number, snoozeMinutes: number}} policy
 * @param {Set<string>} allowedIds
 * @returns {{ok: true, record: any} | {ok: false, error: string, status: number}}
 */
function writeDecision(input, policy, allowedIds) {
  const postId = String(input?.postId ?? '').trim();
  if (!POST_ID_PATTERN.test(postId)) {
    return { ok: false, status: 400, error: 'شناسهٔ پست نامعتبر است.' };
  }
  if (!allowedIds.has(postId)) {
    return { ok: false, status: 403, error: 'این پست در صف تأیید نیست.' };
  }
  const decision = String(input?.decision ?? '');
  if (!['approved', 'rejected', 'snoozed'].includes(decision)) {
    return { ok: false, status: 400, error: 'تصمیم باید approved یا rejected یا snoozed باشد.' };
  }
  const approver = String(input?.approver ?? DEFAULT_APPROVER).trim().slice(0, 120) || DEFAULT_APPROVER;
  const note = String(input?.note ?? '').slice(0, 500);
  const decidedAt = new Date();
  const iso = decidedAt.toISOString();

  /** @type {Record<string, any>} */
  const record = {
    schemaVersion: 1,
    postId,
    decision,
    decidedAt: iso,
    approver,
    channel: 'review-local',
    note,
    // پیشنهاد گذار برای گردش‌کار تأیید؛ خودِ انتقال و نوشتن audit کار workflow است.
    fromState: 'validated',
    suggestedState: decision === 'approved' ? 'approved' : decision === 'rejected' ? 'drafted' : 'validated',
    payloadHash: typeof input?.payloadHash === 'string' ? input.payloadHash : null,
    hashVersion: typeof input?.payloadHash === 'string' ? 1 : null,
    targets: Array.isArray(input?.targets) ? input.targets.map(String) : [],
    locale: typeof input?.locale === 'string' ? input.locale : null,
  };
  if (decision === 'approved') {
    record.expiresAt = new Date(decidedAt.getTime() + policy.expireHours * 3600 * 1000).toISOString();
  }
  if (decision === 'snoozed') {
    record.snoozeUntil = new Date(decidedAt.getTime() + policy.snoozeMinutes * 60 * 1000).toISOString();
  }

  try {
    fs.mkdirSync(P.approvals, { recursive: true });
    fs.writeFileSync(path.join(P.approvals, `${postId}.json`), `${JSON.stringify(record, null, 2)}\n`, 'utf8');
    // دفتر افزودنی: هیچ خطی بازنویسی نمی‌شود.
    fs.appendFileSync(
      P.decisionsLog,
      `${JSON.stringify({ ...record, auditId: hashOf(record).slice(0, 16) })}\n`,
      'utf8',
    );
    return { ok: true, record };
  } catch (error) {
    return { ok: false, status: 500, error: `نوشتن پروندهٔ تأیید ممکن نشد: ${error.message}` };
  }
}

/**
 * خواندن پرونده‌های تأیید موجود (برای نشان‌دادن وضعیت هر پست).
 * @returns {Map<string, any>}
 */
function existingApprovals() {
  /** @type {Map<string, any>} */
  const map = new Map();
  if (!has(P.approvals)) return map;
  for (const name of fs.readdirSync(P.approvals)) {
    if (!name.endsWith('.json')) continue;
    const parsed = readJson(path.join(P.approvals, name));
    if (parsed.ok && parsed.value?.postId) map.set(String(parsed.value.postId), parsed.value);
  }
  return map;
}

// ---------------------------------------------------------------------------
// ۳) ساخت HTML
// ---------------------------------------------------------------------------

const CSS = `
:root{
  --porcelain:#f6f7f9; --paper:#ffffff; --navy:#0f2233; --blue:#1d5fd0;
  --teal:#0f8a80; --line:#dfe4ea; --muted:#5b6b7a; --danger:#b3261e;
  --warn:#8a5a00; --warn-bg:#fdf6e6; --ok-bg:#eef7f4; --bad-bg:#fdeeed;
}
*{box-sizing:border-box}
html{background:var(--porcelain);color:var(--navy)}
body{margin:0;font-family:"Segoe UI","Vazirmatn","IRANSans",Tahoma,Arial,sans-serif;
  font-size:16px;line-height:1.75;letter-spacing:0}
h1,h2,h3{margin:0;line-height:1.5;font-weight:650;letter-spacing:0}
code,kbd{font-family:Consolas,"Courier New",monospace;font-size:.9em;letter-spacing:0;
  background:#eef1f5;border:1px solid var(--line);border-radius:6px;padding:1px 6px;
  direction:ltr;display:inline-block;unicode-bidi:embed}
a{color:var(--blue)}
.wrap{max-width:1080px;margin:0 auto;padding:24px 20px 80px}
.top{border-bottom:1px solid var(--line);background:var(--paper)}
.top-in{max-width:1080px;margin:0 auto;padding:20px}
.title{display:flex;gap:12px;align-items:baseline;flex-wrap:wrap}
.title h1{font-size:24px}
.sub{color:var(--muted);font-size:14px}
.badges{display:flex;gap:8px;flex-wrap:wrap;margin-block-start:12px}
.badge{font-size:13px;border:1px solid var(--line);border-radius:999px;padding:3px 12px;
  background:#fbfcfd;color:var(--muted)}
.badge.teal{border-color:#bfe0da;background:var(--ok-bg);color:#0b5f57}
.badge.warn{border-color:#eddcae;background:var(--warn-bg);color:var(--warn)}
.badge.blue{border-color:#c3d6f5;background:#eef4fd;color:#124a9f}
.tabs{display:flex;gap:8px;flex-wrap:wrap;margin-block:20px 8px}
.tab{min-height:44px;padding:8px 18px;border-radius:10px;border:1px solid var(--line);
  background:var(--paper);color:var(--navy);font:inherit;cursor:pointer}
.tab[aria-selected="true"]{background:var(--navy);color:#fff;border-color:var(--navy)}
.tab:focus-visible,.btn:focus-visible,summary:focus-visible{outline:3px solid #9dbdf0;outline-offset:2px}
.card{background:var(--paper);border:1px solid var(--line);border-radius:14px;
  padding:18px;margin-block-start:16px}
.card-head{display:flex;justify-content:space-between;gap:12px;flex-wrap:wrap;
  align-items:flex-start;border-bottom:1px solid var(--line);padding-block-end:12px}
.card-head h2{font-size:17px}
.meta{color:var(--muted);font-size:13px;margin-block-start:4px;display:flex;gap:14px;
  flex-wrap:wrap}
.targets{display:flex;gap:6px;flex-wrap:wrap;margin-block-start:8px}
.chip{font-size:13px;border:1px solid var(--line);border-radius:8px;padding:2px 10px;
  background:#fafbfc;color:#31424f}
.chip .slot{color:var(--muted);font-size:12px}
.block{margin-block-start:16px;border:1px solid var(--line);border-radius:10px;overflow:hidden}
.block-head{display:flex;justify-content:space-between;gap:10px;flex-wrap:wrap;
  background:#f9fafb;padding:8px 12px;border-block-end:1px solid var(--line);font-size:13px;
  color:var(--muted)}
.text{padding:14px;white-space:pre-wrap;overflow-wrap:anywhere}
.text.rtl{direction:rtl;text-align:start}
.text.ltr{direction:ltr;text-align:start}
.media{display:flex;gap:14px;flex-wrap:wrap;padding:14px;border-block-start:1px solid var(--line);
  align-items:flex-start}
.thumb{width:200px;border:1px solid var(--line);border-radius:10px;overflow:hidden;background:#f4f6f8}
.thumb img{display:block;width:100%;height:140px;object-fit:cover}
.thumb .ph{width:100%;height:140px;display:grid;place-items:center;color:var(--muted);font-size:12px;text-align:center;padding:6px}
.thumb .path{font-size:11px;color:var(--muted);padding:4px 6px;overflow-wrap:anywhere;
  direction:ltr;text-align:left;border-block-start:1px solid var(--line)}
.warnlist{margin:10px 0 0;padding-inline-start:20px;color:var(--warn);font-size:14px}
.tags{display:flex;gap:8px;flex-wrap:wrap;padding:10px 14px;border-block-start:1px solid var(--line);
  font-size:14px}
.tags span{background:#eef4fd;border:1px solid #c3d6f5;border-radius:8px;padding:2px 10px;color:#124a9f}
.linkrow{padding:10px 14px;border-block-start:1px solid var(--line);font-size:14px;color:var(--muted)}
.thumb a{display:block;line-height:0}
.actions{display:flex;gap:10px;flex-wrap:wrap;align-items:center;margin-block-start:16px;
  border-block-start:1px solid var(--line);padding-block-start:14px}
.btn{min-height:44px;min-width:44px;padding:9px 20px;border-radius:10px;font:inherit;
  cursor:pointer;border:1px solid transparent}
.btn.approve{background:var(--blue);color:#fff}
.btn.approve:hover{background:#1750b0}
.btn.reject{background:var(--paper);color:var(--danger);border-color:#e7bcb9}
.btn.reject:hover{background:var(--bad-bg)}
.btn.snooze{background:var(--paper);color:#3c4d5c;border-color:var(--line)}
.btn.snooze:hover{background:#f2f4f7}
.btn[disabled]{opacity:.55;cursor:progress}
.status{font-size:14px;color:var(--muted);min-height:22px}
.status.done{color:#0b5f57}
.status.err{color:var(--danger)}
.note{display:flex;gap:8px;align-items:center;margin-block-start:10px;flex-wrap:wrap}
.note label{font-size:13px;color:var(--muted)}
.note input{flex:1 1 240px;min-height:44px;border:1px solid var(--line);border-radius:8px;
  padding:6px 10px;font:inherit;background:#fff;color:var(--navy)}
.empty{border:1px dashed #c8d1db;border-radius:14px;padding:28px;background:var(--paper);
  margin-block-start:20px}
.empty h2{font-size:18px;margin-block-end:8px}
.err{border:1px solid #e7bcb9;background:var(--bad-bg);border-radius:14px;padding:22px;
  margin-block-start:20px}
.err h2{font-size:18px;color:var(--danger);margin-block-end:8px}
.where{margin-block-start:18px;display:flex;gap:10px;flex-wrap:wrap;align-items:center;
  background:var(--paper);border:1px solid var(--line);border-radius:12px;padding:12px 16px}
.where label{font-size:13px;color:var(--muted)}
.where input{min-height:44px;flex:1 1 240px;border:1px solid var(--line);border-radius:8px;
  padding:6px 10px;font:inherit;background:#fff;color:var(--navy)}
.foot{margin-block-start:28px;border-block-start:1px solid var(--line);padding-block-start:16px;
  color:var(--muted);font-size:14px}
.foot ol{padding-inline-start:22px;margin-block:8px}
.sr{position:absolute;width:1px;height:1px;margin:-1px;padding:0;overflow:hidden;
  clip-path:inset(50%);white-space:nowrap;border:0}
.hidden{display:none !important}
@media (max-width:640px){.wrap{padding:16px 12px 60px}.card{padding:14px}.title h1{font-size:20px}}
@media (prefers-reduced-motion:reduce){*{transition:none !important;animation:none !important}}
`;

/**
 * @param {ReviewPost[]} posts
 * @param {Map<string, any>} approvals
 * @param {string} locale
 * @returns {string}
 */
function renderCard(post, approvals, locale) {
  const existing = approvals.get(post.id) ?? null;
  const existingLabel =
    existing?.decision === 'approved'
      ? 'تأیید شده'
      : existing?.decision === 'rejected'
        ? 'رد شده'
        : existing?.decision === 'snoozed'
          ? 'به تعویق افتاده'
          : null;

  const chips = post.targets
    .map((target) => {
      const [platform, slot] = target.platformId.split(':');
      return `<span class="chip">${escapeHtml(target.labelFa)}${
        slot ? ` <span class="slot">/ ${escapeHtml(slot)}</span>` : ''
      }</span>`;
    })
    .join('');

  const body = post.hasText
    ? post.targets
        .map((target) => {
          const dir = RTL_LOCALES.has(target.locale) ? 'rtl' : 'ltr';
          const media = target.media
        .map((item) => {
          const inner = item.fileUrl
            ? `<img src="${escapeHtml(item.fileUrl)}" data-http="${escapeHtml(item.httpUrl ?? '')}" alt="${escapeHtml(
                item.alt || 'تصویر پست',
              )}" loading="lazy">`
            : '<div class="ph">فایل تصویر پیدا نشد</div>';
          const picture = item.fileUrl
            ? `<a href="${escapeHtml(item.fileUrl)}" target="_blank" rel="noopener">${inner}</a>`
            : inner;
          return `<figure class="thumb" style="margin:0">${picture}<figcaption class="path">${escapeHtml(
            item.pathLabel,
          )}</figcaption></figure>`;
        })
        .join('');
      const hashtags =
        target.hashtags.length > 0
          ? `<div class="tags">${target.hashtags
              .map((tag) => `<span>${escapeHtml(tag)}</span>`)
              .join('')}</div>`
          : '';
      const link = target.link
        ? `<div class="linkrow"><span>لینک:</span> <code>${escapeHtml(target.link)}</code></div>`
        : '';
      return `
      <div class="block">
        <div class="block-head">
          <span>${escapeHtml(target.labelFa)} — <code>${escapeHtml(target.platformId)}</code></span>
          <span>زبان: <strong>${escapeHtml(target.locale)}</strong>${RTL_LOCALES.has(target.locale) ? ' (راست‌به‌چپ)' : ''}</span>
        </div>
        <div class="text ${dir}" dir="${dir}" lang="${escapeHtml(target.locale)}">${escapeHtml(
          target.text || '— متنی ثبت نشده —',
        )}</div>
        ${media ? `<div class="media">${media}</div>` : ''}
        ${hashtags}${link}
      </div>`;
        })
        .join('')
    : `<div class="block">
        <div class="block-head">
          <span>بریف — متن نهایی ساخته نشده</span>
          <span>${post.locales.length > 1 ? `زبان‌های مقصد: ${escapeHtml(post.locales.join(' / '))}` : `زبان: ${escapeHtml(post.locale)}`}</span>
        </div>
        <div class="text ${RTL_LOCALES.has(post.locale) ? 'rtl' : 'ltr'}"
          dir="${RTL_LOCALES.has(post.locale) ? 'rtl' : 'ltr'}" lang="${escapeHtml(post.locale)}">${escapeHtml(
            post.brief || '— نه متن و نه بریف ثبت شده —',
          )}</div>
      </div>`;

  const warnings =
    post.warnings.length > 0
      ? `<ul class="warnlist">${post.warnings.map((warning) => `<li>${escapeHtml(warning)}</li>`).join('')}</ul>`
      : '';

  return `
    <article class="card" data-post="${escapeHtml(post.id)}" data-locales="${escapeHtml(post.locales.join(' '))}"
      data-hash="${post.payloadHash ? 'yes' : 'no'}"
      aria-labelledby="h-${escapeHtml(post.id)}">
      <div class="card-head">
        <div>
          <h2 id="h-${escapeHtml(post.id)}">${escapeHtml(post.id)}</h2>
          <div class="meta">
            <span>زمان انتشار: ${escapeHtml(post.publishAtFa || '—')}</span>
            <span>نوع: ${escapeHtml(post.kind)}</span>
            <span>وضعیت: <strong>${escapeHtml(post.state)}</strong></span>
            <span>هش: <code>${escapeHtml((post.payloadHash ?? 'ندارد').slice(0, 22))}${
              post.payloadHash ? '…' : ''
            }</code> <span class="sub">(${escapeHtml(post.hashScope)})</span></span>
          </div>
        </div>
        <div class="targets">${chips}</div>
      </div>
      ${body}
      ${warnings}
      ${
        existingLabel
          ? `<div class="block-head" style="border-radius:10px;margin-block-start:14px"><span>تصمیم ثبت‌شده: <strong>${escapeHtml(
              existingLabel,
            )}</strong></span><span>${escapeHtml(faDate(existing?.decidedAt ?? ''))}</span></div>`
          : ''
      }
      <div class="note">
        <label for="note-${escapeHtml(post.id)}">یادداشت (اختیاری)</label>
        <input id="note-${escapeHtml(post.id)}" type="text" maxlength="500" autocomplete="off"
          placeholder="مثلاً: قبل از انتشار، عدد قیمت را چک کن">
      </div>
      <div class="actions">
        <button class="btn approve" type="button" data-action="approved">تأیید</button>
        <button class="btn reject" type="button" data-action="rejected">رد</button>
        <button class="btn snooze" type="button" data-action="snoozed">تعویق ۱ ساعت</button>
        <span class="status" data-status role="status" aria-live="polite"></span>
      </div>
    </article>`;
}

/**
 * @param {{
 *   posts: ReviewPost[], approvals: Map<string, any>, states: string[],
 *   error: string|null, approver: string, policy: {expireHours:number,snoozeMinutes:number},
 *   paused: boolean, dryRun: boolean, generatedAt: string, calendarOk: boolean
 * }} model
 * @returns {string}
 */
function renderPage(model) {
  const localesPresent = new Set(['all']);
  for (const post of model.posts) for (const locale of post.locales) localesPresent.add(locale);
  const orderedLocales = [...LOCALE_ORDER.filter((locale) => localesPresent.has(locale))].filter(
    (locale) => locale !== 'all',
  );
  for (const locale of localesPresent) {
    if (locale !== 'all' && !orderedLocales.includes(locale)) orderedLocales.push(locale);
  }

  const tabs = ['all', ...orderedLocales]
    .map((locale, index) => {
      const label = locale === 'all' ? 'همه' : locale.toUpperCase();
      const count =
        locale === 'all'
          ? model.posts.length
          : model.posts.filter((post) => post.locales.includes(locale)).length;
      return `<button class="tab" type="button" role="tab" data-locale="${escapeHtml(locale)}"
        aria-selected="${index === 0 ? 'true' : 'false'}" tabindex="${index === 0 ? '0' : '-1'}">${escapeHtml(
          label,
        )} <span class="sub">(${count})</span></button>`;
    })
    .join('');

  const data = {
    generatedAt: model.generatedAt,
    approver: model.approver,
    expireHours: model.policy.expireHours,
    snoozeMinutes: model.policy.snoozeMinutes,
    posts: model.posts.map((post) => ({
      id: post.id,
      payloadHash: post.payloadHash,
      targets: post.targets.map((target) => target.platformId),
      locale: post.locale,
    })),
  };
  const dataJson = JSON.stringify(data).replace(/</g, '\\u003c');

  const stateBadges = [
    model.dryRun
      ? '<span class="badge teal">حالت تمرین (DRY_RUN) — چیزی منتشر نمی‌شود</span>'
      : '<span class="badge warn">حالت واقعی — تأیید یعنی انتشار</span>',
    model.paused
      ? '<span class="badge warn">توقف کلی (PAUSED) فعال است</span>'
      : '<span class="badge">توقف کلی فعال نیست</span>',
    `<span class="badge blue">${model.posts.length} پست در صف تأیید</span>`,
    `<span class="badge">ساخته‌شده: ${escapeHtml(faDate(model.generatedAt))}</span>`,
  ].join('');

  /** @type {string} */
  let body;
  if (model.error) {
    body = `
      <div class="err" role="alert">
        <h2>صفحه نتوانست محتوا را بخواند</h2>
        <p>${escapeHtml(model.error)}</p>
        <p>این صفحه با خطا ساخته شده تا جای خالی را ببینی، نه اینکه چیزی را حدس بزند.</p>
        <p>برای رفع:</p>
        <ol>
          <li>اگر فایل نیست، اولین گردش‌کار (planner) باید بسازدش.</li>
          <li>اگر خراب است، از پشتیبان برگردان: <code>node scripts\\restore.mjs</code></li>
          <li>بعد دوباره صفحه را بساز: <code>node review\\review.mjs</code></li>
        </ol>
      </div>`;
  } else if (model.posts.length === 0) {
    body = `
      <div class="empty">
        <h2>هیچ پستی در صف تأیید نیست</h2>
        <p>صفحه سالم است؛ فقط پستی در حالت <code>validated</code> وجود ندارد.
        ${model.states.length > 1 ? `حالت‌های بررسی‌شده: <code>${escapeHtml(model.states.join(', '))}</code>.` : ''}</p>
        <p>اگر تازه شروع کرده‌ای، طبیعی است. اگر انتظار پست داشتی:</p>
        <ol>
          <li><code>node scripts\\preflight.mjs</code> را بزن و ایرادها را ببین.</li>
          <li>مطمئن شو گردش‌کار generator و validator اجرا شده‌اند.</li>
        </ol>
      </div>`;
  } else {
    body = `
      <div class="tabs" role="tablist" aria-label="زبان پست‌ها">${tabs}</div>
      <p class="sub" id="tab-help">با کلیدهای چپ و راست بین زبان‌ها جابه‌جا شو.</p>
      ${model.posts.map((post) => renderCard(post, model.approvals, post.locale)).join('')}`;
  }

  return `<!doctype html>
<html lang="fa" dir="rtl">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="light">
<title>Social Studio — مرور و تأیید</title>
<style>${CSS}</style>
</head>
<body>
<header class="top">
  <div class="top-in">
    <div class="title">
      <h1>Social Studio — مرور و تأیید</h1>
      <span class="sub">صفحهٔ آفلاین؛ هیچ چیزی بدون دکمهٔ تو تأیید نمی‌شود.</span>
    </div>
    <div class="badges">${stateBadges}</div>
  </div>
</header>

<main class="wrap">
  <div class="where">
    <label for="approver">تأییدکننده</label>
    <input id="approver" type="text" maxlength="120" autocomplete="off"
      value="${escapeHtml(model.approver)}" aria-describedby="approver-help">
    <span class="sub" id="approver-help">این نام در پروندهٔ تأیید ثبت می‌شود.</span>
  </div>

  <div class="where hidden" id="export-bar">
    <span class="sub" id="export-count">۰ تصمیم آمادهٔ انتقال است.</span>
    <button class="btn approve" type="button" id="export-btn">دریافت decisions.json</button>
  </div>

  ${body}

  <div class="foot">
    <p><strong>تصمیم‌ها کجا می‌روند؟</strong></p>
    <ol>
      <li>اگر این صفحه از <code>node review\\review.mjs --serve</code> باز شده باشد، هر دکمه
        مستقیم <code>runtime\\approvals\\&lt;postId&gt;.json</code> را می‌نویسد.</li>
      <li>اگر با <code>file://</code> باز شده باشد، مرورگر اجازهٔ نوشتن فایل ندارد. تصمیم‌ها
        در همین صفحه نگه داشته می‌شوند؛ دکمهٔ «دریافت decisions.json» را بزن و بعد:
        <code>node review\\review.mjs --from-file decisions.json</code></li>
    </ol>
    <p>هر تصمیم در <code>runtime\\approvals\\decisions.jsonl</code> هم به‌صورت افزودنی ثبت می‌شود.
    انتقال نهایی وضعیت پست و نوشتن <code>runtime\\audit.jsonl</code> کار گردش‌کار تأیید است.</p>
  </div>
</main>

<script id="review-data" type="application/json">${dataJson}</script>
<script>
(function () {
  "use strict";
  var DATA = JSON.parse(document.getElementById("review-data").textContent);
  var STORE_KEY = "morvariz.social-studio.decisions";
  var POSTS = {};
  DATA.posts.forEach(function (post) { POSTS[post.id] = post; });

  function readLocal() {
    try {
      var raw = localStorage.getItem(STORE_KEY);
      var list = raw ? JSON.parse(raw) : [];
      return Array.isArray(list) ? list : [];
    } catch (error) { return []; }
  }
  function writeLocal(list) {
    try { localStorage.setItem(STORE_KEY, JSON.stringify(list)); } catch (error) {}
  }

  var pending = readLocal();

  function approver() {
    var input = document.getElementById("approver");
    var value = input && input.value ? input.value.trim() : "";
    return value || DATA.approver;
  }

  function buildRecord(postId, decision, note) {
    var post = POSTS[postId] || { payloadHash: null, targets: [], locale: null };
    var now = new Date();
    var record = {
      schemaVersion: 1,
      postId: postId,
      decision: decision,
      decidedAt: now.toISOString(),
      approver: approver(),
      channel: "review-local",
      note: note || "",
      payloadHash: post.payloadHash || null,
      targets: post.targets || [],
      locale: post.locale || null
    };
    if (decision === "approved") {
      record.expiresAt = new Date(now.getTime() + DATA.expireHours * 3600000).toISOString();
    }
    if (decision === "snoozed") {
      record.snoozeUntil = new Date(now.getTime() + DATA.snoozeMinutes * 60000).toISOString();
    }
    return record;
  }

  function refreshExport() {
    var bar = document.getElementById("export-bar");
    var count = document.getElementById("export-count");
    if (!bar || !count) return;
    if (pending.length > 0) {
      bar.classList.remove("hidden");
      count.textContent = pending.length + " تصمیم آمادهٔ انتقال است.";
    } else {
      bar.classList.add("hidden");
    }
  }

  function setStatus(card, text, kind) {
    var el = card.querySelector("[data-status]");
    if (!el) return;
    el.textContent = text;
    el.className = "status" + (kind ? " " + kind : "");
  }

  function setBusy(card, busy) {
    card.querySelectorAll("button[data-action]").forEach(function (button) {
      button.disabled = busy;
    });
  }

  function handle(card, decision) {
    var postId = card.getAttribute("data-post");
    if (
      decision === "approved" &&
      card.getAttribute("data-hash") === "no" &&
      card.dataset.hashConfirmed !== "1"
    ) {
      // تأیید بدون هش یعنی تأیید به متنِ مشخص گره نمی‌خورد؛ یک تأیید دوم می‌خواهیم.
      card.dataset.hashConfirmed = "1";
      setStatus(
        card,
        "این پست هش payload ندارد؛ تأیید به متن مشخص گره نمی‌خورد. اگر مطمئنی، یک‌بار دیگر «تأیید» را بزن.",
        "err"
      );
      return;
    }
    var noteInput = card.querySelector("input[type=text]");
    var record = buildRecord(postId, decision, noteInput ? noteInput.value : "");
    setBusy(card, true);
    setStatus(card, "در حال ثبت…", "");

    var isHttp = location.protocol === "http:" || location.protocol === "https:";
    if (!isHttp) {
      // file:// — مرورگر اجازهٔ نوشتن روی دیسک نمی‌دهد؛ تصمیم در همین صفحه می‌ماند.
      pending = pending.filter(function (item) { return item.postId !== postId; });
      pending.push(record);
      writeLocal(pending);
      refreshExport();
      setBusy(card, false);
      setStatus(card, "ثبت شد (در حافظهٔ همین صفحه). برای نوشتن فایل، decisions.json را بگیر.", "done");
      return;
    }

    fetch("/approve", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(record)
    })
      .then(function (response) {
        return response.json().then(function (payload) {
          return { status: response.status, payload: payload };
        });
      })
      .then(function (result) {
        setBusy(card, false);
        if (result.status === 200 && result.payload && result.payload.ok) {
          var label = decision === "approved" ? "تأیید" : decision === "rejected" ? "رد" : "تعویق";
          setStatus(card, label + " ثبت شد — پرونده نوشته شد.", "done");
        } else {
          var message = (result.payload && result.payload.error) || "ثبت نشد.";
          setStatus(card, "خطا: " + message, "err");
        }
      })
      .catch(function (error) {
        setBusy(card, false);
        setStatus(card, "خطای شبکه: " + error.message + " — از --serve استفاده کن یا decisions.json بگیر.", "err");
      });
  }

  document.querySelectorAll(".card").forEach(function (card) {
    card.querySelectorAll("button[data-action]").forEach(function (button) {
      button.addEventListener("click", function () {
        handle(card, button.getAttribute("data-action"));
      });
    });
  });

  // اگر از طریق http سرو می‌شود، تصویرها از /content/ خوانده می‌شوند.
  if (location.protocol === "http:" || location.protocol === "https:") {
    document.querySelectorAll("img[data-http]").forEach(function (img) {
      var alt = img.getAttribute("data-http");
      if (alt) img.src = alt;
    });
  }

  // تب‌های زبان
  var tabs = Array.prototype.slice.call(document.querySelectorAll(".tab"));
  function selectTab(tab) {
    tabs.forEach(function (other) {
      var active = other === tab;
      other.setAttribute("aria-selected", active ? "true" : "false");
      other.tabIndex = active ? 0 : -1;
    });
    var locale = tab.getAttribute("data-locale");
    document.querySelectorAll(".card").forEach(function (card) {
      var locales = (card.getAttribute("data-locales") || "").split(/\\s+/);
      var show = locale === "all" || locales.indexOf(locale) !== -1;
      card.classList.toggle("hidden", !show);
    });
    var visible = document.querySelectorAll(".card:not(.hidden)").length;
    var help = document.getElementById("tab-help");
    if (help) help.textContent = visible + " پست در این زبان.";
  }
  tabs.forEach(function (tab, index) {
    tab.addEventListener("click", function () { selectTab(tab); });
    tab.addEventListener("keydown", function (event) {
      var step = event.key === "ArrowRight" ? -1 : event.key === "ArrowLeft" ? 1 : 0;
      if (!step) return;
      event.preventDefault();
      var next = tabs[(index + step + tabs.length) % tabs.length];
      next.focus();
      selectTab(next);
    });
  });

  var exportButton = document.getElementById("export-btn");
  if (exportButton) {
    exportButton.addEventListener("click", function () {
      var bundle = {
        schemaVersion: 1,
        generatedAt: new Date().toISOString(),
        source: "review/index.html",
        decisions: pending
      };
      var blob = new Blob([JSON.stringify(bundle, null, 2)], { type: "application/json" });
      var url = URL.createObjectURL(blob);
      var link = document.createElement("a");
      link.href = url;
      link.download = "decisions.json";
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      setTimeout(function () { URL.revokeObjectURL(url); }, 4000);
    });
  }

  refreshExport();
})();
</script>
</body>
</html>
`;
}

/**
 * صفحه را روی دیسک می‌نویسد.
 * @param {{states: string[], approver: string}} options
 * @returns {{ok: boolean, posts: number, file: string, error?: string, found: boolean}}
 */
function buildPage(options) {
  const policy = approvalPolicy();
  const loaded = loadReviewPosts(options.states);
  const page = renderPage({
    posts: loaded.posts,
    approvals: existingApprovals(),
    states: options.states,
    error: loaded.ok ? null : loaded.error ?? 'خطای نامشخص',
    approver: options.approver,
    policy,
    paused: has(P.paused),
    dryRun: has(P.dryRun),
    generatedAt: new Date().toISOString(),
    calendarOk: loaded.ok,
  });
  try {
    fs.mkdirSync(path.dirname(P.page), { recursive: true });
    fs.writeFileSync(P.page, page, 'utf8');
    return { ok: true, posts: loaded.posts.length, file: P.page, found: loaded.found };
  } catch (error) {
    return { ok: false, posts: 0, file: P.page, error: error.message, found: loaded.found };
  }
}

// ---------------------------------------------------------------------------
// ۴) سرور محلی (اختیاری)
// ---------------------------------------------------------------------------

/**
 * فایل امن داخل content/ را می‌خواند.
 * @param {string} requestPath مسیر بعد از /content/
 * @returns {string|null} مسیر مطلق امن یا null
 */
function safeContentFile(requestPath) {
  const decoded = decodeURIComponent(requestPath);
  if (decoded.includes('\0')) return null;
  const candidate = path.resolve(P.content, `.${path.sep}${decoded.replace(/^[\\/]+/, '')}`);
  const relative = path.relative(P.content, candidate);
  if (relative.startsWith('..') || path.isAbsolute(relative)) return null;
  if (!has(candidate)) return null;
  try {
    if (!fs.statSync(candidate).isFile()) return null;
  } catch {
    return null;
  }
  return candidate;
}

/** @type {Record<string, string>} */
const MIME = {
  '.png': 'image/png',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.webp': 'image/webp',
  '.gif': 'image/gif',
  '.svg': 'image/svg+xml',
  '.mp4': 'video/mp4',
  '.webm': 'video/webm',
  '.json': 'application/json; charset=utf-8',
};

/**
 * @param {number} port
 * @param {{states: string[], approver: string}} options
 * @returns {Promise<import('node:http').Server>}
 */
function startServer(port, options) {
  const policy = approvalPolicy();

  const server = createServer((request, response) => {
    const url = new URL(request.url ?? '/', `http://127.0.0.1:${port}`);
    const method = request.method ?? 'GET';

    /** @param {number} status @param {string} body @param {string} type */
    const send = (status, body, type = 'text/plain; charset=utf-8') => {
      response.writeHead(status, {
        'Content-Type': type,
        'Cache-Control': 'no-store',
        'X-Content-Type-Options': 'nosniff',
      });
      response.end(body);
    };

    if (method === 'GET' && (url.pathname === '/' || url.pathname === '/index.html')) {
      if (!has(P.page)) {
        send(500, 'صفحه ساخته نشده است. دوباره اجرا کن: node review\\review.mjs --serve');
        return;
      }
      send(200, fs.readFileSync(P.page, 'utf8'), 'text/html; charset=utf-8');
      return;
    }

    if (method === 'GET' && url.pathname === '/healthz') {
      send(200, 'ok');
      return;
    }

    if (method === 'GET' && url.pathname.startsWith('/content/')) {
      const file = safeContentFile(url.pathname.slice('/content/'.length));
      if (!file) {
        send(404, 'پیدا نشد');
        return;
      }
      response.writeHead(200, {
        'Content-Type': MIME[path.extname(file).toLowerCase()] ?? 'application/octet-stream',
        'Cache-Control': 'no-store',
      });
      fs.createReadStream(file).pipe(response);
      return;
    }

    if (method === 'POST' && url.pathname === '/approve') {
      /** @type {Buffer[]} */
      const chunks = [];
      let size = 0;
      request.on('data', (chunk) => {
        size += chunk.length;
        if (size > MAX_BODY_BYTES) {
          send(413, JSON.stringify({ ok: false, error: 'بدنهٔ درخواست بزرگ است.' }), 'application/json');
          request.destroy();
          return;
        }
        chunks.push(chunk);
      });
      request.on('end', () => {
        if (size > MAX_BODY_BYTES) return;
        /** @type {any} */
        let payload;
        try {
          payload = JSON.parse(Buffer.concat(chunks).toString('utf8'));
        } catch {
          send(400, JSON.stringify({ ok: false, error: 'JSON معتبر نیست.' }), 'application/json');
          return;
        }
        const loaded = loadReviewPosts(options.states);
        const allowed = new Set(loaded.posts.map((post) => post.id));
        const result = writeDecision(payload, policy, allowed);
        if (result.ok) {
          const record = result.record;
          process.stdout.write(
            `[OK]  تصمیم ثبت شد: ${record.postId} → ${record.decision} (${record.approver})\n`,
          );
          send(200, JSON.stringify({ ok: true, record }), 'application/json');
        } else {
          send(result.status, JSON.stringify({ ok: false, error: result.error }), 'application/json');
        }
      });
      return;
    }

    send(404, 'پیدا نشد');
  });

  return new Promise((resolve, reject) => {
    server.once('error', reject);
    server.listen(port, '127.0.0.1', () => resolve(server));
  });
}

// ---------------------------------------------------------------------------
// ۵) ورودی فایل تصمیم‌ها
// ---------------------------------------------------------------------------

/**
 * @param {string} file
 * @param {{states: string[], approver: string}} options
 * @returns {{written: number, failed: number, errors: string[]}}
 */
function ingestDecisions(file, options) {
  const parsed = readJson(path.isAbsolute(file) ? file : path.resolve(process.cwd(), file));
  if (!parsed.ok) {
    return { written: 0, failed: 1, errors: [`خواندن ${file} ممکن نشد — ${parsed.error}`] };
  }
  const list = Array.isArray(parsed.value)
    ? parsed.value
    : Array.isArray(parsed.value?.decisions)
      ? parsed.value.decisions
      : null;
  if (!list) {
    return { written: 0, failed: 1, errors: ['ساختار فایل باید آرایه یا { decisions: [] } باشد.'] };
  }
  const policy = approvalPolicy();
  const loaded = loadReviewPosts(options.states);
  const allowed = new Set(loaded.posts.map((post) => post.id));
  const seen = new Set();
  const errors = [];
  let written = 0;
  // اول همه را اعتبارسنجی می‌کنیم، بعد می‌نویسیم (نیمه‌کاره نمی‌ماند).
  /** @type {any[]} */
  const valid = [];
  for (const [index, item] of list.entries()) {
    const postId = String(item?.postId ?? '');
    if (!POST_ID_PATTERN.test(postId)) {
      errors.push(`ردیف ${index + 1}: شناسهٔ پست نامعتبر.`);
      continue;
    }
    if (seen.has(postId)) {
      errors.push(`ردیف ${index + 1}: برای «${postId}» بیش از یک تصمیم آمده؛ آخرین را نگه دار.`);
      continue;
    }
    if (!allowed.has(postId)) {
      errors.push(`ردیف ${index + 1}: «${postId}» در صف تأیید فعلی نیست (شاید قبلاً تأیید شده).`);
      continue;
    }
    if (!['approved', 'rejected', 'snoozed'].includes(String(item?.decision))) {
      errors.push(`ردیف ${index + 1}: تصمیم «${item?.decision}» مجاز نیست.`);
      continue;
    }
    seen.add(postId);
    valid.push({ ...item, approver: item?.approver || options.approver });
  }
  for (const item of valid) {
    const result = writeDecision(item, policy, allowed);
    if (result.ok) written += 1;
    else errors.push(`${item.postId}: ${result.error}`);
  }
  return { written, failed: errors.length, errors };
}

// ---------------------------------------------------------------------------
// ۶) خط فرمان
// ---------------------------------------------------------------------------

/**
 * ساخت صفحه + سرو کردن محلی + انتظار برای Ctrl+C.
 * این تابع جدا شد تا `scripts/review-server.mjs` هم بدون کپی‌کردن منطق،
 * دقیقاً همین سرور را بالا بیاورد.
 *
 * @param {{states: string[], approver: string, port?: number}} input
 * @returns {Promise<number>}
 */
export async function servePage(input) {
  const port = Number(input?.port ?? DEFAULT_PORT) || DEFAULT_PORT;
  headLine('۲) سرور محلی');
  try {
    const server = await startServer(port, { states: input.states, approver: input.approver });
    const url = `http://127.0.0.1:${port}/`;
    okLine(`صفحه روی ${url} آماده است.`);
    infoLine('دکمه‌ها پروندهٔ تأیید را مستقیم می‌نویسند: runtime\\approvals\\<postId>.json');
    infoLine('برای توقف: Ctrl+C در همین پنجره.');
    const shutdown = () => {
      infoLine('سرور بسته شد.');
      server.close(() => process.exit(0));
      setTimeout(() => process.exit(0), 1500).unref();
    };
    process.on('SIGINT', shutdown);
    process.on('SIGTERM', shutdown);
    return new Promise(() => {
      /* تا وقتی Ctrl+C نخورد برنمی‌گردد */
    });
  } catch (error) {
    badLine(`سرور بالا نیامد: ${error.message}`);
    infoLine('اگر پورت اشغال است: --port=8100 بده.');
    return 1;
  }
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
 * @returns {Promise<number>}
 */
async function main() {
  const { flags, rest } = parseArgs(process.argv);
  const approver =
    String(flags.approver ?? process.env.SOCIAL_STUDIO_APPROVER ?? DEFAULT_APPROVER).trim() ||
    DEFAULT_APPROVER;
  const stateFlag = String(flags.states ?? 'validated')
    .split(',')
    .map((state) => state.trim())
    .filter(Boolean);
  const states = stateFlag.length > 0 ? stateFlag : ['validated'];

  say('Social Studio — صفحهٔ مرور و تأیید');

  // ۱) ورودی فایل تصمیم‌ها
  if (flags['from-file']) {
    const file = typeof flags['from-file'] === 'string' ? flags['from-file'] : rest[0];
    if (!file) {
      badLine('نام فایل را بده:  node review\\review.mjs --from-file decisions.json');
      return 1;
    }
    headLine('۱) خواندن تصمیم‌ها');
    infoLine(`فایل: ${file}`);
    const result = ingestDecisions(file, { states, approver });
    for (const error of result.errors) badLine(error);
    if (result.written > 0) okLine(`${result.written} پروندهٔ تأیید نوشته شد در ${P.approvals}`);
    if (result.failed > 0) {
      badLine(`${result.failed} ردیف پذیرفته نشد.`);
      return 1;
    }
    okLine('همهٔ تصمیم‌ها ثبت شد.');
    infoLine('یادآوری: انتقال وضعیت پست در تقویم کار گردش‌کار تأیید است، نه این صفحه.');
    return 0;
  }

  // ۲) فقط فهرست در ترمینال
  if (flags.list) {
    headLine('پست‌های در صف');
    const loaded = loadReviewPosts(states);
    if (!loaded.ok) {
      badLine(loaded.error ?? 'خواندن تقویم ممکن نشد.');
      return 1;
    }
    if (loaded.posts.length === 0) {
      infoLine(`هیچ پستی در حالت ${states.join('/')} نیست.`);
      return 0;
    }
    for (const post of loaded.posts) {
      infoLine(`${post.id} | ${post.locale} | ${post.targets.map((target) => target.platformId).join(', ')}`);
    }
    return 0;
  }

  // ۳) ساخت صفحه
  headLine('۱) ساخت صفحه');
  const built = buildPage({ states, approver });
  if (!built.ok) {
    badLine(`نوشتن صفحه ممکن نشد: ${built.error}`);
    return 1;
  }
  okLine(`صفحه ساخته شد: ${built.file}`);
  if (built.posts === 0) {
    if (!built.found) warnLine('calendar.json نیست؛ صفحه با حالت «محتوا خوانده نشد» ساخته شد.');
    else infoLine('هیچ پستی در صف تأیید نیست؛ صفحه با حالت خالی ساخته شد.');
  } else {
    infoLine(`${built.posts} پست در صف تأیید روی صفحه است.`);
  }

  // ۴) سرو کردن
  if (flags.serve) {
    return servePage({ states, approver, port: Number(flags.port ?? DEFAULT_PORT) });
  }

  // ۵) حالت file://
  headLine('۲) نحوهٔ استفاده');
  infoLine(`این فایل را در مرورگر باز کن: ${P.page}`);
  infoLine('در حالت file:// مرورگر اجازهٔ نوشتن فایل نمی‌دهد؛ بعد از تصمیم‌ها دکمهٔ');
  infoLine('«دریافت decisions.json» را بزن و بعد این را اجرا کن:');
  infoLine('  node review\\review.mjs --from-file decisions.json');
  infoLine('یا از اول با سرور محلی کار کن:  node review\\review.mjs --serve');
  const paused = has(P.paused);
  const dryRun = has(P.dryRun);
  if (paused) warnLine('PAUSED فعال است: حتی با تأیید، چیزی منتشر نمی‌شود.');
  if (!dryRun) warnLine('DRY_RUN نیست: تأیید یعنی انتشار واقعی.');
  return 0;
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

export { main, buildPage, writeDecision, loadReviewPosts, renderPage, ingestDecisions };
