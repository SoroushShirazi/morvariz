// ITEM 08 — metric catalogue: what is supported (with algorithm) and what is
// exposed as unsupported (with reason). The panel renders supported metrics
// as runnable categories and unsupported ones as disabled rows — nothing is
// silently missing, and nothing is faked.

import type { SurfaceCapabilityRow, SurfaceCategory, SurfaceMetricKind, UnsupportedKind } from './types';
import {
  ALGO_AREA,
  ALGO_COMPONENTS,
  ALGO_CONSISTENCY,
  ALGO_EDGE_INCIDENCE,
  ALGO_DEGENERATE,
  ALGO_FACE_NORMAL,
  ALGO_INVALID_COORDS,
  ALGO_ISOLATED,
  ALGO_VERTEX_NORMAL,
  ALGO_VOLUME,
} from './surfaceAnalysis';

export interface MetricConfig {
  kind: SurfaceMetricKind;
  category: Exclude<SurfaceCategory, 'unsupported'>;
  /** Stable algorithm id (auditable next to every result). */
  algorithm: string;
  /** Element kind counted in the integrity sample (`vertex` | `face` | `edge` | `shell`). */
  elements: 'vertex' | 'face' | 'edge' | 'shell' | 'value';
  unitNote: string;
}

/** Supported metrics ONLY — each names a real in-repo algorithm. */
export const SUPPORTED_METRICS: MetricConfig[] = [
  { kind: 'invalid-coords', category: 'integrity', algorithm: ALGO_INVALID_COORDS, elements: 'vertex', unitNote: 'count of vertices' },
  { kind: 'degenerate', category: 'integrity', algorithm: ALGO_DEGENERATE, elements: 'face', unitNote: 'count of faces' },
  { kind: 'boundary', category: 'integrity', algorithm: ALGO_EDGE_INCIDENCE, elements: 'edge', unitNote: 'count of edges' },
  { kind: 'non-manifold', category: 'integrity', algorithm: ALGO_EDGE_INCIDENCE, elements: 'edge', unitNote: 'count of edges' },
  { kind: 'winding', category: 'integrity', algorithm: ALGO_EDGE_INCIDENCE, elements: 'edge', unitNote: 'count of edges' },
  { kind: 'components', category: 'integrity', algorithm: ALGO_COMPONENTS, elements: 'shell', unitNote: 'count of shells' },
  { kind: 'isolated-verts', category: 'integrity', algorithm: ALGO_ISOLATED, elements: 'vertex', unitNote: 'count of vertices' },
  { kind: 'face-normals', category: 'normals', algorithm: ALGO_FACE_NORMAL, elements: 'value', unitNote: 'unit vectors' },
  { kind: 'vertex-normals', category: 'normals', algorithm: ALGO_VERTEX_NORMAL, elements: 'value', unitNote: 'unit vectors' },
  { kind: 'normal-consistency', category: 'normals', algorithm: ALGO_CONSISTENCY, elements: 'face', unitNote: 'degrees' },
  { kind: 'area-entire', category: 'area-volume', algorithm: ALGO_AREA, elements: 'value', unitNote: 'model-units squared' },
  { kind: 'area-region', category: 'area-volume', algorithm: ALGO_AREA, elements: 'value', unitNote: 'model-units squared' },
  { kind: 'area-component', category: 'area-volume', algorithm: ALGO_AREA, elements: 'value', unitNote: 'model-units squared' },
  { kind: 'volume', category: 'area-volume', algorithm: ALGO_VOLUME, elements: 'value', unitNote: 'model-units cubed, watertight only' },
];

export interface UnsupportedConfig {
  kind: UnsupportedKind;
  reason: NonNullable<SurfaceCapabilityRow['reason']>;
  note: string;
}

/**
 * Unsupported capabilities — exposed, never computed:
 * curvature/roughness/smoothness have no documented formula, neighbourhood,
 * regularisation, tolerance or sensitivity anywhere in-repo; self-intersection
 * has no reliable triangle engine (matches the server MeshInspector
 * unsupported list); auto-repair is out of scope for an analysis-only module;
 * quality scores would need invented safe/unsafe thresholds.
 */
export const UNSUPPORTED_METRICS: UnsupportedConfig[] = [
  { kind: 'curvature', reason: 'unimplemented-curvature', note: 'No documented curvature formula, neighbourhood, or tolerance in-repo.' },
  { kind: 'roughness', reason: 'unimplemented-roughness', note: 'No documented roughness formula, neighbourhood, or regularisation in-repo.' },
  { kind: 'smoothness', reason: 'unimplemented-smoothness', note: 'No documented smoothness formula, sensitivity, or tolerance in-repo.' },
  { kind: 'self-intersection', reason: 'unimplemented-self-intersection', note: 'No reliable triangle-triangle intersection engine in-repo (server reports unsupported too).' },
  { kind: 'auto-repair', reason: 'analysis-only-no-repair', note: 'Analysis only: detection without healing. No geometry is ever modified.' },
  { kind: 'quality-score', reason: 'no-invented-thresholds', note: 'No invented safe/unsafe scores. Technical thresholds only, unit-aware.' },
];

/** Full capability matrix for the panel (supported + absent). */
export function capabilityMatrix(): SurfaceCapabilityRow[] {
  return [
    ...SUPPORTED_METRICS.map((m): SurfaceCapabilityRow => ({
      kind: m.kind, supported: true, algorithm: m.algorithm, reason: null,
    })),
    ...UNSUPPORTED_METRICS.map((m): SurfaceCapabilityRow => ({
      kind: m.kind, supported: false, algorithm: null, reason: m.reason,
    })),
  ];
}

/** New dictionary keys to report to the dictionary owners (never edited here). */
export const REPORTED_KEYS: { key: string; meaning: string }[] = [
  { key: 'saTitle', meaning: 'Surface analysis' },
  { key: 'saCategoryIntegrity', meaning: 'Mesh integrity' },
  { key: 'saCategoryNormals', meaning: 'Normals' },
  { key: 'saCategoryAreaVolume', meaning: 'Area and volume' },
  { key: 'saMetricInvalidCoords', meaning: 'Invalid coordinates' },
  { key: 'saMetricIsolatedVerts', meaning: 'Isolated vertices' },
  { key: 'saMetricFaceNormals', meaning: 'Face normals' },
  { key: 'saMetricVertexNormals', meaning: 'Vertex normals' },
  { key: 'saMetricConsistency', meaning: 'Normal consistency' },
  { key: 'saMetricProjectedArea', meaning: 'Projected area' },
  { key: 'saMetricVolume', meaning: 'Volume (watertight only)' },
  { key: 'saHeatmap', meaning: 'Value heatmap' },
  { key: 'saRegion', meaning: 'Face region' },
  { key: 'saRun', meaning: 'Run surface analysis' },
];
