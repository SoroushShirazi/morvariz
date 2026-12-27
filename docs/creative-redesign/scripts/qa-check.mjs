#!/usr/bin/env node
/*
 * qa-check.mjs — CASE ROOM deliverable-tree QA (Agent 15, Production Engineer).
 *
 * Dependency-free (node: builtins only). Verifies ANY CASE ROOM deliverable
 * tree of the shape produced by export-upload-packs.cjs:
 *
 *   <deliverablesRoot>/<episode>/{01..10.jpg, caption-fa.txt, caption-en.txt,
 *                                 caption-ar.txt, caption-de.txt,
 *                                 alt-texts.txt, info.txt}
 *   <deliverablesRoot>/manifest.json        (or asset-manifest.json / .csv)
 *
 * Checks:
 *   - exactly 18 episode directories (plain files at the root, e.g.
 *     00-START-HERE.txt or FINAL-REPORT.md, are not episodes)
 *   - 10 slides per episode, named exactly 01.jpg .. 10.jpg
 *   - JPEG magic bytes (FF D8 ... FF D9) and SOF dimensions exactly 1080x1350
 *   - RGB: SOF component count == 3 (JPEG has no alpha channel by design;
 *     1 component = grayscale and 4 = CMYK/YCCK are rejected)
 *   - non-blank heuristic: file-size floor + whole-file byte entropy
 *   - no duplicate SHA-256 hash across any of the 180 slides (global)
 *   - caption-{fa,en,ar,de}.txt present and non-empty
 *   - alt-texts.txt present with exactly 10 non-empty lines (an optional
 *     leading "NN.jpg —" prefix is stripped before the emptiness test)
 *   - info.txt present and non-empty
 *   - manifest completeness: a manifest found at the root (or given via
 *     --manifest) must list every expected episode file; sha256/bytes pairs
 *     carried by the manifest must match the actual files. A tree with no
 *     manifest at all FAILS with MANIFEST_MISSING.
 *
 * Usage:
 *   node qa-check.mjs <deliverablesRoot> [--json] [--manifest=<path>]
 *                     [--min-bytes=<n>] [--min-entropy=<x>] [--help]
 *
 * Exit codes: 0 = PASS (no failures), 1 = any failure or usage error.
 * --json prints one machine-readable JSON summary object on stdout and
 * nothing else there (warnings/failures are inside the object).
 *
 * Threshold rationale: the current 04-Upload-Packs slides measure
 * 202,296..416,197 bytes with byte-entropy 7.930..7.988 bits/byte, so the
 * defaults (32 KiB, 6.5 bits/byte) sit far below real renders and only trip
 * on blank/placeholder/truncated files. Override for flatter v2 designs.
 *
 * TEST RECORD (Agent 15, 2026-12-27, node v26.4.0):
 *   1) node qa-check.mjs Morvariz-Content-Studio/04-Upload-Packs
 *        -> exit 1, exactly ONE failure: MANIFEST_MISSING. All content
 *           checks pass: 18/18 episodes, 180/180 slides (JPEG SOF parses to
 *           1080x1350, 3 components, entropy >= 7.930, unique hashes),
 *           captions fa/en/ar/de non-empty, alt-texts 10 lines, info.txt.
 *           The current pack simply ships no manifest file.
 *   2) Same tree copied to temp + generated manifest.json (288 entries)
 *        -> exit 0 PASS ("listed 288/288", hash+size pairs verified).
 *   3) Negative fixtures on the temp copy (deleted caption, duplicated
 *      slide, truncated JPEG, text-as-JPEG, 8-line alt-texts, extra 11.jpg,
 *      emptied caption) -> exit 1 with ALT_LINES, CAPTION_MISSING,
 *      SLIDE_DUPLICATE_HASH, JPEG_MAGIC x2, SLIDE_TOO_SMALL,
 *      SLIDE_LOW_ENTROPY, SLIDE_UNEXPECTED, CAPTION_EMPTY,
 *      MANIFEST_HASH_MISMATCH x5, MANIFEST_SIZE_MISMATCH x5.
 *   4) Single-episode tree -> exit 1 (EPISODE_COUNT + MANIFEST_MISSING).
 *      --help -> exit 0; no args / unknown flag -> exit 1 with usage.
 */
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';

const EXPECTED_EPISODES = 18;
const SLIDES_PER_EPISODE = 10;
const EXPECTED_WIDTH = 1080;
const EXPECTED_HEIGHT = 1350;
const CAPTION_LOCALES = ['fa', 'en', 'ar', 'de'];
const DEFAULT_MIN_BYTES = 32768;
const DEFAULT_MIN_ENTROPY = 6.5;
const SLIDE_FILES = Array.from({ length: SLIDES_PER_EPISODE }, (_, i) =>
  `${String(i + 1).padStart(2, '0')}.jpg`);
const CAPTION_FILES = CAPTION_LOCALES.map((l) => `caption-${l}.txt`);
const TEXT_FILES = [...CAPTION_FILES, 'alt-texts.txt', 'info.txt'];
const EXPECTED_FILES = [...SLIDE_FILES, ...TEXT_FILES];
const MANIFEST_NAMES = [
  'manifest.json', 'asset-manifest.json', 'ASSET-MANIFEST.json',
  'manifest.csv', 'ASSET-MANIFEST.csv',
];

const USAGE = `Usage: node qa-check.mjs <deliverablesRoot> [--json] [--manifest=<path>] [--min-bytes=<n>] [--min-entropy=<x>] [--help]

Verifies a CASE ROOM deliverable tree: exactly 18 episode dirs, 10 slides
each (01.jpg..10.jpg, JPEG, 1080x1350, 3-component RGB, non-blank by size
floor + byte entropy, unique SHA-256), non-empty caption-fa/en/ar/de.txt,
alt-texts.txt with 10 lines, info.txt, and manifest completeness.

Exit codes: 0 = PASS, 1 = any failure or usage error.
  --json             emit one JSON summary object on stdout
  --manifest=<path>  manifest file to check (default: search the root for
                     manifest.json / asset-manifest.json / *.csv)
  --min-bytes=<n>    slide size floor in bytes (default ${DEFAULT_MIN_BYTES})
  --min-entropy=<x>  slide byte-entropy floor, bits/byte (default ${DEFAULT_MIN_ENTROPY})
`;

/* ------------------------------ small helpers ------------------------------ */

function entropyOf(buf) {
  if (buf.length === 0) return 0;
  const counts = new Uint32Array(256);
  for (const b of buf) counts[b] += 1;
  let h = 0;
  for (const n of counts) {
    if (n === 0) continue;
    const p = n / buf.length;
    h -= p * Math.log2(p);
  }
  return Math.round(h * 1000) / 1000;
}

const sha256Of = (buf) => crypto.createHash('sha256').update(buf).digest('hex');

/** Parse JPEG markers until the first Start-Of-Frame. Returns null on sync loss. */
function parseJpegSof(buf) {
  const SOF = new Set([0xc0, 0xc1, 0xc2, 0xc3, 0xc5, 0xc6, 0xc7, 0xc9, 0xca, 0xcb, 0xcd, 0xce, 0xcf]);
  let p = 2; // skip SOI (FF D8), already magic-checked by caller
  while (p + 3 < buf.length) {
    if (buf[p] !== 0xff) return null;
    let marker = buf[p + 1];
    while (marker === 0xff) { p += 1; marker = buf[p + 1]; } // fill bytes
    if (marker === 0xd9) break; // EOI before any SOF
    if (marker === 0x01 || (marker >= 0xd0 && marker <= 0xd8)) { p += 2; continue; } // standalone
    const segLen = buf.readUInt16BE(p + 2);
    if (segLen < 2 || p + 2 + segLen > buf.length) return null;
    if (marker === 0xda) break; // SOS: scan data follows, SOF must precede it
    if (SOF.has(marker)) {
      if (segLen < 8) return null;
      const precision = buf[p + 4];
      const height = buf.readUInt16BE(p + 5);
      const width = buf.readUInt16BE(p + 7);
      const components = buf[p + 9];
      const componentIds = [];
      for (let k = 0; k < components; k += 1) componentIds.push(buf[p + 10 + k * 3]);
      return { precision, width, height, components, componentIds };
    }
    p += 2 + segLen;
  }
  return null;
}

const stripBom = (s) => (s.charCodeAt(0) === 0xfeff ? s.slice(1) : s);

/* ------------------------------ manifest ----------------------------------- */

const PATH_KEYS = new Set([
  'path', 'file', 'filepath', 'filePath', 'fullPath', 'relativePath',
  'name', 'filename', 'fileName', 'src', 'source', 'location', 'asset',
]);
const looksPath = (s) =>
  typeof s === 'string' && s.length > 0 &&
  (s.includes('/') || s.includes('\\') || /\.(jpe?g|txt|json|csv)$/i.test(s));
const normalizeRel = (s) =>
  s.replace(/\\/g, '/').replace(/^\.\//, '').replace(/^\/+/, '');

function pickString(obj, keys) {
  for (const k of keys) if (typeof obj[k] === 'string' && obj[k].trim()) return obj[k].trim();
  return null;
}
function pickNumber(obj, keys) {
  for (const k of keys) if (Number.isFinite(obj[k])) return obj[k];
  return null;
}
const SHA_KEYS = ['sha256', 'sha-256', 'hash', 'checksum'];
const SIZE_KEYS = ['bytes', 'size', 'fileSize'];

function collectFromJson(node, candidates, pairs) {
  if (Array.isArray(node)) {
    for (const v of node) {
      if (typeof v === 'string' && looksPath(v)) candidates.add(normalizeRel(v));
      else collectFromJson(v, candidates, pairs);
    }
    return;
  }
  if (!node || typeof node !== 'object') return;
  let ownPath = null;
  for (const k of Object.keys(node)) {
    if (PATH_KEYS.has(k) && looksPath(node[k])) { ownPath = node[k]; break; }
  }
  if (ownPath) {
    const rel = normalizeRel(ownPath);
    candidates.add(rel);
    const sha = pickString(node, SHA_KEYS);
    const bytes = pickNumber(node, SIZE_KEYS);
    if (sha || bytes !== null) pairs.push({ rel, sha256: sha, bytes });
  }
  for (const [k, v] of Object.entries(node)) {
    if (looksPath(k) && !PATH_KEYS.has(k)) {
      const rel = normalizeRel(k);
      candidates.add(rel);
      if (v && typeof v === 'object' && !Array.isArray(v)) {
        const sha = pickString(v, SHA_KEYS);
        const bytes = pickNumber(v, SIZE_KEYS);
        if (sha || bytes !== null) pairs.push({ rel, sha256: sha, bytes });
      }
    }
    collectFromJson(v, candidates, pairs);
  }
}

function parseManifestCsv(text) {
  const candidates = new Set();
  const pairs = [];
  for (const rawLine of text.split(/\r\n|\r|\n/)) {
    const line = rawLine.trim();
    if (!line) continue;
    const fields = line.split(',').map((f) => f.trim().replace(/^"|"$/g, ''));
    const first = fields[0];
    if (/^(path|file|filepath|filename|name)$/i.test(first)) continue; // header
    if (!looksPath(first)) continue;
    const rel = normalizeRel(first);
    candidates.add(rel);
    const sha = fields.find((f) => /^[0-9a-f]{64}$/i.test(f)) ?? null;
    const bytes = fields.map(Number).find((n) => Number.isFinite(n) && n > 0) ?? null;
    if (sha || bytes !== null) pairs.push({ rel, sha256: sha, bytes });
  }
  return { candidates, pairs };
}

/* --------------------------------- main ------------------------------------ */

function main(argv) {
  const args = { root: null, json: false, manifest: null, minBytes: DEFAULT_MIN_BYTES, minEntropy: DEFAULT_MIN_ENTROPY };
  const unknown = [];
  for (let i = 0; i < argv.length; i += 1) {
    const a = argv[i];
    const takeValue = (inline) => {
      if (inline !== null) return inline;
      i += 1;
      return i < argv.length ? argv[i] : '';
    };
    const eqAt = a.indexOf('=');
    const flag = eqAt > 0 ? a.slice(0, eqAt) : a;
    const inline = eqAt > 0 ? a.slice(eqAt + 1) : null;
    if (flag === '--json') args.json = true;
    else if (flag === '--help' || flag === '-h') return { help: true };
    else if (flag === '--manifest') args.manifest = takeValue(inline);
    else if (flag === '--min-bytes') args.minBytes = Number(takeValue(inline));
    else if (flag === '--min-entropy') args.minEntropy = Number(takeValue(inline));
    else if (a.startsWith('-')) unknown.push(a);
    else if (args.root === null) args.root = a;
    else unknown.push(a);
  }

  const usageError = (message) => ({ usageError: message, json: args.json });
  if (unknown.length) return usageError(`unknown argument(s): ${unknown.join(' ')}`);
  if (!args.root) return usageError('missing <deliverablesRoot> argument');
  if (!args.manifest && (args.minBytes === undefined || args.minEntropy === undefined)) {
    return usageError('bad numeric option value');
  }
  if (!Number.isFinite(args.minBytes) || args.minBytes < 0 ||
      !Number.isFinite(args.minEntropy) || args.minEntropy < 0) {
    return usageError('--min-bytes / --min-entropy must be finite numbers >= 0');
  }
  return { args };
}

function run(args) {
  const rootAbs = path.resolve(args.root);
  const failures = [];
  const warnings = [];
  const fail = (code, message, detail = {}) => failures.push({ code, message, ...detail });
  const warn = (code, message, detail = {}) => warnings.push({ code, message, ...detail });

  const report = {
    tool: 'qa-check',
    version: '1.0.0',
    root: rootAbs,
    ok: false,
    thresholds: {
      expectedEpisodes: EXPECTED_EPISODES,
      expectedWidth: EXPECTED_WIDTH,
      expectedHeight: EXPECTED_HEIGHT,
      expectedComponents: 3,
      minBytes: args.minBytes,
      minEntropy: args.minEntropy,
    },
    summary: {},
    failures,
    warnings,
    rootFiles: [],
    episodes: [],
    manifest: null,
  };

  let rootStat;
  try {
    rootStat = fs.statSync(rootAbs);
  } catch {
    fail('ROOT_MISSING', `deliverables root not found: ${rootAbs}`, { root: rootAbs });
    return report;
  }
  if (!rootStat.isDirectory()) {
    fail('ROOT_NOT_DIR', `deliverables root is not a directory: ${rootAbs}`, { root: rootAbs });
    return report;
  }

  const rootEntries = fs.readdirSync(rootAbs, { withFileTypes: true })
    .sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));
  report.rootFiles = rootEntries.filter((e) => !e.isDirectory()).map((e) => e.name);
  const episodeDirs = rootEntries.filter((e) => e.isDirectory()).map((e) => e.name);

  if (episodeDirs.length !== EXPECTED_EPISODES) {
    fail('EPISODE_COUNT',
      `expected exactly ${EXPECTED_EPISODES} episode directories, found ${episodeDirs.length}`,
      { expected: EXPECTED_EPISODES, found: episodeDirs.length, episodes: episodeDirs });
  }

  const hashFirstSeen = new Map(); // sha256 -> "episode/file"
  const actualFiles = new Map(); // "episode/file" -> { bytes, sha256 }
  let slidesChecked = 0;

  for (const dir of episodeDirs) {
    const epDir = path.join(rootAbs, dir);
    const epReport = {
      dir, ok: true, slides: [], captions: {}, alt: null, info: null, unexpectedFiles: [],
    };
    report.episodes.push(epReport);
    const epFailuresBefore = failures.length;

    let names;
    try {
      names = fs.readdirSync(epDir);
    } catch (err) {
      fail('EPISODE_UNREADABLE', `cannot list episode directory: ${err.message}`, { episode: dir });
      epReport.ok = false;
      continue;
    }
    const nameSet = new Set(names);

    for (const name of names) {
      if (nameSet.has(name) && EXPECTED_FILES.includes(name)) continue;
      if (/\.jpe?g$/i.test(name)) {
        fail('SLIDE_UNEXPECTED', `unexpected slide file "${name}" (slides must be exactly 01.jpg..10.jpg)`,
          { episode: dir, file: name });
      } else {
        warn('UNEXPECTED_FILE', `unexpected file "${name}" in episode directory`, { episode: dir, file: name });
        epReport.unexpectedFiles.push(name);
      }
    }

    /* slides */
    for (const file of SLIDE_FILES) {
      const rel = `${dir}/${file}`;
      const slide = { file, present: nameSet.has(file) };
      epReport.slides.push(slide);
      if (!slide.present) {
        fail('SLIDE_MISSING', `missing slide ${rel}`, { episode: dir, file: rel });
        continue;
      }
      slidesChecked += 1;
      let buf;
      try {
        buf = fs.readFileSync(path.join(epDir, file));
      } catch (err) {
        fail('SLIDE_UNREADABLE', `cannot read slide ${rel}: ${err.message}`, { episode: dir, file: rel });
        continue;
      }
      slide.bytes = buf.length;
      slide.entropy = entropyOf(buf);
      slide.sha256 = sha256Of(buf);
      actualFiles.set(rel, { bytes: buf.length, sha256: slide.sha256 });

      if (buf.length < 2 || buf[0] !== 0xff || buf[1] !== 0xd8 ||
          buf.length < 4 || buf[buf.length - 2] !== 0xff || buf[buf.length - 1] !== 0xd9) {
        fail('JPEG_MAGIC', `slide ${rel} is not a well-formed JPEG (bad SOI/EOI magic)`,
          { episode: dir, file: rel });
      } else {
        const sof = parseJpegSof(buf);
        if (!sof) {
          fail('JPEG_NO_SOF', `slide ${rel}: no Start-Of-Frame segment found (corrupt JPEG?)`,
            { episode: dir, file: rel });
        } else {
          Object.assign(slide, sof);
          if (sof.width !== EXPECTED_WIDTH || sof.height !== EXPECTED_HEIGHT) {
            fail('JPEG_DIMENSIONS',
              `slide ${rel} is ${sof.width}x${sof.height}, expected ${EXPECTED_WIDTH}x${EXPECTED_HEIGHT}`,
              { episode: dir, file: rel, width: sof.width, height: sof.height });
          }
          if (sof.components !== 3) {
            fail('JPEG_NOT_RGB',
              `slide ${rel} has ${sof.components} component(s) [${sof.componentIds.join(',')}], expected 3 (RGB, no alpha)`,
              { episode: dir, file: rel, components: sof.components });
          }
        }
      }
      if (buf.length < args.minBytes) {
        fail('SLIDE_TOO_SMALL', `slide ${rel} is ${buf.length} bytes, below floor ${args.minBytes} (blank/truncated?)`,
          { episode: dir, file: rel, bytes: buf.length, minBytes: args.minBytes });
      }
      if (slide.entropy < args.minEntropy) {
        fail('SLIDE_LOW_ENTROPY', `slide ${rel} byte-entropy ${slide.entropy} bits/byte is below floor ${args.minEntropy} (blank?)`,
          { episode: dir, file: rel, entropy: slide.entropy, minEntropy: args.minEntropy });
      }
      const first = hashFirstSeen.get(slide.sha256);
      if (first) {
        fail('SLIDE_DUPLICATE_HASH', `slide ${rel} is byte-identical to ${first}`,
          { episode: dir, file: rel, sha256: slide.sha256, duplicateOf: first });
        slide.duplicateOf = first;
      } else {
        hashFirstSeen.set(slide.sha256, rel);
      }
    }

    /* captions */
    for (const locale of CAPTION_LOCALES) {
      const file = `caption-${locale}.txt`;
      const rel = `${dir}/${file}`;
      const entry = { present: nameSet.has(file), locale };
      epReport.captions[locale] = entry;
      if (!entry.present) {
        fail('CAPTION_MISSING', `missing caption ${rel}`, { episode: dir, file: rel, locale });
        continue;
      }
      const buf = fs.readFileSync(path.join(epDir, file));
      entry.bytes = buf.length;
      entry.nonEmpty = stripBom(buf.toString('utf8')).trim().length > 0;
      actualFiles.set(rel, { bytes: buf.length, sha256: sha256Of(buf) });
      if (!entry.nonEmpty) {
        fail('CAPTION_EMPTY', `caption ${rel} is empty`, { episode: dir, file: rel, locale });
      }
    }

    /* alt texts: exactly 10 non-empty lines, one per slide */
    {
      const file = 'alt-texts.txt';
      const rel = `${dir}/${file}`;
      epReport.alt = { present: nameSet.has(file), lines: 0 };
      if (!epReport.alt.present) {
        fail('ALT_MISSING', `missing ${rel}`, { episode: dir, file: rel });
      } else {
        const buf = fs.readFileSync(path.join(epDir, file));
        const text = stripBom(buf.toString('utf8'));
        actualFiles.set(rel, { bytes: buf.length, sha256: sha256Of(buf) });
        epReport.alt.bytes = buf.length;
        const rawLines = text.split(/\r\n|\r|\n/);
        let count = 0;
        rawLines.forEach((raw, idx) => {
          const line = raw.trim();
          if (!line) return;
          count += 1;
          const body = line
            .replace(/^\d{2}\.jpe?g\s*[—–\-:]\s*/i, '')
            .replace(/^\d{2}\.jpe?g\s+/i, '');
          if (!body.trim()) {
            fail('ALT_EMPTY_LINE', `${rel} line ${idx + 1} has no alt text after the filename prefix`,
              { episode: dir, file: rel, line: idx + 1 });
          }
        });
        epReport.alt.lines = count;
        if (count !== SLIDES_PER_EPISODE) {
          fail('ALT_LINES', `${rel} has ${count} non-empty line(s), expected exactly ${SLIDES_PER_EPISODE}`,
            { episode: dir, file: rel, lines: count, expected: SLIDES_PER_EPISODE });
        }
      }
    }

    /* info.txt */
    {
      const file = 'info.txt';
      const rel = `${dir}/${file}`;
      epReport.info = { present: nameSet.has(file) };
      if (!epReport.info.present) {
        fail('INFO_MISSING', `missing ${rel}`, { episode: dir, file: rel });
      } else {
        const buf = fs.readFileSync(path.join(epDir, file));
        epReport.info.bytes = buf.length;
        epReport.info.nonEmpty = stripBom(buf.toString('utf8')).trim().length > 0;
        actualFiles.set(rel, { bytes: buf.length, sha256: sha256Of(buf) });
        if (!epReport.info.nonEmpty) {
          fail('INFO_EMPTY', `${rel} is empty`, { episode: dir, file: rel });
        }
      }
    }

    epReport.ok = failures.length === epFailuresBefore;
  }

  /* manifest completeness */
  report.manifest = checkManifest({
    rootAbs, args, episodeDirs, actualFiles, fail,
  });

  const byCode = {};
  for (const f of failures) byCode[f.code] = (byCode[f.code] ?? 0) + 1;
  report.summary = {
    episodesExpected: EXPECTED_EPISODES,
    episodesFound: episodeDirs.length,
    slidesExpected: EXPECTED_EPISODES * SLIDES_PER_EPISODE,
    slidesChecked,
    failures: failures.length,
    warnings: warnings.length,
    byCode,
  };
  report.ok = failures.length === 0;
  return report;
}

function checkManifest({ rootAbs, args, episodeDirs, actualFiles, fail }) {
  const summary = {
    path: null, format: null, candidates: 0, pairedEntries: 0,
    expectedFiles: episodeDirs.length * EXPECTED_FILES.length,
    listed: 0, missing: [], mismatches: 0,
  };

  let manifestPath = null;
  let searched = [];
  if (args.manifest) {
    manifestPath = path.resolve(args.manifest);
  } else {
    searched = MANIFEST_NAMES.map((n) => path.join(rootAbs, n));
    manifestPath = searched.find((p) => fs.existsSync(p)) ?? null;
  }
  if (!manifestPath) {
    fail('MANIFEST_MISSING',
      'no manifest found in deliverables root (expected manifest.json / asset-manifest.json); pass --manifest to point at one',
      { searched });
    summary.searched = searched;
    return summary;
  }
  summary.path = manifestPath;
  summary.format = manifestPath.toLowerCase().endsWith('.csv') ? 'csv' : 'json';

  let raw;
  try {
    raw = fs.readFileSync(manifestPath, 'utf8');
  } catch (err) {
    fail('MANIFEST_UNREADABLE', `cannot read manifest ${manifestPath}: ${err.message}`, { file: manifestPath });
    return summary;
  }

  let candidates;
  let pairs;
  try {
    if (summary.format === 'csv') {
      ({ candidates, pairs } = parseManifestCsv(stripBom(raw)));
    } else {
      const parsed = JSON.parse(stripBom(raw));
      candidates = new Set();
      pairs = [];
      collectFromJson(parsed, candidates, pairs);
    }
  } catch (err) {
    fail('MANIFEST_INVALID', `manifest ${manifestPath} could not be parsed: ${err.message}`, { file: manifestPath });
    return summary;
  }

  const seenPair = new Set();
  pairs = pairs.filter((p) => {
    const key = `${p.rel}|${p.sha256 ?? ''}|${p.bytes ?? ''}`;
    if (seenPair.has(key)) return false;
    seenPair.add(key);
    return true;
  });
  summary.candidates = candidates.size;
  summary.pairedEntries = pairs.length;

  const candidateList = [...candidates];
  const expectedRels = [];
  for (const dir of episodeDirs) for (const f of EXPECTED_FILES) expectedRels.push(`${dir}/${f}`);
  const isListed = (rel) =>
    candidates.has(rel) || candidateList.some((c) => c.endsWith(`/${rel}`));

  for (const rel of expectedRels) {
    if (isListed(rel)) summary.listed += 1;
    else summary.missing.push(rel);
  }
  if (summary.missing.length > 0) {
    fail('MANIFEST_INCOMPLETE',
      `manifest ${path.basename(manifestPath)} does not list ${summary.missing.length} of ${expectedRels.length} expected files`,
      { file: manifestPath, missing: summary.missing });
  }

  for (const pair of pairs) {
    const rel = expectedRels.find((e) => pair.rel === e || pair.rel.endsWith(`/${e}`));
    if (!rel) continue; // entry for a file outside this tree: not ours to judge
    const actual = actualFiles.get(rel);
    if (!actual) continue; // missing file already reported above
    if (pair.sha256 && pair.sha256.toLowerCase() !== actual.sha256) {
      summary.mismatches += 1;
      fail('MANIFEST_HASH_MISMATCH',
        `manifest sha256 for ${rel} (${pair.sha256}) != actual (${actual.sha256})`,
        { file: rel, manifest: manifestPath, expected: pair.sha256, actual: actual.sha256 });
    }
    if (pair.bytes !== null && pair.bytes !== undefined && pair.bytes !== actual.bytes) {
      summary.mismatches += 1;
      fail('MANIFEST_SIZE_MISMATCH',
        `manifest bytes for ${rel} (${pair.bytes}) != actual (${actual.bytes})`,
        { file: rel, manifest: manifestPath, expected: pair.bytes, actual: actual.bytes });
    }
  }
  return summary;
}

/* --------------------------------- output ---------------------------------- */

function printHuman(report) {
  const lines = [];
  lines.push(`CASE ROOM QA — ${report.root}`);
  if (report.summary.episodesFound !== undefined) {
    lines.push(
      `Episodes: ${report.summary.episodesFound}/${report.summary.episodesExpected} dirs | ` +
      `Slides checked: ${report.summary.slidesChecked}/${report.summary.slidesExpected} | ` +
      `Failures: ${report.summary.failures} | Warnings: ${report.summary.warnings}`);
    const m = report.manifest;
    lines.push(m && m.path
      ? `Manifest: ${m.path} (listed ${m.listed}/${m.expectedFiles})`
      : 'Manifest: MISSING');
  }
  for (const f of report.failures) {
    const scope = f.episode ? `${f.episode}${f.file && f.file !== f.episode ? `/${path.basename(f.file)}` : ''}` : '';
    let msg = f.message;
    if (f.code === 'MANIFEST_INCOMPLETE' && Array.isArray(f.missing)) {
      msg += ` [first: ${f.missing.slice(0, 5).join(', ')}${f.missing.length > 5 ? `, +${f.missing.length - 5} more` : ''}]`;
    }
    lines.push(`  FAIL [${f.code}]${scope ? ` ${scope}` : ''} — ${msg}`);
  }
  for (const w of report.warnings) {
    lines.push(`  WARN [${w.code}] ${w.message}`);
  }
  lines.push(report.ok ? 'RESULT: PASS' : `RESULT: FAIL (${report.failures.length} failure(s))`);
  process.stdout.write(`${lines.join('\n')}\n`);
}

/* ---------------------------------- entry ---------------------------------- */

const parsed = main(process.argv.slice(2));
if (parsed.help) {
  process.stdout.write(USAGE);
} else if (parsed.usageError) {
  if (parsed.json) {
    process.stdout.write(`${JSON.stringify({
      tool: 'qa-check', version: '1.0.0', ok: false,
      error: { code: 'USAGE', message: parsed.usageError }, failures: [], warnings: [], summary: {},
    }, null, 2)}\n`);
  } else {
    process.stderr.write(`qa-check: ${parsed.usageError}\n\n${USAGE}`);
  }
  process.exitCode = 1;
} else {
  try {
    const report = run(parsed.args);
    if (parsed.args.json) {
      process.stdout.write(`${JSON.stringify(report, null, 2)}\n`);
    } else {
      printHuman(report);
    }
    process.exitCode = report.ok ? 0 : 1;
  } catch (err) {
    if (parsed.args.json) {
      process.stdout.write(`${JSON.stringify({
        tool: 'qa-check', version: '1.0.0', ok: false,
        error: { code: 'INTERNAL_ERROR', message: String(err?.message ?? err) },
        failures: [], warnings: [], summary: {},
      }, null, 2)}\n`);
    } else {
      process.stderr.write(`qa-check: unexpected error: ${err?.stack ?? err}\n`);
    }
    process.exitCode = 1;
  }
}
