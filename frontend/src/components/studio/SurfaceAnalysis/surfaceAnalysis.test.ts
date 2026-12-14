// ITEM 08 — Surface Analysis unit tests (pure logic + static markup, no DOM/jsdom).
// Covers STEP B/C+D: integrity matrix (each code/severity/elements), normals
// algorithm (formula/neighbourhood/threshold), area parity with Item07,
// volume watertight gate, heatmap mapping (min/max/normalisation/invalid),
// region selection (ownership/boundary/invalidation), store run/cancel/
// progress, backend reuse (no new endpoint/persistence), copy reuse, and
// static markup (44px, LTR numbers, legend, unsupported, five states).
import { describe, expect, it } from 'vitest';
import { createElement } from 'react';
import { renderToStaticMarkup } from 'react-dom/server';
import { totalArea } from '../../../studio/meshAnalysis';
import {
  boundaryEdgeKeys,
  buildEdgeMap,
  findDegenerateFaces,
  findInvalidCoords,
  findIsolatedVertices,
  nonManifoldEdgeKeys,
  runArea,
  runEntireArea,
  runIntegrity,
  runNormals,
  runVolume,
  SURFACE_ANALYZER_VERSION,
  windingInconsistentEdgeKeys,
} from './surfaceAnalysis';
import { SUPPORTED_METRICS, UNSUPPORTED_METRICS, capabilityMatrix, REPORTED_KEYS } from './metricConfigs';
import {
  HEAT_INVALID_CSS,
  HEAT_NEUTRAL_T,
  buildHeatLegend,
  heatCss,
  heatRgb,
  normalizeHeat,
} from './heatmap';
import { createRegion, isRegionStale, markRegionStale, regionBoundaryEdges } from './regions';
import {
  NO_NEW_ENDPOINT,
  NO_NEW_PERSISTENCE,
  REUSED_ENDPOINTS,
  VISIBLE_VS_SOURCE_NOTE,
} from './integration';
import {
  chunkedLoop,
  initialSurfaceSession,
  surfaceSessionReducer,
  surfaceSessionScope,
} from './store';
import { makeSurfaceAnalysisCopy } from './copy';
import { strings } from '../../../i18n/strings';
import { LangProvider } from '../../../i18n/lang';
import { SurfaceAnalysisPanel } from './SurfaceAnalysisPanel';
import { SurfaceAnalysisResults } from './SurfaceAnalysisResults';
import { SurfaceAnalysisLegend } from './SurfaceAnalysisLegend';
import { SurfaceHeatmap } from './SurfaceHeatmap';
import { RegionSelection } from './RegionSelection';
import type { FaceRegion, SurfaceFaceIndex, SurfacePosition, SurfaceRunResult } from './types';

const fa = strings.fa;

function fixture(verts: number[][], faces: [number, number, number][]) {
  const pos: SurfacePosition = {
    count: verts.length,
    getX: (i) => verts[i][0],
    getY: (i) => verts[i][1],
    getZ: (i) => verts[i][2],
  };
  const indexOf: SurfaceFaceIndex = (f) => faces[f];
  return { pos, indexOf, faceCount: faces.length };
}

// Outward-oriented unit tetrahedron, volume 1/6.
const TETRA = fixture(
  [[0, 0, 0], [1, 0, 0], [0, 1, 0], [0, 0, 1]],
  [[0, 2, 1], [0, 1, 3], [0, 3, 2], [1, 2, 3]],
);
// Open unit quad (two triangles), boundary 4.
const QUAD = fixture(
  [[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]],
  [[0, 1, 2], [0, 2, 3]],
);

function fullResult(): SurfaceRunResult {
  const integrity = runIntegrity(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
  const boundary = integrity.find((r) => r.code === 'integrity.boundary')?.count ?? -1;
  const nonManifold = integrity.find((r) => r.code === 'integrity.non-manifold')?.count ?? -1;
  return {
    source: { meshId: 'case:asset-1', geometryVersion: 'v3', faceCount: TETRA.faceCount, vertexCount: TETRA.pos.count },
    analyzerVersion: SURFACE_ANALYZER_VERSION,
    config: { normalThresholdDeg: 30, normalization: 'minmax', showProjected: true },
    integrity,
    normals: runNormals(TETRA.pos, TETRA.faceCount, TETRA.indexOf, 30),
    area: runEntireArea(TETRA.pos, TETRA.faceCount, TETRA.indexOf),
    volume: runVolume(TETRA.pos, TETRA.faceCount, TETRA.indexOf, boundary, nonManifold),
    warnings: [],
  };
}

describe('integrity matrix (code + severity + elements)', () => {
  it('closed tetrahedron: watertight, manifold, single component', () => {
    const rows = runIntegrity(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
    const by = (code: string) => rows.find((r) => r.code === code);
    expect(by('integrity.invalid-coords')?.count).toBe(0);
    expect(by('integrity.invalid-coords')?.severity).toBe('error');
    expect(by('integrity.degenerate')?.count).toBe(0);
    expect(by('integrity.boundary')?.count).toBe(0);
    expect(by('integrity.non-manifold')?.count).toBe(0);
    expect(by('integrity.winding')?.count).toBe(0);
    expect(by('integrity.components')?.count).toBe(1);
    expect(by('integrity.components')?.severity).toBe('info');
    expect(by('integrity.isolated-verts')?.count).toBe(0);
    for (const row of rows) expect(row.sample.length).toBeLessThanOrEqual(8);
  });
  it('open quad: boundary 4, volume rejected', () => {
    const rows = runIntegrity(QUAD.pos, QUAD.faceCount, QUAD.indexOf);
    expect(rows.find((r) => r.code === 'integrity.boundary')?.count).toBe(4);
    expect(rows.find((r) => r.code === 'integrity.non-manifold')?.count).toBe(0);
    const vol = runVolume(QUAD.pos, QUAD.faceCount, QUAD.indexOf, 4, 0);
    expect(vol.available).toBe(false);
    expect(vol.reason).toBe('open-boundary');
    expect(vol.absolute).toBeNull();
  });
  it('detects invalid coordinates with vertex elements', () => {
    const bad = fixture([[0, 0, 0], [NaN, 0, 0], [0, Infinity, 0], [1, 1, 1]], [[0, 1, 3], [0, 3, 1]]);
    expect(findInvalidCoords(bad.pos)).toEqual([1, 2]);
    const rows = runIntegrity(bad.pos, bad.faceCount, bad.indexOf);
    expect(rows.find((r) => r.code === 'integrity.invalid-coords')?.count).toBe(2);
  });
  it('detects degenerate faces (repeated ids + collapsed area)', () => {
    const deg = fixture(
      [[0, 0, 0], [1, 0, 0], [0, 1, 0], [2, 0, 0]],
      [[0, 0, 1], [0, 1, 1], [0, 1, 3]],
    );
    expect(findDegenerateFaces(deg.pos, deg.faceCount, deg.indexOf)).toEqual([0, 1, 2]);
  });
  it('non-manifold: three faces on one edge', () => {
    const nm = fixture(
      [[0, 0, 0], [1, 0, 0], [0, 1, 0], [0, 0, 1], [1, 1, 1]],
      [[0, 1, 2], [0, 1, 3], [0, 1, 4]],
    );
    const map = buildEdgeMap(nm.faceCount, nm.indexOf);
    expect(nonManifoldEdgeKeys(map)).toHaveLength(1);
    expect(boundaryEdgeKeys(map)).toHaveLength(6);
    expect(windingInconsistentEdgeKeys(map)).toHaveLength(0);
  });
  it('winding: manifold edge traversed the same way twice', () => {
    const w = fixture(
      [[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0]],
      [[0, 1, 2], [0, 1, 3]],
    );
    const map = buildEdgeMap(w.faceCount, w.indexOf);
    expect(windingInconsistentEdgeKeys(map)).toHaveLength(1);
    expect(nonManifoldEdgeKeys(map)).toHaveLength(0);
  });
  it('isolated vertices + disjoint components', () => {
    const two = fixture(
      [[0, 0, 0], [1, 0, 0], [0, 1, 0], [5, 5, 5], [6, 5, 5], [5, 6, 5], [9, 9, 9]],
      [[0, 1, 2], [3, 4, 5]],
    );
    expect(findIsolatedVertices(two.pos.count, two.faceCount, two.indexOf)).toEqual([6]);
    expect(runIntegrity(two.pos, two.faceCount, two.indexOf).find((r) => r.code === 'integrity.components')?.count).toBe(2);
  });
  it('deterministic: same geometry yields identical rows', () => {
    const a = runIntegrity(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
    const b = runIntegrity(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
    expect(JSON.stringify(a)).toBe(JSON.stringify(b));
  });
});

describe('normals (cross-product + 1-ring + degree gate)', () => {
  it('high threshold flags nothing on the tetra; zero threshold flags all', () => {
    expect(runNormals(TETRA.pos, TETRA.faceCount, TETRA.indexOf, 150).discontinuityCount).toBe(0);
    expect(runNormals(TETRA.pos, TETRA.faceCount, TETRA.indexOf, 0).discontinuityCount).toBe(4);
  });
  it('degenerate faces are skipped, never silently zero', () => {
    const deg = fixture([[0, 0, 0], [1, 0, 0], [0, 1, 0]], [[0, 0, 1]]);
    const summary = runNormals(deg.pos, deg.faceCount, deg.indexOf, 30);
    expect(summary.degenerateSkipped).toBe(1);
    expect(summary.discontinuityCount).toBe(0);
  });
});

describe('area (Item07 parity) and volume gate', () => {
  it('entire area matches totalArea; tetra surface is 1.5 + sqrt(3)/2', () => {
    const area = runEntireArea(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
    expect(area.surfaceArea).toBeCloseTo(totalArea(TETRA.pos, TETRA.faceCount, TETRA.indexOf), 12);
    expect(area.surfaceArea).toBeCloseTo(1.5 + Math.sqrt(3) / 2, 12);
  });
  it('planar quad: projected equals surface; closed shell: projected null', () => {
    const quadFaces = [0, 1];
    const quadArea = runArea(QUAD.pos, quadFaces, QUAD.indexOf, 'region');
    expect(quadArea.surfaceArea).toBeCloseTo(1, 12);
    expect(quadArea.projectedArea).toBeCloseTo(1, 12);
    const closed = runEntireArea(TETRA.pos, TETRA.faceCount, TETRA.indexOf);
    expect(closed.projectedArea).toBeNull();
  });
  it('watertight tetra volume is 1/6 (absolute); sign follows orientation', () => {
    const vol = runVolume(TETRA.pos, TETRA.faceCount, TETRA.indexOf, 0, 0);
    expect(vol.available).toBe(true);
    expect(vol.absolute).toBeCloseTo(1 / 6, 12);
    expect(vol.signed).toBeCloseTo(1 / 6, 12);
  });
  it('non-manifold rejects volume even when closed', () => {
    const vol = runVolume(TETRA.pos, TETRA.faceCount, TETRA.indexOf, 0, 2);
    expect(vol.available).toBe(false);
    expect(vol.reason).toBe('non-manifold');
  });
});

describe('heatmap (real values only)', () => {
  it('minmax maps endpoints; invalid never enters the range', () => {
    const m = normalizeHeat([0, 5, 10, NaN], 'minmax');
    expect(m.min).toBe(0);
    expect(m.max).toBe(10);
    expect(m.t[0]).toBeCloseTo(0, 12);
    expect(m.t[2]).toBeCloseTo(1, 12);
    expect(m.invalid).toEqual([false, false, false, true]);
    expect(m.clamped).toBe(0);
  });
  it('uniform fields map to neutral midpoint (no fake extremes)', () => {
    const m = normalizeHeat([5, 5, 5], 'minmax');
    expect(m.t).toEqual([HEAT_NEUTRAL_T, HEAT_NEUTRAL_T, HEAT_NEUTRAL_T]);
  });
  it('p1p99 winsorises outliers with a clamped count', () => {
    const values = Array.from({ length: 100 }, (_, i) => i);
    const m = normalizeHeat(values, 'p1p99');
    expect(m.min).toBe(0);
    expect(m.max).toBe(99);
    expect(m.clamped).toBe(2);
  });
  it('colour ramp is deterministic and clamped', () => {
    expect(heatRgb(0.5)).toEqual(heatRgb(0.5));
    expect(heatRgb(-1)).toEqual(heatRgb(0));
    expect(heatRgb(2)).toEqual(heatRgb(1));
    expect(typeof heatCss(0.25)).toBe('string');
    expect(HEAT_INVALID_CSS).toBe('rgb(154, 163, 178)');
  });
  it('legend carries metric/unit/min/max/selection/threshold-invalid', () => {
    const m = normalizeHeat([1, 2, 3], 'minmax');
    const legend = buildHeatLegend({ metric: 'normal-consistency', unit: 'deg', mapping: m, selection: 'entire', thresholdNote: '> 30 deg' });
    expect(legend.min).toBe(1);
    expect(legend.max).toBe(3);
    expect(legend.selection).toBe('entire');
    expect(legend.invalidCount).toBe(0);
  });
});

describe('region selection (ownership / boundary / invalidation)', () => {
  it('faces sort unique; out-of-range faces drop with a count', () => {
    const { region, dropped, truncated } = createRegion('r1', 'm1', 'v1', [2, 1, 2, 0, 99, -1], 3);
    expect(region.faces).toEqual([0, 1, 2]);
    expect(dropped).toBe(2);
    expect(truncated).toBe(false);
  });
  it('single-triangle region boundary is 3 edges', () => {
    expect(regionBoundaryEdges([0], QUAD.indexOf)).toHaveLength(3);
  });
  it('version mismatch marks stale (never remapped)', () => {
    const { region } = createRegion('r1', 'm1', 'v1', [0], 2);
    expect(isRegionStale(region, 'v1')).toBe(false);
    expect(isRegionStale(region, 'v2')).toBe(true);
    expect(markRegionStale(region).stale).toBe(true);
  });
});

describe('store (run / cancel / real progress)', () => {
  it('toggle + begin + progress + complete', () => {
    let s = surfaceSessionReducer(initialSurfaceSession, { type: 'TOGGLE_METRIC', metric: 'degenerate' });
    expect(s.metrics).toEqual(['degenerate']);
    s = surfaceSessionReducer(s, { type: 'TOGGLE_METRIC', metric: 'degenerate' });
    expect(s.metrics).toEqual([]);
    s = surfaceSessionReducer(s, { type: 'BEGIN_RUN', indeterminate: false });
    expect(s.status).toBe('running');
    s = surfaceSessionReducer(s, { type: 'PROGRESS', processed: 3, total: 10 });
    expect(s.progress).toEqual({ processed: 3, total: 10 });
    s = surfaceSessionReducer(s, { type: 'COMPLETE' });
    expect(s.status).toBe('done');
  });
  it('cancel + fail + stale + threshold clamp', () => {
    let s = surfaceSessionReducer(initialSurfaceSession, { type: 'BEGIN_RUN', indeterminate: true });
    s = surfaceSessionReducer(s, { type: 'CANCEL' });
    expect(s.status).toBe('cancelled');
    s = surfaceSessionReducer(s, { type: 'FAIL', error: new Error('x') });
    expect(s.status).toBe('error');
    s = surfaceSessionReducer(s, { type: 'MARK_STALE' });
    expect(s.stale).toBe(true);
    s = surfaceSessionReducer(s, { type: 'SET_THRESHOLD', thresholdDeg: 200 });
    expect(s.config.normalThresholdDeg).toBe(90);
    s = surfaceSessionReducer(s, { type: 'SET_THRESHOLD', thresholdDeg: -5 });
    expect(s.config.normalThresholdDeg).toBe(1);
  });
  it('chunked loop reports real counts; abort cancels', async () => {
    const seen: number[] = [];
    const controller = new AbortController();
    const done = await chunkedLoop(10, 3, controller.signal, (p) => seen.push(p));
    expect(done).toBe('done');
    expect(seen).toEqual([3, 6, 9, 10]);
    const controller2 = new AbortController();
    controller2.abort();
    expect(await chunkedLoop(10, 3, controller2.signal, () => {})).toBe('cancelled');
  });
  it('scope key changes with mesh or version', () => {
    expect(surfaceSessionScope('m1', 'v1')).not.toBe(surfaceSessionScope('m1', 'v2'));
    expect(surfaceSessionScope('m1', 'v1')).not.toBe(surfaceSessionScope('m2', 'v1'));
  });
});

describe('catalogue + backend reuse (no invention)', () => {
  it('14 supported metrics with algorithms; 6 unsupported with reasons', () => {
    expect(SUPPORTED_METRICS).toHaveLength(14);
    expect(UNSUPPORTED_METRICS).toHaveLength(6);
    expect(capabilityMatrix()).toHaveLength(20);
    for (const m of SUPPORTED_METRICS) expect(m.algorithm.length).toBeGreaterThan(0);
    for (const u of UNSUPPORTED_METRICS) expect(u.reason.length).toBeGreaterThan(0);
    expect(REPORTED_KEYS.length).toBeGreaterThan(0);
  });
  it('no curvature/roughness/smoothness/self-intersection algorithm exists', () => {
    const kinds = capabilityMatrix().filter((c) => !c.supported).map((c) => c.kind);
    expect(kinds).toContain('curvature');
    expect(kinds).toContain('self-intersection');
    expect(kinds).toContain('quality-score');
  });
  it('no new endpoint or persistence; mesh-analysis is reused', () => {
    expect(NO_NEW_ENDPOINT).toBe(true);
    expect(NO_NEW_PERSISTENCE).toBe(true);
    expect(REUSED_ENDPOINTS.some((e) => e.path.includes('mesh-analysis'))).toBe(true);
    expect(VISIBLE_VS_SOURCE_NOTE.length).toBeGreaterThan(0);
  });
});

describe('copy reuse (no dictionary edits)', () => {
  it('derives every label from existing keys', () => {
    const copy = makeSurfaceAnalysisCopy(fa);
    expect(copy.title).toBe(fa.miMetrics);
    expect(copy.integrity).toBe(fa.miChecks);
    expect(copy.unsupportedTitle).toBe(fa.pmUnavailableTitle);
    expect(copy.run).toBe(fa.miRun);
    expect(copy.stale).toBe(fa.pmStale);
    expect(copy.rawUnits).toBe(fa.pmRawUnits);
    expect(copy.selfIntersection).toBe(fa.miSelfIntersectionUnsupported);
  });
});

describe('static markup (44px, LTR numbers, five states)', () => {
  const session = { ...initialSurfaceSession, metrics: ['degenerate' as const] };
  function panelMarkup(extra: Record<string, unknown> = {}) {
    return renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(SurfaceAnalysisPanel, {
          meshId: 'case:asset-1',
          geometryVersion: 'v3',
          faceCount: 4,
          session,
          result: fullResult(),
          canAnalyze: true,
          ...extra,
        }),
      }),
    );
  }
  it('panel renders categories + run + results + unsupported with 44px targets', () => {
    const html = panelMarkup();
    expect(html).toContain('min-h-[44px]');
    expect(html).toContain('integrity.invalid-coords');
    expect(html).toContain('sa.1');
    expect(html).toContain('curvature');
    expect(html).toContain('case:asset-1');
    expect(html).toContain('dir="ltr"');
  });
  it('determinate progress carries real counts + aria; indeterminate never shows a value', () => {
    const html = panelMarkup({
      session: { ...session, status: 'running', progress: { processed: 3, total: 10 } },
    });
    expect(html).toContain('role="progressbar"');
    expect(html).toContain('aria-valuenow="3"');
    expect(html).toContain('3 / 10');
    const idle = panelMarkup({ session: { ...session, status: 'running', indeterminate: true } });
    expect(idle).toContain('role="status"');
    expect(idle).not.toContain('role="progressbar"');
  });
  it('permission state keeps the hint; empty state names models', () => {
    const denied = panelMarkup({ canAnalyze: false, permissionHint: 'no-write', result: null });
    expect(denied).toContain('no-write');
    const empty = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(SurfaceAnalysisPanel, {
          meshId: null, geometryVersion: null, faceCount: 0, session, result: null, canAnalyze: false,
        }),
      }),
    );
    expect(empty).toContain(fa.noLoadedModels);
  });
  it('results render severity pills + provenance + volume readout', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(SurfaceAnalysisResults, { result: fullResult() }),
      }),
    );
    expect(html).toContain('warning');
    expect(html).toContain('sa.1');
    expect(html).toContain('|V|');
  });
  it('legend renders min/max/selection/threshold-invalid as text', () => {
    const mapping = normalizeHeat([1, 2, 3], 'minmax');
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(SurfaceAnalysisLegend, {
          legend: buildHeatLegend({ metric: 'm', unit: 'deg', mapping, selection: 'entire', thresholdNote: '> 30 deg' }),
        }),
      }),
    );
    expect(html).toContain('1.000');
    expect(html).toContain('3.000');
    expect(html).toContain('entire');
    expect(html).toContain('invalid');
  });
  it('heatmap renders normalization + restore + ownership note', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(SurfaceHeatmap, {
          mapping: normalizeHeat([1, 2, 3], 'minmax'),
          metric: 'm', unit: 'deg', selection: 'entire', thresholdNote: null,
          normalization: 'minmax', canRestore: true,
        }),
      }),
    );
    expect(html).toContain('minmax');
    expect(html).toContain('viewport-owned');
  });
  it('region list renders ownership + stale badge', () => {
    const regions: FaceRegion[] = [
      { id: 'r1', meshId: 'case:asset-1', geometryVersion: 'v3', faces: [0, 1], stale: true },
    ];
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(RegionSelection, {
          regions, selectedId: 'r1', boundaryEdgeCount: 4,
        }),
      }),
    );
    expect(html).toContain('r1');
    expect(html).toContain('case:asset-1');
    expect(html).toContain(fa.pmStale);
  });
});
