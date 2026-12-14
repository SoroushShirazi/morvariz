// ITEM 07 — Measurements shared types (state only; no rendering, no three.js).
//
// STEP A evidence rules enforced here:
//   * Supported types ONLY where the math exists in-repo: point-to-point
//     Euclidean (MeasurementGeometry.Distance / meshAnalysis), 3-pt unsigned
//     angle (MeasurementGeometry.AngleDegrees / angleAt), polyline
//     straight-segment sum (chainLength — labelled NOT geodesic), AABB
//     diagonal + bounds (MeasurementGeometry.Aabb), triangle/mesh area
//     (faceArea / totalArea — planar vs surface defined), server
//     section / surface-path reuse (MeasurementGeometry.Section /
//     SurfaceShortestPath — never reimplemented here).
//   * ABSENT (no math in-repo, never faked): point-to-surface /
//     surface-to-surface, true geodesic, dihedral/signed angle,
//     radius/circle-fit, curvature, volume-as-measurement. They exist in this
//     file ONLY as disabled capability rows with a reason.
//   * Reference frames are explicit (MeshLocal / World / Workspace /
//     ExplodedDisplay). Camera poses never change values.
//   * Anchors carry mesh/layer id + local/world + face + normal + geometry
//     version. No barycentric/UV remap exists (missing) → topology change
//     marks records stale/invalid explicitly; never silently moved.

/** Minimal 3-component vector. Model units; never mirrored for RTL. */
export interface MeasureVec3 {
  x: number;
  y: number;
  z: number;
}

/** Coordinate frame a point is expressed in. */
export type ReferenceFrame =
  | 'mesh-local'
  | 'world'
  | 'workspace'
  | 'exploded-display';

/** Unit state. `unknown` = raw model units (never silently millimetres). */
export type MeasureUnitState = 'unknown' | 'declared';

/** Supported measurement kinds (math exists in-repo). */
export type SupportedKind =
  | 'distance'
  | 'angle'
  | 'polyline'
  | 'aabb'
  | 'area'
  | 'section'
  | 'surface-path';

/** Absent capabilities: listed so the UI can disable them with a reason. */
export type AbsentKind =
  | 'point-surface'
  | 'surface-surface'
  | 'geodesic'
  | 'dihedral'
  | 'radius-fit'
  | 'curvature'
  | 'volume';

export type MeasurementKind = SupportedKind | AbsentKind;

/** One saved surface anchor with full provenance. */
export interface MeasurementAnchor {
  /** Stable anchor id (never an array index). */
  id: string;
  /** Mesh/layer that owns the point (e.g. `case:<assetId>`, `local:<name>`). */
  meshId: string;
  /** Layer id when the host uses annotation layers; null = unlayered. */
  layerId: string | null;
  /** Authoritative coordinates (source frame, full precision). */
  local: MeasureVec3;
  /** Cached composed-transform position for display; recomputed, never stored as truth. */
  world: MeasureVec3 | null;
  /** Frame `local` is expressed in (almost always `mesh-local`). */
  frame: ReferenceFrame;
  /** Face index from the raycast hit; null when unknown (never invented). */
  faceIndex: number | null;
  /** Geometry-space normal from the raycast hit; null when unknown. */
  normal: MeasureVec3 | null;
  /** Geometry version (asset version / content hash scope key). */
  geometryVersion: string;
}

/** Tool session state (toolbar + viewport picking contract). */
export type ToolSession =
  | 'idle'
  | 'selecting'
  | 'preview'
  | 'completing'
  | 'editing'
  | 'cancel';

/** One saved measurement (client working-set mirror of the server record). */
export interface SavedMeasurement {
  id: string;
  kind: SupportedKind;
  label: string;
  anchors: MeasurementAnchor[];
  /** Authoritative value in model units (or degrees for angles); full precision. */
  value: number;
  unitState: MeasureUnitState;
  /** True = computed from stale geometry (hash/version mismatch). */
  stale: boolean;
  /** True = a newer asset version exists; record stays exact for its version. */
  superseded: boolean;
  visible: boolean;
  groupId: string | null;
  createdAtUtc: string;
}

/** Capability row: supported kinds carry the algorithm; absent kinds a reason. */
export interface CapabilityRow {
  kind: MeasurementKind;
  supported: boolean;
  /** Stable algorithm id for supported kinds (e.g. `euclidean-2pt`). */
  algorithm: string | null;
  /** Human-readable absence reason key for the panel (no invented copy). */
  reason: 'unimplemented-point-surface'
    | 'unimplemented-surface-surface'
    | 'unimplemented-geodesic'
    | 'unimplemented-dihedral'
    | 'unimplemented-radius'
    | 'unimplemented-curvature'
    | 'unimplemented-volume'
    | null;
}
