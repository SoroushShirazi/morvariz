// ITEM 04 — Clipping unit tests (pure logic: no DOM, no three.js).
// Covers STEP B/C+D: plane equation n·p+d=0, axis primary, invalid rejection,
// %↔world mapping (Studio parity), stable ids, drift-free recompute,
// intersection semantics, presets, store transitions, adapter gating.
import { describe, expect, it } from 'vitest';
import {
  axisNormal,
  axisOfNormal,
  axisPlaneEquation,
  clampAt,
  combineRendererPlanes,
  isAxisAligned,
  newClipId,
  normalizeNormal,
  percentToWorldOffset,
  sanitizeVec,
  validatePlane,
  worldOffsetToPercent,
} from './planeMath';
import { clippingReducer, clipScopeKey, initialClippingState } from './store';
import { CLIP_PRESETS, presetById } from './presets';
import { toRendererPlanes } from './integration';

describe('plane equation', () => {
  it('axis planes use the ModelViewport pool formula', () => {
    expect(axisPlaneEquation('y', 2, false)).toEqual({ normal: { x: 0, y: -1, z: 0 }, constant: 2 });
    expect(axisPlaneEquation('y', 2, true)).toEqual({ normal: { x: 0, y: 1, z: 0 }, constant: -2 });
    expect(axisPlaneEquation('x', -1, false)?.normal).toEqual({ x: -1, y: 0, z: 0 });
  });
  it('rejects non-finite offsets', () => {
    expect(axisPlaneEquation('y', Number.NaN, false)).toBeNull();
    expect(axisPlaneEquation('y', Infinity, false)).toBeNull();
  });
  it('normalizes and rejects zero/NaN/inf normals (no drift source)', () => {
    expect(normalizeNormal({ x: 0, y: 0, z: 0 })).toBeNull();
    expect(normalizeNormal({ x: NaN, y: 0, z: 0 })).toBeNull();
    expect(normalizeNormal({ x: Infinity, y: 0, z: 0 })).toBeNull();
    expect(normalizeNormal({ x: 0, y: 3, z: 4 })).toEqual({ x: 0, y: 0.6, z: 0.8 });
  });
  it('validates unit normals only', () => {
    expect(validatePlane({ x: 0, y: -1, z: 0 }, 2)).toBe(true);
    expect(validatePlane({ x: 0, y: -2, z: 0 }, 2)).toBe(false);
    expect(validatePlane({ x: NaN, y: 0, z: 0 }, 0)).toBe(false);
    expect(validatePlane({ x: 0, y: 1, z: 0 }, NaN)).toBe(false);
  });
  it('axis alignment is exact-only; tilted normals are not axis planes', () => {
    expect(isAxisAligned({ x: 0, y: -1, z: 0 })).toBe(true);
    expect(isAxisAligned({ x: 0.7071, y: -0.7071, z: 0 })).toBe(false);
    expect(axisOfNormal({ x: 0, y: 1, z: 0 })).toBe('y');
    expect(axisOfNormal({ x: 0.5, y: 0.5, z: 0 })).toBeNull();
  });
  it('axisNormal never mirrors for RTL (sign logic fixed)', () => {
    expect(axisNormal('x', false)).toEqual({ x: -1, y: 0, z: 0 });
    expect(axisNormal('z', true)).toEqual({ x: 0, y: 0, z: 1 });
  });
});

describe('% ↔ world mapping (Studio parity)', () => {
  it('at=50 is the centre, at=0/+100 are the +/− extents', () => {
    expect(percentToWorldOffset(50, 10)).toBeCloseTo(0, 12);
    expect(percentToWorldOffset(0, 10)).toBeCloseTo(5, 12);
    expect(percentToWorldOffset(100, 10)).toBeCloseTo(-5, 12);
  });
  it('round-trips without drift', () => {
    for (const at of [0, 12.5, 33, 50, 87, 100]) {
      expect(worldOffsetToPercent(percentToWorldOffset(at, 8), 8)).toBeCloseTo(at, 9);
    }
  });
  it('clamps and defaults safely', () => {
    expect(clampAt(NaN)).toBe(50);
    expect(clampAt(-5)).toBe(0);
    expect(clampAt(140)).toBe(100);
    expect(percentToWorldOffset(50, 0)).toBe(0);
    expect(worldOffsetToPercent(1, 0)).toBe(50);
    expect(sanitizeVec({ x: NaN, y: Infinity, z: -0 })).toEqual({ x: 0, y: 0, z: 0 });
  });
});

describe('stable ids + intersection semantics', () => {
  it('ids are unique opaque strings, never indices', () => {
    const a = newClipId();
    const b = newClipId();
    expect(a).not.toBe(b);
    expect(a.startsWith('clip-')).toBe(true);
  });
  it('combine is order-independent (intersection of kept halves)', () => {
    const planes = [
      { offset: 1, axis: 'y' as const, flip: false },
      { offset: -2, axis: 'x' as const, flip: true },
    ];
    expect(combineRendererPlanes(planes)).toEqual(combineRendererPlanes([...planes].reverse()));
  });
});

describe('presets', () => {
  it('front/side/horizontal pin axis + centre', () => {
    expect(CLIP_PRESETS.map((p) => p.id)).toEqual(['front', 'side', 'horizontal']);
    expect(presetById('front')).toMatchObject({ axis: 'z', at: 50 });
    expect(presetById('side')).toMatchObject({ axis: 'x', at: 50 });
    expect(presetById('horizontal')).toMatchObject({ axis: 'y', at: 50 });
    expect(presetById('nope')).toBeNull();
  });
  it('offsets recompute from current bounds (no cached world drift)', () => {
    expect(presetById('front')!.offsetFor(10)).toBeCloseTo(0, 12);
    expect(presetById('side')!.offsetFor(4)).toBeCloseTo(0, 12);
  });
});

describe('store transitions', () => {
  it('ACTIVATE creates one stable plane; re-ACTIVATE never duplicates', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    expect(on.active).toBe(true);
    expect(on.planes).toHaveLength(1);
    const id = on.planes[0].id;
    const again = clippingReducer(on, { type: 'ACTIVATE' });
    expect(again.planes).toHaveLength(1);
    expect(again.planes[0].id).toBe(id);
  });
  it('SET_AT recomputes offset from state (never +=)', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    const id = on.planes[0].id;
    const moved = clippingReducer(on, { type: 'SET_AT', id, at: 0, size: 10 });
    expect(moved.planes[0].offset).toBeCloseTo(5, 12);
    expect(clippingReducer(moved, { type: 'SET_AT', id, at: 0, size: 10 }).planes[0].offset).toBeCloseTo(5, 12);
  });
  it('INVERT flips the kept half-space and re-derives the normal', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'x', size: 4 });
    const id = on.planes[0].id;
    const inv = clippingReducer(on, { type: 'INVERT', id });
    expect(inv.planes[0].inverted).toBe(true);
    expect(inv.planes[0].normal).toEqual({ x: 1, y: 0, z: 0 });
  });
  it('RESET_ALL recentres without touching locked planes', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    const id = on.planes[0].id;
    const moved = clippingReducer(on, { type: 'SET_AT', id, at: 10, size: 10 });
    const locked = clippingReducer(moved, { type: 'SET_LOCKED', id, locked: true });
    const reset = clippingReducer(locked, { type: 'RESET_ALL' });
    expect(reset.planes[0].at).toBe(10);
  });
  it('REMOVE keeps a valid active id; EXIT/WIPE clear everything', () => {
    const a = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    const b = clippingReducer(a, { type: 'ADD_PLANE', axis: 'x', size: 6 });
    expect(b.planes).toHaveLength(2);
    const removed = clippingReducer(b, { type: 'REMOVE_PLANE', id: b.activePlaneId! });
    expect(removed.activePlaneId).toBe(removed.planes[0].id);
    expect(clippingReducer(b, { type: 'EXIT' }).planes).toEqual([]);
    expect(clippingReducer(b, { type: 'WIPE' })).toEqual({ ...initialClippingState, affectedModelIds: [] });
  });
  it('SYNC_SELECTION(null) corrupts nothing (Item02 helpers never select)', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE' });
    expect(clippingReducer(on, { type: 'SYNC_SELECTION', selected: null })).toBe(on);
  });
  it('scope key changes on case or model-set change', () => {
    expect(clipScopeKey('c1', ['a', 'b'])).toBe(clipScopeKey('c1', ['b', 'a']));
    expect(clipScopeKey('c1', ['a'])).not.toBe(clipScopeKey('c1', ['a', 'b']));
    expect(clipScopeKey('c1', ['a'])).not.toBe(clipScopeKey('c2', ['a']));
  });
});

describe('adapter gating', () => {
  it('inactive clears the renderer (null)', () => {
    expect(toRendererPlanes(initialClippingState)).toMatchObject({ planes: null, reason: 'inactive' });
  });
  it('single mode forwards the first enabled plane', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    const res = toRendererPlanes(on);
    expect(res.unsupported).toBe(false);
    expect(res.planes).toHaveLength(1);
    expect(res.planes![0]).toMatchObject({ axis: 'y', flip: false });
  });
  it('all-disabled yields a clean clear (not unsupported)', () => {
    const on = clippingReducer(initialClippingState, { type: 'ACTIVATE', axis: 'y', size: 10 });
    const off = clippingReducer(on, { type: 'SET_ENABLED', id: on.planes[0].id, enabled: false });
    expect(toRendererPlanes(off)).toMatchObject({ planes: null, reason: 'none-enabled', unsupported: false });
  });
  it('non-finite offsets refuse with a controlled reason', () => {
    const bad = {
      ...initialClippingState,
      active: true,
      planes: [{
        id: 'clip-x', enabled: true, axis: 'y' as const, normal: { x: 0, y: -1, z: 0 },
        offset: NaN, at: 50, position: { x: 0, y: 0, z: 0 }, orientation: { x: 0, y: 0, z: 0 },
        space: 'world' as const, inverted: false, helper: false, locked: false, presetId: null,
      }],
      activePlaneId: 'clip-x',
      affectedModelIds: [],
    };
    expect(toRendererPlanes(bad).unsupported).toBe(true);
  });
});
