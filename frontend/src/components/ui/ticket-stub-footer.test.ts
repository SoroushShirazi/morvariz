// Ticket-stub-footer math tests: the pure helpers the component lifts out.
import { describe, expect, it } from 'vitest';
import {
  chamfer,
  clamp01,
  coverage,
  dotRadius,
  fitWord,
  formatCount,
  hash,
  MAX_CAP,
  meridianPath,
  nextTick,
  project,
  scramble,
  smoothstep,
  typeFrame,
  TYPE,
} from './ticket-stub-footer';

const TONE = {
  fade: 0.44,
  depth: 0.84,
  lensX: 0,
  lensY: 0,
  lensR: 10,
  lens: 0,
  reveal: 1,
  wave: 0,
  time: 0,
  rings: [],
  ringW: 2,
};

describe('clamp01/smoothstep', () => {
  it('clamps outside [0,1]', () => {
    expect(clamp01(-2)).toBe(0);
    expect(clamp01(0.4)).toBeCloseTo(0.4);
    expect(clamp01(9)).toBe(1);
  });
  it('smoothstep is 0/1 at the edges and monotone', () => {
    expect(smoothstep(0, 1, 0)).toBe(0);
    expect(smoothstep(0, 1, 1)).toBe(1);
    expect(smoothstep(2, 2, 1)).toBe(0);
    const mid = smoothstep(0, 1, 0.5);
    expect(mid).toBeGreaterThan(0.4);
    expect(mid).toBeLessThan(0.6);
  });
});

describe('formatCount', () => {
  it('groups thousands and never prints garbage', () => {
    expect(formatCount(12745012)).toBe('12,745,012');
    expect(formatCount(0)).toBe('0');
    expect(formatCount(-5)).toBe('0');
    expect(formatCount(NaN)).toBe('0');
    expect(formatCount(12.9)).toBe('12');
  });
});

describe('chamfer', () => {
  it('cuts four corners in document order', () => {
    expect(chamfer(9, 9, 9, 9)).toContain('polygon(');
    expect(chamfer(9, 9, 9, 9).split(',')).toHaveLength(8);
  });
});

describe('typeFrame', () => {
  it('types, holds, erases and gaps in a loop', () => {
    const k = { ...TYPE };
    const first = typeFrame(['AB'], 0, k);
    expect(first.phase).toBe('type');
    expect(first.text).toBe('A');
    const holdAt = 2 * k.type + 1;
    expect(typeFrame(['AB'], holdAt, k).phase).toBe('hold');
    const eraseAt = 2 * k.type + k.hold + 1;
    expect(typeFrame(['AB'], eraseAt, k).phase).toBe('erase');
    const total = 2 * k.type + k.hold + 2 * k.erase + k.gap;
    expect(typeFrame(['AB'], total, k)).toEqual(typeFrame(['AB'], 0, k));
  });
  it('ignores truly empty phrases', () => {
    expect(typeFrame(['', ''], 999)).toEqual({ index: 0, text: '', phase: 'gap' });
    expect(typeFrame([], 999)).toEqual({ index: 0, text: '', phase: 'gap' });
  });
});

describe('hash/scramble', () => {
  it('hash is deterministic in [0,1)', () => {
    expect(hash(7)).toBe(hash(7));
    expect(hash(7)).toBeGreaterThanOrEqual(0);
    expect(hash(7)).toBeLessThan(1);
  });
  it('scramble settles left to right and preserves shape', () => {
    const text = 'ab cd';
    const early = scramble(text, 0.05, 3);
    expect(early).toHaveLength(text.length);
    expect(early[2]).toBe(' ');
    expect(scramble(text, 1, 9)).toBe(text);
    expect(scramble(text, 2, 9)).toBe(text);
  });
});

describe('coverage/dotRadius', () => {
  it('fades with depth and restores with reveal', () => {
    expect(coverage(5, 95, 100, 100, { ...TONE, reveal: 0 })).toBe(0);
    expect(coverage(5, 5, 100, 100, TONE)).toBe(1);
  });
  it('dot radius grows with coverage', () => {
    expect(dotRadius(0, 8)).toBe(0);
    expect(dotRadius(1, 8)).toBeCloseTo(8 * 0.66);
  });
});

describe('project/meridianPath', () => {
  it('projects unit-sphere points with |z|<=1', () => {
    const [x, y, z] = project(0.7, 0.4, 0.34, -1.36);
    expect(Math.hypot(x, y, z)).toBeCloseTo(1, 5);
    expect(Math.abs(z)).toBeLessThanOrEqual(1);
  });
  it('draws only the visible front of a meridian', () => {
    const d = meridianPath(0, 0.34, -1.36, 50, 50, 40, 24);
    expect(d.length).toBeGreaterThan(0);
    expect(d).toMatch(/^[ML]/);
  });
});

describe('fitWord/nextTick/MAX_CAP', () => {
  it('fits a word to the width or caps its height', () => {
    expect(fitWord(0, 10, 100, 20, 5)).toEqual({ size: 0, extra: 0 });
    expect(fitWord(500, 72, 1000, 0, 1).size).toBe(200);
    const capped = fitWord(500, 72, 1000, 100, 4);
    expect(capped.size).toBeLessThan(200);
    expect(capped.extra).toBeGreaterThan(0);
    expect(MAX_CAP).toBe(0.2);
  });
  it('nextTick respects a zero rate', () => {
    expect(nextTick(0).add).toBe(0);
    const t = nextTick(2, () => 0.5);
    expect(t.delay).toBeGreaterThanOrEqual(450);
    expect(t.add).toBeGreaterThanOrEqual(1);
  });
});
