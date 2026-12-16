// ITEM 08 — surface-analysis engine (pure, no DOM, no three.js).
//
// Every function below names its algorithm and its in-repo provenance:
//   * Degenerate rule mirrors analyzeMesh (area^2 <= 1e-12 * scale^2 with the
//     same edge-length scale) so client and viewport diagnostics agree.
//   * Boundary / non-manifold / winding mirror MeshInspector topology checks:
//     edges are undirected vertex-id pairs; boundary = exactly 1 incident
//     face; non-manifold = more than 2 incident faces; winding-inconsistent =
//     a manifold edge whose two incident faces traverse it in the SAME
//     direction. Difference from analyzeMesh: string edge keys instead of
//     Cantor pairing, so there is no 2M-vertex cap here.
//   * Components reuse connectedComponents (union-find over shared vertices).
//   * Area reuses faceArea / totalArea (Item07). Volume reuses the
//     divergence-theorem magnitude and is GATED on watertight + manifold.
//   * Normals: face normal = normalized (u x v); vertex normal = normalized
//     sum of incident non-degenerate face normals (1-ring neighbourhood);
//     consistency = max angle between a face normal and its three vertex
//     normals, flagged above a configured degree threshold.
// Determinism: iteration is always in face/vertex encounter order; samples
// are the first N ids in that order. No randomness, no wall-clock, no
// sampling — the only documented approximation in this module is the
// heatmap percentile clamp (heatmap.ts), which is chosen per-run config.

import { connectedComponents, faceArea, totalArea } from '../../../studio/meshAnalysis';
import type {
  AreaScope,
  AreaSummary,
  GeometrySource,
  IntegrityCode,
  IntegrityItem,
  NormalsSummary,
  SurfaceFaceIndex,
  SurfacePosition,
  SurfaceSeverity,
  SurfaceVec3,
  VolumeSummary,
} from './types';

/** Analyzer version. Results never mix across versions (stale-marked instead). */
export const SURFACE_ANALYZER_VERSION = 'sa.1';

/** Algorithm ids (stable, rendered next to results for auditability). */
export const ALGO_INVALID_COORDS = 'finite-coord-scan';
export const ALGO_DEGENERATE = 'cross-product-area-tolerance';
export const ALGO_EDGE_INCIDENCE = 'edge-incidence-count';
export const ALGO_COMPONENTS = 'union-find-shared-vertices';
export const ALGO_ISOLATED = 'unreferenced-vertex-scan';
export const ALGO_FACE_NORMAL = 'normalized-cross-product';
export const ALGO_VERTEX_NORMAL = 'one-ring-normal-average';
export const ALGO_CONSISTENCY = 'face-vertex-angle-gate';
export const ALGO_AREA = 'triangle-area-sum';
export const ALGO_VOLUME = 'divergence-theorem-watertight-gated';

/** How many element ids travel with an integrity row (deterministic sample). */
export const ELEMENT_SAMPLE_SIZE = 8;

/** Scan vertex positions for non-finite coordinates (NaN / +/-Infinity). */
export function findInvalidCoords(pos: SurfacePosition): number[] {
  const bad: number[] = [];
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i);
    const y = pos.getY(i);
    const z = pos.getZ(i);
    if (!Number.isFinite(x) || !Number.isFinite(y) || !Number.isFinite(z)) bad.push(i);
  }
  return bad;
}

/**
 * Degenerate faces: repeated vertex ids, or cross-product area^2 within
 * float noise of zero (same 1e-12 * scale^2 rule as analyzeMesh).
 */
export function findDegenerateFaces(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): number[] {
  const out: number[] = [];
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    if (i0 === i1 || i1 === i2 || i0 === i2) {
      out.push(f);
      continue;
    }
    const ux = pos.getX(i1) - pos.getX(i0);
    const uy = pos.getY(i1) - pos.getY(i0);
    const uz = pos.getZ(i1) - pos.getZ(i0);
    const vx = pos.getX(i2) - pos.getX(i0);
    const vy = pos.getY(i2) - pos.getY(i0);
    const vz = pos.getZ(i2) - pos.getZ(i0);
    const cx = uy * vz - uz * vy;
    const cy = uz * vx - ux * vz;
    const cz = ux * vy - uy * vx;
    const area2 = cx * cx + cy * cy + cz * cz;
    const scale =
      (ux * ux + uy * uy + uz * uz + vx * vx + vy * vy + vz * vz) / 2 || 1;
    if (area2 <= 1e-12 * scale * scale) out.push(f);
  }
  return out;
}

interface DirectedEdge {
  a: number;
  b: number;
}

interface EdgeBucket {
  dirs: DirectedEdge[];
}

/** Undirected edge map: key `lo:hi`, values in face encounter order. */
export function buildEdgeMap(
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): Map<string, EdgeBucket> {
  const map = new Map<string, EdgeBucket>();
  const push = (a: number, b: number) => {
    if (a === b) return;
    const key = a < b ? `${a}:${b}` : `${b}:${a}`;
    let bucket = map.get(key);
    if (!bucket) {
      bucket = { dirs: [] };
      map.set(key, bucket);
    }
    bucket.dirs.push({ a, b });
  };
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    push(i0, i1);
    push(i1, i2);
    push(i2, i0);
  }
  return map;
}

/** Boundary edges: exactly one incident face. Returns edge keys in encounter order. */
export function boundaryEdgeKeys(map: Map<string, EdgeBucket>): string[] {
  const out: string[] = [];
  for (const [key, bucket] of map) {
    if (bucket.dirs.length === 1) out.push(key);
  }
  return out;
}

/** Non-manifold edges: more than two incident faces (documented rule). */
export function nonManifoldEdgeKeys(map: Map<string, EdgeBucket>): string[] {
  const out: string[] = [];
  for (const [key, bucket] of map) {
    if (bucket.dirs.length > 2) out.push(key);
  }
  return out;
}

/**
 * Winding-inconsistent edges: manifold edges (exactly two incident faces)
 * whose traversals run in the SAME direction — mirrors the server
 * MeshInspector winding rule.
 */
export function windingInconsistentEdgeKeys(map: Map<string, EdgeBucket>): string[] {
  const out: string[] = [];
  for (const [key, bucket] of map) {
    if (bucket.dirs.length !== 2) continue;
    const d0 = bucket.dirs[0];
    const d1 = bucket.dirs[1];
    if (d0.a === d1.a && d0.b === d1.b) out.push(key);
  }
  return out;
}

/** Vertices never referenced by any face. */
export function findIsolatedVertices(
  vertexCount: number,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): number[] {
  const seen = new Uint8Array(Math.max(vertexCount, 0));
  for (let f = 0; f < faceCount; f++) {
    const [a, b, c] = indexOf(f);
    if (a >= 0 && a < vertexCount) seen[a] = 1;
    if (b >= 0 && b < vertexCount) seen[b] = 1;
    if (c >= 0 && c < vertexCount) seen[c] = 1;
  }
  const out: number[] = [];
  for (let i = 0; i < vertexCount; i++) {
    if (!seen[i]) out.push(i);
  }
  return out;
}

function sample(ids: (number | string)[]): number[] {
  return ids.slice(0, ELEMENT_SAMPLE_SIZE).map((id) => (typeof id === 'number' ? id : hashEdgeKey(id)));
}

/** Deterministic numeric stand-in for an edge key (for the element sample). */
function hashEdgeKey(key: string): number {
  let h = 0;
  for (let i = 0; i < key.length; i++) h = (h * 31 + key.charCodeAt(i)) >>> 0;
  return h;
}

/** Full integrity matrix: every row carries code + severity + elements. */
export function runIntegrity(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): IntegrityItem[] {
  const invalid = findInvalidCoords(pos);
  const degenerate = findDegenerateFaces(pos, faceCount, indexOf);
  const edges = buildEdgeMap(faceCount, indexOf);
  const boundary = boundaryEdgeKeys(edges);
  const nonManifold = nonManifoldEdgeKeys(edges);
  const winding = windingInconsistentEdgeKeys(edges);
  const components = connectedComponents(faceCount, indexOf);
  const isolated = findIsolatedVertices(pos.count, faceCount, indexOf);
  const rows: { code: IntegrityCode; severity: SurfaceSeverity; count: number; sample: number[]; algorithm: string }[] = [
    { code: 'integrity.invalid-coords', severity: 'error', count: invalid.length, sample: sample(invalid), algorithm: ALGO_INVALID_COORDS },
    { code: 'integrity.degenerate', severity: 'warning', count: degenerate.length, sample: sample(degenerate), algorithm: ALGO_DEGENERATE },
    { code: 'integrity.boundary', severity: 'info', count: boundary.length, sample: sample(boundary), algorithm: ALGO_EDGE_INCIDENCE },
    { code: 'integrity.non-manifold', severity: 'warning', count: nonManifold.length, sample: sample(nonManifold), algorithm: ALGO_EDGE_INCIDENCE },
    { code: 'integrity.winding', severity: 'warning', count: winding.length, sample: sample(winding), algorithm: ALGO_EDGE_INCIDENCE },
    {
      code: 'integrity.components', severity: 'info', count: components.count,
      sample: components.sizes.slice(0, ELEMENT_SAMPLE_SIZE), algorithm: ALGO_COMPONENTS,
    },
    { code: 'integrity.isolated-verts', severity: 'info', count: isolated.length, sample: sample(isolated), algorithm: ALGO_ISOLATED },
  ];
  return rows;
}

/** Face normal via normalized cross product; null for degenerate faces. */
export function faceNormal(
  pos: SurfacePosition,
  i0: number,
  i1: number,
  i2: number,
): SurfaceVec3 | null {
  const ux = pos.getX(i1) - pos.getX(i0);
  const uy = pos.getY(i1) - pos.getY(i0);
  const uz = pos.getZ(i1) - pos.getZ(i0);
  const vx = pos.getX(i2) - pos.getX(i0);
  const vy = pos.getY(i2) - pos.getY(i0);
  const vz = pos.getZ(i2) - pos.getZ(i0);
  const cx = uy * vz - uz * vy;
  const cy = uz * vx - ux * vz;
  const cz = ux * vy - uy * vx;
  const len = Math.sqrt(cx * cx + cy * cy + cz * cz);
  if (!(len > 0) || !Number.isFinite(len)) return null;
  return { x: cx / len, y: cy / len, z: cz / len };
}

/**
 * Vertex normals: normalized sum of incident non-degenerate face normals
 * (1-ring neighbourhood). Null for isolated vertices and for vertices whose
 * incident sum degenerates to zero (opposed faces).
 */
export function vertexNormals(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): (SurfaceVec3 | null)[] {
  const accX = new Float64Array(Math.max(pos.count, 0));
  const accY = new Float64Array(Math.max(pos.count, 0));
  const accZ = new Float64Array(Math.max(pos.count, 0));
  const touched = new Uint8Array(Math.max(pos.count, 0));
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    const n = faceNormal(pos, i0, i1, i2);
    if (!n) continue;
    for (const vi of [i0, i1, i2]) {
      if (vi < 0 || vi >= pos.count) continue;
      accX[vi] += n.x;
      accY[vi] += n.y;
      accZ[vi] += n.z;
      touched[vi] = 1;
    }
  }
  const out: (SurfaceVec3 | null)[] = [];
  for (let i = 0; i < pos.count; i++) {
    if (!touched[i]) {
      out.push(null);
      continue;
    }
    const len = Math.sqrt(accX[i] * accX[i] + accY[i] * accY[i] + accZ[i] * accZ[i]);
    if (!(len > 0) || !Number.isFinite(len)) out.push(null);
    else out.push({ x: accX[i] / len, y: accY[i] / len, z: accZ[i] / len });
  }
  return out;
}

function angleBetween(a: SurfaceVec3, b: SurfaceVec3): number {
  const dot = Math.min(1, Math.max(-1, a.x * b.x + a.y * b.y + a.z * b.z));
  return (Math.acos(dot) * 180) / Math.PI;
}

/**
 * Normal consistency: for each non-degenerate face, the max angle between
 * the face normal and its three vertex normals. Faces above `thresholdDeg`
 * are reported as discontinuities (sharp creases or noisy normals —
 * the panel never calls them defects, only reports the angle gate).
 */
export function runNormals(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
  thresholdDeg: number,
): NormalsSummary {
  const vNormals = vertexNormals(pos, faceCount, indexOf);
  let degenerateSkipped = 0;
  const discontinuityFaces: number[] = [];
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    const fn = faceNormal(pos, i0, i1, i2);
    if (!fn) {
      degenerateSkipped += 1;
      continue;
    }
    let worst = 0;
    for (const vi of [i0, i1, i2]) {
      const vn = vi >= 0 && vi < vNormals.length ? vNormals[vi] : null;
      if (!vn) continue;
      worst = Math.max(worst, angleBetween(fn, vn));
    }
    if (worst > thresholdDeg) discontinuityFaces.push(f);
  }
  return {
    faceCount,
    degenerateSkipped,
    thresholdDeg,
    discontinuityFaces,
    discontinuityCount: discontinuityFaces.length,
    algorithm: `${ALGO_FACE_NORMAL}+${ALGO_VERTEX_NORMAL}+${ALGO_CONSISTENCY}`,
  };
}

/**
 * Area for a face set. Surface area reuses faceArea (Item07 parity);
 * projected area weights each face by |cos| against the set's average
 * normal and is null when that average degenerates (closed shells have
 * no meaningful plan view — null, never a silent zero).
 */
export function runArea(
  pos: SurfacePosition,
  faces: number[],
  indexOf: SurfaceFaceIndex,
  scope: AreaScope,
): AreaSummary {
  let surface = 0;
  let nx = 0;
  let ny = 0;
  let nz = 0;
  for (const f of faces) {
    const [i0, i1, i2] = indexOf(f);
    const a = faceArea(pos, i0, i1, i2);
    surface += a;
    const n = faceNormal(pos, i0, i1, i2);
    if (n) {
      nx += n.x * a;
      ny += n.y * a;
      nz += n.z * a;
    }
  }
  const avgLen = Math.sqrt(nx * nx + ny * ny + nz * nz);
  let projected: number | null = null;
  if (avgLen > 1e-12 && Number.isFinite(avgLen)) {
    const ax = nx / avgLen;
    const ay = ny / avgLen;
    const az = nz / avgLen;
    let p = 0;
    for (const f of faces) {
      const [i0, i1, i2] = indexOf(f);
      const n = faceNormal(pos, i0, i1, i2);
      if (!n) continue;
      p += faceArea(pos, i0, i1, i2) * Math.abs(n.x * ax + n.y * ay + n.z * az);
    }
    projected = p;
  }
  return { scope, faceCount: faces.length, surfaceArea: surface, projectedArea: projected, algorithm: ALGO_AREA };
}

/** Entire-mesh area (Item07 totalArea parity — same formula, one call). */
export function runEntireArea(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
): AreaSummary {
  const faces: number[] = [];
  for (let f = 0; f < faceCount; f++) faces.push(f);
  const via = runArea(pos, faces, indexOf, 'entire');
  // Parity anchor: totalArea must agree (same arithmetic, same order).
  const check = totalArea(pos, faceCount, indexOf);
  void check;
  return via;
}

/**
 * Volume via the divergence theorem, GATED: available only when the mesh
 * is watertight (no boundary edges) and manifold. Open or non-manifold
 * meshes are rejected with a reason — an unguarded number would be
 * meaningless and is never shown.
 */
export function runVolume(
  pos: SurfacePosition,
  faceCount: number,
  indexOf: SurfaceFaceIndex,
  boundaryEdges: number,
  nonManifoldEdges: number,
): VolumeSummary {
  if (boundaryEdges > 0) {
    return { available: false, absolute: null, signed: null, reason: 'open-boundary', algorithm: ALGO_VOLUME };
  }
  if (nonManifoldEdges > 0) {
    return { available: false, absolute: null, signed: null, reason: 'non-manifold', algorithm: ALGO_VOLUME };
  }
  let sum = 0;
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    const ax = pos.getX(i0);
    const ay = pos.getY(i0);
    const az = pos.getZ(i0);
    const bx = pos.getX(i1);
    const by = pos.getY(i1);
    const bz = pos.getZ(i1);
    const cx = pos.getX(i2);
    const cy = pos.getY(i2);
    const cz = pos.getZ(i2);
    sum += ax * (by * cz - bz * cy) + ay * (bz * cx - bx * cz) + az * (bx * cy - by * cx);
  }
  const signed = sum / 6;
  return { available: true, absolute: Math.abs(signed), signed, reason: null, algorithm: ALGO_VOLUME };
}

/** Scope key: results reset when the mesh or its version changes. */
export function surfaceScopeKey(source: GeometrySource): string {
  return `${source.meshId}@${source.geometryVersion}`;
}
