// Permission-label governance: every scope in the server catalog must have a
// human label key in all four dictionaries (fa/en/ar/de).
//
// Sources of truth:
//   src/DentalLab.Application/Identity/PermissionCatalog.cs  (scope allow-list)
//   src/lib/permissionLabels.ts                              (scope → key map)
//   src/i18n/strings.ts                                     (localized values)
//
// Run: npm run check:permissions  (also runs from `npm run check:i18n`)
// Exit non-zero and list every missing scope/key if the three drift apart.
import { readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const frontend = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const repo = resolve(frontend, '..');
const LOCALES = ['fa', 'en', 'ar', 'de'];

let failures = 0;
const fail = (msg) => {
  failures += 1;
  console.error(`permissions: ${msg}`);
};

// 1. Authoritative scopes: the `All` set only (PortalCeiling and
//    DentistRolePermissions are subsets, not additions).
const catalogSrc = readFileSync(
  resolve(repo, 'src/DentalLab.Application/Identity/PermissionCatalog.cs'),
  'utf8',
);
const allBody = catalogSrc.match(
  /\bAll\s*=\s*new HashSet<string>\(StringComparer\.Ordinal\)\s*\{([\s\S]*?)\n\s*\};/,
)?.[1];
if (!allBody) {
  console.error('permissions: could not parse PermissionCatalog.All — update scripts/check-permissions.mjs');
  process.exit(1);
}
const scopes = [...allBody.matchAll(/"([^"]+)"/g)].map((m) => m[1]);
// Guard against a silently truncated parse: the catalog is ~140 scopes today.
if (scopes.length < 100) {
  console.error(`permissions: parsed only ${scopes.length} scopes from PermissionCatalog.All — parse looks broken`);
  process.exit(1);
}
if (new Set(scopes).size !== scopes.length) fail('PermissionCatalog.All contains duplicate scopes');

// 2. Client map: 'scope': 'perm_key'.
const mapSrc = readFileSync(resolve(frontend, 'src/lib/permissionLabels.ts'), 'utf8');
const mapped = new Map();
for (const m of mapSrc.matchAll(/'([a-z0-9][a-z0-9.-]*)'\s*:\s*'(perm_[A-Za-z0-9_]+)'/g)) {
  mapped.set(m[1], m[2]);
}
if (mapped.size === 0) {
  console.error('permissions: could not parse PERMISSION_LABELS — update scripts/check-permissions.mjs');
  process.exit(1);
}

// 3. Dictionary key sets per locale (same slicing rules as check-i18n.mjs).
const stringsSrc = readFileSync(resolve(frontend, 'src/i18n/strings.ts'), 'utf8');
function blockOf(locale) {
  const m = stringsSrc.match(new RegExp(`^const ${locale}[^=]*= \\{`, 'm'));
  if (!m || m.index === undefined) throw new Error(`locale block not found: ${locale}`);
  const start = m.index;
  const rest = stringsSrc.slice(start);
  const next = rest.slice(10).match(/\nconst \w+[^=]*= \{/);
  const end = next && next.index !== undefined && next.index > 10 ? next.index + 10 : rest.length;
  return rest.slice(0, end);
}
function keysOf(block) {
  const code = block
    .replace(/\/\/[^\n]*/g, '')
    .replace(/'(?:[^'\\]|\\.)*'/g, "''");
  const keys = new Set();
  for (const m of code.matchAll(/(?:^|[,{])\s*([A-Za-z_][A-Za-z0-9_]*)\s*:/gm)) {
    keys.add(m[1]);
  }
  return keys;
}
function valueOf(block, key) {
  for (const line of block.split('\n')) {
    const idx = line.search(new RegExp(`(^|[,{\\s])${key}\\s*:`));
    if (idx < 0) continue;
    const m = line.slice(idx + key.length + 1).match(/'((?:[^'\\]|\\.)*)'/);
    if (m) return m[1];
  }
  return null;
}

const scopeSet = new Set(scopes);
const byLocale = new Map(LOCALES.map((locale) => [locale, blockOf(locale)]));
const keySets = new Map(LOCALES.map((locale) => [locale, keysOf(byLocale.get(locale))]));

// 4. Map ↔ catalog parity. A stale entry would label a permission that cannot
//    be granted; a missing entry means the UI must fall back to raw scope.
for (const scope of scopeSet) {
  if (!mapped.has(scope)) fail(`no label mapping for scope '${scope}' (add it to src/lib/permissionLabels.ts)`);
}
for (const scope of mapped.keys()) {
  if (!scopeSet.has(scope)) fail(`label mapping for unknown scope '${scope}' (not in PermissionCatalog.All)`);
}

// 5. Mapping key convention: one dedicated key per scope, so a copy/paste error
//    cannot point a scope at another scope's wording.
for (const [scope, key] of mapped) {
  const expected = `perm_${scope.replace(/[.-]/g, '_')}`;
  if (key !== expected) fail(`scope '${scope}' maps to '${key}', expected '${expected}'`);
}

// 6. Every mapped key exists and is non-empty in all four dictionaries.
const counts = new Map(LOCALES.map((locale) => [locale, 0]));
for (const locale of LOCALES) {
  const keys = keySets.get(locale);
  const block = byLocale.get(locale);
  for (const [scope, key] of mapped) {
    if (!keys.has(key)) {
      fail(`missing '${key}' in '${locale}' for scope '${scope}'`);
      continue;
    }
    const value = valueOf(block, key);
    if (value === null) {
      fail(`unparsable '${key}' in '${locale}' for scope '${scope}'`);
      continue;
    }
    if (value.trim().length === 0) {
      fail(`empty '${key}' in '${locale}' for scope '${scope}'`);
      continue;
    }
    counts.set(locale, counts.get(locale) + 1);
  }
}

// 7. Report keys that exist in dictionaries but have no catalog scope. A stale
//    label is dead weight; warn, never fail (the unlabeled badge is not a scope).
const NON_SCOPE_KEYS = new Set(['perm_unlabeled']);
const orphaned = new Set();
for (const locale of LOCALES) {
  const mappedKeys = new Set(mapped.values());
  for (const key of keySets.get(locale)) {
    if (key.startsWith('perm_') && !mappedKeys.has(key) && !NON_SCOPE_KEYS.has(key)) orphaned.add(key);
  }
}
if (orphaned.size > 0) {
  console.warn(
    `permissions: warning — ${orphaned.size} dictionary key(s) have no catalog scope: ${[...orphaned].sort().join(', ')}`,
  );
}

if (failures > 0) {
  console.error(`permissions: ${failures} problem(s); ${scopes.length} catalog scopes checked.`);
  process.exit(1);
}

const summary = LOCALES.map((locale) => `${locale} ${counts.get(locale)}/${scopes.length}`).join(', ');
console.log(`permissions: ${scopes.length} scopes labelled in all locales (${summary}).`);
