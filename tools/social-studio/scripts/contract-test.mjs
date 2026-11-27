#!/usr/bin/env node
/**
 * @file contract-test.mjs — نگهبان قراردادهای پروژه.
 *
 * چه چیزی را می‌شکند اگر کسی خراب کند:
 *   • گردش‌کارهای n8n: JSON سالم، شناسهٔ نود یکتا، اتصال‌ها به نود موجود،
 *     یادداشت فارسی (sticky note) در هر گردش‌کار
 *   • آداپتورها: هر آداپتور `publish` و `verify` صادر کند
 *   • پیکربندی: همهٔ config/*.json پارس شوند
 *   • ماژول‌های lib: هر فایل در یک فرآیند جدا import شود (یکی خراب = تست شکست)
 *   • قاعدهٔ D2 در SAFETY: هیچ `fetch(` خارج از lib/http.mjs
 *   • آداپتور اعلام‌شده در platforms.json واقعاً وجود داشته باشد
 *
 * اجرا:
 *   node scripts\contract-test.mjs
 *   node scripts\contract-test.mjs --docs      (فهرست اسکریپت‌های مستندشدهٔ غایب)
 *
 * کد خروج: 0 سالم | 1 نقض قرارداد
 */

import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { pathToFileURL } from 'node:url';

import {
  EXIT_CODES,
  P,
  applyJsonMode,
  bad,
  finish,
  head,
  info,
  ok,
  parseArgv,
  showHelp,
  warn,
} from './_script.mjs';
import { isMain } from './_cli.mjs';

const HELP = `تست قرارداد — Morvariz Social Studio

استفاده:
  node scripts/contract-test.mjs [--docs] [--json]

گزینه‌ها:
  --docs       جدول اسکریپت‌های مستندشده‌ای که ساخته نشده‌اند را چاپ کن
  --json       یک خط JSON روی stdout؛ خطوط انسانی به stderr
  --help, -h   همین راهنما

چه چیزی بررسی می‌شود:
  • workflows/*.json: پارس، شناسهٔ یکتا، اتصال‌های معتبر، یادداشت فارسی
  • lib/adapters/*.mjs: صادرکردن publish و verify
  • config/*.json: پارس شدن
  • lib/*.mjs: import شدن بدون خطا (هر فایل در فرآیند جدا)
  • هیچ fetch( خارج از lib/http.mjs (SAFETY D2)
  • آداپتور اعلام‌شده در platforms.json موجود باشد

کد خروج: 0 سالم | 1 نقض
`;

/** شکل فارسی: بازهٔ یونیکد عربی/فارسی. */
const PERSIAN_SCRIPT = /[\u0600-\u06FF\u0750-\u077F\uFB50-\uFDFF\uFE70-\uFEFF]/;

/** استثنای مستند D2: فایل‌هایی که عمداً fetch را mock می‌کنند. */
const FETCH_MOCK_MARKER = 'contract-test: allow-fetch-mock';

/**
 * بررسی گردش‌کارها.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number} تعداد شکست
 */
function checkWorkflows(rows) {
  const dir = P.workflows;
  if (!fs.existsSync(dir)) {
    rows.push({ name: 'پوشهٔ workflows', expected: 'وجود دارد', actual: 'نیست', pass: false });
    return 1;
  }
  const files = fs.readdirSync(dir).filter((name) => name.toLowerCase().endsWith('.json'));
  if (files.length === 0) {
    rows.push({ name: 'گردش‌کارها', expected: '>0', actual: '0', pass: false });
    return 1;
  }

  let bad0 = 0;
  for (const file of files) {
    const full = path.join(dir, file);
    let doc;
    try {
      doc = JSON.parse(fs.readFileSync(full, 'utf8'));
    } catch (error) {
      rows.push({ name: `${file} — JSON`, expected: 'پارس', actual: error.message.slice(0, 60), pass: false });
      bad0 += 1;
      continue;
    }
    const nodes = Array.isArray(doc?.nodes) ? doc.nodes : null;
    if (!nodes) {
      rows.push({ name: `${file} — nodes`, expected: 'آرایه', actual: 'نیست', pass: false });
      bad0 += 1;
      continue;
    }

    // شناسهٔ یکتا
    const ids = nodes.map((node) => node?.id).filter((id) => typeof id === 'string' && id);
    const duplicateIds = ids.filter((id, index) => ids.indexOf(id) !== index);
    if (duplicateIds.length > 0) {
      rows.push({
        name: `${file} — شناسهٔ نود یکتا`,
        expected: 'بدون تکرار',
        actual: `${duplicateIds.length} تکراری`,
        pass: false,
      });
      bad0 += 1;
    }

    // نام یکتا + اتصال‌ها به نود موجود
    const names = new Set(nodes.map((node) => String(node?.name ?? '')).filter(Boolean));
    const duplicates = [...names].length !== nodes.map((node) => String(node?.name ?? '')).filter(Boolean).length;
    if (duplicates) {
      rows.push({ name: `${file} — نام نود یکتا`, expected: 'بدون تکرار', actual: 'تکراری', pass: false });
      bad0 += 1;
    }
    const connections = doc?.connections && typeof doc.connections === 'object' ? doc.connections : {};
    /** @type {string[]} */
    const danglingSources = [];
    /** @type {string[]} */
    const danglingTargets = [];
    for (const [source, groups] of Object.entries(connections)) {
      if (!names.has(source)) danglingSources.push(source);
      const main = Array.isArray(groups?.main) ? groups.main : [];
      for (const branch of main) {
        if (!Array.isArray(branch)) continue;
        for (const link of branch) {
          const target = String(link?.node ?? '');
          if (target && !names.has(target)) danglingTargets.push(target);
        }
      }
    }
    if (danglingSources.length > 0) {
      rows.push({
        name: `${file} — مبدأ اتصال`,
        expected: 'نود موجود',
        actual: danglingSources.slice(0, 3).join(', '),
        pass: false,
      });
      bad0 += 1;
    }
    if (danglingTargets.length > 0) {
      rows.push({
        name: `${file} — مقصد اتصال`,
        expected: 'نود موجود',
        actual: danglingTargets.slice(0, 3).join(', '),
        pass: false,
      });
      bad0 += 1;
    }

    // یادداشت فارسی
    const stickies = nodes.filter((node) => String(node?.type ?? '').includes('stickyNote'));
    const persianSticky = stickies.some((node) =>
      PERSIAN_SCRIPT.test(String(node?.parameters?.content ?? node?.parameters?.notes ?? '')),
    );
    rows.push({
      name: `${file} — یادداشت فارسی`,
      expected: 'دارد',
      actual: persianSticky ? 'دارد' : `${stickies.length} یادداشت بدون متن فارسی`,
      pass: persianSticky,
    });
    if (!persianSticky) bad0 += 1;
  }

  rows.push({
    name: `گردش‌کارها (${files.length} فایل)`,
    expected: 'همه سالم',
    actual: bad0 === 0 ? 'همه سالم' : `${bad0} ایراد`,
    pass: bad0 === 0,
  });
  return bad0;
}

/**
 * بررسی آداپتورها.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number}
 */
async function checkAdapters(rows) {
  const dir = path.join(P.studio, 'lib', 'adapters');
  if (!fs.existsSync(dir)) {
    rows.push({ name: 'lib/adapters', expected: 'وجود دارد', actual: 'نیست', pass: false });
    return 1;
  }
  const files = fs
    .readdirSync(dir)
    .filter((name) => name.endsWith('.mjs') && !name.startsWith('_'));
  if (files.length === 0) {
    rows.push({ name: 'آداپتورها', expected: '>0', actual: '0', pass: false });
    return 1;
  }
  let problems = 0;
  for (const file of files) {
    const url = pathToFileURL(path.join(dir, file)).href;
    let module;
    try {
      // eslint-disable-next-line no-await-in-loop
      module = await import(url);
    } catch (error) {
      rows.push({ name: `اداپتور ${file}`, expected: 'import', actual: error.message.slice(0, 70), pass: false });
      problems += 1;
      continue;
    }
    const hasPublish = typeof module.publish === 'function';
    const hasVerify = typeof module.verify === 'function';
    rows.push({
      name: `اداپتور ${file} — publish/verify`,
      expected: 'true/true',
      actual: `${hasPublish}/${hasVerify}`,
      pass: hasPublish && hasVerify,
    });
    if (!hasPublish || !hasVerify) problems += 1;
  }
  rows.push({
    name: `آداپتورها (${files.length} فایل)`,
    expected: 'همه سالم',
    actual: problems === 0 ? 'همه سالم' : `${problems} ایراد`,
    pass: problems === 0,
  });
  return problems;
}

/**
 * بررسی پیکربندی.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number}
 */
function checkConfig(rows) {
  const dir = P.config;
  if (!fs.existsSync(dir)) {
    rows.push({ name: 'پوشهٔ config', expected: 'وجود دارد', actual: 'نیست', pass: false });
    return 1;
  }
  const files = fs.readdirSync(dir).filter((name) => name.endsWith('.json'));
  let problems = 0;
  for (const file of files) {
    try {
      JSON.parse(fs.readFileSync(path.join(dir, file), 'utf8'));
    } catch (error) {
      rows.push({ name: `config/${file}`, expected: 'JSON سالم', actual: error.message.slice(0, 60), pass: false });
      problems += 1;
    }
  }
  rows.push({
    name: `پیکربندی (${files.length} فایل)`,
    expected: 'همه سالم',
    actual: problems === 0 ? 'همه سالم' : `${problems} خراب`,
    pass: problems === 0,
  });
  return problems;
}

/**
 * بررسی آداپتورهای اعلام‌شده در platforms.json.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number}
 */
function checkDeclaredAdapters(rows) {
  let doc;
  try {
    doc = JSON.parse(fs.readFileSync(path.join(P.config, 'platforms.json'), 'utf8'));
  } catch {
    return 0; // checkConfig قبلاً گزارش کرده است.
  }
  const missing = [];
  for (const platform of Array.isArray(doc?.platforms) ? doc.platforms : []) {
    const adapter = String(platform?.adapter ?? '');
    if (!adapter) continue;
    if (!fs.existsSync(path.resolve(P.studio, adapter))) missing.push(`${platform.id} → ${adapter}`);
  }
  rows.push({
    name: 'آداپتور اعلام‌شده در platforms.json',
    expected: 'همه موجود',
    actual: missing.length === 0 ? 'همه موجود' : `${missing.length} گم‌شده`,
    pass: missing.length === 0,
  });
  if (missing.length > 0) for (const item of missing.slice(0, 8)) bad(`  آداپتور گم‌شده: ${item}`);
  return missing.length;
}

/**
 * بررسی import شدن ماژول‌های lib، هر کدام در یک فرآیند جدا.
 * فایل‌های *.selftest.mjs عمداً رد می‌شوند: خودشان اجرا می‌شوند و process.exit دارند.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number}
 */
function checkLibImports(rows) {
  const dir = path.join(P.studio, 'lib');
  const files = fs
    .readdirSync(dir)
    .filter((name) => name.endsWith('.mjs') && !name.endsWith('.selftest.mjs'));
  let problems = 0;
  for (const file of files) {
    const url = pathToFileURL(path.join(dir, file)).href;
    const result = spawnSync(
      process.execPath,
      ['-e', `import(${JSON.stringify(url)}).then(()=>process.exit(0)).catch(e=>{console.error(e.message);process.exit(1)})`],
      { encoding: 'utf8', timeout: 60000, windowsHide: true },
    );
    const pass = result.status === 0;
    if (!pass) problems += 1;
    rows.push({
      name: `lib/${file}`,
      expected: 'import',
      actual: pass ? 'ok' : String(result.stderr ?? '').split('\n')[0].slice(0, 60),
      pass,
    });
  }
  const skipped = fs.readdirSync(dir).filter((name) => name.endsWith('.selftest.mjs'));
  if (skipped.length > 0) info(`رد شد (خودشان اجرا می‌شوند): ${skipped.join(', ')}`);
  rows.push({
    name: `ماژول‌های lib (${files.length} فایل)`,
    expected: 'همه import',
    actual: problems === 0 ? 'همه سالم' : `${problems} خطا`,
    pass: problems === 0,
  });
  return problems;
}

/**
 * قاعدهٔ D2: هیچ `fetch(` خارج از lib/http.mjs.
 * @param {Array<{name: string, expected: string, actual: string, pass: boolean}>} rows
 * @returns {number}
 */
function checkNoRawFetch(rows) {
  /** @type {string[]} */
  const offenders = [];
  for (const relative of ['lib', 'lib/adapters', 'scripts']) {
    const dir = path.join(P.studio, relative);
    if (!fs.existsSync(dir)) continue;
    for (const file of fs.readdirSync(dir)) {
      if (!file.endsWith('.mjs')) continue;
      if (relative === 'lib' && file === 'http.mjs') continue;
      const full = path.join(dir, file);
      const text = fs.readFileSync(full, 'utf8');
      if (text.includes(FETCH_MOCK_MARKER)) continue;
      if (/\bfetch\s*\(/.test(text)) offenders.push(`${relative}/${file}`);
    }
  }
  rows.push({
    name: 'هیچ fetch( خارج از lib/http.mjs',
    expected: 'هیچ',
    actual: offenders.length === 0 ? 'هیچ' : offenders.join(', '),
    pass: offenders.length === 0,
  });
  return offenders.length;
}

/**
 * اسکریپت‌هایی که اسناد نام برده‌اند و وجود ندارند.
 * @returns {Array<{script: string, docs: string[]}>}
 */
export function missingDocumentedScripts() {
  const docsDir = P.docs;
  /** @type {Map<string, Set<string>>} */
  const seen = new Map();
  /** @param {string} file */
  const scan = (file) => {
    const text = fs.readFileSync(file, 'utf8');
    const regex = /scripts[\\/]([a-z0-9][a-z0-9-]*)\.mjs/g;
    for (const match of text.matchAll(regex)) {
      const name = match[1];
      if (!seen.has(name)) seen.set(name, new Set());
      seen.get(name).add(path.basename(file));
    }
  };
  if (fs.existsSync(docsDir)) {
    for (const file of fs.readdirSync(docsDir)) {
      if (file.endsWith('.md')) scan(path.join(docsDir, file));
    }
    const research = path.join(docsDir, 'research');
    if (fs.existsSync(research)) {
      for (const file of fs.readdirSync(research)) {
        if (file.endsWith('.md')) scan(path.join(research, file));
      }
    }
  }
  const existing = new Set(
    fs
      .readdirSync(P.scripts)
      .filter((name) => name.endsWith('.mjs'))
      .map((name) => name.replace(/\.mjs$/, '')),
  );
  return [...seen.entries()]
    .filter(([name]) => !existing.has(name))
    .map(([script, docs]) => ({ script, docs: [...docs].sort() }))
    .sort((a, b) => a.script.localeCompare(b.script));
}

/**
 * @returns {Promise<number>}
 */
async function main() {
  const args = parseArgv(process.argv.slice(2), { flags: ['docs'] });
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`آرگومان ناشناس: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  /** @type {Array<{name: string, expected: string, actual: string, pass: boolean}>} */
  const rows = [];

  process.stdout.write('تست قرارداد\n');
  head('۱) گردش‌کارهای n8n');
  const wf = checkWorkflows(rows);
  head('۲) آداپتورها');
  const ad = await checkAdapters(rows);
  head('۳) پیکربندی');
  const cfg = checkConfig(rows);
  head('۴) آداپتورهای اعلام‌شده');
  const declared = checkDeclaredAdapters(rows);
  head('۵) ماژول‌های lib');
  const lib = checkLibImports(rows);
  head('۶) قاعدهٔ D2 (fetch)');
  const raw = checkNoRawFetch(rows);

  // ---- جدول ----
  head('نتیجه');
  for (const [index, row] of rows.entries()) {
    const mark = row.pass ? '✅' : '❌';
    process.stdout.write(
      `${mark} ${String(index + 1).padStart(2, ' ')} ${row.name}\n     انتظار: ${row.expected}   |   واقعی: ${row.actual}\n`,
    );
  }

  const failed = rows.filter((row) => !row.pass);
  process.stdout.write('\n');
  const summary = `قرارداد: ${rows.length - failed.length} از ${rows.length} بررسی گذشت.`;
  if (failed.length === 0) ok(summary);
  else bad(summary);
  warn(`آمار داخلی: گردش‌کار ${wf}، آداپتور ${ad}، پیکربندی ${cfg}، اداپتور گم‌شده ${declared}، lib ${lib}، fetch خام ${raw}`);

  const missing = missingDocumentedScripts();
  head('اسکریپت‌های مستندشده که ساخته نشده‌اند');
  info(`تعداد: ${missing.length}`);
  if (args.flags.has('docs')) {
    process.stdout.write('\n| اسکریپت | در کدام سندها |\n|---|---|\n');
    for (const item of missing) {
      process.stdout.write(`| \`scripts/${item.script}.mjs\` | ${item.docs.join(', ')} |\n`);
    }
    process.stdout.write('\n');
  } else {
    info('برای جدول کامل: --docs');
  }

  return finish(failed.length === 0 ? EXIT_CODES.ok : EXIT_CODES.usage, {
    ok: failed.length === 0,
    rows,
    missingDocumented: missing,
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
