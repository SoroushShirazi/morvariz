/**
 * @file x.mjs — آداپتور X (توییتر).
 *
 * متن با POST /2/tweets و رسانه با endpoint آپلود v2. متن سقف ۲۸۰ کاراکتر دارد،
 * مگر حساب اشتراک طولانی‌تر داشته باشد که این آداپتور روی آن حساب نمی‌کند.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiFailure, bearer, apiBase, assetBytes } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'api.x.com', pathPrefix: '/2/tweets', purpose: 'create' },
  { method: 'GET', host: 'api.x.com', pathPrefix: '/2/tweets/', purpose: 'read' },
  { method: 'POST', host: 'api.x.com', pathPrefix: '/2/media/upload', purpose: 'upload' }
];
export const kind = 'x';

/**
 * انتشار یک پست در X.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const auth = bearer(account, 'X');
  if (auth.ok === false) return auth;

  const base = apiBase(account, 'https://api.x.com');
  const text = caption(post, locale);
  const warnings = [];

  if (Array.from(text).length > 280) {
    return fail('X_TEXT_TOO_LONG', `متن X ${Array.from(text).length} کاراکتر است؛ سقف ۲۸۰ کاراکتر است.`);
  }

  /** @type {string[]} */
  const mediaIds = [];
  const media = [...mediaOf(post, 'image'), ...mediaOf(post, 'video')].slice(0, 4);
  for (const asset of media) {
    const uploaded = await uploadMedia({ asset, account, base, http });
    if (uploaded.ok === false) return uploaded;
    mediaIds.push(uploaded.mediaId);
  }

  /** @type {Record<string, any>} */
  const body = { text };
  if (mediaIds.length > 0) body.media = { media_ids: mediaIds };

  const created = await request(http, `${base}/2/tweets`, {
    method: 'POST',
    headers: { ...auth.headers, 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!created.ok) return apiFailure(created, 'X_POST_FAILED', 'X');

  const remoteId = String(created.data?.data?.id ?? '');
  if (!remoteId) return fail('X_NO_ID', 'X توییت را پذیرفت ولی شناسه نداد.');

  return {
    ok: true,
    remoteId,
    url: `https://x.com/i/web/status/${remoteId}`,
    warnings,
    raw: created.data ?? null,
  };
}

/**
 * آپلود رسانه به X و گرفتن media id.
 * @param {{asset: Record<string, any>, account: Record<string, any>, base: string, http: typeof fetch}} input
 * @returns {Promise<{ok: true, mediaId: string} | {ok: false, error: Record<string, any>}>}
 */
async function uploadMedia({ asset, account, base, http }) {
  const bytes = await assetBytes(asset, account, http);
  if (bytes.ok === false) return bytes;

  // VERIFY: endpoint آپلود رسانهٔ v2 (POST /2/media/upload) و نام فیلد فرم
  // (`media`) باید با مستندات فعلی X تأیید شود. اگر حساب فقط OAuth 2.0
  // کاربر داشته باشد، این مسیر کار می‌کند؛ مسیر قدیمی v1.1 به امضای OAuth 1.0a
  // نیاز دارد که در این آداپتور پیاده نشده است.
  const form = new FormData();
  form.append('media', new Blob([bytes.bytes], { type: bytes.contentType }), bytes.fileName);
  form.append('media_category', asset.type === 'video' ? 'tweet_video' : 'tweet_image');
  form.append('media_type', bytes.contentType);

  const uploaded = await request(http, `${base}/2/media/upload`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${account.accessToken}` },
    body: form,
    timeoutMs: 180000,
  });
  if (!uploaded.ok) return apiFailure(uploaded, 'X_MEDIA_UPLOAD_FAILED', 'X');

  const mediaId = uploaded.data?.data?.id ?? uploaded.data?.media_id_string ?? uploaded.data?.id;
  if (!mediaId) return fail('X_MEDIA_NO_ID', 'آپلود رسانه در X شناسه نداد.');
  return { ok: true, mediaId: String(mediaId) };
}

/**
 * بررسی خواندنی بودن یک توییت.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  const auth = bearer(account, 'X');
  if (auth.ok === false) return auth;
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ توییت برای بررسی لازم است.');

  const base = apiBase(account, 'https://api.x.com');
  const result = await request(
    http,
    `${base}/2/tweets/${encodeURIComponent(remoteId)}?tweet.fields=created_at,text`,
    { headers: auth.headers },
  );
  if (!result.ok) return apiFailure(result, 'X_VERIFY_FAILED', 'X');

  return {
    ok: true,
    verified: true,
    remoteId,
    url: `https://x.com/i/web/status/${remoteId}`,
    raw: result.data ?? null,
  };
}
