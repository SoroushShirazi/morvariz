#!/usr/bin/env node
/**
 * @file smoke.mjs — زنجیرهٔ کامل یک پست در حالت dry، روی یک کپی موقت.
 *
 * چرا: هر قطعه جدا تست می‌شود، ولی خرابی واقعی همیشه در «بین» قطعه‌هاست.
 * این اسکریپت همان مسیر واقعی را می‌رود:
 *
 *   plan → generate → validate → approve → publish (dry) → verify (dry)
 *
 * صداقت دربارهٔ چیزی که ساخته نشده:
 *   • `plan` و `generate` در این مخزن پیاده‌سازی ندارند (گردش‌کار n8n جای
 *     آن‌هاست). این‌جا با دادهٔ ثابت شبیه‌سازی می‌شوند و برچسب «stub» دارند.
 *   • `verify` هم پیاده‌سازی ندارد؛ فقط قرارداد آداپتور صدا زده می‌شود.
 * بقیهٔ مراحل با همان کد واقعی اجرا می‌شوند: اعتبارسنجی از `lib/guardrails`
 * و `lib/limits`، تأیید از `_approve-core`، انتشار از `lib/publish.mjs`.
 *
 * `content/calendar.json` واقعی هرگز لمس نمی‌شود.
 *
 * اجرا:
 *   node scripts\smoke.mjs [--cleanup] [--verbose]
 *
 * کد خروج: 0 همهٔ مراحل گذشت | 1 یکی شکست | 2 پیکربندی
 */

import fs from 'node:fs';
import path from 'node:path';

import {
  EXIT_CODES,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  ok,
  parseArgv,
  pathsFor,
  showHelp,
  warn,
  withQuietStderr,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { createFixture, FIXTURE_TEXTS, makeFixturePost } from './_fixture.mjs';
import { validatePost } from './_validate-core.mjs';
import { approvePost } from './_approve-core.mjs';
import { main as publishMain } from '../lib/publish.mjs';
import { readCalendar, updateCalendar, findPost } from '../lib/calendar.mjs';
import { applyTransition } from '../lib/state.mjs';

const HELP = `دود (smoke) — Morvariz Social Studio

استفاده:
  node scripts/smoke.mjs [--cleanup] [--verbose] [--json]

گزینه‌ها:
  --cleanup    پوشهٔ موقت تست را پاک کن (پیش‌فرض: می‌ماند)
  --verbose    خروجی داخلی انتشارکننده هم چاپ شود
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

مسیر آزمایش:
  plan (stub) → generate (stub) → validate (واقعی) → approve (واقعی)
  → publish dry (واقعی) → verify dry (قرارداد آداپتور)

هیچ شبکه‌ای باز نمی‌شود، هیچ رازی خوانده نمی‌شود، و content/ واقعی
دست نمی‌خورد.

کد خروج: 0 همه گذشت | 1 شکست | 2 پیکربندی
`;

/**
 * آداپتور جعلی برای مرحلهٔ انتشار و verify.
 * @returns {Record<string, any>}
 */
function fakeAdapter() {
  let calls = 0;
  return {
    allowedEndpoints: [
      { method: 'POST', host: 'api.example.test', pathPrefix: '/v1', purpose: 'create' },
    ],
    async publish({ dryRun, http }) {
      calls += 1;
      await http.request({
        step: 'smoke.create',
        method: 'POST',
        url: 'https://api.example.test/v1/smoke',
        body: { smoke: true },
      });
      return { ok: true, simulated: dryRun, remoteId: `smoke-${calls}`, url: '', warnings: [] };
    },
    async verify() {
      return { ok: true, readable: true, url: 'https://example.test/smoke' };
    },
    get calls() {
      return calls;
    },
  };
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { flags: ['cleanup', 'verbose'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }
  const verbose = args.flags.has('verbose');

  const fixture = createFixture({ label: 'smoke', posts: [] });
  const paths = pathsFor(fixture.root);
  const postId = 'smoke-post-1';

  /** @type {Array<{step: string, ok: boolean, ms: number, note: string}>} */
  const results = [];
  let failed = false;

  /**
   * @param {string} name
   * @param {string} note
   * @param {() => Promise<string>} run
   */
  const step = async (name, note, run) => {
    const started = process.hrtime.bigint();
    try {
      const detail = await run();
      const ms = Number(process.hrtime.bigint() - started) / 1e6;
      results.push({ step: name, ok: true, ms, note: detail || note });
      ok(`${name} — ${Math.round(ms)}ms — ${detail || note}`);
    } catch (error) {
      const ms = Number(process.hrtime.bigint() - started) / 1e6;
      results.push({ step: name, ok: false, ms, note: error?.message ?? String(error) });
      bad(`${name} — ${Math.round(ms)}ms — ${error?.message ?? error}`);
      failed = true;
      throw error;
    }
  };

  process.stdout.write('دود (smoke) — زنجیرهٔ کامل در حالت dry\n');
  info(`ریشهٔ موقت: ${fixture.root}`);
  info('content/ واقعی دست نمی‌خورد.');
  process.stdout.write('\n');

  try {
    // ---- ۱) plan (stub) ----
    head('۱) plan (stub)');
    await step('plan', 'اسلات خالی → پست drafted بدون متن', async () => {
      await updateCalendar(
        paths.calendar,
        (data) => {
          data.posts.push({
            id: postId,
            state: 'drafted',
            kind: 'single',
            targets: ['instagram'],
            locales: ['fa', 'en', 'ar', 'de'],
            localeByPlatform: { instagram: ['fa'] },
            scheduledAt: new Date(Date.now() + 3600000).toISOString(),
            briefFa: 'بریف ساختگی تست: راهنمای انتخاب رنگ روکش.',
            texts: {},
            assets: [],
            createdAt: new Date().toISOString(),
            history: [],
          });
        },
        { lockDir: path.join(paths.runtime, 'locks') },
      );
      const calendar = await readCalendar(paths.calendar);
      const post = findPost(calendar, postId).post;
      if (!post) throw new Error('پست ساخته نشد.');
      if (post.state !== 'drafted') throw new Error(`وضعیت باید drafted باشد، هست ${post.state}`);
      return 'پست drafted ساخته شد';
    });

    // ---- ۲) generate (stub) ----
    head('۲) generate (stub — بدون شبکه)');
    await step('generate', 'چهار زبان + payload', async () => {
      const template = makeFixturePost({
        id: postId,
        state: 'drafted',
        targets: ['instagram'],
        contentType: undefined,
      });
      await updateCalendar(
        paths.calendar,
        (data) => {
          const target = findPost(data, postId);
          if (!target.post) throw new Error('پست برای تولید متن پیدا نشد.');
          target.post.texts = template.texts;
          target.post.payload = template.payload;
          target.post.locales = Object.keys(FIXTURE_TEXTS);
          data.posts[target.index] = target.post;
        },
        { lockDir: path.join(paths.runtime, 'locks') },
      );
      const calendar = await readCalendar(paths.calendar);
      const post = findPost(calendar, postId).post;
      const locales = Object.keys(post.texts ?? {});
      if (locales.length !== 4) throw new Error(`باید ۴ زبان داشته باشد، ${locales.length} دارد.`);
      if (!post.payload?.targets?.length) throw new Error('payload ساخته نشد.');
      return `۴ زبان + ${post.payload.targets.length} مقصد`;
    });

    // ---- ۳) validate (واقعی) ----
    head('۳) validate (واقعی — lib/guardrails + lib/limits)');
    await step('validate', 'بدون نقض', async () => {
      const { loadGuardrails } = await import('../lib/guardrails.mjs');
      const { loadPlatforms } = await import('./_script.mjs');
      const platforms = loadPlatforms(fixture.root);
      const guardrails = await loadGuardrails(path.join(paths.config, 'guardrails.json'));
      const calendar = await readCalendar(paths.calendar);
      const post = findPost(calendar, postId).post;
      const result = await validatePost(post, {
        platforms: platforms.list,
        guardrails,
        resources: {},
      });
      if (!result.ok) {
        const first = result.violations.slice(0, 3).map((item) => item.code).join(', ');
        throw new Error(`${result.violations.length} نقض: ${first}`);
      }
      // همان کاری که گردش‌کار validator می‌کند:
      await updateCalendar(
        paths.calendar,
        (data) => {
          const target = findPost(data, postId);
          const transition = applyTransition(target.post, 'validated', {
            actor: 'smoke',
            reason: 'اعتبارسنجی دود',
          });
          data.posts[target.index] = transition.post;
        },
        { lockDir: path.join(paths.runtime, 'locks') },
      );
      return 'بدون نقض → validated';
    });

    // ---- ۴) approve (واقعی) ----
    head('۴) approve (واقعی — هش canonical)');
    await step('approve', 'تأیید با هش payload', async () => {
      const result = await approvePost({
        root: fixture.root,
        postId,
        approver: 'owner:smoke',
        note: 'تست دود',
        channel: 'review-local',
      });
      if (!result.ok) throw new Error(`${result.code}: ${result.message}`);
      const fingerprint = String(result.payloadHash ?? '').slice(0, 20);
      return `approved — ${fingerprint}…`;
    });

    // ---- ۵) publish (dry، واقعی) ----
    head('۵) publish (حالت dry — lib/publish.mjs)');
    await step('publish', 'انتشار شبیه‌سازی‌شده', async () => {
      const adapter = fakeAdapter();
      const { result: exitCode, lines } = await withQuietStderr(() =>
        publishMain(['--post', postId, '--platform', 'instagram', '--root', fixture.root], {
          adapterOverride: adapter,
        }),
      );
      if (verbose) for (const line of lines) process.stderr.write(`      │ ${line.trimEnd()}\n`);
      if (exitCode !== 0) throw new Error(`publish با کد ${exitCode} تمام شد.`);
      if (adapter.calls !== 1) throw new Error(`آداپتور ${adapter.calls} بار صدا زده شد.`);
      return 'dry-run موفق، ۱ فراخوانی آداپتور';
    });

    // ---- ۶) verify (dry، قرارداد) ----
    head('۶) verify (dry — قرارداد آداپتور)');
    await step('verify', 'خوانا بودن ساختگی', async () => {
      const adapter = fakeAdapter();
      const result = await adapter.verify({ ref: { remoteId: 'smoke-1' }, dryRun: true });
      if (!result?.ok || result.readable !== true) throw new Error('verify نتیجهٔ خوانا نداد.');
      return 'readable=true (شبیه‌سازی)';
    });

    head('۷) بررسی پایانی');
    await step('state', 'وضعیت بعد از انتشار dry باید approved بماند', async () => {
      const calendar = await readCalendar(paths.calendar);
      const post = findPost(calendar, postId).post;
      if (post.state !== 'approved') throw new Error(`وضعیت باید approved بماند، هست ${post.state}`);
      return `state=${post.state} (dry-run وضعیت را عوض نکرد)`;
    });
    await step('audit', 'خط‌های ممیزی', async () => {
      const raw = fs.existsSync(paths.audit) ? fs.readFileSync(paths.audit, 'utf8') : '';
      const events = raw
        .split(/\r?\n/)
        .filter(Boolean)
        .map((line) => {
          try {
            return JSON.parse(line);
          } catch {
            return null;
          }
        })
        .filter(Boolean)
        .map((line) => String(line.event ?? line.action ?? ''));
      const need = ['approval.granted', 'publish.dry_run'];
      const missing = need.filter((name) => !events.includes(name));
      if (missing.length > 0) throw new Error(`این رویدادها ثبت نشدند: ${missing.join(', ')}`);
      return events.join(', ');
    });
  } catch {
    // خطا قبلاً چاپ شده؛ جدول پایین وضعیت را نشان می‌دهد.
  }

  // ---- جدول ----
  head('نتیجه');
  for (const [index, row] of results.entries()) {
    process.stdout.write(
      `${row.ok ? '✅' : '❌'} ${String(index + 1).padStart(2, ' ')} ${row.step.padEnd(10, ' ')} ${String(Math.round(row.ms)).padStart(4, ' ')}ms  ${row.note}\n`,
    );
  }
  const total = results.reduce((sum, row) => sum + row.ms, 0);
  process.stdout.write('\n');
  if (!failed) {
    ok(`دود کامل شد: ${results.length} مرحله، ${Math.round(total)}ms، بدون شبکه، بدون تغییر در content/ واقعی.`);
    warn('یادآوری: مراحل plan و generate در این مخزن پیاده‌سازی ندارند و این‌جا شبیه‌سازی شدند.');
  } else {
    bad('دود شکست خورد. اولین خطای بالا را بخوان.');
  }
  info(`پوشهٔ موقت: ${fixture.root}`);
  if (args.flags.has('cleanup')) {
    const removed = fixture.cleanup(true);
    info(removed ? 'پوشهٔ موقت پاک شد.' : 'پوشهٔ موقت پاک نشد (خارج از محدودهٔ مجاز).');
  }

  return finish(failed ? EXIT_CODES.usage : EXIT_CODES.ok, {
    ok: !failed,
    steps: results,
    totalMs: Math.round(total),
    fixture: fixture.root,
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
