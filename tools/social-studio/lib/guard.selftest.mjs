#!/usr/bin/env node
/**
 * @file guard.selftest.mjs — اثبات عملی دروازهٔ ایمنی.
 *
 * این تست یک آداپتور جعلی دارد که تعداد فراخوانی‌ها و تعداد درخواست‌های
 * شبکه را می‌شمارد. هر سناریو در یک ریشهٔ موقت اجرا می‌شود تا فایل‌های
 * واقعی runtime و تقویم دست نخورند.
 *
 * اجرا:
 *   node lib/guard.selftest.mjs
 * کد خروج: 0 اگر همهٔ سناریوها بگذرند، 1 اگر یکی شکست بخورد.
 */

import { cp, mkdir, readFile, rm, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { fileURLToPath, pathToFileURL } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const STUDIO = path.resolve(HERE, '..');
const TEMP_ROOT = path.join(os.tmpdir(), `social-studio-guard-${process.pid}`);

const { decide, isPaused } = await import(pathToFileURL(path.join(HERE, 'guard.mjs')).href);
const { main, EXIT } = await import(pathToFileURL(path.join(HERE, 'publish.mjs')).href);
const { payloadHashOf } = await import(pathToFileURL(path.join(HERE, 'idempotency.mjs')).href);

const PLATFORM_ID = 'fake-platform';
const TOKEN_ENV = 'FAKE_PLATFORM_TOKEN';

let adapterCalls = 0;
let fetchCalls = 0;

/** fetch جعلی: هیچ شبکه‌ای نمی‌رود، فقط می‌شمارد. */
globalThis.fetch = async (url) => {
  fetchCalls += 1;
  if (String(url).includes('example.invalid')) {
    return new Response(JSON.stringify({ ok: true, id: `fake-${fetchCalls}` }), {
      status: 200,
      headers: { 'content-type': 'application/json' },
    });
  }
  return new Response('{}', { status: 200 });
};

/** آداپتور جعلی: فقط از لایهٔ http استفاده می‌کند و شمارش می‌کند. */
const fakeAdapter = {
  allowedEndpoints: [{ method: 'GET', host: 'example.invalid', pathPrefix: '/fake/', purpose: 'create' }],
  async publish({ http }) {
    adapterCalls += 1;
    const result = await http.request({
      url: 'https://example.invalid/fake/publish',
      method: 'GET',
      step: 'fakePublish',
    });
    if (!result.ok) {
      return { ok: false, error: { code: 'FAKE_FAILED', messageFa: 'آداپتور جعلی پاسخ بد گرفت.', retryable: true } };
    }
    return {
      ok: true,
      remoteId: `fake-${fetchCalls}`,
      url: 'https://example.invalid/fake/1',
      warnings: [],
    };
  },
};

/**
 * نوشتن فایل، با ساخت پوشهٔ والد.
 * @param {string} file
 * @param {string} body
 */
async function write(file, body) {
  await mkdir(path.dirname(file), { recursive: true });
  await writeFile(file, body, 'utf8');
}

/**
 * ساخت ریشهٔ موقت با config و تقویم نشانه.
 */
async function prepareRoot() {
  await rm(TEMP_ROOT, { recursive: true, force: true });
  await mkdir(path.join(TEMP_ROOT, 'content'), { recursive: true });
  await mkdir(path.join(TEMP_ROOT, 'config'), { recursive: true });
  await mkdir(path.join(TEMP_ROOT, 'runtime'), { recursive: true });
  await mkdir(path.join(TEMP_ROOT, 'lib', 'adapters'), { recursive: true });

  for (const name of ['platforms.json', 'guardrails.json', 'calendar-policy.json', 'brand.json', 'facts.json', 'catalog.json']) {
    await cp(path.join(STUDIO, 'config', name), path.join(TEMP_ROOT, 'config', name));
  }

  const platformsDoc = JSON.parse(await readFile(path.join(TEMP_ROOT, 'config', 'platforms.json'), 'utf8'));
  platformsDoc.platforms.push({
    id: PLATFORM_ID,
    kind: 'x',
    tier: 1,
    enabled: true,
    labelFa: 'پلتفرم آزمایشی',
    labelEn: 'Fake platform',
    targets: ['account'],
    supports: { text: true, image: false, carousel: false, video: false, link: true },
    limits: {
      chars: 3000,
      charsCounting: 'utf16',
      mediaCount: 1,
      videoSeconds: 10,
      aspectRatios: ['1:1'],
      hashtagMax: 10,
    },
    caps: { perDay: 9, perWeek: 99 },
    requiresApproval: true,
    adapter: 'lib/adapters/x.mjs',
    secretsEnv: [TOKEN_ENV],
    notesFa: 'فقط برای selftest؛ در config واقعی نیست.',
  });
  await writeFile(path.join(TEMP_ROOT, 'config', 'platforms.json'), `${JSON.stringify(platformsDoc, null, 2)}\n`, 'utf8');

  await writeFile(
    path.join(TEMP_ROOT, 'config', 'accounts.json'),
    `${JSON.stringify(
      {
        accounts: {
          [PLATFORM_ID]: {
            enabled: true,
            accountId: 'acct-fake-1',
            secrets: { accessTokenEnv: TOKEN_ENV },
          },
        },
      },
      null,
      2,
    )}\n`,
    'utf8',
  );

  const draft = JSON.parse(await readFile(path.join(STUDIO, 'content', 'drafts', '2026-12-01-case-story.json'), 'utf8'));
  const post = {
    id: 'fake-post-1',
    state: 'approved',
    contentType: 'case-story',
    targets: [PLATFORM_ID],
    locales: ['fa', 'en', 'ar', 'de'],
    localeByPlatform: { [PLATFORM_ID]: ['en'] },
    scheduledAt: '2026-11-25T10:00:00Z',
    texts: draft.texts,
    disclaimers: draft.disclaimers,
    design: { letterSpacingEm: 0 },
    assets: [],
    history: [],
    approval: {
      approvedBy: 'owner:selftest',
      approvedAt: '2026-11-25T09:00:00Z',
      payloads: {},
      targets: [PLATFORM_ID],
    },
  };
  post.approval.payloads[PLATFORM_ID] = payloadHashOf(post, PLATFORM_ID, 'en');

  await writeFile(
    path.join(TEMP_ROOT, 'content', 'calendar.json'),
    `${JSON.stringify({ version: 1, updatedAt: '2026-11-25T09:00:00Z', posts: [post] }, null, 2)}\n`,
    'utf8',
  );
  return post;
}

/**
 * وضعیت runtime را برای یک سناریو می‌چیند.
 * @param {{paused?: boolean, dryRun?: boolean, liveKey?: Record<string, any> | null, confirmed?: boolean}} state
 */
async function arrange(state) {
  const runtime = path.join(TEMP_ROOT, 'runtime');
  await rm(runtime, { recursive: true, force: true });
  await mkdir(path.join(runtime, 'targets'), { recursive: true });

  if (state.paused) await write(path.join(runtime, 'PAUSED'), 'selftest pause\n');
  if (state.dryRun) await write(path.join(runtime, 'DRY_RUN'), 'selftest dry\n');
  if (state.liveKey) {
    await write(path.join(runtime, 'LIVE_ENABLED'), `${JSON.stringify(state.liveKey, null, 2)}\n`);
  }
  if (state.confirmed) {
    await write(path.join(runtime, 'targets', `${PLATFORM_ID}.confirmed`), 'confirmed by selftest\n');
  }
}

/**
 * کلید LIVE معتبر با عمر دلخواه.
 * @param {number} days
 * @param {string} [platformId]
 */
function liveKey(days = 6, platformId = PLATFORM_ID) {
  const now = Date.now();
  return {
    grantedAt: new Date(now - 60 * 60 * 1000).toISOString(),
    expiresAt: new Date(now + days * 24 * 60 * 60 * 1000).toISOString(),
    targets: [platformId],
    identityHashes: { [platformId]: 'sha256:selftest-identity' },
    grantedBy: 'owner:selftest',
  };
}

process.env[TOKEN_ENV] = 'selftest-token';

const rows = [];

/**
 * اجرای یک سناریو و ثبت نتیجه.
 * @param {string} name
 * @param {Record<string, any>} arrangement
 * @param {{argv?: string[], expectExit: number, expectFetchZero: boolean, expectAdapterMinimum?: number, expectAdapterZero?: boolean}} expectation
 */
async function scenario(name, arrangement, expectation) {
  await prepareRoot();
  await arrange(arrangement);

  adapterCalls = 0;
  fetchCalls = 0;

  const argv = ['--root', TEMP_ROOT, '--post', 'fake-post-1', '--platform', PLATFORM_ID, ...(expectation.argv ?? [])];
  const silent = console.error;
  console.error = () => {};
  let exitCode;
  try {
    exitCode = await main(argv, { adapterOverride: fakeAdapter });
  } finally {
    console.error = silent;
  }

  const fetchZeroOk = expectation.expectFetchZero ? fetchCalls === 0 : fetchCalls > 0;
  const adapterOk = expectation.expectAdapterZero
    ? adapterCalls === 0
    : adapterCalls >= (expectation.expectAdapterMinimum ?? 1);
  const pass = exitCode === expectation.expectExit && fetchZeroOk && adapterOk;

  rows.push({
    name,
    expected: `exit ${expectation.expectExit}، fetch ${expectation.expectFetchZero ? '۰' : '>۰'}، adapter ${expectation.expectAdapterZero ? '۰' : '≥۱'}`,
    actual: `exit ${exitCode}، fetch ${fetchCalls}، adapter ${adapterCalls}`,
    pass,
  });
}

try {
  await prepareRoot();

  await scenario(
    'PAUSED مانع همه‌چیز است',
    { paused: true, liveKey: liveKey(), confirmed: true },
    { expectExit: EXIT.paused, expectFetchZero: true, expectAdapterZero: true },
  );

  await scenario(
    'DRY_RUN مانع انتشار واقعی است',
    { dryRun: true, liveKey: liveKey(), confirmed: true },
    { expectExit: EXIT.ok, expectFetchZero: true, expectAdapterMinimum: 1 },
  );

  await scenario(
    'نبود LIVE_ENABLED → آزمایشی',
    { liveKey: null, confirmed: true },
    { expectExit: EXIT.ok, expectFetchZero: true, expectAdapterMinimum: 1 },
  );

  await scenario(
    'LIVE_ENABLED منقضی → آزمایشی',
    { liveKey: liveKey(-1), confirmed: true },
    { expectExit: EXIT.ok, expectFetchZero: true, expectAdapterMinimum: 1 },
  );

  await scenario(
    'LIVE_ENABLED بیش از ۷ روز → آزمایشی',
    { liveKey: liveKey(8), confirmed: true },
    { expectExit: EXIT.ok, expectFetchZero: true, expectAdapterMinimum: 1 },
  );

  await scenario(
    'مقصد تأییدنشده → توقف با exit 7',
    { liveKey: liveKey(), confirmed: false },
    { expectExit: EXIT.stuck, expectFetchZero: true, expectAdapterZero: true },
  );

  await scenario(
    '‏--dry-run نمی‌تواند حالت را بالا ببرد',
    { liveKey: liveKey(), confirmed: true },
    { argv: ['--dry-run'], expectExit: EXIT.ok, expectFetchZero: true, expectAdapterMinimum: 1 },
  );

  await scenario(
    'مسیر کامل واقعی به آداپتور می‌رسد',
    { liveKey: liveKey(), confirmed: true },
    { expectExit: EXIT.ok, expectFetchZero: false, expectAdapterMinimum: 1 },
  );

  // بررسی مستقیم fail-closed: PAUSED ناخوانا باید «متوقف» حساب شود.
  const unreadable = await isPaused(path.join(TEMP_ROOT, 'runtime'), {
    statImpl: async () => {
      const error = new Error('access denied');
      error.code = 'EPERM';
      throw error;
    },
  });
  rows.push({
    name: 'PAUSED ناخوانا (EPERM) → متوقف',
    expected: 'paused=true',
    actual: `paused=${unreadable.paused}`,
    pass: unreadable.paused === true,
  });

  // بررسی مستقیم تصمیم برای حالت معتبر (بدون اجرای انتشار).
  await arrange({ liveKey: liveKey(), confirmed: true });
  const liveDecision = await decide({
    argv: [],
    env: {},
    runtimeDir: path.join(TEMP_ROOT, 'runtime'),
    platformId: PLATFORM_ID,
  });
  rows.push({
    name: 'تصمیم با کلید معتبر و مقصد تأییدشده',
    expected: 'mode=live، exit 0',
    actual: `mode=${liveDecision.mode}، exit ${liveDecision.exitCode}`,
    pass: liveDecision.mode === 'live' && liveDecision.exitCode === 0,
  });
} catch (error) {
  rows.push({ name: 'اجرای selftest', expected: 'بدون استثنا', actual: String(error?.message ?? error), pass: false });
}

// چاپ جدول فارسی
const line = '─'.repeat(72);
console.log('');
console.log('دروازهٔ ایمنی — نتیجهٔ خودآزمایی');
console.log(line);
console.log('#   سناریو'.padEnd(38) + 'انتظار'.padEnd(34) + 'واقعی');
console.log(line);
rows.forEach((row, index) => {
  const mark = row.pass ? '✅' : '❌';
  console.log(`${mark} ${String(index + 1).padStart(2)} ${row.name}`);
  console.log(`      انتظار: ${row.expected}`);
  console.log(`      واقعی : ${row.actual}`);
});
console.log(line);

const failed = rows.filter((row) => !row.pass);
console.log(
  failed.length === 0
    ? `✅ همهٔ ${rows.length} سناریو گذشت. دروازهٔ ایمنی اثبات شد.`
    : `❌ ${failed.length} از ${rows.length} سناریو شکست خورد.`,
);
console.log(`پوشهٔ موقت: ${TEMP_ROOT}`);
console.log('');

if (failed.length === 0) {
  await rm(TEMP_ROOT, { recursive: true, force: true }).catch(() => {});
} else if (!existsSync(TEMP_ROOT)) {
  console.log('پوشهٔ موقت برای بررسی نگه داشته شد.');
}

process.exit(failed.length === 0 ? 0 : 1);
