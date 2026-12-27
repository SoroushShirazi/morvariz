#!/usr/bin/env node
/**
 * One-step chat approval:
 *   1) verify the post is validated (or already approved),
 *   2) grant the real canonical approval via `_approve-core.mjs`,
 *   3) publish the Instagram target via `lib/publish.mjs` (live only when all
 *      safety gates are enabled; otherwise fail closed).
 *
 * Usage:
 *   node tools/social-studio/scripts/approve-and-publish.mjs --post <id> --approver "owner:chat"
 *   node tools/social-studio/scripts/approve-and-publish.mjs --post <id> --dry-run
 *
 * Secrets are read from `.env.social` (gitignored). No secret is printed.
 */
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import {
  P,
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  ok,
  parseArgv,
  showHelp,
} from './_script.mjs';
import { isMain, readJsonSafe } from './_cli.mjs';
import { loadLocalEnv } from './_local-env.mjs';
import { approvePost } from './_approve-core.mjs';
import { loadCalendar } from './_script.mjs';
import { loadResources, validatePost } from './_validate-core.mjs';
import { loadPlatforms } from './_script.mjs';

const HELP = `تأیید و انتشار از چت — Morvariz Social Studio

استفاده:
  node scripts/approve-and-publish.mjs --post <id> --approver <name> [--platform instagram] [--dry-run]
  node scripts/approve-and-publish.mjs --post <id> --check-only

گزینه‌ها:
  --post <id>         شناسهٔ پست در content/calendar.json
  --approver <name>   نام تأییدکننده (پیش‌فرض: owner:chat)
  --platform <id>     پلتفرم مقصد (پیش‌فرض: instagram)
  --dry-run           فقط تأیید و انتشار آزمایشی؛ وضعیت پست تغییر نمی‌کند
  --check-only        فقط اعتبارسنجی و وضعیت را گزارش کن
  --json              خروجی JSON یک‌خطی
  --help, -h          همین راهنما

خروجی: 0 موفق | 1 خطای استفاده | 2 پیکربندی | 3 قفل/وضعیت | 4 نقض قاعده | 5 نقض تأیید | 6 خطای انتشار
`;

async function main() {
  const args = parseArgv(process.argv.slice(2), {
    values: ['post', 'approver', 'platform', 'note'],
    flags: ['dry-run', 'check-only'],
  });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`پارامتر ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const postId = String(args.values.post ?? '').trim();
  if (!postId) {
    bad('شناسهٔ پست لازم است: --post <id>');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const platformId = String(args.values.platform ?? 'instagram').trim() || 'instagram';
  const approver = String(args.values.approver ?? process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:chat').trim() || 'owner:chat';
  const note = String(args.values.note ?? '').trim();
  const dryRun = args.flags.has('dry-run');
  const checkOnly = args.flags.has('check-only');

  loadLocalEnv();

  head(`پست ${postId}`);
  const calendar = loadCalendar();
  if (!calendar.ok) {
    bad(calendar.error || 'تقویم خوانده نشد.');
    return finish(EXIT_CODES.config, { ok: false, error: 'CALENDAR_UNREADABLE' });
  }
  const post = calendar.posts.find((item) => String(item?.id) === postId);
  if (!post) {
    bad(`پست «${postId}» در content/calendar.json پیدا نشد.`);
    return finish(EXIT_CODES.config, { ok: false, error: 'POST_NOT_FOUND' });
  }

  // Validate content with the real guardrails/limits before changing state.
  const platforms = loadPlatforms();
  const guardrails = readJsonSafe(path.join(P.config, 'guardrails.json'));
  if (!platforms.ok || !guardrails.ok) {
    bad('پیکربندی platforms/guardrails خوانده نشد.');
    return finish(EXIT_CODES.config, { ok: false, error: 'CONFIG_UNREADABLE' });
  }
  const resources = loadResources(P.config);
  if (resources.missing.length > 0) {
    info(`هشدار منبع‌های گمشده: ${resources.missing.join(', ')}`);
  }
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

  if (checkOnly) {
    info(`وضعیت: ${post.state}`);
    info(`زمان برنامه‌ریزی: ${post.scheduledAt ?? '-'}`);
    info(`مقصدها: ${(post.targets ?? []).join(', ')}`);
    return finish(EXIT_CODES.ok, { ok: true, postId, state: String(post.state), dryRun });
  }

  let state = String(post.state ?? '');
  if (state === 'validated') {
    const approved = await approvePost({
      postId,
      approver,
      note,
      channel: 'chat-approval',
    });
    if (!approved.ok) {
      bad(approved.message || approved.code || 'تأیید ناموفق بود.');
      if (approved.code === 'PAYLOAD_INCOMPLETE' || approved.code === 'NO_PAYLOAD') {
        info('ابتدا .env.social را پر کن و configure-instagram.mjs را اجرا کن.');
      }
      return finish(approved.exit === 5 ? EXIT_CODES.approval : EXIT_CODES.stuck, {
        ok: false,
        error: approved.code,
        message: approved.message,
      });
    }
    state = 'approved';
    ok(`تأیید ثبت شد (${approved.record?.approvalId ?? 'approval'}); انقضا: ${approved.record?.expiresAt ?? '-'}`);
    if (note) info(`یادداشت تأیید: ${note}`);
  } else if (state === 'approved' && dryRun) {
    info('پست از قبل approved است؛ در حالت dry-run فقط انتشار آزمایشی انجام می‌شود.');
  } else if (state !== 'approved') {
    bad(`وضعیت «${state}» قابل انتشار نیست. باید validated یا approved باشد.`);
    return finish(EXIT_CODES.stuck, { ok: false, error: `STATE_${state.toUpperCase()}` });
  }

  const publishScript = path.join(P.studio, 'lib', 'publish.mjs');
  const publishArgs = [publishScript, '--post', postId, '--platform', platformId];
  if (dryRun) publishArgs.push('--dry-run');
  const child = spawnSync(process.execPath, publishArgs, {
    cwd: P.repo,
    env: process.env,
    encoding: 'utf8',
    windowsHide: true,
  });
  const stdout = String(child.stdout ?? '').trim();
  const stderr = String(child.stderr ?? '').trim();
  if (stderr) {
    // publish.mjs writes human/audit logs to stderr only when not JSON mode; keep concise.
    for (const line of stderr.split(/\r?\n/).slice(-12)) info(line);
  }
  let published = null;
  if (stdout) {
    try {
      published = JSON.parse(stdout.split(/\r?\n/).filter(Boolean).pop());
    } catch {
      info(stdout.slice(-500));
    }
  }
  if (child.error) {
    bad(`اجرای publish ممکن نشد: ${child.error.message}`);
    return finish(EXIT_CODES.config, { ok: false, error: 'PUBLISH_SPAWN_FAILED' });
  }
  if (child.status !== 0 || !published?.ok) {
    bad(`انتشار انجام نشد (exit ${child.status}): ${published?.code || 'UNKNOWN'} ${published?.error || ''}`);
    return finish(
      child.status === 5 ? EXIT_CODES.approval : child.status === 6 ? EXIT_CODES.adapter : EXIT_CODES.stuck,
      { ok: false, error: published?.error || 'PUBLISH_FAILED', publishExit: child.status, dryRun: Boolean(published?.dryRun) },
    );
  }
  if (dryRun) {
    ok('انتشار آزمایشی موفق بود؛ پست واقعی منتشر نشد (dry-run).');
  } else if (published.dryRun) {
    bad('انتشار واقعی انجام نشد: کلید LIVE_ENABLED یا پیش‌نیازهای live فعال نیست.');
    return finish(EXIT_CODES.stuck, {
      ok: false,
      error: 'LIVE_NOT_ENABLED',
      dryRun: true,
      postId,
    });
  } else {
    ok(`پست واقعی منتشر شد. remoteId=${published.externalId ?? '-'}`);
  }
  return finish(EXIT_CODES.ok, {
    ok: true,
    postId,
    platformId,
    dryRun: Boolean(published.dryRun),
    externalId: published.externalId ?? '',
    url: published.url ?? '',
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
