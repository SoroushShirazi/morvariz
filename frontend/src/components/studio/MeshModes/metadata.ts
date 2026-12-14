// ITEM 05 — Mesh Modes honest metadata (pure computation, no rendering).
//
// Every number carries its definition; nothing is scored, graded, or inferred:
//   * triangles — index.count/3 when indexed, else position.count/3 (floored).
//     Groups and draw ranges are NOT subtracted: ModelViewport never sets them,
//     so the count equals the triangles the renderer dispatches.
//   * vertices (buffer) — position.count as stored in the parsed buffer.
//   * vertices (unique) — deduplicated by quantized position within
//     UNIQUE_VERTEX_TOLERANCE model units. Two entries because the renderer
//     draws the buffer, while humans usually mean unique corners.
//   * diagnostics — degenerate / boundary / normals / uv / color come straight
//     from analyzeMesh (same code Studio uses); area is Σ faceArea; shells are
//     connected face-components (floating fragments or multi-part files —
//     detection only, never healing).
//   * volume — closedVolume ONLY when boundaryEdges === 0 (watertight).
//     Open meshes withhold it with 'open-mesh'; meshes past the boundary-pass
//     cap withhold it with 'not-computed'. An ungated number would be fiction.
//   * density — relative-only legend; the renderer normalizes per mesh.

import {
  analyzeMesh,
  closedVolume,
  shellCount,
  totalArea,
  type PositionLike,
} from '../../../studio/meshAnalysis';

export type { PositionLike };

/** Tolerance for unique-vertex dedup, in model units (documented, fixed). */
export const UNIQUE_VERTEX_TOLERANCE = 1e-6;

/** Deterministic sampling cap for the future sampled-marker overlay. */
export const VERTEX_SAMPLE_CAP = 4096;

export interface MeshMetadataSource {
  /** BufferGeometry duck-type (same contract analyzeMesh uses; no three import). */
  geometry: unknown;
  positions: PositionLike;
  positionCount: number;
  /** Null when non-indexed. */
  indexCount: number | null;
  faceCount: number;
  indexOf: (face: number) => [number, number, number];
  /** Informational: renderer ignores groups/drawRange (never subtracted). */
  groupsCount?: number;
  drawRangeActive?: boolean;
}

export type VolumeWithheld = 'open-mesh' | 'not-computed';

export interface VertexSample {
  indices: number[];
  sampled: boolean;
  stride: number;
  cap: number;
}

export interface MeshMetadata {
  triangles: number;
  verticesBuffer: number;
  verticesUnique: number;
  uniqueTolerance: number;
  degenerate: number;
  boundaryEdges: number | null;
  hasNormals: boolean;
  hasUV: boolean;
  hasColor: boolean;
  /** Model units². */
  area: number;
  /** Model units³ — null unless watertight. */
  volume: number | null;
  volumeWithheld: VolumeWithheld | null;
  shells: number;
  groupsCount: number;
  groupsIgnored: boolean;
  sample: VertexSample;
}

export const TRIANGLES_DEF =
  'index.count/3 when indexed, else position.count/3 (floored). Groups and draw ranges are never subtracted: the renderer never sets them, so this equals dispatched triangles.';

export const VERTICES_BUFFER_DEF =
  'position.count as stored in the parsed buffer — what the renderer draws.';

export const VERTICES_UNIQUE_DEF =
  'Positions deduplicated within ±0.000001 model units. The renderer draws the buffer; humans usually mean unique corners — both are shown so neither is mistaken for the other.';

export const VOLUME_GATE_DEF =
  'Volume is shown only for watertight meshes (zero boundary edges). Open meshes withhold it: the divergence sum is meaningless on an open surface.';

export const DENSITY_RELATIVE_NOTE =
  'Density colors are relative to this mesh only (blue = sparse, red = dense). Never a quality score; never comparable across models.';

/**
 * Deterministic stride sampler over vertex indices (0-based, ascending).
 * sampled=false means every vertex is included; when true the caller MUST
 * label the rendering as sampled (stride shown) — never silent subsampling.
 */
export function sampleVertexIndices(count: number, cap: number = VERTEX_SAMPLE_CAP): VertexSample {
  const safeCount = Number.isFinite(count) ? Math.max(0, Math.floor(count)) : 0;
  const safeCap = Number.isFinite(cap) && cap > 0 ? Math.floor(cap) : VERTEX_SAMPLE_CAP;
  if (safeCount <= safeCap) {
    return {
      indices: Array.from({ length: safeCount }, (_, i) => i),
      sampled: false,
      stride: 1,
      cap: safeCap,
    };
  }
  const stride = Math.max(1, Math.floor(safeCount / safeCap));
  const indices: number[] = [];
  for (let i = 0; i < safeCount; i += stride) indices.push(i);
  return { indices, sampled: true, stride, cap: safeCap };
}

/** Unique positions within tolerance (quantized keys — deterministic). */
export function uniqueVertexCount(
  positions: PositionLike,
  count: number,
  tolerance: number = UNIQUE_VERTEX_TOLERANCE,
): number {
  const safeCount = Number.isFinite(count) ? Math.max(0, Math.floor(count)) : 0;
  if (safeCount === 0) return 0;
  const tol = tolerance > 0 ? tolerance : UNIQUE_VERTEX_TOLERANCE;
  const seen = new Set<string>();
  for (let i = 0; i < safeCount; i++) {
    const key =
      `${Math.round(positions.getX(i) / tol)},${Math.round(positions.getY(i) / tol)},${Math.round(positions.getZ(i) / tol)}`;
    seen.add(key);
  }
  return seen.size;
}

export function computeMeshMetadata(source: MeshMetadataSource): MeshMetadata {
  const diag = analyzeMesh(source.geometry as never);
  const safeFaces = Number.isFinite(source.faceCount) ? Math.max(0, Math.floor(source.faceCount)) : 0;
  const groupsCount = source.groupsCount ?? 0;
  const volume: number | null =
    diag.boundaryEdges === 0 ? closedVolume(source.positions, safeFaces, source.indexOf) : null;
  const volumeWithheld: VolumeWithheld | null =
    diag.boundaryEdges === 0 ? null : diag.boundaryEdges === null ? 'not-computed' : 'open-mesh';
  return {
    triangles: diag.triangles,
    verticesBuffer: diag.vertices,
    verticesUnique: uniqueVertexCount(source.positions, source.positionCount),
    uniqueTolerance: UNIQUE_VERTEX_TOLERANCE,
    degenerate: diag.degenerate,
    boundaryEdges: diag.boundaryEdges,
    hasNormals: diag.hasNormals,
    hasUV: diag.hasUV,
    hasColor: diag.hasColor,
    area: totalArea(source.positions, safeFaces, source.indexOf),
    volume,
    volumeWithheld,
    shells: shellCount(safeFaces, source.indexOf),
    groupsCount,
    groupsIgnored: groupsCount > 0 || source.drawRangeActive === true,
    sample: sampleVertexIndices(source.positionCount),
  };
}
