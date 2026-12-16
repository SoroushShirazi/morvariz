// ITEM 04 — renderer integration (adapter, no scene ownership).
//
// Visual clipping ONLY via the existing ModelViewport path:
//   * world-space THREE.Plane pool, renderer.localClippingEnabled = true
//   * single-plane first (setClip / setClipEx equivalent), multi-plane via
//     setClipPlanes + per-model re-apply on every workspace sync
//   * stable ordering by plane id (never array indices)
//   * cleanup = setClipPlanes(null) on exit / switch / unmount
//
// Material contract (ModelViewport already implements; documented here so the
// host never works around it):
//   * Per-mesh materials: ModelViewport creates one material per mesh, so the
//     adapter never mutates a shared material globally. Do NOT assign
//     clippingPlanes to a shared material yourself.
//   * Restore: setClipPlanes(null) clears clippingPlanes on every mesh and
//     flags needsUpdate once (program switch). No per-plane disposal: the pool
//     is viewport-owned.
//   * Transparent / double-sided: clipping applies before blending; a clipped
//     transparent mesh shows the hollow interior (no cap-fill — none exists,
//     never faked). Honest message in the panel, not a rendered cap.
//   * Unsupported: points clouds (PointsMaterial) and normals/density debug
//     materials do not clip in this path — the adapter reports
//     `unsupported: true` and the panel shows a controlled fallback instead of
//     pretending to cut.
//
// Unions/intersections: every enabled plane clips its negative half-space, so
// N planes keep the INTERSECTION of kept half-spaces (documented in the panel
// tooltip). Order-independent.
//
// Item02/Item03/measurement contract:
//   * Selection (Item02): helpers are DOM-only badges — never added to the
//     scene, never raycastable, never selectable as a tooth.
//   * Explode (Item03): planes are world-space and recomputed from state, so
//     clipping applies AFTER explode offsets automatically.
//   * Measurements/annotations: overlays are declared visible-vs-source — the
//     viewport hides clipped fragments visually, but saved measurement anchors
//     stay in source (model) coordinates and are never rewritten by clipping.
//   * Mesh modes: solid/wireframe obey clip; points report unsupported.

import type { ClipAxis, ClippingState, RendererClipPlane } from './types';
import { axisOfNormal, normalizeNormal } from './planeMath';

export interface ClipApplyResult {
  /** Payload for ViewportHandle.setClipPlanes (null = clear). */
  planes: RendererClipPlane[] | null;
  /** True when nothing could be forwarded (all planes invalid/unsupported). */
  unsupported: boolean;
  reason: 'ok' | 'inactive' | 'none-enabled' | 'non-axis-normal' | 'non-finite-offset';
}

export type ClipViewport = {
  setClipPlanes: (planes: { offset: number; axis: ClipAxis; flip: boolean }[] | null) => void;
};

/**
 * Derive the renderer payload from state. Single mode forwards the first
 * enabled plane (stable id order); multi mode forwards every enabled plane.
 * Recomputes from state on every call — never accumulates.
 */
export function toRendererPlanes(state: ClippingState): ClipApplyResult {
  if (!state.active) return { planes: null, unsupported: false, reason: 'inactive' };
  const ordered = [...state.planes].sort((a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0));
  const pool = state.mode === 'single' ? ordered.slice(0, 1) : ordered;
  const out: RendererClipPlane[] = [];
  for (const p of pool) {
    if (!p.enabled) continue;
    // Arbitrary normals are math-valid but renderer-unsupported: refuse with a
    // controlled reason instead of snapping to the nearest axis.
    const n = normalizeNormal(p.normal);
    if (!n) return { planes: null, unsupported: true, reason: 'non-finite-offset' };
    const axis = axisOfNormal(n);
    if (!axis) return { planes: null, unsupported: true, reason: 'non-axis-normal' };
    if (!Number.isFinite(p.offset)) return { planes: null, unsupported: true, reason: 'non-finite-offset' };
    out.push({ offset: p.offset, axis, flip: p.inverted });
  }
  if (out.length === 0) return { planes: null, unsupported: false, reason: 'none-enabled' };
  return { planes: out, unsupported: false, reason: 'ok' };
}

/** Apply state to the viewport. Returns the result for panel messaging. */
export function applyClip(viewport: ClipViewport | null, state: ClippingState): ClipApplyResult {
  const result = toRendererPlanes(state);
  if (!viewport) return result;
  viewport.setClipPlanes(result.planes);
  return result;
}

/** Cleanup contract: call on exit / model switch / unmount. */
export function clearClip(viewport: ClipViewport | null): void {
  viewport?.setClipPlanes(null);
}

/**
 * Visible-vs-source declaration for measurements/annotations. The renderer
 * hides clipped fragments visually; source anchors never move.
 */
export const VISIBLE_VS_SOURCE_NOTE =
  'Clipping hides fragments visually only. Saved measurements stay in source model coordinates.';
