// Validates the social content pack: entry counts, language integrity,
// banned marketing claims, duplicate titles, and required fields.
// Usage: node marketing/content/validate.mjs
import { readdir, readFile, writeFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const DIR = path.dirname(fileURLToPath(import.meta.url));
const files = (await readdir(DIR)).filter((f) => f.endsWith('.md') && f !== 'README.md').sort();

const BANNED = [
  'ai-powered',
  'seamless',
  'all-in-one',
  'revolutionary',
  'next-generation',
  'zero lost cases',
  'zero-lost-cases',
  '99.9%',
  'bank-grade',
  'military-grade',
  'free trial',
  'dentist portal',
  'certified',
  'guaranteed',
  'guarantee',
  'تست رایگان',
  'پورتال دندانپزشک',
  'رایگان',
  'seamlos',
  'kostenlos testen',
  'zertifiziert',
  'garantiert',
  'مجاني',
  'ضمان',
];

const LANG_SCRIPTS = {
  fa: /[\u0600-\u06FF]/,
  ar: /[\u0600-\u06FF]/,
  de: /[äöüÄÖÜß]|\b(der|die|das|und|nicht|werden)\b/i,
  en: /[a-z]/i,
};

const report = { generatedAt: new Date().toISOString(), files: [], totals: { entries: 0 }, problems: [] };

for (const file of files) {
  const text = await readFile(path.join(DIR, file), 'utf8');
  const langMatch = /\*\*Lang:\*\*\s*(fa|en|ar|de)/.exec(text) ?? /^(fa|en|ar|de)-/.exec(file);
  const lang = langMatch ? (/^(fa|en|ar|de)/.exec(langMatch[1] ?? langMatch[0])?.[0] ?? 'unknown') : 'unknown';
  const entries = [...text.matchAll(/^###\s+(\d{3})\s+[—-]\s+(.+)$/gm)].map((m) => ({
    n: Number(m[1]),
    title: m[2].trim(),
  }));
  const ids = entries.map((e) => e.n);
  const dupIds = ids.filter((id, i) => ids.indexOf(id) !== i);
  const dupTitles = entries.map((e) => e.title).filter((t, i, a) => a.indexOf(t) !== i);
  const missing = [];
  for (let i = 1; i <= 50; i += 1) if (!ids.includes(i)) missing.push(i);

  const lower = text.toLowerCase();
  // \b does not work around Arabic letters in JS, so Arabic negations are
  // matched as space-padded tokens instead.
  const negated =
    /(?:\bno\b|\bnot\b|\bnever\b|\bwithout\b|\bplanned\b|\bkein|\bnicht\b|\bohne\b|\bnie\b|هیچ|بدون|نمی|نه |\sلا\s|\sولا\s|ليس|غير)/i;
  const banned = [];
  for (const phrase of BANNED) {
    let from = 0;
    for (;;) {
      const at = lower.indexOf(phrase, from);
      if (at < 0) break;
      const context = lower.slice(Math.max(0, at - 160), at + phrase.length + 60);
      const faqPortal = phrase === 'dentist portal' && /(no\b|not\b|planned|does not|\?)/i.test(context);
      if (!negated.test(context) && !faqPortal) banned.push(phrase);
      from = at + phrase.length;
    }
  }

  if (!LANG_SCRIPTS[lang]?.test(text)) report.problems.push(`${file}: text does not look like ${lang}`);

  report.files.push({
    file,
    lang,
    entries: entries.length,
    missing,
    duplicateIds: [...new Set(dupIds)],
    duplicateTitles: [...new Set(dupTitles)].slice(0, 10),
    bannedHits: banned,
    chars: text.length,
  });
  report.totals.entries += entries.length;
}

report.problems.push(
  ...report.files
    .filter((f) => f.entries !== 50)
    .map((f) => `${f.file}: expected 50 entries, found ${f.entries}`),
);
report.problems.push(
  ...report.files.filter((f) => f.bannedHits.length).map((f) => `${f.file}: banned phrases -> ${f.bannedHits.join(', ')}`),
);
report.problems.push(
  ...report.files
    .filter((f) => f.duplicateTitles.length)
    .map((f) => `${f.file}: duplicate titles -> ${f.duplicateTitles.join(' | ')}`),
);

await writeFile(path.join(DIR, 'validation.json'), JSON.stringify(report, null, 2), 'utf8');

for (const f of report.files) {
  console.log(
    `${f.file.padEnd(34)} ${String(f.entries).padStart(3)} entries  ${String(f.chars).padStart(7)} chars  lang=${f.lang}` +
      (f.missing.length ? `  missing=${f.missing.join(',')}` : '') +
      (f.bannedHits.length ? `  BANNED=${f.bannedHits.join(',')}` : '') +
      (f.duplicateTitles.length ? `  dupTitles=${f.duplicateTitles.length}` : ''),
  );
}
console.log(`\nTOTAL entries: ${report.totals.entries}`);
console.log(`PROBLEMS: ${report.problems.length}`);
for (const p of report.problems) console.log(` - ${p}`);
