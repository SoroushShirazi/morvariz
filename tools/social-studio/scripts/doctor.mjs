/**
 * @file doctor.mjs — عیب‌یابی عمیق‌تر از preflight.
 *
 * چه چیزی را چک می‌کند: بارگذاری ماژول‌های بومی n8n (sqlite3، isolated-vm،
 * msgpackr-extract)، نسخهٔ n8n، سالم بودن همهٔ گردش‌کارهای JSON، سالم بودن
 * calendar.json، و درست بودن خط‌های audit.jsonl.
 *
 * اجرا:
 *   node tools\social-studio\scripts\doctor.mjs
 *
 * کد خروج: 0 یعنی سالم؛ 1 یعنی خطای سخت.
 * وابستگی خارجی: هیچ. فقط ماژول‌های داخلی نود.
 */

import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import {
  P,
  catchAll,
  caution,
  createReport,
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
  walkFiles,
} from './_cli.mjs';

/** حالت‌های مجاز پست، مطابق BRIEF و lib/state.mjs. */
const STATES = new Set([
  'idea',
  'drafted',
  'validated',
  'quoted',
  'approved',
  'scheduled',
  'publishing',
  'published',
  'verified',
  'failed',
  'quarantined',
  'archived',
]);

/**
 * یک بررسی را در فرآیند جدا اجرا می‌کند تا اگر ماژول بومی کرش کرد،
 * خود doctor از پا نیفتد.
 * @param {string} code
 * @returns {{ok: boolean, out: string, err: string, status: number|null}}
 */
function runInN8n(code) {
  const result = spawnSync(process.execPath, ['-e', code], {
    cwd: P.n8nDir,
    encoding: 'utf8',
    timeout: 120_000,
    windowsHide: true,
  });
  return {
    ok: result.status === 0,
    out: String(result.stdout ?? '').trim(),
    err: String(result.stderr ?? '').trim(),
    status: result.status,
  };
}

/**
 * چک اصلی.
 * @returns {Promise<number>}
 */
async function main() {
  const report = createReport();

  process.stdout.write('Social Studio — عیب‌یابی (Doctor)\n');
  info(`ریشهٔ مخزن: ${P.repo}`);
  info(`نود: ${process.versions.node} روی ${process.platform}`);

  // ---- ۱) ماژول‌های بومی n8n ---------------------------------------------
  head('۱) ماژول‌های بومی n8n');
  if (!exists(P.n8nModules)) {
    fail(report, `پوشهٔ node_modules مربوط به n8n پیدا نشد: ${P.n8nModules}`);
    info('راه‌حل: در tools\\n8n\\runtime این دستور را بزن:  npm.cmd install');
  } else {
    /** @type {Array<{name: string, code: string, label: string, optional?: boolean}>} */
    const nativeChecks = [
      {
        name: 'sqlite3',
        code: "const v=require('sqlite3/package.json').version;const s=require('sqlite3');const d=new s.Database(':memory:');d.close(()=>{});console.log(v)",
        label: 'درایور پایگاه‌داده (sqlite3)',
      },
      {
        name: 'isolated-vm',
        code: "const v=require('isolated-vm/package.json').version;const m=require('isolated-vm');if(typeof m.Isolate!=='function')throw new Error('Isolate صادر نشد');console.log(v)",
        label: 'محیط ایزولهٔ اجرای کد (isolated-vm)',
      },
      {
        name: 'msgpackr',
        code: "const m=require('msgpackr');const b=m.pack({a:1});const o=m.unpack(b);if(o.a!==1)throw new Error('رفت‌وبرگشت msgpack درست نبود');console.log('ok')",
        label: 'رمزگذار msgpack (msgpackr)',
      },
      {
        name: 'msgpackr-extract',
        // این بسته فقط شتاب‌دهندهٔ اختیاری است؛ نبودن باینری‌اش خطا نیست.
        code: "const m=require('msgpackr-extract');if(typeof m.unpack!=='function'&&typeof m.pack!=='function'){console.log('NO_NATIVE');process.exit(3)}console.log(require('msgpackr-extract/package.json').version)",
        label: 'شتاب‌دهندهٔ بومی msgpack (msgpackr-extract، اختیاری)',
        optional: true,
      },
    ];
    for (const check of nativeChecks) {
      const result = runInN8n(check.code);
      if (result.ok) {
        const tail = result.out.split('\n').pop() ?? '';
        const suffix = /^\d+\.\d+/.test(tail) ? ` ${tail}` : '';
        pass(report, `${check.label} بارگذاری شد — ${check.name}${suffix}`);
      } else if (result.status === 3) {
        caution(
          report,
          `${check.label}: باینری بومی نصب نشده؛ n8n از نسخهٔ جاوااسکریپت استفاده می‌کند (کمی کندتر، بی‌خطر).`,
        );
        info('اگر خواستی بعداً درست شود: در tools\\n8n\\runtime دستور  npm.cmd rebuild msgpackr-extract  را بزن.');
      } else if (check.optional) {
        caution(report, `${check.label} بارگذاری نشد — اختیاری است، n8n بدون آن هم کار می‌کند.`);
      } else {
        fail(report, `${check.label} بارگذاری نشد — ${check.name}`);
        const detail = (result.err || result.out || '').split('\n').slice(0, 6).join('\n      ');
        if (detail) info(`  جزئیات: ${detail}`);
        info('راه‌حل معمول: همان نسخهٔ نود را نگه دار و در tools\\n8n\\runtime دستور  npm.cmd rebuild  را بزن.');
      }
    }
  }

  // ---- ۲) نسخهٔ n8n -------------------------------------------------------
  head('۲) نسخهٔ n8n');
  if (exists(P.n8nPkg) && exists(P.n8nBin)) {
    const installed = readJsonSafe(P.n8nPkg);
    const installedVersion = installed.ok ? String(installed.value.version ?? '') : '';
    const runtimePkg = readJsonSafe(path.join(P.n8nDir, 'package.json'));
    const pinned = runtimePkg.ok
      ? String(runtimePkg.value?.dependencies?.n8n ?? runtimePkg.value?.devDependencies?.n8n ?? '')
      : '';
    const result = spawnSync(process.execPath, [P.n8nBin, '--version'], {
      cwd: P.n8nDir,
      encoding: 'utf8',
      timeout: 120_000,
      windowsHide: true,
    });
    const reported = String(result.stdout ?? '').trim();
    if (result.status === 0 && reported) {
      pass(report, `n8n خودش را ${reported} معرفی می‌کند.`);
      if (installedVersion && reported !== installedVersion) {
        caution(report, `نسخهٔ package.json (${installedVersion}) با خروجی --version (${reported}) یکی نیست.`);
      }
      if (pinned && installedVersion && !pinned.includes(installedVersion)) {
        caution(report, `نسخهٔ نصب‌شده (${installedVersion}) با نسخهٔ پین‌شده در package.json (${pinned}) نمی‌خواند.`);
      } else if (pinned) {
        info(`نسخهٔ پین‌شده در tools\\n8n\\runtime\\package.json: ${pinned}`);
      }
    } else {
      fail(report, 'n8n به --version جواب نداد.');
      const detail = (String(result.stderr ?? '') || String(result.error?.message ?? '')).trim();
      if (detail) info(`  جزئیات: ${detail.split('\n')[0]}`);
    }
  } else {
    fail(report, 'n8n نصب نشده است (bin یا package.json پیدا نشد).');
  }

  // ---- ۳) گردش‌کارهای n8n -------------------------------------------------
  head('۳) گردش‌کارهای n8n (workflows/*.json)');
  if (!exists(P.workflows)) {
    caution(report, `پوشهٔ workflows نیست: ${P.workflows} — تا ساخته نشود چیزی برای ایمپورت نیست.`);
  } else {
    const files = fs
      .readdirSync(P.workflows)
      .filter((name) => name.toLowerCase().endsWith('.json'))
      .sort();
    if (files.length === 0) {
      caution(report, 'پوشهٔ workflows خالی است.');
    }
    let good = 0;
    for (const name of files) {
      const file = path.join(P.workflows, name);
      const parsed = readJsonSafe(file);
      if (!parsed.ok) {
        fail(report, `${name} خوانده نشد — ${parsed.error}`);
        continue;
      }
      const value = parsed.value;
      const problems = [];
      if (!value || typeof value !== 'object' || Array.isArray(value)) {
        problems.push('ریشه باید یک شیء باشد');
      } else {
        if (!Array.isArray(value.nodes)) problems.push('کلید nodes باید آرایه باشد');
        if (value.connections && typeof value.connections !== 'object') {
          problems.push('کلید connections باید شیء باشد');
        }
        if (Array.isArray(value.nodes)) {
          const names = value.nodes.map((node) => node?.name).filter((n) => typeof n === 'string');
          const duplicate = names.find((n, index) => names.indexOf(n) !== index);
          if (duplicate) problems.push(`نام نود تکراری: ${duplicate}`);
          for (const node of value.nodes) {
            if (!node || typeof node !== 'object') problems.push('نود نامعتبر (غیر شیء)');
            else if (typeof node.type !== 'string' || typeof node.name !== 'string') {
              problems.push(`نود بدون type/name: ${JSON.stringify(node?.name ?? node)}`);
            }
          }
        }
      }
      if (problems.length === 0) {
        good += 1;
        const nodeCount = Array.isArray(value.nodes) ? value.nodes.length : 0;
        info(`${name} — سالم (${nodeCount} نود)`);
      } else {
        fail(report, `${name} ساختار n8n ندارد — ${problems.slice(0, 3).join('؛ ')}`);
      }
    }
    if (files.length > 0) {
      if (good === files.length) pass(report, `همهٔ ${files.length} گردش‌کار سالم است.`);
      else fail(report, `${files.length - good} گردش‌کار از ${files.length} سالم نیست.`);
    }
  }

  // ---- ۴) تقویم محتوا -----------------------------------------------------
  head('۴) تقویم محتوا (content/calendar.json)');
  const calendar = readJsonSafe(P.calendar);
  if (!calendar.ok) {
    if (calendar.missing) {
      caution(report, 'calendar.json هنوز ساخته نشده است (برای نصب تازه طبیعی است).');
    } else {
      fail(report, `calendar.json خراب است — ${calendar.error}`);
    }
  } else {
    const value = calendar.value;
    const posts = Array.isArray(value?.posts) ? value.posts : null;
    if (!posts) {
      fail(report, 'calendar.json کلید posts به شکل آرایه ندارد.');
    } else {
      pass(report, `calendar.json خوانده شد — ${num(posts.length)} پست.`);
      const ids = new Set();
      let structural = 0;
      for (const [index, post] of posts.entries()) {
        const where = `پست #${index + 1}${post?.id ? ` (${post.id})` : ''}`;
        if (!post || typeof post !== 'object') {
          fail(report, `${where}: شیء نیست.`);
          structural += 1;
          continue;
        }
        if (typeof post.id !== 'string' || post.id.trim() === '') {
          fail(report, `${where}: شناسه ندارد.`);
          structural += 1;
        } else if (ids.has(post.id)) {
          fail(report, `${where}: شناسه تکراری است.`);
          structural += 1;
        } else {
          ids.add(post.id);
        }
        if (!STATES.has(String(post.state))) {
          fail(report, `${where}: حالت ناشناخته «${post.state}».`);
          structural += 1;
        }
        if (!Array.isArray(post.targets) || post.targets.length === 0) {
          caution(report, `${where}: هیچ مقصدی (targets) ندارد.`);
        }
        if (post.state === 'approved' && !post.approval) {
          fail(report, `${where}: در حالت approved است ولی رکورد approval ندارد.`);
          structural += 1;
        }
        if (post.state === 'approved' && post.approval && !post.approval.payloadHash) {
          fail(report, `${where}: تأیید بدون هش payload است؛ قابل اعتماد نیست.`);
          structural += 1;
        }
      }
      if (structural === 0) pass(report, 'ساختار همهٔ پست‌ها قابل قبول است.');
      const waiting = posts.filter((post) => post?.state === 'validated').length;
      info(`در صف تأیید (validated): ${waiting} پست.`);
    }
  }

  // ---- ۵) audit.jsonl -----------------------------------------------------
  head('۵) گزارش ممیزی (runtime/audit.jsonl)');
  if (!exists(P.audit)) {
    caution(report, 'audit.jsonl هنوز ساخته نشده است (فقط append می‌شود، هیچ‌وقت پاک نمی‌شود).');
  } else {
    const raw = fs.readFileSync(P.audit, 'utf8');
    const lines = raw.split(/\r?\n/).filter((text) => text.trim() !== '');
    let badLines = 0;
    for (const [index, text] of lines.entries()) {
      try {
        JSON.parse(text);
      } catch {
        badLines += 1;
        if (badLines <= 3) fail(report, `خط ${index + 1} در audit.jsonl JSON معتبر نیست.`);
      }
    }
    if (badLines === 0) pass(report, `${num(lines.length)} خط ممیزی، همه سالم.`);
    else fail(report, `${badLines} خط خراب در audit.jsonl — فایل دستکاری‌شده یا نیمه‌نوشته است.`);
  }

  // ---- ۶) پیکربندی --------------------------------------------------------
  head('۶) پیکربندی');
  for (const name of ['platforms.json', 'guardrails.json', 'calendar-policy.json']) {
    const parsed = readJsonSafe(path.join(P.config, name));
    if (!parsed.ok) {
      if (parsed.missing) caution(report, `${name} نیست.`);
      else fail(report, `${name} خراب است — ${parsed.error}`);
    } else {
      info(`${name} سالم است.`);
    }
  }
  const configCheck = spawnSync(process.execPath, [path.join(P.scripts, 'validate-config.mjs')], {
    cwd: P.studio,
    encoding: 'utf8',
    timeout: 120_000,
    windowsHide: true,
  });
  if (configCheck.status === 0) {
    pass(report, 'validate-config.mjs تأیید کرد که پیکربندی با قرارداد می‌خواند.');
  } else {
    fail(report, 'validate-config.mjs خطا پیدا کرد. برای جزئیات:  node scripts\\validate-config.mjs');
  }

  // ---- ۷) صفحهٔ مرور و پشتیبان -------------------------------------------
  head('۷) صفحهٔ مرور و پشتیبان‌ها');
  if (!exists(P.reviewPage)) {
    caution(report, 'review/index.html نیست. بساز:  node review\\review.mjs');
  } else if (exists(P.calendar)) {
    const page = fs.statSync(P.reviewPage).mtimeMs;
    const calendarTime = fs.statSync(P.calendar).mtimeMs;
    if (page < calendarTime) {
      caution(report, 'صفحهٔ مرور از calendar.json قدیمی‌تر است؛ پست‌های تازه در آن نیست. دوباره بساز:  node review\\review.mjs');
    } else {
      pass(report, 'صفحهٔ مرور به‌روز است.');
    }
  } else {
    info('صفحهٔ مرور وجود دارد.');
  }
  if (exists(P.backups)) {
    const dirs = fs
      .readdirSync(P.backups, { withFileTypes: true })
      .filter((entry) => entry.isDirectory())
      .map((entry) => entry.name)
      .sort();
    if (dirs.length === 0) {
      caution(report, 'هیچ پشتیبانی گرفته نشده است. یک‌بار این را بزن:  node scripts\\backup.mjs');
    } else {
      const last = dirs[dirs.length - 1];
      const size = walkFiles(path.join(P.backups, last)).reduce(
        (sum, file) => sum + fs.statSync(file).size,
        0,
      );
      pass(report, `${dirs.length} پشتیبان موجود است؛ آخرین: ${last} (${humanBytes(size)})`);
    }
  } else {
    caution(report, 'پوشهٔ پشتیبان‌ها هنوز ساخته نشده است.');
  }

  // ---- ۸) فضای دیسک -------------------------------------------------------
  head('۸) فضای دیسک');
  try {
    const st = fs.statfsSync(P.studio);
    const free = Number(st.bavail) * Number(st.bsize);
    if (free < 512 * 1024 * 1024) fail(report, `فضای آزاد بحرانی است: ${humanBytes(free)}`);
    else info(`فضای آزاد: ${humanBytes(free)}`);
  } catch {
    caution(report, 'فضای دیسک خوانده نشد.');
  }

  const code = finish(report, 'عیب‌یابی');
  return code;
}

if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { main };
