/* CASE ROOM v2 package builder: captions (fa/en/ar/de) + alt texts + info + manifest.
 * Run after compose-case-room-v2.cjs. Output: deliverables/MORVARIZ-CASE-ROOM/ */
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');

const ROOT = path.resolve(__dirname, '../../..');
const OUT = path.join(ROOT, 'deliverables/MORVARIZ-CASE-ROOM');
const episodes = require('./case-room-data.cjs');
if (episodes.length !== 18) throw new Error(`expected 18 episodes, got ${episodes.length}`);

const sha256 = (file) => crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
const clean = (s) => String(s ?? '').replace(/\s+/g, ' ').trim();

function altLines(ep) {
  const t = (s, n = 140) => { const c = clean(s); return c.length > n ? c.slice(0, n - 1) + '…' : c; };
  return [
    `جلد پرونده ${ep.caseEn}: تیتر «${t(ep.coverTitle, 60)}». ${t(ep.coverHook)}`,
    `صحنه در ${clean(ep.scene.place)} ساعت ${clean(ep.scene.time)}: ${t(ep.scene.lead)}`,
    `سند مصور ${clean(ep.evidence.tag)}: ${t(ep.evidence.title, 80)} ${t(ep.evidence.subtitle, 80)}`,
    `مقایسهٔ «${t(ep.compare.leftTitle, 50)}» و «${t(ep.compare.rightTitle, 50)}»: ${t(ep.compare.verdict)}`,
    `زنجیرهٔ اتفاق: ${t(ep.root.statement)} نقطهٔ شکست: ${t(ep.root.breakNote, 80)}`,
    `هزینهٔ واقعی با کلمهٔ بزرگ «${t(ep.cost.word, 40)}»: ${t(ep.cost.lead)}`,
    `قاعدهٔ ثابت میز کار: ${t(ep.rule.statement)}`,
    `در Morvariz: ${t(ep.morvariz.statement)}`,
    `چک‌لیست پیش از شروع کار: ${t(ep.bench.title, 100)}`,
    `پایان پرونده ${ep.caseEn}: «${t(ep.closing.quote, 90)}» قسمت بعد: ${t(ep.closing.next, 70)}`,
  ];
}

function infoText(ep, dirName) {
  const lines = [
    `CASE ROOM — ${ep.caseEn} (${ep.slug})`,
    `پروندهٔ ${ep.caseNo} · ${ep.genre.fa} / ${ep.genre.en} / ${ep.genre.ar} / ${ep.genre.de}`,
    `عنوان جلد: ${ep.coverTitle}`,
    `زمان‌بندی پیشنهادی انتشار: ${ep.scheduledAt}`,
    '',
    'فایل‌ها: 01.jpg تا 10.jpg (اسلایدهای 1080×1350)، caption-fa/en/ar/de.txt، alt-texts.txt، info.txt',
    'داده‌های پرونده نمایشی‌اند؛ تصاویر فنی شماتیک/نمایشی برچسب خورده‌اند و نمای محصول دادهٔ نمایشی است.',
    `پوشه: ${dirName}`,
    '',
  ];
  return lines.join('\n');
}

const manifestFiles = [];
const schedule = [];

for (let i = 0; i < episodes.length; i += 1) {
  const ep = episodes[i];
  const nn = String(i + 1).padStart(2, '0');
  const postName = ep.slug.replace(/^cr-\d+-/, '').toUpperCase();
  const dirName = `${nn}-POST-${ep.caseEn.replace('-', '')}-${postName}`;
  const dir = path.join(OUT, dirName);
  if (!fs.existsSync(dir)) throw new Error(`missing rendered dir: ${dirName}`);

  for (const loc of ['fa', 'en', 'ar', 'de']) {
    const cap = String(ep.caption[loc] ?? '').trim();
    const tags = (ep.hashtags?.[loc] ?? []).join(' ');
    fs.writeFileSync(path.join(dir, `caption-${loc}.txt`), `${cap}\n\n${tags}\n`, 'utf8');
  }
  fs.writeFileSync(
    path.join(dir, 'alt-texts.txt'),
    altLines(ep).map((a, j) => `${String(j + 1).padStart(2, '0')}.jpg - ${a}`).join('\n') + '\n',
    'utf8',
  );
  fs.writeFileSync(path.join(dir, 'info.txt'), infoText(ep, dirName), 'utf8');

  for (const name of fs.readdirSync(dir).sort()) {
    const file = path.join(dir, name);
    if (!fs.statSync(file).isFile()) continue;
    manifestFiles.push({ path: `${dirName}/${name}`, bytes: fs.statSync(file).size, sha256: sha256(file) });
  }
  schedule.push(`${nn}. ${ep.caseEn} — ${ep.coverTitle} — ${ep.scheduledAt} — ${dirName}`);
}

const manifest = {
  package: 'MORVARIZ-CASE-ROOM',
  version: 'v2-master-redesign',
  generatedAt: new Date().toISOString(),
  slideCount: 180,
  episodeCount: 18,
  files: manifestFiles,
};
fs.writeFileSync(path.join(OUT, 'manifest.json'), JSON.stringify(manifest, null, 2) + '\n', 'utf8');

const startHere = [
  'MORVARIZ CASE ROOM — بستهٔ آمادهٔ انتشار (نسخهٔ v2، بازطراحی کامل)',
  '================================================================',
  '',
  'ساختار: ۱۸ پست × ۱۰ اسلاید (01.jpg تا 10.jpg، ابعاد 1080×1350، JPEG باکیفیت).',
  'هر پوشه یک پست کامل است: اسلایدها + caption-fa/en/ar/de.txt + alt-texts.txt (۱۰ خط) + info.txt',
  '',
  'ترتیب و زمان‌بندی پیشنهادی انتشار (هر ۳ ساعت، ساعت تهران):',
  ...schedule,
  '',
  'نکته‌ها:',
  '- همهٔ پرونده‌ها نمایشی‌اند و روی اسلایدها هم برچسب «دادهٔ نمایشی/سناریوی ساختگی» هست.',
  '- تصاویر فنی (قوس/کراون سه‌بعدی) شماتیک و برچسب‌خورده‌اند؛ نماهای محصول دادهٔ نمایشی دارند.',
  '- برای انتشار دستی: پوشهٔ پست را باز کن، ۱۰ عکس را به ترتیب انتخاب کن، متن caption درخواستی را کپی کن و alt هر اسلاید را در بخش Advanced settings بچسبان.',
  '- اینستاگرام را با رمز وارد نشو؛ انتشار با ورود کاربر در مرورگر/اپ انجام می‌شود (رمز هرگز در این بسته نیست).',
  '- کیفیت‌سنجی خودکار: node docs/creative-redesign/scripts/qa-check.mjs deliverables/MORVARIZ-CASE-ROOM --json',
  '',
].join('\n');
fs.writeFileSync(path.join(OUT, '00-START-HERE.txt'), startHere, 'utf8');

console.log(`package built: 18 episodes, ${manifestFiles.length} files in manifest`);
console.log(schedule.join('\n'));
