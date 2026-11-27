#!/usr/bin/env node
/**
 * @file prove-killswitch.mjs — اثبات اینکه kill switch واقعاً جلوی انتشار را می‌گیرد.
 *
 * چرا وجود دارد: یک فایل PAUSED که فقط «باید» کار کند، کیل‌سوئیچ نیست.
 * SAFETY.md بند K5 سه سناریو می‌خواهد و یک آداپتور جعلی که هر فراخوانی را
 * می‌شمارد. این اسکریپت همان است، روی یک کپی موقت — تقویم واقعی دست نمی‌خورد.
 *
 * سناریوها:
 *   K5-a  PAUSED از قبل → انتشار مسدود، صفر فراخوانی آداپتور، وضعیت دست‌نخورده
 *   K5-d  برداشتن PAUSED → همان انتشار موفق می‌شود (شاهدِ اینکه مانع فقط PAUSED بود)
 *   K5-b  PAUSED بعد از مقصد اول → مقصد بعدی مسدود، شمارش آداپتور بالا نمی‌رود
 *   K5-c  PAUSED در انتظار backoff → یک تلاش انجام شده، تلاش دوم انجام نمی‌شود
 *
 * اجرا:
 *   node scripts\prove-killswitch.mjs
 *   node scripts\prove-killswitch.mjs --cleanup --verbose
 *
 * کد خروج: 0 همه گذشت | 1 دست‌کم یکی شکست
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
  isMain,
  ok,
  parseArgv,
  pathsFor,
  showHelp,
  withQuietStderr,
} from './_script.mjs';
import { createFixture, makeFixturePost } from './_fixture.mjs';
import { main as publishMain } from '../lib/publish.mjs';
import { createHttpClient } from '../lib/http.mjs';

const HELP = `اثبات کیل‌سوئیچ — Morvariz Social Studio

استفاده:
  node scripts/prove-killswitch.mjs [--cleanup] [--verbose] [--json]

گزینه‌ها:
  --cleanup    پوشهٔ موقت تست را پاک کن (پیش‌فرض: می‌ماند و مسیرش چاپ می‌شود)
  --verbose    خطوط داخلی انتشارکننده هم چاپ شود
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی اثبات می‌شود:
  • PAUSED پیش از انتشار → صفر فراخوانی آداپتور
  • برداشتن PAUSED → همان انتشار انجام می‌شود (شاهد)
  • PAUSED بین دو مقصد → مقصد بعدی صفر فراخوانی
  • PAUSED در انتظار retry → تلاش دوم انجام نمی‌شود

هیچ شبکه‌ای باز نمی‌شود و content/calendar.json واقعی دست نمی‌خورد.

کد خروج: 0 همه گذشت | 1 شکست
`;

/**
 * آداپتور جعلی: هر فراخوانی را می‌شمارد و هیچ شبکه‌ای نمی‌رود.
 * @param {{calls: Array<string>}} counter
 * @param {string} label
 * @returns {Record<string, any>}
 */
function fakeAdapter(counter, label) {
  return {
    allowedEndpoints: [
      { method: 'POST', host: 'api.example.test', pathPrefix: '/v1', purpose: 'create' },
    ],
    async publish({ dryRun }) {
      counter.calls.push(label);
      return {
        ok: true,
        simulated: dryRun,
        remoteId: `fake-${label}-${counter.calls.length}`,
        url: `https://example.test/${label}`,
        warnings: [],
      };
    },
    async verify() {
      return { ok: true, readable: true };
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

  const fixture = createFixture({
    label: 'killswitch',
    post: makeFixturePost({ id: 'fx-kill', state: 'approved' }),
  });
  const paths = pathsFor(fixture.root);
  const pausedFile = path.join(paths.runtime, 'PAUSED');
  /** @type {{calls: string[]}} */
  const counter = { calls: [] };

  /** @param {string} text */
  const pause = (text) => fs.writeFileSync(pausedFile, `${text}\n`, 'utf8');
  const unpause = () => {
    if (fs.existsSync(pausedFile)) fs.rmSync(pausedFile);
  };

  /**
   * @param {string} platformId
   * @param {string} label
   */
  const publish = async (platformId, label) => {
    const { result, lines } = await withQuietStderr(() =>
      publishMain(
        ['--post', 'fx-kill', '--platform', platformId, '--root', fixture.root],
        { adapterOverride: fakeAdapter(counter, label) },
      ),
    );
    if (verbose) {
      for (const line of lines) process.stderr.write(`      │ ${line.trimEnd()}\n`);
    }
    return result;
  };

  /** @type {Array<{name: string, expected: string, actual: string, pass: boolean}>} */
  const rows = [];
  /**
   * @param {string} name
   * @param {unknown} expected
   * @param {unknown} actual
   */
  const check = (name, expected, actual) => {
    const pass = String(expected) === String(actual);
    rows.push({ name, expected: String(expected), actual: String(actual), pass });
  };

  process.stdout.write('اثبات کیل‌سوئیچ\n');
  info(`ریشهٔ موقت تست: ${fixture.root}`);
  info('تقویم واقعی دست نمی‌خورد؛ همه‌چیز روی کپی است.');
  process.stdout.write('\n');

  // ---- K5-a ----
  head('K5-a — PAUSED از قبل موجود');
  pause('تست کیل‌سوئیچ');
  const beforeState = JSON.parse(fs.readFileSync(fixture.calendarFile, 'utf8')).posts[0].state;
  const exitA = await publish('linkedin-personal', 'k5a');
  const afterState = JSON.parse(fs.readFileSync(fixture.calendarFile, 'utf8')).posts[0].state;
  check('K5-a خروج', 3, exitA);
  check('K5-a فراخوانی آداپتور', 0, counter.calls.length);
  check('K5-a وضعیت پست', beforeState, afterState);
  const audit = fs.existsSync(paths.audit) ? fs.readFileSync(paths.audit, 'utf8') : '';
  const blockedLines = audit
    .split(/\r?\n/)
    .filter(Boolean)
    .map((line) => {
      try {
        return JSON.parse(line);
      } catch {
        return null;
      }
    })
    .filter((line) => line && line.event === 'publish.blocked' && line.reason === 'PAUSED');
  check('K5-a خط publish.blocked', '>=1', blockedLines.length >= 1 ? '>=1' : '0');
  unpause();

  // ---- K5-d (شاهد) ----
  head('K5-d — برداشتن PAUSED: همان انتشار باید موفق شود');
  const exitD = await publish('linkedin-personal', 'k5d');
  check('K5-d خروج', 0, exitD);
  check('K5-d فراخوانی آداپتور', 1, counter.calls.length);

  // ---- K5-b ----
  head('K5-b — PAUSED بین دو مقصد');
  const exitB1 = await publish('instagram', 'k5b-first');
  check('K5-b مقصد اول موفق', 0, exitB1);
  const callsAfterFirst = counter.calls.length;
  check('K5-b شمارش بعد از مقصد اول', 2, callsAfterFirst);
  pause('توقف وسط دسته');
  const exitB2 = await publish('telegram-channel', 'k5b-second');
  const exitB3 = await publish('facebook-page', 'k5b-third');
  check('K5-b مقصد دوم مسدود', 3, exitB2);
  check('K5-b مقصد سوم مسدود', 3, exitB3);
  check('K5-b فراخوانی آداپتور اضافه نشد', callsAfterFirst, counter.calls.length);
  unpause();

  // ---- K5-c ----
  head('K5-c — PAUSED در انتظار backoff (لایهٔ http)');
  let fetchCalls = 0;
  let retryError = null;
  try {
    const http = createHttpClient({
      mode: 'live',
      runtimeDir: paths.runtime,
      runId: 'prove-killswitch-retry',
      allowedEndpoints: [
        { method: 'GET', host: 'api.example.test', pathPrefix: '/v1', purpose: 'read' },
      ],
      maxAttempts: 3,
      baseBackoffMs: 1,
      maxBackoffMs: 1,
      jitterRatio: 0,
      sleep: async () => {
        // دقیقاً وسط انتظار، مالک توقف را می‌زند.
        pause('توقف در انتظار retry');
      },
      fetchImpl: async () => {
        fetchCalls += 1;
        return new Response('rate limited', {
          status: 429,
          headers: { 'retry-after': '1' },
        });
      },
    });
    await http.request({
      step: 'k5c',
      method: 'GET',
      url: 'https://api.example.test/v1/ping',
    });
  } catch (error) {
    retryError = error;
  }
  check('K5-c تعداد تلاش شبکه', 1, fetchCalls);
  check('K5-c کد خطا', 'E_PAUSED', retryError?.code ?? 'NONE');
  unpause();

  // ---- جدول نتیجه ----
  head('نتیجه');
  for (const [index, row] of rows.entries()) {
    const mark = row.pass ? '✅' : '❌';
    process.stdout.write(
      `${mark} ${String(index + 1).padStart(2, ' ')} ${row.name}\n     انتظار: ${row.expected}   |   واقعی: ${row.actual}\n`,
    );
  }

  const failed = rows.filter((row) => !row.pass);
  const summary =
    failed.length === 0
      ? `کیل‌سوئیچ اثبات شد: ${rows.length} بررسی گذشت، ${counter.calls.length} فراخوانی آداپتور، 0 درخواست شبکه.`
      : `${failed.length} از ${rows.length} بررسی شکست خورد.`;
  process.stdout.write('\n');
  if (failed.length === 0) ok(summary);
  else bad(summary);
  info(`شمارش آداپتور: ${counter.calls.join(', ') || '—'}`);
  info('برای پاک‌کردن پوشهٔ موقت: --cleanup');

  if (args.flags.has('cleanup')) {
    const removed = fixture.cleanup(true);
    info(removed ? 'پوشهٔ موقت پاک شد.' : 'پوشهٔ موقت پاک نشد (خارج از محدودهٔ مجاز).');
  }

  return finish(failed.length === 0 ? EXIT_CODES.ok : EXIT_CODES.usage, {
    ok: failed.length === 0,
    rows,
    adapterCalls: counter.calls,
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
      process.exitCode = EXIT_CODES.usage;
    });
}

export { main as proveKillswitch };
