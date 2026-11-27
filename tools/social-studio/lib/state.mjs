/**
 * @file state.mjs — چرخهٔ عمر پست، دقیقاً همان جدول BRIEF.md.
 *
 * قاعده: هیچ حالتی جا نمی‌افتد. تنها استثناها همان‌هایی هستند که در BRIEF
 * نوشته شده‌اند: برگشت از approved به validated وقتی هش عوض شود، و
 * برگشت‌های صریح برای اصلاح (quarantined → drafted، failed → drafted).
 * هر تغییر یک خط audit برمی‌گرداند؛ متن پست را تغییر نمی‌دهیم.
 */

import { sha256 } from './canonical.mjs';

/** @typedef {'idea'|'drafted'|'validated'|'quoted'|'approved'|'scheduled'|'publishing'|'published'|'verified'|'failed'|'quarantined'|'archived'} PostState */

/** همهٔ حالت‌های مجاز. */
export const STATES = Object.freeze([
  'idea',
  'drafted',
  'validated',
  'quoted',
  'approved',
  'scheduled',
  'publishing',
  'published',
  'verified',
  'failed',
  'quarantined',
  'archived',
]);

/**
 * نقشهٔ گذارهای مجاز. هر کلید حالت مبدأ و مقدارش فهرست حالت‌های مقصد است.
 * @type {Readonly<Record<PostState, ReadonlyArray<PostState>>>}
 */
export const TRANSITIONS = Object.freeze({
  idea: ['drafted', 'quarantined', 'archived'],
  drafted: ['validated', 'idea', 'quarantined', 'archived'],
  validated: ['quoted', 'drafted', 'quarantined', 'archived'],
  quoted: ['approved', 'validated', 'quarantined', 'archived'],
  approved: ['scheduled', 'validated', 'quarantined', 'archived'],
  scheduled: ['publishing', 'approved', 'quarantined', 'archived'],
  publishing: ['published', 'failed', 'quarantined'],
  published: ['verified', 'archived'],
  verified: ['archived'],
  failed: ['drafted', 'publishing', 'quarantined', 'archived'],
  quarantined: ['drafted', 'archived'],
  archived: [],
});

/**
 * گذارهای برگشتی که در BRIEF صریحاً مجاز شده‌اند؛ برای لاگ و مستندسازی.
 * @type {ReadonlyArray<{from: PostState, to: PostState, whyFa: string}>}
 */
export const EXPLICIT_REVERTS = Object.freeze([
  { from: 'approved', to: 'validated', whyFa: 'هش payload بعد از تأیید عوض شده است' },
  { from: 'scheduled', to: 'approved', whyFa: 'زمان انتشار عقب افتاد و پست از صف بیرون آمد' },
  { from: 'validated', to: 'drafted', whyFa: 'متن یا دارایی عوض شد و باید دوباره اعتبارسنجی شود' },
  { from: 'quoted', to: 'validated', whyFa: 'ارجاع کاتالوگ باطل شد' },
  { from: 'quarantined', to: 'drafted', whyFa: 'نقض قاعده رفع شد و پست برای بازبینی برگشت' },
  { from: 'failed', to: 'drafted', whyFa: 'خطای آداپتور رفع شد و پست بازنویسی می‌شود' },
]);

/** حالت‌های پایانی که دیگر پستی از آن‌ها بیرون نمی‌آید. */
export const TERMINAL_STATES = Object.freeze(['archived']);

/**
 * آیا این حالت وجود دارد؟
 * @param {string} state
 * @returns {boolean}
 */
export function isKnownState(state) {
  return STATES.includes(/** @type {PostState} */ (state));
}

/**
 * آیا گذار از from به to مجاز است؟
 * @param {string} from
 * @param {string} to
 * @returns {boolean}
 */
export function canTransition(from, to) {
  if (!isKnownState(from) || !isKnownState(to)) return false;
  if (from === to) return false;
  return TRANSITIONS[/** @type {PostState} */ (from)].includes(/** @type {PostState} */ (to));
}

/**
 * خطای گذار نامجاز؛ پیام فارسی و قابل نمایش به مالک.
 */
export class TransitionError extends Error {
  /**
   * @param {string} from
   * @param {string} to
   */
  constructor(from, to) {
    super(`گذار از «${from}» به «${to}» مجاز نیست. چرخهٔ عمر اجازهٔ این پرش را نمی‌دهد.`);
    this.name = 'TransitionError';
    this.from = from;
    this.to = to;
  }
}

/**
 * خطای تأیید: گذار به approved بدون هش payload معنا ندارد.
 */
export class ApprovalError extends Error {
  constructor() {
    super('تأیید بدون هش payload ثبت نمی‌شود؛ هش همان متنی است که مالک دیده.');
    this.name = 'ApprovalError';
  }
}

/**
 * یک گذار را روی رکورد پست اعمال می‌کند و رکورد تازه + خط audit می‌دهد.
 * رکورد قبلی دست‌نخورده می‌ماند (بدون تغییر درجا).
 *
 * @param {Record<string, any>} post رکورد فعلی پست
 * @param {PostState} to حالت مقصد
 * @param {{actor?: string, reason?: string, at?: string, payloadHash?: string, targets?: string[], remoteId?: string, error?: string, retryable?: boolean}} [meta]
 * @returns {{post: Record<string, any>, audit: Record<string, any>}}
 * @throws {TransitionError} اگر گذار مجاز نباشد
 */
export function applyTransition(post, to, meta = {}) {
  const from = String(post?.state ?? '');
  if (!canTransition(from, to)) throw new TransitionError(from, to);

  const at = meta.at ?? new Date().toISOString();
  const actor = meta.actor ?? 'system';
  const reason = meta.reason ?? '';

  /** @type {Record<string, any>} */
  const next = {
    ...post,
    state: to,
    updatedAt: at,
    history: Array.isArray(post.history) ? [...post.history] : [],
  };

  const audit = {
    at,
    postId: post.id,
    from,
    to,
    actor,
    reason,
  };

  if (meta.payloadHash) audit.payloadHash = meta.payloadHash;

  // تأیید مالک همیشه به هش همان payload گره می‌خورد، نه به خودِ پست.
  if (to === 'approved') {
    if (!meta.payloadHash) {
      throw new ApprovalError();
    }
    next.approval = {
      approvedBy: actor,
      approvedAt: at,
      payloadHash: meta.payloadHash,
      targets: Array.isArray(meta.targets) ? [...meta.targets] : [...(post.targets ?? [])],
    };
    audit.payloadHash = meta.payloadHash;
  }

  if (to === 'published') {
    next.publishedAt = at;
    if (meta.remoteId) next.remoteId = meta.remoteId;
  }

  if (to === 'failed') {
    next.lastError = {
      at,
      message: meta.error ?? 'خطای نامشخص',
      retryable: meta.retryable !== false,
    };
  }

  if (to === 'quarantined') {
    next.quarantine = {
      at,
      reason: meta.reason ?? 'نقض قاعدهٔ محافظ',
      violations: Array.isArray(meta.violations) ? meta.violations : [],
    };
  }

  const historyEntry = { at, from, to, actor, reason };
  if (meta.payloadHash) historyEntry.payloadHash = meta.payloadHash;
  if (meta.remoteId) historyEntry.remoteId = meta.remoteId;

  next.history.push(historyEntry);

  return { post: next, audit };
}

/**
 * اگر payload بعد از تأیید عوض شده باشد، هش تأیید نمی‌خواند.
 * این تابع تصمیم می‌گیرد پست باید به validated برگردد یا نه.
 *
 * @param {Record<string, any>} post
 * @param {string} currentHash هش payload فعلی
 * @returns {{ok: boolean, storedHash?: string, currentHash: string, revertTo?: PostState}}
 */
export function reconcileApproval(post, currentHash) {
  const storedHash = post?.approval?.payloadHash;
  if (!storedHash) {
    return { ok: false, currentHash, revertTo: 'validated' };
  }
  if (storedHash === currentHash) return { ok: true, storedHash, currentHash };
  return { ok: false, storedHash, currentHash, revertTo: 'validated' };
}

/**
 * هش پست را با تأیید ثبت‌شده مقایسه می‌کند (کمکی برای انتشار).
 * @param {Record<string, any>} post
 * @returns {string} هش تأییدشده یا رشتهٔ خالی
 */
export function approvedHash(post) {
  const value = post?.approval?.payloadHash;
  return typeof value === 'string' ? value : '';
}

/**
 * خط audit را برای نوشتن در JSONL آماده می‌کند.
 * @param {Record<string, any>} audit
 * @returns {string}
 */
export function auditLine(audit) {
  return JSON.stringify({ ...audit, auditId: sha256(audit).slice(0, 16) });
}
