// Studio wiring contract for Exploded View (STEP C target; this file only).
//
// Nothing here touches Studio.tsx — it documents and provides the exact merge
// helpers the future wiring uses, so main / split-compare / three-view panes
// can never desync:
//
//   1. Parent keeps ONE `useExplodedView()` instance.
//   2. Parent derives `positions`/`offsets` from it and merges them into EVERY
//      ViewportModel list via `mergeExplodePositions` (main viewport, both
//      ComparePane slots, all three-view panes — same object, same frame).
//   3. Parent calls `handle.renderOnce()` in an effect on `offsets` change
//      (covers the reduced-motion path where no RAF loop runs).
//   4. Parent calls `resetForScope(caseId)` inside the existing caseId wipe
//      effect (Studio §3.1, same effect as the loaded-models wipe).
//   5. Guide/label objects from guides.ts are added as children of each model
//      mesh and cleared via `clearExplodeGuides` — never reparented.
//   6. Camera is never touched by explode code.
//
// Eligibility (STEP A): whole loaded files only — one single whole-arch mesh
// per file (upper / lower / die / wax-up). No clinical segmentation is ever
// performed here: a model is eligible when it is visible and unlocked.
// Locked models stay assembled and are reported, never forced.

import type { ExplodeVec3, ModelBounds } from './types';

/** Structural minimum for an eligibility check (matches LoadedModel fields). */
export interface EligibleModel {
  id: string;
  visible: boolean;
  locked?: boolean;
}

/**
 * Ids allowed to separate: visible and unlocked whole files. Locked models
 * are excluded (never auto-moved); hidden models stay hidden.
 */
export function selectEligibleIds(models: EligibleModel[]): string[] {
  return models.filter((m) => m.visible && !m.locked).map((m) => m.id);
}

/** Structural minimum for a position merge (matches ViewportModel fields). */
export interface PositionedModel {
  id: string;
  position: ExplodeVec3;
}

/**
 * Merge exploded positions into a viewport model list. Models without an
 * exploded position keep their current position (added mid-session, or
 * ineligible) — never jumped, never dropped.
 */
export function mergeExplodePositions<T extends PositionedModel>(
  models: T[],
  positions: Record<string, ExplodeVec3>,
): T[] {
  let changed = false;
  const out = models.map((m) => {
    const p = positions[m.id];
    if (!p) return m;
    changed = true;
    return { ...m, position: { x: p.x, y: p.y, z: p.z } };
  });
  return changed ? out : models;
}

/** Visibility override for the temporary isolate: solo `isolated`, hide the
 *  rest of the eligible set. Restored from snapshots on exit. */
export function mergeExplodeVisibility<T extends { id: string; visible: boolean }>(
  models: T[],
  active: boolean,
  isolated: string | null,
  hidden: string[],
): T[] {
  if (!active || !isolated) return models;
  const hiddenSet = new Set(hidden);
  return models.map((m) =>
    m.id === isolated ? (m.visible ? m : { ...m, visible: true }) : hiddenSet.has(m.id) ? { ...m, visible: false } : m,
  );
}

/**
 * Scope key for `resetForScope`: the case plus the exact loaded-model set.
 * Any load/unload/case switch changes the key and wipes explode state,
 * following the Studio caseId wipe effect.
 */
export function explodeScopeKey(caseId: string | null, modelIds: string[]): string {
  return `${caseId ?? 'local'}:${[...modelIds].sort().join(',')}`;
}

/** Derive renderable bounds from loaded models with computed boxes.
 *  `boxOf` returns the world-space bounding box (center + full size) of one
 *  model at assembled rest; models returning null are skipped (stay put). */
export function boundsFromBoxes(
  ids: string[],
  boxOf: (id: string) => { center: ExplodeVec3; size: ExplodeVec3 } | null,
): ModelBounds[] {
  const out: ModelBounds[] = [];
  for (const id of ids) {
    const box = boxOf(id);
    if (box) out.push({ id, center: { ...box.center }, size: { ...box.size } });
  }
  return out;
}
