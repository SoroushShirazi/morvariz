/*
 * Export CASE ROOM episodes as upload-ready packs for manual Instagram scheduling.
 *
 * For each episode it copies 01.jpg..10.jpg into
 *   Morvariz-Content-Studio/04-Upload-Packs/<CASE>-<slug>/
 * and writes caption-fa.txt (+ en/ar/de), alt-texts.txt and info.txt
 * (episode number, scheduled slot, slide order). No Meta token is needed.
 *
 * Run: node Morvariz-Content-Studio/00-Brand-System/templates/export-upload-packs.cjs [--only=cr-001-version]
 */
const fs = require('node:fs');
const path = require('node:path');

const ROOT = path.resolve(__dirname, '../../..');
const episodes = require('./case-room-data.cjs');
const SRC = path.resolve(__dirname, '../../03-Processed-Assets/posts/fa/case-room');
const DRAFTS = path.resolve(ROOT, 'tools/social-studio/content/drafts');
const OUT = path.resolve(__dirname, '../../04-Upload-Packs');

const onlyArg = process.argv.find((a) => a.startsWith('--only='));
const only = onlyArg ? onlyArg.slice(7).split(',').map((s) => s.trim()) : null;

let made = 0;
for (const ep of episodes) {
  if (only && !only.includes(ep.slug)) continue;
  const srcDir = path.join(SRC, ep.slug);
  const files = fs.readdirSync(srcDir).filter((f) => /^\d{2}\.jpg$/.test(f)).sort();
  if (files.length !== 10) throw new Error(`${ep.slug}: expected 10 slides, found ${files.length}`);

  const draftFile =
    [ep.id ? `${ep.id}.json` : null, ...fs.readdirSync(DRAFTS).filter((f) => f.endsWith('.json'))].find(
      (f) => f && (f === `${ep.id}.json` || f.includes(ep.slug.replace(/^cr-/, 'case-room-'))),
    );
  if (!draftFile) throw new Error(`${ep.slug}: draft not found in ${DRAFTS}`);
  const draft = JSON.parse(fs.readFileSync(path.join(DRAFTS, draftFile), 'utf8'));

  const packName = `${ep.caseEn.toLowerCase()}-${ep.slug.replace(/^cr-\d+-/, '')}`;
  const destDir = path.join(OUT, packName);
  fs.rmSync(destDir, { recursive: true, force: true });
  fs.mkdirSync(destDir, { recursive: true });
  for (const file of files) fs.copyFileSync(path.join(srcDir, file), path.join(destDir, file));

  for (const locale of ['fa', 'en', 'ar', 'de']) {
    const entry = draft.texts?.[locale];
    if (!entry) continue;
    const tags = Array.isArray(entry.hashtags) ? entry.hashtags.join(' ') : '';
    const body = String(entry.text ?? '').trim();
    const disc = String(draft.disclaimers?.[locale] ?? '').trim();
    const alreadyDisclosed = /نمایشی|demo|synthetic|اصطناعية|تجريبية|Demodaten/i.test(body);
    const caption = `${body}${disc && !alreadyDisclosed ? `\n\n${disc}` : ''}${tags ? `\n\n${tags}` : ''}\n`;
    fs.writeFileSync(path.join(destDir, `caption-${locale}.txt`), caption, 'utf8');
  }

  const altLines = (draft.assets ?? []).map((a, i) => `${String(i + 1).padStart(2, '0')}.jpg — ${a.altText ?? ''}`);
  fs.writeFileSync(path.join(destDir, 'alt-texts.txt'), altLines.join('\n') + '\n', 'utf8');

  const info = [
    `CASE ROOM / اتاق پرونده — ${ep.caseEn}`,
    `عنوان: ${ep.coverTitle}`,
    `ترتیب آپلود: 01.jpg تا 10.jpg (همین ترتیب)`,
    `زمان‌بندی پیشنهادی (تهران): ${ep.scheduledAt}`,
    `کپشن فارسی آماده: caption-fa.txt`,
    ``,
    `برای آپلود دستی: در اینستاگرام یا Meta Business Suite یک پست کاروسل بساز، عکس‌های 01 تا 10 را به همین ترتیب انتخاب کن، متن caption-fa.txt را بچسبان و زمان‌بندی کن.`,
  ].join('\n');
  fs.writeFileSync(path.join(destDir, 'info.txt'), info + '\n', 'utf8');

  console.log(`${packName}: 10 slides + captions -> Morvariz-Content-Studio/04-Upload-Packs/${packName}`);
  made += 1;
}
console.log(`done: ${made} packs`);
