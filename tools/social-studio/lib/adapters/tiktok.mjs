/**
 * @file tiktok.mjs — آداپتور تیک‌تاک (Content Posting API).
 *
 * جریان: init با اندازهٔ فایل و قطعه‌ها → PUT قطعه‌ها روی upload_url →
 * بررسی وضعیت با publish_id. تیک‌تاک ویدئوی محلی می‌خواهد، نه URL.
 *
 * آپلود قطعه‌ها هم از lib/http.mjs رد می‌شود؛ allowlist میزبان فقط
 * زیردامنه‌های رسمی tiktokapis را می‌پذیرد.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, assetBytes, httpFetch } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'open.tiktokapis.com', pathPrefix: '/v2/post/publish/', purpose: 'create' },
  // VERIFY: میزبان upload_url در پاسخ init؛ فقط زیردامنه‌های رسمی tiktokapis مجازند.
  { method: 'PUT', hostPattern: '^(open|open-upload|upload)\\.tiktokapis\\.com$', pathPrefix: '/', purpose: 'upload' }
];

export const kind = 'tiktok';

const API = 'https://open.tiktokapis.com';

/**
 * انتشار ویدئو در تیک‌تاک.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });

  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'تیک‌تاک');
  if (auth.ok === false) return auth;

  const videos = mediaOf(post, 'video');
  if (videos.length === 0) return fail('VIDEO_REQUIRED', 'تیک‌تاک بدون فایل ویدئو منتشر نمی‌شود.');

  const bytes = await assetBytes(videos[0], account, http);
  if (bytes.ok === false) return bytes;

  const size = bytes.bytes.length;
  if (size === 0) return fail('VIDEO_EMPTY', 'فایل ویدئو خالی است.');

  // قاعدهٔ تیک‌تاک: هر قطعه بین ۵ مگابایت و ۶۴ مگابایت. قطعهٔ ۱۰ مگابایتی امن است.
  const chunkSize = 10 * 1024 * 1024;
  const totalChunks = Math.max(1, Math.ceil(size / chunkSize));

  // VERIFY: privacy_level پیش‌فرض SELF_ONLY است؛ انتشار عمومی به کلاینت
  // تأییدشده (audited) نیاز دارد و ممکن است خطای scope برگرداند.
  const postInfo = {
    title: caption(post, locale).slice(0, 2200),
    privacy_level: account?.privacyLevel ?? 'SELF_ONLY',
    disable_comment: account?.disableComment === true,
    disable_duet: account?.disableDuet === true,
    disable_stitch: account?.disableStitch === true,
    video_cover_timestamp_ms: 1000,
  };

  const init = await request(http, `${API}/v2/post/publish/video/init/`, {
    method: 'POST',
    step: 'videoInit',
    headers: { ...auth.headers, 'Content-Type': 'application/json; charset=UTF-8' },
    body: JSON.stringify({
      post_info: postInfo,
      source_info: {
        source: 'FILE_UPLOAD',
        video_size: size,
        chunk_size: chunkSize,
        total_chunk_count: totalChunks,
      },
    }),
  });
  if (!init.ok) return apiFailure(init, 'TIKTOK_INIT_FAILED', 'تیک‌تاک');

  const publishId = init.data?.data?.publish_id;
  const uploadUrl = init.data?.data?.upload_url;
  if (!publishId || !uploadUrl) return fail('TIKTOK_INIT_SHAPE', 'پاسخ آغاز انتشار تیک‌تاک شکل مورد انتظار را نداشت.');

  for (let index = 0; index < totalChunks; index += 1) {
    const start = index * chunkSize;
    const end = Math.min(size, start + chunkSize) - 1;
    const chunk = bytes.bytes.subarray(start, end + 1);
    const upload = await httpFetch(http, uploadUrl, {
      method: 'PUT',
      step: `uploadChunk${index + 1}`,
      headers: {
        'Content-Type': bytes.contentType,
        'Content-Length': String(chunk.length),
        'Content-Range': `bytes ${start}-${end}/${size}`,
      },
      body: chunk,
      timeoutMs: 300000,
    });
    if (!upload.ok) {
      return fail(
        'TIKTOK_UPLOAD_FAILED',
        `آپلود قطعهٔ ${index + 1} از ${totalChunks} ناموفق بود (HTTP ${upload.status}).`,
        upload.status >= 500,
      );
    }
  }

  return {
    ok: true,
    remoteId: String(publishId),
    url: null,
    warnings: [
      'انتشار تیک‌تاک ناهمگام است؛ شناسهٔ پست نهایی بعد از پردازش از وضعیت خوانده می‌شود.',
      `سطح حریم خصوصی: ${postInfo.privacy_level}.`,
    ],
    raw: init.data ?? null,
  };
}

/**
 * بررسی وضعیت انتشار.
 * @param {{remoteId: string, account: Record<string, any>, http?: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ بررسی پست بدون آن ممکن نیست.');
  }

  const auth = bearer(account, 'تیک‌تاک');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ انتشار تیک‌تاک (publish_id) لازم است.');

  const result = await request(http, `${API}/v2/post/publish/status/fetch/`, {
    method: 'POST',
    step: 'statusFetch',
    headers: { ...auth.headers, 'Content-Type': 'application/json; charset=UTF-8' },
    body: JSON.stringify({ publish_id: remoteId }),
  });
  if (!result.ok) return apiFailure(result, 'TIKTOK_VERIFY_FAILED', 'تیک‌تاک');

  const status = result.data?.data?.status;
  return {
    ok: true,
    verified: status === 'PUBLISH_COMPLETE',
    remoteId,
    status: status ?? 'UNKNOWN',
    url: null,
    raw: result.data ?? null,
  };
}
