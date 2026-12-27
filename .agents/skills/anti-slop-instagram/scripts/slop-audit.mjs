#!/usr/bin/env node
/**
 * Deterministic anti-slop scanner for Morvariz Social Studio drafts and plain text.
 * It does NOT detect AI authorship and does not replace human editing or validate.mjs.
 *
 * Usage:
 *   node .agents/skills/anti-slop-instagram/scripts/slop-audit.mjs --file <draft.json|text.md> [--locale fa] [--json]
 *
 * Exit codes: 0 no errors (warnings allowed), 1 errors found, 2 usage/read error.
 */
import fs from 'node:fs';
import path from 'node:path';

const HELP = `slop-audit — بازرسی متنی ضد-اسلاپ برای پیش‌نویس‌های Morvariz

استفاده:
  node .agents/skills/anti-slop-instagram/scripts/slop-audit.mjs --file <path> [--locale fa] [--json]
  --help, -h

ورودی می‌تواند یک پیش‌نویس JSON (با texts[locale].text) یا یک فایل متنی ساده باشد.
خروجی: 0 بدون خطا | 1 خطای اسلاپ | 2 خطای استفاده/خواندن فایل
`;

function parseArgs(argv) {
  const out = { file: '', locale: '', json: false, help: false, unknown: [] };
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === '--help' || arg === '-h') out.help = true;
    else if (arg === '--json') out.json = true;
    else if (arg === '--file') out.file = String(argv[++i] ?? '');
    else if (arg.startsWith('--file=')) out.file = arg.slice(7);
    else if (arg === '--locale') out.locale = String(argv[++i] ?? '');
    else if (arg.startsWith('--locale=')) out.locale = arg.slice(9);
    else out.unknown.push(arg);
  }
  return out;
}

const WORD_PATTERNS = [
  // Persian marketing / AI filler
  { locale: 'fa', re: /راهکار\s*(?:جامع|یکپارچه|هوشمند|دیجیتال)/gu, code: 'SLOP_FA_SOLUTION' },
  { locale: 'fa', re: /تجربه(?:‌|\s)?(?:ی\s*)?(?:بی[‌\s-]?نظیر|متفاوت|منحصربه[‌\s-]?فرد|یکپارچه)/gu, code: 'SLOP_FA_EXPERIENCE' },
  { locale: 'fa', re: /(?:در\s+دنیای\s+امروز|در\s+عصر\s+(?:دیجیتال|فناوری)|امروزه\s+که)/gu, code: 'SLOP_FA_ERA' },
  { locale: 'fa', re: /(?:نه\s+فقط|نه\s+تنها)[^.!؟\n]{0,45}(?:بلکه|در\s+واقع)/gu, code: 'SLOP_FA_NOT_ONLY' },
  { locale: 'fa', re: /(?:تصور\s+کنید|حقیقت\s+این\s+است|بگذارید\s+روشن\s+کنم|نکته\s+اینجاست\s+که)/gu, code: 'SLOP_FA_TEASER' },
  { locale: 'fa', re: /(?:در\s+نهایت|به\s+طور\s+خلاصه|به\s+طور\s+کلی|در\s+یک\s+کلام)[،:]/gu, code: 'SLOP_FA_WRAPPER' },
  { locale: 'fa', re: /(?:متحول|انقلابی|بی[‌\s-]?نظیر|منحصربه[‌\s-]?فرد|گامی\s+مؤثر|نقش\s+مؤثری|چشمگیر(?:ی|ی)?\s+در|بهینه[‌\s-]?سازی\s+کامل)/gu, code: 'SLOP_FA_HYPE' },
  { locale: 'fa', re: /(?:کاملاً?\s+طبیعی\s+است|به\s+راحتی\s+می\s+توانید|بدون\s+هیچ\s+دغدغه)/gu, code: 'SLOP_FA_REASSURANCE' },
  { locale: 'fa', re: /(?:بیایید\s+صادق\s+باشیم|راستش\s+را\s+بخواهی|نظر\s+داغ|بگذارید\s+برویم\s+سراغ|برویم\s+سراغ\s+اصل\s+مطلب)/gu, code: 'SLOP_FA_RUNUP' },
  { locale: 'fa', re: /(?:نکتهٔ\s+اصلی\s+اینجاست|مسئلهٔ\s+اصلی\s+این\s+است|در\s+اصل\s+موضوع|قلب\s+ماجرا|چیزی\s+که\s+واقعاً\s+مهم\s+است)/gu, code: 'SLOP_FA_PROFOUND' },
  { locale: 'fa', re: /(?:من\s+نمی‌گویم|شاید\s+فکر\s+کنید|خیلی‌ها\s+فکر\s+می‌کنند|بعضی‌ها\s+می‌گویند)(?=[^.!؟\n]{0,55}(?:اما|ولی|در\s+واقع))/gu, code: 'SLOP_FA_STRAWMAN' },
  { locale: 'fa', re: /(?:نتیجه\s*[؟?]\s*(?:این\s+است|چیست|این‌که)|چرا\s*[؟?]\s*(?:چون|برای\s+اینکه|به\s+دلیل))/gu, code: 'SLOP_FA_QA' },
  { locale: 'fa', re: /(?:در\s+خلاصه[،:]|جمع‌بندی[،:]|حرف\s+آخر[،:]|نکتهٔ\s+آخر[،:]|درس\s+مهم[،:])/gu, code: 'SLOP_FA_SUMMARY' },
  { locale: 'fa', re: /(?:کارشناسان\s+می‌گویند|پژوهش‌ها\s+نشان\s+می‌دهند|تحقیقات\s+نشان\s+می‌دهد|بررسی‌ها\s+نشان\s+می‌دهد|بر\s+اساس\s+مطالعات)/gu, code: 'SLOP_FA_VAGUE_AUTHORITY' },
  { locale: 'fa', re: /(?:موافقید\s*[؟?]|نظرت\s+چیست\s*[؟?]|اگر\s+موافقی\s+(?:بازنشر|ذخیره)|کامنت\s+بگذار\s+تا|برای\s+دیدن\s+بیشتر\s+فالو)/gu, code: 'SLOP_FA_ENGAGEMENT_BAIT' },
  // English AI / marketing filler
  { locale: 'en', re: /\b(?:delv(?:e|ing)|leverag(?:e|ing)|seamless(?:ly)?|robust|comprehensive|revolutionar(?:y|ize|izing)|unlock(?:ing)?|empower(?:ing|ed)?|elevat(?:e|ing)|streamlin(?:e|ing)|game[- ]changer|world[- ]class|best[- ]in[- ]class|cutting[- ]edge|state[- ]of[- ]the[- ]art)\b/giu, code: 'SLOP_EN_HYPE' },
  { locale: 'en', re: /\b(?:in today'?s (?:fast-paced|digital|ever-evolving)|it'?s worth noting|in conclusion|in summary|at the end of the day|here'?s the truth|let'?s dive in|buckle up)\b/giu, code: 'SLOP_EN_CLICHE' },
  { locale: 'en', re: /\b(?:not just|not only)\b[^.!?\n]{0,50}\b(?:but|it'?s)\b/giu, code: 'SLOP_EN_NOT_ONLY' },
  { locale: 'en', re: /\b(?:imagine|picture this)\b[^.!?\n]{0,30}/giu, code: 'SLOP_EN_IMAGINE' },
  { locale: 'en', re: /\b(?:let that sink in|read that again|let'?s be honest|real talk|hot take|unpopular opinion|let'?s dive in|let'?s break (?:this|it) down|here'?s the thing|here'?s what you need to know)\b/giu, code: 'SLOP_EN_RUNUP' },
  { locale: 'en', re: /\b(?:the real question is|at its core|what really matters|the deeper (?:issue|problem|question)|the heart of the matter|is the new [a-z]+)\b/giu, code: 'SLOP_EN_PROFOUND' },
  { locale: 'en', re: /\b(?:i'?m not saying|to be clear|don'?t get me wrong|some (?:might|will|would) (?:say|argue)|you might think)\b/giu, code: 'SLOP_EN_STRAWMAN' },
  { locale: 'en', re: /(?:^|[.!?]\s)(?:the (?:result|catch|problem|lesson|takeaway|truth|answer|reason))\?\s/giu, code: 'SLOP_EN_QA' },
  { locale: 'en', re: /\b(?:in summary|in conclusion|tl;?dr|key takeaways?|the bottom line|bottom line:|final thoughts?|to sum (?:it )?up)\b/giu, code: 'SLOP_EN_SUMMARY' },
  { locale: 'en', re: /\b(?:experts? (?:argue|agree|say|suggest|warn)|studies (?:show|suggest|have shown)|research (?:shows|suggests|indicates)|industry (?:reports|leaders|experts) (?:say|suggest)|observers have)\b/giu, code: 'SLOP_EN_VAGUE_AUTHORITY' },
  { locale: 'en', re: /\b(?:agree\?|thoughts\?|what'?s your take\?|repost (?:this )?if|share (?:this )?if|comment [a-z0-9]+ (?:and|&) i'?ll|follow (?:me )?for more|drop a [a-z]+)\b/giu, code: 'SLOP_EN_ENGAGEMENT_BAIT' },
  { locale: 'en', re: /\b(?:i hope this helps|certainly!|of course!|great question|as an ai\b|as a language model|you'?re absolutely right|would you like me to|let me know if you(?:'?d like| need| want))\b/giu, code: 'SLOP_EN_CHATBOT_RESIDUE' },
  // German
  { locale: 'de', re: /\b(?:nahtlos(?:e|er|es)?|revolution(?:är|äre|ieren)|bahnbrechend\w*|ganzheitlich\w*|zukunftssicher\w*)\b/giu, code: 'SLOP_DE_HYPE' },
  { locale: 'de', re: /\b(?:in der heutigen (?:schnelllebigen|digitalen) Welt|nicht nur\b[^.!?\n]{0,40}\bsondern auch|es ist wichtig zu betonen|hand aufs herz|ehrlich gesagt|das ergebnis\?|zusammengefasst|fazit:)\b/giu, code: 'SLOP_DE_CLICHE' },
  // Arabic
  { locale: 'ar', re: /(?:حلول\s+شاملة|منصة\s+شاملة|تجربة\s+(?:فريدة|متكاملة|سلسة|استثنائية)|في عالم اليوم|في عصر\s+(?:التكنولوجيا|الرقمنة))/gu, code: 'SLOP_AR_HYPE' },
  { locale: 'ar', re: /(?:ليس\s+فقط|ليس\s+مجرد)[^.!؟\n]{0,45}(?:بل|وإنما)/gu, code: 'SLOP_AR_NOT_ONLY' },
  { locale: 'ar', re: /(?:في الختام|خلاصة القول|والجدير بالذكر|تجدر الإشارة إلى|في عالم اليوم|فلنكن صادقين|لنكن صريحين|النتيجة؟)/gu, code: 'SLOP_AR_WRAPPER' },
];

const ABSOLUTE_FA_EN = /\b(?:always|never)\b|(?:همیشه|هرگز|تمامی|قطعاً)/giu;
const FAKE_STAT = /(?:\b\d+(?:\.\d+)?\s*(?:%|percent)\b|[\d۰-۹]+\s*(?:٪|درصد))/giu;
const EMOJI = /[\u{1F300}-\u{1FAFF}\u{2600}-\u{27BF}]/gu;

function countWords(text) {
  const clean = String(text ?? '').replace(/[#*_`>]/g, ' ');
  const latin = (clean.match(/[A-Za-z0-9\u00C0-\u024F]+/g) ?? []).length;
  const persian = (clean.match(/[\u0600-\u06FF]+/g) ?? []).length;
  return latin + persian;
}

function splitSentences(text) {
  return String(text ?? '')
    .split(/[.!?؟]+|\n+/)
    .map((s) => s.trim())
    .filter((s) => s.length > 0);
}

function auditText(text, locale, field, findings) {
  const push = (severity, code, message, sample = '') => findings.push({ severity, code, locale, field, message, sample: String(sample).slice(0, 80) });
  const value = String(text ?? '');
  const words = countWords(value);
  const wordCount = Math.max(words, 1);

  for (const rule of WORD_PATTERNS) {
    if (rule.locale !== locale) continue;
    for (const m of value.matchAll(rule.re)) push('error', rule.code, `عبارت کلیشه‌ای/اسلاپ: «${m[0]}»`, m[0]);
  }

  const emDashes = (value.match(/—|–/g) ?? []).length;
  const dashLimit = Math.max(1, Math.ceil(words / 500));
  if (emDashes > dashLimit) push('warn', 'PUNCT_EM_DASH', `${emDashes} خط تیره (—/–) برای ${words} کلمه؛ سقف پیشنهادی ${dashLimit}`, '—');

  const exclamations = (value.match(/[!！]/g) ?? []).length;
  if (exclamations > 1) push('warn', 'PUNCT_EXCLAMATION', `${exclamations} علامت تعجب؛ لحن را آرام‌تر کن`, '!');

  const emojis = value.match(EMOJI) ?? [];
  if (emojis.length > 2) push('warn', 'EMOJI_OVERUSE', `${emojis.length} ایموجی در متن`, emojis.join(''));
  if (/^\s*(?:✅|🔥|🚀|👉|💡|⚡|📌)\s*/mu.test(value)) push('error', 'EMOJI_BULLET', 'ایموجی به‌جای گلولهٔ فهرست', 'emoji bullet');

  const lines = value.split(/\r?\n/).map((l) => l.trim()).filter(Boolean);
  if (lines.length >= 3) {
    const bulletish = lines.filter((l) => /^(?:[-*•✅🔥🚀👉💡]|\d+[.)]|[۰-۹]+[.)])\s*/u.test(l)).length;
    if (bulletish / lines.length > 0.72 && lines.length > 4) push('warn', 'LIST_HEAVY', 'متن بیشتر فهرست است تا روایت؛ بخشی را به جمله تبدیل کن', `${bulletish}/${lines.length}`);
  }

  const sentences = splitSentences(value);
  if (locale === 'fa') {
    for (const m of value.matchAll(/؛[^.!؟\n]{0,60}(?:اما|ولی|در حالی که)/gu)) {
      push('warn', 'ANTITHESIS_SEMICOLON', 'تقابل نقطه‌ویرگولی (الگوی staged contrast فارسی)', m[0].slice(0, 60));
    }
  }
  let sameStart = 0;
  for (let i = 1; i < sentences.length; i += 1) {
    const a = sentences[i - 1].split(/\s+/)[0] ?? '';
    const b = sentences[i].split(/\s+/)[0] ?? '';
    if (a && a === b) sameStart += 1;
  }
  if (sameStart >= 3) push('warn', 'REPEATED_OPENER', 'چند جمله با یک واژه شروع می‌شوند', `${sameStart} تکرار`);

  if (lines.length >= 6) {
    const shortLines = lines.filter((l) => countWords(l) <= 12).length;
    if (shortLines / lines.length >= 0.72) push('warn', 'BROETRY_LINES', 'اکثر خط‌ها کوتاه و تک‌جمله‌ای‌اند (الگوی broetry)؛ چند خط را به بند متصل تبدیل کن', `${shortLines}/${lines.length}`);
  }

  let shortRun = 0;
  let maxShortRun = 0;
  for (const s of sentences) {
    const w = countWords(s);
    if (w > 0 && w <= 4) maxShortRun = Math.max(maxShortRun, ++shortRun);
    else shortRun = 0;
  }
  if (maxShortRun >= 4) push('warn', 'STACCATO_RUN', 'چهار جملهٔ کوتاه پشت سر هم؛ ریتم را بشکن', `${maxShortRun} جمله`);

  for (const m of value.matchAll(ABSOLUTE_FA_EN)) push('warn', 'ABSOLUTE_LANGUAGE', `واژهٔ مطلق: «${m[0]}» (در guardrails هم حساس است)`, m[0]);
  for (const m of value.matchAll(FAKE_STAT)) push('error', 'UNSOURCED_STAT', `ادعای عددی/درصدی بدون منبع: «${m[0]}»`, m[0]);

  if (words < 12) push('warn', 'TOO_SHORT', `فقط ${words} کلمه؛ قلاب و ارزش کافی دارد؟`);
  void wordCount;
}

const args = parseArgs(process.argv.slice(2));
if (args.help) {
  process.stdout.write(HELP);
  process.exit(0);
}
if (args.unknown.length > 0 || !args.file) {
  process.stderr.write(`[X] پارامتر نامعتبر: ${args.unknown.join(' ') || '--file لازم است'}\n\n${HELP}`);
  process.exit(2);
}

const filePath = path.resolve(process.cwd(), args.file);
if (!fs.existsSync(filePath)) {
  process.stderr.write(`[X] فایل پیدا نشد: ${filePath}\n`);
  process.exit(2);
}

/** @type {Array<{severity: string, code: string, locale: string, field: string, message: string, sample: string}>} */
const findings = [];
const raw = fs.readFileSync(filePath, 'utf8');
let scanned = [];
if (filePath.toLowerCase().endsWith('.json')) {
  let doc;
  try {
    doc = JSON.parse(raw);
  } catch (error) {
    process.stderr.write(`[X] JSON خوانده نشد: ${error.message}\n`);
    process.exit(2);
  }
  const texts = doc?.texts ?? doc?.post?.texts;
  if (!texts || typeof texts !== 'object') {
    process.stderr.write('[X] متن‌ها در JSON پیدا نشد (texts).\n');
    process.exit(2);
  }
  const locales = args.locale ? [args.locale] : Object.keys(texts);
  for (const locale of locales) {
    const entry = texts[locale];
    if (!entry) continue;
    const text = typeof entry === 'string' ? entry : String(entry.text ?? '');
    scanned.push({ locale, field: `texts.${locale}.text`, text });
    if (typeof entry === 'object' && entry) {
      const tags = Array.isArray(entry.hashtags) ? entry.hashtags.map(String) : [];
      if (tags.length > 4) findings.push({ severity: tags.length > 8 ? 'error' : 'warn', code: 'HASHTAG_STACK', locale, field: `texts.${locale}.hashtags`, message: `${tags.length} هشتگ؛ سقف سبک خانه ۳ و سقف مجاز ۸ است`, sample: tags.slice(0, 3).join(' ') });
      if (tags.length > 0 && text.includes(tags[0])) findings.push({ severity: 'warn', code: 'HASHTAG_IN_BODY', locale, field: `texts.${locale}.text`, message: 'هشتگ داخل متن اصلی آمده؛ بگذار فقط انتهای کپشن بماند', sample: tags[0] });
      if (typeof entry.altText === 'string' && entry.altText.trim()) scanned.push({ locale, field: `texts.${locale}.altText`, text: entry.altText });
    }
  }
} else {
  scanned.push({ locale: args.locale || 'fa', field: 'text', text: raw });
}

for (const item of scanned) {
  if (item.field.endsWith('.altText')) {
    // Alt text: scan hype/stat only; skip rhythm warnings meant for captions.
    const local = [];
    for (const rule of WORD_PATTERNS) {
      if (rule.locale !== item.locale) continue;
      for (const m of item.text.matchAll(rule.re)) local.push({ severity: 'warn', code: rule.code, locale: item.locale, field: item.field, message: `در altText: «${m[0]}»`, sample: m[0] });
    }
    for (const m of item.text.matchAll(FAKE_STAT)) local.push({ severity: 'error', code: 'UNSOURCED_STAT', locale: item.locale, field: item.field, message: `ادعای عددی در altText: «${m[0]}»`, sample: m[0] });
    findings.push(...local);
  } else {
    auditText(item.text, item.locale, item.field, findings);
  }
}

const errors = findings.filter((f) => f.severity === 'error');
const warnings = findings.filter((f) => f.severity === 'warn');
const status = errors.length > 0 ? 'FAIL' : 'PASS';
if (args.json) {
  process.stdout.write(`${JSON.stringify({ ok: errors.length === 0, status, file: filePath, scanned: scanned.length, errors, warnings }, null, 2)}\n`);
} else {
  const label = path.basename(filePath);
  if (errors.length === 0 && warnings.length === 0) {
    process.stdout.write(`[OK] slop-audit «${label}»: هیچ یافته‌ای نبود (${scanned.length} بخش).\n`);
  } else {
    process.stdout.write(`=== slop-audit «${label}» — ${status} ===\n`);
    for (const f of [...errors, ...warnings]) {
      process.stdout.write(`${f.severity === 'error' ? '[X]' : '[!]'} ${f.code} (${f.locale} · ${f.field}): ${f.message}${f.sample ? ` — «${f.sample}»` : ''}\n`);
    }
    process.stdout.write(`خطا: ${errors.length} | هشدار: ${warnings.length}\n`);
  }
}
process.exit(errors.length > 0 ? 1 : 0);
