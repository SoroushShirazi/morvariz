// ITEM 04 — Clipping & Section View (STEP B/C+D frontend). Owner-only writes.
//
// Temporary, visual-only section: world-space THREE.Plane clipping through the
// existing ModelViewport renderer path (localClippingEnabled + stable Plane
// pool + per-model re-apply). STEP A evidence rules enforced here:
//   * NEVER a true CAD cut: no cap-fill, no contour extraction, no solid
//     splitting (none exists in the renderer — do NOT fake it).
//   * Server section (Precision, mesh-local triangle-plane intersection) is a
//     separate concern with its own API; never mix the two.
//   * Units are model units unless the host passes a declared-mm label.
//     This module never assumes millimetres.
//   * Planes are temporary visualization only: never persisted into a patient
//     record, never part of case data; wiped on unmount / model change.

/** World axis the renderer path supports (ModelViewport setClipPlanes). */
export type ClipAxis = 'x' | 'y' | 'z';

/** Minimal 3-component vector. Plain data so math/tests never import three.js. */
export interface ClipVec3 {
  x: number;
  y: number;
  z: number;
}

/** Clipping coordinate space. Only 'world' reaches the renderer. */
export type ClipSpace = 'world';

/** Single-plane first; 'multi' fans out via setClipPlanes (existing path). */
export type ClipMode = 'single' | 'multi';

/**
 * One visual clipping plane. The stable `id` is the identity (never an array
 * index). `normal` is always derived from (`axis`, `inverted`) — never
 * accumulated — so repeated drags cannot drift.
 */
export interface ClipPlaneState {
  /** Stable identity (e.g. `clip-<rand>`). Never an array index. */
  id: string;
  enabled: boolean;
  /** Renderer axis. Arbitrary normals are math-only (see planeMath). */
  axis: ClipAxis;
  /** Unit normal, derived from axis+inverted. */
  normal: ClipVec3;
  /** World-space offset along the axis (model units). Recomputed, not +=. */
  offset: number;
  /** UI position 0..100 across the model extent along `axis`. */
  at: number;
  /** Display anchor for the helper readout (world units, LTR). */
  position: ClipVec3;
  /** Display-only orientation readout (axis-derived; renderer has no tilt). */
  orientation: ClipVec3;
  space: ClipSpace;
  /** Maps to the renderer `flip` flag. */
  inverted: boolean;
  /** DOM-only helper readout (never a scene object, never raycastable). */
  helper: boolean;
  locked: boolean;
  presetId: string | null;
}

/** The one clipping store. Isolated from case data by construction. */
export interface ClippingState {
  /** Master switch. False = renderer receives null (clip cleared). */
  active: boolean;
  mode: ClipMode;
  planes: ClipPlaneState[];
  activePlaneId: string | null;
  /** Host hint only: the renderer path is global; filtering stays host-side. */
  affectedModelIds: string[];
}

/** Payload the ModelViewport renderer path already accepts. */
export interface RendererClipPlane {
  offset: number;
  axis: ClipAxis;
  flip: boolean;
}
