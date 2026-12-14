// i18n coverage audit: parses frontend/src/i18n/strings.ts and reports, from real sources:
// 1. key-set equality across fa/en/ar/de (tsc also enforces this; this is the readable report),
// 2. dictionary keys never referenced as t.<key> in src (dead weight, informational),
// 3. non-ASCII UI literals outside the dictionary (untranslated hardcoded strings).
// NOTE: a t.<key> with no dictionary entry is already a tsc error (t is typed as Dict),
// and this file itself is pure ASCII by design (Unicode escapes only) so tooling can never
// mojibake-damage it. Run: node scripts/check-i18n.mjs

import fs from 'node:fs';
import path from 'node:path';

const ROOT = path.resolve(import.meta.dirname, '..', 'frontend', 'src');
const DICT_FILE = /i18n[/\\]strings\.ts$/;
const LANG_FILE = /i18n[/\\]lang\.tsx$/;
// Arabic-script blocks (Arabic + Persian + presentation forms), as escapes.
const ARABIC_SCRIPT = /[\u0600-\u06FF\uFB50-\uFDFF\uFE70-\uFEFF]/;
// Native language-name entries in LANG_NAMES (data, not UI copy).
const NATIVE_NAME_ENTRY = /^\s*(fa|en|ar|de): '/;
const dictPath = path.join(ROOT, 'i18n', 'strings.ts');
const src = fs.readFileSync(dictPath, 'utf8');

function keysOf(block) {
  return new Set([...block.matchAll(/^\s{2}([A-Za-z0-9_]+):/gm)].map((m) => m[1]));
}

const blocks = {};
for (const lang of ['fa', 'en', 'ar', 'de']) {
  const m = new RegExp(`(?:const ${lang}[^=]*=\\s*\\{|^${lang}:\\s*\\{)([\\s\\S]*?)^\\};`, 'm').exec(src);
  if (!m) {
    console.error(`FAIL: no dictionary block found for ${lang}`);
    process.exit(1);
  }
  blocks[lang] = keysOf(m[1]);
}

let failures = 0;
const base = [...blocks.fa].sort();
console.log(`keys per language: fa=${blocks.fa.size} en=${blocks.en.size} ar=${blocks.ar.size} de=${blocks.de.size}`);
for (const lang of ['en', 'ar', 'de']) {
  const missing = base.filter((k) => !blocks[lang].has(k));
  const extra = [...blocks[lang]].filter((k) => !blocks.fa.has(k));
  if (missing.length > 0) {
    console.error(`FAIL: ${lang} missing ${missing.length}: ${missing.join(', ')}`);
    failures++;
  }
  if (extra.length > 0) {
    console.error(`FAIL: ${lang} has ${extra.length} extra keys: ${extra.join(', ')}`);
    failures++;
  }
}

// All t.<key> usages across tsx/ts (excluding the dictionary + lang infra itself).
const used = new Set();
function walk(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walk(p);
    } else if (/\.(tsx?|ts)$/.test(entry.name) && !DICT_FILE.test(p) && !LANG_FILE.test(p)) {
      const text = fs.readFileSync(p, 'utf8');
      for (const m of text.matchAll(/\bt\.([A-Za-z0-9_]+)/g)) {
        used.add(m[1]);
      }
      // i18n/errors.ts references dictionary keys as stable code-map values ('errXxx'),
      // resolved dynamically via t[key] — those are real usages, not dead weight.
      if (/i18n[\\/]errors\.ts$/.test(p)) {
        for (const m of text.matchAll(/'(err[A-Za-z0-9_]+)'/g)) {
          used.add(m[1]);
        }
      }
    }
  }
}
walk(ROOT);
const unused = base.filter((k) => !used.has(k));
// Unused keys are pre-existing dictionary entries not yet wired to a screen — informational only.
console.log(`used keys: ${used.size}/${base.length}; unused (pre-existing, not yet wired): ${unused.length ? unused.join(', ') : '(none)'}`);

// Non-ASCII literals outside the dictionary file itself (hardcoded UI copy in components/pages).
const literalHits = [];
function walkText(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walkText(p);
    } else if (/\.(tsx?|ts)$/.test(entry.name) && !DICT_FILE.test(p)) {
      const lines = fs.readFileSync(p, 'utf8').split('\n');
      lines.forEach((line, i) => {
        if (ARABIC_SCRIPT.test(line) && !/^\s*(\/\/|\*)/.test(line) && !/LANG_NAMES/.test(line) && !NATIVE_NAME_ENTRY.test(line)) literalHits.push(`${path.relative(ROOT, p)}:${i + 1}`);
      });
    }
  }
}
walkText(ROOT);
if (literalHits.length > 0) {
  console.error(`FAIL: non-ASCII literals outside the dictionary:\n  ${literalHits.join('\n  ')}`);
  failures++;
} else {
  console.log('hardcoded script literals outside dictionary: none');
}

// 4. Raw problem payload prose must never be rendered directly: user-facing text resolves
// from the stable `code` in i18n/errors.ts. Only the transport (api/client.ts) and the
// interpreter (i18n/errors.ts) may touch problem.title / problem.detail.
const PROBLEM_OWNER = /(api[\\/]client\.ts|i18n[\\/]errors\.ts)$/;
const problemHits = [];
function walkProblem(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walkProblem(p);
    } else if (/\.(tsx?|ts)$/.test(entry.name) && !DICT_FILE.test(p)) {
      if (PROBLEM_OWNER.test(p)) continue;
      const text = fs.readFileSync(p, 'utf8');
      const lines = text.split('\n');
      lines.forEach((line, i) => {
        if (/\.problem\??\.(title|detail)/.test(line) && !/^\s*(\/\/|\*)/.test(line)) {
          problemHits.push(`${path.relative(ROOT, p)}:${i + 1}`);
        }
      });
    }
  }
}
walkProblem(ROOT);
if (problemHits.length > 0) {
  console.error(`FAIL: raw problem.title/detail rendered outside api/client.ts + i18n/errors.ts:\n  ${problemHits.join('\n  ')}`);
  failures++;
} else {
  console.log('raw problem prose outside the interpreter: none');
}

// 5. Hardcoded English error strings: `new Error('literal')` with a quoted literal bypasses
// localization (template literals interpolating t.* data are allowed; quoted literals are not).
// Developer invariants are intentionally language-independent: provider guards
// (`must be used inside`) and the bootstrap guard (`Missing #root`) can only throw on a
// miswired tree, never as product copy — they are allowlisted, not translated.
const hardErrorHits = [];
function walkHardError(dir) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      walkHardError(p);
    } else if (/\.(tsx?|ts)$/.test(entry.name) && !DICT_FILE.test(p)) {
      const lines = fs.readFileSync(p, 'utf8').split('\n');
      lines.forEach((line, i) => {
        if (/must be used inside|Missing #root/.test(line)) return;
        if (/new\s+Error\(\s*('[^']*'|"[^"]*")/.test(line) && !/^\s*(\/\/|\*)/.test(line)) {
          hardErrorHits.push(`${path.relative(ROOT, p)}:${i + 1}`);
        }
      });
    }
  }
}
walkHardError(ROOT);
if (hardErrorHits.length > 0) {
  console.error(`FAIL: hardcoded error literals bypassing localization:\n  ${hardErrorHits.join('\n  ')}`);
  failures++;
} else {
  console.log('hardcoded error literals: none');
}

console.log(failures === 0 ? 'I18N AUDIT: PASS' : `I18N AUDIT: ${failures} FAILURE(S)`);
process.exit(failures === 0 ? 0 : 1);
