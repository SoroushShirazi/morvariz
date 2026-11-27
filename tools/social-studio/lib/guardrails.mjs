/**
 * @file guardrails.mjs — قواعد برند، به شکل قابل اجرا.
 *
 * هر قاعده از config/guardrails.json خوانده می‌شود و همین‌جا یک تابع دارد.
 * خروجی همیشه یک شکل است: { ok, violations: [{ code, reasonFa, field }] }
 * دلیل فارسی هر نقض همراه خودش می‌آید تا گزارش به مالک قابل خواندن باشد.
 */

import { readFile } from 'node:fs/promises';

/** فیلدهایی از متن که قاعده‌ها رویشان اجرا می‌شوند. */
const PUBLIC_TEXT_FIELDS = ['text', 'title', 'subtitle', 'cta', 'altText', 'hashtags'];

/**
 * خواندن فایل قواعد.
 * @param {string} file مسیر config/guardrails.json
 * @returns {Promise<Record<string, any>>}
 */
export async function loadGuardrails(file) {
  const raw = await readFile(file, 'utf8');
  const parsed = JSON.parse(raw);
  if (!parsed || typeof parsed !== 'object') throw new Error('guardrails.json ساختار شیء ندارد.');
  if (!Array.isArray(parsed.forbiddenPatterns)) throw new Error('guardrails.forbiddenPatterns آرایه نیست.');
  return parsed;
}

/**
 * ورودی متن پست را یکدست می‌کند.
 * دو شکل پشتیبانی می‌شود تا خروجی گردشکارهای دیگر هم خوانده شود:
 *   texts[locale] = { text, hashtags, altText }   (شکل این ابزار)
 *   text[locale]  = "..."  + hashtags/altText در ریشهٔ پست (شکل گردشکار)
 * @param {Record<string, any>} post
 * @returns {Array<{locale: string, text: string, hashtags: string[], altText: string, cta: string}>}
 */
export function normalizeTexts(post) {
  const result = [];
  const texts = post?.texts ?? post?.text;
  if (!texts || typeof texts !== 'object') return result;

  const rootTags = post?.hashtags;
  const rootAlt = post?.altText;

  /**
   * هشتگ‌های ریشه: آرایه، یا نقشهٔ لوکیل به آرایه.
   * @param {string} locale
   * @returns {string[]}
   */
  const tagsFor = (locale) => {
    if (Array.isArray(rootTags)) return rootTags.map(String);
    if (rootTags && typeof rootTags === 'object' && Array.isArray(rootTags[locale])) {
      return rootTags[locale].map(String);
    }
    return [];
  };

  /**
   * متن جانشین ریشه: رشته یا نقشهٔ لوکیل به رشته.
   * @param {string} locale
   * @returns {string}
   */
  const altFor = (locale) => {
    if (typeof rootAlt === 'string') return rootAlt;
    if (rootAlt && typeof rootAlt === 'object' && typeof rootAlt[locale] === 'string') return rootAlt[locale];
    return '';
  };

  for (const [locale, value] of Object.entries(texts)) {
    if (typeof value === 'string') {
      result.push({ locale, text: value, hashtags: tagsFor(locale), altText: altFor(locale), cta: '' });
      continue;
    }
    if (value && typeof value === 'object') {
      result.push({
        locale,
        text: typeof value.text === 'string' ? value.text : '',
        hashtags: Array.isArray(value.hashtags) ? value.hashtags.map(String) : tagsFor(locale),
        altText: typeof value.altText === 'string' && value.altText.trim() ? value.altText : altFor(locale),
        cta: typeof value.cta === 'string' ? value.cta : '',
      });
    }
  }
  return result;
}

/**
 * همهٔ قطعه‌های متنی قابل بررسی، با نام فیلد.
 * @param {Record<string, any>} post
 * @returns {Array<{locale: string, field: string, value: string}>}
 */
function collectTextUnits(post) {
  const units = [];
  for (const entry of normalizeTexts(post)) {
    if (entry.text.trim()) units.push({ locale: entry.locale, field: `texts.${entry.locale}.text`, value: entry.text });
    if (entry.cta.trim()) units.push({ locale: entry.locale, field: `texts.${entry.locale}.cta`, value: entry.cta });
    if (entry.altText.trim()) {
      units.push({ locale: entry.locale, field: `texts.${entry.locale}.altText`, value: entry.altText });
    }
    for (const tag of entry.hashtags) {
      units.push({ locale: entry.locale, field: `texts.${entry.locale}.hashtags`, value: tag });
    }
  }
  return units;
}

/**
 * رجیستری الگوها؛ هر الگو یک بار ساخته می‌شود.
 * @param {string} pattern
 * @param {string} [flags]
 * @returns {RegExp}
 */
function compile(pattern, flags = 'giu') {
  try {
    return new RegExp(pattern, flags);
  } catch (error) {
    throw new Error(`الگوی نامعتبر در guardrails: ${pattern} (${error.message})`);
  }
}

/**
 * شمارش تطبیق‌های یک الگو در متن.
 * @param {string} value
 * @param {RegExp} regex
 * @returns {string[]} نمونه‌ها، حداکثر ۳ مورد
 */
function matches(value, regex) {
  const found = [];
  // الگوی global با match همهٔ تطبیق‌ها را می‌دهد و lastIndex را نگه نمی‌دارد.
  const all = value.match(regex) ?? [];
  for (const item of all) {
    if (found.length >= 3) break;
    found.push(item);
  }
  return found;
}

/**
 * نگه‌داشتن یک نقض، با حذف تکرارهای هم‌کد در همان فیلد.
 * @param {Array<Record<string, any>>} violations
 * @param {Set<string>} seen
 * @param {{code: string, reasonFa: string, field: string, locale?: string, platformId?: string, sample?: string[], count?: number}} violation
 */
function pushViolation(violations, seen, violation) {
  const key = [violation.code, violation.field, violation.locale ?? '', violation.platformId ?? ''].join('|');
  if (seen.has(key)) return;
  seen.add(key);
  violations.push(violation);
}

/**
 * خواندن مقدار تودرتو با مسیر نقطه‌ای؛ <locale> با لوکیل عوض می‌شود.
 * @param {Record<string, any>} object
 * @param {string} path
 * @param {string} locale
 * @returns {unknown}
 */
function getByPath(object, path, locale) {
  const parts = path.replaceAll('<locale>', locale).split('.');
  let cursor = object;
  for (const part of parts) {
    if (cursor == null || typeof cursor !== 'object') return undefined;
    cursor = cursor[part];
  }
  return cursor;
}

/**
 * نسبت حروف یک خط به کل حروف متن.
 * @param {string} value
 * @param {RegExp} scriptRegex
 * @returns {number}
 */
function scriptRatio(value, scriptRegex) {
  const letters = value.match(/\p{L}/gu) ?? [];
  if (letters.length === 0) return 0;
  const scriptLetters = value.match(scriptRegex) ?? [];
  return scriptLetters.length / letters.length;
}

/**
 * پیدا کردن پلتفرم با شناسه.
 * @param {Array<Record<string, any>>|Record<string, any>} platforms
 * @param {string} id
 * @returns {Record<string, any> | undefined}
 */
function findPlatform(platforms, id) {
  if (Array.isArray(platforms)) return platforms.find((item) => item?.id === id);
  return platforms?.[id];
}

/**
 * تبدیل ارقام فارسی/عربی به لاتین (G03/G04).
 * @param {string} text
 * @returns {string}
 */
function normalizeDigits(text) {
  const fa = '۰۱۲۳۴۵۶۷۸۹';
  const ar = '٠١٢٣٤٥٦٧٨٩';
  return String(text).replace(/[۰-۹٠-٩]/g, (digit) => {
    const faIndex = fa.indexOf(digit);
    if (faIndex >= 0) return String(faIndex);
    return String(ar.indexOf(digit));
  });
}

/**
 * استخراج عدد از یک قطعهٔ متنی؛ جداکنندهٔ هزارگان حذف، اعشار حفظ.
 * @param {string} text
 * @returns {number | null}
 */
function parseAmount(text) {
  const cleaned = normalizeDigits(text)
    .replace(/٬/g, ',')
    .replace(/[^\d.,]/g, '')
    .replace(/,/g, '');
  if (!cleaned) return null;
  const value = Number(cleaned);
  return Number.isFinite(value) ? value : null;
}

/**
 * فرار دادن یک رشته برای استفاده داخل regex.
 * @param {string} value
 * @returns {string}
 */
function escapeRegex(value) {
  return String(value).replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

/**
 * بررسی کامل یک پست در برابر قواعد برند.
}

/**
 * نسبت حروف لاتین به کل حروف، بعد از کنار گذاشتن واژه‌های مجاز برند/فنی.
 * @param {string} text
 * @param {string[]} allowed
 * @returns {number}
 */
function latinRatio(text, allowed) {
  let stripped = text;
  for (const token of allowed ?? []) {
    const word = String(token ?? '').trim();
    if (!word) continue;
    stripped = stripped.replace(
      new RegExp(`(?<![\\p{L}\\p{N}])${escapeRegex(word)}(?![\\p{L}\\p{N}])`, 'giu'),
      ' ',
    );
  }
  const letters = stripped.match(/\p{L}/gu) ?? [];
  if (letters.length === 0) return 0;
  const latin = stripped.match(/[A-Za-z]/g) ?? [];
  return latin.length / letters.length;
}

/**
 * آیا این عدد در facts.json تأییدشده و تازه است؟ (G04)
 * @param {number} value
 * @param {Array<Record<string, any>>} facts
 * @param {number} maxAgeDays
 * @param {Date} now
 * @returns {boolean}
 */
function factVerified(value, facts, maxAgeDays, now) {
  const maxAgeMs = maxAgeDays * 24 * 60 * 60 * 1000;
  return (facts ?? []).some((fact) => {
    if (Number(fact?.value) !== value) return false;
    const verifiedAt = Date.parse(String(fact?.verifiedAt ?? ''));
    if (!Number.isFinite(verifiedAt)) return false;
    return now.getTime() - verifiedAt <= maxAgeMs && verifiedAt <= now.getTime() + 24 * 60 * 60 * 1000;
  });
}

/**
 * هشتگ را برای مقایسه یکدست می‌کند.
 * @param {string} tag
 * @returns {string}
 */
function normalizeTag(tag) {
  return String(tag).trim().replace(/^#/, '').toLowerCase();
}

/**
 * بررسی کامل یک پست در برابر قواعد برند.
 *
 * @param {Record<string, any>} post پست از calendar.json یا drafts/
 * @param {Record<string, any>} guardrails محتوای config/guardrails.json
 * @param {Array<Record<string, any>>|Record<string, any>} [platforms] فهرست یا نقشهٔ پلتفرم‌ها
 * @param {{brand?: Record<string, any>, facts?: Record<string, any>, catalog?: Record<string, any>, now?: Date}} [resources]
 * @returns {{ok: boolean, violations: Array<{code: string, reasonFa: string, field: string, locale?: string, platformId?: string, sample?: string[], count?: number}>}}
 */
export function checkPost(post, guardrails, platforms = [], resources = {}) {
  /** @type {Array<Record<string, any>>} */
  const violations = [];
  const seen = new Set();
  const brand = resources.brand ?? {};
  const factList = Array.isArray(resources.facts?.facts) ? resources.facts.facts : [];
  const products = Array.isArray(resources.catalog?.products) ? resources.catalog.products : [];
  const now = resources.now instanceof Date ? resources.now : new Date();

  if (!post || typeof post !== 'object') {
    return {
      ok: false,
      violations: [{ code: 'POST_MISSING', reasonFa: 'پستی برای بررسی وجود ندارد.', field: 'post' }],
    };
  }

  const units = collectTextUnits(post);
  const localeEntries = normalizeTexts(post);
  const postLocales = Array.isArray(post.locales) && post.locales.length > 0
    ? post.locales.map(String)
    : localeEntries.map((entry) => entry.locale);

  // ۱) الگوهای ممنوع: آمار، تضمین، گواهی، جایزه، حمله به رقیب، ادعای بالینی،
  //    فوریت ساختگی، ادعای هوش مصنوعی بالینی، قیمت آزاد، صفت برتر.
  for (const rule of guardrails.forbiddenPatterns ?? []) {
    if (!rule?.pattern || !rule?.code) continue;
    const regex = compile(rule.pattern, rule.flags ?? 'giu');
    for (const unit of units) {
      const found = matches(unit.value, regex);
      if (found.length === 0) continue;
      pushViolation(violations, seen, {
        code: rule.code,
        reasonFa: rule.reasonFa ?? 'این عبارت طبق قواعد برند مجاز نیست.',
        field: unit.field,
        locale: unit.locale,
        sample: found,
        count: found.length,
      });
    }
  }

  // ۲) G03 — قیمت بدون منبع: عدد پول فقط اگر با catalog.json بخواند،
  //    یا پست productId شناخته‌شده داشته باشد. ادعای «رایگان/تخفیف» هم قیمت است.
  const price = guardrails.pricePolicy ?? {};
  const decimalsByCurrency = price.currencyDecimals ?? {};
  const currencyWords = Object.entries(price.currencyWords ?? {}).sort((a, b) => b[0].length - a[0].length);
  const knownProductId = post?.productId
    ? products.some((product) => String(product?.id) === String(post.productId))
    : false;

  for (const unit of units) {
    if (price.freeTextPattern) {
      const priceRegex = compile(price.freeTextPattern, 'gu');
      const found = matches(unit.value, priceRegex);
      if (found.length > 0 && !knownProductId) {
        const blocked = [];
        for (const sample of found) {
          const currency = currencyWords.find(([word]) => sample.includes(word));
          const currencyCode = currency ? currency[1] : '';
          const amount = parseAmount(sample);
          const decimals = Number(decimalsByCurrency[currencyCode] ?? 0);
          const minor = amount === null ? null : Math.round(amount * 10 ** decimals);
          const matchesCatalog = minor !== null && products.some(
            (product) =>
              String(product?.currency) === currencyCode && Number(product?.priceMinor) === minor,
          );
          if (!matchesCatalog) blocked.push(sample);
        }
        if (blocked.length > 0) {
          pushViolation(violations, seen, {
            code: 'E_PRICE_UNSOURCED',
            reasonFa: price.reasonFa ?? 'قیمت فقط از کاتالوگ می‌آید و در متن نوشته نمی‌شود.',
            field: unit.field,
            locale: unit.locale,
            sample: blocked,
          });
        }
      }
    }

    if (price.freeClaimPattern) {
      const claimRegex = compile(price.freeClaimPattern, 'giu');
      const claims = matches(unit.value, claimRegex);
      if (claims.length > 0) {
        pushViolation(violations, seen, {
          code: 'E_PRICE_UNSOURCED',
          reasonFa: 'ادعای رایگان یا تخفیف بدون قلم کاتالوگ ممنوع است؛ سیستم تخفیف فعالی ندارد.',
          field: unit.field,
          locale: unit.locale,
          sample: claims,
        });
      }
    }
  }

  if (post?.priceRef !== undefined && post?.priceRef !== null) {
    const ref = post.priceRef;
    const valid = ref && typeof ref === 'object' && ref.source === (price.source ?? 'catalog');
    if (!valid) {
      pushViolation(violations, seen, {
        code: 'E_PRICE_UNSOURCED',
        reasonFa: 'ارجاع قیمت باید از کاتالوگ باشد (source=catalog).',
        field: 'priceRef',
      });
    }
  }

  // ۳) چهار لوکیل اجباری: هر پست باید متن هر چهار زبان را داشته باشد.
  const requiredLocales = Array.isArray(guardrails.requiredLocales) ? guardrails.requiredLocales : [];
  for (const locale of requiredLocales) {
    const entry = localeEntries.find((item) => item.locale === locale);
    if (!entry || !entry.text.trim()) {
      pushViolation(violations, seen, {
        code: 'REQUIRED_LOCALE_MISSING',
        reasonFa: `متن لوکیل «${locale}» خالی است؛ هر پست باید هر چهار زبان را داشته باشد.`,
        field: `texts.${locale}.text`,
        locale,
      });
    }
  }

  // ۴) قواعد هر لوکیل: خط، جهت، نسبت حروف، و فاصلهٔ حروف صفر برای فارسی/عربی.
  const localeRules = guardrails.localeRules ?? {};
  for (const entry of localeEntries) {
    const rule = localeRules[entry.locale];
    if (!rule) {
      pushViolation(violations, seen, {
        code: 'LOCALE_RULE_UNKNOWN',
        reasonFa: `برای لوکیل «${entry.locale}» قاعده‌ای تعریف نشده است.`,
        field: `texts.${entry.locale}.text`,
        locale: entry.locale,
      });
      continue;
    }
    const body = entry.text.trim();
    if (!body) continue;

    if (rule.scriptPattern) {
      const scriptRegex = compile(rule.scriptPattern, 'gu');
      const ratio = scriptRatio(body, scriptRegex);
      const min = typeof rule.minScriptRatio === 'number' ? rule.minScriptRatio : 0.3;
      if (ratio < min) {
        pushViolation(violations, seen, {
          code: 'LOCALE_SCRIPT_MISMATCH',
          reasonFa: `متن لوکیل «${entry.locale}» به اندازهٔ کافی با خط مورد انتظار (${rule.scriptName ?? 'نامشخص'}) نوشته نشده است.`,
          field: `texts.${entry.locale}.text`,
          locale: entry.locale,
        });
      }
    }

    if (typeof rule.maxLatinRatio === 'number' && rule.maxLatinRatio >= 0) {
      const ratio = latinRatio(body, brand.latinAllowed ?? []);
      if (ratio > rule.maxLatinRatio) {
        pushViolation(violations, seen, {
          code: 'E_LOCALE_SCRIPT',
          reasonFa: `نسبت حروف لاتین در متن «${entry.locale}» بیش از ${Math.round(rule.maxLatinRatio * 100)}٪ است؛ عبارت انگلیسی باید به متن همان زبان برگردد.`,
          field: `texts.${entry.locale}.text`,
          locale: entry.locale,
        });
      }
    }

    if (rule.forbiddenScriptPattern) {
      const forbiddenRegex = compile(rule.forbiddenScriptPattern, 'gu');
      if (forbiddenRegex.test(body)) {
        pushViolation(violations, seen, {
          code: 'LOCALE_FOREIGN_SCRIPT',
          reasonFa: `در متن «${entry.locale}» حروف خط دیگری آمده؛ این لوکیل باید یکدست بماند.`,
          field: `texts.${entry.locale}.text`,
          locale: entry.locale,
        });
      }
    }

    if (rule.letterSpacingZero) {
      for (const path of guardrails.letterSpacingPaths ?? ['design.letterSpacingEm']) {
        const value = getByPath(post, path, entry.locale);
        const numeric = typeof value === 'number' ? value : value === '0' || value === 'normal' ? 0 : undefined;
        if (numeric !== undefined && numeric !== 0) {
          pushViolation(violations, seen, {
            code: 'LETTER_SPACING_NONZERO',
            reasonFa: 'فاصلهٔ حروف در فارسی و عربی باید صفر بماند؛ مقدار غیرصفر یعنی رابط برای این خط خراب است.',
            field: path.replaceAll('<locale>', entry.locale),
            locale: entry.locale,
          });
        }
      }
    }
  }

  // ۵) واژه‌های ممنوع هر زبان (زیررشته، بدون حساسیت به بزرگی/کوچکی برای لاتین).
  const bannedByLocale = {
    fa: guardrails.bannedWordsFa ?? [],
    en: guardrails.bannedWordsEn ?? [],
    de: guardrails.bannedWordsDe ?? [],
    ar: guardrails.bannedWordsAr ?? [],
  };
  for (const [locale, words] of Object.entries(bannedByLocale)) {
    if (!Array.isArray(words) || words.length === 0) continue;
    const entries = localeEntries.filter((item) => item.locale === locale);
    for (const word of words) {
      const needle = String(word).toLowerCase();
      if (!needle) continue;
      for (const entry of entries) {
        const haystack = `${entry.text}\n${entry.cta}\n${entry.altText}\n${entry.hashtags.join(' ')}`.toLowerCase();
        if (!haystack.includes(needle)) continue;
        pushViolation(violations, seen, {
          code: 'BANNED_WORD',
          reasonFa: `واژهٔ «${word}» در محتوای ${locale} ممنوع است.`,
          field: `texts.${locale}.text`,
          locale,
          sample: [word],
        });
      }
    }
  }

  // ۵.۱) G07 — هشتگ: الگو، تکرار، فهرست ممنوع برند، سقف کلی، و هشتگ فقط‌عددی.
  const brandHashtagMax = Number.isFinite(Number(brand.hashtagMax)) ? Number(brand.hashtagMax) : Infinity;
  const hashtagPattern = brand.hashtagPattern ? compile(String(brand.hashtagPattern), 'u') : null;
  const bannedTags = new Set((brand.bannedHashtags ?? []).map(normalizeTag).filter(Boolean));

  for (const entry of localeEntries) {
    if (entry.hashtags.length > brandHashtagMax) {
      pushViolation(violations, seen, {
        code: 'E_HASHTAG_INVALID',
        reasonFa: `تعداد هشتگ‌های ${entry.locale} از سقف برند (${brandHashtagMax}) بیشتر است.`,
        field: `texts.${entry.locale}.hashtags`,
        locale: entry.locale,
        count: entry.hashtags.length,
      });
    }

    const seenTags = new Set();
    for (const tag of entry.hashtags) {
      const normalized = normalizeTag(tag);
      if (!normalized) continue;
      if (/^\d+$/u.test(normalized)) {
        pushViolation(violations, seen, {
          code: 'E_HASHTAG_INVALID',
          reasonFa: `هشتگ «${tag}» فقط عدد است؛ هشتگ باید واژه باشد.`,
          field: `texts.${entry.locale}.hashtags`,
          locale: entry.locale,
          sample: [tag],
        });
      }
      if (hashtagPattern && !hashtagPattern.test(tag)) {
        pushViolation(violations, seen, {
          code: 'E_HASHTAG_INVALID',
          reasonFa: `هشتگ «${tag}» با الگوی مجاز برند نمی‌خواند (حرف/عدد/زیرخط، ۲ تا ۵۰ کاراکتر).`,
          field: `texts.${entry.locale}.hashtags`,
          locale: entry.locale,
          sample: [tag],
        });
      }
      if (bannedTags.has(normalized)) {
        pushViolation(violations, seen, {
          code: 'E_HASHTAG_INVALID',
          reasonFa: `هشتگ «${tag}» در فهرست ممنوع برند است.`,
          field: `texts.${entry.locale}.hashtags`,
          locale: entry.locale,
          sample: [tag],
        });
      }
      if (seenTags.has(normalized)) {
        pushViolation(violations, seen, {
          code: 'E_HASHTAG_INVALID',
          reasonFa: `هشتگ «${tag}» در همین پست تکرار شده است.`,
          field: `texts.${entry.locale}.hashtags`,
          locale: entry.locale,
          sample: [tag],
        });
      }
      seenTags.add(normalized);
    }
  }

  // ۵.۲) G04 — هر عدد همراه با اسم، فقط اگر در facts.json تأیید تازه داشته باشد.
  const factsPolicy = guardrails.factsPolicy ?? {};
  if (factsPolicy.valuePattern && factsPolicy.nounPattern) {
    const maxAgeDays = Number(factsPolicy.maxAgeDays ?? 180);
    const factRegex = compile(`(${factsPolicy.valuePattern})\\s*(${factsPolicy.nounPattern})`, 'giu');
    for (const entry of localeEntries) {
      for (const match of entry.text.matchAll(factRegex)) {
        const rawValue = parseAmount(match[1]);
        if (rawValue === null) continue;
        if (factVerified(rawValue, factList, maxAgeDays, now)) continue;
        pushViolation(violations, seen, {
          code: 'E_FACT_UNSOURCED',
          reasonFa: factsPolicy.reasonFa ?? 'این عدد در facts.json تأیید نشده است.',
          field: `texts.${entry.locale}.text`,
          locale: entry.locale,
          sample: [match[0].trim()],
        });
      }
    }
  }

  // ۶) دیسکلیمر برای انواع محتوایی که ادعای بصری یا پروندهٔ واقعی دارند.
  const disclaimerTypes = Array.isArray(guardrails.disclaimerRequiredFor) ? guardrails.disclaimerRequiredFor : [];
  if (post.contentType && disclaimerTypes.includes(post.contentType)) {
    const minChars = Number(guardrails.disclaimerMinChars ?? 20);
    for (const locale of postLocales) {
      const text = post.disclaimers?.[locale];
      if (typeof text !== 'string' || text.trim().length < minChars) {
        pushViolation(violations, seen, {
          code: 'DISCLAIMER_MISSING',
          reasonFa: `نوع محتوای «${post.contentType}» به دیسکلیمر نیاز دارد؛ برای ${locale} نوشته نشده است.`,
          field: `disclaimers.${locale}`,
          locale,
        });
      }
    }
  }

  // ۷) سقف ادعا در هر لوکیل: شمارش الگوهای ادعا (درصد، شمارش، قطعیت).
  const maxClaims = Number(guardrails.maxClaimsPerPost ?? 0);
  const claimPatterns = Array.isArray(guardrails.claimPatterns) ? guardrails.claimPatterns : [];
  if (maxClaims >= 0 && claimPatterns.length > 0) {
    for (const entry of localeEntries) {
      let count = 0;
      const samples = [];
      for (const rule of claimPatterns) {
        if (!rule?.pattern) continue;
        const regex = compile(rule.pattern, rule.flags ?? 'giu');
        const found = entry.text.match(regex) ?? [];
        count += found.length;
        if (found.length > 0 && samples.length < 3) samples.push(...found.slice(0, 3 - samples.length));
      }
      if (count > maxClaims) {
        pushViolation(violations, seen, {
          code: 'CLAIM_LIMIT_EXCEEDED',
          reasonFa: `تعداد ادعاهای صریح در لوکیل «${entry.locale}» از سقف ${maxClaims} بیشتر است.`,
          field: `texts.${entry.locale}.text`,
          locale: entry.locale,
          count,
          sample: samples,
        });
      }
    }
  }

  // ۸) پلتفرم هدف باید وجود داشته و روشن باشد؛ پلتفرم خاموش یعنی پست به آنجا نمی‌رود.
  const targets = Array.isArray(post.targets) ? post.targets : [];
  if (targets.length === 0) {
    pushViolation(violations, seen, {
      code: 'TARGETS_EMPTY',
      reasonFa: 'هیچ پلتفرم هدفی تعیین نشده است.',
      field: 'targets',
    });
  }
  for (const id of targets) {
    const platform = findPlatform(platforms, String(id));
    if (!platform) {
      pushViolation(violations, seen, {
        code: 'TARGET_UNKNOWN',
        reasonFa: `پلتفرم «${id}» در config/platforms.json نیست.`,
        field: 'targets',
        platformId: String(id),
      });
      continue;
    }
    if (platform.enabled !== true) {
      pushViolation(violations, seen, {
        code: 'TARGET_DISABLED',
        reasonFa: `پلتفرم «${platform.labelFa ?? id}» خاموش است و پست به آنجا نمی‌رود.`,
        field: 'targets',
        platformId: String(id),
      });
    }
    if (Array.isArray(platform.targets) && platform.targets.length === 0) {
      pushViolation(violations, seen, {
        code: 'TARGET_SLOT_MISSING',
        reasonFa: `پلتفرم «${id}» هیچ شکاف حساب (target) ندارد.`,
        field: 'targets',
        platformId: String(id),
      });
    }
  }

  // ۹) هر دارایی بصری باید متن جانشین داشته باشد.
  if (guardrails.requireAltTextForMedia === true) {
    const assets = Array.isArray(post.assets) ? post.assets : [];
    const hasMedia = assets.some((asset) => asset?.type === 'image' || asset?.type === 'video');
    if (hasMedia) {
      for (const locale of postLocales) {
        const entry = localeEntries.find((item) => item.locale === locale);
        if (!entry || !entry.altText.trim()) {
          pushViolation(violations, seen, {
            code: 'ALT_TEXT_MISSING',
            reasonFa: `پست رسانه دارد؛ متن جانشین برای لوکیل «${locale}» نوشته نشده است.`,
            field: `texts.${locale}.altText`,
            locale,
          });
        }
      }
    }
  }

  return { ok: violations.length === 0, violations };
}

/**
 * فقط نقض‌های مربوط به یک پلتفرم را جدا می‌کند (برای انتشار تکی).
 * @param {Array<Record<string, any>>} violations
 * @param {string} platformId
 * @returns {Array<Record<string, any>>}
 */
export function violationsForPlatform(violations, platformId) {
  return violations.filter((item) => !item.platformId || item.platformId === platformId);
}

/**
 * خلاصهٔ کوتاه فارسی از نقض‌ها برای چاپ در ترمینال.
 * @param {Array<Record<string, any>>} violations
 * @returns {string[]}
 */
export function summarizeViolations(violations) {
  return violations.map((item) => `${item.code} (${item.field}) — ${item.reasonFa}`);
}
