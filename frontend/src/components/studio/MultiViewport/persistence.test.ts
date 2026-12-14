// ITEM 10 — persistence tests: versioning, safe defaults, scope keys,
// pointer/buffer exclusion.
import { describe, expect, it } from 'vitest';
import { defaultPersisted, loadMultiViewport, saveMultiViewport, scopeKey } from './persistence';
import type { StorageLike } from './persistence';

function memory(): StorageLike & { bag: Record<string, string> } {
  const bag: Record<string, string> = {};
  return {
    bag,
    getItem: (k) => (k in bag ? bag[k] : null),
    setItem: (k, v) => {
      bag[k] = v;
    },
  };
}

const scope = { userId: 'u1', caseId: 'c9', sessionId: 's3' };

describe('scope keys', () => {
  it('is stable and segments user/case/session', () => {
    expect(scopeKey(scope)).toBe(scopeKey({ ...scope }));
    expect(scopeKey(scope)).toBe('dl.multiview.v1.u:u1.c:c9.s:s3');
    expect(scopeKey(scope)).not.toBe(scopeKey({ ...scope, caseId: 'other' }));
    expect(scopeKey({})).toBe('dl.multiview.v1.u:shared.c:shared.s:shared');
  });
});

describe('save/load round-trip', () => {
  it('persists layout/camera/sync and only that', () => {
    const store = memory();
    saveMultiViewport(store, scope, {
      layout: 'quad',
      activeViewportId: 'vp-3',
      syncMode: 'full',
      cameras: {
        'vp-1': { state: { position: { x: 1, y: 2, z: 3 }, target: { x: 0, y: 0, z: 0 } }, projection: 'perspective' },
        'vp-2': { state: null, projection: 'perspective' },
      },
    });
    const loaded = loadMultiViewport(store, scope);
    expect(loaded?.layout).toBe('quad');
    expect(loaded?.activeViewportId).toBe('vp-3');
    expect(loaded?.syncMode).toBe('full');
    expect(loaded?.cameras['vp-1'].position).toEqual({ x: 1, y: 2, z: 3 });
    // Null poses are not persisted at all (no pointer/buffer-shaped data).
    expect('vp-2' in (loaded?.cameras ?? {})).toBe(false);
    const raw = store.bag[scopeKey(scope)];
    expect(raw).not.toContain('buffer');
    expect(raw).not.toContain('pointer');
    expect(raw).not.toContain('geometry');
  });
  it('missing data loads as null (caller falls back to safe defaults)', () => {
    expect(loadMultiViewport(memory(), scope)).toBeNull();
    expect(defaultPersisted().layout).toBe('single');
    expect(defaultPersisted().syncMode).toBe('off');
  });
  it('corrupt JSON, bad version and bad enums load as null', () => {
    const store = memory();
    store.bag[scopeKey(scope)] = '{nope';
    expect(loadMultiViewport(store, scope)).toBeNull();
    store.bag[scopeKey(scope)] = JSON.stringify({ ...defaultPersisted(), version: 999 });
    expect(loadMultiViewport(store, scope)).toBeNull();
    store.bag[scopeKey(scope)] = JSON.stringify({ ...defaultPersisted(), layout: 'sideways' });
    expect(loadMultiViewport(store, scope)).toBeNull();
    store.bag[scopeKey(scope)] = JSON.stringify({ ...defaultPersisted(), syncMode: 'everything' });
    expect(loadMultiViewport(store, scope)).toBeNull();
  });
  it('a throwing storage never breaks the workspace', () => {
    const broken: StorageLike = {
      getItem: () => { throw new Error('denied'); },
      setItem: () => { throw new Error('full'); },
    };
    expect(loadMultiViewport(broken, scope)).toBeNull();
    expect(() =>
      saveMultiViewport(broken, scope, { layout: 'single', activeViewportId: 'vp-1', syncMode: 'off', cameras: {} }),
    ).not.toThrow();
  });
});
