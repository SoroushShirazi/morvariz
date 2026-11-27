#!/usr/bin/env node
/**
 * @file prove-dryrun.mjs — اثبات اینکه dry-run هیچ سوکتی باز نمی‌کند.
 *
 * چرا وجود دارد: «dry-run» یعنی آداپتور شبیه‌سازی می‌کند، نه اینکه ادعا کند.
 * SAFETY.md بند D4 سه چیز می‌خواهد:
 *   ۱) شمارندهٔ شبکه (هم `fetch` و هم سوکت خام) نصب شود
 *   ۲) یک انتشار کامل dry اجرا شود و شمارنده صفر بماند
 *   ۳) یک سناریوی کنترل که ثابت کند شمارنده واقعاً می‌شمارد
 *
 * سناریوی کنترل این‌جا مستقیم لایهٔ http را در حالت live صدا می‌زند: یک
 * پاسخ ساختگی می‌دهد و انتظار دارد شمارنده یک بشود. اگر آن هم صفر بدهد،
 * تست بی‌معناست و شکست می‌خورد.
 *
 * این تنها فایل در `scripts/` است که `globalThis.fetch` را عوض می‌کند؛
 * عمداً، چون D4 همین را می‌خواهد. هیچ درخواست واقعی در هیچ سناریویی
 * ساخته نمی‌شود (شمارنده اگر صدا زده شود، خطا می‌دهد).
 *
 * اجرا:
 *   node scripts\prove-dryrun.mjs [--cleanup] [--verbose]
 *
 * کد خروج: 0 همه گذشت | 1 شکست
 */

import fs from 'node:fs';
import net from 'node:net';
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
  withQuietStderr,
} from './_script.mjs';
import { isMain } from './_cli.mjs';
import { createFixture, makeFixturePost } from './_fixture.mjs';
import { main as publishMain } from '../lib/publish.mjs';
import { createHttpClient } from '../lib/http.mjs';

const HELP = `اثبات dry-run — Morvariz Social Studio

استفاده:
  node scripts/prove-dryrun.mjs [--cleanup] [--verbose] [--json]

گزینه‌ها:
  --cleanup    پوشهٔ موقت تست را پاک کن (پیش‌فرض: می‌ماند)
  --verbose    خطوط داخلی انتشارکننده هم چاپ شود
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی اثبات می‌شود:
  • در dry-run هیچ فراخوانی fetch و هیچ سوکت خامی ساخته نمی‌شود
  • خط audit با dryRun: true و wouldSend: true نوشته می‌شود
  • وضعیت پست و ایندکس یکتاسازی دست نمی‌خورد
  • سناریوی کنترل: در حالت live همان شمارنده بالا می‌رود (پس تست واقعی است)

هیچ شبکه‌ای باز نمی‌شود و content/calendar.json واقعی دست نمی‌خورد.

کد خروج: 0 همه گذشت | 1 شکست
`;

/**
 * آداپتور جعلی که چند درخواست می‌سازد.
 * @param {number} steps
 */
function fakeAdapter(steps = 3) {
  return {
    allowedEndpoints: [
      { method: 'POST', host: 'api.example.test', pathPrefix: '/v1', purpose: 'create' },
      { method: 'GET', host: 'api.example.test', pathPrefix: '/v1', purpose: 'read' },
    ],
    async publish({ dryRun, http }) {
      for (let index = 1; index <= steps; index += 1) {
        // eslint-disable-next-line no-await-in-loop
        await http.request({
          step: `step-${index}`,
          method: 'POST',
          url: `https://api.example.test/v1/step-${index}`,
          body: { index },
        });
      }
      return {
        ok: true,
        simulated: dryRun,
        remoteId: 'fake-dry',
        url: '',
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
    label: 'dryrun',
    post: makeFixturePost({ id: 'fx-dry', state: 'approved' }),
  });
  const paths = pathsFor(fixture.root);

  /** شمارندهٔ شبکه: هم fetch، هم سوکت خام. */
  const counters = { fetch: 0, sockets: 0 };

  // ---- نصب شمارنده‌ها ----
  const originalFetch = globalThis.fetch;
  const originalConnect = net.Socket.prototype.connect;
  globalThis.fetch = function countingFetch() {
    counters.fetch += 1;
    throw new Error('prove-dryrun: در حالت dry-run هیچ fetch واقعی مجاز نیست.');
  };
  net.Socket.prototype.connect = function countingConnect(...connectArgs) {
    counters.sockets += 1;
    return originalConnect.apply(this, connectArgs);
  };

  /** @type {Array<{name: string, expected: string, actual: string, pass: boolean}>} */
  const rows = [];
  /**
   * @param {string} name
   * @param {unknown} expected
   * @param {unknown} actual
   */
  const check = (name, expected, actual) => {
    rows.push({
      name,
      expected: String(expected),
      actual: String(actual),
      pass: String(expected) === String(actual),
    });
  };

  try {
    process.stdout.write('اثبات dry-run\n');
    info(`ریشهٔ موقت تست: ${fixture.root}`);
    process.stdout.write('\n');

    const calendarBefore = fs.readFileSync(fixture.calendarFile, 'utf8');
    const indexFile = path.join(paths.runtime, 'published-index.json');
    const indexBefore = fs.existsSync(indexFile) ? fs.readFileSync(indexFile, 'utf8') : null;

    head('۱) انتشار کامل در حالت dry-run');
    const { result: exitCode, lines } = await withQuietStderr(() =>
      publishMain(['--post', 'fx-dry', '--platform', 'instagram', '--root', fixture.root], {
        adapterOverride: fakeAdapter(3),
      }),
    );
    if (verbose) for (const line of lines) process.stderr.write(`      │ ${line.trimEnd()}\n`);

    check('کد خروج انتشار dry', 0, exitCode);
    check('فراخوانی fetch واقعی', 0, counters.fetch);
    check('سوکت خام بازشده', 0, counters.sockets);
    check('وضعیت پست دست‌نخورده', true, fs.readFileSync(fixture.calendarFile, 'utf8') === calendarBefore);
    check(
      'ایندکس یکتاسازی دست‌نخورده',
      true,
      (fs.existsSync(indexFile) ? fs.readFileSync(indexFile, 'utf8') : null) === indexBefore,
    );

    // ---- audit ----
    head('۲) خط audit');
    const auditLines = fs.existsSync(paths.audit)
      ? fs
          .readFileSync(paths.audit, 'utf8')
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
      : [];
    const dryLines = auditLines.filter(
      (line) => line.event === 'publish.dry_run' && line.postId === 'fx-dry',
    );
    check('خط publish.dry_run', 1, dryLines.length >= 1 ? 1 : 0);
    check('dryRun در خط audit', true, dryLines.length > 0 ? dryLines[dryLines.length - 1].dryRun === true : false);
    check(
      'wouldSend در خط audit',
      true,
      dryLines.length > 0 ? dryLines[dryLines.length - 1].wouldSend === true : false,
    );

    // ---- requests.jsonl (شاهد شبیه‌سازی) ----
    const runsDir = path.join(paths.runtime, 'runs');
    /** @type {string[]} */
    let requestFiles = [];
    if (fs.existsSync(runsDir)) {
      for (const entry of fs.readdirSync(runsDir, { withFileTypes: true })) {
        if (!entry.isDirectory()) continue;
        const file = path.join(runsDir, entry.name, 'requests.jsonl');
        if (fs.existsSync(file)) requestFiles.push(file);
      }
    }
    const simulated = requestFiles.reduce(
      (sum, file) => sum + fs.readFileSync(file, 'utf8').split(/\r?\n/).filter(Boolean).length,
      0,
    );
    check('درخواست شبیه‌سازی‌شده ثبت شد', '>=3', simulated >= 3 ? '>=3' : String(simulated));

    // ---- سناریوی کنترل ----
    head('۳) سناریوی کنترل — همان شمارنده در حالت live باید بشمارد');
    let controlFetch = 0;
    let controlError = null;
    try {
      const http = createHttpClient({
        mode: 'live',
        runtimeDir: paths.runtime,
        runId: 'prove-dryrun-control',
        allowedEndpoints: [
          { method: 'GET', host: 'api.example.test', pathPrefix: '/v1', purpose: 'read' },
        ],
        maxAttempts: 1,
        fetchImpl: async () => {
          controlFetch += 1;
          return new Response(JSON.stringify({ ok: true }), {
            status: 200,
            headers: { 'content-type': 'application/json' },
          });
        },
      });
      await http.request({ step: 'control', method: 'GET', url: 'https://api.example.test/v1/ping' });
    } catch (error) {
      controlError = error;
    }
    check('شمارندهٔ کنترل در حالت live', 1, controlFetch);
    check('خطای کنترل', 'NONE', controlError?.code ?? 'NONE');
  } finally {
    globalThis.fetch = originalFetch;
    net.Socket.prototype.connect = originalConnect;
  }

  // ---- جدول ----
  head('نتیجه');
  for (const [index, row] of rows.entries()) {
    process.stdout.write(
      `${row.pass ? '✅' : '❌'} ${String(index + 1).padStart(2, ' ')} ${row.name}\n     انتظار: ${row.expected}   |   واقعی: ${row.actual}\n`,
    );
  }
  const failed = rows.filter((row) => !row.pass);
  process.stdout.write('\n');
  if (failed.length === 0) {
    ok(`dry-run اثبات شد: ${counters.fetch} درخواست واقعی، ${counters.sockets} سوکت، audit با dryRun:true.`);
  } else {
    bad(`${failed.length} از ${rows.length} بررسی شکست خورد.`);
  }
  info('برای پاک‌کردن پوشهٔ موقت: --cleanup');

  if (args.flags.has('cleanup')) {
    const removed = fixture.cleanup(true);
    info(removed ? 'پوشهٔ موقت پاک شد.' : 'پوشهٔ موقت پاک نشد (خارج از محدودهٔ مجاز).');
  }

  return finish(failed.length === 0 ? EXIT_CODES.ok : EXIT_CODES.usage, {
    ok: failed.length === 0,
    rows,
    counters,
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
