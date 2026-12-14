// ITEM 05 — renderer integration (adapter, no scene ownership).
//
// The adapter never touches three.js: it maps MeshModeState to the props the
// host already owns (per-model renderMode/opacity + showBoundary/showDegenerate
// + clip planes) and documents the contracts ModelViewport already implements.
//
// Material-preservation contract (implemented by recordOriginals /
// restoreOriginals in modeState.ts; the viewport does the rest):
//   * Record originals (renderMode + opacity per model id) on first commit.
//   * Restore bit-for-bit on Solid reselect, mode exit, model switch, and
//     unmount — the host effect cleanup calls restoreOriginals.
//   * Never mutate shared instances: ModelViewport creates one material per
//     mesh, so per-model patches cannot leak across models; this adapter holds
//     no material references at all (state + ids only).
//   * Temp resources: this module allocates none (no geometries, no materials,
//     no scene). Viewport-owned clones (points/density) are disposed by the
//     renderer on switch/removal/unmount. No duplicate scene is ever created.
//
// Coexistence (per the existing architecture):
//   * Clipping / explode / selection are preserved: commits only write
//     renderMode + opacity; clip planes, explode offsets, and selection state
//     live elsewhere and are never cleared here. Diagnostic overlays render as
//     children of the overlay-model mesh, so explode offsets move them along,
//     and they are never selectable as teeth (viewport marks them diag).
//   * Overlays follow the viewport's stats/overlay model (single-model path),
//     NOT the mode scope: boundary/degenerate toggles light the model Studio
//     already reports stats for. The panel says so instead of implying per-model
//     overlays.
//   * Points mode clears diagnostic overlays (renderer effect requires Mesh).

import type { RenderMode } from '../../../studio/ModelViewport';
import { canComposeOverlay } from './modeState';
import type { MeshModeId, MeshModeState, MeshOverlayId } from './types';

export interface ModeOverlayProps {
  showBoundary: boolean;
  showDegenerate: boolean;
  /** Set when an overlay request was refused (points mode) — panel message. */
  refused: MeshOverlayId[];
}

/**
 * Derive the ModelViewport diagnostic props from state + the committed base
 * mode. Boundary/degenerate compose with Mesh-backed modes only; a points
 * commit refuses them with an explicit reason instead of silently dropping.
 */
export function toOverlayProps(state: MeshModeState, mode: MeshModeId): ModeOverlayProps {
  const refused: MeshOverlayId[] = [];
  const allow = canComposeOverlay(mode, 'boundary');
  const showBoundary = state.overlays.boundary && allow;
  const showDegenerate = state.overlays.degenerate && allow;
  if (state.overlays.boundary && !showBoundary) refused.push('boundary');
  if (state.overlays.degenerate && !showDegenerate) refused.push('degenerate');
  return { showBoundary, showDegenerate, refused };
}

/** Narrow render-mode value from an untrusted source (never throws). */
export function sanitizeMode(value: unknown, fallback: RenderMode = 'solid'): RenderMode {
  return value === 'solid' ||
    value === 'wireframe' ||
    value === 'points' ||
    value === 'normals' ||
    value === 'density'
    ? value
    : fallback;
}

/**
 * Visible-vs-source declaration for mesh modes. Changing the mode never
 * rewrites geometry: measurements, annotations, and saved anchors stay in
 * source model coordinates whatever the current shading is.
 */
export const MODE_VISIBLE_VS_SOURCE_NOTE =
  'Mesh modes change shading only. Saved measurements and annotations stay in source model coordinates.';

/** Overlays light the viewport stats model (existing arch), not the mode scope. */
export const OVERLAY_SCOPE_NOTE =
  'Diagnostic overlays follow the model the viewport already reports statistics for — not the per-model/global mode scope.';

/** Transparent depth behavior (renderer defaults, documented — not changed). */
export const TRANSPARENT_DEPTH_NOTE =
  'Transparent keeps depth testing and writing as the renderer leaves them (three defaults); the transparent pass is sorted. Occluded surfaces stay occluded — this is controlled opacity, never an X-ray.';

/** Wireframe-overlay second-pass requirement (unsupported — documented). */
export const WIREFRAME_OVERLAY_NOTE =
  'A true solid+wireframe overlay needs a second pass with polygonOffset (factor/units) or it z-fights. The renderer owns one material per mesh, so the entry stays disabled until that pass exists.';

/** Flat/smooth shading wiring (unsupported — documented, no geometry fallback). */
export const FLAT_SHADING_NOTE =
  'Flat shading needs the MeshStandardMaterial.flatShading flag plus a program update; the renderer never sets it. Rewriting geometry to fake facets is never an alternative.';

/** Normal-arrow overlay status (not implemented — documented). */
export const NORMAL_ARROWS_NOTE =
  'Sampled normal arrows exist nowhere in the renderer. Whole-surface normals coloring is the supported path; arrows ship only if implemented and tested.';

/** Vertex-marker overlay status (points mode is the supported path). */
export const VERTEX_MARKERS_NOTE =
  'Points mode shows actual vertex positions. A labelled sampled-marker overlay needs renderer work; sampling must be deterministic and labelled when sampled.';

/** Face-orientation review facts (exclusive lens — changes nothing rendered). */
export const FACE_ORIENTATION_NOTE =
  'Current culling: FrontSide, counter-clockwise front (three defaults; the renderer sets no side). Winding is a view convention here — never a manifold or watertightness proof.';
