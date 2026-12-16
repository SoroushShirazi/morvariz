// ITEM 04 — section presets (pure, no DOM).
//
// Front / side / horizontal / center presets from STEP A evidence: Studio maps
// a 0..100 slider across the model extent per axis
// (offset = size/2 - (at/100)*size). Presets are therefore (axis, at, flip)
// triples — recomputed against the CURRENT bounds every time, never cached
// world values, so no drift when models change.

import type { ClipAxis } from './types';
import { percentToWorldOffset } from './planeMath';

export interface ClipPreset {
  id: string;
  axis: ClipAxis;
  /** Position 0..100 across the model extent on `axis`. */
  at: number;
  flip: boolean;
  /** World offset for a concrete model size (model units). */
  offsetFor: (size: number) => number;
}

function preset(id: string, axis: ClipAxis, at: number, flip: boolean): ClipPreset {
  return { id, axis, at, flip, offsetFor: (size) => percentToWorldOffset(at, size) };
}

/** Front: cut across Z at the model centre (keeps the front half by default). */
export const PRESET_FRONT = preset('front', 'z', 50, false);
/** Side: cut across X at the model centre. */
export const PRESET_SIDE = preset('side', 'x', 50, false);
/** Horizontal: cut across Y at the model centre. */
export const PRESET_HORIZONTAL = preset('horizontal', 'y', 50, false);
/** Center: keep the current axis, re-centre at 50, clear the flip. */
export const PRESET_CENTER_AT = 50;

export const CLIP_PRESETS: ClipPreset[] = [PRESET_FRONT, PRESET_SIDE, PRESET_HORIZONTAL];

export function presetById(id: string | null): ClipPreset | null {
  return CLIP_PRESETS.find((p) => p.id === id) ?? null;
}
