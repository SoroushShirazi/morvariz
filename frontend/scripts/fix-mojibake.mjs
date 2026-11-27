// One-off repair for strings.ts.
// Corruption chain: UTF-8 bytes -> decoded as Windows-1252 -> re-encoded UTF-8.
// Reverse: map each char back to its cp1252 byte, then decode those bytes as UTF-8.
import { readFileSync, writeFileSync, copyFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import path from 'node:path';

const target = process.argv[2];
if (!target) {
  console.error('usage: node scripts/fix-mojibake.mjs <file>');
  process.exit(1);
}

// cp1252 special range 0x80-0x9F (the only bytes that differ from latin1).
const CP1252 = new Map([
  [0x20ac, 0x80], [0x201a, 0x82], [0x0192, 0x83], [0x201e, 0x84],
  [0x2026, 0x85], [0x2020, 0x86], [0x2021, 0x87], [0x02c6, 0x88],
  [0x2030, 0x89], [0x0160, 0x8a], [0x2039, 0x8b], [0x0152, 0x8c],
  [0x017d, 0x8e], [0x2018, 0x91], [0x2019, 0x92], [0x201c, 0x93],
  [0x201d, 0x94], [0x2022, 0x95], [0x2013, 0x96], [0x2014, 0x97],
  [0x02dc, 0x98], [0x2122, 0x99], [0x0161, 0x9a], [0x203a, 0x9b],
  [0x0153, 0x9c], [0x017e, 0x9e], [0x0178, 0x9f],
]);

function decodeOnce(text) {
  const bytes = [];
  for (const ch of text) {
    const cp = ch.codePointAt(0);
    if (cp > 0xffff) return null; // outside cp1252 range -> not this corruption
    if (CP1252.has(cp)) {
      bytes.push(CP1252.get(cp));
    } else if (cp <= 0xff) {
      bytes.push(cp);
    } else {
      return null; // real non-Latin char -> file is not (fully) mojibake
    }
  }
  const out = Buffer.from(bytes).toString('utf8');
  return out.includes('\uFFFD') ? null : out;
}

const raw = readFileSync(target, 'utf8');
const hadBom = raw.charCodeAt(0) === 0xfeff;
const original = hadBom ? raw.slice(1) : raw;

const persian = (s) => (s.match(/[\u0600-\u06FF]/g) || []).length;
const hasMojibake = (s) => /Ø|Ù|â€|Ã/.test(s);

let text = original;
let passes = 0;
while (hasMojibake(text) && passes < 3) {
  const next = decodeOnce(text);
  if (!next) break;
  text = next;
  passes += 1;
}

const before = persian(original);
const after = persian(text);

if (passes === 0 || after <= 0 || text.includes('\uFFFD')) {
  console.error(`ABORT: no safe repair (passes=${passes}, persian ${before} -> ${after})`);
  process.exit(2);
}

copyFileSync(target, path.join(tmpdir(), `mojibake-backup-${Date.now()}.ts`));
writeFileSync(target, (hadBom ? '\uFEFF' : '') + text, 'utf8');

console.log(`repaired ${path.basename(target)} (${passes} pass${passes > 1 ? 'es' : ''}); persian chars ${before} -> ${after}`);
console.log('sample:', text.split('\n').find((l) => /[\u0600-\u06FF]/.test(l))?.trim().slice(0, 100));
