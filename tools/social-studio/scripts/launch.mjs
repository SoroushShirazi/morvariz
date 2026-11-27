/**
 * @file launch.mjs — متن فارسی و بررسی‌های پیش از اجرا برای start-n8n.cmd
 *
 * چرا متن فارسی اینجاست و نه داخل فایل .cmd:
 * cmd.exe در نمایش متن غیرانگلیسی داخل فایل دسته‌ای قابل اعتماد نیست؛
 * بسته به نسخهٔ ویندوز و صفحه‌کد پنجره، حروف فارسی به «؟» تبدیل می‌شوند.
 * نود همیشه UTF-8 می‌نویسد، پس همهٔ پیام‌ها از این‌جا چاپ می‌شوند و
 * فایل .cmd فقط ASCII می‌ماند.
 *
 * زیردستورها:
 *   node scripts\launch.mjs banner          بررسی‌ها + بنر
 *   node scripts\launch.mjs failed <code>   توضیح فارسی وقتی n8n خطا داد
 *
 * وابستگی خارجی: هیچ.
 */

import fs from 'node:fs';
import net from 'node:net';
import {
  N8N_BROKER_PORT,
  N8N_PORT,
  P,
  catchAll,
  exists,
  humanBytes,
  isMain,
  readJsonSafe,
} from './_cli.mjs';

/** کدهایی که یعنی «خودِ مالک Ctrl+C زد»، نه خطا. */
const STOP_CODES = new Set([-1, 130, 3221225786, -1073741510, 0xc000013a]);

/**
 * آیا پورت اشغال است؟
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
    socket.setTimeout(600);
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

/** @param {number} port */
function editorUrl(port) {
  return `http://127.0.0.1:${port}/`;
}

/**
 * بنر و بررسی‌های پیش از اجرا.
 * @returns {Promise<number>} 0 آماده، 1 خطا، 2 پورت اشغال
 */
async function banner() {
  const port = Number(process.env.N8N_PORT ?? N8N_PORT) || N8N_PORT;
  const line = '='.repeat(62);

  process.stdout.write(`\n ${line}\n  Morvariz Social Studio — راه‌انداز n8n\n ${line}\n\n`);

  // نود
  const major = Number(process.versions.node.split('.')[0]);
  if (major < 24) {
    process.stdout.write(`  [X] نسخهٔ نود ${process.versions.node} قدیمی است.\n\n`);
    process.stdout.write('  n8n نسخهٔ ۲۴ یا بالاتر می‌خواهد. از nodejs.org نسخهٔ 24 LTS را نصب کن،\n');
    process.stdout.write('  بعد این پنجره را ببند و دوباره باز کن تا PATH تازه شود.\n\n');
    return 1;
  }
  process.stdout.write(`  [OK] نود ${process.versions.node}\n`);

  // n8n
  if (!exists(P.n8nBin) || !exists(P.n8nPkg)) {
    process.stdout.write('  [X] n8n نصب نشده یا ناقص است.\n\n');
    process.stdout.write(`  این فایل پیدا نشد:\n  ${P.n8nBin}\n\n`);
    process.stdout.write('  برای نصب، این دو دستور را بزن:\n');
    process.stdout.write(`    cd /d "${P.n8nDir}"\n`);
    process.stdout.write('    npm.cmd install\n\n');
    return 1;
  }
  const pkg = readJsonSafe(P.n8nPkg);
  process.stdout.write(`  [OK] n8n ${pkg.ok ? pkg.value.version : '؟'}\n`);

  // پوشهٔ داده
  try {
    fs.mkdirSync(P.data, { recursive: true });
  } catch (error) {
    process.stdout.write(`  [X] ساختن پوشهٔ داده ممکن نشد: ${P.data}\n      ${error.message}\n\n`);
    return 1;
  }
  process.stdout.write(`  [OK] پوشهٔ داده: ${P.data}\n`);

  // پورت
  if (await portBusy(port)) {
    process.stdout.write(`\n  [!] پورت ${port} از قبل اشغال است.\n\n`);
    process.stdout.write('  احتمالاً n8n همین حالا باز است. این آدرس را در مرورگر ببین:\n');
    process.stdout.write(`    ${editorUrl(port)}\n\n`);
    process.stdout.write(`  اگر برنامهٔ دیگری پورت را گرفته:\n`);
    process.stdout.write(`    netstat -ano | findstr :${port}\n`);
    process.stdout.write('  شمارهٔ PID را بردار و بزن:  taskkill /PID <شمارهٔPID> /F\n\n');
    return 2;
  }
  process.stdout.write(`  [OK] پورت ${port} آزاد است\n`);

  // وضعیت ایمنی
  const paused = exists(P.paused);
  const dryRun = exists(P.dryRun);
  process.stdout.write(
    `\n  وضعیت توقف (PAUSED): ${paused ? 'فعال — هیچ انتشارى انجام نمی‌شود' : 'غیرفعال'}\n`,
  );
  process.stdout.write(
    `  حالت تمرین (DRY_RUN): ${dryRun ? 'فعال — آداپتورها فقط لاگ می‌کنند' : 'غیرفعال — تأیید یعنی انتشار واقعی'}\n`,
  );
  if (!dryRun) {
    process.stdout.write('  [!] فایل DRY_RUN نیست. تا نساخته‌ای، هیچ چیزی نباید منتشر شود.\n');
    process.stdout.write('      ایمن‌ترین قدم بعدی:  node scripts\\preflight.mjs\n');
  }

  // چند واقعیت کاربردی
  try {
    const st = fs.statfsSync(P.studio);
    const free = Number(st.bavail) * Number(st.bsize);
    process.stdout.write(`  فضای آزاد دیسک: ${humanBytes(free)}\n`);
  } catch {
    /* اندازه‌گیری دیسک اختیاری است */
  }
  const calendar = readJsonSafe(P.calendar);
  if (calendar.ok && Array.isArray(calendar.value?.posts)) {
    const waiting = calendar.value.posts.filter((post) => post?.state === 'validated').length;
    process.stdout.write(`  پست در صف تأیید: ${waiting}\n`);
  } else {
    process.stdout.write('  تقویم محتوا: هنوز ساخته نشده یا خوانده نشد\n');
  }

  process.stdout.write(`\n  آدرس ویرایشگر: ${editorUrl(port)}\n`);
  process.stdout.write('\n  مهم: بارگذاری n8n روی این ماشین کند است — معمولاً ۲ تا ۳ دقیقه،\n');
  process.stdout.write('  زیر بار سنگین دیسک تا ۸ دقیقه. در این مدت پنجره هیچ چیز\n');
  process.stdout.write('  چاپ نمی‌کند. این طبیعی است — نبندش.\n');
  process.stdout.write('  وقتی آماده شد، مرورگر خودش باز می‌شود.\n\n');
  process.stdout.write('  برای توقف: Ctrl+C در همین پنجره.\n');
  process.stdout.write(` ${line}\n\n`);
  return 0;
}

/**
 * توضیح فارسی وقتی n8n با خطا بسته شد.
 * @param {string} rawCode
 * @returns {Promise<number>}
 */
async function failed(rawCode) {
  const code = Number(rawCode);
  const port = Number(process.env.N8N_PORT ?? N8N_PORT) || N8N_PORT;

  if (STOP_CODES.has(code) || Number.isNaN(code)) {
    process.stdout.write('\n  n8n متوقف شد. اگر خودت Ctrl+C زدی، همه‌چیز مرتب است.\n\n');
    return 0;
  }

  process.stdout.write(`\n  [X] n8n با کد ${code} بسته شد.\n\n`);

  if (await portBusy(port)) {
    process.stdout.write(`  [!] پورت ${port} هنوز اشغال است.\n`);
    process.stdout.write(`      یعنی یک نسخهٔ دیگر n8n باز مانده:  ${editorUrl(port)}\n\n`);
  }
  if (await portBusy(N8N_BROKER_PORT)) {
    process.stdout.write(`  [!] پورت ${N8N_BROKER_PORT} هم اشغال است؛ معمولاً یعنی n8n قبلی کامل بسته نشده.\n\n`);
  }

  process.stdout.write('  کارهایی که معمولاً جواب می‌دهد:\n');
  process.stdout.write(`    ۱) پورت‌های اشغال را ببین:\n`);
  process.stdout.write(`       netstat -ano | findstr :${port}\n`);
  process.stdout.write('    ۲) عیب‌یابی کامل:\n');
  process.stdout.write('       node scripts\\doctor.mjs\n');
  process.stdout.write('    ۳) بازرسی پیش از اجرا:\n');
  process.stdout.write('       node scripts\\preflight.mjs\n');
  process.stdout.write('    ۴) راهنمای فارسی: scripts\\README-FA.md\n\n');
  process.stdout.write('  اگر متن خطای انگلیسی چند خط بالاتر هست، همان را نگه دار؛\n');
  process.stdout.write('  تنها راهِ فهمیدن علت دقیق همین است.\n\n');
  return 0;
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const [, , command, argument] = process.argv;
  if (command === 'banner') return banner();
  if (command === 'failed') return failed(argument ?? '');
  process.stdout.write('استفاده:\n  node scripts\\launch.mjs banner\n  node scripts\\launch.mjs failed <code>\n');
  return 1;
}

if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { banner, failed };
