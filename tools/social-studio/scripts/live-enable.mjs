#!/usr/bin/env node
/**
 * @file live-enable.mjs — صدور کلید کوتاه‌عمرِ انتشار واقعی.
 *
 * قاعدهٔ سخت (SAFETY D1): هیچ سوئیچ یا متغیر محیطی نمی‌تواند حالت را live کند.
 * فقط `runtime/LIVE_ENABLED` این کار را می‌کند، و آن هم:
 *   • حداکثر ۷ روز عمر دارد (lib/guard.mjs#LIVE_MAX_AGE_MS)
 *   • فقط وقتی `runtime/DRY_RUN` دیگر وجود ندارد صادر می‌شود
 *   • هویت حساب‌های هر مقصد را هش می‌کند تا کلید به حساب اشتباه نخورد
 *
 * این اسکریپت هیچ رازی نمی‌خواند و هیچ رازی چاپ نمی‌کند: فقط `secrets` را
 * نادیده می‌گیرد و از شناسه‌های غیررازِ حساب هش می‌سازد.
 *
 * اجرا:
 *   node scripts\live-enable.mjs --days 3            (فقط نمایش، بدون نوشتن)
 *   node scripts\live-enable.mjs --days 3 --yes
 *
 * کد خروج: 0 موفق | 1 استفاده | 2 پیکربندی | 3 مسدود (DRY_RUN یا PAUSED)
 */

import fs from 'node:fs';
import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  guardSnapshot,
  head,
  info,
  loadAccounts,
  loadPlatforms,
  ok,
  parseArgv,
  pathsFor,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { canonicalize, sha256 } from '../lib/canonical.mjs';

const HELP = `فعال‌کردن انتشار واقعی — Morvariz Social Studio

استفاده:
  node scripts/live-enable.mjs --days <۱..۷> [--yes] [--json]

گزینه‌ها:
  --days <n>   چند روز کلید معتبر باشد (حداکثر ۷)
  --yes        بدون این سوئیچ فقط پیش‌نمایش نشان داده می‌شود
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

پیش‌شرط‌ها:
  • runtime/DRY_RUN نباید وجود داشته باشد (یعنی یک دور کامل dry-run دیده‌ای)
  • config/accounts.json باید وجود داشته باشد و شناسهٔ حساب داشته باشد
  • runtime/PAUSED بهتر است نباشد؛ وگرنه کلید ساخته می‌شود ولی اثری ندارد

آنچه نوشته می‌شود: runtime/LIVE_ENABLED
برای لغو: فایل را پاک کن یا  node scripts/live-enable.mjs --revoke --yes

کد خروج:
  0 موفق | 1 خطای استفاده | 2 پیکربندی | 3 مسدود
`;

/** حداکثر عمر مجاز؛ آینهٔ LIVE_MAX_AGE_MS در lib/guard.mjs. */
const MAX_DAYS = 7;

/**
 * فیلدهای غیررازِ حساب که هویت مقصد را می‌سازند.
 * هر چیزی مثل token/secret/password/key عمداً این‌جا نیست و خوانده هم نمی‌شود.
 */
const IDENTITY_FIELDS = [
  'accountId',
  'pageId',
  'boardId',
  'authorUrn',
  'apiBase',
  'locale',
  'username',
  'handle',
  'profileUrl',
];

/**
 * هش هویت یک مقصد: شناسهٔ پلتفرم + شناسه‌های غیرراز.
 * @param {string} platformId
 * @param {Record<string, any>} account
 * @returns {string|null}
 */
export function identityHash(platformId, account) {
  /** @type {Record<string, any>} */
  const identifiers = { platformId };
  let usable = 0;
  for (const field of IDENTITY_FIELDS) {
    const value = account?.[field];
    if (typeof value === 'string' && value.trim() !== '' && !/^REPLACE/i.test(value.trim())) {
      identifiers[field] = value.trim();
      usable += 1;
    }
  }
  const expected = account?.expectedIdentity;
  if (expected && typeof expected === 'object' && typeof expected.value === 'string' && expected.value.trim()) {
    identifiers.expectedIdentity = expected.value.trim();
    usable += 1;
  }
  if (usable === 0) return null;
  return `sha256:${sha256(canonicalize(identifiers))}`;
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['days'], flags: ['yes', 'revoke'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const paths = pathsFor();
  const liveFile = path.join(paths.runtime, 'LIVE_ENABLED');

  // ---- لغو ----
  if (args.flags.has('revoke')) {
    if (!fs.existsSync(liveFile)) {
      info('کلید LIVE_ENABLED وجود ندارد؛ چیزی برای لغو نیست.');
      return finish(EXIT_CODES.ok, { ok: true, revoked: false });
    }
    if (!args.flags.has('yes')) {
      warn('برای لغو، همین دستور را با --yes تکرار کن:');
      info(`  node scripts\\live-enable.mjs --revoke --yes`);
      return finish(EXIT_CODES.usage, { ok: false, error: 'NEED_YES' });
    }
    fs.rmSync(liveFile);
    ok('کلید LIVE_ENABLED پاک شد؛ سیستم به حالت dry-run برگشت.');
    return finish(EXIT_CODES.ok, { ok: true, revoked: true });
  }

  // ---- پارامترها ----
  const rawDays = args.values.days;
  if (rawDays === undefined) {
    bad('تعداد روز لازم است: --days <۱..۷>');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const days = Number(rawDays);
  if (!Number.isFinite(days) || days <= 0 || !Number.isInteger(days)) {
    bad('مقدار --days باید عدد صحیح مثبت باشد.');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (days > MAX_DAYS) {
    bad(`عمر کلید حداکثر ${MAX_DAYS} روز است؛ ${days} روز را lib/guard.mjs نامعتبر می‌داند.`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  // ---- پیش‌شرط‌ها ----
  head('پیش‌شرط‌ها');
  const guard = await guardSnapshot();

  if (guard.dryRun) {
    bad('runtime/DRY_RUN هنوز وجود دارد، پس کلید واقعی صادر نمی‌شود.');
    info('اول یک دور کامل dry-run بگیر و خروجی را ببین:');
    info('  node scripts\\status.mjs');
    info('  node scripts\\smoke.mjs');
    info('وقتی مطمئن شدی، فایل runtime\\DRY_RUN را خودت پاک کن و دوباره بیا.');
    return finish(EXIT_CODES.paused, {
      ok: false,
      error: 'DRY_RUN_PRESENT',
      message: 'DRY_RUN وجود دارد؛ انتشار واقعی مسدود است.',
    });
  }
  ok('DRY_RUN نیست.');

  if (guard.paused) {
    warn('PAUSED فعال است؛ کلید ساخته می‌شود ولی تا وقتی PAUSED هست هیچ انتشارى انجام نمی‌شود.');
  }

  const platforms = loadPlatforms();
  if (!platforms.ok) {
    bad(platforms.error);
    return finish(EXIT_CODES.config, { ok: false, error: platforms.error });
  }

  const accounts = loadAccounts();
  if (!accounts.ok) {
    bad(accounts.error);
    return finish(EXIT_CODES.config, { ok: false, error: accounts.error });
  }

  /** @type {Record<string, string>} */
  const identityHashes = {};
  /** @type {string[]} */
  const skipped = [];
  for (const [platformId, account] of Object.entries(accounts.accounts)) {
    if (account?.enabled === false) {
      skipped.push(`${platformId} (خاموش)`);
      continue;
    }
    if (!platforms.byId.has(platformId)) {
      skipped.push(`${platformId} (در platforms.json نیست)`);
      continue;
    }
    const hash = identityHash(platformId, account);
    if (!hash) {
      skipped.push(`${platformId} (شناسهٔ حساب ندارد)`);
      continue;
    }
    identityHashes[platformId] = hash;
  }
  if (skipped.length > 0) info(`رد شد: ${skipped.join('، ')}`);
  if (Object.keys(identityHashes).length === 0) {
    bad('هیچ حساب قابل استفاده‌ای در config/accounts.json نیست؛ کلید هویت خالی معتبر نیست.');
    info('از config/accounts.example.json کپی بگیر و accountId هر مقصد را پر کن.');
    return finish(EXIT_CODES.config, { ok: false, error: 'NO_USABLE_ACCOUNT' });
  }
  ok(`${Object.keys(identityHashes).length} مقصد هش هویت گرفت.`);

  const now = new Date();
  const expiresAt = new Date(now.getTime() + days * 86400000).toISOString();
  const doc = {
    schemaVersion: 1,
    grantedAt: now.toISOString(),
    expiresAt,
    days,
    grantedBy: String(process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:cli'),
    via: 'scripts/live-enable.mjs',
    targets: Object.keys(identityHashes).sort(),
    identityHashes,
    noteFa: 'این کلید حداکثر ۷ روز معتبر است. اولین انتشار واقعی هر مقصد جداگانه به runtime/targets/<id>.confirmed نیاز دارد.',
  };

  head('کلیدی که ساخته می‌شود');
  info(`مقصدها: ${doc.targets.join(', ')}`);
  info(`صادرشده: ${now.toISOString()}`);
  info(`انقضا: ${expiresAt} (${days} روز)`);

  if (!args.flags.has('yes')) {
    warn('بدون --yes هیچ فایلی نوشته نشد. برای صدور:');
    info(`  node scripts\\live-enable.mjs --days ${days} --yes`);
    return finish(EXIT_CODES.usage, { ok: false, error: 'NEED_YES', preview: doc });
  }

  fs.mkdirSync(paths.runtime, { recursive: true });
  fs.writeFileSync(liveFile, `${JSON.stringify(doc, null, 2)}\n`, 'utf8');
  ok(`کلید نوشته شد: ${liveFile}`);
  info('برای لغو فوری:  node scripts\\live-enable.mjs --revoke --yes');
  if (guard.paused) warn('یادت باشد PAUSED هنوز فعال است.');

  return finish(EXIT_CODES.ok, { ok: true, file: liveFile, doc });
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X]   خطای پیش‌بینی‌نشده: ${error?.message ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}
