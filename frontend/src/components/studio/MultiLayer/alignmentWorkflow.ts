// ITEM 06 — manual alignment workflow (pure logic; no React, no three.js).
//
// Manual alignment FIRST (STEP A evidence):
//   * Translate/rotate numeric entry + the existing gizmo reuse pattern
//     (ViewportHandle.setGizmo on the moving model; the host owns the gizmo).
//   * Landmark pairs (≥ 3) + Kabsch rigid solve (frontend/studio/alignment.ts).
//     Kabsch NEVER scales by construction (rotation + translation only).
//   * Degenerate pair sets (collinear/coincident) → kabsch returns null → the
//     session reports `invalid`, never a misleading transform.
//   * Preview before accept: solve output is staged, never applied silently.
//   * Reset / accept / cancel are explicit; the pre-alignment transform is
//     stored separately in the session and restored on cancel/reset.
//   * The reference layer NEVER moves: apply/preview refuse when the moving id
//     equals the reference id; the reducer double-guards (store.ts).
//   * Persistent alignment: the server has NO alignment endpoint today, so
//     solved transforms stay browser-local (documented, never faked). Do NOT
//     invent a POST/persist call here — report it as NOT VERIFIED.
//
// Automatic registration (ICP) is ABSENT — deliberately not implemented or
// faked. Requirements when it ships (documented so the panel states them
// honestly instead of implying they exist):
//   1. Point-to-plane (or symmetric point-to-point) ICP over sampled vertices,
//      seeded by the manual Kabsch result — never from identity on full arches.
//   2. Explicit convergence contract: max iterations, RMS delta epsilon, and a
//      divergence guard that reports failure instead of returning drift.
//   3. Scale lockdown: the solver must prove unit-determinant rotation
//      (Kabsch-grade guarantee) — scale estimation is out of scope.
//   4. Honest labelling: ICP output stays an approximation until a true
//      surface-distance pass exists; clinical thresholds stay out.

import { applyRigid, kabsch, type RigidTransform, type Vec3 } from '../../../studio/alignment';

export type { RigidTransform, Vec3 };

export interface AlignmentPair {
  /** Point on the MOVING layer (model space). */
  moving: Vec3;
  /** Corresponding point on the REFERENCE layer (model space). */
  reference: Vec3;
}

export type AlignmentStatus = 'idle' | 'collecting' | 'preview' | 'applied' | 'invalid';

export interface AlignmentSession {
  referenceId: string;
  movingId: string;
  pairs: AlignmentPair[];
  staged: { point: Vec3 } | null;
  result: RigidTransform | null;
  status: AlignmentStatus;
  /** Pre-alignment transform, stored separately for reset/cancel. */
  preTransform: {
    position: Vec3;
    rotationY: number;
    rotationX: number;
    quaternion?: [number, number, number, number];
  } | null;
}

export function beginAlignmentSession(
  referenceId: string,
  movingId: string,
  preTransform: AlignmentSession['preTransform'],
): AlignmentSession | null {
  if (!referenceId || !movingId || referenceId === movingId) return null;
  return {
    referenceId,
    movingId,
    pairs: [],
    staged: null,
    result: null,
    status: 'collecting',
    preTransform,
  };
}

/** Stage one picked point; a second pick completes the pair (order-free). */
export function stageAlignmentPoint(session: AlignmentSession, point: Vec3): AlignmentSession {
  if (session.status !== 'collecting' && session.status !== 'invalid') return session;
  if (!session.staged) return { ...session, staged: { point } };
  return {
    ...session,
    staged: null,
    pairs: [...session.pairs, { moving: session.staged.point, reference: point }],
    result: null,
    status: 'collecting',
  };
}

export function clearAlignmentPairs(session: AlignmentSession): AlignmentSession {
  return { ...session, pairs: [], staged: null, result: null, status: 'collecting' };
}

/**
 * Solve the staged pairs with Kabsch (rigid, never scales). < 3 pairs or a
 * degenerate set → `{ status: 'invalid', result: null }`, never a transform.
 */
export function solveAlignment(session: AlignmentSession): AlignmentSession {
  if (session.pairs.length < 3) return { ...session, result: null, status: 'invalid' };
  const result = kabsch(
    session.pairs.map((p) => p.moving),
    session.pairs.map((p) => p.reference),
  );
  if (!result) return { ...session, result: null, status: 'invalid' };
  return { ...session, result, status: 'preview' };
}

/** Moving-layer translation for a numeric translate entry (visual only). */
export function translatePoint(p: Vec3, dx: number, dy: number, dz: number): Vec3 {
  const n = (v: number) => (Number.isFinite(v) ? v : 0);
  return { x: p.x + n(dx), y: p.y + n(dy), z: p.z + n(dz) };
}

/**
 * Apply a solved preview to a stored transform. Pure: returns the next
 * transform for the MOVING layer. Refuses when `movingId === referenceId`
 * (reference never moves) or when there is no solved preview.
 */
export function previewToTransform(
  session: AlignmentSession,
  currentPosition: Vec3,
): AlignmentSession['preTransform'] {
  if (session.movingId === session.referenceId || !session.result) return null;
  void currentPosition;
  return {
    position: { ...session.result.translation },
    rotationY: 0,
    rotationX: 0,
    quaternion: rotationToQuaternion(session.result.rotation),
  };
}

function rotationToQuaternion(
  r: RigidTransform['rotation'],
): [number, number, number, number] {
  // Standard row-major 3x3 → quaternion (trace branch; Kabsch output is a
  // proper rotation, so no reflection guard is needed beyond numerics).
  const tr = r[0] + r[4] + r[8];
  let w: number; let x: number; let y: number; let z: number;
  if (tr > 0) {
    const s = Math.sqrt(tr + 1) * 2;
    w = 0.25 * s;
    x = (r[7] - r[5]) / s;
    y = (r[2] - r[6]) / s;
    z = (r[3] - r[1]) / s;
  } else if (r[0] > r[4] && r[0] > r[8]) {
    const s = Math.sqrt(1 + r[0] - r[4] - r[8]) * 2;
    w = (r[7] - r[5]) / s;
    x = 0.25 * s;
    y = (r[1] + r[3]) / s;
    z = (r[2] + r[6]) / s;
  } else if (r[4] > r[8]) {
    const s = Math.sqrt(1 + r[4] - r[0] - r[8]) * 2;
    w = (r[2] - r[6]) / s;
    x = (r[1] + r[3]) / s;
    y = 0.25 * s;
    z = (r[5] + r[7]) / s;
  } else {
    const s = Math.sqrt(1 + r[8] - r[0] - r[4]) * 2;
    w = (r[3] - r[1]) / s;
    x = (r[2] + r[6]) / s;
    y = (r[5] + r[7]) / s;
    z = 0.25 * s;
  }
  const n = Math.sqrt(w * w + x * x + y * y + z * z) || 1;
  return [x / n, y / n, z / n, w / n];
}

/** Convenience for tests/hosts: apply a solved transform to one point. */
export function applyPreviewToPoint(result: RigidTransform, p: Vec3): Vec3 {
  return applyRigid(result, p);
}

/** ICP registration stance (ABSENT — see module header for requirements). */
export const ICP_STATUS = {
  available: false as const,
  algorithm: 'none' as const,
  requirements: [
    'Point-to-plane ICP seeded by the manual Kabsch result, never from identity.',
    'Explicit convergence contract: max iterations, RMS delta epsilon, divergence guard.',
    'Scale lockdown: unit-determinant rotation proof; no scale estimation.',
    'Honest approximation labelling; no clinical thresholds.',
  ],
};
