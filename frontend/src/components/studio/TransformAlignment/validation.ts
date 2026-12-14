// ITEM 09 — validation guards (pure, no DOM, no three.js).
//
//   * Scale: uniform-first. Non-uniform input is REJECTED here (measurement
//     invalidation risk); negative/zero/non-finite scale is rejected (no
//     silent mirror, no flatten-to-plane). No auto-fit scaling exists.
//   * Landmark pairs: ≥3, finite, no duplicates (within eps relative to the
//     cloud spread), non-collinear, and well-distributed (poor-distribution
//     warning when the smallest principal spread is tiny vs the largest).
//     Never silently scales: the solver contract is rigid-only (rotation +
//     translation); scale stays exactly 1 through alignment.
//   * Failed runs never overwrite: validate-then-solve returns null on
//     invalid input and the store keeps the previous valid record.

import type { TA_LandmarkPair, TA_Vec3 } from './types';
import { isFiniteVec } from './transformMath';

export type TA_ScaleDecision =
  | { ok: true; scale: number }
  | { ok: false; reason: 'non-finite' | 'non-positive' | 'non-uniform' };

/** Uniform scale gate. Pass a single scalar; arrays (non-uniform) are
 *  rejected with 'non-uniform' + measurement-invalidation note. */
export function validateUniformScale(scale: number): TA_ScaleDecision {
  if (!Number.isFinite(scale)) return { ok: false, reason: 'non-finite' };
  if (scale <= 0) return { ok: false, reason: 'non-positive' };
  return { ok: true, scale };
}

export function validateNonUniformAttempt(s: { x: number; y: number; z: number }): TA_ScaleDecision {
  void s;
  // Non-uniform scale is unsupported: measurements would invalidate and no
  // normal-matrix path is wired in the viewport. Reject loudly, never adapt.
  return { ok: false, reason: 'non-uniform' };
}

export type TA_PairVerdict =
  | { ok: true }
  | { ok: false; reason: 'too-few' | 'non-finite' | 'duplicate' | 'collinear' | 'poor-distribution' };

function dist2(a: TA_Vec3, b: TA_Vec3): number {
  const dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
  return dx * dx + dy * dy + dz * dz;
}

function crossArea2(a: TA_Vec3, b: TA_Vec3, c: TA_Vec3): number {
  const ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z;
  const vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
  const cx = uy * vz - uz * vy;
  const cy = uz * vx - ux * vz;
  const cz = ux * vy - uy * vx;
  return cx * cx + cy * cy + cz * cz;
}

/** Rigid-least-squares precondition check over SOURCE points (target
 *  correspondence is positional only; the solver never scales). */
export function validateLandmarkPairs(pairs: TA_LandmarkPair[]): TA_PairVerdict {
  if (pairs.length < 3) return { ok: false, reason: 'too-few' };
  for (const p of pairs) {
    if (!isFiniteVec(p.source) || !isFiniteVec(p.reference)) {
      return { ok: false, reason: 'non-finite' };
    }
  }
  // Cloud spread (reference scale for relative epsilons).
  let spread2 = 0;
  for (let i = 0; i < pairs.length; i++) {
    for (let j = i + 1; j < pairs.length; j++) {
      spread2 = Math.max(spread2, dist2(pairs[i].source, pairs[j].source));
    }
  }
  if (!(spread2 > 0)) return { ok: false, reason: 'duplicate' };
  const spread = Math.sqrt(spread2);
  // Duplicates: any two source points closer than 1e-6 of the spread.
  const dupEps2 = Math.pow(1e-6 * spread, 2);
  for (let i = 0; i < pairs.length; i++) {
    for (let j = i + 1; j < pairs.length; j++) {
      if (dist2(pairs[i].source, pairs[j].source) < dupEps2) {
        return { ok: false, reason: 'duplicate' };
      }
    }
  }
  // Collinear: every triple has ~zero area relative to the spread.
  let maxArea2 = 0;
  for (let i = 0; i < pairs.length; i++) {
    for (let j = i + 1; j < pairs.length; j++) {
      for (let k = j + 1; k < pairs.length; k++) {
        maxArea2 = Math.max(maxArea2, crossArea2(pairs[i].source, pairs[j].source, pairs[k].source));
      }
    }
  }
  if (maxArea2 <= 1e-12 * spread2 * spread2) return { ok: false, reason: 'collinear' };
  // Poor distribution: all points nearly collinear along one axis — proxy:
  // smallest TWO extents tiny vs the largest (line-like; rotation about the
  // line is underdetermined). Merely COPLANAR sets (one small extent) are
  // FINE for Kabsch and must pass: three non-collinear points fully determine
  // the optimal proper rotation. Below 1% flags a warning-grade rejection
  // (operator must spread the landmarks).
  let minX = Infinity, minY = Infinity, minZ = Infinity;
  let maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
  for (const p of pairs) {
    minX = Math.min(minX, p.source.x); maxX = Math.max(maxX, p.source.x);
    minY = Math.min(minY, p.source.y); maxY = Math.max(maxY, p.source.y);
    minZ = Math.min(minZ, p.source.z); maxZ = Math.max(maxZ, p.source.z);
  }
  const ext = [maxX - minX, maxY - minY, maxZ - minZ].sort((a, b) => a - b);
  if (ext[2] > 0 && ext[1] / ext[2] < 0.01) return { ok: false, reason: 'poor-distribution' };
  return { ok: true };
}

/** Per-pair residuals of a rigid solution (model units). Pure. */
export function residualsOf(
  rotation: [number, number, number, number, number, number, number, number, number],
  translation: TA_Vec3,
  pairs: TA_LandmarkPair[],
): number[] {
  return pairs.map((p) => {
    const rx = rotation[0] * p.source.x + rotation[1] * p.source.y + rotation[2] * p.source.z + translation.x;
    const ry = rotation[3] * p.source.x + rotation[4] * p.source.y + rotation[5] * p.source.z + translation.y;
    const rz = rotation[6] * p.source.x + rotation[7] * p.source.y + rotation[8] * p.source.z + translation.z;
    return Math.sqrt(
      (rx - p.reference.x) * (rx - p.reference.x) +
      (ry - p.reference.y) * (ry - p.reference.y) +
      (rz - p.reference.z) * (rz - p.reference.z),
    );
  });
}

export function rmsOf(residuals: number[]): number {
  if (residuals.length === 0) return 0;
  let se = 0;
  for (const r of residuals) se += r * r;
  return Math.sqrt(se / residuals.length);
}
