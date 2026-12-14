// ITEM 03 — Exploded View unit tests (pure logic: no DOM, no three.js).
// Covers the STEP B/C+D reversibility contract: deterministic layout,
// coincident-center fallback, exact snapshot restore, no-accumulation,
// selection-sync safety, scope wipe, and compare-pane merge helpers.
import { describe, expect, it } from 'vitest';
import {
  boundsCacheKey,
  clampAmount,
  coincidentFallbackDir,
  computeAssemblyCenter,
  computeExplodeOffsets,
  explodeBaseDistance,
  offsetLengths,
  sanitizeVec,
} from './layout';
import type { ModelBounds } from './types';
import {
  applyOffsetsToSnapshots,
  restoreTransforms,
  takeTransformSnapshots,
} from './snapshots';
import { explodedViewReducer, initialExplodedViewState } from './store';
import {
  boundsFromBoxes,
  explodeScopeKey,
  mergeExplodePositions,
  mergeExplodeVisibility,
  selectEligibleIds,
} from './integration';

function bounds(id: string, cx: number, cy: number, cz: number, s = 2): ModelBounds {
  return { id, center: { x: cx, y: cy, z: cz }, size: { x: s, y: s, z: s } };
}

describe('computeAssemblyCenter', () => {
  it('averages centers component-wise', () => {
    expect(
      computeAssemblyCenter([bounds('a', 0, 0, 0), bounds('b', 2, 4, 6)]),
    ).toEqual({ x: 1, y: 2, z: 3 });
  });
  it('is origin for an empty set', () => {
    expect(computeAssemblyCenter([])).toEqual({ x: 0, y: 0, z: 0 });
  });
});

describe('explodeBaseDistance', () => {
  it('scales with the largest model extent', () => {
    expect(explodeBaseDistance([bounds('a', 0, 0, 0, 2), bounds('b', 5, 0, 0, 4)])).toBeCloseTo(3, 12);
  });
  it('falls back to 1 unit for degenerate bounds (never 0, never NaN)', () => {
    const d = explodeBaseDistance([bounds('a', 0, 0, 0, 0)]);
    expect(d).toBe(1);
    expect(Number.isFinite(d)).toBe(true);
  });
});

describe('computeExplodeOffsets radial', () => {
  const pair = [bounds('upper', -3, 0, 0), bounds('lower', 3, 0, 0)];
  it('is deterministic and order-independent', () => {
    const fwd = computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y' });
    const rev = computeExplodeOffsets([...pair].reverse(), { strategy: 'radial', direction: 'y' });
    expect(fwd).toEqual(rev);
    expect(computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y' })).toEqual(fwd);
  });
  it('pushes models apart along their assembly arms', () => {
    const out = computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y', amount: 1 });
    expect(out.upper.x).toBeLessThan(0);
    expect(out.lower.x).toBeGreaterThan(0);
    expect(out.upper.y).toBeCloseTo(0, 12);
  });
  it('scales linearly with amount', () => {
    const one = computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y', amount: 1 });
    const two = computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y', amount: 2 });
    expect(two.upper.x).toBeCloseTo(one.upper.x * 2, 12);
  });
  it('handles coincident centers without NaN (golden-angle fallback)', () => {
    const same = [bounds('upper', 1, 1, 1), bounds('lower', 1, 1, 1), bounds('die', 1, 1, 1)];
    const out = computeExplodeOffsets(same, { strategy: 'radial', direction: 'y', amount: 1 });
    for (const v of Object.values(out)) {
      expect(Number.isFinite(v.x) && Number.isFinite(v.y) && Number.isFinite(v.z)).toBe(true);
      expect(Math.hypot(v.x, v.y, v.z)).toBeGreaterThan(0);
    }
    // Distinct fan directions: no two offsets are equal.
    const keys = Object.keys(out);
    expect(out[keys[0]]).not.toEqual(out[keys[1]]);
    expect(out[keys[1]]).not.toEqual(out[keys[2]]);
  });
  it('keeps a lone model assembled', () => {
    expect(
      computeExplodeOffsets([bounds('solo', 5, 5, 5)], { strategy: 'radial', direction: 'y' }),
    ).toEqual({ solo: { x: 0, y: 0, z: 0 } });
  });
  it('returns zero vectors for amount 0', () => {
    const out = computeExplodeOffsets(pair, { strategy: 'radial', direction: 'y', amount: 0 });
    expect(out).toEqual({ upper: { x: 0, y: 0, z: 0 }, lower: { x: 0, y: 0, z: 0 } });
  });
});

describe('computeExplodeOffsets axis', () => {
  it('stacks models symmetrically in id-sorted rank order', () => {
    const list = [bounds('b', 0, 0, 0), bounds('a', 0, 0, 0), bounds('c', 0, 0, 0)];
    const out = computeExplodeOffsets(list, { strategy: 'axis', direction: 'y', amount: 1 });
    const base = explodeBaseDistance(list);
    expect(out.a).toEqual({ x: 0, y: -base, z: 0 });
    expect(out.b).toEqual({ x: 0, y: 0, z: 0 });
    expect(out.c).toEqual({ x: 0, y: base, z: 0 });
  });
  it('uses only the chosen axis (RTL never mirrors coordinates)', () => {
    const out = computeExplodeOffsets(
      [bounds('a', 0, 0, 0), bounds('b', 9, 9, 9)],
      { strategy: 'axis', direction: 'x', amount: 1 },
    );
    expect(out.a.y).toBe(0);
    expect(out.a.z).toBe(0);
    expect(out.b.y).toBe(0);
    expect(out.b.z).toBe(0);
    expect(out.a.x).toBeLessThan(out.b.x);
  });
});

describe('layout guards', () => {
  it('clamps amount to 0..3 and defaults non-finite to 1', () => {
    expect(clampAmount(5)).toBe(3);
    expect(clampAmount(-2)).toBe(0);
    expect(clampAmount(Number.NaN)).toBe(1);
  });
  it('sanitizes non-finite components to 0', () => {
    expect(sanitizeVec({ x: Number.NaN, y: Infinity, z: 1 })).toEqual({ x: 0, y: 0, z: 1 });
    expect(Object.is(sanitizeVec({ x: -0, y: -0, z: -0 }).x, 0)).toBe(true);
  });
  it('coincident fallback is always a finite unit-ish vector', () => {
    for (let i = 0; i < 8; i++) {
      const d = coincidentFallbackDir(i);
      const len = Math.hypot(d.x, d.y, d.z);
      expect(Number.isFinite(len)).toBe(true);
      expect(len).toBeCloseTo(1, 12);
    }
  });
  it('offsetLengths reports finite lengths', () => {
    const out = computeExplodeOffsets(
      [bounds('a', -2, 0, 0), bounds('b', 2, 0, 0)],
      { strategy: 'radial', direction: 'y' },
    );
    for (const l of Object.values(offsetLengths(out))) {
      expect(Number.isFinite(l)).toBe(true);
      expect(l).toBeGreaterThan(0);
    }
  });
  it('boundsCacheKey is stable and invalidates on model change', () => {
    const a = [bounds('x', 0, 0, 0), bounds('y', 1, 1, 1)];
    const same = [bounds('y', 1, 1, 1), bounds('x', 0, 0, 0)];
    expect(boundsCacheKey(a)).toBe(boundsCacheKey(same));
    expect(boundsCacheKey(a)).not.toBe(boundsCacheKey([bounds('x', 0, 0, 0)]));
    expect(boundsCacheKey(a)).not.toBe(boundsCacheKey([bounds('x', 0, 0, 1), bounds('y', 1, 1, 1)]));
  });
});

describe('snapshots: exact capture and restore', () => {
  const models = [
    {
      id: 'upper',
      position: { x: 1, y: 2, z: 3 },
      rotationY: 0.5,
      rotationX: -0.25,
      scale: 2,
      quaternion: [0, 0.707, 0, 0.707] as [number, number, number, number],
      locked: true,
      visible: false,
    },
    {
      id: 'lower',
      position: { x: 0, y: 0, z: 0 },
      rotationY: 0,
      rotationX: 0,
      visible: true,
    },
  ];
  it('round-trips every field bit-for-bit', () => {
    const snaps = takeTransformSnapshots(models);
    expect(snaps.upper.scale).toBe(2);
    expect(snaps.upper.quaternion).toEqual([0, 0.707, 0, 0.707]);
    expect(snaps.upper.locked).toBe(true);
    expect(snaps.upper.visible).toBe(false);
    expect(snaps.lower.scale).toBe(1);
    expect(snaps.lower.quaternion).toBeNull();
    const restored = restoreTransforms(snaps);
    expect(restored).toEqual({
      upper: {
        position: { x: 1, y: 2, z: 3 },
        rotationY: 0.5,
        rotationX: -0.25,
        scale: 2,
        quaternion: [0, 0.707, 0, 0.707],
        locked: true,
        visible: false,
      },
      lower: {
        position: { x: 0, y: 0, z: 0 },
        rotationY: 0,
        rotationX: 0,
        scale: 1,
        quaternion: null,
        locked: false,
        visible: true,
      },
    });
  });
  it('deep-copies: mutating a restore never corrupts the snapshot', () => {
    const snaps = takeTransformSnapshots(models);
    const restored = restoreTransforms(snaps);
    restored.upper.position.x = 999;
    (restored.upper.quaternion as number[])[0] = 999;
    expect(snaps.upper.position.x).toBe(1);
    expect(snaps.upper.quaternion?.[0]).toBe(0);
  });
  it('applies offsets from the snapshot base, never += (no accumulation)', () => {
    const snaps = takeTransformSnapshots(models);
    const offsets = { upper: { x: 10, y: 0, z: 0 } };
    const once = applyOffsetsToSnapshots(snaps, offsets);
    expect(once.upper).toEqual({ x: 11, y: 2, z: 3 });
    // A second application from the same snapshots yields the same result —
    // re-entry can never stack on top of a previous session.
    expect(applyOffsetsToSnapshots(snaps, offsets)).toEqual(once);
    // Models added mid-session (no snapshot) stay put instead of jumping.
    expect(once).not.toHaveProperty('lower');
  });
});

describe('store: one store transitions', () => {
  const snaps = takeTransformSnapshots([
    { id: 'a', position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0, visible: true },
  ]);
  it('ENTER captures fresh snapshots and clears isolation', () => {
    const s1 = explodedViewReducer(initialExplodedViewState, {
      type: 'ENTER',
      activeModelId: 'a',
      snapshots: snaps,
    });
    expect(s1.mode).toBe('on');
    expect(s1.snapshots).toEqual(snaps);
    expect(s1.activeModelId).toBe('a');
    // Re-entry replaces snapshots wholesale (never accumulates).
    const s2 = explodedViewReducer(
      { ...s1, isolated: 'a', hidden: ['b'] },
      { type: 'ENTER', activeModelId: 'a', snapshots: {} },
    );
    expect(s2.snapshots).toEqual({});
    expect(s2.isolated).toBeNull();
    expect(s2.hidden).toEqual([]);
  });
  it('EXIT keeps snapshots for audit but clears transient flags', () => {
    const on = explodedViewReducer(initialExplodedViewState, {
      type: 'ENTER',
      activeModelId: 'a',
      snapshots: snaps,
    });
    const off = explodedViewReducer({ ...on, isolated: 'a', hidden: ['b'] }, { type: 'EXIT' });
    expect(off.mode).toBe('off');
    expect(off.snapshots).toEqual(snaps);
    expect(off.isolated).toBeNull();
    expect(off.hidden).toEqual([]);
  });
  it('SYNC_SELECTION mirrors selection; deselect corrupts nothing', () => {
    const on = explodedViewReducer(initialExplodedViewState, {
      type: 'ENTER',
      activeModelId: 'a',
      snapshots: snaps,
    });
    const sel = explodedViewReducer(on, { type: 'SYNC_SELECTION', selected: 'a' });
    expect(sel.selected).toBe('a');
    const desel = explodedViewReducer(sel, { type: 'SYNC_SELECTION', selected: null });
    expect(desel.selected).toBeNull();
    expect(desel.mode).toBe('on');
    expect(desel.snapshots).toEqual(snaps);
  });
  it('TOGGLE_ISOLATE solos eligible ids and refuses locked ones', () => {
    const on = explodedViewReducer(initialExplodedViewState, {
      type: 'ENTER',
      activeModelId: 'a',
      snapshots: snaps,
    });
    const solo = explodedViewReducer(on, {
      type: 'TOGGLE_ISOLATE',
      id: 'a',
      eligibleIds: ['a', 'b'],
    });
    expect(solo.isolated).toBe('a');
    expect(solo.hidden).toEqual(['b']);
    const released = explodedViewReducer(solo, {
      type: 'TOGGLE_ISOLATE',
      id: 'a',
      eligibleIds: ['a', 'b'],
    });
    expect(released.isolated).toBeNull();
    expect(released.hidden).toEqual([]);
    // Locked model (outside the eligible set) is refused without state change.
    expect(
      explodedViewReducer(on, { type: 'TOGGLE_ISOLATE', id: 'locked', eligibleIds: ['a'] }),
    ).toBe(on);
  });
  it('RESET_DEFAULTS restores layout prefs but keeps the session', () => {
    const on = explodedViewReducer(initialExplodedViewState, {
      type: 'ENTER',
      activeModelId: 'a',
      snapshots: snaps,
    });
    const tweaked = explodedViewReducer(
      explodedViewReducer(
        explodedViewReducer(on, { type: 'SET_AMOUNT', amount: 2.5 }),
        { type: 'SET_STRATEGY', strategy: 'axis' },
      ),
      { type: 'SET_DIRECTION', direction: 'z' },
    );
    const reset = explodedViewReducer(tweaked, { type: 'RESET_DEFAULTS' });
    expect(reset.amount).toBe(1);
    expect(reset.strategy).toBe('radial');
    expect(reset.direction).toBe('y');
    expect(reset.mode).toBe('on');
    expect(reset.snapshots).toEqual(snaps);
  });
  it('WIPE returns to initial (case/model switch clears everything)', () => {
    const busy = explodedViewReducer(
      explodedViewReducer(initialExplodedViewState, {
        type: 'ENTER',
        activeModelId: 'a',
        snapshots: snaps,
      }),
      { type: 'SYNC_SELECTION', selected: 'a' },
    );
    expect(explodedViewReducer(busy, { type: 'WIPE' })).toEqual(initialExplodedViewState);
  });
  it('SET_AMOUNT clamps through the reducer', () => {
    const s = explodedViewReducer(initialExplodedViewState, { type: 'SET_AMOUNT', amount: 9 });
    expect(s.amount).toBe(3);
  });
});

describe('integration helpers', () => {
  it('selectEligibleIds keeps visible unlocked whole files only', () => {
    expect(
      selectEligibleIds([
        { id: 'a', visible: true },
        { id: 'b', visible: true, locked: true },
        { id: 'c', visible: false },
      ]),
    ).toEqual(['a']);
  });
  it('mergeExplodePositions applies derived positions, keeps others identical', () => {
    const models = [
      { id: 'a', position: { x: 0, y: 0, z: 0 } },
      { id: 'b', position: { x: 5, y: 5, z: 5 } },
    ];
    const merged = mergeExplodePositions(models, { a: { x: 1, y: 0, z: 0 } });
    expect(merged[0].position).toEqual({ x: 1, y: 0, z: 0 });
    expect(merged[1]).toBe(models[1]);
    // Same array identity when nothing applies (compare panes stay in sync).
    expect(mergeExplodePositions(models, {})).toBe(models);
  });
  it('mergeExplodeVisibility solos the isolated model only while active', () => {
    const models = [
      { id: 'a', visible: true },
      { id: 'b', visible: true },
    ];
    expect(mergeExplodeVisibility(models, false, 'a', ['b'])).toBe(models);
    expect(mergeExplodeVisibility(models, true, null, [])).toBe(models);
    const solo = mergeExplodeVisibility(models, true, 'a', ['b']);
    expect(solo).toEqual([
      { id: 'a', visible: true },
      { id: 'b', visible: false },
    ]);
  });
  it('explodeScopeKey changes on case or model-set change', () => {
    expect(explodeScopeKey('c1', ['a', 'b'])).toBe(explodeScopeKey('c1', ['b', 'a']));
    expect(explodeScopeKey('c1', ['a'])).not.toBe(explodeScopeKey('c1', ['a', 'b']));
    expect(explodeScopeKey('c1', ['a'])).not.toBe(explodeScopeKey('c2', ['a']));
    expect(explodeScopeKey(null, ['a'])).not.toBe(explodeScopeKey('c1', ['a']));
  });
  it('boundsFromBoxes skips missing boxes and copies values', () => {
    const out = boundsFromBoxes(['a', 'b'], (id) =>
      id === 'a' ? { center: { x: 1, y: 0, z: 0 }, size: { x: 2, y: 2, z: 2 } } : null,
    );
    expect(out).toHaveLength(1);
    expect(out[0].id).toBe('a');
  });
});
