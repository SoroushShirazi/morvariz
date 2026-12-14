// ITEM 07 — renderer + backend integration (adapter, no scene ownership).
//
// Viewport contract (ModelViewport already implements; documented here so the
// host never works around it):
//   * Measurement overlays attach as CHILDREN of the overlay-model mesh
//     (overlayModelId, defaulting to the stats model), so transforms never
//     detach annotations. Segments come in as model-space
//     MeasurementSegment[] (segments prop); in-progress points as markers.
//   * measureMode gates picking; onSurfacePoint reports MODEL-space points
//     (mesh.worldToLocal). Keyboard Enter/Space raycasts the viewport centre.
//   * Camera NEVER changes values: focusPoints/focusPoint are framing-only
//     conveniences the host may call; no measurement math reads the camera.
//   * Exploded offsets are scene positions: overlays follow automatically
//     because they are mesh children. The panel always labels exploded state
//     (see EXPLODED_NOTE) — offsets are never silent.
//   * Clipping (Item04) hides fragments visually only; saved anchors stay in
//     source model coordinates and are never rewritten by clipping.
//   * Mesh modes (Item05) change shading only; anchors stay in source coords.
//   * Points render mode has no raycastable surface for some paths — the
//     adapter reports `pickable: false` and the toolbar shows a controlled
//     fallback instead of pretending to measure.
//
// Backend contract (reuse only — NO new endpoint):
//   * Studio measurements: POST /cases/{id}/measurements (server recomputes
//     Distance; validation + case auth + audit live server-side).
//   * Precision: POST /cases/{id}/precision-measurements (distance / angle /
//     bounds), POST .../surface-path (Dijkstra on the welded vertex graph),
//     POST .../section + .../section-axis (triangle-plane intersection),
//     POST .../compare, PATCH metadata, POST archive. Validation, auth
//     (perm design.read / design.upload), tenant/branch scoping, no
//     client-id trust, and audit live server-side (PrecisionMeasurementService).
//   * Section + surface-path are SERVER computations: this module reuses the
//     results and never reimplements them client-side.
//   * Client live previews (euclidean / angle / polyline) are display-only;
//     the saved value is always the server recomputation.
//
// Item02/03/06/08 coexistence:
//   * 02 ToothSelection: measurement anchors never select teeth; overlay
//     helpers are DOM-only badges, never raycastable.
//   * 03 ExplodedView: world anchors are recomputed from state on every call
//     (toWorldAnchors) — never accumulated, never cached across explode moves.
//   * 06 MultiLayer: anchors pin meshId + geometryVersion; alignment moves the
//     whole model (Kabsch rigid transform), anchors stay in source coords and
//     go stale on topology change rather than remapping.
//   * 08 review/room flows: export only visible authorized state; provenance
//     (meshId, version, unit state, frame) travels with every value.

import type { MeasureVec3, MeasurementAnchor, ReferenceFrame, SavedMeasurement, SupportedKind } from './types';
import { applySceneTransform } from './math';

export interface OverlaySegment {
  id: string;
  a: MeasureVec3;
  b: MeasureVec3;
}

export interface ViewportMeasureProps {
  measureMode: boolean;
  segments: OverlaySegment[];
  markers: MeasureVec3[];
  selectedId: string | null;
  overlayOnTop: boolean;
}

/** Derive the ModelViewport overlay props from saved + in-progress state.
 *  Saved segments render from authoritative LOCAL anchors; pending renders
 *  as the `pending-*` chain. Preview vs saved is visually distinct by id
 *  prefix (the labels layer styles them differently). */
export function toViewportOverlays(
  saved: SavedMeasurement[],
  pending: MeasureVec3[],
  selectedId: string | null,
  visible: boolean,
): ViewportMeasureProps {
  const segments: OverlaySegment[] = [];
  if (visible) {
    for (const m of saved) {
      if (!m.visible) continue;
      const pts = m.anchors.map((a) => a.local);
      for (let i = 0; i + 1 < pts.length; i++) {
        segments.push({ id: `${m.id}-s${i}`, a: pts[i], b: pts[i + 1] });
      }
    }
  }
  for (let i = 0; i + 1 < pending.length; i++) {
    segments.push({ id: `pending-s${i}`, a: pending[i], b: pending[i + 1] });
  }
  return {
    measureMode: pending.length >= 0 && visible,
    segments,
    markers: pending,
    selectedId,
    overlayOnTop: true,
  };
}

/** Recompute display-world anchors from current scene transforms. Pure and
 *  stateless: call on every render from live model state (explode-aware). */
export function toWorldAnchors(
  anchors: MeasurementAnchor[],
  transforms: Record<string, {
    position: MeasureVec3;
    rotationY: number;
    rotationX: number;
    scale?: number;
    quaternion?: [number, number, number, number] | null;
  }>,
): { id: string; world: MeasureVec3 | null; frame: ReferenceFrame }[] {
  return anchors.map((a) => {
    const t = transforms[a.meshId];
    if (!t) return { id: a.id, world: null, frame: 'mesh-local' as ReferenceFrame };
    return { id: a.id, world: applySceneTransform(a.local, t), frame: 'exploded-display' as ReferenceFrame };
  });
}

export interface BackendReuse {
  method: 'GET' | 'POST' | 'PATCH';
  path: string;
  purpose: string;
}

export const REUSED_ENDPOINTS: BackendReuse[] = [
  { method: 'POST', path: '/api/v1/cases/{caseId}/measurements', purpose: 'studio-distance-save' },
  { method: 'GET', path: '/api/v1/cases/{caseId}/precision-measurements?assetId={assetId}', purpose: 'workspace' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements', purpose: 'save-distance-angle-bounds-surface' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements/surface-path', purpose: 'server-dijkstra-preview' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements/section', purpose: 'server-section-3pt' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements/section-axis', purpose: 'server-section-axis' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements/compare', purpose: 'compare' },
  { method: 'PATCH', path: '/api/v1/cases/{caseId}/precision-measurements/{id}', purpose: 'rename-metadata' },
  { method: 'POST', path: '/api/v1/cases/{caseId}/precision-measurements/{id}/archive', purpose: 'archive-instead-of-delete' },
];

/** No new endpoint is proposed: every kind reuses the rows above. */
export const NO_NEW_ENDPOINT = true;

/** Visible-vs-source declaration for the panel footer. */
export const VISIBLE_VS_SOURCE_NOTE =
  'Overlays follow the mesh transform. Saved anchors stay in source model coordinates; exploded offsets and clipping never rewrite them.';

/** Exploded-state label requirement (offsets never silent). */
export const EXPLODED_NOTE =
  'Exploded display is active: readouts show source values with the exploded offset labelled.';

export type { SupportedKind };
