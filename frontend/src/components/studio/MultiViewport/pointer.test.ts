// ITEM 10 — pointer routing tests: NDC normalization, pane hits,
// active-viewport ownership (no cross-pane leaks), roving focus.
import { describe, expect, it } from 'vitest';
import { nextFocusId, ownsPick, paneAtPoint, routePick, toNDC, touchActionFor } from './pointer';

const rect = { left: 100, top: 50, width: 400, height: 300 };

describe('toNDC', () => {
  it('maps corners and center (y flipped)', () => {
    expect(toNDC(100, 50, rect)).toEqual({ x: -1, y: 1 });
    expect(toNDC(500, 350, rect)).toEqual({ x: 1, y: -1 });
    const center = toNDC(300, 200, rect);
    expect(center?.x).toBeCloseTo(0, 12);
    expect(center?.y).toBeCloseTo(0, 12);
  });
  it('DPR cancels by construction (same NDC at 1x and 3x)', () => {
    expect(toNDC(300, 200, rect, { dpr: 1 })).toEqual(toNDC(300, 200, rect, { dpr: 3 }));
  });
  it('cssZoom normalizes scaled ancestors', () => {
    const zoomed = { left: 100, top: 50, width: 200, height: 150 };
    const at = toNDC(300, 200, zoomed, { cssZoom: 2 });
    expect(at?.x).toBeCloseTo(0, 12);
    expect(at?.y).toBeCloseTo(0, 12);
  });
  it('rejects degenerate rects and non-finite input (never NaN)', () => {
    expect(toNDC(0, 0, { ...rect, width: 0 })).toBeNull();
    expect(toNDC(0, 0, { ...rect, height: -1 })).toBeNull();
    expect(toNDC(Number.NaN, 0, rect)).toBeNull();
    expect(toNDC(0, 0, { ...rect, width: Number.NaN })).toBeNull();
  });
});

describe('pane ownership', () => {
  const panes = [
    { id: 'vp-1', rect: { left: 0, top: 0, width: 400, height: 300 } },
    { id: 'vp-2', rect: { left: 400, top: 0, width: 400, height: 300 } },
  ];
  it('paneAtPoint hits the pane under the pointer (last wins on overlap)', () => {
    expect(paneAtPoint(panes, 100, 100)).toBe('vp-1');
    expect(paneAtPoint(panes, 500, 100)).toBe('vp-2');
    expect(paneAtPoint(panes, 900, 900)).toBeNull();
  });
  it('only the active viewport owns picks (no cross-pane leaks)', () => {
    expect(ownsPick('vp-1', 'vp-1')).toBe(true);
    expect(ownsPick('vp-1', 'vp-2')).toBe(false);
    expect(ownsPick('vp-1', null)).toBe(false);
  });
  it('routePick keeps active-pane picks incl. empty-space deselect', () => {
    expect(routePick('vp-1', 'vp-1', 'model-a')).toBe('model-a');
    expect(routePick('vp-1', 'vp-1', null)).toBeNull();
    expect(routePick('vp-1', 'vp-2', 'model-a')).toBeNull();
    expect(routePick('vp-1', null, 'model-a')).toBeNull();
  });
});

describe('keyboard focus + touch', () => {
  it('nextFocusId roves and wraps; unknown current goes to the edge', () => {
    const ids = ['vp-1', 'vp-2', 'vp-3'];
    expect(nextFocusId(ids, 'vp-1', 1)).toBe('vp-2');
    expect(nextFocusId(ids, 'vp-3', 1)).toBe('vp-1');
    expect(nextFocusId(ids, 'vp-1', -1)).toBe('vp-3');
    expect(nextFocusId(ids, 'nope', 1)).toBe('vp-1');
    expect(nextFocusId([], 'vp-1', 1)).toBeNull();
  });
  it('touch action reflects interaction ownership', () => {
    expect(touchActionFor(true)).toBe('none');
    expect(touchActionFor(false)).toBe('manipulation');
  });
});
