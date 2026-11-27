/**
 * @file meta.mjs — آداپتور متا: اینستاگرام و صفحهٔ فیسبوک.
 *
 * هر دو روی Graph API کار می‌کنند ولی جریانشان فرق دارد:
 * اینستاگرام دومرحله‌ای است (container → media_publish)، فیسبوک یک‌مرحله‌ای.
 * اینستاگرام فقط URL عمومی می‌پذیرد؛ فایل محلی را خودش آپلود نمی‌کند.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, apiBase } from './_util.mjs';

export const allowedEndpoints = [
  // VERIFY: اگر apiBase در accounts.json عوض شود، همین allowlist باید همراهش عوض شود.
  { method: 'POST', host: 'graph.facebook.com', pathPrefix: '/', purpose: 'create' },
  { method: 'GET', host: 'graph.facebook.com', pathPrefix: '/', purpose: 'read' }
];
export const kind = 'meta';

/**
 * نسخهٔ Graph API؛ در accounts.json قابل بازنویسی است.
 * @param {Record<string, any>} account
 * @returns {string}
 */
function graphBase(account) {
  const version = account?.apiVersion ?? 'v23.0';
  return `${apiBase(account, 'https://graph.facebook.com')}/${version}`;
}

/**
 * انتشار پست؛ بر اساس شناسهٔ پلتفرم بین اینستاگرام و فیسبوک مسیر را انتخاب می‌کند.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'متا');
  if (auth.ok === false) return auth;

  const platformId = String(account?.platformId ?? '');
  const isInstagram = platformId.includes('instagram') || account?.channel === 'instagram';
  return isInstagram
    ? publishInstagram({ post, account, locale, http })
    : publishFacebook({ post, account, locale, http });
}

/**
 * اینستاگرام: ساخت container برای هر رسانه و بعد انتشار.
 * @param {{post: Record<string, any>, account: Record<string, any>, locale: string, http: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
async function publishInstagram({ post, account, locale, http }) {
  const userId = account?.accountId;
  if (!userId) return fail('MISSING_IG_USER_ID', 'شناسهٔ حساب اینستاگرام (IG user id) در accounts.json خالی است.');

  const base = graphBase(account);
  const headers = { Authorization: `Bearer ${account.accessToken}` };
  const text = caption(post, locale);
  const images = mediaOf(post, 'image');
  const videos = mediaOf(post, 'video');
  const warnings = [];

  const media = [...images, ...videos].slice(0, 10);
  if (media.length === 0) return fail('MEDIA_REQUIRED', 'اینستاگرام پست بدون تصویر یا ویدئو نمی‌پذیرد.');

  for (const asset of media) {
    if (!asset.publicUrl) {
      return fail(
        'IG_PUBLIC_URL_REQUIRED',
        'اینستاگرام فقط URL عمومی می‌پذیرد. برای دارایی محلی باید فایل روی یک آدرس عمومی باشد یا publicUrl در دارایی نوشته شود.',
      );
    }
  }

  const carousel = media.length > 1;

  /** @type {string[]} */
  const childIds = [];
  for (const asset of media) {
    const isVideo = asset.type === 'video';
    /** @type {Record<string, string>} */
    const params = {
      ...(isVideo ? { media_type: 'REELS', video_url: String(asset.publicUrl) } : { image_url: String(asset.publicUrl) }),
    };
    if (carousel) params.is_carousel_item = 'true';
    if (!carousel) params.caption = text;
    if (!isVideo && asset.altText) params.alt_text = String(asset.altText);

    // VERIFY: نام فیلد alt_text برای تصویر اینستاگرام در نسخهٔ فعلی Graph API.
    const created = await request(http, `${base}/${userId}/media`, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams(params).toString(),
    });
    if (!created.ok) return apiFailure(created, 'IG_CONTAINER_FAILED', 'اینستاگرام');
    if (!created.data?.id) return fail('IG_CONTAINER_NO_ID', 'اینستاگرام شناسهٔ container برنگرداند.');
    childIds.push(String(created.data.id));
  }

  let creationId;
  if (carousel) {
    const container = await request(http, `${base}/${userId}/media`, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
      body: new URLSearchParams({
        media_type: 'CAROUSEL',
        children: childIds.join(','),
        caption: text,
      }).toString(),
    });
    if (!container.ok) return apiFailure(container, 'IG_CAROUSEL_FAILED', 'اینستاگرام');
    creationId = String(container.data?.id ?? '');
  } else {
    creationId = childIds[0];
  }

  if (!creationId) return fail('IG_CONTAINER_NO_ID', 'container اینستاگرام ساخته نشد.');

  // VERIFY: برای ویدئو باید status_code تا FINISHED بررسی شود؛ این آداپتور
  // بلافاصله انتشار می‌دهد و خطای «Media not ready» را به مالک برمی‌گرداند.
  const published = await request(http, `${base}/${userId}/media_publish`, {
    method: 'POST',
    headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ creation_id: creationId }).toString(),
  });
  if (!published.ok) return apiFailure(published, 'IG_PUBLISH_FAILED', 'اینستاگرام');

  const remoteId = String(published.data?.id ?? '');
  if (!remoteId) return fail('IG_NO_ID', 'اینستاگرام پست را منتشر کرد ولی شناسه‌ای برنگرداند.');

  return {
    ok: true,
    remoteId,
    url: null,
    warnings: [...warnings, 'نشانی دائمی پست بعد از verify از فیلد permalink خوانده می‌شود.'],
    raw: published.data ?? null,
  };
}

/**
 * صفحهٔ فیسبوک: متن، عکس یا ویدئو.
 * @param {{post: Record<string, any>, account: Record<string, any>, locale: string, http: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
async function publishFacebook({ post, account, locale, http }) {
  const pageId = account?.pageId ?? account?.accountId;
  if (!pageId) return fail('MISSING_PAGE_ID', 'شناسهٔ صفحهٔ فیسبوک در accounts.json خالی است.');

  const base = graphBase(account);
  const headers = { Authorization: `Bearer ${account.accessToken}` };
  const text = caption(post, locale);
  const images = mediaOf(post, 'image');
  const videos = mediaOf(post, 'video');
  const warnings = [];

  const form = (params) => new URLSearchParams(params).toString();

  if (videos.length > 0) {
    const video = videos[0];
    if (!video.publicUrl) {
      return fail('FB_VIDEO_URL_REQUIRED', 'فیسبوک برای ویدئو به file_url عمومی نیاز دارد؛ فایل محلی در این آداپتور آپلود نمی‌شود.');
    }
    const created = await request(http, `${base}/${pageId}/videos`, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
      body: form({ file_url: video.publicUrl, description: text }),
    });
    if (!created.ok) return apiFailure(created, 'FB_VIDEO_FAILED', 'فیسبوک');
    return {
      ok: true,
      remoteId: String(created.data?.id ?? ''),
      url: null,
      warnings,
      raw: created.data ?? null,
    };
  }

  if (images.length === 1) {
    const image = images[0];
    if (!image.publicUrl) return fail('FB_IMAGE_URL_REQUIRED', 'فیسبوک برای عکس به url عمومی نیاز دارد.');
    const created = await request(http, `${base}/${pageId}/photos`, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
      body: form({ url: image.publicUrl, caption: text, published: 'true' }),
    });
    if (!created.ok) return apiFailure(created, 'FB_PHOTO_FAILED', 'فیسبوک');
    return {
      ok: true,
      remoteId: String(created.data?.post_id ?? created.data?.id ?? ''),
      url: null,
      warnings,
      raw: created.data ?? null,
    };
  }

  if (images.length > 1) {
    /** @type {string[]} */
    const mediaIds = [];
    for (const image of images) {
      if (!image.publicUrl) return fail('FB_IMAGE_URL_REQUIRED', 'فیسبوک برای عکس به url عمومی نیاز دارد.');
      // VERIFY: آپلود عکس با published=false و بعد attached_media در feed
      // طبق مستندات Pages API؛ شکل پاسخ (id) تأیید شود.
      const uploaded = await request(http, `${base}/${pageId}/photos`, {
        method: 'POST',
        headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
        body: form({ url: image.publicUrl, published: 'false' }),
      });
      if (!uploaded.ok) return apiFailure(uploaded, 'FB_CAROUSEL_UPLOAD_FAILED', 'فیسبوک');
      if (!uploaded.data?.id) return fail('FB_CAROUSEL_NO_ID', 'آپلود عکس کاروسل شناسه نداد.');
      mediaIds.push(String(uploaded.data.id));
    }
    const created = await request(http, `${base}/${pageId}/feed`, {
      method: 'POST',
      headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
      body: form({
        message: text,
        attached_media: JSON.stringify(mediaIds.map((id) => ({ media_fbid: id }))),
      }),
    });
    if (!created.ok) return apiFailure(created, 'FB_CAROUSEL_FAILED', 'فیسبوک');
    return { ok: true, remoteId: String(created.data?.id ?? ''), url: null, warnings, raw: created.data ?? null };
  }

  // VERIFY: ارسال لینک به‌صورت فیلد link در feed؛ فیسبوک ممکن است پیش‌نمایش را
  // خودش بازنویسی کند و این رفتار قابل کنترل نیست.
  const params = { message: text };
  if (post?.link) params.link = String(post.link);
  const created = await request(http, `${base}/${pageId}/feed`, {
    method: 'POST',
    headers: { ...headers, 'Content-Type': 'application/x-www-form-urlencoded' },
    body: form(params),
  });
  if (!created.ok) return apiFailure(created, 'FB_FEED_FAILED', 'فیسبوک');

  return { ok: true, remoteId: String(created.data?.id ?? ''), url: null, warnings, raw: created.data ?? null };
}

/**
 * بررسی خواندنی بودن پست.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'متا');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ پست متا برای بررسی لازم است.');

  const base = graphBase(account);
  const platformId = String(account?.platformId ?? '');
  const fields = platformId.includes('instagram') ? 'id,permalink,media_type,timestamp' : 'id,permalink_url,created_time,message';

  const result = await request(http, `${base}/${encodeURIComponent(remoteId)}?fields=${encodeURIComponent(fields)}`, {
    headers: { Authorization: `Bearer ${account.accessToken}` },
  });
  if (!result.ok) return apiFailure(result, 'META_VERIFY_FAILED', 'متا');

  return {
    ok: true,
    verified: true,
    remoteId,
    url: result.data?.permalink ?? result.data?.permalink_url ?? null,
    raw: result.data ?? null,
  };
}
