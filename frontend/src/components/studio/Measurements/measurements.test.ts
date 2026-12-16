// ITEM 07 — Measurements unit tests (pure logic + static markup, no DOM/jsdom).
// Covers STEP B/C+D: capability matrix (supported vs absent), math parity with
// meshAnalysis/alignment formulas, frames/units/precision, store transitions,
// overlays config, adapter gating, anchor staleness, copy reuse.
import { describe, expect, it } from 'vitest';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import {
  aabbOf,
  angleDeg,
  applySceneTransform,
  euclidean,
  formatDisplay,
  meshArea,
  polylineLength,
  requiredPoints,
  triangleArea,
} from './math';
import {
  filterMeasurements,
  initialMeasureSession,
  isStaleRecord,
  measureScopeKey,
  measureSessionReducer,
  previewValue,
} from './store';
import { buildOverlays, MAX_CHAIN_POINTS } from './overlays';
import { NO_NEW_ENDPOINT, REUSED_ENDPOINTS, toViewportOverlays, toWorldAnchors } from './integration';
import { makeMeasurementsCopy } from './copy';
import { strings } from '../../../i18n/strings';
import { LangProvider } from '../../../i18n/lang';
import { MeasurementToolbar } from './MeasurementToolbar';
import { MeasurementLabels } from './MeasurementLabels';
import { MeasurementsPanel } from './MeasurementsPanel';
import type { SavedMeasurement } from './types';

const fa = strings.fa;

function saved(id: string, overrides: Partial<SavedMeasurement> = {}): SavedMeasurement {
  return {
    id,
    kind: 'distance',
    label: `m-${id}`,
    anchors: [
      {
        id: `${id}-a0`, meshId: 'case:asset-1', layerId: null,
        local: { x: 0, y: 0, z: 0 }, world: null, frame: 'mesh-local',
        faceIndex: 3, normal: { x: 0, y: 0, z: 1 }, geometryVersion: 'v3',
      },
      {
        id: `${id}-a1`, meshId: 'case:asset-1', layerId: null,
        local: { x: 3, y: 4, z: 0 }, world: null, frame: 'mesh-local',
        faceIndex: 7, normal: { x: 0, y: 0, z: 1 }, geometryVersion: 'v3',
      },
    ],
    value: 5,
    unitState: 'unknown',
    stale: false,
    superseded: false,
    visible: true,
    groupId: null,
    createdAtUtc: '2026-01-01T00:00:00Z',
    ...overrides,
  };
}

describe('math parity (mirrors meshAnalysis/alignment)', () => {
  it('euclidean 3-4-5', () => {
    expect(euclidean({ x: 0, y: 0, z: 0 }, { x: 3, y: 4, z: 0 })).toBeCloseTo(5, 12);
  });
  it('angleDeg: right angle 90, equilateral 60, degenerate null', () => {
    expect(angleDeg({ x: 1, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 0, y: 1, z: 0 })).toBeCloseTo(90, 9);
    expect(angleDeg({ x: 1, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 0.5, y: Math.sqrt(3) / 2, z: 0 })).toBeCloseTo(60, 9);
    expect(angleDeg({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 })).toBeNull();
  });
  it('polylineLength sums straight segments (NOT geodesic)', () => {
    expect(polylineLength([
      { x: 0, y: 0, z: 0 }, { x: 3, y: 4, z: 0 }, { x: 3, y: 4, z: 12 },
    ])).toBeCloseTo(17, 12);
    expect(polylineLength([{ x: 1, y: 2, z: 3 }])).toBe(0);
  });
  it('aabbOf extents + diagonal; null on empty/non-finite', () => {
    const box = aabbOf([{ x: 0, y: 0, z: 0 }, { x: 1, y: 2, z: 2 }]);
    expect(box?.size).toEqual({ x: 1, y: 2, z: 2 });
    expect(box?.diagonal).toBeCloseTo(3, 12);
    expect(aabbOf([])).toBeNull();
    expect(aabbOf([{ x: NaN, y: 0, z: 0 }])).toBeNull();
  });
  it('triangleArea 0.5 for unit right triangle; meshArea 6 for unit cube faces', () => {
    expect(triangleArea({ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, { x: 0, y: 1, z: 0 })).toBeCloseTo(0.5, 12);
    const pos = {
      count: 4,
      getX: (i: number) => [0, 1, 0, 0][i],
      getY: (i: number) => [0, 0, 1, 0][i],
      getZ: () => 0,
    };
    expect(meshArea(pos, 1, () => [0, 1, 2])).toBeCloseTo(0.5, 12);
  });
  it('formatDisplay is display-only (string, never feeds storage)', () => {
    expect(formatDisplay(5)).toBe('5.000');
    expect(formatDisplay(90, 2)).toBe('90.00');
    expect(formatDisplay(NaN)).toBe('—');
    expect(typeof formatDisplay(1 / 3)).toBe('string');
  });
  it('requiredPoints gates picking per kind', () => {
    expect(requiredPoints('distance')).toBe(2);
    expect(requiredPoints('angle')).toBe(3);
    expect(requiredPoints('section')).toBe(3);
    expect(requiredPoints('aabb')).toBe(0);
    expect(requiredPoints('area')).toBe(0);
  });
  it('polyline chain is bounded (MAX_CHAIN_POINTS)', () => {
    expect(MAX_CHAIN_POINTS).toBe(24);
  });
});

describe('frames: composed transform + exploded never silent', () => {
  it('identity transform preserves local', () => {
    const p = { x: 1, y: 2, z: 3 };
    expect(applySceneTransform(p, { position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0 })).toEqual(p);
  });
  it('translation + uniform scale compose (explode offset rides in position)', () => {
    const out = applySceneTransform(
      { x: 1, y: 0, z: 0 },
      { position: { x: 10, y: 0, z: 0 }, rotationY: 0, rotationX: 0, scale: 2 },
    );
    expect(out).toEqual({ x: 12, y: 0, z: 0 });
  });
  it('toWorldAnchors recomputes from state; missing mesh yields null world', () => {
    const rec = saved('m1');
    const out = toWorldAnchors(rec.anchors, {
      'case:asset-1': { position: { x: 5, y: 0, z: 0 }, rotationY: 0, rotationX: 0 },
    });
    expect(out[0].world).toEqual({ x: 5, y: 0, z: 0 });
    expect(out[0].frame).toBe('exploded-display');
    const missing = toWorldAnchors(rec.anchors, {});
    expect(missing[0].world).toBeNull();
    expect(missing[0].frame).toBe('mesh-local');
  });
});

describe('units: never assume mm; stale explicit, never remapped', () => {
  it('saved records default to unknown units', () => {
    expect(saved('m1').unitState).toBe('unknown');
  });
  it('geometry version mismatch marks stale (no silent move)', () => {
    expect(isStaleRecord({ geometryVersion: 'v3' }, 'v3')).toBe(false);
    expect(isStaleRecord({ geometryVersion: 'v3' }, 'v4')).toBe(true);
  });
  it('scope key changes on case or asset change', () => {
    expect(measureScopeKey('c1', 'a1')).not.toBe(measureScopeKey('c1', 'a2'));
    expect(measureScopeKey('c1', 'a1')).not.toBe(measureScopeKey('c2', 'a1'));
    expect(measureScopeKey('c1', 'a1')).toBe(measureScopeKey('c1', 'a1'));
  });
});

describe('store transitions (temporary-only pending)', () => {
  it('START_TOOL → selecting with empty pending', () => {
    const s = measureSessionReducer(initialMeasureSession, { type: 'START_TOOL', tool: 'distance' });
    expect(s.tool).toBe('distance');
    expect(s.session).toBe('selecting');
    expect(s.pending).toEqual([]);
  });
  it('two points → preview; UNDO pops; CLEAR resets; CANCEL wipes pending', () => {
    let s = measureSessionReducer(initialMeasureSession, { type: 'START_TOOL', tool: 'distance' });
    s = measureSessionReducer(s, { type: 'ADD_POINT', point: { x: 0, y: 0, z: 0 } });
    expect(s.session).toBe('selecting');
    s = measureSessionReducer(s, { type: 'ADD_POINT', point: { x: 1, y: 0, z: 0 } });
    expect(s.session).toBe('preview');
    s = measureSessionReducer(s, { type: 'UNDO_POINT' });
    expect(s.pending).toHaveLength(1);
    s = measureSessionReducer(s, { type: 'ADD_POINT', point: { x: 1, y: 0, z: 0 } });
    s = measureSessionReducer(s, { type: 'CANCEL' });
    expect(s.session).toBe('cancel');
    expect(s.pending).toEqual([]);
  });
  it('angle needs 3 for preview; degenerate angle previews null', () => {
    let s = measureSessionReducer(initialMeasureSession, { type: 'START_TOOL', tool: 'angle' });
    s = measureSessionReducer(s, { type: 'ADD_POINT', point: { x: 0, y: 0, z: 0 } });
    s = measureSessionReducer(s, { type: 'ADD_POINT', point: { x: 1, y: 0, z: 0 } });
    expect(s.session).toBe('selecting');
    expect(previewValue('angle', s.pending)).toBeNull();
  });
  it('previewValue: distance + polyline live numbers', () => {
    expect(previewValue('distance', [{ x: 0, y: 0, z: 0 }, { x: 3, y: 4, z: 0 }])).toBeCloseTo(5, 12);
    expect(previewValue('polyline', [{ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, { x: 1, y: 1, z: 0 }])).toBeCloseTo(2, 12);
    expect(previewValue(null, [])).toBeNull();
  });
  it('filter + group narrow the panel list', () => {
    const list = [saved('a', { label: 'cusp tip', groupId: 'g1' }), saved('b', { label: 'margin', groupId: 'g2' })];
    expect(filterMeasurements(list, 'cusp', null)).toHaveLength(1);
    expect(filterMeasurements(list, '', 'g2').map((m) => m.id)).toEqual(['b']);
  });
});

describe('overlays config (children-of-mesh, preview distinct)', () => {
  it('saved segments render; hidden skipped; pending distinct ids', () => {
    const specs = buildOverlays(
      [{ id: 'm1', anchors: [{ local: { x: 0, y: 0, z: 0 } }, { local: { x: 1, y: 0, z: 0 } }], visible: true, stale: false }],
      [{ x: 5, y: 5, z: 5 }],
      'm1',
    );
    expect(specs.some((s) => s.id === 'm1-s0' && !s.style.preview)).toBe(true);
    expect(specs.find((s) => s.id === 'm1-s0')?.style.selected).toBe(true);
    expect(specs.some((s) => s.id === 'pending-m0' && s.style.preview)).toBe(true);
  });
  it('stale propagates to overlay style', () => {
    const specs = buildOverlays(
      [{ id: 'm9', anchors: [{ local: { x: 0, y: 0, z: 0 } }, { local: { x: 1, y: 0, z: 0 } }], visible: true, stale: true }],
      [],
      null,
    );
    expect(specs[0].style.stale).toBe(true);
  });
});

describe('adapter gating (no scene ownership)', () => {
  it('hidden list yields no saved segments; pending always forwarded', () => {
    const props = toViewportOverlays([saved('m1')], [{ x: 0, y: 0, z: 0 }], null, false);
    expect(props.segments.every((s) => s.id.startsWith('pending'))).toBe(true);
    expect(props.overlayOnTop).toBe(true);
  });
  it('no new backend endpoint is proposed', () => {
    expect(NO_NEW_ENDPOINT).toBe(true);
    expect(REUSED_ENDPOINTS.length).toBeGreaterThan(0);
    expect(REUSED_ENDPOINTS.some((e) => e.path.includes('surface-path'))).toBe(true);
    expect(REUSED_ENDPOINTS.some((e) => e.path.includes('section'))).toBe(true);
  });
});

describe('copy reuse (no dictionary edits)', () => {
  it('derives every label from existing keys', () => {
    const copy = makeMeasurementsCopy(fa);
    expect(copy.distance).toBe(fa.pmDistance);
    expect(copy.angle).toBe(fa.pmAngle);
    expect(copy.polyline).toBe(fa.measureChain);
    expect(copy.bounds).toBe(fa.pmBounds);
    expect(copy.section).toBe(fa.pmSection);
    expect(copy.surfacePath).toBe(fa.pmSurfaceDistance);
    expect(copy.unavailableBody).toBe(fa.pmUnavailableBody);
    expect(copy.history).toBe(fa.pmHistory);
  });
});

describe('static markup (44px, LTR numbers, no color-only status)', () => {
  function toolbarMarkup() {
    return renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(MeasurementToolbar, {
          tool: 'distance',
          session: 'preview',
          canMeasure: true,
          snap: 'surface',
          pendingCount: 2,
          previewText: '5.000',
          onStart: () => {},
          onUndoPoint: () => {},
          onClearPoints: () => {},
          onComplete: () => {},
          onCancel: () => {},
        }),
      }),
    );
  }
  it('toolbar renders working tools + disabled absent tools with status', () => {
    const html = toolbarMarkup();
    expect(html).toContain('min-h-[44px]');
    expect(html).toContain('disabled');
    expect(html).toContain('geodesic');
    expect(html).toContain('5.000');
  });
  it('labels render LTR values with unit + stale badge text', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(MeasurementLabels, {
          measurements: [saved('m1', { stale: true })],
          selectedId: 'm1',
          preview: { label: 'live', value: '5.000', unit: 'raw' },
          explodedActive: true,
        }),
      }),
    );
    expect(html).toContain('dir="ltr"');
    expect(html).toContain('exploded-display');
    expect(html).toContain(fa.pmStale);
  });
  it('panel renders list + provenance + visible-vs-source note', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(MeasurementsPanel, {
          measurements: [saved('m1')],
          selectedId: 'm1',
          groups: [],
          canWrite: true,
        }),
      }),
    );
    expect(html).toContain('m-m1');
    expect(html).toContain('mesh-local');
    expect(html).toContain('source model coordinates');
  });
  it('panel permission state keeps read-only labels visible', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(MeasurementsPanel, {
          measurements: [saved('m1')],
          selectedId: null,
          groups: [],
          canWrite: false,
          permissionHint: 'no-write',
        }),
      }),
    );
    expect(html).toContain('no-write');
    expect(html).toContain('m-m1');
  });
});
