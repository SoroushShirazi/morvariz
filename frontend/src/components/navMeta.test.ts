// MP03 unit tests: navMeta validation, landing resolution, recents/favorites
// persistence rules, pinned keys. Pure localStorage-backed logic.
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  destPath,
  isFavorite,
  landingPath,
  readFavorites,
  readLanding,
  readNavGroups,
  readPinnedKeys,
  readRecents,
  recordRecent,
  removeFavorite,
  toggleFavorite,
  writeNavGroups,
} from './navMeta';

function installMemoryStorage(prefill: Record<string, string> = {}) {
  const store = new Map<string, string>(Object.entries(prefill));
  const ls = {
    getItem: (k: string) => (store.has(k) ? store.get(k)! : null),
    setItem: (k: string, v: string) => void store.set(k, String(v)),
    removeItem: (k: string) => void store.delete(k),
    clear: () => store.clear(),
    get length() { return store.size; },
    key: (i: number) => [...store.keys()][i] ?? null,
  };
  vi.stubGlobal('localStorage', ls);
  return store;
}

beforeEach(() => {
  installMemoryStorage();
});

describe('landing', () => {
  it('accepts known keys and maps to in-org paths', () => {
    expect(landingPath('production')).toBe('/production');
    expect(landingPath('home')).toBe('');
    expect(landingPath('')).toBeNull();
    expect(landingPath('nope')).toBeNull();
  });

  it('reads a stored landing only when valid', () => {
    installMemoryStorage({ 'dl.navLanding': 'studio' });
    expect(readLanding()).toBe('studio');
    installMemoryStorage({ 'dl.navLanding': '"studio"' });
    expect(readLanding()).toBeNull();
    installMemoryStorage({ 'dl.navLanding': 'hacker' });
    expect(readLanding()).toBeNull();
  });

  it('resolves static dest paths including kebab cases', () => {
    expect(destPath('home')).toBe('');
    expect(destPath('priceLists')).toBe('/price-lists');
    expect(destPath('qualityCenter')).toBe('/quality-center');
    expect(destPath('cases')).toBe('/cases');
    expect(destPath('controlTower')).toBe('/control-tower');
    expect(destPath('orgStructure')).toBe('/org-structure');
    expect(destPath('prescriptions')).toBe('/prescriptions');
    expect(landingPath('prescriptions')).toBe('/prescriptions');
    expect(destPath('nope')).toBeNull();
    expect(destPath(null)).toBeNull();
  });
});

describe('recents', () => {
  it('records in order, dedupes, caps, and scopes by org', () => {
    recordRecent('org-a', 'cases');
    recordRecent('org-a', 'production');
    recordRecent('org-a', 'cases');
    recordRecent('org-b', 'finance');
    const a = readRecents('org-a');
    expect(a.map((e) => e.key)).toEqual(['cases', 'production']);
    expect(readRecents('org-b').map((e) => e.key)).toEqual(['finance']);
    expect(readRecents(null).length).toBeGreaterThanOrEqual(2);
  });

  it('drops unknown keys and malformed payloads instead of repairing them', () => {
    installMemoryStorage({ 'dl.navRecent': JSON.stringify([{ org: 'o', key: 'hacker', at: 1 }]) });
    expect(readRecents('o')).toEqual([]);
    installMemoryStorage({ 'dl.navRecent': 'not-json' });
    expect(readRecents('o')).toEqual([]);
    recordRecent('o', '???' as never);
    expect(readRecents('o')).toEqual([]);
  });
});

describe('favorites', () => {
  it('toggles, persists, scopes by org, and removes', () => {
    expect(toggleFavorite('org-a', 'case', 'c1', 'C-1 Ref')).toBe(true);
    expect(isFavorite('org-a', 'case', 'c1')).toBe(true);
    expect(isFavorite('org-b', 'case', 'c1')).toBe(false);
    expect(readFavorites('org-a')).toHaveLength(1);
    expect(toggleFavorite('org-a', 'case', 'c1', 'C-1 Ref')).toBe(false);
    expect(readFavorites('org-a')).toHaveLength(0);
    toggleFavorite('org-a', 'clinic', 'k1', 'Smile');
    toggleFavorite('org-a', 'case', 'c2', 'C-2');
    removeFavorite('org-a', 'clinic', 'k1');
    expect(readFavorites('org-a').map((f) => f.id)).toEqual(['c2']);
  });

  it('rejects unknown types without throwing', () => {
    expect(toggleFavorite('o', 'invoice' as never, 'x', 'X')).toBe(false);
    expect(readFavorites('o')).toEqual([]);
  });
});

describe('pins', () => {
  it('accepts string arrays capped at 6 and rejects garbage', () => {
    installMemoryStorage({ 'dl.navPins': JSON.stringify(['cases', 'production', 42, null, 'x', 'y', 'z', 'w']) });
    expect(readPinnedKeys()).toEqual(['cases', 'production', 'x', 'y', 'z', 'w']);
    installMemoryStorage({ 'dl.navPins': 'broken' });
    expect(readPinnedKeys()).toEqual([]);
  });
});

describe('group expansion persistence', () => {
  const ids = ['workspace', 'cases', 'production'];
  it('returns null when absent or malformed', () => {
    expect(readNavGroups(ids)).toBeNull();
    installMemoryStorage({ 'dl.navGroups': 'broken' });
    expect(readNavGroups(ids)).toBeNull();
    installMemoryStorage({ 'dl.navGroups': '"workspace"' });
    expect(readNavGroups(ids)).toBeNull();
  });

  it('round-trips expansion and drops unknown ids', () => {
    writeNavGroups(['cases', 'nope', 'production']);
    expect(readNavGroups(ids)).toEqual(['cases', 'production']);
    writeNavGroups([]);
    expect(readNavGroups(ids)).toEqual([]);
  });
});
