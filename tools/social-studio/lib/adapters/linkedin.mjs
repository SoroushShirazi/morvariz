/**
 * @file linkedin.mjs — آداپتور لینکدین (پروفایل شخصی و صفحهٔ شرکت).
 *
 * جریان رسمی: POST /rest/posts برای متن، و برای رسانه اول آپلود و بعد
 * ارجاع به URN تصویر/ویدئو در همان پست.
 *
 * نکته: نسخهٔ API با هدر LinkedIn-Version اعلام می‌شود (قالب YYYYMM).
 */

import { caption, contentFor, fail, simulated, localeOf, mediaOf, assetBytes, request, apiFailure, bearer, apiBase, httpFetch } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'api.linkedin.com', pathPrefix: '/rest/posts', purpose: 'create' },
  { method: 'GET', host: 'api.linkedin.com', pathPrefix: '/rest/posts/', purpose: 'read' },
  { method: 'POST', host: 'api.linkedin.com', pathPrefix: '/rest/images', purpose: 'upload' },
  { method: 'POST', host: 'api.linkedin.com', pathPrefix: '/rest/videos', purpose: 'upload' },
  { method: 'GET', host: 'api.linkedin.com', pathPrefix: '/rest/organizations/', purpose: 'read' },
  // VERIFY: میزبان واقعی uploadUrl تصویر/ویدئو با یک dry-run واقعی تأیید شود.
  { method: 'PUT', hostSuffix: '.licdn.com', pathPrefix: '/', purpose: 'upload' },
  { method: 'POST', host: 'www.linkedin.com', pathPrefix: '/media-upload/', purpose: 'upload' },
  { method: 'PUT', host: 'www.linkedin.com', pathPrefix: '/media-upload/', purpose: 'upload' }
];
export const kind = 'linkedin';

// VERIFY: نسخهٔ فعال LinkedIn Marketing API در سال ۲۰۲۶ باید از مستندات رسمی
// تأیید شود؛ نسخهٔ قدیمی خطای 426 برمی‌گرداند و مقدار درست در هدر اعلام می‌شود.
const LINKEDIN_VERSION = '202506';

/**
 * هدرهای مشترک لینکدین.
 * @param {Record<string, any>} account
 * @returns {Record<string, string>}
 */
function baseHeaders(account) {
  return {
    Authorization: `Bearer ${account.accessToken}`,
    'Content-Type': 'application/json',
    'X-Restli-Protocol-Version': '2.0.0',
    'LinkedIn-Version': account.linkedinVersion ?? LINKEDIN_VERSION,
  };
}

/**
 * انتشار یک پست در لینکدین.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'لینکدین');
  if (auth.ok === false) return auth;

  const author = account?.authorUrn ?? account?.accountId;
  if (!author || !/^urn:li:(person|organization):/.test(String(author))) {
    return fail('MISSING_AUTHOR_URN', 'شناسهٔ نویسندهٔ لینکدین باید URN شخص یا سازمان باشد (urn:li:person:… یا urn:li:organization:…).');
  }

  const base = apiBase(account, 'https://api.linkedin.com');
  const text = caption(post, locale);
  const images = mediaOf(post, 'image');
  const videos = mediaOf(post, 'video');
  const warnings = [];

  /** @type {Record<string, any>} */
  const body = {
    author: String(author),
    commentary: text,
    visibility: 'PUBLIC',
    distribution: {
      feedDistribution: 'MAIN_FEED',
      targetEntities: [],
      thirdPartyDistributionChannels: [],
    },
    lifecycleState: 'PUBLISHED',
    isReshareDisabledByAuthor: false,
  };

  if (images.length > 0) {
    if (images.length > 1) warnings.push('لینکدین در این آداپتور فقط تصویر اول را می‌فرستد؛ کاروسل چندتصویری پیاده‌سازی نشده است.');
    const uploaded = await uploadImage({ image: images[0], account, author: String(author), base, http });
    if (uploaded.ok === false) return uploaded;
    body.content = { media: { id: uploaded.imageUrn, altText: contentFor(post, locale).altText || undefined } };
  } else if (videos.length > 0) {
    const uploaded = await uploadVideo({ video: videos[0], account, author: String(author), base, http });
    if (uploaded.ok === false) return uploaded;
    body.content = { media: { id: uploaded.videoUrn } };
  }

  // VERIFY: نام و شکل endpoint پست‌ها (POST /rest/posts) و فیلد content.media.id
  // در نسخهٔ فعلی API تأیید شود.
  const created = await request(http, `${base}/rest/posts`, {
    method: 'POST',
    headers: baseHeaders(account),
    body: JSON.stringify(body),
  });

  if (!created.ok) return apiFailure(created, 'LINKEDIN_POST_FAILED', 'لینکدین');

  const remoteId = created.headers.get('x-restli-id') ?? created.data?.id ?? '';
  if (!remoteId) return fail('LINKEDIN_NO_ID', 'لینکدین پست را پذیرفت ولی شناسه‌ای برنگرداند؛ وضعیت باید دستی بررسی شود.');

  return {
    ok: true,
    remoteId: String(remoteId),
    url: `https://www.linkedin.com/feed/update/${encodeURIComponent(String(remoteId))}/`,
    warnings,
    raw: created.data ?? null,
  };
}

/**
 * آپلود تصویر و گرفتن URN تصویر.
 * @param {{image: Record<string, any>, account: Record<string, any>, author: string, base: string, http: typeof fetch}} input
 * @returns {Promise<{ok: true, imageUrn: string} | {ok: false, error: Record<string, any>}>}
 */
async function uploadImage({ image, account, author, base, http }) {
  // VERIFY: پارامتر action=initializeUpload و بدنهٔ initializeUploadRequest
  // در نسخهٔ فعلی API تأیید شود.
  const init = await request(http, `${base}/rest/images?action=initializeUpload`, {
    method: 'POST',
    headers: baseHeaders(account),
    body: JSON.stringify({ initializeUploadRequest: { owner: author } }),
  });
  if (!init.ok) return apiFailure(init, 'LINKEDIN_IMAGE_INIT_FAILED', 'لینکدین');

  const uploadUrl = init.data?.value?.uploadUrl;
  const imageUrn = init.data?.value?.image;
  if (!uploadUrl || !imageUrn) return fail('LINKEDIN_IMAGE_INIT_SHAPE', 'پاسخ آماده‌سازی آپلود تصویر شکل مورد انتظار را نداشت.');

  const bytes = await assetBytes(image, account, http);
  if (bytes.ok === false) return bytes;

  const upload = await httpFetch(http, uploadUrl, {
    method: 'PUT',
    headers: { Authorization: `Bearer ${account.accessToken}`, 'Content-Type': bytes.contentType },
    body: bytes.bytes,
    timeoutMs: 120000,
  });
  if (!upload.ok) {
    return fail('LINKEDIN_IMAGE_UPLOAD_FAILED', `آپلود تصویر به لینکدین ناموفق بود (HTTP ${upload.status}).`, upload.status >= 500);
  }

  return { ok: true, imageUrn: String(imageUrn) };
}

/**
 * آپلود ویدئو: initialize، PUT و finalize.
 * @param {{video: Record<string, any>, account: Record<string, any>, author: string, base: string, http: typeof fetch}} input
 * @returns {Promise<{ok: true, videoUrn: string} | {ok: false, error: Record<string, any>}>}
 */
async function uploadVideo({ video, account, author, base, http }) {
  const bytes = await assetBytes(video, account, http);
  if (bytes.ok === false) return bytes;

  // VERIFY: جریان سه‌مرحله‌ای ویدئو (initializeUpload / PUT / finalizeUpload)
  // باید با نسخهٔ فعلی مستندات تأیید شود؛ اندازهٔ قطعه و تعداد قطعه هم.
  const init = await request(http, `${base}/rest/videos?action=initializeUpload`, {
    method: 'POST',
    headers: baseHeaders(account),
    body: JSON.stringify({
      initializeUploadRequest: {
        owner: author,
        fileSizeBytes: bytes.bytes.length,
        uploadCaptions: false,
        uploadThumbnail: false,
      },
    }),
  });
  if (!init.ok) return apiFailure(init, 'LINKEDIN_VIDEO_INIT_FAILED', 'لینکدین');

  const instructions = init.data?.value?.uploadInstructions ?? [];
  const videoUrn = init.data?.value?.video;
  const uploadToken = init.data?.value?.uploadToken;
  if (instructions.length !== 1 || !videoUrn || !uploadToken) {
    return fail('LINKEDIN_VIDEO_CHUNKING', 'این ویدئو به بیش از یک قطعه نیاز دارد؛ آپلود چندقطعه‌ای لینکدین پیاده‌سازی نشده است.');
  }

  const upload = await httpFetch(http, instructions[0].uploadUrl, {
    method: 'PUT',
    headers: { Authorization: `Bearer ${account.accessToken}`, 'Content-Type': 'application/octet-stream' },
    body: bytes.bytes,
    timeoutMs: 300000,
  });
  if (!upload.ok) {
    return fail('LINKEDIN_VIDEO_UPLOAD_FAILED', `آپلود ویدئو به لینکدین ناموفق بود (HTTP ${upload.status}).`, upload.status >= 500);
  }

  const finalize = await request(http, `${base}/rest/videos?action=finalizeUpload`, {
    method: 'POST',
    headers: baseHeaders(account),
    body: JSON.stringify({
      finalizeUploadRequest: {
        video: videoUrn,
        uploadToken,
        uploadedPartIds: instructions.map((item) => item.uploadId).filter(Boolean),
      },
    }),
  });
  if (!finalize.ok) return apiFailure(finalize, 'LINKEDIN_VIDEO_FINALIZE_FAILED', 'لینکدین');

  return { ok: true, videoUrn: String(videoUrn) };
}

/**
 * بررسی خواندنی بودن یک پست.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'لینکدین');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ پست لینکدین برای بررسی لازم است.');

  const base = apiBase(account, 'https://api.linkedin.com');
  const result = await request(http, `${base}/rest/posts/${encodeURIComponent(remoteId)}`, {
    headers: baseHeaders(account),
  });

  if (!result.ok) return apiFailure(result, 'LINKEDIN_VERIFY_FAILED', 'لینکدین');
  return {
    ok: true,
    verified: true,
    remoteId,
    url: `https://www.linkedin.com/feed/update/${encodeURIComponent(remoteId)}/`,
    raw: result.data ?? null,
  };
}
