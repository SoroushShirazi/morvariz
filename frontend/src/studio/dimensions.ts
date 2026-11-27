// Numeric formatting shared by the digital studio surfaces.
//
// Two confirmed defects live here:
//  * Scale calibration rendered `0.00 × 0.00 × 0.00` because it read a
//    preflight record that case-file assets never populate. Extents now come
//    from the loaded mesh bounds (or null → "unknown", never fabricated zeros).
//  * Model comparison printed `2.724e+23` raw coordinate units for a 16-unit
//    mesh. Distances now go through a bounds validation plus a formatter that
//    cannot emit scientific notation.

export type Extents = readonly [number, number, number];

/** Extents are only valid when all three values are finite and non-negative. */
export function normalizeExtents(dims: readonly number[] | null | undefined): Extents | null {
  if (!dims || dims.length < 3) return null;
  const [x, y, z] = dims;
  if (![x, y, z].every((v) => typeof v === 'number' && Number.isFinite(v) && v >= 0)) return null;
  return [x, y, z];
}

/** `16.50 × 16.00 × 8.50`; an em dash when the geometry is not measured yet. */
export function formatExtents(dims: readonly number[] | null | undefined, digits = 2): string {
  const valid = normalizeExtents(dims);
  if (!valid) return '—';
  return valid.map((v) => v.toFixed(digits)).join(' × ');
}

/** True when every extent is zero: a degenerate/empty bounding box. */
export function hasExtent(dims: readonly number[] | null | undefined): boolean {
  const valid = normalizeExtents(dims);
  return valid !== null && valid.some((v) => v > 0);
}

/** Largest extent, or null when the geometry has no measurable bounds. */
export function largestExtent(dims: readonly number[] | null | undefined): number | null {
  const valid = normalizeExtents(dims);
  if (!valid) return null;
  const max = Math.max(...valid);
  return max > 0 ? max : null;
}

/**
 * Fixed-point number formatting that never produces scientific notation
 * (`2.724e+23` was leaking into the comparison UI). Non-finite values render
 * as an em dash.
 */
export function formatNumber(value: number | null | undefined, digits = 3): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return '—';
  const abs = Math.abs(value);
  // Very large or very small magnitudes: toFixed() itself switches to
  // exponential notation there, so use locale formatting without grouping.
  if (abs >= 10 ** 7 || (abs > 0 && abs < 10 ** -digits)) {
    return value.toLocaleString('en-US', { maximumFractionDigits: 20, useGrouping: false });
  }
  return value.toLocaleString('en-US', {
    minimumFractionDigits: digits,
    maximumFractionDigits: digits,
    useGrouping: false,
  });
}

/**
 * A sampled nearest-surface distance has to be believable for the loaded mesh.
 * 10^6 raw units is orders of magnitude beyond any dental scan; larger values
 * mean the comparison itself is invalid (degenerate normals / unit mismatch)
 * and must be presented as "not comparable" instead of a number.
 */
export const MAX_PLAUSIBLE_DISTANCE = 1e6;

export function isPlausibleDistance(value: number | null | undefined): boolean {
  if (value === null || value === undefined) return true;
  return Number.isFinite(value) && Math.abs(value) <= MAX_PLAUSIBLE_DISTANCE;
}
