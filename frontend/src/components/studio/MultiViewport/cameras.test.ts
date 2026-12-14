// ITEM 10 — camera math tests: canonical orientations, fit, near/far,
// aspect guards, orthographic fallback documentation.
import { describe, expect, it } from 'vitest';
import {
  CANONICAL_DIRS,
  aspectFromBounds,
  applyOrientation,
  cameraDistance,
  computeNearFar,
  fitDistance,
  frameCamera,
  resetCameraState,
  resolveProjection,
} from './cameras';

describe('canonical orientations', () => {
  it('every direction is finite and non-degenerate', () => {
    for (const [name, dir] of Object.entries(CANONICAL_DIRS)) {
      const len = Math.hypot(dir[0], dir[1], dir[2]);
      expect(Number.isFinite(len), name).toBe(true);
      expect(len, name).toBeGreaterThan(0);
    }
  });
  it('applyOrientation frames along the requested axis only', () => {
    const center = { x: 0, y: 0, z: 0 };
    const top = applyOrientation(center, 2, 'top');
    expect(top.target).toEqual(center);
    expect(top.position.y).toBeGreaterThan(1);
    expect(Math.abs(top.position.x)).toBeLessThan(0.01);
    const front = applyOrientation(center, 2, 'front');
    expect(front.position.z).toBeGreaterThan(1);
  });
});

describe('fit-to-model', () => {
  it('fitDistance scales with radius and guards degenerate input', () => {
    expect(fitDistance(2)).toBeCloseTo(fitDistance(1) * 2, 12);
    expect(Number.isFinite(fitDistance(0))).toBe(true);
    expect(Number.isFinite(fitDistance(Number.NaN))).toBe(true);
    expect(fitDistance(0)).toBeGreaterThan(0);
  });
  it('frameCamera centers on target with a finite distance', () => {
    const s = frameCamera({ x: 1, y: 2, z: 3 }, 1.5, [0, 0.1, 1.4]);
    expect(s.target).toEqual({ x: 1, y: 2, z: 3 });
    expect(cameraDistance(s)).toBeGreaterThan(0);
    expect(Number.isFinite(cameraDistance(s))).toBe(true);
  });
  it('computeNearFar mirrors the renderer contract (radius/1000, radius*1000)', () => {
    expect(computeNearFar(2)).toEqual({ near: 0.002, far: 2000 });
    // Guards: never 0, never NaN (near floor 0.001, far floor 100).
    expect(computeNearFar(0)).toEqual({ near: 0.001, far: 1000 });
    expect(computeNearFar(0.05)).toEqual({ near: 0.001, far: 100 });
    expect(computeNearFar(Number.NaN).near).toBe(0.001);
  });
  it('aspectFromBounds guards degenerate panes (never NaN/0)', () => {
    expect(aspectFromBounds(800, 600)).toBeCloseTo(4 / 3, 12);
    expect(aspectFromBounds(0, 600)).toBe(1);
    expect(aspectFromBounds(800, 0)).toBe(1);
    expect(aspectFromBounds(-4, 600)).toBe(1);
  });
});

describe('projection support', () => {
  it('perspective resolves cleanly (renderer default)', () => {
    expect(resolveProjection('perspective')).toEqual({ projection: 'perspective', fellBack: false, note: null });
  });
  it('orthographic falls back to perspective with an honest note', () => {
    const out = resolveProjection('orthographic');
    expect(out.projection).toBe('perspective');
    expect(out.fellBack).toBe(true);
    expect(typeof out.note).toBe('string');
  });
  it('reset pose matches the renderer initial pose', () => {
    expect(resetCameraState()).toEqual({
      position: { x: 3, y: 2.2, z: 3.5 },
      target: { x: 0, y: 0, z: 0 },
    });
  });
});
