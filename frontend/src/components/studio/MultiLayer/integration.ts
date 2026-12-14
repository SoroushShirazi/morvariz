// ITEM 06 — renderer integration (adapter, no scene ownership).
//
// The adapter never touches three.js: it maps MultiLayer state onto the props
// the host (Studio) already owns — per-model visible/opacity/color,
// position/quaternion/scale, and the existing overlay/split slots. The
// ModelViewport renderer does the rest.
//
// Contracts honored here (all implemented by ModelViewport + Studio already):
//   * Visibility: `visible` per model id. Isolate = solo-view gate computed
//     here, prefs preserved (SHOW_ALL / clear restores exactly).
//   * Appearance: `opacity` (< 1 enables transparency; stored asset untouched),
//     `color` (sRGB hex), `renderMode` — per-layer via the existing paths only.
//     No duplicate material engines, no second scene.
//   * Transform ownership: visual-only position/rotation/quaternion/scale flow
//     into ViewportModel fields; source buffers are never rewritten.
//   * Clipping / mesh-mode / selection coexistence: this adapter writes ONLY
//     the visual fields above. Clip planes, diagnostic overlays, explode
//     offsets, and measurement anchors live elsewhere and are never cleared
//     or rewritten here. Per-layer render modes compose with clipping exactly
//     as Studio's paths already do (points mode + clip = renderer-defined).
//   * No cross-layer selection leaks: selection is by stable layer id; the
//     adapter never invents ids and never forwards DOM helpers (clip helpers
//     are DOM-only, annotation layers are geometry-kept — both untouched).
//   * Overlay compare: Studio renders compare==='overlay' with forced-visible
//     members; this adapter reports the two member ids so the host keeps its
//     existing slot logic (no new compare engine).

import type { RenderMode } from '../../../studio/ModelViewport';
import type { MultiLayerState } from './store';
import type { LayerTransform } from './types';

/** Viewport-bound visual fields for one layer (host merges into ViewportModel). */
export interface LayerViewportVisual {
  id: string;
  visible: boolean;
  color: number;
  opacity: number;
  renderMode: RenderMode;
  position: LayerTransform['position'];
  rotationY: number;
  rotationX: number;
  quaternion?: [number, number, number, number];
  scale?: number;
}

/**
 * Effective visibility: isolate gates the whole scene to one layer; the
 * layer's own flag still applies inside the gate (hiding the isolated layer
 * shows an empty scene — honest, never auto-unhides).
 */
export function effectiveVisible(state: MultiLayerState, id: string, own: boolean): boolean {
  if (state.isolatedId !== null && state.isolatedId !== id) return false;
  return own;
}

export function toViewportVisuals(state: MultiLayerState): LayerViewportVisual[] {
  return state.layers.map((l) => ({
    id: l.id,
    visible: effectiveVisible(state, l.id, l.display.visible),
    color: l.display.color,
    opacity: l.display.opacity,
    renderMode: l.display.renderMode,
    position: { ...l.transform.position },
    rotationY: l.transform.rotationY,
    rotationX: l.transform.rotationX,
    ...(l.transform.quaternion ? { quaternion: l.transform.quaternion } : {}),
    ...(l.transform.scale !== undefined ? { scale: l.transform.scale } : {}),
  }));
}

/** Overlay member ids for the host's existing compare==='overlay' slot logic. */
export function overlayMemberIds(baseId: string, overlayId: string): string[] {
  return baseId === overlayId ? [baseId] : [baseId, overlayId];
}

export type ClipViewport = {
  setClipPlanes: (planes: { offset: number; axis: 'x' | 'y' | 'z'; flip: boolean }[] | null) => void;
};

export type GizmoViewport = {
  setGizmo: (gizmo: { modelId: string; mode: 'translate' | 'rotate' } | null) => void;
};

/**
 * Gizmo reuse contract: the gizmo attaches to the MOVING layer only, in the
 * given mode. Attaching to the reference is refused (returns false, attaches
 * nothing) — reference never moves.
 */
export function attachMoveGizmo(
  viewport: GizmoViewport | null,
  state: MultiLayerState,
  mode: 'translate' | 'rotate',
): boolean {
  if (!viewport || !state.movingId) return false;
  if (state.movingId === state.referenceId) return false;
  viewport.setGizmo({ modelId: state.movingId, mode });
  return true;
}

export function detachGizmo(viewport: GizmoViewport | null): void {
  viewport?.setGizmo(null);
}

/**
 * Visible-vs-source declaration for layers. Transforms and display prefs are
 * visual only: saved measurements, annotations, and stored files stay in
 * source model coordinates whatever the current layer state is.
 */
export const LAYER_VISIBLE_VS_SOURCE_NOTE =
  'Layers change the view only. Saved measurements and annotations stay in source model coordinates; stored files are never modified.';
