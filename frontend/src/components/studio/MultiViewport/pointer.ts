// ITEM 10 — pointer routing (pure, no DOM, no three.js).
//
// Each pane picks with its OWN camera: a pointer event is normalized against
// that pane's canvas rect (per-pane offset/dimensions/position) and raycast
// through that pane's camera only. The ACTIVE viewport owns tooth,
// measurement, gizmo and annotation picking; hits reported by a non-active
// pane are dropped (no cross-pane leaks). Keyboard focus follows the same
// ownership: one pane is focused at a time; the fast-switch rail moves it.
//
// Normalization notes (STEP A evidence):
// - getBoundingClientRect + clientX/clientY are both CSS pixels, so the
//   device-pixel ratio cancels by construction: the same gesture yields the
//   same NDC on a 1x and a 3x display. `dpr` is accepted for call-site
//   symmetry with renderer sizing and documented as a no-op for NDC.
// - `cssZoom` covers ancestors with a CSS `zoom`/transform scale that the
//   caller measured (default 1). Offsets are divided by it before the NDC
//   mapping; coordinates themselves are never mirrored (RTL mirrors layout,
//   never geometry).
// - Touch: ModelViewport binds `touch-action: none` on its own canvas only
//   (one finger orbits, two fingers dolly+pan); page chrome keeps its
//   default manipulation behavior.

import type { ViewportId } from './types';

export interface PaneRect {
  left: number;
  top: number;
  width: number;
  height: number;
}

export interface Ndc {
  x: number;
  y: number;
}

export interface NormalizeOptions {
  /** Device-pixel ratio: no-op for NDC (CSS-px space cancels it). */
  dpr?: number;
  /** Ancestor CSS zoom/scale factor (default 1). */
  cssZoom?: number;
}

export function toNDC(
  clientX: number,
  clientY: number,
  rect: PaneRect,
  opts: NormalizeOptions = {},
): Ndc | null {
  const zoom = opts.cssZoom;
  const z = typeof zoom === 'number' && Number.isFinite(zoom) && zoom > 0 ? zoom : 1;
  // dpr deliberately unused: rect (CSS px) and client coords (CSS px) share
  // the same space, so DPR cancels. It stays in the signature so call sites
  // pass the full per-pane context explicitly (void-read keeps it honest).
  void opts.dpr;
  if (
    !Number.isFinite(clientX) ||
    !Number.isFinite(clientY) ||
    !Number.isFinite(rect.left) ||
    !Number.isFinite(rect.top) ||
    !Number.isFinite(rect.width) ||
    !Number.isFinite(rect.height) ||
    rect.width <= 0 ||
    rect.height <= 0
  ) {
    return null;
  }
  const nx = ((clientX - rect.left) / (rect.width * z)) * 2 - 1;
  const ny = -(((clientY - rect.top) / (rect.height * z)) * 2 - 1);
  if (!Number.isFinite(nx) || !Number.isFinite(ny)) return null;
  return { x: nx, y: ny };
}

/** Pane hit-test: last containing pane wins (topmost in paint order). */
export function paneAtPoint(
  panes: readonly { id: ViewportId; rect: PaneRect }[],
  clientX: number,
  clientY: number,
): ViewportId | null {
  let found: ViewportId | null = null;
  for (const pane of panes) {
    const { left, top, width, height } = pane.rect;
    if (width <= 0 || height <= 0) continue;
    if (clientX >= left && clientX <= left + width && clientY >= top && clientY <= top + height) {
      found = pane.id;
    }
  }
  return found;
}

/** Ownership gate: only the active viewport's picks are honored. */
export function ownsPick(activeViewportId: ViewportId, hitPaneId: ViewportId | null): boolean {
  return hitPaneId !== null && hitPaneId === activeViewportId;
}

/**
 * Route a pane-local pick to its owner. Returns the model id only when the
 * hit came from the active pane (empty-space clicks report null for the
 * ACTIVE pane so deselect still works); anything else is a cross-pane leak
 * and resolves to null.
 */
export function routePick(
  activeViewportId: ViewportId,
  hitPaneId: ViewportId | null,
  hitModelId: string | null,
): string | null {
  if (!ownsPick(activeViewportId, hitPaneId)) return null;
  return hitModelId;
}

/** Roving focus for the fast-switch rail (wraps; unknown current → edge). */
export function nextFocusId(
  orderedIds: readonly ViewportId[],
  currentId: ViewportId | null,
  delta: 1 | -1,
): ViewportId | null {
  if (orderedIds.length === 0) return null;
  const at = currentId === null ? -1 : orderedIds.indexOf(currentId);
  if (at === -1) return delta === 1 ? orderedIds[0] : orderedIds[orderedIds.length - 1];
  return orderedIds[(at + delta + orderedIds.length) % orderedIds.length];
}

/** Gesture ownership for a pane root (canvas keeps 'none' via ModelViewport). */
export function touchActionFor(interactionEnabled: boolean): 'none' | 'manipulation' {
  return interactionEnabled ? 'none' : 'manipulation';
}
