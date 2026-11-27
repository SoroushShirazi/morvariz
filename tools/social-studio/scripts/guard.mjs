#!/usr/bin/env node
/**
 * @file guard.mjs — قرارداد خط فرمانِ تنها نقطهٔ تصمیم ایمنی.
 *
 * این فایل هیچ قاعده‌ای از خودش ندارد: همهٔ تصمیم‌ها از `lib/guard.mjs`
 * می‌آید (PAUSED، DRY_RUN، LIVE_ENABLED، تأیید مقصد). وظیفهٔ این‌جا فقط
 * این است که همان تصمیم را به زبان قرارداد CLI بدهد:
 *
 *   stdout (با --json): دقیقاً یک خط JSON
 *   stderr: خطوط انسانی فارسی
 *   کد خروج: 0 مجاز | 3 متوقف | 7 نیاز به انسان | 2 خطای استفاده/پیکربندی
 *
 * ARCHITECTURE §۸.۴ می‌گوید اولین نود هر گردش‌کار این است:
 *   node scripts/guard.mjs --check paused,dry-run,live --json
 * کد ۳ یعنی «توقف کامل»؛ هیچ گردش‌کاری نباید آن را نادیده بگیرد.
 *
 * اجرا (بدون هیچ آرگومان هم کار می‌کند):
 *   node scripts/guard.mjs
 *   node scripts/guard.mjs --check paused,dry-run,live --json
 *   node scripts/guard.mjs --check live --platform linkedin-company --json
 *   node scripts/guard.mjs --require-live --json      (برای انتشار واقعی)
 *   node scripts/guard.mjs --pause --reason "متن اشتباه"
 *   node scripts/guard.mjs --unpause --confirm
 *
 * قواعد دقیق کد خروج:
 *   3  فایل runtime/PAUSED هست (یا خوانده نشد → fail closed)
 *   7  کلید LIVE_ENABLED هست ولی نامعتبر/منقضی است، یا مقصد خواسته‌شده
 *      هنوز runtime/targets/<id>.confirmed ندارد، یا --require-live داده
 *      شده و حالت واقعی نیست
 *   0  بقیهٔ حالت‌ها (از جمله dry-run پیش‌فرض، که «مجاز» است)
 *   2  خطای استفاده یا پیکربندی (آرگومان نامعتبر، خطای خواندن)
 */

import fs from 'node:fs';
import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  faDate,
  finish,
  head,
  info,
  isMain,
  ok,
  parseArgv,
  pathsFor,
  say,
  showHelp,
  warn,
} from './_script.mjs';

const HELP = `دروازهٔ ایمنی — Morvariz Social Studio

استفاده:
  node scripts/guard.mjs [--check paused,dry-run,live] [--platform <id>]
                         [--require-live] [--json]
  node scripts/guard.mjs --pause --reason "<متن>"
  node scripts/guard.mjs --unpause --confirm

گزینه‌ها:
  --check <list>    چه چیزی بررسی شود (پیش‌فرض: paused,dry-run,live)
                    مقادیر: paused | dry-run | live | target
  --platform <id>   اگر داده شود، تأیید اولین انتشار همان مقصد هم بررسی می‌شود
  --require-live    حالت واقعی الزامی است؛ اگر dry باشد → کد ۷
  --pause           فایل runtime/PAUSED را بساز (توقف فوری همه‌چیز)
  --reason <متن>    دلیل توقف؛ در فایل و audit ثبت می‌شود (حداکثر ۵۰۰ کاراکتر)
  --unpause         توقف را بردار؛ بدون --confirm کار نمی‌کند
  --confirm         تأیید صریح برای برداشتن توقف
  --json            یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h        همین راهنما

کد خروج:
  0 مجاز | 3 متوقف (PAUSED) | 7 نیاز به انسان | 2 خطای استفاده یا پیکربندی

قاعدهٔ سخت: هیچ سوئیچ یا متغیر محیطی نمی‌تواند حالت را live کند.
فقط runtime/LIVE_ENABLED (حداکثر ۷ روز) این کار را می‌کند.
`;

/** مقادیر مجاز --check، با نام‌های مستعار. */
const CHECK_ALIASES = new Map([
  ['paused', 'paused'],
  ['pause', 'paused'],
  ['dry-run', 'dry-run'],
  ['dryrun', 'dry-run'],
  ['dry', 'dry-run'],
  ['live', 'live'],
  ['target', 'live'],
  ['all', 'all'],
]);

const DEFAULT_CHECKS = ['paused', 'dry-run', 'live'];

/**
 * تجزیهٔ فهرست --check. مقدار نامعتبر → null (خطای استفاده).
 * @param {string|undefined} raw
 * @returns {string[]|null}
 */
function parseChecks(raw) {
  if (raw === undefined) return [...DEFAULT_CHECKS];
  const parts = String(raw)
    .split(',')
    .map((item) => item.trim().toLowerCase())
    .filter(Boolean);
  if (parts.length === 0) return null;
  const out = new Set();
  for (const part of parts) {
    const normalized = CHECK_ALIASES.get(part);
    if (!normalized) return null;
    if (normalized === 'all') {
      for (const item of DEFAULT_CHECKS) out.add(item);
      continue;
    }
    out.add(normalized);
  }
  return [...out];
}

/**
 * تصمیم نهایی بر اساس همان ماژول guard.
 *
 * ترتیب تصمیم از `decide()` می‌آید (PAUSED → DRY_RUN → LIVE_ENABLED →
 * dry پیش‌فرض) تا هیچ‌جا دوباره پیاده نشود. این فایل فقط دو چیز اضافه می‌کند:
 *   • کلید LIVE_ENABLED موجود ولی خراب را «نیاز به انسان» (۷) می‌داند،
 *     نه یک dry-run بی‌صدا؛
 *   • `--require-live` را اعمال می‌کند.
 *
 * @param {{checks: string[], platformId: string, requireLive: boolean}} input
 * @returns {Promise<{
 *   exitCode: number, code: string, mode: 'paused'|'live'|'dry',
 *   paused: boolean, dryRun: boolean,
 *   live: {valid: boolean, code: string, reason: string, expiresAt: string|null},
 *   target: {platformId: string, checked: boolean, confirmed: boolean, reason: string},
 *   reason: string
 * }>}
 */
export async function evaluate(input) {
  const guard = await import('../lib/guard.mjs');
  const paths = pathsFor();
  const runtimeDir = paths.runtime;

  const paused = await guard.isPaused(runtimeDir);
  const live = await guard.readLiveEnabled(runtimeDir, {
    platformId: input.platformId || undefined,
  });
  const target = input.platformId
    ? await guard.isTargetConfirmed(runtimeDir, input.platformId)
    : { confirmed: false, reason: 'مقصدی مشخص نشده است.', file: '' };

  // تصمیم رسمی، با همان ترتیب SAFETY D1.
  const decision = await guard.decide({
    argv: [],
    env: process.env,
    runtimeDir,
    platformId: input.platformId || '',
  });

  const liveInfo = {
    valid: live.valid === true,
    code: String(live.code ?? 'UNKNOWN'),
    reason: String(live.reason ?? ''),
    expiresAt: live.expiresAt ?? null,
  };
  const targetInfo = {
    platformId: input.platformId || '',
    checked: Boolean(input.platformId),
    confirmed: target.confirmed === true,
    reason: String(target.reason ?? ''),
  };

  /** @type {'paused'|'live'|'dry'} */
  let mode = decision.mode === 'live' ? 'live' : 'dry';
  let exitCode = decision.exitCode;
  let code = String(decision.code ?? 'UNKNOWN');
  let reason = String(decision.reason ?? '');

  if (paused.paused) {
    // PAUSED همیشه برنده است، حتی اگر در --check نیامده باشد.
    mode = 'paused';
    exitCode = guard.GUARD_EXIT?.paused ?? EXIT_CODES.paused;
    code = 'PAUSED';
    reason = paused.reason;
  } else if (exitCode === (guard.GUARD_EXIT?.needsHuman ?? EXIT_CODES.stuck)) {
    // مثلاً مقصد تأییدنشده: خودِ decide گفت نیاز به انسان.
    mode = 'dry';
  } else if (mode === 'dry') {
    const liveFilePresent = liveInfo.code !== 'NO_LIVE_KEY';

    if (input.requireLive) {
      exitCode = guard.GUARD_EXIT?.needsHuman ?? EXIT_CODES.stuck;
      code = 'LIVE_REQUIRED';
      reason = 'حالت واقعی الزامی است، اما سیستم در حالت آزمایشی است.';
    } else if (input.checks.includes('live') && liveFilePresent && !liveInfo.valid) {
      // کلید هست ولی کار نمی‌کند: باید دوباره صادر شود، نه اینکه بی‌صدا dry بمانیم.
      exitCode = guard.GUARD_EXIT?.needsHuman ?? EXIT_CODES.stuck;
      reason = `کلید LIVE_ENABLED هست ولی معتبر نیست: ${liveInfo.reason}`;
    }
  }

  return {
    exitCode,
    code,
    mode,
    paused: paused.paused,
    dryRun: mode !== 'live',
    live: liveInfo,
    target: targetInfo,
    reason,
  };
}

/**
 * نوشتن یک خط audit برای ساخت/برداشتن توقف.
 * @param {Record<string, any>} line
 */
async function auditPause(line) {
  const { appendJsonl } = await import('../lib/calendar.mjs');
  await appendJsonl(pathsFor().audit, line);
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), {
    values: ['check', 'platform', 'reason'],
    flags: ['require-live', 'pause', 'unpause', 'confirm'],
  });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.config);
  }

  const paths = pathsFor();
  const now = new Date();

  // ---- ساخت توقف ----
  if (args.flags.has('pause')) {
    const reason = String(args.values.reason ?? '').slice(0, 500).trim();
    try {
      fs.mkdirSync(paths.runtime, { recursive: true });
      fs.writeFileSync(paths.paused, reason ? `${reason}\n` : '', 'utf8');
    } catch (error) {
      bad(`ساختن runtime/PAUSED ممکن نشد: ${error.message}`);
      return finish(EXIT_CODES.config, { ok: false, code: 'PAUSE_WRITE_FAILED', error: error.message });
    }
    await auditPause({
      at: now.toISOString(),
      event: 'pause.created',
      reason: reason || 'بدون دلیل ثبت‌شده',
      by: String(process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:cli'),
    }).catch(() => {});
    head('توقف فعال شد');
    bad(`⛔ متوقف شد. دلیل: ${reason || 'بدون دلیل ثبت‌شده'}`);
    info('هر انتشار واقعی در همهٔ پلتفرم‌ها تا برداشتن این فایل متوقف است.');
    info('برای برداشتن:  node scripts\\guard.mjs --unpause --confirm');
    return finish(EXIT_CODES.paused, { ok: true, code: 'PAUSED', paused: true, reason });
  }

  // ---- برداشتن توقف ----
  if (args.flags.has('unpause')) {
    if (!args.flags.has('confirm')) {
      bad('برداشتن توقف بدون --confirm انجام نمی‌شود.');
      info('دستور درست:  node scripts\\guard.mjs --unpause --confirm');
      return finish(EXIT_CODES.config, { ok: false, code: 'NEED_CONFIRM' });
    }
    let removed = false;
    try {
      if (fs.existsSync(paths.paused)) {
        fs.rmSync(paths.paused);
        removed = true;
      }
    } catch (error) {
      bad(`برداشتن runtime/PAUSED ممکن نشد: ${error.message}`);
      return finish(EXIT_CODES.config, { ok: false, code: 'UNPAUSE_FAILED', error: error.message });
    }
    if (removed) {
      await auditPause({
        at: now.toISOString(),
        event: 'pause.cleared',
        by: String(process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:cli'),
      }).catch(() => {});
      ok('✅ توقف برداشته شد. رویداد pause.cleared در audit ثبت شد.');
    } else {
      info('فایلی برای برداشتن نبود؛ توقف از قبل فعال نبود.');
    }
    return finish(EXIT_CODES.ok, { ok: true, code: 'NOT_PAUSED', paused: false, removed });
  }

  // ---- بررسی ----
  const checks = parseChecks(args.values.check);
  if (!checks) {
    bad(`مقدار --check نامعتبر است: ${args.values.check}`);
    info('مقادیر مجاز: paused، dry-run، live، target (با کاما جدا شوند)');
    return showHelp(HELP, EXIT_CODES.config);
  }
  if (args.values.platform && /[\\/]/.test(String(args.values.platform))) {
    bad('شناسهٔ پلتفرم نباید مسیر داشته باشد.');
    return showHelp(HELP, EXIT_CODES.config);
  }

  let decision;
  try {
    decision = await evaluate({
      checks,
      platformId: String(args.values.platform ?? ''),
      requireLive: args.flags.has('require-live'),
    });
  } catch (error) {
    bad(`بررسی ایمنی شکست خورد: ${error?.message ?? error}`);
    return finish(EXIT_CODES.config, {
      ok: false,
      code: 'GUARD_FAILED',
      error: String(error?.message ?? error),
    });
  }

  // ---- خروجی انسانی ----
  const modeFa =
    decision.mode === 'paused' ? 'متوقف' : decision.mode === 'live' ? 'واقعی' : 'آزمایشی (dry-run)';
  head('دروازهٔ ایمنی');
  info(`بررسی‌ها: ${checks.join(', ')}`);
  if (decision.paused) {
    bad(decision.reason);
  } else if (decision.exitCode === EXIT_CODES.stuck) {
    bad(decision.reason);
  } else {
    ok(decision.reason);
  }
  info(`حالت: ${modeFa}`);
  if (decision.live.valid) {
    info(`LIVE_ENABLED معتبر است تا ${faDate(decision.live.expiresAt ?? '')} (${decision.live.expiresAt})`);
  } else {
    info(`LIVE_ENABLED: ${decision.live.code} — ${decision.live.reason}`);
  }
  if (decision.target.checked) {
    if (decision.target.confirmed) ok(`مقصد ${decision.target.platformId} تأیید شده است.`);
    else warn(`مقصد ${decision.target.platformId} تأیید نشده است. ${decision.target.reason}`);
  }
  say('');

  return finish(decision.exitCode, {
    ok: decision.exitCode === 0,
    code: decision.code,
    mode: decision.mode,
    reason: decision.reason,
    checks,
    paused: decision.paused,
    dryRun: decision.dryRun,
    live: decision.live,
    target: decision.target,
    at: now.toISOString(),
  });
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X]   خطای پیش‌بینی‌نشده: ${error?.stack ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}

export { main };
