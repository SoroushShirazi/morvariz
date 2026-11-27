/**
 * @file _approve-core.mjs — هستهٔ تأیید، مشترک بین approve.mjs و smoke.mjs.
 *
 * چرا جدا: `approve.mjs` برای مالک است و `smoke.mjs` زنجیره را روی کپی موقت
 * می‌آزماید. اگر هر کدام تأیید خودش را بسازد، دو تعریف از «تأیید معتبر»
 * ساخته می‌شود و تست بی‌معنا می‌شود.
 *
 * همهٔ هش‌ها از `lib/canonical.mjs` می‌آیند؛ همهٔ نوشتن‌ها از
 * `lib/calendar.mjs` (اتمیک + قفل) و `lib/state.mjs` (گذار مجاز).
 *
 * شکل payload برای هش، دقیقاً SAFETY.md بند A1 است و عمداً هیچ فیلد اضافه‌ای
 * ندارد: هر فیلد اضافه یعنی هشی که با پیاده‌سازی دیگر نمی‌خواند.
 */

import { randomBytes } from 'node:crypto';
import path from 'node:path';

import { appendJsonl, findPost, updateCalendar } from '../lib/calendar.mjs';
import { hashPayload } from '../lib/canonical.mjs';
import { payloadHashOf } from '../lib/idempotency.mjs';
import { applyTransition } from '../lib/state.mjs';
import { loadAccounts, loadCalendar, loadPolicy, pathsFor } from './_script.mjs';

/** زبان‌های مجاز (BRIEF). */
const LOCALES = ['fa', 'en', 'ar', 'de'];

/** فیلدهای nullable که «غایب» در آن‌ها ممنوع است (SAFETY A4 بند ۹). */
const NULLABLE = ['link', 'firstComment', 'durationMs'];

/**
 * شناسهٔ تأیید یکتا. ULID لازم نیست؛ فقط یکتا و قابل ردیابی باشد.
 * @param {Date} now
 * @returns {string}
 */
function approvalId(now) {
  return `apr_${now.getTime().toString(36)}${randomBytes(6).toString('hex')}`;
}

/**
 * متن پستی که انتشارکننده می‌فرستد، برای مقایسه با payload.
 * @param {Record<string, any>} post
 * @param {string} locale
 * @returns {string}
 */
function textForLocale(post, locale) {
  const entry = post?.texts?.[locale] ?? post?.text?.[locale];
  if (typeof entry === 'string') return entry;
  if (entry && typeof entry === 'object' && typeof entry.text === 'string') return entry.text;
  return '';
}

/**
 * ساخت payload کانونیک برای هش (SAFETY A1).
 *
 * @param {Record<string, any>} post
 * @param {(platformId: string) => string} identityFor
 * @returns {{ok: false, code: string, message: string, details?: any} | {ok: true, payload: Record<string, any>}}
 */
export function buildPayloadForHash(post, identityFor) {
  const payload = post?.payload;
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
    return {
      ok: false,
      code: 'NO_PAYLOAD',
      message: 'این پست فیلد payload ندارد؛ تأیید بدون payload یعنی تأیید چیزی که وجود ندارد.',
    };
  }
  const targets = Array.isArray(payload.targets) ? payload.targets : null;
  if (!targets || targets.length === 0) {
    return {
      ok: false,
      code: 'PAYLOAD_EMPTY',
      message: 'payload.targets خالی است؛ هیچ مقصدی برای تأیید وجود ندارد.',
    };
  }

  /** @type {string[]} */
  const problems = [];
  const normalized = targets.map((target, index) => {
    const platformId = String(target?.platformId ?? '');
    const locale = String(target?.locale ?? '');
    const text = typeof target?.text === 'string' ? target.text : '';
    if (!platformId) problems.push(`targets[${index}] شناسهٔ پلتفرم ندارد.`);
    if (!LOCALES.includes(locale)) problems.push(`targets[${index}] زبان «${locale}» مجاز نیست.`);
    if (text.trim() === '') problems.push(`targets[${index}] (${platformId || '?'}) متنی ندارد.`);

    const media = Array.isArray(target?.media) ? target.media : [];
    const normalizedMedia = media
      .map((item, itemIndex) => ({
        index: Number.isInteger(item?.index) ? item.index : itemIndex,
        role: item?.role === 'video' ? 'video' : 'image',
        sha256: String(item?.sha256 ?? ''),
        mime: String(item?.mime ?? ''),
        width: Number.isInteger(item?.width) ? item.width : 0,
        height: Number.isInteger(item?.height) ? item.height : 0,
        durationMs: item?.durationMs === null || item?.durationMs === undefined ? null : Number(item.durationMs),
        alt: String(item?.alt ?? ''),
      }))
      .sort((a, b) => a.index - b.index);
    if (normalizedMedia.some((item) => !item.sha256)) {
      problems.push(`targets[${index}] (${platformId || '?'}) رسانهٔ بدون sha256 دارد.`);
    }

    return {
      platformId,
      locale,
      text,
      hashtags: Array.isArray(target?.hashtags) ? target.hashtags.map(String) : [],
      link: target?.link ?? null,
      firstComment: target?.firstComment ?? null,
      media: normalizedMedia,
      accountIdentity: String(target?.accountIdentity ?? identityFor(platformId)),
    };
  });

  if (normalized.some((target) => target.accountIdentity.trim() === '')) {
    const missing = normalized.filter((target) => target.accountIdentity.trim() === '').map((target) => target.platformId);
    problems.push(
      `هویت حساب برای این مقصدها مشخص نیست: ${missing.join(', ')}. بدون هویت، تأیید مقصد را قفل نمی‌کند.`,
    );
  }

  if (problems.length > 0) {
    return { ok: false, code: 'PAYLOAD_INCOMPLETE', message: problems.join(' '), details: problems };
  }

  return {
    ok: true,
    payload: {
      v: 1,
      postId: String(post.id ?? ''),
      // SAFETY A4 بند ۷: مقصدها صعودی بر اساس platformId.
      targets: normalized.sort((a, b) => a.platformId.localeCompare(b.platformId)),
    },
  };
}

/**
 * تأیید یک پست: بررسی، هش، ثبت در تقویم، خط audit.
 *
 * @param {{
 *   root?: string, postId: string, approver: string, note?: string,
 *   channel?: string, now?: Date, dryValidate?: boolean
 * }} input
 * @returns {Promise<{
 *   ok: boolean, exit: number, code: string, message: string,
 *   record?: Record<string, any>, payloadHash?: string, targets?: string[], locales?: string[]
 * }>}
 */
export async function approvePost(input) {
  const root = input.root;
  const paths = pathsFor(root);
  const now = input.now instanceof Date ? input.now : new Date();
  const approver = String(input.approver ?? '').trim();
  if (!approver) {
    return { ok: false, exit: 1, code: 'NO_APPROVER', message: 'نام تأییدکننده لازم است (--approver).' };
  }

  const calendar = loadCalendar(root);
  if (!calendar.ok) {
    return { ok: false, exit: 2, code: 'CALENDAR_UNREADABLE', message: calendar.error ?? 'تقویم خوانده نشد.' };
  }

  const found = findPost(calendar.data, input.postId);
  const post = found.post;
  if (!post) {
    return { ok: false, exit: 2, code: 'POST_NOT_FOUND', message: `پست «${input.postId}» در تقویم نیست.` };
  }

  const state = String(post.state ?? '');
  if (state !== 'validated') {
    return {
      ok: false,
      exit: 3,
      code: `STATE_${state.toUpperCase() || 'UNKNOWN'}`,
      message: `فقط پست در وضعیت validated تأیید می‌شود؛ این پست «${state}» است.${state === 'approved' ? ' یک‌بار تأیید شده است.' : ''}`,
    };
  }

  const accounts = loadAccounts(root);
  /** @param {string} platformId */
  const identityFor = (platformId) => {
    const account = accounts.ok ? accounts.accounts?.[platformId] : null;
    if (!account || typeof account !== 'object') return '';
    const candidates = [
      account.expectedIdentity?.value,
      account.accountId,
      account.pageId,
      account.boardId,
      account.authorUrn,
    ];
    for (const value of candidates) {
      // مقدار نمونه («REPLACE_WITH_...») هویت نیست؛ با آن تأیید مقصد را قفل نمی‌کند.
      if (typeof value === 'string' && value.trim() !== '' && !/^REPLACE/i.test(value.trim())) {
        return value.trim();
      }
    }
    return '';
  };

  const built = buildPayloadForHash(post, identityFor);
  if (!built.ok) {
    return { ok: false, exit: 3, code: built.code, message: built.message, details: built.details };
  }

  // مقصدهای payload باید همان مقصدهای پست باشند.
  const payloadTargets = built.payload.targets.map((target) => target.platformId).sort();
  const postTargets = (Array.isArray(post.targets) ? post.targets.map(String) : []).slice().sort();
  if (payloadTargets.join('|') !== postTargets.join('|')) {
    return {
      ok: false,
      exit: 5,
      code: 'E_APPROVAL_TARGET_MISMATCH',
      message: `مقصدهای payload (${payloadTargets.join(', ')}) با مقصدهای پست (${postTargets.join(', ')}) یکی نیست.`,
    };
  }

  // اگر متن پست هم وجود دارد، باید با payload یکی باشد؛ وگرنه تأیید روی
  // محتوایی گره می‌خورد که منتشر نمی‌شود.
  for (const target of built.payload.targets) {
    const publishText = textForLocale(post, target.locale);
    if (publishText && publishText !== target.text) {
      return {
        ok: false,
        exit: 5,
        code: 'E_APPROVAL_PAYLOAD_DRIFT',
        message: `متن ${target.locale} در payload با متن پست یکی نیست؛ یکی از این دو کهنه است. اول اصلاح کن، بعد تأیید.`,
      };
    }
  }

  const payloadHash = `sha256:${hashPayload(built.payload)}`;

  // هش‌هایی که lib/publish.mjs می‌سنجد (per-platform). اختیاری است: فقط اگر
  // متن پست وجود داشته باشد معنا دارد.
  /** @type {Record<string, string>} */
  const payloads = {};
  for (const platformId of postTargets) {
    const locale =
      post.localeByPlatform?.[platformId]?.[0] ??
      (Array.isArray(post.locales) && post.locales.length > 0 ? post.locales[0] : post.locale) ??
      'fa';
    if (textForLocale(post, String(locale))) {
      payloads[platformId] = payloadHashOf(post, platformId, String(locale));
    }
  }

  const policy = loadPolicy(root);
  const expireHours = Number(policy?.approval?.expireHours ?? 72);
  const expiresAt = new Date(now.getTime() + expireHours * 3600 * 1000).toISOString();
  const record = {
    approvalId: approvalId(now),
    approverId: approver,
    channel: String(input.channel ?? 'review-local'),
    via: 'scripts/approve.mjs',
    approvedAt: now.toISOString(),
    expiresAt,
    payloadHash,
    hashVersion: 1,
    payloadHashSource: 'payload',
    targets: postTargets,
    locales: [...new Set(built.payload.targets.map((target) => target.locale))],
    note: input.note ? String(input.note).slice(0, 500) : null,
    usedByRunId: null,
  };
  if (Object.keys(payloads).length > 0) record.payloads = payloads;

  /** @type {Array<Record<string, any>>} */
  let audits = [];
  try {
    await updateCalendar(
      paths.calendar,
      (data) => {
        const target = findPost(data, String(input.postId));
        if (!target.post) throw new Error('پست در حین تأیید از تقویم حذف شد.');
        // lib/state.mjs گذار مستقیم validated→approved را مجاز نمی‌داند
        // (chain رسمی: validated→quoted→approved). پس همان زنجیره را می‌رویم
        // و هر دو گذار در audit ثبت می‌شود؛ هیچ پرشی پنهان نمی‌ماند.
        const chain = String(target.post.state) === 'validated' ? ['quoted', 'approved'] : ['approved'];
        let current = target.post;
        const collected = [];
        for (const nextState of chain) {
          const step = applyTransition(current, nextState, {
            actor: approver,
            reason:
              nextState === 'quoted'
                ? 'گذار اجباری قبل از تأیید (ماشین حالت گذار مستقیم validated→approved را ندارد)'
                : input.note
                  ? `تأیید از خط فرمان: ${input.note}`
                  : 'تأیید از خط فرمان',
            at: record.approvedAt,
            ...(nextState === 'approved' ? { payloadHash, targets: postTargets } : {}),
          });
          current = step.post;
          collected.push(step.audit);
        }
        current.approval = { ...(current.approval ?? {}), ...record };
        data.posts[target.index] = current;
        audits = collected;
        return collected;
      },
      { lockDir: path.join(paths.runtime, 'locks') },
    );
  } catch (error) {
    return {
      ok: false,
      exit: error?.name === 'TransitionError' ? 3 : 2,
      code: error?.name === 'TransitionError' ? 'STATE_TRANSITION' : 'CALENDAR_WRITE_FAILED',
      message: `تأیید ثبت نشد: ${error?.message ?? error}`,
    };
  }

  for (const line of audits) {
    const isFinal = String(line.to) === 'approved';
    await appendJsonl(paths.audit, {
      ...line,
      event: isFinal ? 'approval.granted' : 'state.transition',
      approvalId: record.approvalId,
      approverId: record.approverId,
      channel: record.channel,
      expiresAt: record.expiresAt,
      note: record.note,
      ...(isFinal ? {} : { chainedFor: 'approval' }),
    });
  }

  return {
    ok: true,
    exit: 0,
    code: 'OK',
    message: 'تأیید ثبت شد.',
    record,
    payloadHash,
    targets: postTargets,
    locales: record.locales,
  };
}
