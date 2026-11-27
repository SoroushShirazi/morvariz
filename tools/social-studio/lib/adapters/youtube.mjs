/**
 * @file youtube.mjs — آداپتور یوتیوب (Shorts).
 *
 * آپلود ویدئو با روش resumable است: یک درخواست آغاز که Location می‌دهد،
 * بعد PUT بایت‌ها روی همان آدرس. هیچ آپلود تصویری در این آداپتور نیست.
 */

import { caption, contentFor, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, assetBytes, httpFetch } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'www.googleapis.com', pathPrefix: '/upload/youtube/v3/videos', purpose: 'upload' },
  { method: 'PUT', host: 'www.googleapis.com', pathPrefix: '/upload/youtube/v3/videos', purpose: 'upload' },
  { method: 'GET', host: 'www.googleapis.com', pathPrefix: '/youtube/v3/videos', purpose: 'read' }
];
export const kind = 'youtube';

const UPLOAD_URL = 'https://www.googleapis.com/upload/youtube/v3/videos';
const API_URL = 'https://www.googleapis.com/youtube/v3/videos';

/**
 * انتشار ویدئوی کوتاه.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'یوتیوب');
  if (auth.ok === false) return auth;

  const videos = mediaOf(post, 'video');
  if (videos.length === 0) return fail('VIDEO_REQUIRED', 'یوتیوب بدون فایل ویدئو منتشر نمی‌شود.');

  const asset = videos[0];
  const bytes = await assetBytes(asset, account, http);
  if (bytes.ok === false) return bytes;

  const content = contentFor(post, locale);
  const title = Array.from(content.text.split('\n')[0] ?? '').slice(0, 100).join('') || `Morvariz — ${post.id ?? ''}`;
  const description = caption(post, locale).slice(0, 5000);
  // برچسب‌ها بدون # به API می‌روند؛ متن کپشن # را نگه می‌دارد.
  const tags = content.hashtags.map((tag) => tag.replace(/^#/, '')).filter(Boolean).slice(0, 15);

  // privacyStatus پیش‌فرض private است تا هیچ ویدئویی بدون تصمیم صریح عمومی نشود.
  const privacyStatus = account?.privacyStatus ?? 'private';

  // VERIFY: categoryId پیش‌فرض 22 (People & Blogs) است؛ اگر دستهٔ مناسب‌تری
  // لازم است، در accounts.json با کلید categoryId عوض شود.
  const init = await httpFetch(http, `${UPLOAD_URL}?uploadType=resumable&part=snippet,status`, {
    method: 'POST',
    headers: {
      ...auth.headers,
      'Content-Type': 'application/json; charset=UTF-8',
      'X-Upload-Content-Length': String(bytes.bytes.length),
      'X-Upload-Content-Type': bytes.contentType,
    },
    body: JSON.stringify({
      snippet: { title, description, tags, categoryId: account?.categoryId ?? '22' },
      status: { privacyStatus, selfDeclaredMadeForKids: false },
    }),
    signal: AbortSignal.timeout(60000),
  });

  if (!init.ok) {
    const text = await init.text();
    return apiFailure({ ok: false, status: init.status, data: safeJson(text), text }, 'YOUTUBE_INIT_FAILED', 'یوتیوب');
  }

  const location = init.headers.get('location');
  if (!location) return fail('YOUTUBE_NO_UPLOAD_URL', 'یوتیوب آدرس آپلود (Location) برنگرداند.');

  const upload = await httpFetch(http, location, {
    method: 'PUT',
    headers: { 'Content-Type': bytes.contentType, 'Content-Length': String(bytes.bytes.length) },
    body: bytes.bytes,
    timeoutMs: 600000,
  });

  if (!upload.ok) {
    const text = await upload.text();
    return apiFailure({ ok: false, status: upload.status, data: safeJson(text), text }, 'YOUTUBE_UPLOAD_FAILED', 'یوتیوب');
  }

  const data = await upload.json();
  const remoteId = String(data?.id ?? '');
  if (!remoteId) return fail('YOUTUBE_NO_ID', 'یوتیوب ویدئو را پذیرفت ولی شناسه نداد.');

  return {
    ok: true,
    remoteId,
    url: `https://www.youtube.com/shorts/${remoteId}`,
    warnings: [
      'تشخیص Shorts با نسبت تصویر و مدت ویدئو انجام می‌شود، نه با برچسب دستی.',
      `وضعیت حریم خصوصی روی «${privacyStatus}» تنظیم شد.`,
    ],
    raw: data ?? null,
  };
}

/**
 * خواندن JSON با fallback به null.
 * @param {string} text
 * @returns {any}
 */
function safeJson(text) {
  try {
    return JSON.parse(text);
  } catch {
    return text;
  }
}

/**
 * بررسی وضعیت ویدئو.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'یوتیوب');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ ویدئو برای بررسی لازم است.');

  const result = await request(
    http,
    `${API_URL}?part=status,snippet&id=${encodeURIComponent(remoteId)}`,
    { headers: auth.headers },
  );
  if (!result.ok) return apiFailure(result, 'YOUTUBE_VERIFY_FAILED', 'یوتیوب');

  const item = result.data?.items?.[0];
  if (!item) return fail('YOUTUBE_NOT_FOUND', 'ویدئو با این شناسه پیدا نشد.', true);

  return {
    ok: true,
    verified: true,
    remoteId,
    url: `https://www.youtube.com/shorts/${remoteId}`,
    raw: item,
  };
}
