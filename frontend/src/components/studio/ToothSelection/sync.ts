// ITEM 02 — Tooth Selection, STEP B: 2D ↔ 3D sync rule + documented limitation.
//
// SYNC RULE (normative):
//   * 2D arch map ↔ info panel: full two-way sync through the ToothSelection store.
//     Selecting in either surface updates the other; both read the same state.
//   * 2D selection → 3D viewport: MODEL-LEVEL ONLY. The current Studio scene holds
//     whole-arch single meshes with NO clinical segmentation (one geometry per loaded
//     model; mesh groups are import/indexing artefacts, not teeth). Therefore a selected
//     FDI NEVER highlights, isolates, or labels a mesh fragment, and a mesh click NEVER
//     produces an FDI code. `ModelViewport.onPickModel` reports a model id (or null for
//     empty space); this module resolves that to `{ kind: 'model', modelId }` and stops.
//   * 3D → 2D: not performed. Focusing a measurement still carries its manual
//     `CaseMeasurement.Tooth?` label as provenance text, never as mesh identity.
//
// What MUST NOT happen (explicitly forbidden):
//   * Assigning FDI codes to mesh fragments, groups, triangles, or click points.
//   * Driving clinical identity from the marketing `bodyPartsArchMapping`
//     (illustrative showcase anatomy — not a clinical source, never imported here).
//   * Persisting hover or inferring treatment from a selection.
//
// SMALLEST COMPATIBLE ADDITION (when clinical segmentation lands):
//   1. Server segments the mesh and tags each segment with a validated FDI code.
//   2. This module gains `interface ClinicalSegment { modelId: string; fdi: string }`
//      below (kept as a type-only stub today) and `resolveSegmentSync` maps a pick
//      `{ modelId, segmentFdi }` → validated FDI via `describeFdi`.
//   3. Until then, `FDI_SEGMENTATION_STATUS` stays `'absent'` and every consumer must
//      render the model-level limitation honestly (the map/panel do via `syncNote`).

import { describeFdi } from './fdi';

export type FdiSegmentationStatus = 'absent' | 'available';

/** Current Studio reality: whole-arch single mesh, no clinical segmentation. */
export const FDI_SEGMENTATION_STATUS: FdiSegmentationStatus = 'absent';

export type ViewportSync =
  | { kind: 'model'; modelId: string }
  | { kind: 'none'; modelId: null };

export interface ViewportModelRef {
  id: string;
}

/**
 * Model-level sync: an FDI selection frames/flags the loaded model, never a fragment.
 * Returns `{ kind: 'none' }` when the scene is empty so callers render "no model"
 * instead of inventing a mapping.
 */
export function resolveViewportSync(selectedFdi: string[], models: ViewportModelRef[]): ViewportSync {
  if (selectedFdi.length === 0 || models.length === 0) return { kind: 'none', modelId: null };
  const valid = selectedFdi.some((c) => describeFdi(c) !== null);
  if (!valid) return { kind: 'none', modelId: null };
  return { kind: 'model', modelId: models[0].id };
}

/**
 * Future stub: a clinically segmented mesh part carrying a server-validated FDI tag.
 * Type-only today — constructing one from client-side picking is forbidden until
 * the server ships segmentation (see module header).
 */
export interface ClinicalSegment {
  modelId: string;
  /** Server-validated FDI code for this segment (checked via `describeFdi`). */
  fdi: string;
}

export function isClinicalSegmentUsable(segment: ClinicalSegment): boolean {
  if (FDI_SEGMENTATION_STATUS !== 'available') return false;
  return describeFdi(segment.fdi) !== null;
}
