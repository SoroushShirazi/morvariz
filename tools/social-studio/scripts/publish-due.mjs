#!/usr/bin/env node
/**
 * Publish due approved posts for the Case Room cadence.
 *
 * Selects calendar posts in `approved` state whose `scheduledAt` is at or before
 * `now`, and runs `lib/publish.mjs` for each target. Every safety gate still
 * applies inside publish.mjs: PAUSED, DRY_RUN, LIVE_ENABLED, approval expiry,
 * caps, min gap, target confirmation and account secrets.
 *
 * When live mode is not enabled the script is a quiet no-op (exit 0), so it can
 * run on an automation every few minutes before Meta credentials exist.
 *
 * Usage:
 *   node tools/social-studio/scripts/publish-due.mjs [--dry-run] [--json] [--limit N]
 */
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { P, EXIT_CODES, applyJsonMode, bad, finish, head, info, ok, parseArgv, showHelp, loadCalendar } from './_script.mjs';
import { isMain } from './_cli.mjs';
import { loadLocalEnv } from './_local-env.mjs';
import { decide } from '../lib/guard.mjs';

const HELP = `انتشار پست‌های سررسیدشدهٔ تأییدشده — Social Studio

استفاده:
  node tools/social-studio/scripts/publish-due.mjs [--dry-run] [--limit N] [--json]

پست‌هایی انتخاب می‌شوند که:
  - وضعیتشان approved باشد
  - scheduledAt آن‌ها <= اکنون باشد
  - پلتفرمشان در حالت live مجاز باشد (وگرنه بی‌صدا رد می‌شود)

همهٔ قواعد امنیتی داخل lib/publish.mjs اجرا می‌شوند: قفل‌ها، LIVE_ENABLED، انقضای تأیید، سقف‌ها، فاصلهٔ حداقل، تأیید مقصد و کلیدها.
خروجی: 0 بدون خطا (یا حالت live فعال نیست) | 1 خطای انتشار | 2 خطای پیکربندی/استفاده
`;

async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['limit'], flags: ['dry-run', 'json'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`پارامتر ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const dryRun = args.flags.has('dry-run');
  const limit = Number(args.values.limit ?? 0) > 0 ? Number(args.values.limit) : 0;
  loadLocalEnv();

  head('انتشار پست‌های سررسیدشده');
  const calendar = loadCalendar();
  if (!calendar.ok) {
    bad(calendar.error || 'تقویم خوانده نشد.');
    return finish(EXIT_CODES.config, { ok: false, error: 'CALENDAR_UNREADABLE' });
  }
  const now = new Date();
  const due = calendar.posts
    .filter((post) => String(post?.state ?? '') === 'approved')
    .map((post) => ({ post, at: new Date(String(post?.scheduledAt ?? '')) }))
    .filter(({ at }) => !Number.isNaN(at.getTime()) && at.getTime() <= now.getTime())
    .sort((a, b) => a.at.getTime() - b.at.getTime())
    .slice(0, limit > 0 ? limit : undefined);

  if (due.length === 0) {
    info('پست approved و سررسیدشده‌ای وجود ندارد.');
    return finish(EXIT_CODES.ok, { ok: true, due: 0, attempted: 0, published: [], skipped: [] });
  }

  const publishScript = path.join(P.studio, 'lib', 'publish.mjs');
  const results = [];
  let attempted = 0;

  for (const { post, at } of due) {
    const postId = String(post.id ?? '');
    const targets = Array.isArray(post.targets) ? post.targets.map(String) : [];
    for (const platformId of targets) {
      const guard = await decide({ argv: dryRun ? ['--dry-run'] : [], env: process.env, runtimeDir: P.runtime, platformId, now });
      if (guard.mode !== 'live' && !dryRun) {
        results.push({ postId, platformId, status: 'skipped', code: guard.code, reason: guard.reason });
        continue;
      }
      attempted += 1;
      const spawnArgs = [publishScript, '--post', postId, '--platform', platformId];
      if (dryRun) spawnArgs.push('--dry-run');
      const child = spawnSync(process.execPath, spawnArgs, { cwd: P.repo, env: process.env, encoding: 'utf8', windowsHide: true });
      const output = `${child.stdout ?? ''}\n${child.stderr ?? ''}`.trim();
      const lastLines = output.split(/\r?\n/).filter(Boolean).slice(-3).join(' | ');
      const result = {
        postId,
        platformId,
        status: child.status === 0 ? (dryRun ? 'dry-run' : 'published') : 'failed',
        scheduledAt: at.toISOString(),
        exit: child.status,
        detail: lastLines,
      };
      results.push(result);
      if (child.status !== 0) {
        bad(`${postId} → ${platformId}: انتشار ناموفق (exit ${child.status}) ${lastLines}`);
      } else if (dryRun) {
        info(`${postId} → ${platformId}: dry-run موفق`);
      } else {
        ok(`${postId} → ${platformId}: منتشر شد`);
      }
    }
  }

  const failed = results.filter((r) => r.status === 'failed');
  const skipped = results.filter((r) => r.status === 'skipped');
  if (skipped.length > 0 && attempted === 0) {
    info(`حالت live فعال نیست؛ ${skipped.length} مورد رد شد (مثلاً ${skipped[0].code}).`);
  }
  return finish(failed.length > 0 ? EXIT_CODES.adapter : EXIT_CODES.ok, {
    ok: failed.length === 0,
    due: due.length,
    attempted,
    results,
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
