/**
 * @file _fixture.mjs — ساخت یک کپی موقتِ ابزار برای تست‌های خوداثبات.
 *
 * چرا: `prove-killswitch`، `prove-dryrun` و `smoke` نباید به
 * `content/calendar.json` واقعی دست بزنند و نباید هیچ فایل واقعی را عوض
 * کنند. پس یک ریشهٔ موقت می‌سازند: config کپی می‌شود، یک پست ساختگی
 * می‌نشیند، و انتشار روی همان اجرا می‌شود.
 *
 * محل: همیشه زیر `os.tmpdir()`. هرگز داخل مخزن.
 * پاک‌سازی: به‌طور پیش‌فرض پوشه می‌ماند و مسیرش چاپ می‌شود. با `--cleanup`
 * همان پوشهٔ موقتِ خودمان پاک می‌شود — با دو محافظ: پیشوند نام و داخل tmp.
 */

import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { randomBytes } from 'node:crypto';

import { P, pathsFor } from './_script.mjs';

/** پیشوندی که فقط پوشه‌های خودِ این تست‌ها را می‌شناسد. */
export const FIXTURE_PREFIX = 'morvariz-social-studio-fixture-';

/** چهار متن تمیز برای تست: بدون عدد، بدون ادعا، با اسکریپت درست هر زبان. */
export const FIXTURE_TEXTS = Object.freeze({
  fa: 'راهنمای کوتاه برای انتخاب رنگ روکش در جلسهٔ مشاوره با بیمار و ثبت دقیق همان انتخاب در پروندهٔ کار.',
  en: 'A short guide to choosing the crown shade during the consultation visit and recording that choice in the case file.',
  ar: 'دليل قصير لاختيار لون التاج في جلسة الاستشارة وتسجيل هذا الاختيار في ملف الحالة بشكل دقيق.',
  de: 'Ein kurzer Leitfaden zur Farbwahl der Krone im Beratungsgespräch und zur genauen Dokumentation im Fallblatt.',
});

/** حساب‌های ساختگی: شناسه‌های غیررازِ تست، هیچ توکنی این‌جا نیست. */
const FIXTURE_ACCOUNTS = Object.freeze({
  'linkedin-personal': { enabled: true, locale: 'fa', accountId: 'urn:li:person:fx-person-1' },
  'linkedin-company': { enabled: true, locale: 'en', accountId: 'urn:li:organization:fx-org-1' },
  instagram: { enabled: true, locale: 'fa', accountId: 'fx-ig-account-1' },
  'telegram-channel': { enabled: true, locale: 'fa', accountId: '@fx_channel' },
  'facebook-page': { enabled: true, locale: 'en', pageId: 'fx-page-1' },
  x: { enabled: true, locale: 'en', accountId: 'fx-x-1' },
});

/**
 * @param {{label: string}} input
 * @returns {{root: string, paths: ReturnType<typeof pathsFor>, cleanup: (force?: boolean) => boolean}}
 */
export function makeFixtureDir(input) {
  const root = path.join(
    os.tmpdir(),
    `${FIXTURE_PREFIX}${input.label}-${process.pid}-${randomBytes(3).toString('hex')}`,
  );
  fs.mkdirSync(path.join(root, 'config'), { recursive: true });
  fs.mkdirSync(path.join(root, 'content'), { recursive: true });
  fs.mkdirSync(path.join(root, 'runtime'), { recursive: true });

  const paths = pathsFor(root);

  /**
   * پاک‌کردن فقط پوشهٔ موقتی که خودمان ساختیم.
   * @param {boolean} [force]
   * @returns {boolean}
   */
  const cleanup = (force = false) => {
    if (!force) return false;
    const base = path.basename(root);
    if (!base.startsWith(FIXTURE_PREFIX)) return false;
    const relative = path.relative(path.resolve(os.tmpdir()), path.resolve(root));
    if (relative.startsWith('..') || path.isAbsolute(relative)) return false;
    fs.rmSync(root, { recursive: true, force: true });
    return true;
  };

  return { root, paths, cleanup };
}

/**
 * کپی config واقعی در fixture؛ هر فایل نبود، رد می‌شود.
 * @param {string} root
 * @returns {string[]} فایل‌های کپی‌شده
 */
export function copyConfig(root) {
  const target = path.join(root, 'config');
  const copied = [];
  for (const name of fs.readdirSync(P.config)) {
    if (!name.endsWith('.json')) continue;
    if (name === 'accounts.json') continue; // حساب واقعی هرگز کپی نمی‌شود.
    fs.copyFileSync(path.join(P.config, name), path.join(target, name));
    copied.push(name);
  }
  return copied;
}

/**
 * حساب‌های ساختگی را می‌نویسد (بدون راز).
 * @param {string} root
 */
export function writeFixtureAccounts(root) {
  const doc = {
    version: 1,
    noteFa: 'حساب‌های ساختگی تست. هیچ راز واقعی این‌جا نیست.',
    accounts: FIXTURE_ACCOUNTS,
    runtime: { timezone: 'Asia/Tehran', defaultLocale: 'fa', dryRun: true, logLevel: 'info' },
  };
  fs.writeFileSync(
    path.join(root, 'config', 'accounts.json'),
    `${JSON.stringify(doc, null, 2)}\n`,
    'utf8',
  );
}

/**
 * یک پست کامل و معتبر برای تست.
 *
 * @param {{
 *   id?: string, state?: string, targets?: string[],
 *   locales?: string[], withPayload?: boolean, contentType?: string,
 *   scheduledAt?: string,
 * }} [input]
 * @returns {Record<string, any>}
 */
export function makeFixturePost(input = {}) {
  const id = input.id ?? 'fx-post-1';
  const targets = input.targets ?? ['linkedin-personal', 'instagram', 'telegram-channel'];
  const locales = input.locales ?? ['fa', 'en', 'ar', 'de'];
  const withPayload = input.withPayload !== false;
  const at = input.scheduledAt ?? new Date(Date.now() + 3600000).toISOString();

  /** @type {Record<string, {text: string, hashtags: string[], altText: string}>} */
  const texts = {};
  for (const locale of locales) {
    texts[locale] = { text: FIXTURE_TEXTS[locale] ?? FIXTURE_TEXTS.fa, hashtags: [], altText: '' };
  }

  /** @type {Record<string, string[]>} */
  const localeByPlatform = {};
  for (const target of targets) {
    localeByPlatform[target] = [target === 'linkedin-company' ? 'en' : 'fa'];
  }

  /** @type {Record<string, any>} */
  const post = {
    id,
    state: input.state ?? 'approved',
    kind: 'single',
    ...(input.contentType ? { contentType: input.contentType } : {}),
    targets,
    locales,
    localeByPlatform,
    scheduledAt: at,
    texts,
    assets: [],
    createdAt: new Date(Date.now() - 60000).toISOString(),
  };

  if (withPayload) {
    post.payload = {
      v: 1,
      postId: id,
      targets: targets.map((platformId) => {
        const account = FIXTURE_ACCOUNTS[platformId] ?? {};
        const locale = localeByPlatform[platformId][0];
        return {
          platformId,
          locale,
          text: texts[locale].text,
          hashtags: [],
          link: null,
          firstComment: null,
          media: [],
          accountIdentity: account.accountId ?? account.pageId ?? '',
        };
      }),
    };
  }

  return post;
}

/**
 * ساخت کامل fixture: config کپی‌شده + حساب ساختگی + تقویم + DRY_RUN.
 *
 * @param {{
 *   label: string, post?: Record<string, any>, posts?: Array<Record<string, any>>,
 *   dryRun?: boolean,
 * }} input
 * @returns {{root: string, paths: ReturnType<typeof pathsFor>, cleanup: (force?: boolean) => boolean, calendarFile: string}}
 */
export function createFixture(input) {
  const fixture = makeFixtureDir({ label: input.label });
  copyConfig(fixture.root);
  writeFixtureAccounts(fixture.root);

  const posts = input.posts ?? [input.post ?? makeFixturePost()];
  const calendar = {
    schemaVersion: 3,
    updatedAt: new Date().toISOString(),
    posts,
  };
  fs.writeFileSync(fixture.paths.calendar, `${JSON.stringify(calendar, null, 2)}\n`, 'utf8');

  if (input.dryRun !== false) {
    fs.writeFileSync(path.join(fixture.paths.runtime, 'DRY_RUN'), 'DRY_RUN — fixture\r\n', 'utf8');
  }

  return { ...fixture, calendarFile: fixture.paths.calendar };
}

/**
 * خواندن تقویم fixture.
 * @param {string} calendarFile
 * @returns {Record<string, any>}
 */
export function readFixtureCalendar(calendarFile) {
  return JSON.parse(fs.readFileSync(calendarFile, 'utf8'));
}
