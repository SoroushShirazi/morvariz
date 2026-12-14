// ITEM 09 — renderer + backend integration (adapter, no scene ownership).
//
// Viewport contract (ModelViewport already implements; documented here so the
// host never works around it):
//   * This module NEVER touches Studio.tsx / ModelViewport.tsx. The host maps
//     TA_Transform → ViewportModel fields:
//       position → position, quaternion → quaternion (overrides yaw/pitch),
//       yaw/pitch → rotationY/rotationX (radians), scale → scale.
//     recomputeMatrix() is the single source of truth for the displayed T.
//   * Gizmo: host forwards { modelId, mode } to setGizmo for 'translate' |
//     'rotate' only. 'scale' has NO gizmo path in ModelViewport — scale edits
//     are numeric-only (uniform, guarded). Never imply a scale handle exists.
//   * Camera is never a transform frame: setPreset/fit/frameModel only frame
//     the view. Alignment math never reads the camera.
//   * Clip planes (Item 04) are WORLD-space and apply AFTER transforms: move
//     the model and the section follows automatically. This module never
//     rewrites clip offsets on transform.
//   * Points render mode exposes no draggable surface: the adapter reports
//     `gizmoAvailable: false` and the toolbar shows the controlled fallback.
//
// Backend contract — NO new endpoint, NO transform version invented:
//   * Transforms are BROWSER-LOCAL display state (like camera poses). There is
//     no server transform version; persistence stance is documented, not
//     implemented: drafts/history/pairs/solutions live in memory and wipe on
//     scope change (taScopeKey). If a future server field lands, it must be
//     versioned + provenance-tagged; this module will adopt it, never invent it.
//   * Source bake (geometry rewrite) is explicitly NOT offered: prefer NONE
//     (non-destructive default). Any future bake must be explicit, versioned,
//     and provenance-recorded; no helper here performs one.
//
// Coexistence (STEP C integration evidence):
//   * 02 ToothSelection: FDI identity is stable under transforms — teeth are
//     never re-derived from positions. No child-independence is introduced:
//     whole-file moves only (locked models refuse handles).
//   * 03 ExplodedView: explode offsets are a SEPARATE additive layer applied
//     at ViewportModel derivation (mergeExplodePositions AFTER the TA
//     transform). Never double-applied: mergeTransformModels writes the base
//     position; explode adds on top in the same derivation pass.
//   * 04 Clipping: planes stay world-space; documented above.
//   * 05 MeshModes: shading-only; transforms never change renderMode/material.
//   * 06 MultiLayer: per-layer transforms are independent. This module moves
//     ONE model id; it never walks layers and never applies a global.
//   * 07 Measurements: anchors are model-space with a frame tag. Any committed
//     transform marks dependent measurements STALE (staleModelIds); the panel
//     surfaces pmStaleBody copy. Anchors are never silently remapped.
//   * 08 Analysis: deviation/provenance records pin sourceId + transform
//     snapshot; any input change invalidates (invalidateAnalysisOnMove).
//
// History merge (STEP C): the host owns ONE undo stack (SceneSnapshot).
// Push policy: exactly one host entry per TA COMMIT (apply / reset-part /
// align-apply). Drag ticks never push (store groups them). The TA store's own
// history entries carry before/after so the host can replay them into its
// stack without a second undo system — or treat the session as
// temporary-only with a documented reason (see TEMPORARY_ONLY_NOTE).

import type { TA_Transform, TA_Vec3 } from './types';

export interface TAPositionedModel {
  id: string;
  position: TA_Vec3;
  rotationY: number;
  rotationX: number;
  quaternion?: [number, number, number, number];
  scale?: number;
}

/** Merge committed TA transforms into a viewport model list (base layer).
 *  Models without an entry keep their position (added mid-session) — never
 *  jumped, never dropped. Explode offsets merge AFTER this (see above). */
export function mergeTransformModels<T extends TAPositionedModel>(
  models: T[],
  transforms: Record<string, TA_Transform>,
): T[] {
  let changed = false;
  const out = models.map((m) => {
    const t = transforms[m.id];
    if (!t) return m;
    changed = true;
    return {
      ...m,
      position: { ...t.position },
      quaternion: t.quaternion ? [...t.quaternion] as [number, number, number, number] : undefined,
      rotationY: t.yaw ?? 0,
      rotationX: t.pitch ?? 0,
      scale: t.scale,
    };
  });
  return changed ? out : models;
}

/** Measurement invalidation: every measurement anchored to a moved model id
 *  goes stale (frame-tagged, never remapped). Pure. */
export function staleModelIds(
  committed: { modelId: string } | null,
  anchoredModelIds: string[],
): string[] {
  if (!committed) return [];
  return anchoredModelIds.filter((id) => id === committed.modelId);
}

/** Analysis invalidation: any committed move invalidates provenance-bound
 *  analysis bound to that source (deviation, surface metrics). Pure. */
export function invalidateAnalysisOnMove(
  committedModelId: string | null,
  analysisSourceIds: string[],
): string[] {
  if (!committedModelId) return [];
  return analysisSourceIds.filter((id) => id === committedModelId);
}

/** Capability × algorithm × tests × limits (STEP C alignment-matrix row). */
export const ALIGNMENT_MATRIX = {
  capability: 'manual-rigid landmark alignment (explicit source/target refs)',
  algorithm: 'Horn quaternion + Jacobi eigen-solver (studio/alignment.ts kabsch); rigid-only, never scales',
  tests: 'validation.test.ts (pairs) + store.test.ts (no-overwrite, apply/reset)',
  limits: '≥3 non-collinear pairs; duplicate/collinear/poor-distribution rejected; failed runs never overwrite; preview residuals before apply',
} as const;

/** Automatic registration (ICP) is ABSENT — requirements for a future
 *  implementation (documented so nobody fakes one): explicit init transform,
 *  correspondence sampling budget, outlier rejection, convergence epsilon +
 *  iteration cap, RMS reporting, failure surfacing. The RegistrationStatus
 *  panel states "deferred" until all of these exist. */
export const ICP_REQUIREMENTS = [
  'explicit initial transform (no silent identity assumption)',
  'bounded correspondence sampling (no main-thread hang on dense meshes)',
  'outlier rejection policy with stated threshold',
  'convergence epsilon + iteration cap',
  'per-run RMS + residual reporting',
  'explicit failure state (never a silent partial transform)',
] as const;

/** Temporary-only history rationale (use when the host does NOT merge TA
 *  entries into its SceneSnapshot stack): session transforms are
 *  visualization-only previews; reversibility is guaranteed by exact
 *  base-restore on CANCEL plus WIPE on scope change. Prefer merging (one
 *  host entry per COMMIT); document the choice at the call site. */
export const TEMPORARY_ONLY_NOTE =
  'TA history is session-local visualization state. Committed transforms merge into the host SceneSnapshot stack (one entry per COMMIT); unmerged sessions restore exactly via CANCEL/WIPE.';

export const PERSISTENCE_STANCE =
  'browser-local only: no server transform version exists and none is invented here. Drafts, history, pairs and solutions wipe on case/model change.';
