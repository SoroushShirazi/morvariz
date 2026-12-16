// ITEM 09 — transform math (pure, no DOM, no three.js).
//
// MATH CONVENTIONS (STEP A evidence — read before touching callers):
//
//   1. Homogeneous form: T = [R t; 0 1], column vector, p' = R·p + t.
//      Row-major 4x4 (TA_Mat4). three.js uses column-major internally;
//      use toColumnMajor() ONLY at the renderer handoff, never for math.
//   2. Composition order: T_total = T_outer ∘ T_inner (inner applies first):
//        R = R_outer · R_inner,  t = R_outer · t_inner + t_outer.
//      Documented because reversing this is the classic silent-misalignment bug.
//   3. Rotation is stored as a UNIT QUATERNION. Euler angles (yaw/pitch) are
//      DISPLAY ONLY, order YXZ-equivalent: R = Ry(yaw) · Rx(pitch), matching
//      Studio's rotation.set(pitch, yaw, 0) fields. Gimbal singularity at
//      pitch = ±90°: yaw becomes indeterminate — eulerFromQuat returns the
//      canonical (yaw = 0-anchored) solution and callers must not treat the
//      displayed yaw as meaningful there (isGimbal reports it).
//   4. Scale is UNIFORM-FIRST (single scalar s). Non-uniform scale is
//      represented NOWHERE in TA_Transform: guarded out by validation.ts
//      (invalidates measurements, needs explicit support). Zero/negative
//      scale is rejected (no silent mirror/flatten).
//   5. No auto-fit scaling: this module never derives scale from bounds.
//   6. Normal matrix (for correct lighting under scale): N = R / s
//      (inverse-transpose of the uniform-scaled rotation). normalMatrixOf
//      returns null on guarded-out scale (0/non-finite) instead of NaN.
//   7. Bounding volumes are RECALCULATED from state: transformAabb maps all 8
//      corners (correct under rotation; center+extents scaling is wrong under
//      rotation and is never used here).
//   8. No drift: recomputeMatrix builds T fresh from (position, quaternion,
//      scale) on every call. Deltas are never accumulated — repeated
//      recompute of the same state is bit-identical (tested).

import type { TA_Mat4, TA_Quat, TA_Transform, TA_Vec3 } from './types';

export const TA_EPS = 1e-12;

export function isFiniteVec(p: TA_Vec3): boolean {
  return Number.isFinite(p.x) && Number.isFinite(p.y) && Number.isFinite(p.z);
}

function norm3(x: number, y: number, z: number): number {
  return Math.sqrt(x * x + y * y + z * z);
}

/** Normalize a quaternion; null when degenerate (zero/non-finite). */
export function normalizeQuat(q: TA_Quat): TA_Quat | null {
  const [x, y, z, w] = q;
  if (![x, y, z, w].every(Number.isFinite)) return null;
  const n = Math.sqrt(x * x + y * y + z * z + w * w);
  if (!(n > TA_EPS)) return null;
  return [x / n, y / n, z / n, w / n];
}

const IDENTITY_QUAT: TA_Quat = [0, 0, 0, 1];

/** Quaternion from yaw/pitch (radians), order R = Ry(yaw) · Rx(pitch).
 *  q = qy ⊗ qx with Hamilton product (apply qx first, then qy). */
export function quatFromYawPitch(yaw: number, pitch: number): TA_Quat | null {
  if (!Number.isFinite(yaw) || !Number.isFinite(pitch)) return null;
  const cy = Math.cos(yaw / 2), sy = Math.sin(yaw / 2);
  const cx = Math.cos(pitch / 2), sx = Math.sin(pitch / 2);
  // qy = (0, sy, 0, cy), qx = (sx, 0, 0, cx); q = qy ⊗ qx:
  const x = cy * sx;
  const y = sy * cx;
  const z = -sy * sx;
  const w = cy * cx;
  return normalizeQuat([x, y, z, w]);
}

/** Display Euler (degrees) from a quaternion, order R = Ry·Rx.
 *  Returns { yawDeg, pitchDeg, gimbal }: at |pitch| ≈ 90° yaw is
 *  indeterminate and anchored to 0 (gimbal: true) — never a silent value. */
export function eulerFromQuat(q: TA_Quat): { yawDeg: number; pitchDeg: number; gimbal: boolean } | null {
  const n = normalizeQuat(q);
  if (!n) return null;
  const [x, y, z, w] = n;
  // R = quat→matrix (row-major), then pitch = asin(-R[2][0]... ) for R = Ry·Rx.
  const r00 = 1 - 2 * (y * y + z * z);
  const r02 = 2 * (x * z + y * w);
  const r12 = 2 * (y * z - x * w);
  const r22 = 1 - 2 * (x * x + y * y);
  void r00;
  // For R = Ry(yaw)·Rx(pitch): R[1][2] = -sin(pitch)... derive from entries:
  // R = | cy  sy·sp  sy·cp |     (cp = cos pitch, sp = sin pitch)
  //     | 0   cp    -sp   |
  //     |-sy  cy·sp  cy·cp|
  const sp = -r12;
  const clamped = Math.min(1, Math.max(-1, sp));
  const pitch = Math.asin(clamped);
  const gimbal = Math.abs(Math.abs(clamped) - 1) < 1e-9;
  const yaw = gimbal ? 0 : Math.atan2(r02, r22);
  return { yawDeg: (yaw * 180) / Math.PI, pitchDeg: (pitch * 180) / Math.PI, gimbal };
}

/** Effective unit quaternion of a transform (explicit > yaw/pitch > identity). */
export function quatOf(t: TA_Transform): TA_Quat | null {
  if (t.quaternion) return normalizeQuat(t.quaternion);
  if (t.yaw !== undefined || t.pitch !== undefined) {
    return quatFromYawPitch(t.yaw ?? 0, t.pitch ?? 0);
  }
  return [...IDENTITY_QUAT] as TA_Quat;
}

/** 3x3 rotation (row-major, length 9) from a unit quaternion. */
export function rotationFromQuat(q: TA_Quat): [number, number, number, number, number, number, number, number, number] | null {
  const n = normalizeQuat(q);
  if (!n) return null;
  const [x, y, z, w] = n;
  return [
    1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w),
    2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w),
    2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y),
  ];
}

/** Guarded uniform scale: finite and > 0. Zero/negative/NaN → null. */
export function validScale(s: number): number | null {
  if (!Number.isFinite(s) || s <= 0) return null;
  return s;
}

/** Fresh T from state (no drift: never accumulates). Null on bad input. */
export function recomputeMatrix(t: TA_Transform): TA_Mat4 | null {
  if (!isFiniteVec(t.position)) return null;
  const s = validScale(t.scale);
  if (s === null) return null;
  const q = quatOf(t);
  if (!q) return null;
  const r = rotationFromQuat(q);
  if (!r) return null;
  return [
    r[0] * s, r[1] * s, r[2] * s, t.position.x,
    r[3] * s, r[4] * s, r[5] * s, t.position.y,
    r[6] * s, r[7] * s, r[8] * s, t.position.z,
    0, 0, 0, 1,
  ];
}

/** Compose: T_total = outer ∘ inner (inner applies first). Pure. */
export function composeMatrices(outer: TA_Mat4, inner: TA_Mat4): TA_Mat4 {
  const out = new Array(16).fill(0) as unknown as TA_Mat4;
  for (let row = 0; row < 4; row++) {
    for (let col = 0; col < 4; col++) {
      let acc = 0;
      for (let k = 0; k < 4; k++) acc += outer[row * 4 + k] * inner[k * 4 + col];
      out[row * 4 + col] = Math.abs(acc) < TA_EPS ? 0 : acc;
    }
  }
  return out;
}

/** Rigid inverse (rotation orthonormal, uniform scale s):
 *  T⁻¹ = [Rᵀ/s  −Rᵀ·t/s; 0 1]. Null on guarded-out input (zero scale,
 *  non-finite, non-orthonormal R). Never inverts a singular matrix. */
export function invertTransformMatrix(m: TA_Mat4): TA_Mat4 | null {
  for (const v of m) if (!Number.isFinite(v)) return null;
  // Extract uniform scale from column norms; reject non-uniform/zero.
  const cx = norm3(m[0], m[4], m[8]);
  const cy = norm3(m[1], m[5], m[9]);
  const cz = norm3(m[2], m[6], m[10]);
  if (!(cx > TA_EPS) || !(cy > TA_EPS) || !(cz > TA_EPS)) return null;
  const spread = Math.max(cx, cy, cz) / Math.min(cx, cy, cz);
  if (spread > 1 + 1e-6) return null; // non-uniform: no silent inverse
  const s = (cx + cy + cz) / 3;
  // Orthonormality of R/s (rows of the scaled rotation must be unit+orthogonal).
  const r00 = m[0] / s, r01 = m[1] / s, r02 = m[2] / s;
  const r10 = m[4] / s, r11 = m[5] / s, r12 = m[6] / s;
  const r20 = m[8] / s, r21 = m[9] / s, r22 = m[10] / s;
  const dot01 = r00 * r10 + r01 * r11 + r02 * r12;
  const dot02 = r00 * r20 + r01 * r21 + r02 * r22;
  const dot12 = r10 * r20 + r11 * r21 + r12 * r22;
  if (Math.abs(dot01) > 1e-6 || Math.abs(dot02) > 1e-6 || Math.abs(dot12) > 1e-6) return null;
  const det =
    r00 * (r11 * r22 - r12 * r21) -
    r01 * (r10 * r22 - r12 * r20) +
    r02 * (r10 * r21 - r11 * r20);
  if (Math.abs(Math.abs(det) - 1) > 1e-6) return null;
  const tx = m[3], ty = m[7], tz = m[11];
  // R⁻¹ = Rᵀ (transpose of the normalized rotation), t' = −Rᵀ·t / s.
  const itx = -(r00 * tx + r10 * ty + r20 * tz) / s;
  const ity = -(r01 * tx + r11 * ty + r21 * tz) / s;
  const itz = -(r02 * tx + r12 * ty + r22 * tz) / s;
  const inv = 1 / s;
  return [
    r00 * inv, r10 * inv, r20 * inv, itx,
    r01 * inv, r11 * inv, r21 * inv, ity,
    r02 * inv, r12 * inv, r22 * inv, itz,
    0, 0, 0, 1,
  ];
}

/** Normal matrix entries (row-major 3x3) N = R / s. Null on bad scale. */
export function normalMatrixOf(t: TA_Transform): [number, number, number, number, number, number, number, number, number] | null {
  const s = validScale(t.scale);
  const q = quatOf(t);
  if (s === null || !q) return null;
  const r = rotationFromQuat(q);
  if (!r) return null;
  return [r[0] / s, r[1] / s, r[2] / s, r[3] / s, r[4] / s, r[5] / s, r[6] / s, r[7] / s, r[8] / s];
}

/** Apply T to a point (column vector). */
export function applyMatrix(m: TA_Mat4, p: TA_Vec3): TA_Vec3 {
  return {
    x: m[0] * p.x + m[1] * p.y + m[2] * p.z + m[3],
    y: m[4] * p.x + m[5] * p.y + m[6] * p.z + m[7],
    z: m[8] * p.x + m[9] * p.y + m[10] * p.z + m[11],
  };
}

/** Recalculate an AABB through T (all 8 corners; correct under rotation).
 *  Null on bad input. */
export function transformAabb(
  min: TA_Vec3,
  max: TA_Vec3,
  t: TA_Transform,
): { min: TA_Vec3; max: TA_Vec3 } | null {
  if (!isFiniteVec(min) || !isFiniteVec(max)) return null;
  if (min.x > max.x || min.y > max.y || min.z > max.z) return null;
  const m = recomputeMatrix(t);
  if (!m) return null;
  let outMin: TA_Vec3 = { x: Infinity, y: Infinity, z: Infinity };
  let outMax: TA_Vec3 = { x: -Infinity, y: -Infinity, z: -Infinity };
  for (let i = 0; i < 8; i++) {
    const c = applyMatrix(m, {
      x: i & 1 ? max.x : min.x,
      y: i & 2 ? max.y : min.y,
      z: i & 4 ? max.z : min.z,
    });
    outMin = { x: Math.min(outMin.x, c.x), y: Math.min(outMin.y, c.y), z: Math.min(outMin.z, c.z) };
    outMax = { x: Math.max(outMax.x, c.x), y: Math.max(outMax.y, c.y), z: Math.max(outMax.z, c.z) };
  }
  return { min: outMin, max: outMax };
}

/** Column-major copy for the renderer handoff ONLY (math stays row-major). */
export function toColumnMajor(m: TA_Mat4): number[] {
  return [
    m[0], m[4], m[8], m[12],
    m[1], m[5], m[9], m[13],
    m[2], m[6], m[10], m[14],
    m[3], m[7], m[11], m[15],
  ];
}

/** Epsilon equality for dirty tracking (state-level, never accumulated). */
export function transformsEqual(a: TA_Transform, b: TA_Transform, eps = 1e-9): boolean {
  if (Math.abs(a.scale - b.scale) > eps) return false;
  if (Math.abs(a.position.x - b.position.x) > eps) return false;
  if (Math.abs(a.position.y - b.position.y) > eps) return false;
  if (Math.abs(a.position.z - b.position.z) > eps) return false;
  const qa = quatOf(a);
  const qb = quatOf(b);
  if (!qa || !qb) return false;
  // q and −q are the same rotation: compare via dot product.
  const dot = Math.abs(qa[0] * qb[0] + qa[1] * qb[1] + qa[2] * qb[2] + qa[3] * qb[3]);
  return 1 - dot < eps;
}
