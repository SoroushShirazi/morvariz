// Pure mesh-analysis helpers (no rendering, no state). Units are model units;
// callers label them honestly (never silently millimetres).

import type * as THREE from 'three';

export interface MeshDiagnostics {
  triangles: number;
  vertices: number;
  /** Faces with near-zero area (duplicated or collapsed vertices). */
  degenerate: number;
  hasNormals: boolean;
  hasUV: boolean;
  hasColor: boolean;
  /** Edges used by exactly one face; null when skipped for very large meshes. */
  boundaryEdges: number | null;
  /** Batch79: face indices flagged degenerate (same order as counted). */
  degenerateFaces?: number[];
  /** Batch79: boundary edge vertex-index pairs for visualization. */
  boundaryEdgeList?: [number, number][];
}

/** Upper bound for the boundary-edge pass (edge map is O(E) memory). */
export const BOUNDARY_EDGE_VERTEX_CAP = 2_000_000;

export interface WeldedTopology {
  faceCount: number;
  corners: Uint32Array;
  indexOf(face: number): [number, number, number];
  /** Representative source vertex index for each welded vertex. */
  representatives: number[];
  sourceToWelded: Int32Array;
}

/**
 * Position-welded topology for geometry that stores unique vertices per face
 * (STL and the OBJ/GLB/3MF non-indexed loader output). Two corners at the same
 * quantized position share a welded vertex id, so boundary-edge, shell and
 * component analyses describe the surface instead of counting every triangle
 * edge as open and every triangle as its own shell.
 */
export function weldedTopology(geometry: THREE.BufferGeometry): WeldedTopology | null {
  const position = geometry.getAttribute('position') as unknown as {
    count: number; getX(i: number): number; getY(i: number): number; getZ(i: number): number;
  } | undefined;
  if (!position || position.count === 0) return null;
  const vertices = position.count;
  const index = geometry.getIndex();
  const indexArray = index?.array as ArrayLike<number> | undefined;
  const faceCount = Math.floor((indexArray ? indexArray.length : vertices) / 3);
  if (faceCount === 0) return null;
  const EPS = 1e-5;
  const q = (v: number) => Math.round(v / EPS);
  const map = new Map<string, number>();
  const sourceToWelded = new Int32Array(vertices);
  const representatives: number[] = [];
  for (let i = 0; i < vertices; i++) {
    const key = `${q(position.getX(i))},${q(position.getY(i))},${q(position.getZ(i))}`;
    let id = map.get(key);
    if (id === undefined) {
      id = representatives.length;
      map.set(key, id);
      representatives.push(i);
    }
    sourceToWelded[i] = id;
  }
  const corners = new Uint32Array(faceCount * 3);
  for (let c = 0; c < faceCount * 3; c++) {
    const src = indexArray ? Number(indexArray[c]) : c;
    corners[c] = src >= 0 && src < vertices ? sourceToWelded[src] : 0;
  }
  return {
    faceCount,
    corners,
    indexOf: (f) => [corners[f * 3], corners[f * 3 + 1], corners[f * 3 + 2]],
    representatives,
    sourceToWelded,
  };
}

export function analyzeMesh(geometry: THREE.BufferGeometry): MeshDiagnostics {
  const position = geometry.getAttribute('position') as unknown as { count: number; getX(i: number): number; getY(i: number): number; getZ(i: number): number } | undefined;
  const vertices = position?.count ?? 0;
  const index = geometry.getIndex();
  const indexArray = index?.array as ArrayLike<number> | undefined;
  const faceCount = indexArray ? Math.floor(indexArray.length / 3) : Math.floor(vertices / 3);

  let degenerate = 0;
  const degenerateFaces: number[] = [];
  const ax = (i: number) => position!.getX(i);
  const ay = (i: number) => position!.getY(i);
  const az = (i: number) => position!.getZ(i);
  if (position && vertices >= 3) {
    const at = (f: number) => (indexArray ? indexArray[f] : f);
    for (let f = 0; f + 2 < (indexArray ? indexArray.length : vertices); f += 3) {
      const i0 = at(f);
      const i1 = at(f + 1);
      const i2 = at(f + 2);
      if (i0 === i1 || i1 === i2 || i0 === i2) {
        degenerate += 1;
        degenerateFaces.push(f / 3);
        continue;
      }
      const ux = ax(i1) - ax(i0);
      const uy = ay(i1) - ay(i0);
      const uz = az(i1) - az(i0);
      const vx = ax(i2) - ax(i0);
      const vy = ay(i2) - ay(i0);
      const vz = az(i2) - az(i0);
      // |u x v|^2 == 0 (within float noise) means a collapsed triangle.
      const cx = uy * vz - uz * vy;
      const cy = uz * vx - ux * vz;
      const cz = ux * vy - uy * vx;
      const area2 = cx * cx + cy * cy + cz * cz;
      const scale =
        (ux * ux + uy * uy + uz * uz + vx * vx + vy * vy + vz * vz) / 2 || 1;
      if (area2 <= 1e-12 * scale * scale) {
        degenerate += 1;
        degenerateFaces.push(f / 3);
      }
    }
  }

  let boundaryEdges: number | null = null;
  let boundaryEdgeList: [number, number][] | undefined;
  const topology = position && vertices > 0 && vertices <= BOUNDARY_EDGE_VERTEX_CAP
    ? weldedTopology(geometry)
    : null;
  if (position && vertices > 0 && vertices <= BOUNDARY_EDGE_VERTEX_CAP && topology) {
    const counts = new Map<number, number>();
    const firstSeen = new Map<number, [number, number]>();
    // Cantor-style pairing on sorted vertex ids keeps the key space collision-free
    // for meshes below the cap (ids < 2M fit exactly in a double).
    const edgeKey = (a: number, b: number) => {
      const lo = Math.min(a, b);
      const hi = Math.max(a, b);
      return ((hi * (hi + 1)) / 2 + lo);
    };
    const push = (a: number, b: number) => {
      if (a === b) return;
      const k = edgeKey(a, b);
      counts.set(k, (counts.get(k) ?? 0) + 1);
      if (!firstSeen.has(k)) firstSeen.set(k, [a, b]);
    };
    for (let f = 0; f < topology.faceCount; f++) {
      const [i0, i1, i2] = topology.indexOf(f);
      push(i0, i1);
      push(i1, i2);
      push(i2, i0);
    }
    let boundary = 0;
    boundaryEdgeList = [];
    for (const [k, c] of counts.entries()) {
      if (c === 1) {
        boundary += 1;
        const [a, b] = firstSeen.get(k)!;
        boundaryEdgeList.push([topology.representatives[a], topology.representatives[b]]);
      }
    }
    boundaryEdges = boundary;
  }

  return {
    triangles: faceCount,
    vertices,
    degenerate,
    hasNormals: geometry.getAttribute('normal') !== undefined,
    hasUV: geometry.getAttribute('uv') !== undefined,
    hasColor: geometry.getAttribute('color') !== undefined,
    boundaryEdges,
    degenerateFaces,
    boundaryEdgeList,
  };
}

/** Batch79: triangle area of face f (model-space units²). Shared by the
 *  area-selection sum so UI and tests use one formula. */
export function faceArea(
  pos: { getX(i: number): number; getY(i: number): number; getZ(i: number): number },
  i0: number, i1: number, i2: number,
): number {
  const ux = pos.getX(i1) - pos.getX(i0);
  const uy = pos.getY(i1) - pos.getY(i0);
  const uz = pos.getZ(i1) - pos.getZ(i0);
  const vx = pos.getX(i2) - pos.getX(i0);
  const vy = pos.getY(i2) - pos.getY(i0);
  const vz = pos.getZ(i2) - pos.getZ(i0);
  const cx = uy * vz - uz * vy;
  const cy = uz * vx - ux * vz;
  const cz = ux * vy - uy * vx;
  return 0.5 * Math.sqrt(cx * cx + cy * cy + cz * cz);
}

/** Batch79: connected face-components via union-find over shared vertices.
 *  Returns component count and face counts per component (descending).
 *  Pure topology — no removal, no healing. */
export function connectedComponents(
  faceCount: number,
  indexOf: (face: number) => [number, number, number],
): { count: number; sizes: number[] } {
  const parent = new Int32Array(Math.max(faceCount, 1));
  for (let i = 0; i < faceCount; i++) parent[i] = i;
  const find = (x: number): number => {
    let r = x;
    while (parent[r] !== r) r = parent[r];
    while (parent[x] !== r) {
      const n = parent[x];
      parent[x] = r;
      x = n;
    }
    return r;
  };
  const owner = new Map<number, number>();
  for (let f = 0; f < faceCount; f++) {
    const [a, b, c] = indexOf(f);
    for (const v of [a, b, c]) {
      const prev = owner.get(v);
      if (prev === undefined) owner.set(v, f);
      else {
        const ra = find(prev);
        const rb = find(f);
        if (ra !== rb) parent[ra] = rb;
      }
    }
  }
  const sizes = new Map<number, number>();
  for (let f = 0; f < faceCount; f++) {
    const r = find(f);
    sizes.set(r, (sizes.get(r) ?? 0) + 1);
  }
  return { count: sizes.size, sizes: [...sizes.values()].sort((x, y) => y - x) };
}

export interface Vec3Like {
  x: number;
  y: number;
  z: number;
}

export interface PositionLike {
  count: number;
  getX(i: number): number;
  getY(i: number): number;
  getZ(i: number): number;
}

/** Total surface area in model units²: Σ faceArea over every face.
 *  Pure arithmetic on caller-supplied accessors (same duck-typed contract
 *  as the rest of this module — no three.js runtime needed). */
export function totalArea(
  pos: PositionLike,
  faceCount: number,
  indexOf: (face: number) => [number, number, number],
): number {
  let total = 0;
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    total += faceArea(pos, i0, i1, i2);
  }
  return total;
}

/** Closed-mesh volume magnitude |Σ v0·(v1×v2)|/6 in model units³
 *  (divergence theorem). Mathematically valid ONLY for watertight meshes —
 *  callers MUST gate on `boundaryEdges === 0` and label the result with the
 *  model's scale context (the module never assumes millimetres). Open meshes
 *  yield a number that means nothing; it is the caller's job not to show it. */
export function closedVolume(
  pos: PositionLike,
  faceCount: number,
  indexOf: (face: number) => [number, number, number],
): number {
  let sum = 0;
  for (let f = 0; f < faceCount; f++) {
    const [i0, i1, i2] = indexOf(f);
    const ax = pos.getX(i0), ay = pos.getY(i0), az = pos.getZ(i0);
    const bx = pos.getX(i1), by = pos.getY(i1), bz = pos.getZ(i1);
    const cx = pos.getX(i2), cy = pos.getY(i2), cz = pos.getZ(i2);
    sum += ax * (by * cz - bz * cy) + ay * (bz * cx - bx * cz) + az * (bx * cy - by * cx);
  }
  return Math.abs(sum) / 6;
}

/** Isolated shells (connected face groups) via the shared union-find.
 *  More than one shell on an import that should be a single part flags
 *  floating fragments or a multi-part file — detection only, never healing. */
export function shellCount(
  faceCount: number,
  indexOf: (face: number) => [number, number, number],
): number {
  return connectedComponents(faceCount, indexOf).count;
}

/** Interior angle at b formed by a-b-c, in degrees (0..180). */
export function angleAt(a: Vec3Like, b: Vec3Like, c: Vec3Like): number {
  const v1x = a.x - b.x;
  const v1y = a.y - b.y;
  const v1z = a.z - b.z;
  const v2x = c.x - b.x;
  const v2y = c.y - b.y;
  const v2z = c.z - b.z;
  const dot = v1x * v2x + v1y * v2y + v1z * v2z;
  const n1 = Math.hypot(v1x, v1y, v1z);
  const n2 = Math.hypot(v2x, v2y, v2z);
  if (n1 === 0 || n2 === 0) return 0;
  const cos = Math.min(1, Math.max(-1, dot / (n1 * n2)));
  return (Math.acos(cos) * 180) / Math.PI;
}

/** Sum of consecutive segment lengths through the points (model units). */
export function chainLength(points: Vec3Like[]): number {
  let total = 0;
  for (let i = 1; i < points.length; i++) {
    total += Math.hypot(
      points[i].x - points[i - 1].x,
      points[i].y - points[i - 1].y,
      points[i].z - points[i - 1].z,
    );
  }
  return total;
}
