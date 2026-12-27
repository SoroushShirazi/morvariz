/* MORVARIZ Creative V4 package builder.
 * Captions from agent docs (docs/creative-v4/10..13) + accuracy replacements (05-accuracy-v4.md).
 * Alt texts generated from scrubbed slide data fields with visual clauses. Identity gate: zero old-series refs. */
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');

const ROOT = path.resolve(__dirname, '..', '..', '..');
const OUT = path.join(ROOT, 'deliverables/MORVARIZ-CREATIVE-V4');
const DOCS = path.join(ROOT, 'docs/creative-v4');
let episodes = require(path.join(ROOT, 'Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs'));
if (episodes.length !== 18) throw new Error(`expected 18, got ${episodes.length}`);

function scrubString(s) {
  return String(s)
    .replace(/des Case Room/gi, 'der Morvariz-Reihe')
    .replace(/dem Case Room/gi, 'der Morvariz-Reihe')
    .replace(/Case Room/gi, 'Morvariz')
    .replace(/CASE ROOM/g, 'Morvariz')
    .replace(/CaseRoom/g, '')
    .replace(/اتاق پرونده\s*•\s*/g, '')
    .replace(/اتاق پرونده/g, '')
    .replace(/•\s*پروندهٔ [۰-۹\d]+/g, '')
    .replace(/پروندهٔ [۰-۹\d]+(?=\s*$)/g, '')
    .replace(/•\s*[۰-۹0-9]{2,3}(?=\s*•|\s*$)/g, '')
    .replace(/^\s*•\s*/g, '')
    .replace(/\s*•\s*$/g, '')
    .replace(/  +/g, ' ')
    .trim()
    .replace(/^[•·.\s]+$/, '');
}
function scrubDeep(v) {
  if (typeof v === 'string') return scrubString(v);
  if (Array.isArray(v)) return v.map(scrubDeep);
  if (v && typeof v === 'object') return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, scrubDeep(x)]));
  return v;
}
episodes = scrubDeep(episodes);
const topicOf = (slug) => slug.replace(/^cr-\d+-/, '');

function extractCaptions(file) {
  const s = fs.readFileSync(file, 'utf8');
  const parts = s.split(/^## /m).slice(1);
  const map = {};
  for (const part of parts) {
    const nl = part.indexOf('\n');
    const heading = nl >= 0 ? part.slice(0, nl) : part;
    const headSeg = heading.split(' - ')[0];
    const m = headSeg.match(/(\d{1,3})/);
    if (!m) continue;
    const num = String(parseInt(m[1], 10)).padStart(3, '0');
    let body = nl >= 0 ? part.slice(nl + 1) : '';
    body = body.split(/\r?\n/).filter((l) => !/case-room-|CR-\d{3}/i.test(l)).join('\n');
    map[num] = body.trim();
  }
  return map;
}
const caps = {
  fa: extractCaptions(path.join(DOCS, '10-copy-fa-v4.md')),
  en: extractCaptions(path.join(DOCS, '11-copy-en-v4.md')),
  ar: extractCaptions(path.join(DOCS, '12-copy-ar-v4.md')),
  de: extractCaptions(path.join(DOCS, '13-copy-de-v4.md')),
};
for (const [loc, m] of Object.entries(caps)) {
  const n = Object.keys(m).length;
  console.log(`captions ${loc}: ${n}`);
  if (n !== 18) throw new Error(`${loc} captions != 18 (${n})`);
}

// Accuracy fixes on captions (exact replacements from 05-accuracy-v4.md; applied when old text present)
const CAP_PAIRS = [
  // 002 EN gate
  ['en', '002', 'The case then stays in a waiting status until the reply arrives, and the answer is stored beside the question with the corrected file. Morvariz holds production release until that response is recorded on the case record.', 'The question stays open on the case record, with a named owner, until the reply arrives; the answer and the corrected file are stored beside it, and the team does not start production on the incomplete file in the meantime.'],
  // 003 gate x4
  ['fa', '003', 'نسخهٔ تأییدشده و مرجع رنگ که روی پرونده باشند، Morvariz اولویت فوری را روی ورودی کامل باز می‌کند.', 'وقتی نسخهٔ تأییدشده و مرجع رنگ روی پرونده باشند، کار فوری با همان ورودی کامل جلو می‌رود؛ فوریت روی پرونده ثبت می‌شود، حدس نه.'],
  ['en', '003', 'Morvariz opens urgent priority only when intake information is complete on the case record.', 'With the approved version and shade reference on the case record, the urgent job moves forward on that complete intake; urgency is recorded on the case, guesses are not.'],
  ['ar', '003', 'في Morvariz لا تُفتح الأولوية العاجلة إلا بعد اكتمال مدخلات ملف الحالة.', 'وفي Morvariz، متى اكتملت المدخلات على ملف الحالة تقدّم العمل العاجل على تلك المدخلات؛ تُسجَّل الاستعجال على الملف، لا التخمين.'],
  ['de', '003', 'In Morvariz rückt ein Eilauftrag erst in die Priorität, wenn die nötigen Angaben in der Fallakte stehen.', 'Sind die freigegebene Version und die Farbreferenz in der Fallakte, läuft der Eilauftrag mit diesen vollständigen Angaben weiter; die Dringlichkeit wird in der Akte vermerkt, nicht die Vermutung.'],
  // 005 conditions
  ['fa', '005', 'ترخیص می‌تواند با هشدار انجام شود، به شرطی که دلیلش نوشته شود و نام تصمیم‌گیرنده هم معلوم باشد.', 'ترخیص مشروط فقط با دلیل روشن، محدودیت‌ها، تصمیم‌گیرندهٔ مجاز (غیر از بازرس) و تاریخ انقضای آینده ثبت می‌شود؛ مورد بحرانی با ترخیص مشروط رد نمی‌شود.'],
  ['en', '005', 'Release with a warning can be recorded openly. The warning stays attached to the decision, the reason is entered on the case record, and the decision maker is named. If a corrective action is required, its owner should be recorded, so the open point remains visible after dispatch.', 'A conditional release is recorded openly only with a reason, restrictions, an authorised decision-maker other than the inspector, and a future expiry — and never for a critical failure. The outcome stays on the case record until that expiry; an open nonconformance or hold still blocks dispatch.'],
  ['ar', '005', 'القرار السليم أن يُسجَّل الإفراج مع التنبيه المفتوح، وأن يبقى سبب القرار واسم صاحبه على ملف الحالة، وأن يُفتح إجراء تصحيحي عند الحاجة ويرتبط بالقرار نفسه.', 'القرار السليم أن يُسجَّل الإفراج المشروط مع التنبيه المفتوح، بسبب ومقيّدات وتاريخ انتهاء مستقبلي واسم صاحب القرار المخوّل، على ألا يكون المورد المفتوح بحرجًا.'],
  ['de', '005', 'Als Freigabe mit Warnung bleibt sie an der Fallakte nachvollziehbar – mit Begründung und mit der entscheidenden Person.', 'Eine bedingte Freigabe bleibt mit Begründung, Einschränkungen, berechtigter entscheidender Person und Ablaufdatum an der Fallakte nachvollziehbar.'],
  // 006 FALSE lifecycle
  ['en', '006', 'A shipment progresses from draft to ready, then to in transit and delivered, with returned or failed attempts entered on the same cycle.', 'A shipment progresses from draft to ready, then handed over to the courier or driver, and finally delivered, with returned or failed attempts entered on the same cycle.'],
  ['ar', '006', 'التسليم دورة كاملة: مسودة، جاهز للإرسال، في الطريق، تم التسليم، مع تسجيل الإرجاع أو تعذّر التسليم عند حدوثهما.', 'التسليم دورة كاملة: مسودة، جاهز للإرسال، سُلِّم إلى الساعي، تم التسليم، مع تسجيل الإرجاع أو تعذّر التسليم عند حدوثهما.'],
  ['de', '006', 'Eine Lieferung ist ein Ablauf mit Stufen: Entwurf, bereit, unterwegs, geliefert – dazu Rücksendung oder Fehlschlag.', 'Eine Lieferung ist ein Ablauf mit Stufen: Entwurf, bereit, an den Fahrer übergeben, geliefert – dazu Rücksendung oder Fehlschlag.'],
  // 007 terms
  ['fa', '007', 'پیش‌بینی نقد هم با ماندهٔ قطعی قاطی شده بود', 'پیش‌بینی دریافت هم با ماندهٔ قطعی قاطی شده بود'],
  ['fa', '007', 'پیش‌بینی نقد بد نیست', 'پیش‌بینی دریافت بد نیست'],
  ['en', '007', 'while a cash forecast has been placed alongside the confirmed balance', 'while a receipts forecast has been placed alongside the confirmed balance'],
  // 009 EN flagging
  ['en', '009', 'Recording the out-of-service status, entering service and calibration dates, and flagging affected case records gives the team a firmer basis to re-plan the day. Morvariz places equipment status and dependent work side by side, with an owner for the return to production.', 'Recording the out-of-service status and entering service and calibration dates, then re-planning the day from the production queue, gives the team a firmer basis. Morvariz shows equipment status, calibration state, and the workcell\'s planned work together, with the expected return recorded on the downtime record.'],
  ['ar', '009', 'في Morvariz تُرى حالة الجهاز وتاريخ الصيانة والمعايرة والأعمال التابعة في صفحة واحدة، فيتضح ما الذي توقف، وما الذي سيتأثر، ومن يتابع إعادة الجهاز إلى خط الإنتاج.', 'في Morvariz تُرى حالة الجهاز وتاريخ الصيانة والمعايرة وأعمال محدودة العمل المخطط لها في صفحة واحدة، مع توقّع العودة مسجلًا على سجل التوقف.'],
  ['de', '009', 'In Morvariz sind Gerätestatus und abhängige Arbeitsplätze gemeinsam sichtbar. So ist erkennbar, was stillsteht und wer die Rückkehr in die Produktion verantwortet.', 'In Morvariz sind Gerätestatus, Wartungs- und Kalibrierdatum und die geplanten Arbeiten des Arbeitsbereichs gemeinsam sichtbar; die erwartete Rückkehr ist im Stillstandsdatensatz vermerkt.'],
  // 011 EN/AR
  ['en', '011', 'Each remake needs a defined cause, the additional time assigned to its stage, the material consumed, and the person who authorised the repeat. A repeated cause can then support a corrective action directed at the source. Morvariz logs rework on the case record in that form, making the true job cost visible in reports.', 'Each remake needs the reason written on the work, the additional time assigned to its stage, and the material consumed. Morvariz logs rework tasks and labour/material entries with the rework flag on the case record, making the true job cost visible in reports.'],
  ['ar', '011', 'سجّل كل إعادة عمل على ملف الحالة مع سبب مصنف بوضوح، والوقت الإضافي على المرحلة نفسها، والمادة المستهلكة من المخزون. وعند تكرار السبب نفسه افتح إجراء تصحيحي الخاص بهذا السبب واربطه بإعادات العمل المسجلة، لتصل إلى أصل المشكلة لا إلى نتيجتها فقط.', 'سجّل كل إعادة عمل على ملف الحالة مع كتابة السبب بوضوح، والوقت الإضافي على المرحلة نفسها، والمادة المستهلكة من المخزون. وإذا تكرّر السبب نفسه فابدأ تحقيقًا منفصلًا في السبب الجذري له، بدل ربطه مباشرة بإجراء تصحيحي.'],
  // 016 EN
  ['en', '016', 'Production can then pause a new change until its approval is entered.', 'A later change then needs a fresh approval tied to its own file version; the earlier approval does not cover it.'],
  // 001 FA caption revert
  ['fa', '001', 'نسخهٔ قبلی هم کنارش می‌ماند تا برگشت به آن، اگر لازم شد، سخت نباشد.', 'نسخهٔ قبلی هم کنارش می‌ماند تا سابقه و علت تغییر معلوم باشد.'],
  ['fa', '002', 'سؤال، پاسخ و اسکن اصلاح‌شده کنار هم روی پرونده می‌مانند؛ Morvariz لازم نمی‌گذارد حدس صبح در پایان کار توضیح داده شود.', 'سؤال، پاسخ و اسکن اصلاح‌شده کنار هم روی پرونده می‌مانند؛ تا پاسخ نیامده، تولید با همان فایل ناقص شروع نمی‌کند.'],
];
let applied = 0;
for (const [loc, num, oldS, newS] of CAP_PAIRS) {
  const c = caps[loc][num];
  if (c && c.includes(oldS)) { caps[loc][num] = c.split(oldS).join(newS); applied += 1; }
}
console.log(`caption accuracy replacements applied: ${applied}`);
// Generic lifecycle/terminology fixes (apply wherever the old phrasing appears)
const CAP_GENERIC = [
  ['en', 'draft, ready, in transit, delivered', 'draft, ready, handed over to the courier, delivered'],
  ['ar', 'جاهز، في الطريق، تم التسليم', 'جاهز، سُلِّم إلى الساعي، تم التسليم'],
  ['de', 'Entwurf, bereit, unterwegs, geliefert', 'Entwurf, bereit, an den Fahrer übergeben, geliefert'],
  ['fa', 'پیش‌بینی نقد', 'پیش‌بینی دریافت'],
  ['en', 'cash forecast', 'receipts forecast'],
  ['de', 'Liquiditätsplanung', 'Einnahmenprognose'],
];
let applied2 = 0;
for (const [loc, oldS, newS] of CAP_GENERIC) {
  for (const num of Object.keys(caps[loc])) {
    if (caps[loc][num].includes(oldS)) { caps[loc][num] = caps[loc][num].split(oldS).join(newS); applied2 += 1; }
  }
}
console.log(`generic caption fixes applied: ${applied2}`);

// Conditional appends
function appendOnce(loc, num, marker, sentence) {
  const c = caps[loc][num];
  if (c && !c.includes(marker)) caps[loc][num] = `${c.trim()}\n\n${sentence}`;
}
appendOnce('en', '006', 'manual reference', 'The tracking reference is a manual reference entered by the operator, not live carrier tracking.');
appendOnce('ar', '006', 'مرجع يدوي', 'رقم التتبع مرجع يدوي يُدخله المشغّل، وليس تتبعًا حيًّا لدى شركة الشحن.');
appendOnce('de', '006', 'manuell erfasste', 'Die Sendungsnummer ist eine manuell erfasste Referenz, keine Live-Sendungsverfolgung des Versanddienstes.');
for (const [loc, marker, sentence] of [
  ['fa', 'علت ریشه‌ای تأییدشده نیست', 'این زنجیره علت ریشه‌ای تأییدشده نیست؛ فقط مسیر اتفاق تا خطا را نشان می‌دهد.'],
  ['en', 'not a verified root cause', 'This chain is not a verified root cause; it only shows how the error unfolded.'],
  ['ar', 'ليست سببًا جذريًا مؤكدًا', 'هذه السلسلة ليست سببًا جذريًا مؤكدًا؛ إنها تُظهر فقط مسار الحادث حتى الخطأ.'],
  ['de', 'keine verifizierte Grundursache', 'Diese Kette ist keine verifizierte Grundursache; sie zeigt nur, wie sich der Fehler entwickelt hat.'],
]) {
  for (let i = 1; i <= 18; i += 1) appendOnce(loc, String(i).padStart(3, '0'), marker, sentence);
}

const HASHTAGS = {
  fa: '#Morvariz #لابراتوار_دندانسازی #دندانسازی_دیجیتال',
  en: '#Morvariz #DentalLab #DigitalDentistry',
  ar: '#Morvariz #DentalLab #طب_الأسنان_الرقمي',
  de: '#Morvariz #DentalLab #DigitaleZahntechnik',
};
const HASHTAGS_006 = {
  en: '#Morvariz #DentalLab #DispatchAndDelivery',
  ar: '#Morvariz #DentalLab #الشحن_والتسليم',
  de: '#Morvariz #DentalLab #VersandUndZustellung',
};

const PHOTO_COVER_TOPICS = new Set(['version', 'impression', 'shade', 'delivery', 'stock', 'equipment', 'rework', 'count', 'newtech', 'status', 'shift', 'files', 'finale']);
const clean = (s) => String(s ?? '').replace(/\s+/g, ' ').trim();
function fit(s, max = 600) {
  const c = clean(s);
  if (c.length <= max) return c;
  const cut = c.slice(0, max);
  const sp = cut.lastIndexOf(' ');
  return (sp > max * 0.6 ? cut.slice(0, sp) : cut) + '…';
}
function altLines(ep) {
  const topic = topicOf(ep.slug);
  const hasPhoto = PHOTO_COVER_TOPICS.has(topic);
  return [
    fit(`اسلاید آغازین مجموعهٔ موروریز با تیتر «${ep.coverTitle}». قلاب: ${ep.coverHook}${hasPhoto ? ' در پایین اسلاید عکس واقعی از محیط لابراتوار دندان‌سازی دیده می‌شود (عکس تصویری).' : ' پس‌زمینهٔ سادهٔ روشن با تایپوگرافی درشت فارسی.'}`),
    fit(`صحنه در ${ep.scene.place}، ساعت ${ep.scene.time}. متن روایت: «${ep.scene.lead}» گفت‌وگوی میز: ${ep.scene.lines.map((l) => `${l.who ? l.who + ': ' : ''}${l.text}`).join(' / ')}`),
    fit(`سند نمایشی «${ep.evidence.title}» — ${ep.evidence.subtitle} ردیف‌های سند: ${ep.evidence.rows.map((r) => `${r.k}: ${r.v}`).join('؛ ')}`),
    fit(`مقایسهٔ «${ep.compare.leftTitle}» (ستون چپ، موارد خطادار با زمینهٔ گلبهی) و «${ep.compare.rightTitle}» (ستون راست). نتیجه: ${ep.compare.verdict} ${ep.compare.note}`),
    fit(`زنجیرهٔ اتفاق در چهار گام: ${ep.root.nodes.map((n) => n.label).join(' ← ')}. نقطهٔ شکست: ${ep.root.breakNote} حکم پایانی: ${ep.root.verdict}`),
    fit(`اسلاید هزینه با کلمهٔ بزرگ «${ep.cost.word}». پیامدها: ${ep.cost.impacts.join('؛ ')}. ${ep.cost.note}`),
    fit(`قاعدهٔ ثابت: ${ep.rule.statement} ${ep.rule.points.map((p) => `${p.title}: ${p.text}`).join(' / ')}`),
    fit(`ثبت در موروریز: ${ep.morvariz.statement} سابقهٔ زمانی: ${ep.morvariz.rows.map((r) => `${r.time} ${r.who}: ${r.text}`).join('؛ ')}`),
    fit(`چک‌لیست میز کار پیش از شروع: ${ep.bench.items.join('؛ ')}`),
    fit(`پایان مجموعه با جملهٔ «${ep.closing.quote}» دعوت به اقدام: ${ep.closing.cta} قسمت بعد: ${ep.closing.next}`),
  ];
}

const sha256 = (f) => crypto.createHash('sha256').update(fs.readFileSync(f)).digest('hex');
const manifestFiles = [];
const schedule = [];
for (let i = 0; i < episodes.length; i += 1) {
  const ep = episodes[i];
  const nn = String(i + 1).padStart(2, '0');
  const num = String(i + 1).padStart(3, '0');
  const dirName = `${nn}-${topicOf(ep.slug)}`;
  const dir = path.join(OUT, dirName);
  if (!fs.existsSync(dir)) throw new Error(`missing ${dirName}`);
  for (const loc of ['fa', 'en', 'ar', 'de']) {
    let cap = scrubString(caps[loc][num] || '');
    const tags = (num === '006' && HASHTAGS_006[loc]) || HASHTAGS[loc];
    fs.writeFileSync(path.join(dir, `caption-${loc}.txt`), `${cap}\n\n${tags}\n`, 'utf8');
  }
  const alts = altLines(ep).map((a) => scrubString(a));
  for (const a of alts) if (a.length > 620) throw new Error(`alt too long ${dirName}: ${a.length}`);
  fs.writeFileSync(path.join(dir, 'alt-texts.txt'), alts.map((a, j) => `${String(j + 1).padStart(2, '0')}.jpg - ${a}`).join('\n') + '\n', 'utf8');
  fs.writeFileSync(path.join(dir, 'info.txt'), [
    `MORVARIZ — ${nn} ${ep.genre.fa}`,
    `عنوان: ${ep.coverTitle}`,
    `ژانر: ${ep.genre.fa} / ${ep.genre.en} / ${ep.genre.ar} / ${ep.genre.de}`,
    `زمان‌بندی پیشنهادی انتشار: ${ep.scheduledAt}`,
    '',
    'فایل‌ها: 01.jpg تا 10.jpg (‏1080×1350)، caption-fa/en/ar/de.txt، alt-texts.txt، info.txt',
    'داده‌های پرونده نمایشی‌اند؛ عکس‌های محیط لابراتوار تصویری‌اند و روی اسلاید برچسب دارند؛ نماهای محصول دادهٔ نمایشی‌اند.',
    '',
  ].join('\n'), 'utf8');
  for (const name of fs.readdirSync(dir).sort()) {
    const f = path.join(dir, name);
    if (fs.statSync(f).isFile()) manifestFiles.push({ path: `${dirName}/${name}`, bytes: fs.statSync(f).size, sha256: sha256(f) });
  }
  schedule.push(`${nn}. ${ep.coverTitle} — ${ep.scheduledAt} — ${dirName}`);
}
fs.writeFileSync(path.join(OUT, 'manifest.json'), JSON.stringify({
  package: 'MORVARIZ-CREATIVE-V4', version: 'v4-editorial', generatedAt: new Date().toISOString(),
  episodeCount: 18, slideCount: 180, files: manifestFiles,
}, null, 2) + '\n', 'utf8');
fs.writeFileSync(path.join(OUT, '00-START-HERE.txt'), [
  'MORVARIZ Creative V4 — بستهٔ آمادهٔ انتشار',
  '===========================================',
  '',
  'ساختار: ۱۸ مجموعهٔ ۱۰ اسلایدی (01.jpg تا 10.jpg، ابعاد 1080×1350).',
  'هر پوشه یک مجموعهٔ کامل است: اسلایدها + کپشن چهارزبان + متن جایگزین + اطلاعات.',
  '',
  'ترتیب و زمان‌بندی پیشنهادی انتشار (شنبه تا پنجشنبه، ساعت ۰۹:۳۰ یا ۲۰:۰۰ به وقت تهران):',
  ...schedule.map((s, idx) => `${s} ― پیشنهاد انتشار: ${idx % 2 === 0 ? '۰۹:۳۰' : '۲۰:۰۰'}`),
  '',
  'نکته‌ها:',
  '- همهٔ داده‌های پرونده نمایشی‌اند.',
  '- عکس‌های محیط لابراتوار، عکس تصویری‌اند (مجوز Pexels) و روی اسلاید برچسب «عکس تصویری» دارند؛ عکس واقعی آزمایشگاه موروریز نیستند.',
  '- نماهای محصول دادهٔ نمایشی با برچسب مربوطه آمده‌اند.',
  '- روش انتشار دستی: پوشه را باز کن، ۱۰ عکس را به‌ترتیب انتخاب کن، کپشن زبان دلخواه را کپی کن و alt هر اسلاید را در تنظیمات پیشرفته بچسبان.',
  '- اسناد طراحی، تایپوگرافی، استراتژی و گزارش QA در docs/creative-v4 در ریپو کنار سورس رندر موجود است.',
  '',
].join('\n'), 'utf8');
console.log(`V4 package: 18 episodes, ${manifestFiles.length} manifested files`);
