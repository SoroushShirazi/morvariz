/**
 * @file open-when-ready.mjs — صبر می‌کند تا n8n واقعاً بالا بیاید، بعد مرورگر را باز می‌کند.
 *
 * چرا جداگانه: n8n روی این ماشین چند دقیقه بی‌صدا مشغول بارگذاری است و
 * اگر مرورگر زودتر باز شود، فقط «صفحه پیدا نشد» نشان می‌دهد.
 *
 * دو مرحله را جدا چک می‌کند:
 *   ۱) /healthz → یعنی سرور بالا آمده.
 *   ۲) /        → یعنی ویرایشگر ساخته شده و صفحه واقعاً باز می‌شود.
 *
 * اجرا (خودِ start-n8n.cmd این را صدا می‌زند):
 *   node scripts\open-when-ready.mjs http://127.0.0.1:5678/ 600
 *
 * وابستگی خارجی: هیچ.
 */

import { spawn } from 'node:child_process';
import http from 'node:http';
import https from 'node:https';

const url = process.argv[2] ?? 'http://127.0.0.1:5678/';
const timeoutSeconds = Number(process.argv[3] ?? 600);
const noBrowser = process.env.SOCIAL_STUDIO_NO_BROWSER === '1';

/** @param {string} text */
function say(text) {
  process.stdout.write(`${text}\n`);
}

/**
 * یک درخواست GET کوتاه بدون دنبال‌کردن ریدایرکت.
 * @param {string} target
 * @returns {Promise<{status: number, size: number, location: string|null}>}
 */
function request(target) {
  return new Promise((resolve) => {
    let settled = false;
    const done = (value) => {
      if (settled) return;
      settled = true;
      resolve(value);
    };
    const client = target.startsWith('https:') ? https : http;
    let req;
    try {
      req = client.get(target, { timeout: 4000 }, (response) => {
        const status = response.statusCode ?? 0;
        let size = 0;
        response.on('data', (chunk) => {
          size += chunk.length;
          if (size > 4096) {
            response.destroy();
            done({ status, size, location: response.headers.location ?? null });
          }
        });
        response.on('end', () =>
          done({ status, size, location: response.headers.location ?? null }),
        );
        response.on('error', () => done({ status: 0, size: 0, location: null }));
      });
    } catch {
      done({ status: 0, size: 0, location: null });
      return;
    }
    req.on('timeout', () => {
      req.destroy();
      done({ status: 0, size: 0, location: null });
    });
    req.on('error', () => done({ status: 0, size: 0, location: null }));
  });
}

/**
 * مرورگر پیش‌فرض ویندوز را باز می‌کند.
 * @param {string} target
 */
function openBrowser(target) {
  if (noBrowser) {
    say(`[i]   SOCIAL_STUDIO_NO_BROWSER=1 است؛ مرورگر باز نمی‌شود. آدرس: ${target}`);
    return;
  }
  try {
    const child = spawn('cmd', ['/c', 'start', '', target], {
      detached: true,
      stdio: 'ignore',
      windowsHide: true,
    });
    child.on('error', () => {
      try {
        spawn('explorer.exe', [target], { detached: true, stdio: 'ignore' }).unref();
      } catch {
        say(`[!]   مرورگر باز نشد. خودت این آدرس را باز کن: ${target}`);
      }
    });
    child.unref();
  } catch {
    say(`[!]   مرورگر باز نشد. خودت این آدرس را باز کن: ${target}`);
  }
}

async function main() {
  const started = Date.now();
  const limitMs = Math.max(20, timeoutSeconds) * 1000;
  const healthUrl = new URL('healthz', url).href;
  let healthSeenAt = 0;
  let lastNotice = 0;

  say('');
  say('  منتظر آماده شدن n8n هستم...');
  say('  روی این ماشین بارگذاری کند است. این پنجره را نبند.');
  say('');

  while (Date.now() - started < limitMs) {
    const elapsed = Date.now() - started;

    // مرحلهٔ ۱: آیا سرور بالا آمده؟
    if (healthSeenAt === 0) {
      // eslint-disable-next-line no-await-in-loop
      const health = await request(healthUrl);
      if (health.status === 200) {
        healthSeenAt = Date.now();
        say(`  [i] سرور جواب داد (${Math.round(elapsed / 1000)} ثانیه). ویرایشگر در حال آماده شدن است...`);
      }
    }

    // مرحلهٔ ۲: آیا صفحهٔ ویرایشگر آماده است؟ (۲۰۰ یا ریدایرکت، نه ۴۰۴)
    // eslint-disable-next-line no-await-in-loop
    const page = await request(url);
    if (page.status >= 200 && page.status < 400) {
      const seconds = Math.round((Date.now() - started) / 1000);
      say('');
      say(`  [OK] n8n آماده شد بعد از ${seconds} ثانیه.`);
      openBrowser(url);
      return 0;
    }

    if (Date.now() - started - lastNotice >= 20000 && Date.now() - started > 20000) {
      lastNotice = Date.now() - started;
      const hint = healthSeenAt === 0 ? 'هنوز سرور بالا نیامده' : 'ویرایشگر هنوز ساخته نشده';
      say(`  ... ${Math.round((Date.now() - started) / 1000)} ثانیه — ${hint}. عادی است.`);
    }

    // eslint-disable-next-line no-await-in-loop
    await new Promise((resolve) => setTimeout(resolve, 3000));
  }

  say('');
  say('  [!] n8n در مدت انتظار جواب نداد.');
  say('      اگر پنجرهٔ n8n پیام خطا دارد، همان را بخوان.');
  say(`      دستی امتحان کن: ${url}`);
  say('      راهنمای عیب‌یابی: scripts\\README-FA.md');
  if (healthSeenAt !== 0) {
    say('      نکته: سرور بالا آمد ولی ویرایشگر آماده نشد؛ احتمالاً ساخت دارایی‌های صفحه کند است.');
  }
  return 1;
}

main()
  .then((code) => {
    process.exitCode = code;
  })
  .catch(() => {
    process.exitCode = 1;
  });
