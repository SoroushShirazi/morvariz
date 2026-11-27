// Unit tests for the dimension/number helpers used by Scale calibration and
// Model comparison (see dimensions.ts for the defects they guard).
import { describe, expect, it } from 'vitest';
import {
  formatExtents,
  formatNumber,
  hasExtent,
  isPlausibleDistance,
  largestExtent,
  normalizeExtents,
} from './dimensions';

describe('normalizeExtents', () => {
  it('accepts three finite non-negative extents', () => {
    expect(normalizeExtents([16.5, 16, 8.5])).toEqual([16.5, 16, 8.5]);
  });
  it('rejects missing, short, negative and non-finite values', () => {
    expect(normalizeExtents(null)).toBeNull();
    expect(normalizeExtents(undefined)).toBeNull();
    expect(normalizeExtents([1, 2])).toBeNull();
    expect(normalizeExtents([1, -2, 3])).toBeNull();
    expect(normalizeExtents([1, Number.NaN, 3])).toBeNull();
    expect(normalizeExtents([1, Number.POSITIVE_INFINITY, 3])).toBeNull();
  });
});

describe('formatExtents', () => {
  it('prints the loaded mesh extents (the 16.5 × 16 × 8.5 case)', () => {
    expect(formatExtents([16.5, 16, 8.5])).toBe('16.50 × 16.00 × 8.50');
  });
  it('prints an em dash instead of fabricated zeros when geometry is unknown', () => {
    expect(formatExtents(null)).toBe('—');
    expect(formatExtents([0, 0, 0])).toBe('0.00 × 0.00 × 0.00');
    expect(hasExtent([0, 0, 0])).toBe(false);
  });
  it('honours the digit count', () => {
    expect(formatExtents([16.5123, 16, 8.5], 3)).toBe('16.512 × 16.000 × 8.500');
  });
});

describe('largestExtent', () => {
  it('returns the largest loaded extent', () => {
    expect(largestExtent([16.5, 16, 8.5])).toBe(16.5);
  });
  it('returns null for unknown or empty geometry', () => {
    expect(largestExtent(null)).toBeNull();
    expect(largestExtent([0, 0, 0])).toBeNull();
  });
});

describe('formatNumber', () => {
  it('keeps the fixed UI precision', () => {
    expect(formatNumber(2.72425948022576)).toBe('2.724');
  });
  it('never renders scientific notation for huge or tiny values', () => {
    expect(formatNumber(2.72425948022576e23)).not.toMatch(/e[+-]/i);
    expect(formatNumber(2.72425948022576e23)).toMatch(/^\d+$/);
    expect(formatNumber(1e-9)).toBe('0.000000001');
  });
  it('renders invalid values as an em dash', () => {
    expect(formatNumber(Number.NaN)).toBe('—');
    expect(formatNumber(null)).toBe('—');
    expect(formatNumber(Number.POSITIVE_INFINITY)).toBe('—');
  });
});

describe('isPlausibleDistance', () => {
  it('accepts distances bounded by the mesh reality', () => {
    expect(isPlausibleDistance(0)).toBe(true);
    expect(isPlausibleDistance(2.724)).toBe(true);
    expect(isPlausibleDistance(null)).toBe(true);
  });
  it('rejects the 2.7e23 defect and non-finite values', () => {
    expect(isPlausibleDistance(2.72425948022576e23)).toBe(false);
    expect(isPlausibleDistance(Number.NaN)).toBe(false);
    expect(isPlausibleDistance(Number.NEGATIVE_INFINITY)).toBe(false);
  });
});
