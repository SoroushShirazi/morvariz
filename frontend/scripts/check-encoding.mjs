#!/usr/bin/env node
/**
 * Encoding gate.
 *
 * The app shipped once with a UI dictionary that had been saved as UTF-8 bytes
 * decoded as Windows-1252, which turned every Persian string into `Ø¯Ù†...`.
 * TypeScript, Vite and the i18n key-parity check all stayed green — the damage
 * was invisible until someone looked at the screen. This script makes that class
 * of bug impossible to merge:
 *
 *   1. every text file must be valid UTF-8 (fatal decode),
 *   2. no U+FFFD replacement characters,
 *   3. no cp1252 mojibake sequences (`â€”`, `Ã©`, `Ø¯`, …),
 *   4. files we own under frontend/ must not carry a BOM,
 *   5. the dictionaries must actually contain Persian/Arabic script — a file
 *      that lost its letters but stayed "valid UTF-8" is still corruption.
 *
 * Usage:
 *   node scripts/check-encoding.mjs            # check, exit 1 on error
 *   node scripts/check-encoding.mjs --fix-bom  # strip BOM from frontend/ files first
 */

import { readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const FIX_BOM = process.argv.includes('--fix-bom');

/** Directories that never hold hand-written source (generated artifacts are
 *  excluded so a failing test's trace with minified vendor code can never fail
 *  the encoding gate — the gate is about files we author). */
const SKIP_DIRS = new Set([
  '.git', 'node_modules', 'bin', 'obj', 'dist', 'coverage', '.vs', '.vite',
  'TestResults', '.next', '.turbo', 'packages', 'publish', 'stage',
  'playwright-report', 'test-results', 'screenshots', 'artifacts',
  // Tool caches (e.g. the local n8n runtime under tools/social-studio) hold
  // minified vendor bundles we never author.
  '.cache',
]);

/** Extensions treated as text. Everything else is skipped (fonts, images…). */
const TEXT_EXT = new Set([
  '.ts', '.tsx', '.js', '.jsx', '.mjs', '.cjs', '.json', '.jsonc', '.css', '.scss',
  '.html', '.cs', '.csproj', '.sln', '.props', '.targets', '.sql', '.md', '.mdx',
  '.yml', '.yaml', '.xml', '.trx', '.config', '.toml', '.sh', '.ps1', '.editorconfig',
]);

/** Extension-less files that are text. */
const TEXT_NAMES = new Set(['.gitignore', '.gitattributes', '.editorconfig', '.env', 'Dockerfile']);

/** Files that intentionally contain mojibake samples (checks/repair tools). */
const MOJIBAKE_ALLOWLIST = new Set([
  'frontend/scripts/fix-mojibake.mjs',
  'frontend/scripts/check-encoding.mjs',
]);

/**
 * cp1252 round-trip signatures. Kept narrow so legitimate typography is never
 * flagged: German "Ø Verspätung" (average diameter) is fine, `Ø¯` is not.
 */
const MOJIBAKE = [
  /\u00e2\u20ac[\s\S]/g, // â€” â€“ â€œ â€™ … (UTF-8 punctuation read as cp1252)
  /\u00c3[\u0080-\u00bf\u0152\u2013\u2014\u2018-\u201e\u2020-\u2022\u2030\u0160\u0152\u017d\u2122]/g, // Ã© Ã¤ …
  /\u00d8[\u00a0-\u00bf\u0160\u0152\u017d\u2018-\u201e\u2022\u2013\u2014\u02dc\u2122\u0161\u203a\u0153\u017e\u0178]/g, // Ø¯ Ø§ …
  /\u00d9[\u00a0-\u00bf\u0160\u0152\u017d\u2018-\u201e\u2020-\u2022\u2030\u0153\u017e\u0178]/g, // Ù† Ù‡ …
  /\ufffd/g, // replacement character: data was already lost
];

const MAX_BYTES = 8 * 1024 * 1024;

/** frontend/ (and root config files) are ours: BOM must not appear there. */
function isAppOwned(rel) {
  const norm = rel.split(path.sep).join('/');
  return (
    norm.startsWith('frontend/') ||
    norm === '.editorconfig' ||
    norm === '.gitattributes' ||
    norm === 'package.json'
  );
}

/** Build artifacts staged for deployment: generated, regenerated on release. */
function isSkipPath(rel) {
  const norm = rel.split(path.sep).join('/');
  return norm.startsWith('deploy/windows/stage/');
}

function isTextFile(name) {
  if (TEXT_NAMES.has(name)) return true;
  return TEXT_EXT.has(path.extname(name).toLowerCase());
}

const errors = [];
const warnings = [];
const bomFixed = [];
let scanned = 0;
let skippedBinary = 0;

function fail(file, message) {
  errors.push(`${file}: ${message}`);
}

function walk(dir) {
  let entries;
  try {
    entries = readdirSync(dir, { withFileTypes: true });
  } catch {
    return;
  }

  for (const entry of entries) {
    const abs = path.join(dir, entry.name);
    const rel = path.relative(ROOT, abs);
    if (isSkipPath(rel)) continue;

    if (entry.isDirectory()) {
      if (SKIP_DIRS.has(entry.name)) continue;
      walk(abs);
      continue;
    }
    if (!entry.isFile() || !isTextFile(entry.name)) continue;

    let size = 0;
    try {
      size = statSync(abs).size;
    } catch {
      continue;
    }
    if (size === 0) continue;
    if (size > MAX_BYTES) {
      skippedBinary += 1;
      continue;
    }

    let bytes = readFileSync(abs);
    const hasBom = bytes.length >= 3 && bytes[0] === 0xef && bytes[1] === 0xbb && bytes[2] === 0xbf;

    if (hasBom && isAppOwned(rel)) {
      if (FIX_BOM) {
        bytes = bytes.subarray(3);
        writeFileSync(abs, bytes);
        bomFixed.push(rel);
      } else {
        fail(rel, 'starts with a UTF-8 BOM (frontend files must be BOM-free)');
      }
    }

    scanned += 1;

    let text;
    try {
      // `ignoreBOM` keeps the BOM in the string so offsets match the file.
      text = new TextDecoder('utf-8', { fatal: true, ignoreBOM: false }).decode(bytes);
    } catch {
      fail(rel, 'is not valid UTF-8 — re-save it as UTF-8');
      continue;
    }

    if (MOJIBAKE_ALLOWLIST.has(rel.split(path.sep).join('/'))) continue;

    let matches = 0;
    let sample = '';
    for (const pattern of MOJIBAKE) {
      for (const match of text.matchAll(pattern)) {
        matches += 1;
        if (!sample) {
          const at = match.index ?? 0;
          sample = text.slice(Math.max(0, at - 24), at + 24).replace(/\s+/g, ' ');
        }
      }
    }
    if (matches > 0) {
      fail(rel, `${matches} mojibake sequence(s) — e.g. “…${sample}…”`);
    }
  }
}

walk(ROOT);

/* ── Dictionary sanity: valid UTF-8 is not enough; the letters must be there. */
const PERSIAN = /[\u0600-\u06ff]/g;

function countChars(file, re) {
  try {
    return (readFileSync(path.join(ROOT, file), 'utf8').match(re) || []).length;
  } catch {
    return 0;
  }
}

const I18N_DIR = 'frontend/src/i18n';
const dictionaryFiles = readdirSync(path.join(ROOT, I18N_DIR)).filter(
  (file) => file === 'strings.ts' || file.endsWith('Strings.ts'),
);

for (const file of dictionaryFiles) {
  const rel = `${I18N_DIR}/${file}`;
  const minimum = file === 'strings.ts' ? 60_000 : 100;
  const count = countChars(rel, PERSIAN);
  if (count < minimum) {
    fail(
      rel,
      `only ${count} Persian/Arabic characters (expected ≥ ${minimum}) — the dictionary lost its text`,
    );
  }
}

/* ── Report ──────────────────────────────────────────────────────────────── */
const appOwned = scanned;
if (bomFixed.length > 0) {
  console.log(`encoding: stripped BOM from ${bomFixed.length} file(s):`);
  for (const file of bomFixed.slice(0, 12)) console.log(`  · ${file}`);
  if (bomFixed.length > 12) console.log(`  … and ${bomFixed.length - 12} more`);
}

if (warnings.length > 0) {
  console.log(`encoding: ${warnings.length} warning(s):`);
  for (const warning of warnings) console.log(`  ! ${warning}`);
}

if (errors.length > 0) {
  console.error(`\nencoding: ${errors.length} problem(s) across ${appOwned} text files\n`);
  for (const error of errors.slice(0, 40)) console.error(`  ✗ ${error}`);
  if (errors.length > 40) console.error(`  … and ${errors.length - 40} more`);
  console.error('\nFix: save the file as UTF-8 (no BOM). For the i18n dictionary run');
  console.error('     node scripts/fix-mojibake.mjs src/i18n/strings.ts\n');
  process.exit(1);
}

console.log(
  `encoding: ${appOwned} text files are valid UTF-8 (${skippedBinary} oversized file(s) skipped), 0 problems.`,
);
