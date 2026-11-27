/**
 * @file validate-config.mjs — بازبینی ساختاری پیکربندی.
 *
 * چرا: اگر platforms.json یا guardrails.json یک فیلد را جا بیندازد، خرابی
 * در مرحلهٔ انتشار معلوم می‌شود، نه قبل از آن. این اسکریپت همان اول می‌گوید.
 *
 * آنچه چک می‌شود:
 *   - config/platforms.json  (سخت‌گیرانه)
 *   - config/guardrails.json (سخت‌گیرانه)
 *   - config/calendar-policy.json و config/accounts.example.json (فقط هشدار)
 *
 * اجرا:
 *   node tools\social-studio\scripts\validate-config.mjs
 *   node tools\social-studio\scripts\validate-config.mjs --verbose
 *
 * کد خروج: 0 سالم، 1 خطا.
 * وابستگی خارجی: هیچ.
 */

import {
  P,
  bad,
  catchAll,
  caution,
  createReport,
  exists,
  fail,
  finish,
  head,
  info,
  isMain,
  parseArgs,
  pass,
  readJsonSafe,
} from './_cli.mjs';
import path from 'node:path';

/** نوع‌های پلتفرم که آداپتورش شناخته می‌شود (ARCHITECTURE §۵.۱). */
const KINDS = new Set([
  'linkedin',
  'meta',
  'x',
  'youtube',
  'tiktok',
  'telegram',
  'pinterest',
  'threads',
  'aparat',
  'bale',
  'eitaa',
]);

/** چهار زبانی که BRIEF اجباری کرده است. */
const LOCALES = ['fa', 'en', 'ar', 'de'];

/** فیلدهای اجباری supports (mentions اختیاری است). */
const SUPPORTS_KEYS = ['text', 'image', 'carousel', 'video', 'link'];

/** پوشش‌دهندهٔ فهرست ایرادها برای یک فایل. */
function collector() {
  /** @type {string[]} */
  const problems = [];
  return {
    problems,
    /** @param {boolean} condition @param {string} message */
    must(condition, message) {
      if (!condition) problems.push(message);
      return condition;
    },
    /** @param {unknown} value @returns {value is Record<string, any>} */
    isObject(value) {
      return Boolean(value) && typeof value === 'object' && !Array.isArray(value);
    },
    /** @param {unknown} value @returns {boolean} */
    isText(value) {
      return typeof value === 'string' && value.trim() !== '';
    },
    /** @param {unknown} value @returns {boolean} */
    isBool(value) {
      return typeof value === 'boolean';
    },
    /** @param {unknown} value @returns {boolean} */
    isCount(value) {
      return typeof value === 'number' && Number.isFinite(value) && value >= 0;
    },
  };
}

/**
 * بررسی می‌کند که یک رشتهٔ regex واقعاً کامپایل می‌شود.
 * @param {string} pattern
 * @param {string} flags
 * @returns {string|null} پیام خطا یا null
 */
function regexError(pattern, flags) {
  if (/[^dgimsuvy]/.test(flags)) return `پرچم نامعتبر: ${flags}`;
  try {
    new RegExp(pattern, flags.replace(/[gy]/g, ''));
    return null;
  } catch (error) {
    return error.message;
  }
}

/**
 * @param {{problems: string[]}} c
 * @param {string} label
 * @param {any[]} list
 * @param {boolean} requireReason
 */
function checkPatternList(c, label, list, requireReason) {
  const codes = new Set();
  for (const [index, item] of list.entries()) {
    const where = `${label}[${index}]`;
    if (!c.isObject(item)) {
      c.must(false, `${where}: باید شیء باشد.`);
      continue;
    }
    const code = item.code;
    c.must(c.isText(code), `${where}: کلید code لازم است.`);
    c.must(/^[A-Z][A-Z0-9_]*$/.test(String(code ?? '')), `${where}: code باید مثل E_SOMETHING باشد (حروف بزرگ و _).`);
    if (c.isText(code)) {
      c.must(!codes.has(code), `${where}: code تکراری «${code}».`);
      codes.add(code);
    }
    c.must(c.isText(item.pattern), `${where} (${code}): کلید pattern لازم است.`);
    if (c.isText(item.pattern)) {
      const flags = c.isText(item.flags) ? item.flags : 'u';
      const error = regexError(item.pattern, flags);
      c.must(error === null, `${where} (${code}): الگوی regex کامپایل نمی‌شود — ${error}`);
    }
    if (requireReason) {
      c.must(c.isText(item.reasonFa), `${where} (${code}): دلیل فارسی (reasonFa) لازم است تا مالک بفهمد چرا.`);
    } else if ('reasonFa' in item) {
      c.must(c.isText(item.reasonFa), `${where} (${code}): reasonFa باید متن غیرخالی باشد.`);
    }
  }
}

/**
 * چک platforms.json.
 * @param {any} value
 */
function validatePlatforms(value) {
  const c = collector();
  if (!c.isObject(value)) {
    c.must(false, 'ریشه باید یک شیء باشد.');
    return c.problems;
  }
  c.must(typeof value.version === 'number', 'کلید version باید عدد باشد.');
  c.must(c.isObject(value.defaults), 'کلید defaults باید شیء باشد.');
  if (c.isObject(value.defaults)) {
    c.must(
      value.defaults.requiresApproval === true,
      'defaults.requiresApproval باید true باشد — هیچ انتشار بدون تأیید مجاز نیست.',
    );
    c.must(
      value.defaults.dryRun === true,
      'defaults.dryRun باید true باشد — حالت تمرین پیش‌فرض است.',
    );
  }
  if (!c.must(Array.isArray(value.platforms) && value.platforms.length > 0, 'platforms باید آرایهٔ غیرخالی باشد.')) {
    return c.problems;
  }

  const ids = new Set();
  for (const [index, platform] of value.platforms.entries()) {
    const where = `platforms[${index}]`;
    if (!c.isObject(platform)) {
      c.must(false, `${where}: باید شیء باشد.`);
      continue;
    }
    const id = String(platform.id ?? '');
    if (c.must(c.isText(platform.id), `${where}: کلید id لازم است.`)) {
      c.must(/^[a-z0-9][a-z0-9-]*$/.test(id), `${where}: id باید با حروف کوچک و خط تیره باشد («${id}»).`);
      c.must(!ids.has(id), `${where}: id تکراری «${id}».`);
      ids.add(id);
    }
    const label = id || where;
    c.must(KINDS.has(String(platform.kind)), `${label}: kind ناشناخته «${platform.kind}».`);
    c.must(platform.tier === 1 || platform.tier === 2, `${label}: tier باید ۱ یا ۲ باشد.`);
    c.must(c.isBool(platform.enabled), `${label}: enabled باید true/false باشد.`);
    c.must(c.isText(platform.labelFa), `${label}: labelFa لازم است (نام فارسی برای مالک).`);
    c.must(c.isText(platform.labelEn), `${label}: labelEn لازم است.`);

    if (c.must(Array.isArray(platform.targets) && platform.targets.length > 0, `${label}: targets باید آرایهٔ غیرخالی باشد.`)) {
      const seen = new Set();
      for (const target of platform.targets) {
        const ok = c.must(c.isText(target), `${label}: هر target باید رشتهٔ غیرخالی باشد.`);
        if (ok) {
          c.must(!seen.has(target), `${label}: target تکراری «${target}».`);
          seen.add(target);
        }
      }
    }

    if (c.must(c.isObject(platform.supports), `${label}: supports باید شیء باشد.`)) {
      for (const key of SUPPORTS_KEYS) {
        c.must(c.isBool(platform.supports[key]), `${label}: supports.${key} باید true/false باشد.`);
      }
      if ('mentions' in platform.supports) {
        c.must(c.isBool(platform.supports.mentions), `${label}: supports.mentions باید true/false باشد.`);
      }
    }

    if (c.must(c.isObject(platform.limits), `${label}: limits باید شیء باشد.`)) {
      c.must(
        typeof platform.limits.chars === 'number' && platform.limits.chars > 0,
        `${label}: limits.chars باید عدد مثبت باشد.`,
      );
      for (const key of ['mediaCount', 'mediaMax', 'videoSeconds', 'hashtagMax', 'hashtagsMax', 'minWidthPx']) {
        if (key in platform.limits) {
          c.must(c.isCount(platform.limits[key]), `${label}: limits.${key} باید عدد نامنفی باشد.`);
        }
      }
      if ('aspectRatios' in platform.limits) {
        c.must(
          Array.isArray(platform.limits.aspectRatios) &&
            platform.limits.aspectRatios.every((ratio) => /^\d+:\d+$/.test(String(ratio))),
          `${label}: limits.aspectRatios باید آرایه‌ای مثل "1:1" باشد.`,
        );
      }
    }

    if (c.must(c.isObject(platform.caps), `${label}: caps باید شیء باشد.`)) {
      c.must(c.isCount(platform.caps.perDay), `${label}: caps.perDay باید عدد نامنفی باشد.`);
      c.must(c.isCount(platform.caps.perWeek), `${label}: caps.perWeek باید عدد نامنفی باشد.`);
    }

    c.must(
      platform.requiresApproval === true,
      `${label}: requiresApproval باید true باشد — هر انتشار باید تأیید مالک داشته باشد.`,
    );

    c.must(
      c.isText(platform.adapter) && String(platform.adapter).endsWith('.mjs'),
      `${label}: adapter باید مسیر یک فایل .mjs باشد.`,
    );

    if (c.must(Array.isArray(platform.secretsEnv), `${label}: secretsEnv باید آرایه باشد (حتی خالی).`)) {
      for (const secret of platform.secretsEnv) {
        c.must(
          /^[A-Z][A-Z0-9_]*$/.test(String(secret)),
          `${label}: نام راز «${secret}» باید مثل LINKEDIN_TOKEN باشد.`,
        );
      }
      if (platform.enabled === true) {
        c.must(platform.secretsEnv.length > 0, `${label}: پلتفرم فعال باید دست‌کم یک متغیر راز داشته باشد.`);
      }
    }
  }
  return c.problems;
}

/**
 * چک guardrails.json.
 * @param {any} value
 */
function validateGuardrails(value) {
  const c = collector();
  if (!c.isObject(value)) {
    c.must(false, 'ریشه باید یک شیء باشد.');
    return c.problems;
  }
  c.must(typeof value.version === 'number', 'کلید version باید عدد باشد.');

  if (c.must(Array.isArray(value.forbiddenPatterns) && value.forbiddenPatterns.length > 0, 'forbiddenPatterns باید آرایهٔ غیرخالی باشد.')) {
    checkPatternList(c, 'forbiddenPatterns', value.forbiddenPatterns, true);
  }
  if ('claimPatterns' in value) {
    if (c.must(Array.isArray(value.claimPatterns), 'claimPatterns باید آرایه باشد.')) {
      checkPatternList(c, 'claimPatterns', value.claimPatterns, false);
    }
  }

  for (const key of ['bannedWordsFa', 'bannedWordsEn', 'bannedWordsAr', 'bannedWordsDe']) {
    if (!(key in value)) continue;
    if (c.must(Array.isArray(value[key]), `${key} باید آرایهٔ رشته باشد.`)) {
      for (const word of value[key]) {
        c.must(c.isText(word), `${key}: هر عضو باید رشتهٔ غیرخالی باشد.`);
      }
    }
  }

  if (c.must(Array.isArray(value.requiredLocales), 'requiredLocales باید آرایه باشد.')) {
    for (const locale of LOCALES) {
      c.must(value.requiredLocales.includes(locale), `requiredLocales باید «${locale}» را داشته باشد (BRIEF).`);
    }
  }

  if (c.must(c.isObject(value.localeRules), 'localeRules باید شیء باشد.')) {
    for (const locale of LOCALES) {
      const rule = value.localeRules[locale];
      if (!c.must(c.isObject(rule), `localeRules.${locale}: قاعدهٔ زبان لازم است.`)) continue;
      const wanted = locale === 'fa' || locale === 'ar' ? 'rtl' : 'ltr';
      c.must(rule.direction === wanted, `localeRules.${locale}: direction باید «${wanted}» باشد.`);
      c.must(c.isText(rule.scriptPattern), `localeRules.${locale}: scriptPattern لازم است.`);
      if (c.isText(rule.scriptPattern)) {
        const error = regexError(rule.scriptPattern, 'u');
        c.must(error === null, `localeRules.${locale}: scriptPattern کامپایل نمی‌شود — ${error}`);
      }
      if (rule.forbiddenScriptPattern) {
        const error = regexError(String(rule.forbiddenScriptPattern), 'u');
        c.must(error === null, `localeRules.${locale}: forbiddenScriptPattern کامپایل نمی‌شود — ${error}`);
      }
      c.must(
        typeof rule.minScriptRatio === 'number' && rule.minScriptRatio > 0 && rule.minScriptRatio <= 1,
        `localeRules.${locale}: minScriptRatio باید بین ۰ و ۱ باشد.`,
      );
      c.must(
        rule.letterSpacingZero === (wanted === 'rtl'),
        `localeRules.${locale}: letterSpacingZero باید برای ${wanted} ${wanted === 'rtl' ? 'true' : 'false'} باشد.`,
      );
    }
  }

  if (c.must(c.isObject(value.pricePolicy), 'pricePolicy باید شیء باشد.')) {
    c.must(c.isText(value.pricePolicy.source), 'pricePolicy.source لازم است (قیمت فقط از کاتالوگ).');
    c.must(
      value.pricePolicy.allowFreeTextPrice === false,
      'pricePolicy.allowFreeTextPrice باید false باشد — عدد قیمت در متن ممنوع است.',
    );
    if (value.pricePolicy.freeTextPattern) {
      const error = regexError(String(value.pricePolicy.freeTextPattern), 'u');
      c.must(error === null, `pricePolicy.freeTextPattern کامپایل نمی‌شود — ${error}`);
    }
  }

  c.must(
    Number.isInteger(value.maxClaimsPerPost) && value.maxClaimsPerPost >= 0,
    'maxClaimsPerPost باید عدد صحیح نامنفی باشد.',
  );
  c.must(
    Number.isInteger(value.disclaimerMinChars) && value.disclaimerMinChars >= 0,
    'disclaimerMinChars باید عدد صحیح نامنفی باشد.',
  );
  c.must(c.isBool(value.requireAltTextForMedia), 'requireAltTextForMedia باید true/false باشد.');
  return c.problems;
}

/**
 * چک‌های کم‌اهمیت‌تر: اگر ایراد داشتند فقط هشدار می‌دهیم.
 * @param {any} value
 * @returns {string[]}
 */
function loosePolicyProblems(value) {
  const c = collector();
  if (!c.isObject(value)) {
    c.must(false, 'ریشه باید شیء باشد.');
    return c.problems;
  }
  c.must(typeof value.version === 'number', 'version باید عدد باشد.');
  c.must(c.isText(value.timezone), 'timezone لازم است.');
  c.must(c.isObject(value.approval), 'approval لازم است (snoozeMinutes و expireHours).');
  if (c.isObject(value.approval)) {
    c.must(c.isCount(value.approval.snoozeMinutes), 'approval.snoozeMinutes باید عدد نامنفی باشد.');
    c.must(c.isCount(value.approval.expireHours), 'approval.expireHours باید عدد نامنفی باشد.');
  }
  return c.problems;
}

/**
 * @param {any} value
 * @returns {string[]}
 */
function looseAccountsProblems(value) {
  const c = collector();
  if (!c.isObject(value)) {
    c.must(false, 'ریشه باید شیء باشد.');
    return c.problems;
  }
  // ساختار می‌تواند آرایه یا شیء با کلید platformId باشد؛ هر دو پذیرفته است.
  const accounts = Array.isArray(value.accounts)
    ? value.accounts
    : c.isObject(value.accounts)
      ? Object.entries(value.accounts).map(([key, item]) =>
          c.isObject(item) ? { platformId: key, ...item } : { platformId: key },
        )
      : null;
  c.must(accounts !== null, 'accounts باید آرایه یا شیء باشد.');
  if (accounts) {
    for (const [index, account] of accounts.entries()) {
      if (!c.isObject(account)) {
        c.must(false, `accounts[${index}]: باید شیء باشد.`);
        continue;
      }
      c.must(c.isText(account.platformId ?? account.id), `accounts[${index}]: platformId لازم است.`);
    }
  }
  return c.problems;
}

/**
 * نتیجهٔ یک فایل را چاپ می‌کند.
 * @param {{errors:number, warnings:number, checks:number}} report
 * @param {string} label
 * @param {string} file
 * @param {boolean} required
 * @param {((value: any) => string[]) | null} validator
 * @param {boolean} verbose
 */
function runFile(report, label, file, required, validator, verbose) {
  head(label);
  if (!exists(file)) {
    // «missing» یعنی فایل نیست؛ کرش نمی‌کنیم، فقط صریح می‌گوییم.
    const message = `missing — فایل وجود ندارد: ${path.basename(file)}`;
    if (required) fail(report, message);
    else caution(report, message);
    return;
  }
  const parsed = readJsonSafe(file);
  if (!parsed.ok) {
    fail(report, `${path.basename(file)} — ${parsed.error}`);
    return;
  }
  if (!validator) {
    pass(report, `${path.basename(file)} سالم است (JSON معتبر).`);
    return;
  }
  const problems = validator(parsed.value);
  if (problems.length === 0) {
    pass(report, `${path.basename(file)} با قرارداد می‌خواند.`);
    return;
  }
  const shown = verbose ? problems : problems.slice(0, 12);
  for (const problem of shown) bad(problem);
  if (shown.length < problems.length) {
    info(`... و ${problems.length - shown.length} ایراد دیگر. برای دیدن همه: --verbose`);
  }
  fail(report, `${path.basename(file)}: ${problems.length} ایراد ساختاری.`);
}

/**
 * چک اصلی.
 * @returns {Promise<number>}
 */
async function main() {
  const { flags } = parseArgs(process.argv);
  const verbose = flags.verbose === true;
  const report = createReport();

  process.stdout.write('Social Studio — بازبینی پیکربندی\n');
  info(`پوشهٔ پیکربندی: ${P.config}`);

  runFile(report, '۱) config/platforms.json', path.join(P.config, 'platforms.json'), true, validatePlatforms, verbose);
  runFile(report, '۲) config/guardrails.json', path.join(P.config, 'guardrails.json'), true, validateGuardrails, verbose);
  runFile(report, '۳) config/calendar-policy.json', path.join(P.config, 'calendar-policy.json'), false, loosePolicyProblems, verbose);
  runFile(report, '۴) config/accounts.example.json', path.join(P.config, 'accounts.example.json'), false, looseAccountsProblems, verbose);

  // راز واقعی هرگز داخل مخزن نمی‌ماند؛ فقط فایل نمونه مجاز است.
  const leaked = path.join(P.config, 'accounts.json');
  if (exists(leaked)) {
    caution(report, 'فایل config/accounts.json وجود دارد. اگر راز واقعی داخلش است، نباید در مخزن بماند.');
  }

  const code = finish(report, 'بازبینی پیکربندی');
  if (code !== 0) {
    info('فایل‌های config را مالک پیکربندی نگه می‌دارد؛ ایرادها را به او بده، خودت دستی عوض نکن.');
  }
  return code;
}

// تابع bad بالاتر import شده است.
if (isMain(import.meta.url)) {
  catchAll(main)();
}

export { main };
