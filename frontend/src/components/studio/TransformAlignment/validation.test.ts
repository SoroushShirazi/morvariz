// ITEM 09 — validation unit tests (pure logic: no DOM, no three.js).
// Covers: uniform scale gates (zero/negative/non-uniform), landmark pair
// verdicts (too-few/duplicate/collinear/poor-distribution/ok), residuals/RMS.
import { describe, expect, it } from 'vitest';
import {
  residualsOf,
  rmsOf,
  validateLandmarkPairs,
  validateNonUniformAttempt,
  validateUniformScale,
} from './validation';
import type { TA_LandmarkPair, TA_Vec3 } from './types';

function pair(s: TA_Vec3, r: TA_Vec3, id: string): TA_LandmarkPair {
  return { id, source: s, reference: r };
}

const TRI: TA_LandmarkPair[] = [
  pair({ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, 'p1'),
  pair({ x: 1, y: 0, z: 0 }, { x: 2, y: 0, z: 0 }, 'p2'),
  pair({ x: 0, y: 1, z: 0 }, { x: 1, y: 1, z: 0 }, 'p3'),
];

describe('scale gates (uniform-first, no auto-fit)', () => {
  it('accepts finite positive uniform scale', () => {
    expect(validateUniformScale(1)).toEqual({ ok: true, scale: 1 });
    expect(validateUniformScale(0.001)).toEqual({ ok: true, scale: 0.001 });
  });
  it('rejects zero / negative / non-finite (no silent mirror/flatten)', () => {
    expect(validateUniformScale(0)).toEqual({ ok: false, reason: 'non-positive' });
    expect(validateUniformScale(-2)).toEqual({ ok: false, reason: 'non-positive' });
    expect(validateUniformScale(NaN)).toEqual({ ok: false, reason: 'non-finite' });
    expect(validateUniformScale(Infinity)).toEqual({ ok: false, reason: 'non-finite' });
  });
  it('rejects non-uniform attempts (measurement-invalidation risk)', () => {
    expect(validateNonUniformAttempt({ x: 1, y: 1, z: 2 })).toEqual({ ok: false, reason: 'non-uniform' });
  });
});

describe('landmark pair validation (rigid-only, never silent scale)', () => {
  it('accepts 3+ well-spread pairs', () => {
    expect(validateLandmarkPairs(TRI)).toEqual({ ok: true });
  });
  it('rejects too-few pairs', () => {
    expect(validateLandmarkPairs(TRI.slice(0, 2))).toEqual({ ok: false, reason: 'too-few' });
  });
  it('rejects non-finite points', () => {
    const bad = [...TRI, pair({ x: NaN, y: 0, z: 1 }, { x: 0, y: 0, z: 0 }, 'p4')];
    expect(validateLandmarkPairs(bad)).toEqual({ ok: false, reason: 'non-finite' });
  });
  it('rejects duplicates (near-zero separation vs spread)', () => {
    const dup: TA_LandmarkPair[] = [
      pair({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, 'a'),
      pair({ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, 'b'),
      pair({ x: 1, y: 1, z: 0 }, { x: 1, y: 1, z: 0 }, 'c'),
    ];
    expect(validateLandmarkPairs(dup)).toEqual({ ok: false, reason: 'duplicate' });
  });
  it('rejects collinear sets (rotation underdetermined)', () => {
    const line: TA_LandmarkPair[] = [
      pair({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, 'a'),
      pair({ x: 1, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, 'b'),
      pair({ x: 2, y: 0, z: 0 }, { x: 2, y: 0, z: 0 }, 'c'),
      pair({ x: 3, y: 0, z: 0 }, { x: 3, y: 0, z: 0 }, 'd'),
    ];
    expect(validateLandmarkPairs(line)).toEqual({ ok: false, reason: 'collinear' });
  });
  it('rejects poor distribution (line-like: two extents < 1% of largest)', () => {
    // Near-line set that still passes the area gate (area² ≈ 2.3e-4 ≫ 5e-8)
    // but is rotation-underdetermined about the line axis.
    const nearLine: TA_LandmarkPair[] = [
      pair({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, 'a'),
      pair({ x: 5, y: 0.001, z: 0 }, { x: 5, y: 0, z: 0 }, 'b'),
      pair({ x: 10, y: 0, z: 0.001 }, { x: 10, y: 0, z: 0 }, 'c'),
      pair({ x: 15, y: 0.002, z: 0 }, { x: 15, y: 0, z: 0 }, 'd'),
    ];
    expect(validateLandmarkPairs(nearLine)).toEqual({ ok: false, reason: 'poor-distribution' });
  });
  it('accepts coplanar sets (one small extent is fine for Kabsch)', () => {
    const sheet: TA_LandmarkPair[] = [
      pair({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, 'a'),
      pair({ x: 5, y: 0, z: 0.001 }, { x: 5, y: 0, z: 0 }, 'b'),
      pair({ x: 0, y: 5, z: -0.001 }, { x: 0, y: 5, z: 0 }, 'c'),
      pair({ x: 5, y: 5, z: 0.002 }, { x: 5, y: 5, z: 0 }, 'd'),
    ];
    expect(validateLandmarkPairs(sheet)).toEqual({ ok: true });
  });
});

describe('residuals + RMS (preview evidence)', () => {
  it('identity rotation + translation gives exact residuals', () => {
    const r: [number, number, number, number, number, number, number, number, number] = [1, 0, 0, 0, 1, 0, 0, 0, 1];
    const res = residualsOf(r, { x: 1, y: 0, z: 0 }, TRI);
    expect(res).toHaveLength(3);
    for (const v of res) expect(v).toBeCloseTo(0, 12);
    expect(rmsOf(res)).toBeCloseTo(0, 12);
  });
  it('RMS aggregates honestly', () => {
    expect(rmsOf([3, 4])).toBeCloseTo(Math.sqrt(25 / 2), 12);
    expect(rmsOf([])).toBe(0);
  });
});
