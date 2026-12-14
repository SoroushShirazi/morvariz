// Deterministic exploded-view layout engine (pure: no React, no three.js).
//
// Contract:
//   * Same (bounds, strategy, direction, amount) input always yields the same
//     output — no Date.now, no Math.random, axis ranks sorted by model id.
//   * Coincident centers (e.g. upper + lower arch sharing one centroid) fall
//     back to a golden-angle fan-out, never NaN.
//   * Offsets are absolute vectors added to the snapshot base (never +=), so
//     repeated enter/exit accumulates nothing.
//   * RTL never mirrors coordinates: vectors are scene-space math; only their
//     *rendering* is pinned LTR (`dir="ltr"` + `.tnum`).

import type { ExplodeAxis, ExplodeStrategy, ExplodeVec3, ModelBounds } from './types';

export const EXPLODE_AMOUNT_MIN = 0;
export const EXPLODE_AMOUNT_MAX = 3;
export const EXPLODE_AMOUNT_DEFAULT = 1;

/** Golden angle (radians) for the coincident-center fallback fan. */
const GOLDEN_ANGLE = 2.39996322972865332;

/** Length below which a radial arm counts as coincident with the center. */
const COINCIDENT_EPS = 1e-9;

function isFiniteVec(v: ExplodeVec3): boolean {
  return Number.isFinite(v.x) && Number.isFinite(v.y) && Number.isFinite(v.z);
}

/** Defense in depth: a non-finite component can never reach a scene position.
 *  Also normalizes -0 to +0 so serialized matrices stay canonical. */
export function sanitizeVec(v: ExplodeVec3): ExplodeVec3 {
  const norm = (n: number): number => (Number.isFinite(n) ? n + 0 : 0);
  return { x: norm(v.x), y: norm(v.y), z: norm(v.z) };
}

export function clampAmount(amount: number): number {
  if (!Number.isFinite(amount)) return EXPLODE_AMOUNT_DEFAULT;
  return Math.min(EXPLODE_AMOUNT_MAX, Math.max(EXPLODE_AMOUNT_MIN, amount));
}

/** Assembly center = component-wise mean of model centers. Empty set → origin. */
export function computeAssemblyCenter(bounds: ModelBounds[]): ExplodeVec3 {
  if (bounds.length === 0) return { x: 0, y: 0, z: 0 };
  let x = 0;
  let y = 0;
  let z = 0;
  let n = 0;
  for (const b of bounds) {
    if (!isFiniteVec(b.center)) continue;
    x += b.center.x;
    y += b.center.y;
    z += b.center.z;
    n += 1;
  }
  if (n === 0) return { x: 0, y: 0, z: 0 };
  return sanitizeVec({ x: x / n, y: y / n, z: z / n });
}

/**
 * Base separation distance derived from the largest model extent, so the same
 * amount reads alike on a full arch and on a single die. Degenerate (zero)
 * bounds fall back to 1 model unit — still finite, still deterministic.
 */
export function explodeBaseDistance(bounds: ModelBounds[]): number {
  let peak = 0;
  for (const b of bounds) {
    if (!isFiniteVec(b.size)) continue;
    peak = Math.max(peak, Math.abs(b.size.x), Math.abs(b.size.y), Math.abs(b.size.z));
  }
  if (!Number.isFinite(peak) || peak <= 0) return 1;
  return peak * 0.75;
}

/**
 * Deterministic fallback direction for coincident centers: golden-angle fan
 * in the XZ plane with a fixed +Y lift. Index `i` is the rank in id-sorted
 * order, so the fan is stable across sessions. Can never be near-zero
 * (|v| >= 0.5 by construction) — no NaN, no normalization blow-up.
 */
export function coincidentFallbackDir(rank: number): ExplodeVec3 {
  const a = rank * GOLDEN_ANGLE;
  const v = { x: Math.cos(a), y: 0.5, z: Math.sin(a) };
  const len = Math.hypot(v.x, v.y, v.z);
  return { x: v.x / len, y: v.y / len, z: v.z / len };
}

function axisUnit(axis: ExplodeAxis): ExplodeVec3 {
  return axis === 'x' ? { x: 1, y: 0, z: 0 } : axis === 'y' ? { x: 0, y: 1, z: 0 } : { x: 0, y: 0, z: 1 };
}

export interface ExplodeLayoutOptions {
  strategy: ExplodeStrategy;
  direction: ExplodeAxis;
  /** Separation multiplier (clamped to 0..3; non-finite → 1). */
  amount?: number;
}

/**
 * Absolute per-model offset vectors keyed by model id. The caller adds each
 * vector to that model's *snapshot* position (see snapshots.ts) — never to
 * the live position — so re-entry is idempotent.
 *
 *   * radial: `normalize(center - assemblyCenter) * base * amount`, with the
 *     golden-angle fallback when a model sits on the assembly center.
 *   * axis: models stack along `direction`, centered on the assembly, spaced
 *     one base distance apart in id-sorted rank order (stable for any count,
 *     including 1 → zero offset).
 */
export function computeExplodeOffsets(
  bounds: ModelBounds[],
  options: ExplodeLayoutOptions,
): Record<string, ExplodeVec3> {
  const out: Record<string, ExplodeVec3> = {};
  if (bounds.length === 0) return out;
  const amount = clampAmount(options.amount ?? EXPLODE_AMOUNT_DEFAULT);
  // A lone model has nothing to separate from: exploding it would only shove
  // it away from its assembled position for no reason.
  if (amount === 0 || bounds.length === 1) {
    for (const b of bounds) out[b.id] = { x: 0, y: 0, z: 0 };
    return out;
  }
  const base = explodeBaseDistance(bounds);
  const ordered = [...bounds].sort((a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));

  if (options.strategy === 'axis') {
    const unit = axisUnit(options.direction);
    const mid = (ordered.length - 1) / 2;
    ordered.forEach((b, rank) => {
      const k = (rank - mid) * base * amount;
      out[b.id] = sanitizeVec({ x: unit.x * k, y: unit.y * k, z: unit.z * k });
    });
    return out;
  }

  const center = computeAssemblyCenter(bounds);
  ordered.forEach((b, rank) => {
    const arm = {
      x: b.center.x - center.x,
      y: b.center.y - center.y,
      z: b.center.z - center.z,
    };
    const len = Math.hypot(arm.x, arm.y, arm.z);
    const dir =
      Number.isFinite(len) && len > COINCIDENT_EPS
        ? { x: arm.x / len, y: arm.y / len, z: arm.z / len }
        : coincidentFallbackDir(rank);
    out[b.id] = sanitizeVec({
      x: dir.x * base * amount,
      y: dir.y * base * amount,
      z: dir.z * base * amount,
    });
  });
  return out;
}

/** Length of each offset vector (model units) — drives distance labels. */
export function offsetLengths(offsets: Record<string, ExplodeVec3>): Record<string, number> {
  const out: Record<string, number> = {};
  for (const [id, v] of Object.entries(offsets)) {
    out[id] = Math.hypot(v.x, v.y, v.z);
  }
  return out;
}

/**
 * Stable cache key for a bounds list. The store keeps the last key and only
 * recomputes the layout when it changes; any model add/remove/reload changes
 * the key and invalidates the cache.
 */
export function boundsCacheKey(bounds: ModelBounds[]): string {
  return bounds
    .map((b) => `${b.id}|${b.center.x},${b.center.y},${b.center.z}|${b.size.x},${b.size.y},${b.size.z}`)
    .sort()
    .join(';');
}
