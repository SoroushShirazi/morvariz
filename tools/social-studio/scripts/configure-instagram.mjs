#!/usr/bin/env node
/**
 * Create/update the local (gitignored) `config/accounts.json` Instagram entry
 * from `.env.social`. Only IDs and env-var names are written here; the access
 * token stays in `.env.social` and is read from the environment at publish time.
 *
 * Usage:
 *   node tools/social-studio/scripts/configure-instagram.mjs
 */
import fs from 'node:fs';
import path from 'node:path';
import { P, EXIT_CODES, bad, finish, head, info, ok, parseArgv, applyJsonMode, showHelp } from './_script.mjs';
import { isMain } from './_cli.mjs';
import { loadLocalEnv, LOCAL_ENV_FILE } from './_local-env.mjs';

const HELP = `پیکربندی محلی اینستاگرام — Morvariz Social Studio

استفاده:
  node scripts/configure-instagram.mjs [--json]

این اسکریپت مقادیر زیر را از فایل .env.social در ریشهٔ مخزن می‌خواند:
  IG_BUSINESS_ACCOUNT_ID
  FB_PAGE_ID
  META_APP_ID
  META_APP_SECRET
  META_INSTAGRAM_ACCESS_TOKEN

و فقط شناسه‌ها را در config/accounts.json (gitignored) می‌نویسد.
توکن و Secret در accounts.json نوشته نمی‌شوند؛ فقط نام متغیرهای محیطی ثبت می‌شود.

خروجی: 0 موفق | 1 خطای استفاده | 2 پیکربندی ناقص
`;

function main() {
  const args = parseArgv(process.argv.slice(2), {});
  applyJsonMode(args);
  if (args.flags.has('help')) return showHelp(HELP);
  if (args.unknown.length > 0) {
    bad(`پارامتر ناشناخته: ${args.unknown.join(' ')}`);
    return showHelp(HELP, EXIT_CODES.usage);
  }

  head('پیکربندی اینستاگرام');
  const envLoad = loadLocalEnv();
  if (!envLoad.loaded) {
    bad(`فایل ${LOCAL_ENV_FILE} پیدا نشد. آن را از .env.social.example بساز.`);
    return finish(EXIT_CODES.config, { ok: false, error: 'ENV_FILE_MISSING' });
  }
  info(`فایل محلی خوانده شد: ${path.basename(LOCAL_ENV_FILE)}`);

  const accountId = String(process.env.IG_BUSINESS_ACCOUNT_ID ?? '').trim();
  const pageId = String(process.env.FB_PAGE_ID ?? '').trim();
  const accessToken = String(process.env.META_INSTAGRAM_ACCESS_TOKEN ?? '').trim();
  const appId = String(process.env.META_APP_ID ?? '').trim();
  const appSecret = String(process.env.META_APP_SECRET ?? '').trim();

  const problems = [];
  if (!/^\d{5,}$/.test(accountId)) problems.push('IG_BUSINESS_ACCOUNT_ID باید شناسهٔ عددی Instagram Business Account باشد.');
  if (!/^\d{5,}$/.test(pageId)) problems.push('FB_PAGE_ID باید شناسهٔ عددی Facebook Page باشد.');
  if (accessToken.length < 20) problems.push('META_INSTAGRAM_ACCESS_TOKEN وارد نشده یا خیلی کوتاه است.');
  if (!/^\d{5,}$/.test(appId)) problems.push('META_APP_ID باید شناسهٔ عددی Meta App باشد.');
  if (appSecret.length < 10) problems.push('META_APP_SECRET وارد نشده است.');
  if (problems.length > 0) {
    for (const problem of problems) bad(problem);
    return finish(EXIT_CODES.config, { ok: false, error: 'INCOMPLETE_ENV' });
  }

  const examplePath = path.join(P.config, 'accounts.example.json');
  const accountsPath = path.join(P.config, 'accounts.json');
  /** @type {Record<string, any>} */
  let doc;
  if (fs.existsSync(accountsPath)) {
    try {
      doc = JSON.parse(fs.readFileSync(accountsPath, 'utf8'));
    } catch (error) {
      bad(`config/accounts.json قابل خواندن نیست: ${error.message}`);
      return finish(EXIT_CODES.config, { ok: false, error: 'ACCOUNTS_UNREADABLE' });
    }
  } else {
    try {
      doc = JSON.parse(fs.readFileSync(examplePath, 'utf8'));
    } catch (error) {
      bad(`accounts.example.json قابل خواندن نیست: ${error.message}`);
      return finish(EXIT_CODES.config, { ok: false, error: 'EXAMPLE_UNREADABLE' });
    }
  }
  if (!doc || typeof doc !== 'object' || Array.isArray(doc)) doc = {};
  if (!doc.accounts || typeof doc.accounts !== 'object' || Array.isArray(doc.accounts)) doc.accounts = {};
  if (!doc.runtime || typeof doc.runtime !== 'object' || Array.isArray(doc.runtime)) {
    doc.runtime = { timezone: 'Asia/Tehran', defaultLocale: 'fa', dryRun: true, logLevel: 'info' };
  }
  doc.version = 1;
  doc.accounts.instagram = {
    enabled: true,
    locale: 'fa',
    accountId,
    pageId,
    boardId: null,
    apiBase: 'https://graph.facebook.com',
    apiVersion: 'v23.0',
    secrets: {
      accessTokenEnv: 'META_INSTAGRAM_ACCESS_TOKEN',
      refreshTokenEnv: null,
      clientIdEnv: 'META_APP_ID',
      clientSecretEnv: 'META_APP_SECRET',
    },
    notesFa: 'پیکربندی محلی اینستاگرام؛ توکن در .env.social می‌ماند و این فایل gitignore است.',
  };
  fs.mkdirSync(P.config, { recursive: true });
  fs.writeFileSync(accountsPath, `${JSON.stringify(doc, null, 2)}\n`, 'utf8');

  ok('config/accounts.json به‌روزرسانی شد (gitignored).');
  info('توکن‌ها در accounts.json ذخیره نشدند؛ فقط از .env.social خوانده می‌شوند.');
  info(`Instagram account id: ${accountId} | Page id: ${pageId}`);
  return finish(EXIT_CODES.ok, {
    ok: true,
    accountsFile: accountsPath,
    envFileLoaded: envLoad.loaded,
    platform: 'instagram',
  });
}

if (isMain(import.meta.url)) {
  try {
    process.exitCode = main();
  } catch (error) {
    process.stderr.write(`[X] ${error?.stack ?? error}\n`);
    process.exitCode = EXIT_CODES.config;
  }
}
