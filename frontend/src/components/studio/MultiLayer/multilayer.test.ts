// ITEM 06 — MultiLayer unit tests (pure logic: no DOM, no three.js).
// Covers STEP B/C+D: stable ephemeral ids, closed 13-role taxonomy,
// layer store transitions, manual alignment workflow (Kabsch never scales,
// degenerate → invalid, reference never moves), comparison gating, and the
// viewport adapter (visibility/isolate/appearance, no scene ownership).
import { describe, expect, it } from 'vitest';
import {
  importedAtOf,
  isSupportedScanRole,
  layerScopeKey,
  normalizeScanRole,
  toScanLayer,
} from './layerIds';
import { SCAN_ROLES, type LayerSourceModel, type ScanLayer } from './types';
import { initialMultiLayerState, multiLayerReducer } from './store';
import {
  applyPreviewToPoint,
  beginAlignmentSession,
  clearAlignmentPairs,
  ICP_STATUS,
  previewToTransform,
  solveAlignment,
  stageAlignmentPoint,
  translatePoint,
  type AlignmentSession,
} from './alignmentWorkflow';
import {
  availableCompareModes,
  formatDeviationLabel,
  pickOverlayPair,
  resolveBeforeAfter,
  resolveSideBySide,
} from './comparison';
import {
  attachMoveGizmo,
  effectiveVisible,
  LAYER_VISIBLE_VS_SOURCE_NOTE,
  overlayMemberIds,
  toViewportVisuals,
} from './integration';

function model(over: Partial<LayerSourceModel> & { id: string }): LayerSourceModel {
  return {
    name: `${over.id}.stl`,
    kind: 'case',
    sizeBytes: 1024,
    importedAtUtc: '2026-01-02T10:00:00.000Z',
    visible: true,
    color: 0xd8dee6,
    opacity: 1,
    renderMode: 'solid',
    position: { x: 0, y: 0, z: 0 },
    rotationY: 0,
    rotationX: 0,
    ...over,
  };
}

function layer(over: Partial<ScanLayer> & { id: string }): ScanLayer {
  return {
    provenance: {
      kind: 'case',
      caseId: 'c1',
      assetId: over.id.replace(/^case:/, ''),
      orgId: 'o1',
      branchId: null,
      fileName: `${over.id}.stl`,
      sizeBytes: 512,
      sha256: 'abc',
      assetVersion: 1,
      importedAtUtc: '2026-01-02T10:00:00.000Z',
    },
    scanRole: null,
    display: { visible: true, color: 0xd8dee6, opacity: 1, renderMode: 'solid', label: null },
    transform: { position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0 },
    locked: false,
    collectionId: null,
    ...over,
  };
}

describe('closed scan-role taxonomy (13 + null)', () => {
  it('mirrors the server allowlist exactly', () => {
    expect(SCAN_ROLES).toHaveLength(13);
    expect(SCAN_ROLES).toContain('upper-arch');
    expect(SCAN_ROLES).toContain('reference');
  });
  it('accepts supported roles, rejects everything else to null', () => {
    expect(isSupportedScanRole('upper-arch')).toBe(true);
    expect(isSupportedScanRole('Other 1')).toBe(false);
    expect(isSupportedScanRole(null)).toBe(false);
    expect(normalizeScanRole('die')).toBe('die');
    expect(normalizeScanRole('Other 1')).toBeNull();
    expect(normalizeScanRole(409)).toBeNull();
    expect(normalizeScanRole(undefined)).toBeNull();
  });
  it('local/sample layers never carry a role', () => {
    const local = toScanLayer(model({ id: 'local:abc', kind: 'local', role: 'upper-arch' }));
    expect(local.scanRole).toBeNull();
    expect(local.id).toBe('local:abc');
    const cased = toScanLayer(model({ id: 'case:a1', role: 'upper-arch' }));
    expect(cased.scanRole).toBe('upper-arch');
    const bad = toScanLayer(model({ id: 'case:a2', role: 'free-text' }));
    expect(bad.scanRole).toBeNull();
  });
  it('scope key is order-independent but case/model sensitive', () => {
    expect(layerScopeKey('c1', ['a', 'b'])).toBe(layerScopeKey('c1', ['b', 'a']));
    expect(layerScopeKey('c1', ['a'])).not.toBe(layerScopeKey('c1', ['a', 'b']));
    expect(layerScopeKey('c1', ['a'])).not.toBe(layerScopeKey('c2', ['a']));
  });
  it('import ordering uses metadata dates only', () => {
    const l = layer({ id: 'case:a' });
    expect(importedAtOf(l)).toBe(Date.parse('2026-01-02T10:00:00.000Z'));
    const missing = layer({ id: 'case:b' });
    missing.provenance.importedAtUtc = 'not-a-date';
    expect(importedAtOf(missing)).toBe(0);
  });
});

describe('layer store transitions', () => {
  function synced() {
    return multiLayerReducer(initialMultiLayerState, {
      type: 'SYNC_MODELS',
      models: [model({ id: 'case:a' }), model({ id: 'case:b', visible: false, opacity: 0.5 })],
    });
  }
  it('SYNC_MODELS builds views and preserves prefs across re-syncs', () => {
    const s = synced();
    expect(s.layers).toHaveLength(2);
    const renamed = multiLayerReducer(s, { type: 'RENAME', id: 'case:a', label: 'Crown' });
    const hidden = multiLayerReducer(renamed, { type: 'SET_VISIBLE', id: 'case:a', visible: false });
    const again = multiLayerReducer(hidden, {
      type: 'SYNC_MODELS',
      models: [model({ id: 'case:a' }), model({ id: 'case:b', visible: false })],
    });
    expect(again.layers.find((l) => l.id === 'case:a')?.display.label).toBe('Crown');
    expect(again.layers.find((l) => l.id === 'case:a')?.display.visible).toBe(false);
  });
  it('opacity clamps, rename trims, selection validates ids', () => {
    const s = synced();
    const op = multiLayerReducer(s, { type: 'SET_OPACITY', id: 'case:a', opacity: 99 });
    expect(op.layers[0].display.opacity).toBe(1);
    expect(multiLayerReducer(s, { type: 'SET_OPACITY', id: 'case:a', opacity: NaN }).layers[0].display.opacity).toBe(1);
    expect(multiLayerReducer(s, { type: 'SET_SELECTED', id: 'nope' }).selectedId).toBeNull();
  });
  it('isolate gates to one layer; SHOW_ALL restores', () => {
    const s = synced();
    const iso = multiLayerReducer(s, { type: 'ISOLATE', id: 'case:a' });
    const visuals = toViewportVisuals(iso);
    expect(visuals.find((v) => v.id === 'case:a')?.visible).toBe(true);
    expect(visuals.find((v) => v.id === 'case:b')?.visible).toBe(false);
    const all = multiLayerReducer(iso, { type: 'SHOW_ALL' });
    expect(all.isolatedId).toBeNull();
    expect(all.layers.every((l) => l.display.visible)).toBe(true);
  });
  it('reference and moving stay distinct; reference transform refused', () => {
    let s = synced();
    s = multiLayerReducer(s, { type: 'SET_REFERENCE', id: 'case:a' });
    s = multiLayerReducer(s, { type: 'SET_MOVING', id: 'case:a' });
    // Setting moving to the reference clears the reference instead of mixing.
    expect(s.movingId).toBe('case:a');
    expect(s.referenceId).toBeNull();
    s = multiLayerReducer(s, { type: 'SET_REFERENCE', id: 'case:a' });
    s = multiLayerReducer(s, { type: 'SET_MOVING', id: 'case:b' });
    const refused = multiLayerReducer(s, {
      type: 'APPLY_TRANSFORM',
      id: 'case:a',
      transform: { position: { x: 9, y: 0, z: 0 }, rotationY: 0, rotationX: 0 },
    });
    expect(refused.layers.find((l) => l.id === 'case:a')?.transform.position.x).toBe(0);
    const ok = multiLayerReducer(s, {
      type: 'APPLY_TRANSFORM',
      id: 'case:b',
      transform: { position: { x: 9, y: 0, z: 0 }, rotationY: 0, rotationX: 0 },
    });
    expect(ok.layers.find((l) => l.id === 'case:b')?.transform.position.x).toBe(9);
  });
  it('RESET_TRANSFORM restores identity (never touches the file)', () => {
    let s = synced();
    s = multiLayerReducer(s, {
      type: 'APPLY_TRANSFORM',
      id: 'case:a',
      transform: { position: { x: 1, y: 2, z: 3 }, rotationY: 0.5, rotationX: 0.2 },
    });
    s = multiLayerReducer(s, { type: 'RESET_TRANSFORM', id: 'case:a' });
    expect(s.layers[0].transform.position).toEqual({ x: 0, y: 0, z: 0 });
    expect(s.layers[0].transform.rotationY).toBe(0);
  });
  it('WIPE clears everything (no cross-case leaks)', () => {
    const s = multiLayerReducer(synced(), { type: 'WIPE' });
    expect(s.layers).toEqual([]);
    expect(s).toEqual({ ...initialMultiLayerState, layers: [] });
  });
});

describe('manual alignment workflow', () => {
  const src = [
    { x: 0, y: 0, z: 0 },
    { x: 1, y: 0, z: 0 },
    { x: 0, y: 1, z: 0 },
  ];
  const ref = [
    { x: 5, y: 0, z: 0 },
    { x: 6, y: 0, z: 0 },
    { x: 5, y: 1, z: 0 },
  ];
  function solvedSession(): AlignmentSession {
    let s = beginAlignmentSession('case:ref', 'case:src', {
      position: { x: 0, y: 0, z: 0 },
      rotationY: 0,
      rotationX: 0,
    })!;
    for (let i = 0; i < 3; i++) {
      s = stageAlignmentPoint(s, src[i]);
      s = stageAlignmentPoint(s, ref[i]);
    }
    return solveAlignment(s);
  }
  it('refuses same-layer sessions', () => {
    expect(beginAlignmentSession('case:a', 'case:a', null)).toBeNull();
    expect(beginAlignmentSession('', 'case:a', null)).toBeNull();
  });
  it('stages points into ordered pairs', () => {
    let s = beginAlignmentSession('case:ref', 'case:src', null)!;
    s = stageAlignmentPoint(s, src[0]);
    expect(s.staged).not.toBeNull();
    s = stageAlignmentPoint(s, ref[0]);
    expect(s.pairs).toHaveLength(1);
    expect(s.staged).toBeNull();
    expect(clearAlignmentPairs(s).pairs).toHaveLength(0);
  });
  it('< 3 pairs → invalid, never a transform', () => {
    let s = beginAlignmentSession('case:ref', 'case:src', null)!;
    s = stageAlignmentPoint(stageAlignmentPoint(s, src[0]), ref[0]);
    const out = solveAlignment(s);
    expect(out.status).toBe('invalid');
    expect(out.result).toBeNull();
  });
  it('degenerate (collinear) sets → invalid, never misleading', () => {
    let s = beginAlignmentSession('case:ref', 'case:src', null)!;
    const line = [
      { x: 0, y: 0, z: 0 },
      { x: 1, y: 0, z: 0 },
      { x: 2, y: 0, z: 0 },
    ];
    for (const p of line) {
      s = stageAlignmentPoint(s, p);
      s = stageAlignmentPoint(s, { x: p.x + 5, y: 0, z: 0 });
    }
    const out = solveAlignment(s);
    expect(out.status).toBe('invalid');
    expect(out.result).toBeNull();
  });
  it('solves pure translation and never scales', () => {
    const s = solvedSession();
    expect(s.status).toBe('preview');
    expect(s.result).not.toBeNull();
    expect(s.result!.translation.x).toBeCloseTo(5, 6);
    expect(s.result!.rms).toBeCloseTo(0, 6);
    // Rotation is identity for a pure translation: unit determinant, trace 3.
    const r = s.result!.rotation;
    expect(r[0] + r[4] + r[8]).toBeCloseTo(3, 6);
    const moved = applyPreviewToPoint(s.result!, src[1]);
    expect(moved.x).toBeCloseTo(6, 6);
  });
  it('preview refuses reference motion; translate ignores NaN', () => {
    const s = solvedSession();
    const bad: AlignmentSession = { ...s, movingId: s.referenceId };
    expect(previewToTransform(bad, { x: 0, y: 0, z: 0 })).toBeNull();
    const good = previewToTransform(s, { x: 0, y: 0, z: 0 });
    expect(good?.position.x).toBeCloseTo(5, 6);
    expect(translatePoint({ x: 1, y: 1, z: 1 }, NaN, 2, Infinity)).toEqual({ x: 1, y: 3, z: 1 });
  });
  it('ICP is absent with documented requirements', () => {
    expect(ICP_STATUS.available).toBe(false);
    expect(ICP_STATUS.requirements.length).toBeGreaterThan(0);
  });
});

describe('comparison gating', () => {
  const a = layer({ id: 'case:a' });
  const b = layer({ id: 'case:b' });
  it('overlay needs two distinct known layers', () => {
    expect(pickOverlayPair([a, b], 'case:a', 'case:b')).toEqual({ baseId: 'case:a', overlayId: 'case:b' });
    expect(pickOverlayPair([a, b], 'case:a', 'case:a')).toBeNull();
    expect(pickOverlayPair([a], 'case:a', 'case:missing')).toBeNull();
    expect(overlayMemberIds('case:a', 'case:b')).toEqual(['case:a', 'case:b']);
  });
  it('before/after orders by metadata dates, never filenames', () => {
    const later = layer({ id: 'case:z-first-alphabetically' });
    later.provenance.importedAtUtc = '2026-06-01T10:00:00.000Z';
    const ba = resolveBeforeAfter(later, a);
    expect(ba.order).toBe('b-before-a');
    expect(ba.earlierId).toBe('case:a');
    expect(ba.dated).toBe(true);
    const undated = resolveBeforeAfter(a, { ...b, provenance: { ...b.provenance, importedAtUtc: '' } });
    expect(undated.order).toBe('undetermined');
    expect(undated.dated).toBe(false);
  });
  it('side-by-side needs host slots; modes gate on count', () => {
    expect(resolveSideBySide(a, a, true)).toBeNull();
    expect(resolveSideBySide(a, b, false)?.supported).toBe(false);
    expect(resolveSideBySide(a, b, true)?.supported).toBe(true);
    expect(availableCompareModes(1, true)).toEqual([]);
    expect(availableCompareModes(2, false)).toEqual(['overlay', 'before-after']);
    expect(availableCompareModes(2, true)).toEqual(['overlay', 'before-after', 'side-by-side']);
  });
  it('deviation labels stay sampled-unsigned and honest', () => {
    expect(formatDeviationLabel({ mean: 0.12345, max: 1.5, sampled: 1200, capped: true }, 'sampled'))
      .toBe('μ 0.123 · max 1.500 · n 1200 · sampled');
    expect(formatDeviationLabel({ mean: 0.1, max: 0.2, sampled: 50, capped: false }, 'sampled'))
      .toBe('μ 0.100 · max 0.200 · n 50');
  });
});

describe('viewport adapter', () => {
  it('forwards per-layer visuals; isolate gates the scene', () => {
    const s = multiLayerReducer(initialMultiLayerState, {
      type: 'SYNC_MODELS',
      models: [model({ id: 'case:a', opacity: 0.5 }), model({ id: 'case:b' })],
    });
    const visuals = toViewportVisuals(s);
    expect(visuals.find((v) => v.id === 'case:a')).toMatchObject({ visible: true, opacity: 0.5 });
    expect(effectiveVisible(s, 'case:b', true)).toBe(true);
    const iso = multiLayerReducer(s, { type: 'ISOLATE', id: 'case:a' });
    expect(effectiveVisible(iso, 'case:b', true)).toBe(false);
    expect(effectiveVisible(iso, 'case:a', true)).toBe(true);
  });
  it('gizmo attaches to moving only; reference refused', () => {
    let s = multiLayerReducer(initialMultiLayerState, {
      type: 'SYNC_MODELS',
      models: [model({ id: 'case:a' }), model({ id: 'case:b' })],
    });
    s = multiLayerReducer(s, { type: 'SET_REFERENCE', id: 'case:a' });
    s = multiLayerReducer(s, { type: 'SET_MOVING', id: 'case:b' });
    const calls: unknown[] = [];
    const viewport = { setGizmo: (g: unknown) => { calls.push(g); } };
    expect(attachMoveGizmo(viewport, s, 'translate')).toBe(true);
    expect(calls).toEqual([{ modelId: 'case:b', mode: 'translate' }]);
    const bad = { ...s, movingId: s.referenceId };
    expect(attachMoveGizmo(viewport, bad, 'rotate')).toBe(false);
    expect(calls).toHaveLength(1);
    expect(LAYER_VISIBLE_VS_SOURCE_NOTE.length).toBeGreaterThan(0);
  });
});
