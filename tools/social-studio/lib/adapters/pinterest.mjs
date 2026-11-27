/**
 * @file pinterest.mjs — آداپتور پینترست (API v5).
 *
 * هر پین به یک بورد می‌رود و تصویر اجباری است. تصویر یا از URL عمومی
 * خوانده می‌شود یا به شکل base64 از فایل محلی فرستاده می‌شود.
 */

import { caption, contentFor, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, apiBase, assetBytes } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'api.pinterest.com', pathPrefix: '/v5/pins', purpose: 'create' },
  { method: 'GET', host: 'api.pinterest.com', pathPrefix: '/v5/pins/', purpose: 'read' }
];
export const kind = 'pinterest';

/**
 * انتشار یک پین.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'پینترست');
  if (auth.ok === false) return auth;

  const boardId = account?.boardId;
  if (!boardId) return fail('MISSING_BOARD_ID', 'شناسهٔ بورد پینترست در accounts.json خالی است.');

  const images = mediaOf(post, 'image');
  if (images.length === 0) return fail('IMAGE_REQUIRED', 'پینترست بدون تصویر پین نمی‌سازد.');

  const image = images[0];
  const content = contentFor(post, locale);
  const title = (content.text.split('\n')[0] ?? '').slice(0, 100);

  /** @type {Record<string, any>} */
  let mediaSource;
  if (image.publicUrl) {
    mediaSource = { source_type: 'image_url', url: String(image.publicUrl) };
  } else {
    const bytes = await assetBytes(image, account, http);
    if (bytes.ok === false) return bytes;
    mediaSource = {
      source_type: 'image_base64',
      content_type: bytes.contentType,
      data: bytes.bytes.toString('base64'),
    };
  }

  const base = apiBase(account, 'https://api.pinterest.com');
  const created = await request(http, `${base}/v5/pins`, {
    method: 'POST',
    headers: { ...auth.headers, 'Content-Type': 'application/json' },
    body: JSON.stringify({
      board_id: String(boardId),
      title,
      description: caption(post, locale).slice(0, 800),
      ...(post?.link ? { link: String(post.link) } : {}),
      media_source: mediaSource,
    }),
  });
  if (!created.ok) return apiFailure(created, 'PINTEREST_CREATE_FAILED', 'پینترست');

  const remoteId = String(created.data?.id ?? '');
  if (!remoteId) return fail('PINTEREST_NO_ID', 'پینترست پین را ساخت ولی شناسه نداد.');

  return {
    ok: true,
    remoteId,
    url: `https://www.pinterest.com/pin/${remoteId}/`,
    warnings: [],
    raw: created.data ?? null,
  };
}

/**
 * بررسی خواندنی بودن پین.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'پینترست');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ پین برای بررسی لازم است.');

  const base = apiBase(account, 'https://api.pinterest.com');
  const result = await request(http, `${base}/v5/pins/${encodeURIComponent(remoteId)}`, { headers: auth.headers });
  if (!result.ok) return apiFailure(result, 'PINTEREST_VERIFY_FAILED', 'پینترست');

  return {
    ok: true,
    verified: true,
    remoteId,
    url: result.data?.link ?? `https://www.pinterest.com/pin/${remoteId}/`,
    raw: result.data ?? null,
  };
}
