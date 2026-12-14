// ITEM 08 — heatmap mapping (pure, no DOM, no three.js).
//
// Heatmaps render ONLY from real per-vertex / per-face / per-region values:
//   * value -> color is a fixed blue (low) to red (high) ramp in the same
//     family as the viewport density colours (strictly relative, never a
//     quality score);
//   * normalization is linear between lo/hi with clamping; `p1p99` winsorises
//     the range at the 1st/99th percentiles (documented approximation —
//     outliers compress the scale instead of saturating it);
//   * invalid values (NaN/Infinity, degenerate faces without a value) never
//     enter the range and render in a distinct neutral gray;
//   * uniform fields map every element to the neutral midpoint (never to an
//     extreme that would imply variation where there is none).
// Ownership: the coloured attribute lives on a viewport-owned geometry clone
// (same contract as the ModelViewport density mode). The source buffer is
// never rewritten; "restore original material" means dropping the clone.

import type { HeatNormalization } from './types';

/** Distinct invalid colour (gray — never on the blue/red data ramp). */
export const HEAT_INVALID_CSS = 'rgb(154, 163, 178)';

/** Neutral midpoint t for uniform fields (no implied variation). */
export const HEAT_NEUTRAL_T = 0.5;

export interface HeatMapping {
  /** Data minimum (or p1 under winsorise). */
  min: number;
  /** Data maximum (or p99 under winsorise). */
  max: number;
  /** Normalisation floor actually used. */
  lo: number;
  /** Normalisation ceiling actually used. */
  hi: number;
  /** Per-element t in [0,1] (HEAT_NEUTRAL_T when the field is uniform). */
  t: number[];
  /** Per-element invalid flag (no value — renders HEAT_INVALID_CSS). */
  invalid: boolean[];
  /** Count of values clamped by the p1/p99 winsorise (0 for minmax). */
  clamped: number;
}

function quantile(sorted: number[], q: number): number {
  if (sorted.length === 0) return NaN;
  const at = q * (sorted.length - 1);
  const lo = Math.floor(at);
  const hi = Math.ceil(at);
  if (lo === hi) return sorted[lo];
  const frac = at - lo;
  return sorted[lo] * (1 - frac) + sorted[hi] * frac;
}

/** Map raw values to [0,1] under the configured normalisation. Deterministic. */
export function normalizeHeat(values: number[], mode: HeatNormalization): HeatMapping {
  const invalid = values.map((v) => !Number.isFinite(v));
  const finite = values.filter((v) => Number.isFinite(v)).sort((a, b) => a - b);
  if (finite.length === 0) {
    return { min: NaN, max: NaN, lo: NaN, hi: NaN, t: values.map(() => HEAT_NEUTRAL_T), invalid, clamped: 0 };
  }
  const min = finite[0];
  const max = finite[finite.length - 1];
  let lo = min;
  let hi = max;
  if (mode === 'p1p99' && finite.length >= 3) {
    lo = quantile(finite, 0.01);
    hi = quantile(finite, 0.99);
  }
  if (!(hi > lo) || !Number.isFinite(lo) || !Number.isFinite(hi)) {
    // Uniform field: neutral midpoint for every element (no fake extremes).
    return { min, max, lo: min, hi: max, t: values.map(() => HEAT_NEUTRAL_T), invalid, clamped: 0 };
  }
  let clamped = 0;
  const t = values.map((v) => {
    if (!Number.isFinite(v)) return HEAT_NEUTRAL_T;
    if (v < lo) {
      clamped += 1;
      return 0;
    }
    if (v > hi) {
      clamped += 1;
      return 1;
    }
    return (v - lo) / (hi - lo);
  });
  return { min, max, lo, hi, t, invalid, clamped };
}

function hslToRgb(h: number, s: number, l: number): [number, number, number] {
  const c = (1 - Math.abs(2 * l - 1)) * s;
  const hp = (((h % 1) + 1) % 1) * 6;
  const x = c * (1 - Math.abs((hp % 2) - 1));
  let r = 0;
  let g = 0;
  let b = 0;
  if (hp < 1) {
    r = c;
    g = x;
  } else if (hp < 2) {
    r = x;
    g = c;
  } else if (hp < 3) {
    g = c;
    b = x;
  } else if (hp < 4) {
    g = x;
    b = c;
  } else if (hp < 5) {
    r = x;
    b = c;
  } else {
    r = c;
    b = x;
  }
  const m = l - c / 2;
  return [
    Math.round((r + m) * 255),
    Math.round((g + m) * 255),
    Math.round((b + m) * 255),
  ];
}

/**
 * Value -> colour: hue 0.66 (blue) at t=0 to hue 0 (red) at t=1,
 * S 0.85 / L 0.5 — the same family as the viewport density colours.
 * t is clamped; output is deterministic 0..255 triples.
 */
export function heatRgb(t: number): [number, number, number] {
  const clamped = Number.isFinite(t) ? Math.min(1, Math.max(0, t)) : HEAT_NEUTRAL_T;
  return hslToRgb(0.66 * (1 - clamped), 0.85, 0.5);
}

/** CSS rendering of heatRgb (for legend swatches). */
export function heatCss(t: number): string {
  const [r, g, b] = heatRgb(t);
  return `rgb(${r}, ${g}, ${b})`;
}

export interface HeatLegendData {
  /** Stable metric code (rendered verbatim like server check codes). */
  metric: string;
  /** Unit label (model units, degrees, or count — never invented). */
  unit: string;
  min: number;
  max: number;
  /** Selection scope label (entire mesh / region id / component). */
  selection: string;
  /** Threshold/invalid note (e.g. gate in degrees, invalid-as-gray). */
  thresholdNote: string | null;
  /** Counts for the legend footer. */
  invalidCount: number;
  clampedCount: number;
}

/** Build legend data from a mapping (pure — the component only renders it). */
export function buildHeatLegend(args: {
  metric: string;
  unit: string;
  mapping: HeatMapping;
  selection: string;
  thresholdNote: string | null;
}): HeatLegendData {
  return {
    metric: args.metric,
    unit: args.unit,
    min: args.mapping.min,
    max: args.mapping.max,
    selection: args.selection,
    thresholdNote: args.thresholdNote,
    invalidCount: args.mapping.invalid.filter(Boolean).length,
    clampedCount: args.mapping.clamped,
  };
}

/** Restore contract: dropping the heat clone restores the source material. */
export const HEATMAP_OWNERSHIP_NOTE =
  'The heatmap lives on a viewport-owned geometry clone. The source buffer is never rewritten; restore drops the clone.';
