// ITEM 09 — Transform & Alignment shared types (pure, no DOM, no three.js).
//
// Frame vocabulary (strict; never mixed):
//   * source    — the model being moved (alignment "moving" party). Only the
//                 source transform is ever written; the reference never moves.
//   * reference — the fixed target model (alignment "reference" party).
//   * local     — mesh-local coordinates (stored geometry, never rewritten).
//   * world     — scene coordinates after the object transform is applied.
//   * workspace — the Studio scene (all models); clip planes + camera live here.
//   * anatomical— valid ONLY when the host asserts a labelled anatomy frame
//                 (e.g. FDI selection, Item 02); otherwise the field stays null
//                 and nothing claims an anatomical frame.
//   * camera    — NEVER a transform frame. Camera poses frame the view only.
//
// Object vs source vs alignment:
//   * object transform = display-only scene placement (position/quaternion/
//     scale). The stored asset bytes never change.
//   * source bake = an explicit, versioned geometry rewrite. Prefer NONE
//     (non-destructive default); this module never bakes silently.
//   * alignment = explicit source→reference rigid solution with provenance.

export interface TA_Vec3 {
  x: number;
  y: number;
  z: number;
}

/** Quaternion [x, y, z, w], unit-length. Internal rotation representation. */
export type TA_Quat = [number, number, number, number];

/** Euler angles in degrees for DISPLAY ONLY. Order is always YXZ-equivalent
 *  yaw-then-pitch (R = Ry(yaw) · Rx(pitch)); see transformMath.ts. Gimbal
 *  singularity at pitch = ±90° is documented there, never hidden. */
export interface TA_EulerDeg {
  yawDeg: number;
  pitchDeg: number;
}

/** Display-only object transform. Scale is uniform-first (see validation.ts). */
export interface TA_Transform {
  position: TA_Vec3;
  /** Full orientation. Absent = identity (yaw/pitch Euler fallback). */
  quaternion?: TA_Quat;
  /** Euler fallback in degrees (Studio rotationY/rotationX fields). */
  yaw?: number;
  pitch?: number;
  /** Uniform scene scale. Source geometry untouched. */
  scale: number;
}

/** Row-major 4x4 homogeneous matrix, length 16.
 *  Convention: column vector, p' = T · p with T = [R t; 0 1]. */
export type TA_Mat4 = [
  number, number, number, number,
  number, number, number, number,
  number, number, number, number,
  number, number, number, number,
];

export type TA_GizmoMode = 'off' | 'translate' | 'rotate' | 'scale';
export type TA_Space = 'local' | 'world';
export type TA_PivotKind = 'origin' | 'center' | 'bbox' | 'user';

export interface TA_Pivot {
  kind: TA_PivotKind;
  /** Only for kind === 'user' (model-space point). */
  point?: TA_Vec3;
}

export type TA_FrameId = 'source' | 'reference' | 'local' | 'world' | 'workspace';

/** One landmark correspondence: source point ↔ reference point. */
export interface TA_LandmarkPair {
  id: string;
  source: TA_Vec3;
  reference: TA_Vec3;
}

/** Explicit alignment record: which source was solved against which
 *  reference, with what pairs, and what provenance. Never overwritten by a
 *  failed run (store enforces this). */
export interface TA_AlignmentRecord {
  sourceId: string;
  referenceId: string;
  pairCount: number;
  /** RMS residual in model units (from the solver). */
  rms: number;
  /** Per-pair residuals in model units (same order as the pairs). */
  residuals: number[];
  rotation: [number, number, number, number, number, number, number, number, number];
  translation: TA_Vec3;
  /** Source transform BEFORE apply (exact restore target for cancel/reset). */
  preAlign: TA_Transform;
  appliedAtUtc: string;
  /** Browser-local only: no server transform version exists (see integration.ts). */
  provenance: 'browser-local-preview' | 'browser-local-applied';
}

/** Registration status: manual rigid is real; ICP is honestly deferred. */
export type TA_RegistrationKind = 'manual-rigid' | 'icp-automatic';
export interface TA_RegistrationStatus {
  kind: TA_RegistrationKind;
  /** ICP is ABSENT: this stays 'deferred' with requirements listed. */
  state: 'idle' | 'ready' | 'solving' | 'applied' | 'failed' | 'deferred';
  detail?: string;
}

export interface TA_HistoryEntry {
  id: string;
  label: string;
  modelId: string;
  before: TA_Transform;
  after: TA_Transform;
  atUtc: string;
}

/** Wipe scope: case/model change discards drafts + history (documented). */
export function taScopeKey(caseId: string | null, assetId: string | null): string {
  return `${caseId ?? 'local'}:${assetId ?? 'local'}`;
}
