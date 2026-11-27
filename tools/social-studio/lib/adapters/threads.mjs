/**
 * @file threads.mjs — آداپتور تردز (Threads API).
 *
 * جریان دومرحله‌ای است: ساخت container و بعد threads_publish.
 * پیام متنی و یک تصویر/ویدئو پشتیبانی می‌شود؛ کاروسل به مرحلهٔ جدا نیاز دارد
 * که در این نسخه پیاده نشده است.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, apiBase } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'graph.threads.net', pathPrefix: '/v1.0/', purpose: 'create' },
  { method: 'GET', host: 'graph.threads.net', pathPrefix: '/v1.0/', purpose: 'read' }
];
export const kind = 'threads';

/**
 * آدرس پایهٔ نسخه‌دار.
 * @param {Record<string, any>} account
 * @returns {string}
 */
function baseOf(account) {
  const version = account?.apiVersion ?? 'v1.0';
  return `${apiBase(account, 'https://graph.threads.net')}/${version}`;
}

/**
 * انتشار یک پست تردز.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'تردز');
  if (auth.ok === false) return auth;

  const userId = account?.accountId;
  if (!userId) return fail('MISSING_THREADS_USER_ID', 'شناسهٔ کاربری تردز در accounts.json خالی است.');

  const base = baseOf(account);
  const text = caption(post, locale);
  if (Array.from(text).length > 500) {
    return fail('THREADS_TEXT_TOO_LONG', `متن تردز ${Array.from(text).length} کاراکتر است؛ سقف ۵۰۰ است.`);
  }

  const images = mediaOf(post, 'image');
  const videos = mediaOf(post, 'video');

  /** @type {Record<string, string>} */
  const params = { text };
  if (images.length > 0) {
    if (images.length > 1) {
      return fail('THREADS_CAROUSEL_UNSUPPORTED', 'کاروسل تردز در این آداپتور پیاده نشده است؛ فقط یک تصویر می‌رود.');
    }
    if (!images[0].publicUrl) return fail('THREADS_PUBLIC_URL_REQUIRED', 'تردز برای تصویر به URL عمومی نیاز دارد.');
    params.media_type = 'IMAGE';
    params.image_url = String(images[0].publicUrl);
  } else if (videos.length > 0) {
    if (!videos[0].publicUrl) return fail('THREADS_PUBLIC_URL_REQUIRED', 'تردز برای ویدئو به URL عمومی نیاز دارد.');
    params.media_type = 'VIDEO';
    params.video_url = String(videos[0].publicUrl);
  } else {
    params.media_type = 'TEXT';
  }

  const created = await request(http, `${base}/${userId}/threads`, {
    method: 'POST',
    headers: { ...auth.headers, 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams(params).toString(),
  });
  if (!created.ok) return apiFailure(created, 'THREADS_CONTAINER_FAILED', 'تردز');

  const creationId = created.data?.id;
  if (!creationId) return fail('THREADS_NO_CONTAINER_ID', 'تردز شناسهٔ container نداد.');

  // VERIFY: برای ویدئو باید وضعیت container تا FINISHED بررسی شود؛ فعلاً
  // بلافاصله publish می‌شود و خطای آماده‌نبودن به مالک برمی‌گردد.
  const published = await request(http, `${base}/${userId}/threads_publish`, {
    method: 'POST',
    headers: { ...auth.headers, 'Content-Type': 'application/x-www-form-urlencoded' },
    body: new URLSearchParams({ creation_id: String(creationId) }).toString(),
  });
  if (!published.ok) return apiFailure(published, 'THREADS_PUBLISH_FAILED', 'تردز');

  const remoteId = String(published.data?.id ?? '');
  if (!remoteId) return fail('THREADS_NO_ID', 'تردز پست را منتشر کرد ولی شناسه نداد.');

  return { ok: true, remoteId, url: null, warnings: [], raw: published.data ?? null };
}

/**
 * بررسی خواندنی بودن پست.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'تردز');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ پست تردز برای بررسی لازم است.');

  const base = baseOf(account);
  const result = await request(
    http,
    `${base}/${encodeURIComponent(remoteId)}?fields=id,text,permalink,timestamp`,
    { headers: auth.headers },
  );
  if (!result.ok) return apiFailure(result, 'THREADS_VERIFY_FAILED', 'تردز');

  return {
    ok: true,
    verified: true,
    remoteId,
    url: result.data?.permalink ?? null,
    raw: result.data ?? null,
  };
}
