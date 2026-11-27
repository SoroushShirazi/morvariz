#!/usr/bin/env node
/**
 * @file confirm-target.mjs — قفل‌کردن یک مقصد برای اولین انتشار واقعی.
 *
 * چرا: اولین پست واقعی روی یک حساب جدید پرخطرترین لحظه است. SAFETY (K/D1)
 * می‌گوید تا وقتی `runtime/targets/<platformId>.confirmed` نباشد، انتشار
 * واقعی آن مقصد انجام نمی‌شود. این اسکریپت فقط وقتی آن فایل را می‌سازد که
 * در `runtime/audit.jsonl` شاهدِ یک dry-run موفق برای همان مقصد باشد.
 *
 * اجرا:
 *   node scripts\confirm-target.mjs --platform linkedin-company
 *   node scripts\confirm-target.mjs --platform linkedin-company --yes
 *
 * کد خروج: 0 موفق | 1 استفاده | 2 پیکربندی | 3 شاهد dry-run نیست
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
  loadPlatforms,
  ok,
  parseArgv,
  pathsFor,
  readAudit,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `تأیید مقصد — Morvariz Social Studio

استفاده:
  node scripts/confirm-target.mjs --platform <شناسهٔ پلتفرم> [--yes] [--json]

گزینه‌ها:
  --platform <id>  شناسهٔ پلتفرم از config/platforms.json (مثل linkedin-company)
  --yes            فایل تأیید را بنویس؛ بدون آن فقط شاهدِ پیدا‌شده را نشان می‌دهد
  --json           یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h       همین راهنما

قاعده:
  تا وقتی در runtime/audit.jsonl یک publish.dry_run موفق برای این مقصد نباشد،
  فایل runtime/targets/<id>.confirmed ساخته نمی‌شود.

لغو تأیید (یک خط):
  del "runtime\\targets\\<id>.confirmed"

کد خروج:
  0 موفق | 1 خطای استفاده | 2 پیکربندی | 3 شاهد dry-run نیست
`;

/**
 * آیا این خط audit شاهد یک dry-run موفق برای این مقصد است؟
 * دو شکل قدیمی و جدید پشتیبانی می‌شود: `action` و `event`.
 * @param {Record<string, any>} line
 * @param {string} platformId
 * @returns {boolean}
 */
export function isDryRunEvidence(line, platformId) {
  if (!line || typeof line !== 'object') return false;
  if (String(line.platformId ?? '') !== platformId) return false;
  if (line.dryRun !== true) return false;
  const kind = String(line.event ?? line.action ?? '');
  if (kind !== 'publish.dry_run' && kind !== 'publish') return false;
  if (line.result === 'failed' || line.ok === false) return false;
  if (kind === 'publish' && line.result && line.result !== 'simulated') return false;
  return true;
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { values: ['platform'], flags: ['yes'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const platformId = String(args.values.platform ?? '').trim();
  if (!platformId) {
    bad('شناسهٔ پلتفرم لازم است: --platform <id>');
    return showHelp(HELP, EXIT_CODES.usage);
  }
  if (platformId.includes(':') || /[\\/]/.test(platformId) || platformId.includes('..')) {
    bad('شناسهٔ مقصد باید شناسهٔ پایهٔ پلتفرم باشد، بدون اسلات و بدون مسیر (مثل linkedin-company).');
    return showHelp(HELP, EXIT_CODES.usage);
  }

  const platforms = loadPlatforms();
  if (!platforms.ok) {
    bad(platforms.error);
    return finish(EXIT_CODES.config, { ok: false, error: platforms.error });
  }
  if (!platforms.byId.has(platformId)) {
    bad(`پلتفرم «${platformId}» در config/platforms.json نیست.`);
    return finish(EXIT_CODES.config, { ok: false, error: 'PLATFORM_UNKNOWN', platformId });
  }

  const paths = pathsFor();
  const audit = readAudit(Infinity);
  const evidence = audit.lines.filter((line) => isDryRunEvidence(line, platformId));

  head(`تأیید مقصد ${platformId}`);
  if (audit.missing) {
    info('runtime/audit.jsonl وجود ندارد؛ پس شاهدی هم نیست.');
  }
  if (evidence.length === 0) {
    bad(`در audit هیچ dry-run موفق برای «${platformId}» نیست.`);
    info('اول یک dry-run بگیر:');
    info(`  node lib\\publish.mjs --post <شناسهٔ پست> --platform ${platformId} --dry-run`);
    info('بعد دوباره همین دستور را بزن.');
    return finish(EXIT_CODES.paused, {
      ok: false,
      error: 'NO_DRY_RUN_EVIDENCE',
      platformId,
      auditLines: audit.total,
    });
  }

  const last = evidence[evidence.length - 1];
  ok(`${evidence.length} شاهد dry-run پیدا شد. آخرین: ${faDate(last.at)}`);
  info(`  پست: ${last.postId ?? '—'}  |  زبان: ${last.locale ?? '—'}  |  runId: ${last.runId ?? '—'}`);
  info(`  هش: ${String(last.payloadHash ?? '').slice(0, 16)}…`);

  const targetsDir = path.join(paths.runtime, 'targets');
  const file = path.join(targetsDir, `${platformId}.confirmed`);
  const removal = `del "${path.join('runtime', 'targets', `${platformId}.confirmed`)}"`;

  if (!args.flags.has('yes')) {
    warn('بدون --yes هیچ فایلی نوشته نشد. برای تأیید:');
    info(`  node scripts\\confirm-target.mjs --platform ${platformId} --yes`);
    return finish(EXIT_CODES.usage, {
      ok: false,
      error: 'NEED_YES',
      platformId,
      evidence: { at: last.at ?? null, postId: last.postId ?? null, runId: last.runId ?? null },
      wouldWrite: file,
      revoke: removal,
    });
  }

  const doc = {
    schemaVersion: 1,
    platformId,
    confirmedAt: new Date().toISOString(),
    confirmedBy: String(process.env.SOCIAL_STUDIO_APPROVER ?? 'owner:cli'),
    via: 'scripts/confirm-target.mjs',
    evidence: {
      at: last.at ?? null,
      postId: last.postId ?? null,
      locale: last.locale ?? null,
      payloadHash: last.payloadHash ?? null,
      runId: last.runId ?? null,
    },
    revoke: removal,
  };
  fs.mkdirSync(targetsDir, { recursive: true });
  fs.writeFileSync(file, `${JSON.stringify(doc, null, 2)}\n`, 'utf8');

  ok(`مقصد تأیید شد: ${file}`);
  info(`برای لغو، فقط همین یک خط:  ${removal}`);
  return finish(EXIT_CODES.ok, { ok: true, platformId, file, revoke: removal, evidence: doc.evidence });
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
