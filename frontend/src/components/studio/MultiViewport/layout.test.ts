// ITEM 10 — layout tests: stable ids, determinism, serializability, responsive.
import { describe, expect, it } from 'vitest';
import {
  assignRegions,
  bandForWidth,
  buildSlots,
  parseLayoutKey,
  resolveResponsiveLayout,
  resolveVisibleIds,
  seedCameraForVisible,
  visibleCount,
} from './layout';

describe('stable viewport identity (no positional slots)', () => {
  it('builds four stable ids in ordering order', () => {
    const slots = buildSlots();
    expect(slots.map((s) => s.viewportId)).toEqual(['vp-1', 'vp-2', 'vp-3', 'vp-4']);
    expect(slots[0].role).toBe('primary');
    expect(slots[0].isActive).toBe(true);
  });
  it('layout switches keep every viewportId (quad -> single -> dual)', () => {
    const base = buildSlots();
    const quad = assignRegions(base, 'quad');
    const single = assignRegions(quad, 'single');
    const dual = assignRegions(single, 'dual-h');
    expect(dual.map((s) => s.viewportId)).toEqual(['vp-1', 'vp-2', 'vp-3', 'vp-4']);
    expect(dual.map((s) => s.ordering)).toEqual([0, 1, 2, 3]);
  });
  it('assignRegions never touches camera state (independence survives switches)', () => {
    const base = buildSlots().map((s, i) =>
      i === 0 ? { ...s, cameraState: { position: { x: 9, y: 9, z: 9 }, target: { x: 0, y: 0, z: 0 } } } : s,
    );
    const next = assignRegions(base, 'dual-v');
    expect(next[0].cameraState?.position).toEqual({ x: 9, y: 9, z: 9 });
  });
});

describe('visible sets', () => {
  it('single shows exactly the active viewport', () => {
    const slots = buildSlots();
    expect(resolveVisibleIds(slots, 'single', 'vp-3')).toEqual(['vp-3']);
    expect(resolveVisibleIds(slots, 'single', 'unknown')).toEqual(['vp-1']);
  });
  it('dual pins the active viewport in and stays deterministic', () => {
    const slots = buildSlots();
    expect(resolveVisibleIds(slots, 'dual-h', 'vp-4')).toEqual(['vp-1', 'vp-4']);
    expect(resolveVisibleIds(slots, 'dual-v', 'vp-2')).toEqual(['vp-1', 'vp-2']);
    expect(resolveVisibleIds(slots, 'dual-h', 'vp-4')).toEqual(resolveVisibleIds(slots, 'dual-h', 'vp-4'));
  });
  it('quad shows all four', () => {
    expect(resolveVisibleIds(buildSlots(), 'quad', 'vp-2')).toEqual(['vp-1', 'vp-2', 'vp-3', 'vp-4']);
  });
  it('visibleCount matches regions (1/2/4)', () => {
    expect(visibleCount('single')).toBe(1);
    expect(visibleCount('dual-h')).toBe(2);
    expect(visibleCount('dual-v')).toBe(2);
    expect(visibleCount('quad')).toBe(4);
  });
});

describe('responsive contract', () => {
  it('bands split at 768/1024', () => {
    expect(bandForWidth(767)).toBe('narrow');
    expect(bandForWidth(768)).toBe('tablet');
    expect(bandForWidth(1023)).toBe('tablet');
    expect(bandForWidth(1024)).toBe('desktop');
    expect(bandForWidth(Number.NaN)).toBe('desktop');
  });
  it('narrow collapses everything to single + fast-switch', () => {
    for (const kind of ['single', 'dual-h', 'dual-v', 'quad'] as const) {
      expect(resolveResponsiveLayout(kind, 'narrow')).toEqual({ layout: 'single', fastSwitch: true });
    }
  });
  it('tablet caps quad to stacked dual, keeps the rest', () => {
    expect(resolveResponsiveLayout('quad', 'tablet')).toEqual({ layout: 'dual-v', fastSwitch: false });
    expect(resolveResponsiveLayout('dual-h', 'tablet')).toEqual({ layout: 'dual-h', fastSwitch: false });
    expect(resolveResponsiveLayout('quad', 'desktop')).toEqual({ layout: 'quad', fastSwitch: false });
  });
});

describe('serialization guards', () => {
  it('parseLayoutKey falls back to single for unknown input', () => {
    expect(parseLayoutKey('quad')).toBe('quad');
    expect(parseLayoutKey('sideways')).toBe('single');
    expect(parseLayoutKey(null)).toBe('single');
  });
  it('seedCameraForVisible only seeds visible panes without a pose', () => {
    const slots = buildSlots();
    const seeded = seedCameraForVisible(slots, ['vp-2']);
    expect(seeded[0].cameraState).toBeNull();
    expect(seeded[1].cameraState).not.toBeNull();
    expect(seeded[2].cameraState).toBeNull();
  });
});
