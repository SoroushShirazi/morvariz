// ITEM 06 — comparison support (pure logic; no React, no rendering).
//
// Three comparison modes, each honest about what it is:
//   1. Overlay: two layers share one viewport with independent
//      visibility/opacity/color (the existing Studio `compare === 'overlay'`
//      path). No automatic alignment — positioning stays manual (Studio's
//      `overlayManualNote`); this module only selects the pair.
//   2. Before/after: ordered by import METADATA dates (`importedAtUtc` via
//      `importedAtOf`), never by filename chronology. Equal/missing stamps
//      yield `undetermined`, never a guessed order.
//   3. Side-by-side: exists ONLY if the host viewport infrastructure exists
//      (Studio's split slots `splitA`/`splitB`). This module reports the slot
//      pair; it never creates a second scene or renderer.
//
// Deviation is quantitative ONLY when geometrically computed: the supported
// path is `sampledDeviation` (frontend/studio/alignment.ts) — a
// vertex-sampled UNSIGNED approximation, labelled as such everywhere. No true
// surface distance exists; no signed distances, no heat values, and no
// clinical thresholds are ever produced here.

import { importedAtOf } from './layerIds';
import type { ScanLayer } from './types';

export type CompareMode = 'overlay' | 'before-after' | 'side-by-side';

export interface OverlaySelection {
  baseId: string;
  overlayId: string;
}

export function pickOverlayPair(layers: ScanLayer[], baseId: string, otherId: string): OverlaySelection | null {
  if (!baseId || !otherId || baseId === otherId) return null;
  const ids = new Set(layers.map((l) => l.id));
  if (!ids.has(baseId) || !ids.has(otherId)) return null;
  return { baseId, overlayId: otherId };
}

export type BeforeAfterOrder = 'a-before-b' | 'b-before-a' | 'undetermined';

export interface BeforeAfter {
  earlierId: string;
  laterId: string;
  order: BeforeAfterOrder;
  /** True when the order came from real metadata (both stamps finite). */
  dated: boolean;
}

export function resolveBeforeAfter(a: ScanLayer, b: ScanLayer): BeforeAfter {
  const ta = importedAtOf(a);
  const tb = importedAtOf(b);
  if (!ta || !tb || ta === tb) {
    return { earlierId: a.id, laterId: b.id, order: 'undetermined', dated: false };
  }
  return ta < tb
    ? { earlierId: a.id, laterId: b.id, order: 'a-before-b', dated: true }
    : { earlierId: b.id, laterId: a.id, order: 'b-before-a', dated: true };
}

export interface SideBySideSlots {
  slotA: string;
  slotB: string;
  /** False when the host has no split infrastructure (panel disables the mode). */
  supported: boolean;
}

/**
 * Side-by-side needs host split slots. Pass the host capability explicitly —
 * never probe the DOM, never create a renderer.
 */
export function resolveSideBySide(a: ScanLayer | null, b: ScanLayer | null, hostHasSplit: boolean): SideBySideSlots | null {
  if (!a || !b || a.id === b.id) return null;
  if (!hostHasSplit) return { slotA: a.id, slotB: b.id, supported: false };
  return { slotA: a.id, slotB: b.id, supported: true };
}

export interface DeviationLabel {
  mean: number;
  max: number;
  sampled: number;
  capped: boolean;
}

/**
 * Honest deviation label: vertex-sampled UNSIGNED approximation. The caller
 * passes the already-computed `sampledDeviation` output; this only formats.
 * Never invent thresholds or signed heat here.
 */
export function formatDeviationLabel(d: DeviationLabel, sampledWord: string): string {
  const base = `μ ${d.mean.toFixed(3)} · max ${d.max.toFixed(3)} · n ${d.sampled}`;
  return d.capped ? `${base} · ${sampledWord}` : base;
}

/** Comparison modes available given the layer count + host capability. */
export function availableCompareModes(layerCount: number, hostHasSplit: boolean): CompareMode[] {
  if (layerCount < 2) return [];
  const modes: CompareMode[] = ['overlay', 'before-after'];
  if (hostHasSplit) modes.push('side-by-side');
  return modes;
}
