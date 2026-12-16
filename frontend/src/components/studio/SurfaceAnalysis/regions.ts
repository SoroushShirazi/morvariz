// ITEM 08 — face-region selection (pure, no DOM, no three.js).
//
// A region is a set of face indices with ownership (mesh id + geometry
// version). Rules:
//   * faces are stored sorted-unique (deterministic regardless of pick order);
//   * faces outside [0, faceCount) are dropped and counted (never crash,
//     never wrap);
//   * the region boundary (edges with exactly one incident face INSIDE the
//     region) is computed on demand for the readout;
//   * ANY geometry-version mismatch marks the region stale — faces are never
//     silently remapped onto new topology (same gate as Item07 anchors).

import type { FaceRegion, SurfaceFaceIndex } from './types';

/** Responsiveness bound: regions above this truncate with a flag (never silent). */
export const MAX_REGION_FACES = 500_000;

export function createRegion(
  id: string,
  meshId: string,
  geometryVersion: string,
  faces: number[],
  faceCount: number,
): { region: FaceRegion; dropped: number; truncated: boolean } {
  const seen = new Set<number>();
  let dropped = 0;
  for (const f of faces) {
    if (!Number.isInteger(f) || f < 0 || f >= faceCount) {
      dropped += 1;
      continue;
    }
    seen.add(f);
  }
  const sorted = [...seen].sort((a, b) => a - b);
  const truncated = sorted.length > MAX_REGION_FACES;
  const kept = truncated ? sorted.slice(0, MAX_REGION_FACES) : sorted;
  return {
    region: { id, meshId, geometryVersion, faces: kept, stale: false },
    dropped,
    truncated,
  };
}

/** Geometry-version gate: mismatch means stale (never remapped). */
export function isRegionStale(region: FaceRegion, geometryVersion: string): boolean {
  return region.geometryVersion !== geometryVersion;
}

export function markRegionStale(region: FaceRegion): FaceRegion {
  if (region.stale) return region;
  return { ...region, stale: true };
}

/**
 * Region boundary: undirected edges with exactly one incident face inside
 * the region (face ids outside the region do not count). Deterministic
 * encounter order (region face order, then edge order a-b / b-c / c-a).
 */
export function regionBoundaryEdges(
  regionFaces: number[],
  indexOf: SurfaceFaceIndex,
): [number, number][] {
  const counts = new Map<string, { a: number; b: number; n: number }>();
  const push = (a: number, b: number) => {
    if (a === b) return;
    const key = a < b ? `${a}:${b}` : `${b}:${a}`;
    const prev = counts.get(key);
    if (prev) prev.n += 1;
    else counts.set(key, { a, b, n: 1 });
  };
  for (const f of regionFaces) {
    const [i0, i1, i2] = indexOf(f);
    push(i0, i1);
    push(i1, i2);
    push(i2, i0);
  }
  const out: [number, number][] = [];
  for (const { a, b, n } of counts.values()) {
    if (n === 1) out.push([a, b]);
  }
  return out;
}

/** Validate a candidate face list against the mesh (pure helper for hosts). */
export function validateRegionFaces(
  faces: number[],
  faceCount: number,
): { valid: number[]; dropped: number } {
  const { region, dropped } = createRegion('validate', 'validate', 'validate', faces, faceCount);
  return { valid: region.faces, dropped };
}
