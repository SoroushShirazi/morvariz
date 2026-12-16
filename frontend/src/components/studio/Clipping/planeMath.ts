// ITEM 04 — plane math (pure, no DOM, no three.js).
//
// Plane convention: n·p + d = 0 with a UNIT normal. Rejects zero / NaN /
// infinite inputs (returns null) so a bad drag can never poison the renderer.
// Axis-aligned x|y|z + flip + offset is the primary path because it is exactly
// what ModelViewport's world-space Plane pool implements. Arbitrary normals
// are supported here as pure math, but integration.ts gates them: the renderer
// path only accepts axis-aligned planes, so arbitrary tilts resolve to a
// controlled "unsupported" fallback (never silently snapped).
//
// % ↔ world mapping mirrors Studio exactly:
//   offset = size/2 - (at/100) * size
// so at=50 is the model centre on that axis. Recompute from state every time;
// never accumulate.

import type { ClipAxis, ClipVec3, RendererClipPlane } from './types';

export const CLIP_AT_MIN = 0;
export const CLIP_AT_MAX = 100;

export function isFiniteVec(v: ClipVec3): boolean {
  return Number.isFinite(v.x) && Number.isFinite(v.y) && Number.isFinite(v.z);
}

export function sanitizeVec(v: ClipVec3): ClipVec3 {
  const clean = (n: number) => (Number.isFinite(n) ? (Object.is(n, -0) ? 0 : n) : 0);
  return { x: clean(v.x), y: clean(v.y), z: clean(v.z) };
}

export function clampAt(at: number): number {
  if (!Number.isFinite(at)) return 50;
  return Math.min(CLIP_AT_MAX, Math.max(CLIP_AT_MIN, at));
}

export function clampOffset(offset: number, fallback = 0): number {
  return Number.isFinite(offset) ? offset : fallback;
}

/** Unit normal for an axis (+flip). Flip mirrors the kept half-space. */
export function axisNormal(axis: ClipAxis, inverted: boolean): ClipVec3 {
  const sign = inverted ? 1 : -1;
  return {
    x: axis === 'x' ? sign : 0,
    y: axis === 'y' ? sign : 0,
    z: axis === 'z' ? sign : 0,
  };
}

/**
 * THREE.Plane-equivalent (normal, constant) using the exact ModelViewport
 * pool formula: normal = sign(axis)*flip, constant = flip ? -offset : offset.
 * Pure data — the adapter forwards {axis, offset, flip}, never this object.
 */
export function axisPlaneEquation(
  axis: ClipAxis,
  offset: number,
  inverted: boolean,
): { normal: ClipVec3; constant: number } | null {
  if (!Number.isFinite(offset)) return null;
  return { normal: axisNormal(axis, inverted), constant: inverted ? -offset : offset };
}

/** Normalize to unit length; null for zero / non-finite input. */
export function normalizeNormal(v: ClipVec3): ClipVec3 | null {
  if (!isFiniteVec(v)) return null;
  const len = Math.hypot(v.x, v.y, v.z);
  if (!Number.isFinite(len) || len <= 1e-12) return null;
  return { x: v.x / len, y: v.y / len, z: v.z / len };
}

/**
 * Validate a full plane equation n·p+d=0. Null unless the normal is a finite
 * unit vector and d is finite.
 */
export function validatePlane(normal: ClipVec3, constant: number): boolean {
  if (!isFiniteVec(normal) || !Number.isFinite(constant)) return false;
  const len = Math.hypot(normal.x, normal.y, normal.z);
  return Math.abs(len - 1) < 1e-6;
}

/** True when the normal is exactly one world axis (±1 on one lane, 0 else). */
export function isAxisAligned(normal: ClipVec3): normal is ClipVec3 {
  const n = normalizeNormal(normal);
  if (!n) return false;
  const axes: ClipAxis[] = ['x', 'y', 'z'];
  return axes.some(
    (a) =>
      Math.abs(n[a] - 1) < 1e-6 || (Math.abs(n[a] + 1) < 1e-6 && Math.abs(n.x) + Math.abs(n.y) + Math.abs(n.z) - Math.abs(n[a]) < 1e-6),
  );
}

/** Recover the renderer axis from a unit axis-aligned normal. Null otherwise. */
export function axisOfNormal(normal: ClipVec3): ClipAxis | null {
  const n = normalizeNormal(normal);
  if (!n) return null;
  const ax = Math.abs(n.x);
  const ay = Math.abs(n.y);
  const az = Math.abs(n.z);
  if (ax > 0.999999 && ay < 1e-6 && az < 1e-6) return 'x';
  if (ay > 0.999999 && ax < 1e-6 && az < 1e-6) return 'y';
  if (az > 0.999999 && ax < 1e-6 && ay < 1e-6) return 'z';
  return null;
}

/**
 * % (0..100 across the model extent on `axis`) → world offset.
 * Mirrors Studio: offset = size/2 - (at/100)*size.
 */
export function percentToWorldOffset(at: number, size: number): number {
  const t = clampAt(at);
  const s = Number.isFinite(size) && size > 0 ? size : 0;
  return s / 2 - (t / 100) * s;
}

/** World offset → % . Inverse of percentToWorldOffset; clamps degenerate size. */
export function worldOffsetToPercent(offset: number, size: number): number {
  const s = Number.isFinite(size) && size > 0 ? size : 0;
  if (s <= 1e-12 || !Number.isFinite(offset)) return 50;
  return clampAt(((s / 2 - offset) / s) * 100);
}

/**
 * Multi-plane semantics (documented): the renderer intersects every enabled
 * plane (union of clipped half-spaces = intersection of kept half-spaces).
 * Order-independent: sorting by stable id never changes the result.
 */
export function combineRendererPlanes(
  planes: RendererClipPlane[],
): RendererClipPlane[] {
  return [...planes].sort((a, b) =>
    a.axis.localeCompare(b.axis) ||
    (a.flip ? 1 : 0) - (b.flip ? 1 : 0) ||
    a.offset - b.offset,
  );
}

/**
 * Stable id factory. Ids are opaque strings — never array indices — so
 * add/remove/reorder can never retarget a plane.
 */
export function newClipId(): string {
  return `clip-${Date.now().toString(36)}-${Math.floor(Math.random() * 0xffff).toString(36)}`;
}

/**
 * World/model transform note (no matrix math here by design): the adapter
 * clips in WORLD space after the viewport applies each model's position /
 * rotation / uniform scale. Translated / rotated / non-uniformly scaled models
 * therefore stay cut at the same world plane — explode offsets (Item03) and
 * alignment transforms are respected automatically because the plane is
 * recomputed from state, never baked into geometry.
 */
export const TRANSFORM_NOTE =
  'world-space clip; model transforms apply first, planes recompute from state';
