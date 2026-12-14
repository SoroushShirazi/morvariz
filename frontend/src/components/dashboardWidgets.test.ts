// MP04 unit tests: dashboard widget registry defaults, layout validation,
// forward-compat append happens in Home (not here), malformed drops.
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  DASHBOARD_WIDGETS,
  clearDashboardLayout,
  defaultDashboardLayout,
  readDashboardLayout,
  writeDashboardLayout,
} from './dashboardWidgets';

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

describe('registry', () => {
  it('has 15 stable widget ids with no duplicates', () => {
    const ids = DASHBOARD_WIDGETS.map((w) => w.id);
    expect(ids).toHaveLength(15);
    expect(new Set(ids).size).toBe(15);
  });

  it('restricted default hides admin-only widgets', () => {
    const full = defaultDashboardLayout(false);
    const restricted = defaultDashboardLayout(true);
    expect(full).toHaveLength(15);
    expect(restricted.length).toBeLessThan(15);
    expect(restricted).not.toContain('kpis');
    expect(restricted).not.toContain('quality');
    expect(restricted).not.toContain('teamWorkload');
    expect(restricted).not.toContain('activity');
    expect(restricted).not.toContain('commercial');
    expect(restricted).toContain('operations');
    expect(restricted).toContain('blocked');
  });
});

describe('persistence', () => {
  it('round-trips a custom order', () => {
    writeDashboardLayout(['blocked', 'operations', 'setup']);
    expect(readDashboardLayout()).toEqual(['blocked', 'operations', 'setup']);
  });

  it('drops unknown ids and collapses duplicates', () => {
    installMemoryStorage({ 'dl.dashboard': JSON.stringify({ v: 1, ids: ['blocked', 'nope', 'blocked', 'operations'] }) });
    expect(readDashboardLayout()).toEqual(['blocked', 'operations']);
  });

  it('returns null for missing, malformed, or empty layouts', () => {
    expect(readDashboardLayout()).toBeNull();
    installMemoryStorage({ 'dl.dashboard': 'broken' });
    expect(readDashboardLayout()).toBeNull();
    installMemoryStorage({ 'dl.dashboard': JSON.stringify({ v: 1, ids: [] }) });
    expect(readDashboardLayout()).toBeNull();
    installMemoryStorage({ 'dl.dashboard': JSON.stringify({ v: 1, ids: 'nope' }) });
    expect(readDashboardLayout()).toBeNull();
  });

  it('clears to empty (→ role default on next read path)', () => {
    writeDashboardLayout(['blocked']);
    clearDashboardLayout();
    expect(readDashboardLayout()).toBeNull();
  });
});
