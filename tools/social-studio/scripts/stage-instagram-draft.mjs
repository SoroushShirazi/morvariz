#!/usr/bin/env node
/**
 * Stage an Instagram draft JSON into `content/calendar.json` as `validated`.
 *
 * It builds the canonical, read-only `payload` (including per-target account
 * identity), validates the content against the real guardrails/limits, and
 * inserts/replaces the post so it can be reviewed or approved.
 *
 * Requires `.env.social` + `config/accounts.json` (run configure-instagram) for
 * the canonical account identity. Before Meta credentials exist, `--identity`
 * can supply an explicit review identity (for example the Instagram handle) so
 * content can enter the local review queue. Re-stage after configuring IDs if
 * the account identity changes, and before live approval.
 *
 * Usage:
 *   node tools/social-studio/scripts/stage-instagram-draft.mjs --file content/drafts/<file>.json [--identity Morvariz]
 */
import fs from 'node:fs';
import path from 'node:path';
import {
  P,
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  loadAccounts,
  loadCalendar,
  ok,
  parseArgv,
  showHelp,
} from './_script.mjs';
import { isMain, readJsonSafe } from './_cli.mjs';
import { loadLocalEnv } from './_local-env.mjs';
import { loadResources, validatePost } from './_validate-core.mjs';
import { buildPayloadForHash } from './_approve-core.mjs';
import { appendJsonl, findPost, updateCalendar } from '../lib/calendar.mjs';
import { hashPayload } from '../lib/canonical.mjs';
import { loadPlatforms } from './_script.mjs';

const HELP = `ورود پیش‌نویس اینستاگرام به تقویم — Morvariz Social Studio

استفاده:
  node scripts/stage-instagram-draft.mjs --file <مسیر پیش‌نویس.json> [--identity <شناسه>] [--json]

گزینه‌ها:
  --file <path>       فایل پیش‌نویس در content/drafts یا مسیر دلخواه
  --identity <value>  شناسهٔ جایگزین حساب فقط وقتی config/accounts.json نیست یا شناسه ندارد (مثلاً Morvariz)
  --json              خروجی یک‌خطی JSON
  --help, -h          راهنما

پیش‌نیاز:
  - .env.social (توکن/شناسه‌ها) — برای ورود به صف مرور الزامی نیست
  - config/accounts.json (با configure-instagram.mjs ساخته می‌شود) — یا --identity صریح
  - اعتبارسنجی guardrails و limits باید پاس شود

خروجی: 0 موفق | 1 خطای استفاده | 2 پیکربندی | 4 نقض قاعده | 5 خطای payload
`;

const POST_ID_PATTERN = /^[A-Za-z0-9][A-Za-z0-9_-]{0,63}$/;

async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['file', 'identity'], flags: ['json'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`پارامتر ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const fileArg = String(args.values.file ?? '').trim();
  if (!fileArg) {
    bad('مسیر پیش‌نویس لازم است: --file <path>');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const draftPath = path.isAbsolute(fileArg) ? fileArg : path.resolve(P.repo, fileArg);
  if (!fs.existsSync(draftPath)) {
    bad(`فایل پیش‌نویس پیدا نشد: ${draftPath}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'DRAFT_NOT_FOUND' });
  }
  let draft;
  try {
    draft = JSON.parse(fs.readFileSync(draftPath, 'utf8'));
  } catch (error) {
    bad(`JSON پیش‌نویس خوانده نشد: ${error.message}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'DRAFT_UNREADABLE' });
  }
  const post = draft?.post ?? draft;
  if (!post || typeof post !== 'object' || Array.isArray(post)) {
    bad('شکل پیش‌نویس نامعتبر است.');
    return finish(EXIT_CODES.config, { ok: false, error: 'DRAFT_SHAPE' });
  }
  const postId = String(post.id ?? '').trim();
  if (!POST_ID_PATTERN.test(postId)) {
    bad('شناسهٔ پست نامعتبر است (فقط حروف/عدد/_/- تا 64 نویسه).');
    return finish(EXIT_CODES.config, { ok: false, error: 'POST_ID_INVALID' });
  }
  const targets = Array.isArray(post.targets) ? post.targets.map(String) : [];
  if (targets.length === 0) {
    bad('مقصدهای پست خالی است.');
    return finish(EXIT_CODES.config, { ok: false, error: 'TARGETS_EMPTY' });
  }

  head(`ورود پیش‌نویس ${postId}`);
  const env = loadLocalEnv();
  info(env.loaded ? '.env.social خوانده شد.' : '.env.social وجود ندارد؛ فقط env فعلی استفاده می‌شود.');
  const accounts = loadAccounts();
  const identityFallback = String(args.values.identity ?? '').trim();
  if (!accounts.ok && !identityFallback) {
    bad(accounts.error || 'config/accounts.json خوانده نشد.');
    info('ابتدا .env.social را پر کن و configure-instagram.mjs را اجرا کن، یا --identity <شناسه> بده.');
    return finish(EXIT_CODES.config, { ok: false, error: 'ACCOUNTS_MISSING' });
  }
  if (!accounts.ok) {
    info('config/accounts.json آماده نیست؛ شناسهٔ صریح --identity برای صف مرور استفاده می‌شود (نه انتشار زنده).');
  }

  const platforms = loadPlatforms();
  const guardrails = readJsonSafe(path.join(P.config, 'guardrails.json'));
  if (!platforms.ok || !guardrails.ok) {
    bad('پیکربندی platforms/guardrails خوانده نشد.');
    return finish(EXIT_CODES.config, { ok: false, error: 'CONFIG_UNREADABLE' });
  }
  const resources = loadResources(P.config);
  if (resources.missing.length > 0) info(`هشدار منابع گمشده: ${resources.missing.join(', ')}`);
  const validation = await validatePost(post, {
    platforms: platforms.list,
    guardrails: guardrails.value,
    resources,
  });
  if (!validation.ok) {
    bad('اعتبارسنجی محتوا رد شد:');
    for (const violation of validation.violations) {
      bad(`  ${violation.code} ${violation.field ? `[${violation.field}]` : ''} ${violation.reasonFa ?? ''}`);
    }
    return finish(EXIT_CODES.guardrails, {
      ok: false,
      error: 'VALIDATION_FAILED',
      violations: validation.violations,
    });
  }
  ok('اعتبارسنجی محتوا پاس شد.');

  const identityFor = (platformId) => {
    const account = accounts.ok ? accounts.accounts?.[platformId] : null;
    if (account && typeof account === 'object') {
      const candidates = [
        account.expectedIdentity?.value,
        account.accountId,
        account.pageId,
        account.boardId,
        account.actorUrn,
      ];
      for (const value of candidates) {
        if (typeof value === 'string' && value.trim() !== '' && !/^REPLACE/i.test(value.trim())) {
          return value.trim();
        }
      }
    }
    return identityFallback;
  };

  const locales = Array.isArray(post.locales) ? post.locales.map(String) : [];
  const localeByPlatform = post.localeByPlatform && typeof post.localeByPlatform === 'object' ? post.localeByPlatform : {};
  const assets = Array.isArray(post.assets) ? post.assets : [];
  const media = assets
    .filter((asset) => asset?.type === 'image' || asset?.type === 'video')
    .map((asset, index) => {
      const locale = localeByPlatform[targets[0]]?.[0] ?? locales[0] ?? 'fa';
      const entry = post.texts?.[locale] ?? {};
      return {
        index,
        role: asset.type === 'video' ? 'video' : 'image',
        sha256: String(asset.sha256 ?? ''),
        mime: String(asset.contentType ?? ''),
        width: Number.isInteger(asset.width) ? asset.width : 0,
        height: Number.isInteger(asset.height) ? asset.height : 0,
        durationMs: asset.type === 'video'
          ? (asset.durationMs === null || asset.durationMs === undefined
            ? (Number.isFinite(Number(asset.durationSeconds)) ? Math.round(Number(asset.durationSeconds) * 1000) : null)
            : Number(asset.durationMs))
          : null,
        alt: String(asset.altText ?? entry.altText ?? asset.altText ?? ''),
      };
    });

  const payloadTargets = targets.map((platformId, index) => {
    const locale = localeByPlatform[platformId]?.[0] ?? locales[0] ?? 'fa';
    const entry = post.texts?.[locale];
    const text = typeof entry === 'string' ? entry : String(entry?.text ?? '');
    const hashtags = Array.isArray(entry?.hashtags) ? entry.hashtags.map(String) : [];
    // The first target's cover alt is used for all assets here (single image/carousel shares alt).
    const sharedAlt = typeof entry === 'object' && entry ? String(entry.altText ?? '') : '';
    return {
      platformId,
      locale,
      text,
      hashtags,
      link: post.link ?? null,
      firstComment: post.firstComment ?? null,
      media: media.map((item, mediaIndex) => ({
        ...item,
        index: mediaIndex,
        alt: item.alt || sharedAlt,
      })),
      accountIdentity: identityFor(platformId),
    };
  });

  // Normalize exactly as `_approve-core.buildPayloadForHash` does.
  const candidate = {
    id: postId,
    payload: { v: 1, postId, targets: payloadTargets },
  };
  const built = buildPayloadForHash(candidate, identityFor);
  if (!built.ok) {
    bad(`ساخت payload ممکن نشد: ${built.message}`);
    return finish(EXIT_CODES.approval, { ok: false, error: built.code, details: built.details });
  }

  const now = new Date().toISOString();
  const staged = {
    ...post,
    id: postId,
    state: 'validated',
    payload: built.payload,
    createdAt: post.createdAt ?? now,
    updatedAt: now,
    approval: null,
    history: Array.isArray(post.history) ? post.history : [],
  };

  const calendar = loadCalendar();
  if (!calendar.ok && !calendar.missing) {
    bad(calendar.error || 'تقویم خوانده نشد.');
    return finish(EXIT_CODES.config, { ok: false, error: 'CALENDAR_UNREADABLE' });
  }
  let replaced = false;
  await updateCalendar(
    P.calendar,
    (data) => {
      if (!Array.isArray(data.posts)) data.posts = [];
      const found = findPost(data, postId);
      if (found.post) {
        const state = String(found.post.state ?? '');
        if (!['idea', 'drafted', 'validated', 'quoted'].includes(state)) {
          throw new Error(`پست ${postId} در وضعیت ${state} است و بازنویسی نمی‌شود.`);
        }
        data.posts[found.index] = staged;
        replaced = true;
      } else {
        data.posts.push(staged);
      }
      data.updatedAt = now;
      return [];
    },
    { lockDir: path.join(P.runtime, 'locks') },
  );
  await appendJsonl(P.audit, {
    at: now,
    event: 'post.staged',
    postId,
    state: 'validated',
    targets,
    source: path.relative(P.repo, draftPath).replace(/\\/g, '/'),
  }).catch(() => {});

  ok(`پست ${postId} ${replaced ? 'به‌روزرسانی' : 'اضافه'} شد و در صف تأیید (validated) است.`);
  info(`مقصدها: ${targets.join(', ')} | زمان برنامه‌ریزی: ${staged.scheduledAt ?? '-'}`);
  return finish(EXIT_CODES.ok, {
    ok: true,
    postId,
    state: 'validated',
    replaced,
    targets,
    accountIdentity: built.payload.targets[0]?.accountIdentity ?? '',
    payloadHash: `sha256:${hashPayload(built.payload)}`,
  });
}

if (isMain(import.meta.url)) {
  main()
    .then((code) => {
      process.exitCode = code;
    })
    .catch((error) => {
      process.stderr.write(`[X] ${error?.stack ?? error}\n`);
      process.exitCode = EXIT_CODES.config;
    });
}
