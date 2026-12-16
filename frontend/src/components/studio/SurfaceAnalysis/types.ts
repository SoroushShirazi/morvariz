// ITEM 08 — Surface Analysis shared types (state only; no rendering, no three.js).
//
// STEP A evidence rules enforced here:
//   * Supported ONLY where an algorithm exists in-repo: mesh integrity
//     (invalid coords, degenerate, boundary, non-manifold, winding,
//     components, isolated verts — each with code/severity/elements),
//     normals (face/vertex via cross-product + 1-ring average, consistency
//     via face-vs-vertex angle with a documented degree threshold),
//     area (totalArea/faceArea reuse — entire / region / component,
//     surface vs projected), volume ONLY when watertight
//     (divergence-theorem magnitude + sign, gated on boundary/manifold).
//   * ABSENT (no algorithm in-repo, never faked): curvature, roughness,
//     smoothness (no documented formula/neighbourhood/regularisation),
//     self-intersection (no reliable triangle engine — matches the server
//     MeshInspector unsupported list), auto-repair (analysis-only module),
//     quality scores (no invented safe/unsafe thresholds).
//   * Determinism: same geometry + version + analyzer version + config
//     yields the same result. The only documented approximation is the
//     heatmap percentile clamp (p1/p99 winsorise); everything else is exact.
//   * Units are never invented: areas are model-units squared, volumes are
//     model-units cubed, angles are degrees. Millimetres appear only when
//     the host declares them (unitState `declared`).

/** Minimal 3-component vector. Model units; never mirrored for RTL. */
export interface SurfaceVec3 {
  x: number;
  y: number;
  z: number;
}

/** Duck-typed position accessor (same contract as meshAnalysis — no three.js). */
export interface SurfacePosition {
  count: number;
  getX(i: number): number;
  getY(i: number): number;
  getZ(i: number): number;
}

/** Face accessor: zero-based vertex ids per face. */
export type SurfaceFaceIndex = (face: number) => [number, number, number];

/** Analysis categories shown as panel groups. */
export type SurfaceCategory = 'integrity' | 'normals' | 'area-volume' | 'unsupported';

/** Finding severity. Technical only — never a clinical or safety verdict. */
export type SurfaceSeverity = 'error' | 'warning' | 'info';

/** Integrity finding codes. Stable ids (rendered verbatim like server check codes). */
export type IntegrityCode =
  | 'integrity.invalid-coords'
  | 'integrity.degenerate'
  | 'integrity.boundary'
  | 'integrity.non-manifold'
  | 'integrity.winding'
  | 'integrity.components'
  | 'integrity.isolated-verts';

/** Supported metric kinds (an algorithm exists in-repo for each). */
export type SurfaceMetricKind =
  | 'invalid-coords'
  | 'degenerate'
  | 'boundary'
  | 'non-manifold'
  | 'winding'
  | 'components'
  | 'isolated-verts'
  | 'face-normals'
  | 'vertex-normals'
  | 'normal-consistency'
  | 'area-entire'
  | 'area-region'
  | 'area-component'
  | 'volume';

/** Absent capabilities: listed so the UI disables them with a reason. */
export type UnsupportedKind =
  | 'curvature'
  | 'roughness'
  | 'smoothness'
  | 'self-intersection'
  | 'auto-repair'
  | 'quality-score';

export type SurfaceKind = SurfaceMetricKind | UnsupportedKind;

/** Unit state. `unknown` = raw model units (never silently millimetres). */
export type SurfaceUnitState = 'unknown' | 'declared';

/** Geometry provenance for one analysis run. */
export interface GeometrySource {
  /** Owning mesh/layer id (e.g. `case:<assetId>`, `local:<name>`). */
  meshId: string;
  /** Geometry version (asset version / content-hash scope key). */
  geometryVersion: string;
  faceCount: number;
  vertexCount: number;
}

/** One integrity row: code + severity + element count + element sample. */
export interface IntegrityItem {
  code: IntegrityCode;
  severity: SurfaceSeverity;
  /** Element count (vertices for invalid-coords/isolated, faces or edges otherwise). */
  count: number;
  /** First N element ids in encounter order (deterministic sample, not exhaustive). */
  sample: number[];
  /** Stable algorithm id (see metricConfigs.ts). */
  algorithm: string;
}

/** Normals summary for one run. */
export interface NormalsSummary {
  faceCount: number;
  /** Degenerate faces skipped (no defined normal). */
  degenerateSkipped: number;
  /** Discontinuity gate in degrees (config, unit-aware). */
  thresholdDeg: number;
  discontinuityFaces: number[];
  discontinuityCount: number;
  algorithm: string;
}

/** Area scope. `entire` = whole mesh, `region` = selected faces, `component` = one shell. */
export type AreaScope = 'entire' | 'region' | 'component';

/** Area summary. Both values are model-units squared. */
export interface AreaSummary {
  scope: AreaScope;
  faceCount: number;
  /** Sum of face areas (true surface area). */
  surfaceArea: number;
  /**
   * Projected-area sum (each face weighted by |cos| against the region
   * average normal). Null when the average normal degenerates (e.g. a
   * closed shell has no meaningful plan view) — never silently zero.
   */
  projectedArea: number | null;
  algorithm: string;
}

/** Volume summary. Model-units cubed. Available ONLY for watertight meshes. */
export interface VolumeSummary {
  available: boolean;
  /** |sum| / 6 (divergence theorem magnitude). Null when rejected. */
  absolute: number | null;
  /** Signed sum / 6 (sign follows winding orientation — never clinical). Null when rejected. */
  signed: number | null;
  /** Rejection reason code (`open-boundary` | `non-manifold`) or null. */
  reason: string | null;
  algorithm: string;
}

/** Capability row: supported kinds carry the algorithm, absent kinds a reason. */
export interface SurfaceCapabilityRow {
  kind: SurfaceKind;
  supported: boolean;
  /** Stable algorithm id for supported kinds (e.g. `edge-incidence-count`). */
  algorithm: string | null;
  /** Absence reason for unsupported kinds (stable code, rendered via copy). */
  reason:
    | 'unimplemented-curvature'
    | 'unimplemented-roughness'
    | 'unimplemented-smoothness'
    | 'unimplemented-self-intersection'
    | 'analysis-only-no-repair'
    | 'no-invented-thresholds'
    | null;
}

/** One face region selected for scoped analysis. */
export interface FaceRegion {
  /** Stable region id (never an array index). */
  id: string;
  /** Owning mesh id (region belongs to exactly one mesh). */
  meshId: string;
  /** Geometry version the faces were picked from (staleness gate). */
  geometryVersion: string;
  /** Sorted unique face indices. */
  faces: number[];
  /** True when the mesh version moved on (never silently remapped). */
  stale: boolean;
}

/** Heatmap normalisation mode. */
export type HeatNormalization = 'minmax' | 'p1p99';

/** Surface analysis run configuration (host-owned, versioned with the result). */
export interface SurfaceConfig {
  /** Face-vs-vertex discontinuity gate, degrees (default 30). */
  normalThresholdDeg: number;
  /** Heatmap value normalisation. */
  normalization: HeatNormalization;
  /** Show the projected-area companion next to surface area. */
  showProjected: boolean;
}

export const DEFAULT_SURFACE_CONFIG: SurfaceConfig = {
  normalThresholdDeg: 30,
  normalization: 'minmax',
  showProjected: true,
};

/** Complete result of one surface-analysis run (client working-set record). */
export interface SurfaceRunResult {
  source: GeometrySource;
  /** Analyzer version (`sa.*`) — results never mix across versions. */
  analyzerVersion: string;
  config: SurfaceConfig;
  integrity: IntegrityItem[];
  normals: NormalsSummary | null;
  area: AreaSummary | null;
  volume: VolumeSummary | null;
  /** Non-fatal notes (truncation, fallbacks, gates). Never quality verdicts. */
  warnings: string[];
}
