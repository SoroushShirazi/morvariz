/**
 * @file telegram.mjs — آداپتور تلگرام (و نمونه‌های سازگار: بله، ایتا).
 *
 * روش Bot API: هر متد یک مسیر /bot<token>/<method> است. متن با sendMessage،
 * یک عکس با sendPhoto، چند عکس با sendMediaGroup و ویدئو با sendVideo.
 *
 * همهٔ درخواست‌ها از lib/http.mjs رد می‌شوند؛ این فایل fetch مستقیم ندارد.
 *
 * هشدار صادقانه: Bot API راهی برای خواندن یک پیام با شناسه ندارد؛ پس verify
 * فقط دسترسی به کانال را تأیید می‌کند، نه خواندن پست را.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiFailure, apiBase, assetBytes } from './_util.mjs';

export const allowedEndpoints = [
  // VERIFY: دامنهٔ بله و ایتا با مستندات رسمی تأیید شود؛ فقط مسیر /bot مجاز است.
  { method: 'POST', hostPattern: '^(api\\.telegram\\.org|tapi\\.bale\\.ai|eitaa\\.com|api\\.eitaa\\.com)$', pathPrefix: '/bot', purpose: 'create' },
  { method: 'GET', hostPattern: '^(api\\.telegram\\.org|tapi\\.bale\\.ai|eitaa\\.com|api\\.eitaa\\.com)$', pathPrefix: '/bot', purpose: 'read' }
];

export const kind = 'telegram';

/**
 * انتشار پست در کانال تلگرام.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });

  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  const token = account?.accessToken;
  const chatId = account?.accountId ?? account?.channelId;
  if (!token) return fail('MISSING_TOKEN', 'توکن بات تلگرام در متغیر محیطی پیدا نشد.');
  if (!chatId) return fail('MISSING_CHAT_ID', 'شناسهٔ کانال تلگرام در accounts.json خالی است.');

  const base = apiBase(account, 'https://api.telegram.org');
  const text = caption(post, locale);
  const images = mediaOf(post, 'image');
  const videos = mediaOf(post, 'video');

  if (videos.length > 0) {
    return sendSingle({ base, token, method: 'sendVideo', field: 'video', chatId, text, asset: videos[0], account, http });
  }
  if (images.length === 1) {
    return sendSingle({ base, token, method: 'sendPhoto', field: 'photo', chatId, text, asset: images[0], account, http });
  }
  if (images.length > 1) {
    return sendGroup({ base, token, chatId, text, images, account, http });
  }

  const sent = await request(http, `${base}/bot${token}/sendMessage`, {
    method: 'POST',
    step: 'sendMessage',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ chat_id: chatId, text, disable_web_page_preview: false }),
  });
  if (!sent.ok) return apiFailure(sent, 'TELEGRAM_SEND_FAILED', 'تلگرام');

  return resultOf(sent.data?.result, account);
}

/**
 * ارسال یک رسانه (عکس یا ویدئو) با کپشن.
 * اگر دارایی URL عمومی داشته باشد JSON می‌فرستیم؛ وگرنه multipart با فایل محلی.
 * @param {{base: string, token: string, method: string, field: string, chatId: string, text: string, asset: Record<string, any>, account: Record<string, any>, http: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
async function sendSingle({ base, token, method, field, chatId, text, asset, account, http }) {
  const endpoint = `${base}/bot${token}/${method}`;

  if (asset.publicUrl) {
    const sent = await request(http, endpoint, {
      method: 'POST',
      step: method,
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ chat_id: chatId, [field]: asset.publicUrl, caption: text }),
    });
    if (!sent.ok) return apiFailure(sent, `TELEGRAM_${method.toUpperCase()}_FAILED`, 'تلگرام');
    return resultOf(sent.data?.result, account);
  }

  const bytes = await assetBytes(asset, account, http);
  if (bytes.ok === false) return bytes;

  const form = new FormData();
  form.append('chat_id', String(chatId));
  form.append('caption', text);
  form.append(field, new Blob([bytes.bytes], { type: bytes.contentType }), bytes.fileName);

  const sent = await request(http, endpoint, { method: 'POST', step: method, body: form, timeoutMs: 180000 });
  if (!sent.ok) return apiFailure(sent, `TELEGRAM_${method.toUpperCase()}_FAILED`, 'تلگرام');
  return resultOf(sent.data?.result, account);
}

/**
 * ارسال چند عکس به شکل آلبوم.
 * @param {{base: string, token: string, chatId: string, text: string, images: Array<Record<string, any>>, account: Record<string, any>, http: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
async function sendGroup({ base, token, chatId, text, images, account, http }) {
  const form = new FormData();
  form.append('chat_id', String(chatId));

  /** @type {Array<Record<string, any>>} */
  const media = [];
  for (let index = 0; index < images.length; index += 1) {
    const image = images[index];
    /** @type {Record<string, any>} */
    const item = { type: 'photo' };
    if (index === 0) item.caption = text;
    if (image.publicUrl) {
      item.media = String(image.publicUrl);
    } else {
      const bytes = await assetBytes(image, account, http);
      if (bytes.ok === false) return bytes;
      item.media = `attach://file${index}`;
      form.append(`file${index}`, new Blob([bytes.bytes], { type: bytes.contentType }), bytes.fileName);
    }
    media.push(item);
  }
  form.append('media', JSON.stringify(media));

  // VERIFY: sendMediaGroup برای آلبوم ۲ تا ۱۰ عکس است؛ بیش از ۱۰ عکس باید
  // به چند آلبوم تقسیم شود (آداپتور فعلاً خطا می‌دهد).
  const sent = await request(http, `${base}/bot${token}/sendMediaGroup`, {
    method: 'POST',
    step: 'sendMediaGroup',
    body: form,
    timeoutMs: 180000,
  });
  if (!sent.ok) return apiFailure(sent, 'TELEGRAM_MEDIA_GROUP_FAILED', 'تلگرام');

  const first = Array.isArray(sent.data?.result) ? sent.data.result[0] : null;
  return resultOf(first, account);
}

/**
 * نتیجهٔ استاندارد از آبجکت Message تلگرام.
 * @param {Record<string, any> | null | undefined} message
 * @param {Record<string, any>} account
 * @returns {Record<string, any>}
 */
function resultOf(message, account) {
  const messageId = message?.message_id;
  if (!messageId) return fail('TELEGRAM_NO_MESSAGE_ID', 'تلگرام پیام را پذیرفت ولی message_id نداد.');
  const username = account?.username;
  return {
    ok: true,
    remoteId: String(messageId),
    url: username ? `https://t.me/${username}/${messageId}` : null,
    warnings: username ? [] : ['نام کاربری کانال در accounts.json نیست؛ نشانی عمومی قابل ساخت نبود.'],
    raw: message ?? null,
  };
}

/**
 * بررسی دسترسی به کانال. Bot API پیام را با شناسه برنمی‌گرداند.
 * @param {{remoteId: string, account: Record<string, any>, http?: Record<string, any>}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ بررسی پست بدون آن ممکن نیست.');
  }

  const token = account?.accessToken;
  const chatId = account?.accountId ?? account?.channelId;
  if (!token) return fail('MISSING_TOKEN', 'توکن بات تلگرام در متغیر محیطی پیدا نشد.');
  if (!chatId) return fail('MISSING_CHAT_ID', 'شناسهٔ کانال تلگرام در accounts.json خالی است.');

  const base = apiBase(account, 'https://api.telegram.org');
  const result = await request(http, `${base}/bot${token}/getChat?chat_id=${encodeURIComponent(String(chatId))}`, {
    step: 'getChat',
  });
  if (!result.ok) return apiFailure(result, 'TELEGRAM_VERIFY_FAILED', 'تلگرام');

  return {
    ok: true,
    verified: false,
    remoteId: String(remoteId ?? ''),
    url: account?.username ? `https://t.me/${account.username}/${remoteId}` : null,
    warnings: ['Bot API راهی برای خواندن پیام با شناسه ندارد؛ فقط دسترسی به کانال تأیید شد.'],
    raw: result.data?.result ?? null,
  };
}
