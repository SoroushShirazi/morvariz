/**
 * @file aparat.mjs — آداپتور آپارات (سطح ۲، پیش‌فرض خاموش).
 *
 * آپارات API عمومی دارد، ولی شکل دقیق احراز هویت و پاسخ آپلود باید با
 * مستندات رسمی تأیید شود. برای همین این آداپتور سه لایهٔ ایمنی دارد:
 *   ۱) dryRun همیشه نتیجهٔ ساختگی می‌دهد.
 *   ۲) در حالت واقعی، اگر apiBaseVerified در accounts.json روشن نباشد،
 *      منتشر نمی‌کند و دلیل فارسی برمی‌گرداند.
 *   ۳) endpointها با VERIFY علامت‌گذاری شده‌اند تا قبل از روشن کردن پلتفرم
 *      یک انسان تأییدشان کند.
 *
 * این آداپتور عمداً هیچ عدد، آمار یا ادعایی نمی‌سازد؛ فقط جریان فنی را
 * به شکل قابل بازبینی نگه می‌دارد.
 */

import { caption, fail, simulated, localeOf, mediaOf, request, apiBase, assetBytes } from './_util.mjs';

export const allowedEndpoints = [
  { method: 'POST', host: 'www.aparat.com', pathPrefix: '/etc/api/', purpose: 'create' },
  { method: 'GET', host: 'www.aparat.com', pathPrefix: '/etc/api/', purpose: 'read' }
];
export const kind = 'aparat';

/**
 * انتشار ویدئو در آپارات.
 * @param {{post: Record<string, any>, account: Record<string, any>, dryRun?: boolean, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function publish({ post, account, dryRun = true, http = null }) {
  const locale = localeOf(post, account);
  if (dryRun !== false) return simulated(kind, post, locale, { platform: account?.platformId ?? null });
  if (!http || typeof http.request !== 'function') {
    return fail('E_HTTP_CLIENT_MISSING', 'کلاینت http تزریق نشده است؛ آداپتور اجازهٔ درخواست مستقیم ندارد.');
  }

  if (account?.apiBaseVerified !== true) {
    return fail(
      'APARAT_NOT_VERIFIED',
      'آداپتور آپارات تأیید نشده است: اول apiBaseVerified را در accounts.json روشن کنید و endpointها را با مستندات رسمی تطبیق دهید.',
    );
  }

  const token = account?.accessToken;
  if (!token) return fail('MISSING_TOKEN', 'توکن آپارات در متغیر محیطی پیدا نشد.');

  const videos = mediaOf(post, 'video');
  if (videos.length === 0) return fail('VIDEO_REQUIRED', 'آپارات بدون فایل ویدئو منتشر نمی‌شود.');

  const bytes = await assetBytes(videos[0], account, http);
  if (bytes.ok === false) return bytes;

  const base = apiBase(account, 'https://www.aparat.com');

  // VERIFY: مسیر آپلود و نام فیلدهای فرم (filedata، title، category، tags)
  // باید از مستندات رسمی آپارات تأیید شود. آپارات برای هر ویدئو دستهٔ اجباری دارد.
  const form = new FormData();
  form.append('filedata', new Blob([bytes.bytes], { type: bytes.contentType }), bytes.fileName);
  form.append('title', caption(post, locale).slice(0, 200));
  form.append('description', caption(post, locale).slice(0, 2000));
  form.append('category', String(account?.categoryId ?? ''));
  form.append('tags', (Array.isArray(post?.texts?.[locale]?.hashtags) ? post.texts[locale].hashtags : []).join(','));

  const uploaded = await request(http, `${base}/etc/api/upload`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${token}` },
    body: form,
    timeoutMs: 600000,
  });

  if (!uploaded.ok) {
    return fail('APARAT_UPLOAD_FAILED', `آپلود آپارات ناموفق بود (HTTP ${uploaded.status}).`, uploaded.status >= 500);
  }

  const remoteId = String(uploaded.data?.video?.id ?? uploaded.data?.id ?? '');
  if (!remoteId) return fail('APARAT_NO_ID', 'آپارات پاسخ داد ولی شناسهٔ ویدئو نداد؛ پاسخ خام باید بررسی شود.', false, { raw: uploaded.data });

  return {
    ok: true,
    remoteId,
    url: `https://www.aparat.com/v/${remoteId}`,
    warnings: ['این انتشار با endpoint تأییدنشده انجام شده است؛ نتیجه باید دستی بررسی شود.'],
    raw: uploaded.data ?? null,
  };
}

/**
 * بررسی وجود ویدئو.
 * @param {{remoteId: string, account: Record<string, any>, http?: typeof fetch}} input
 * @returns {Promise<Record<string, any>>}
 */
export async function verify({ remoteId, account, http = null }) {
  if (!remoteId) return fail('MISSING_REMOTE_ID', 'شناسهٔ ویدئوی آپارات لازم است.');
  if (account?.apiBaseVerified !== true) {
    return fail('APARAT_NOT_VERIFIED', 'بررسی آپارات تا تأیید endpointها خاموش است.');
  }

  const base = apiBase(account, 'https://www.aparat.com');

  // VERIFY: endpoint نمایش ویدئو (show/videohash) و شکل پاسخ تأیید شود.
  const result = await request(http, `${base}/etc/api/video/videohash/${encodeURIComponent(remoteId)}`);
  if (!result.ok) {
    return fail('APARAT_VERIFY_FAILED', `آپارات پاسخ نداد (HTTP ${result.status}).`, result.status >= 500);
  }

  return {
    ok: true,
    verified: Boolean(result.data?.video),
    remoteId,
    url: `https://www.aparat.com/v/${remoteId}`,
    raw: result.data ?? null,
  };
}
