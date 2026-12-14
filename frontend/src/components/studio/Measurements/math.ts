// ITEM 07 — measurement math (pure, no DOM, no three.js).
//
// One formula per supported kind, mirroring the in-repo implementations:
//   * euclidean: MeasurementGeometry.Distance (server) / Studio live preview.
//   * angleDeg: MeasurementGeometry.AngleDegrees / angleAt — unsigned 0..180,
//     null on degenerate rays (never a silent 0).
//   * polylineLength: chainLength — STRAIGHT-SEGMENT sum, never labelled
//     geodesic (geodesic math does not exist in-repo).
//   * aabbOf: MeasurementGeometry.Aabb — axis extents + diagonal.
//   * triangleArea / meshArea: faceArea / totalArea. `planar-area` applies to
//     coplanar selections; `surface-area` sums every face. The caller labels
//     which one was computed.
//   * section / surface-path: SERVER ONLY (MeasurementGeometry.Section /
//     SurfaceShortestPath). This module never reimplements them; the host
//     calls the existing Precision endpoints.
// Display rounding is formatting-only: formatDisplay never feeds back into
// stored values (full precision stays internal).

import type { MeasureVec3 } from './types';

export function euclidean(a: MeasureVec3, b: MeasureVec3): number {
  return Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);
}

/** Unsigned interior angle at `vertex` in degrees (0..180). Null when either
 *  ray is degenerate (zero-length within float noise). */
export function angleDeg(first: MeasureVec3, vertex: MeasureVec3, second: MeasureVec3): number | null {
  const ax = first.x - vertex.x;
  const ay = first.y - vertex.y;
  const az = first.z - vertex.z;
  const bx = second.x - vertex.x;
  const by = second.y - vertex.y;
  const bz = second.z - vertex.z;
  const la = Math.hypot(ax, ay, az);
  const lb = Math.hypot(bx, by, bz);
  if (la <= 1e-12 || lb <= 1e-12) return null;
  const cosine = Math.min(1, Math.max(-1, (ax * bx + ay * by + az * bz) / (la * lb)));
  return (Math.acos(cosine) * 180) / Math.PI;
}

/** Straight-segment sum through the points (model units). NOT a geodesic:
 *  callers must label it "polyline" / "chain", never "surface distance". */
export function polylineLength(points: MeasureVec3[]): number {
  let total = 0;
  for (let i = 1; i < points.length; i++) total += euclidean(points[i - 1], points[i]);
  return total;
}

export interface AabbResult {
  min: MeasureVec3;
  max: MeasureVec3;
  size: MeasureVec3;
  diagonal: number;
}

/** Axis-aligned bounding box over raw points (mesh-local). Null when empty. */
export function aabbOf(points: MeasureVec3[]): AabbResult | null {
  if (points.length === 0) return null;
  let minX = Infinity, minY = Infinity, minZ = Infinity;
  let maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
  for (const p of points) {
    if (!Number.isFinite(p.x) || !Number.isFinite(p.y) || !Number.isFinite(p.z)) return null;
    if (p.x < minX) minX = p.x;
    if (p.y < minY) minY = p.y;
    if (p.z < minZ) minZ = p.z;
    if (p.x > maxX) maxX = p.x;
    if (p.y > maxY) maxY = p.y;
    if (p.z > maxZ) maxZ = p.z;
  }
  const size = { x: maxX - minX, y: maxY - minY, z: maxZ - minZ };
  return { min: { x: minX, y: minY, z: minZ }, max: { x: maxX, y: maxY, z: maxZ }, size, diagonal: Math.hypot(size.x, size.y, size.z) };
}

/** Area of one triangle (model units²). */
export function triangleArea(a: MeasureVec3, b: MeasureVec3, c: MeasureVec3): number {
  const ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z;
  const vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
  const cx = uy * vz - uz * vy;
  const cy = uz * vx - ux * vz;
  const cz = ux * vy - uy * vx;
  return 0.5 * Math.sqrt(cx * cx + cy * cy + cz * cz);
}

/** Surface-area sum over faces (model units²). Pure arithmetic on
 *  caller-supplied accessors (same duck-typed contract as meshAnalysis). */
export function meshArea(
  pos: { count: number; getX(i: number): number; getY(i: number): number; getZ(i: number): number },
  faceCount: number,
  indexOf: (face: number) => [number, number, number],
): number {
  let total = 0;
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    total += triangleArea(
      { x: pos.getX(i0), y: pos.getY(i0), z: pos.getZ(i0) },
      { x: pos.getX(i1), y: pos.getY(i1), z: pos.getZ(i1) },
      { x: pos.getX(i2), y: pos.getY(i2), z: pos.getZ(i2) },
    );
  }
  return total;
}

/** Composed scene transform (position + yaw/pitch or full quaternion +
 *  uniform scale). Mirrors ModelViewport's mesh matrix so cached `world`
 *  anchors match the renderer exactly. Exploded offsets arrive here as part
 *  of `position` — never silently added afterwards. */
export function applySceneTransform(
  local: MeasureVec3,
  transform: {
    position: MeasureVec3;
    rotationY: number;
    rotationX: number;
    scale?: number;
    quaternion?: [number, number, number, number] | null;
  },
): MeasureVec3 {
  const s = transform.scale ?? 1;
  let x = local.x * s, y = local.y * s, z = local.z * s;
  if (transform.quaternion) {
    const [qx, qy, qz, qw] = transform.quaternion;
    // Rotate vector by unit quaternion (q v q*).
    const ix = qw * x + qy * z - qz * y;
    const iy = qw * y + qz * x - qx * z;
    const iz = qw * z + qx * y - qy * x;
    const iw = -qx * x - qy * y - qz * z;
    x = ix * qw + iw * -qx + iy * -qz - iz * -qy;
    y = iy * qw + iw * -qy + iz * -qx - ix * -qz;
    z = iz * qw + iw * -qz + ix * -qy - iy * -qx;
  } else {
    // ModelViewport order: rotation.set(rotationX, rotationY, 0) → XYZ Euler.
    const cx = Math.cos(transform.rotationX), sx = Math.sin(transform.rotationX);
    const cy = Math.cos(transform.rotationY), sy = Math.sin(transform.rotationY);
    const y1 = y * cx - z * sx;
    const z1 = y * sx + z * cx;
    const x2 = x * cy + z1 * sy;
    const z2 = -x * sy + z1 * cy;
    x = x2; y = y1; z = z2;
  }
  return { x: x + transform.position.x, y: y + transform.position.y, z: z + transform.position.z };
}

/** Display-only rounding (default 3 decimals, 2 for degrees). The return is
 *  a string for readouts; stored values keep full precision. */
export function formatDisplay(value: number, digits = 3): string {
  if (!Number.isFinite(value)) return '—';
  return value.toFixed(digits);
}

/** Points-per-kind gate shared by the toolbar and the store. */
export function requiredPoints(kind: string): number {
  if (kind === 'angle' || kind === 'section') return 3;
  if (kind === 'polyline') return 2; // 2..N; completion needs ≥ 2
  if (kind === 'aabb' || kind === 'area') return 0; // computed from mesh, no picking
  return 2;
}
