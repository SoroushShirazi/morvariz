/**
 * @file preflight.mjs — بازرسی سریع پیش از راه‌اندازی Social Studio.
 *
 * چه چیزی را چک می‌کند: نسخهٔ نود، نصب n8n، سلامت JSONهای پیکربندی،
 * متغیرهای محیطی لازم، آزاد بودن پورت‌ها، وضعیت PAUSED/DRY_RUN و فضای دیسک.
 *
 * اجرا:
 *   node tools\social-studio\scripts\preflight.mjs
 *
 * کد خروج: 0 یعنی همه‌چیز درست است؛ 1 یعنی خطای سخت دارد و نباید ادامه داد.
 * وابستگی خارجی: هیچ. فقط ماژول‌های داخلی نود.
 */

import fs from 'node:fs';
import net from 'node:net';
import {
  N8N_BROKER_PORT,
  N8N_PORT,
  P,
  catchAll,
  caution,
  createReport,
  ensureDir,
  exists,
  fail,
  finish,
  head,
  humanBytes,
  info,
  isMain,
  num,
  pass,
  readJsonSafe,
} from './_cli.mjs';

/** حداقل نسخهٔ نود که n8n 2.x می‌پذیرد. */
const MIN_NODE_MAJOR = 24;

/** کمترین فضای آزاد قابل قبول (زیر این عدد: خطای سخت). */
const DISK_HARD_MIN_BYTES = 512 * 1024 * 1024;

/** زیر این عدد فقط هشدار می‌دهیم. */
const DISK_WARN_MIN_BYTES = 2 * 1024 * 1024 * 1024;

/**
 * آیا چیزی روی این پورت گوش می‌دهد؟ اول با اتصال، بعد با bind.
 * @param {number} port
 * @returns {Promise<boolean>}
 */
function portBusy(port) {
  return new Promise((resolve) => {
    const socket = net.createConnection({ host: '127.0.0.1', port });
    let settled = false;
    const done = (value) => {
      if (settled) return;
      settled = true;
      socket.destroy();
      resolve(value);
    };
    socket.setTimeout(700);
    socket.once('connect', () => done(true));
    socket.once('timeout', () => done(false));
    socket.once('error', () => done(false));
  }).then((busy) => {
    if (busy) return true;
    return new Promise((resolve) => {
      const server = net.createServer();
      server.once('error', (error) => resolve(error.code === 'EADDRINUSE'));
      server.listen(port, '127.0.0.1', () => server.close(() => resolve(false)));
    });
  });
}

/**
 * فضای آزاد دیسک را برمی‌گرداند (بایت). اگر پشتیبانی نشود null.
 * @param {string} target
 * @returns {number|null}
 */
function freeSpace(target) {
  try {
    const st = fs.statfsSync(target);
    return Number(st.bavail) * Number(st.bsize);
  } catch {
    return null;
  }
}

/**
 * چک اصلی. خروجی‌اش کد خروج فرآیند است.
 * @returns {Promise<number>}
 */
async function main() {
  const report = createReport();

  process.stdout.write('Social Studio — بازرسی پیش از راه‌اندازی (Preflight)\n');
  info(`ریشهٔ مخزن: ${P.repo}`);
  info(`پوشهٔ ابزار: ${P.studio}`);

  // ---- ۱) نسخهٔ نود ---------------------------------------------------------
  head('۱) نسخهٔ نود');
  const major = Number(process.versions.node.split('.')[0]);
  if (major >= MIN_NODE_MAJOR) {
    pass(report, `نود ${process.versions.node} نصب است (حداقل لازم: ${MIN_NODE_MAJOR}).`);
  } else {
    fail(
      report,
      `نود ${process.versions.node} خیلی قدیمی است. n8n نسخهٔ ${MIN_NODE_MAJOR} یا بالاتر می‌خواهد.`,
    );
    info('راه‌حل: نصب Node.js 24 LTS از nodejs.org و بعد بستن و باز کردن پنجرهٔ فرمان.');
  }

  // ---- ۲) نصب n8n ----------------------------------------------------------
  head('۲) نصب n8n');
  if (exists(P.n8nBin) && exists(P.n8nPkg)) {
    const pkg = readJsonSafe(P.n8nPkg);
    const version = pkg.ok ? String(pkg.value.version ?? '؟') : '؟';
    pass(report, `n8n ${version} نصب است: ${P.n8nBin}`);
  } else {
    fail(report, `n8n نصب نشده یا ناقص است. این فایل پیدا نشد: ${P.n8nBin}`);
    info('راه‌حل: در پوشهٔ tools\\n8n\\runtime این دستور را بزن:  npm.cmd install');
  }

  // ---- ۳) پوشهٔ داده ------------------------------------------------------
  head('۳) پوشهٔ دادهٔ n8n');
  if (exists(P.data)) {
    pass(report, `پوشهٔ داده هست: ${P.data}`);
    const configFile = `${P.data}\\.n8n\\config`;
    if (exists(configFile)) {
      info('کلید رمزنگاری n8n از قبل ساخته شده است (هش پس از راه‌اندازی عوض نمی‌شود).');
    } else {
      info('کلید رمزنگاری هنوز ساخته نشده؛ اولین اجرا خودش می‌سازد.');
    }
  } else {
    caution(report, `پوشهٔ داده نیست و در اولین اجرا ساخته می‌شود: ${P.data}`);
  }
  try {
    fs.accessSync(P.studio, fs.constants.W_OK);
    pass(report, 'پوشهٔ ابزار قابل نوشتن است.');
  } catch {
    fail(report, `روی پوشهٔ ابزار اجازهٔ نوشتن نداریم: ${P.studio}`);
  }

  // ---- ۴) پیکربندی --------------------------------------------------------
  head('۴) فایل‌های پیکربندی');
  const platformsFile = `${P.config}\\platforms.json`;
  const guardrailsFile = `${P.config}\\guardrails.json`;
  const policyFile = `${P.config}\\calendar-policy.json`;

  /** @type {{platforms?: any[]}} */
  let platformsConfig = {};
  for (const file of [platformsFile, guardrailsFile, policyFile]) {
    const parsed = readJsonSafe(file);
    const name = file.split('\\').pop();
    if (!parsed.ok) {
      if (parsed.missing) fail(report, `فایل پیکربندی نیست: ${name}`);
      else fail(report, `${name} سالم نیست — ${parsed.error}`);
      continue;
    }
    pass(report, `${name} خوانده شد.`);
    if (name === 'platforms.json' && Array.isArray(parsed.value?.platforms)) {
      platformsConfig = parsed.value;
    }
  }

  // ---- ۵) تقویم محتوا -----------------------------------------------------
  head('۵) تقویم محتوا (content/calendar.json)');
  const calendar = readJsonSafe(P.calendar);
  if (!calendar.ok) {
    if (calendar.missing) {
      caution(
        report,
        'calendar.json هنوز ساخته نشده است. تا زمانی که هیچ پستی ساخته نشود طبیعی است.',
      );
    } else {
      fail(report, `calendar.json خراب است — ${calendar.error}`);
      info('راه‌حل: از آخرین پشتیبان برگردان —  node scripts\\restore.mjs');
    }
  } else {
    const posts = Array.isArray(calendar.value?.posts) ? calendar.value.posts : null;
    if (!posts) {
      fail(report, 'calendar.json ساختار درست ندارد: کلید posts باید آرایه باشد.');
    } else {
      /** @type {Record<string, number>} */
      const byState = {};
      for (const post of posts) {
        const state = String(post?.state ?? 'نامشخص');
        byState[state] = (byState[state] ?? 0) + 1;
      }
      const summary = Object.entries(byState)
        .map(([state, count]) => `${state}: ${count}`)
        .join(' | ');
      pass(report, `calendar.json سالم است — ${num(posts.length)} پست${summary ? ` (${summary})` : ''}`);
      const waiting = byState.validated ?? 0;
      if (waiting > 0) info(`${waiting} پست در صف تأیید است. برای ساخت صفحهٔ مرور:  node review\\review.mjs`);
    }
  }

  // ---- ۶) وضعیت PAUSED / DRY_RUN ------------------------------------------
  head('۶) کلیدهای ایمنی (PAUSED و DRY_RUN)');
  const paused = exists(P.paused);
  let dryRun = exists(P.dryRun);
  if (paused) {
    info('PAUSED فعال است — هیچ پستی منتشر نمی‌شود. اگر عمدی نیست، فایل را پاک کن:');
    info(`  ${P.paused}`);
  } else {
    info('PAUSED نیست — سیستم اجازهٔ انتشار دارد (به شرط تأیید پست‌ها).');
  }
  if (!dryRun) {
    // BRIEF: حالت تمرین پیش‌فرض است. اگر فایل نبود، برای ایمنی ساخته می‌شود.
    // این تنها تغییری است که preflight روی دیسک می‌دهد و همیشه به سمت ایمنی است.
    try {
      ensureDir(P.runtime);
      fs.writeFileSync(
        P.dryRun,
        'DRY_RUN — تا وقتی این فایل هست هیچ آداپتوری چیزی منتشر نمی‌کند.\r\n',
        'utf8',
      );
      dryRun = true;
      caution(report, 'DRY_RUN نبود؛ برای ایمنی ساخته شد (حالت تمرین).');
      info('اگر عمداً می‌خواهی واقعاً منتشر شود: اول پست‌ها را تأیید کن، بعد این فایل را خودت پاک کن.');
    } catch (error) {
      fail(report, `DRY_RUN نیست و ساختنش هم ممکن نشد: ${error.message}`);
      info(`دستی بساز: نوع nul > "${P.dryRun}"`);
    }
  }
  if (dryRun) {
    pass(report, 'DRY_RUN فعال است — آداپتورها فقط لاگ می‌کنند و چیزی واقعاً منتشر نمی‌شود.');
  }

  // ---- ۷) متغیرهای محیطی (رازها) -----------------------------------------
  head('۷) متغیرهای محیطی و رازها');
  const platforms = Array.isArray(platformsConfig.platforms) ? platformsConfig.platforms : [];
  const enabled = platforms.filter((platform) => platform?.enabled !== false);
  /** @type {Array<{id: string, missing: string[]}>} */
  const missingByPlatform = [];
  for (const platform of enabled) {
    const secrets = Array.isArray(platform?.secretsEnv) ? platform.secretsEnv : [];
    if (secrets.length === 0) continue;
    const missing = secrets.filter((name) => !String(process.env[name] ?? '').trim());
    if (missing.length > 0) missingByPlatform.push({ id: String(platform.id ?? '?'), missing });
  }
  if (missingByPlatform.length === 0) {
    pass(report, 'همهٔ رازهای پلتفرم‌های فعال در محیط تنظیم شده‌اند.');
  } else if (dryRun) {
    caution(
      report,
      `${missingByPlatform.length} پلتفرم راز محیطی ندارد — در حالت تمرین اشکالی ندارد.`,
    );
    for (const entry of missingByPlatform) info(`  ${entry.id}: ${entry.missing.join(', ')}`);
  } else {
    for (const entry of missingByPlatform) {
      fail(report, `رازهای پلتفرم «${entry.id}» تنظیم نشده: ${entry.missing.join(', ')}`);
    }
    info('رازها را در فایل .env یا متغیرهای محیطی ویندوز بگذار؛ هیچ رازی داخل فایل‌های مخزن ننویس.');
  }

  // ---- ۸) پورت‌ها ----------------------------------------------------------
  head('۸) پورت‌ها');
  const busy = await portBusy(N8N_PORT);
  if (busy) {
    fail(report, `پورت ${N8N_PORT} اشغال است. n8n نمی‌تواند بالا بیاید.`);
    info(`اگر n8n از قبل باز است: http://127.0.0.1:${N8N_PORT}`);
    info(`اگر برنامهٔ دیگری آن را گرفته: netstat -ano | findstr :${N8N_PORT}  و بعد  taskkill /PID <شماره> /F`);
  } else {
    pass(report, `پورت ${N8N_PORT} آزاد است.`);
  }
  if (await portBusy(N8N_BROKER_PORT)) {
    caution(report, `پورت ${N8N_BROKER_PORT} (task broker خود n8n) اشغال است؛ معمولاً یعنی n8n از قبل در حال اجراست.`);
  } else {
    info(`پورت ${N8N_BROKER_PORT} آزاد است.`);
  }

  // ---- ۹) فضای دیسک -------------------------------------------------------
  head('۹) فضای دیسک');
  const free = freeSpace(P.studio);
  if (free === null) {
    caution(report, 'اندازه‌گیری فضای دیسک در این سیستم پشتیبانی نشد.');
  } else if (free < DISK_HARD_MIN_BYTES) {
    fail(report, `فضای آزاد خیلی کم است: ${humanBytes(free)}. حداقل ${humanBytes(DISK_HARD_MIN_BYTES)} لازم است.`);
  } else if (free < DISK_WARN_MIN_BYTES) {
    caution(report, `فضای آزاد کم است: ${humanBytes(free)}. بهتر است بالای ${humanBytes(DISK_WARN_MIN_BYTES)} باشد.`);
  } else {
    pass(report, `فضای آزاد کافی است: ${humanBytes(free)}.`);
  }

  // ---- ۱۰) پوشه‌های کاری ---------------------------------------------------
  head('۱۰) پوشه‌های کاری');
  for (const [label, dir] of [
    ['پیش‌نویس‌ها', P.drafts],
    ['دارایی‌ها (عکس/ویدیو)', P.assets],
    ['داده‌های اجرا', P.runtime],
    ['پشتیبان‌ها', P.backups],
    ['پرونده‌های تأیید', P.approvals],
  ]) {
    if (exists(dir)) {
      info(`${label}: ${dir}`);
    } else if (label === 'داده‌های اجرا') {
      ensureDir(dir);
      pass(report, `پوشهٔ ${label} ساخته شد: ${dir}`);
    } else {
      caution(report, `پوشهٔ ${label} نیست و در اولین استفاده ساخته می‌شود: ${dir}`);
    }
  }
  if (exists(P.workflows)) {
    const count = fs.readdirSync(P.workflows).filter((name) => name.toLowerCase().endsWith('.json')).length;
    info(`گردش‌کارهای n8n: ${count} فایل JSON در ${P.workflows}`);
  } else {
    caution(report, 'پوشهٔ workflows هنوز ساخته نشده است؛ ایمپورت گردش‌کار ممکن نیست.');
  }

  const code = finish(report, 'بازرسی');
  if (code === 0) {
    process.stdout.write('\nقدم بعدی:  scripts\\start-n8n.cmd  را اجرا کن.\n');
  }
  return code;
}

if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { main };
