// MP06 translation governance: key-set parity + empty values + placeholder
// consistency across fa/en/ar/de/ru. Run: npm run check:i18n
// Exit non-zero on missing/extra/empty keys or {placeholder} mismatches.
// Identical wording across locales is allowed (shared terms, codes, names).
import { readFileSync, readdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const src = readFileSync(resolve(root, 'src/i18n/strings.ts'), 'utf8');

const LOCALES = ['fa', 'en', 'ar', 'de', 'ru'];
// Split the flat file into per-locale blocks: `const fa = {`, `const en ...` etc.
// The source of truth is `fa`; others are `Record<keyof typeof fa, string>`.
function blockOf(locale) {
  // Block openers differ per locale (`const fa = {` vs `const en: Record<…> = {`).
  const m = src.match(new RegExp(`^const ${locale}[^=]*= \\{`, 'm'));
  if (!m || m.index === undefined) throw new Error(`locale block not found: ${locale}`);
  const start = m.index;
  const rest = src.slice(start);
  const next = rest.slice(10).match(/\nconst \w+[^=]*= \{/);
  const end = next && next.index !== undefined && next.index > 10 ? next.index + 10 : rest.length;
  return rest.slice(0, end);
}

function keysOf(block) {
  // Strip comments + quoted literals first so `:` inside strings/comments
  // (URLs, times, apostrophes) never looks like a key separator. Multiple
  // keys may share one source line.
  const code = block
    .replace(/\/\/[^\n]*/g, '')
    .replace(/'(?:[^'\\]|\\.)*'|"(?:[^"\\]|\\.)*"/g, "''");
  const keys = [];
  for (const m of code.matchAll(/(?:^|[,{])\s*([A-Za-z_][A-Za-z0-9_]*)\s*:/gm)) {
    keys.push(m[1]);
  }
  return keys;
}

function valueOf(block, key) {
  // Keys may share a source line; locate `key:` then take the first quoted
  // literal after it on the same line. Values may also sit on the next line
  // (`key:\n  'value',`) or use double quotes when the text contains an
  // apostrophe.
  const lines = block.split('\n');
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    const m0 = line.match(new RegExp(`(?:^|[,{\\s])${key}\\s*:`));
    if (!m0) continue;
    const tail = line.slice(m0.index + m0[0].length);
    let m = tail.match(/'((?:[^'\\]|\\.)*)'/) || tail.match(/"((?:[^"\\]|\\.)*)"/);
    if (!m) {
      for (let j = i + 1; j < Math.min(lines.length, i + 4); j++) {
        const t = lines[j].trim();
        m = t.match(/^'((?:[^'\\]|\\.)*)',?$/) || t.match(/^"((?:[^"\\]|\\.)*)",?$/);
        if (m) break;
        if (/^[A-Za-z_][A-Za-z0-9_]*\s*:/.test(t) || t.startsWith('}')) break;
      }
    }
    if (m) return m[1];
  }
  return null;
}

function placeholders(value) {
  return [...value.matchAll(/\{([A-Za-z0-9_]+)\}/g)].map((m) => m[1]).sort();
}

let failures = 0;
const fail = (msg) => { failures += 1; console.error(`i18n: ${msg}`); };

const byLocale = new Map(LOCALES.map((l) => [l, new Set(keysOf(blockOf(l)))]));
const faKeys = [...byLocale.get('fa')];

// 1. Parity: every non-fa locale must match fa's key set exactly.
for (const locale of ['en', 'ar', 'de', 'ru']) {
  const set = byLocale.get(locale);
  for (const k of faKeys) if (!set.has(k)) fail(`missing key '${k}' in '${locale}'`);
  for (const k of set) if (!byLocale.get('fa').has(k)) fail(`extra key '${k}' in '${locale}'`);
}

// 2. Empty values.
for (const locale of LOCALES) {
  const block = blockOf(locale);
  for (const k of byLocale.get(locale)) {
    const v = valueOf(block, k);
    if (v === null) { fail(`unparsable value for '${k}' in '${locale}'`); continue; }
    if (v.trim().length === 0) fail(`empty value for '${k}' in '${locale}'`);
  }
}

// 3. Placeholder consistency vs fa.
{
  const faBlock = blockOf('fa');
  for (const k of faKeys) {
    const faPh = placeholders(valueOf(faBlock, k) ?? '');
    for (const locale of ['en', 'ar', 'de', 'ru']) {
      const v = valueOf(blockOf(locale), k);
      if (v === null) continue; // already reported above
      const other = placeholders(v);
      if (JSON.stringify(other) !== JSON.stringify(faPh)) {
        fail(`placeholder mismatch for '${k}' in '${locale}': [${other}] vs fa [${faPh}]`);
      }
    }
  }
}

// MP27: the knowledge-assistant block is spread into each locale. TypeScript
// already enforces its key set, but validate the standalone block too so the
// governance script does not silently stop covering these keys.
const kaBody = src.match(/const kaStrings = \{([\s\S]*?)\n\} as const;/)?.[1];
if (kaBody) {
  const kaBlocks = new Map();
  for (const locale of LOCALES) {
    const m = kaBody.match(new RegExp(`\\n  ${locale}: \\{([\\s\\S]*?)\\n  \\},`));
    if (!m) { fail(`knowledge-assistant block missing for '${locale}'`); continue; }
    kaBlocks.set(locale, m[1]);
  }
  const kaFaBlock = kaBlocks.get('fa');
  const kaFaKeys = kaFaBlock ? [...keysOf(kaFaBlock)] : [];
  for (const locale of ['en', 'ar', 'de', 'ru']) {
    const block = kaBlocks.get(locale);
    if (!block) continue;
    const set = new Set(keysOf(block));
    for (const k of kaFaKeys) if (!set.has(k)) fail(`missing assistant key '${k}' in '${locale}'`);
    for (const k of set) if (!kaFaKeys.includes(k)) fail(`extra assistant key '${k}' in '${locale}'`);
  }
  for (const locale of LOCALES) {
    const block = kaBlocks.get(locale);
    if (!block) continue;
    for (const k of keysOf(block)) {
      const v = valueOf(block, k);
      if (v === null) { fail(`unparsable assistant value for '${k}' in '${locale}'`); continue; }
      if (v.trim().length === 0) fail(`empty assistant value for '${k}' in '${locale}'`);
      if (kaFaBlock && locale !== 'fa') {
        const faPh = placeholders(valueOf(kaFaBlock, k) ?? '');
        const other = placeholders(v);
        if (JSON.stringify(other) !== JSON.stringify(faPh)) {
          fail(`assistant placeholder mismatch for '${k}' in '${locale}'`);
        }
      }
    }
  }
}

const autoSrc = readFileSync(resolve(root, 'src/i18n/automationStrings.ts'), 'utf8');
const autoBody = autoSrc.match(/const autoStrings = \{([\s\S]*?)\n\} as const;/)?.[1];
if (autoBody) {
  const autoBlocks = new Map();
  for (const locale of LOCALES) {
    const m = autoBody.match(new RegExp(`\\n  ${locale}: \\{([\\s\\S]*?)\\n  \\},`));
    if (!m) { fail(`automation block missing for '${locale}'`); continue; }
    autoBlocks.set(locale, m[1]);
  }
  const autoFaBlock = autoBlocks.get('fa');
  const autoFaKeys = autoFaBlock ? [...keysOf(autoFaBlock)] : [];
  for (const locale of ['en', 'ar', 'de', 'ru']) {
    const block = autoBlocks.get(locale);
    if (!block) continue;
    const set = new Set(keysOf(block));
    for (const k of autoFaKeys) if (!set.has(k)) fail(`missing automation key '${k}' in '${locale}'`);
    for (const k of set) if (!autoFaKeys.includes(k)) fail(`extra automation key '${k}' in '${locale}'`);
  }
  for (const locale of LOCALES) {
    const block = autoBlocks.get(locale);
    if (!block) continue;
    for (const k of keysOf(block)) {
      const v = valueOf(block, k);
      if (v === null) { fail(`unparsable automation value for '${k}' in '${locale}'`); continue; }
      if (v.trim().length === 0) fail(`empty automation value for '${k}' in '${locale}'`);
      if (autoFaBlock && locale !== 'fa') {
        const faPh = placeholders(valueOf(autoFaBlock, k) ?? '');
        const other = placeholders(v);
        if (JSON.stringify(other) !== JSON.stringify(faPh)) {
          fail(`automation placeholder mismatch for '${k}' in '${locale}'`);
        }
      }
    }
  }
}

const ctSrc = readFileSync(resolve(root, 'src/i18n/controlTowerStrings.ts'), 'utf8');
const ctBody = ctSrc.match(/const controlTowerStrings = \{([\s\S]*?)\n\} as const;/)?.[1];
if (ctBody) {
  const ctBlocks = new Map();
  for (const locale of LOCALES) {
    const m = ctBody.match(new RegExp(`\\n  ${locale}: \\{([\\s\\S]*?)\\n  \\},`));
    if (!m) { fail(`control-tower block missing for '${locale}'`); continue; }
    ctBlocks.set(locale, m[1]);
  }
  const ctFaBlock = ctBlocks.get('fa');
  const ctFaKeys = ctFaBlock ? [...keysOf(ctFaBlock)] : [];
  for (const locale of ['en', 'ar', 'de', 'ru']) {
    const block = ctBlocks.get(locale);
    if (!block) continue;
    const set = new Set(keysOf(block));
    for (const k of ctFaKeys) if (!set.has(k)) fail(`missing control-tower key '${k}' in '${locale}'`);
    for (const k of set) if (!ctFaKeys.includes(k)) fail(`extra control-tower key '${k}' in '${locale}'`);
  }
  for (const locale of LOCALES) {
    const block = ctBlocks.get(locale);
    if (!block) continue;
    for (const k of keysOf(block)) {
      const v = valueOf(block, k);
      if (v === null) { fail(`unparsable control-tower value for '${k}' in '${locale}'`); continue; }
      if (v.trim().length === 0) fail(`empty control-tower value for '${k}' in '${locale}'`);
      if (ctFaBlock && locale !== 'fa') {
        const faPh = placeholders(valueOf(ctFaBlock, k) ?? '');
        const other = placeholders(v);
        if (JSON.stringify(other) !== JSON.stringify(faPh)) {
          fail(`control-tower placeholder mismatch for '${k}' in '${locale}'`);
        }
      }
    }
  }
}

const total = faKeys.length;
console.log(`i18n: ${total} base keys + assistant/automation keys × ${LOCALES.length} locales checked, ${failures} problem(s).`);

// Generic satellite parity: every *Strings.ts with fa/en/ar/de blocks gets the
// same missing/extra/empty/placeholder checks. Files with a different shape
// (no locale blocks) are skipped — they are covered by their own gate or by
// type-check parity (Dict = Record<keyof typeof fa>).
try {
  const i18nDir = resolve(root, 'src/i18n');
  const skip = new Set(['strings.ts', 'automationStrings.ts', 'controlTowerStrings.ts']);
  for (const file of readdirSync(i18nDir)) {
    if (!file.endsWith('Strings.ts') || skip.has(file)) continue;
    const body = readFileSync(resolve(i18nDir, file), 'utf8');
    const blocks = new Map();
    for (const locale of LOCALES) {
      const m = body.match(new RegExp(`\\n  ${locale}: \\{([\\s\\S]*?)\\n  \\},`));
      if (m) blocks.set(locale, m[1]);
    }
    if (!blocks.has('fa')) continue;
    const faBlock = blocks.get('fa');
    const faKeys = [...keysOf(faBlock)];
    for (const locale of ['en', 'ar', 'de', 'ru']) {
      const block = blocks.get(locale);
      if (!block) { fail(`satellite ${file}: block missing for '${locale}'`); continue; }
      const set = new Set(keysOf(block));
      for (const k of faKeys) if (!set.has(k)) fail(`satellite ${file}: missing key '${k}' in '${locale}'`);
      for (const k of set) if (!faKeys.includes(k)) fail(`satellite ${file}: extra key '${k}' in '${locale}'`);
    }
    for (const locale of LOCALES) {
      const block = blocks.get(locale);
      if (!block) continue;
      for (const k of keysOf(block)) {
        const v = valueOf(block, k);
        if (v === null) { fail(`satellite ${file}: unparsable value for '${k}' in '${locale}'`); continue; }
        if (v.trim().length === 0) fail(`satellite ${file}: empty value for '${k}' in '${locale}'`);
        if (locale !== 'fa') {
          const faPh = placeholders(valueOf(faBlock, k) ?? '');
          const other = placeholders(v);
          if (JSON.stringify(other) !== JSON.stringify(faPh)) {
            fail(`satellite ${file}: placeholder mismatch for '${k}' in '${locale}'`);
          }
        }
      }
    }
  }
} catch (e) {
  fail(`satellite loop failed: ${e instanceof Error ? e.message : String(e)}`);
}

console.log(`i18n satellites: generic parity loop done, ${failures} problem(s) total.`);
process.exit(failures === 0 ? 0 : 1);
