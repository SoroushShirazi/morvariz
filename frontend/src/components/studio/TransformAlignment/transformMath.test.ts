// ITEM 09 — transform math unit tests (pure logic: no DOM, no three.js).
// Covers: composition order, matrix inversion guards, quaternion internal /
// Euler display (order + gimbal), normal matrix, bounding volumes, no drift.
import { describe, expect, it } from 'vitest';
import {
  applyMatrix,
  composeMatrices,
  eulerFromQuat,
  invertTransformMatrix,
  normalMatrixOf,
  quatFromYawPitch,
  recomputeMatrix,
  toColumnMajor,
  transformAabb,
  transformsEqual,
} from './transformMath';
import type { TA_Transform } from './types';

const T0: TA_Transform = { position: { x: 1, y: 2, z: 3 }, yaw: 0, pitch: 0, scale: 1 };

describe('composition order (T_total = outer o inner, inner first)', () => {
  it('translation composes as R_outer*t_inner + t_outer', () => {
    const inner: TA_Transform = { position: { x: 1, y: 0, z: 0 }, yaw: 0, pitch: 0, scale: 1 };
    const outer: TA_Transform = { position: { x: 0, y: 2, z: 0 }, yaw: 0, pitch: 0, scale: 1 };
    const m = composeMatrices(recomputeMatrix(outer)!, recomputeMatrix(inner)!);
    expect(applyMatrix(m, { x: 0, y: 0, z: 0 })).toEqual({ x: 1, y: 2, z: 0 });
  });
  it('yaw-then-translate differs from translate-then-yaw (order matters)', () => {
    const move: TA_Transform = { position: { x: 1, y: 0, z: 0 }, yaw: 0, pitch: 0, scale: 1 };
    const spin: TA_Transform = { position: { x: 0, y: 0, z: 0 }, yaw: Math.PI / 2, pitch: 0, scale: 1 };
    const mm = recomputeMatrix(move)!;
    const sm = recomputeMatrix(spin)!;
    const a = applyMatrix(composeMatrices(sm, mm), { x: 0, y: 0, z: 0 });
    const b = applyMatrix(composeMatrices(mm, sm), { x: 0, y: 0, z: 0 });
    // spin∘move rotates the translated point; move∘spin leaves it on +x.
    expect(a.x).toBeCloseTo(0, 9);
    expect(a.z).toBeCloseTo(-1, 9);
    expect(b).toEqual({ x: 1, y: 0, z: 0 });
  });
});

describe('matrix inversion guards', () => {
  it('inverts a rigid transform (round-trip identity)', () => {
    const t: TA_Transform = { position: { x: 1, y: -2, z: 0.5 }, yaw: 0.7, pitch: -0.3, scale: 2 };
    const m = recomputeMatrix(t)!;
    const inv = invertTransformMatrix(m)!;
    expect(inv).not.toBeNull();
    const back = composeMatrices(m, inv);
    for (let i = 0; i < 16; i++) {
      expect(back[i]).toBeCloseTo(i % 5 === 0 ? 1 : 0, 6);
    }
  });
  it('rejects zero / negative / non-finite / non-uniform scale', () => {
    expect(recomputeMatrix({ ...T0, scale: 0 })).toBeNull();
    expect(recomputeMatrix({ ...T0, scale: -1 })).toBeNull();
    expect(recomputeMatrix({ ...T0, scale: NaN })).toBeNull();
    // Non-uniform smuggled in a raw matrix: inverse refused, never silent.
    const nonUniform = recomputeMatrix({ ...T0, scale: 1 })!;
    nonUniform[0] *= 2;
    expect(invertTransformMatrix(nonUniform)).toBeNull();
  });
  it('rejects non-finite matrices', () => {
    const m = recomputeMatrix(T0)!;
    m[3] = Infinity;
    expect(invertTransformMatrix(m)).toBeNull();
  });
});

describe('quaternion internal, Euler display (R = Ry·Rx)', () => {
  it('round-trips yaw/pitch through the quaternion', () => {
    const q = quatFromYawPitch(0.6, -0.25)!;
    const e = eulerFromQuat(q)!;
    expect(e.gimbal).toBe(false);
    expect((e.yawDeg * Math.PI) / 180).toBeCloseTo(0.6, 9);
    expect((e.pitchDeg * Math.PI) / 180).toBeCloseTo(-0.25, 9);
  });
  it('flags gimbal at pitch = ±90° and anchors yaw', () => {
    const q = quatFromYawPitch(1.2, Math.PI / 2)!;
    const e = eulerFromQuat(q)!;
    expect(e.gimbal).toBe(true);
    expect(e.yawDeg).toBe(0);
    expect(e.pitchDeg).toBeCloseTo(90, 6);
  });
  it('rejects degenerate quaternions', () => {
    expect(eulerFromQuat([0, 0, 0, 0])).toBeNull();
    expect(eulerFromQuat([NaN, 0, 0, 1])).toBeNull();
  });
});

describe('normal matrix + bounding volumes', () => {
  it('normal matrix is R/s (unit rotation over scale)', () => {
    const n = normalMatrixOf({ ...T0, yaw: 0, pitch: 0, scale: 2 })!;
    expect(n[0]).toBeCloseTo(0.5, 12);
    expect(n[4]).toBeCloseTo(0.5, 12);
    expect(n[8]).toBeCloseTo(0.5, 12);
    expect(n[1]).toBeCloseTo(0, 12);
  });
  it('normal matrix refuses guarded-out scale', () => {
    expect(normalMatrixOf({ ...T0, scale: 0 })).toBeNull();
  });
  it('AABB recalculates all 8 corners (correct under 90° yaw)', () => {
    const box = transformAabb(
      { x: 0, y: 0, z: 0 },
      { x: 2, y: 1, z: 1 },
      { position: { x: 0, y: 0, z: 0 }, yaw: Math.PI / 2, pitch: 0, scale: 1 },
    )!;
    // x∈[0,2] rotates onto z: extents swap.
    expect(box.min.x).toBeCloseTo(0, 9);
    expect(box.max.x).toBeCloseTo(1, 9);
    expect(box.min.z).toBeCloseTo(-2, 9);
    expect(box.max.z).toBeCloseTo(0, 9);
  });
  it('AABB rejects inverted bounds', () => {
    expect(
      transformAabb({ x: 1, y: 0, z: 0 }, { x: 0, y: 1, z: 1 }, T0),
    ).toBeNull();
  });
});

describe('no drift + handoff', () => {
  it('recompute of the same state is bit-identical', () => {
    const t: TA_Transform = { position: { x: 0.1, y: 0.2, z: 0.3 }, yaw: 0.5, pitch: 0.1, scale: 1.5 };
    expect(recomputeMatrix(t)).toEqual(recomputeMatrix(t));
  });
  it('q and -q compare equal (same rotation)', () => {
    const a: TA_Transform = { position: { x: 0, y: 0, z: 0 }, quaternion: [0, 0, 0, 1], scale: 1 };
    const b: TA_Transform = { position: { x: 0, y: 0, z: 0 }, quaternion: [0, 0, 0, -1], scale: 1 };
    expect(transformsEqual(a, b)).toBe(true);
  });
  it('column-major handoff transposes exactly once', () => {
    const m = recomputeMatrix(T0)!;
    const c = toColumnMajor(m);
    expect(c[12]).toBeCloseTo(1, 12);
    expect(c[13]).toBeCloseTo(2, 12);
    expect(c[14]).toBeCloseTo(3, 12);
    expect(c[15]).toBe(1);
  });
});
