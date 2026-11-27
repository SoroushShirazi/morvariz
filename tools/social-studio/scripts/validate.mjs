#!/usr/bin/env node
/**
 * @file validate.mjs — اعتبارسنجی آفلاین یک پست با قواعد برند و سقف‌های پلتفرم.
 *
 * هیچ چیزی را تغییر نمی‌دهد: نه وضعیت پست، نه تقویم، نه قرنطینه. انتقال به
 * `quarantined` و نوشتن audit کار گردش‌کار (workflow) است؛ این اسکریپت فقط
 * می‌گوید «پاس» یا «نقض، با این کدها».
 *
 * اجرا:
 *   node scripts\validate.mjs --post 2026-12-01-case-story
 *   node scripts\validate.mjs --file content/drafts/mypost.json
 *   node scripts\validate.mjs --post X --json
 *
 * کد خروج (جدول lib/publish.mjs):
 *   0 پاس | 1 خطای استفاده | 2 پیکربندی/فایل خوانده نشد | 4 نقض قاعده
 */

import path from 'node:path';
import {
  EXIT_CODES,
  P,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  loadCalendar,
  loadJson,
  loadPlatforms,
  ok,
  parseArgv,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { describeViolation, loadResources, validatePost } from './_validate-core.mjs';

const HELP = `اعتبارسنجی پست — Morvariz Social Studio

استفاده:
  node scripts/validate.mjs --post <شناسهٔ پست> [--json]
  node scripts/validate.mjs --file <مسیر پیش‌نویس.json> [--json]

گزینه‌ها:
  --post <id>    پست را از content/calendar.json بردار
  --file <path>  پست را از یک فایل JSON بردار (شکل خام یا { post: {...} })
  --json         یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h     همین راهنما

چه چیزی بررسی می‌شود:
  • قواعد برند از config/guardrails.json (lib/guardrails.mjs)
  • سقف‌های فنی هر مقصد از config/platforms.json (lib/limits.mjs)
  • ممنوعیت زمان‌بندی بومی پلتفرم (ARCHITECTURE §۸.۵)

کد خروج:
  0 پاس | 1 خطای استفاده | 2 پیکربندی یا فایل خوانده نشد | 4 نقض قاعده
`;

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['post', 'file'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const postId = args.values.post;
  const filePath = args.values.file;
  if (!postId && !filePath) {
    bad('یکی از --post یا --file لازم است.');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (postId && filePath) {
    bad('هم --post و هم --file داده شده؛ فقط یکی مجاز است.');
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const platforms = loadPlatforms();
  if (!platforms.ok) {
    bad(platforms.error);
    return finish(EXIT_CODES.config, { ok: false, error: platforms.error });
  }

  const guardrails = loadJson(path.join(P.config, 'guardrails.json'), 'فایل قواعد برند');
  if (!guardrails.ok) {
    bad(guardrails.error);
    return finish(EXIT_CODES.config, { ok: false, error: guardrails.error });
  }

  // ---- پست ----
  /** @type {Record<string, any>} */
  let post;
  let source;
  if (postId) {
    const calendar = loadCalendar();
    if (!calendar.ok) {
      bad(calendar.error);
      return finish(EXIT_CODES.config, { ok: false, error: calendar.error });
    }
    const found = calendar.posts.find((item) => String(item?.id) === String(postId));
    if (!found) {
      bad(`پست «${postId}» در content/calendar.json نیست.`);
      return finish(EXIT_CODES.config, { ok: false, error: 'POST_NOT_FOUND', postId });
    }
    post = found;
    source = { kind: 'calendar', file: P.calendar };
  } else {
    const absolute = path.isAbsolute(String(filePath)) ? String(filePath) : path.resolve(process.cwd(), String(filePath));
    const parsed = loadJson(absolute, 'فایل پیش‌نویس');
    if (!parsed.ok) {
      bad(parsed.error);
      return finish(EXIT_CODES.config, { ok: false, error: parsed.error, file: absolute });
    }
    post = parsed.value?.post ?? parsed.value;
    if (!post || typeof post !== 'object' || Array.isArray(post)) {
      bad('فایل باید یک پست (شیء) یا { post: {...} } باشد.');
      return finish(EXIT_CODES.config, { ok: false, error: 'BAD_DRAFT_SHAPE', file: absolute });
    }
    source = { kind: 'file', file: absolute };
  }

  const resources = loadResources(P.config);
  head(`اعتبارسنجی ${post.id ?? '(بدون شناسه)'}`);
  info(`منبع: ${source.file}`);
  info(`مقصدها: ${Array.isArray(post.targets) && post.targets.length ? post.targets.join(', ') : '—'}`);
  info(`وضعیت: ${post.state ?? '—'}`);
  if (resources.missing.length > 0) {
    warn(`فایل‌های اختیاری قواعد نیستند، پس آن قواعد اجرا نشدند: ${resources.missing.join(', ')}`);
  }

  const result = await validatePost(post, {
    platforms: platforms.list,
    guardrails: guardrails.value,
    resources,
  });

  if (result.ok) {
    ok('هیچ نقضی پیدا نشد. این پست می‌تواند به مرحلهٔ تأیید برود.');
  } else {
    head(`نقض‌ها (${result.violations.length})`);
    for (const violation of result.violations) {
      bad(describeViolation(violation));
    }
    info(`جمع: ${result.bySeverity.block} نقض مسدودکننده، ${result.bySeverity.warn} هشدار.`);
    info('این اسکریپت چیزی را عوض نکرد. انتقال به quarantined کار گردش‌کار است.');
  }

  return finish(result.ok ? EXIT_CODES.ok : EXIT_CODES.guardrails, {
    ok: result.ok,
    postId: String(post.id ?? ''),
    state: String(post.state ?? ''),
    targets: Array.isArray(post.targets) ? post.targets : [],
    violations: result.violations,
    counts: result.bySeverity,
  });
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
