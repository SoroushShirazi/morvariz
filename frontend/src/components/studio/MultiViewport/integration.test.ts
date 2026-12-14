// ITEM 10 — integration tests (02–09): shared references, per-pane
// projection, active-pane ownership, apply-once discipline.
import { describe, expect, it } from 'vitest';
import {
  applyTransformOnce,
  clipAppliesToPane,
  creationPaneId,
  explodePositionsAllPanes,
  fdiStable,
  gizmoPaneId,
  measurementsForPane,
  overlayLegendForPane,
  renderModeForPane,
  selectionForPane,
  visibilityForPane,
} from './integration';

describe('02 selection (FDI stable, per-pane raycast ownership)', () => {
  it('FDI passes through verbatim on every pane (never remapped)', () => {
    expect(fdiStable('11')).toBe('11');
    expect(fdiStable(' 46 ')).toBe('46');
    expect(fdiStable('')).toBeNull();
    expect(fdiStable(null)).toBeNull();
  });
  it('selection shows only where the model is visible', () => {
    expect(selectionForPane('m1', null)).toBe('m1');
    expect(selectionForPane('m1', ['m1', 'm2'])).toBe('m1');
    expect(selectionForPane('m1', ['m2'])).toBeNull();
    expect(selectionForPane(null, null)).toBeNull();
  });
});

describe('03 exploded (same offsets, all panes)', () => {
  it('one offsets object lands identically in every pane, no accumulation', () => {
    const models = [
      { id: 'a', position: { x: 0, y: 0, z: 0 } },
      { id: 'b', position: { x: 5, y: 5, z: 5 } },
    ];
    const offsets = { a: { x: 1, y: 0, z: 0 } };
    const paneA = explodePositionsAllPanes(models, offsets);
    const paneB = explodePositionsAllPanes(models, offsets);
    expect(paneA).toEqual(paneB);
    expect(paneA[0].position).toEqual({ x: 1, y: 0, z: 0 });
    expect(paneA[1]).toBe(models[1]);
    // Re-applying from the base never stacks.
    expect(explodePositionsAllPanes(models, offsets)).toEqual(paneA);
    // Empty offsets keep identity (compare panes stay in sync).
    expect(explodePositionsAllPanes(models, {})).toBe(models);
  });
});

describe('04 clip (existing engine, explicit scope)', () => {
  it('all-panes applies everywhere; pane scope applies to one pane', () => {
    expect(clipAppliesToPane('all-panes', 'vp-1')).toBe(true);
    expect(clipAppliesToPane('all-panes', 'vp-4')).toBe(true);
    expect(clipAppliesToPane('vp-2', 'vp-2')).toBe(true);
    expect(clipAppliesToPane('vp-2', 'vp-1')).toBe(false);
  });
});

describe('05 modes (consistent, no duplicate materials)', () => {
  it('known modes pass through; unknown falls back to solid', () => {
    expect(renderModeForPane('wireframe')).toBe('wireframe');
    expect(renderModeForPane('density')).toBe('density');
    expect(renderModeForPane('hologram')).toBe('solid');
    expect(renderModeForPane(null)).toBe('solid');
  });
});

describe('06 layers (visibility policy per pane)', () => {
  it('workspace flag AND pane filter gate visibility', () => {
    expect(visibilityForPane(true, true, null, 'm1')).toBe(true);
    expect(visibilityForPane(false, true, null, 'm1')).toBe(false);
    expect(visibilityForPane(true, false, null, 'm1')).toBe(false);
    expect(visibilityForPane(true, true, ['m1'], 'm1')).toBe(true);
    expect(visibilityForPane(true, true, ['m2'], 'm1')).toBe(false);
  });
});

describe('07 measurements (same objects per pane, active-camera creation)', () => {
  const segments = [{ id: 's1' }, { id: 's2' }];
  it('values unchanged: same references, filtered per pane', () => {
    const out = measurementsForPane(segments, null, true, 'm1');
    expect(out[0]).toBe(segments[0]);
    expect(measurementsForPane(segments, ['m1'], true, 'm1')).toHaveLength(2);
    expect(measurementsForPane(segments, ['m2'], true, 'm1')).toHaveLength(0);
  });
  it('hidden annotations render nothing', () => {
    expect(measurementsForPane(segments, null, false, 'm1')).toHaveLength(0);
  });
  it('creation routes through the active viewport camera', () => {
    expect(creationPaneId('vp-3')).toBe('vp-3');
  });
});

describe('08 overlays (per-pane legends, never cross-pane)', () => {
  it('each pane sees only its own legend', () => {
    const legends = { 'vp-1': ['a', 'b'], 'vp-2': ['c'] };
    expect(overlayLegendForPane(legends, 'vp-1')).toEqual(['a', 'b']);
    expect(overlayLegendForPane(legends, 'vp-2')).toEqual(['c']);
    expect(overlayLegendForPane(legends, 'vp-3')).toEqual([]);
  });
});

describe('09 transforms (apply once, gizmo in the active pane)', () => {
  it('first commit wins; replays are no-ops', () => {
    const applied = new Set<string>();
    const first = applyTransformOnce(applied, 'm1', 'n1');
    expect(first.fresh).toBe(true);
    applied.add(first.key);
    expect(applyTransformOnce(applied, 'm1', 'n1').fresh).toBe(false);
    // A new nonce is a new intent (applies), a new model is independent.
    expect(applyTransformOnce(applied, 'm1', 'n2').fresh).toBe(true);
    expect(applyTransformOnce(applied, 'm2', 'n1').fresh).toBe(true);
  });
  it('gizmo lives in the active pane only', () => {
    expect(gizmoPaneId('vp-2', 'm1')).toBe('vp-2');
    expect(gizmoPaneId('vp-2', null)).toBeNull();
  });
});
