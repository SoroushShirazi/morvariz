// ITEM 05 — Mesh Modes unit tests (pure logic + static markup, no DOM/jsdom).
// Covers STEP B/C+D: reducer/scope/compat matrices, honest metadata incl.
// volume gating, material record/restore round-trips, overlay adapter gating,
// dictionary-backed copy, and the five panel states as static markup.
import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { createElement } from 'react';
import { LANGS, LangProvider } from '../../../i18n/lang';
import { strings } from '../../../i18n/strings';
import {
  applyModeCommit,
  canComposeOverlay,
  canComposeTransparent,
  clampOpacity,
  EXTENSION_SPEC,
  inScopeIds,
  isModeId,
  meshModeReducer,
  meshModeScopeKey,
  MODE_METHOD,
  modePatchFor,
  recordOriginals,
  restoreOriginals,
} from './modeState';
import {
  computeMeshMetadata,
  sampleVertexIndices,
  uniqueVertexCount,
  UNIQUE_VERTEX_TOLERANCE,
  VERTEX_SAMPLE_CAP,
  type MeshMetadataSource,
  type PositionLike,
} from './metadata';
import { sanitizeMode, toOverlayProps } from './integration';
import { makeMeshModeCopy } from './copy';
import { INITIAL_MESH_MODE_STATE, type MeshModeModel, type MeshModeState } from './types';
import { MeshModeSelector } from './MeshModeSelector';
import { MeshMetadataReadout } from './MeshMetadataReadout';

const fa = strings.fa;

// Unit cube, corner at origin: 8 vertices, 12 indexed faces (outward winding).
const CUBE_POS = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1, 1];
const CUBE_FACES: [number, number, number][] = [
  [0, 1, 2], [0, 2, 3],
  [4, 6, 5], [4, 7, 6],
  [0, 4, 5], [0, 5, 1],
  [3, 2, 6], [3, 6, 7],
  [0, 3, 7], [0, 7, 4],
  [1, 5, 6], [1, 6, 2],
];

function posOf(p: number[]): PositionLike {
  return {
    count: p.length / 3,
    getX: (i: number) => p[i * 3],
    getY: (i: number) => p[i * 3 + 1],
    getZ: (i: number) => p[i * 3 + 2],
  };
}

function fakeGeometry(positions: number[], index: number[] | null, extra: Record<string, boolean> = {}) {
  const pos = posOf(positions);
  return {
    getAttribute: (name: string) =>
      name === 'position'
        ? { ...pos }
        : extra[name] === true
          ? { count: positions.length / 3 }
          : undefined,
    getIndex: () => (index ? { array: index, count: index.length } : null),
  };
}

function cubeSource(): MeshMetadataSource {
  return {
    geometry: fakeGeometry(CUBE_POS, CUBE_FACES.flat()),
    positions: posOf(CUBE_POS),
    positionCount: 8,
    indexCount: 36,
    faceCount: 12,
    indexOf: (f: number) => CUBE_FACES[f],
  };
}

function baseState(over: Partial<MeshModeState> = {}): MeshModeState {
  return { ...INITIAL_MESH_MODE_STATE, ...over };
}

describe('reducer', () => {
  it('starts on solid, per-model, opaque, no overlays', () => {
    expect(INITIAL_MESH_MODE_STATE).toMatchObject({
      mode: 'solid',
      scope: 'per-model',
      transparent: false,
      opacity: 1,
      overlays: { boundary: false, degenerate: false },
    });
  });
  it('sets mode and scope', () => {
    const s = meshModeReducer(INITIAL_MESH_MODE_STATE, { type: 'SET_MODE', mode: 'density' });
    expect(s.mode).toBe('density');
    expect(meshModeReducer(s, { type: 'SET_SCOPE', scope: 'global' }).scope).toBe('global');
  });
  it('clamps opacity to the Studio slider range, NaN to opaque', () => {
    expect(clampOpacity(2)).toBe(1);
    expect(clampOpacity(0.05)).toBe(0.1);
    expect(clampOpacity(Number.NaN)).toBe(1);
    expect(clampOpacity(0.35)).toBe(0.35);
    const s = meshModeReducer(INITIAL_MESH_MODE_STATE, { type: 'SET_OPACITY', opacity: 9 });
    expect(s.opacity).toBe(1);
  });
  it('toggles overlays independently', () => {
    const a = meshModeReducer(INITIAL_MESH_MODE_STATE, { type: 'TOGGLE_OVERLAY', overlay: 'boundary' });
    expect(a.overlays).toEqual({ boundary: true, degenerate: false });
    expect(meshModeReducer(a, { type: 'TOGGLE_OVERLAY', overlay: 'boundary' }).overlays.boundary).toBe(false);
  });
  it('RESET keeps workspace context, WIPE clears everything', () => {
    const dirty = baseState({ mode: 'normals', transparent: true, opacity: 0.4, activeModelId: 'm1', scope: 'global' });
    const reset = meshModeReducer(dirty, { type: 'RESET' });
    expect(reset).toMatchObject({ mode: 'solid', transparent: false, opacity: 1, scope: 'global', activeModelId: 'm1' });
    expect(meshModeReducer(dirty, { type: 'WIPE' })).toEqual(INITIAL_MESH_MODE_STATE);
  });
  it('tracks the host active model', () => {
    const s = meshModeReducer(INITIAL_MESH_MODE_STATE, { type: 'SET_ACTIVE_MODEL', id: 'm9' });
    expect(s.activeModelId).toBe('m9');
  });
});

describe('scope key', () => {
  it('is order-independent but changes on case or model-set change', () => {
    expect(meshModeScopeKey('c1', ['a', 'b'])).toBe(meshModeScopeKey('c1', ['b', 'a']));
    expect(meshModeScopeKey('c1', ['a'])).not.toBe(meshModeScopeKey('c1', ['a', 'b']));
    expect(meshModeScopeKey('c1', ['a'])).not.toBe(meshModeScopeKey('c2', ['a']));
    expect(meshModeScopeKey(null, [])).toContain('local');
  });
});

describe('mode validation', () => {
  it('accepts the five renderer modes, rejects the rest', () => {
    for (const id of ['solid', 'wireframe', 'points', 'normals', 'density']) expect(isModeId(id)).toBe(true);
    expect(isModeId('x-ray')).toBe(false);
    expect(sanitizeMode('density')).toBe('density');
    expect(sanitizeMode('x-ray')).toBe('solid');
    expect(sanitizeMode(null, 'wireframe')).toBe('wireframe');
  });
  it('documents a method and limits for every base mode', () => {
    for (const id of ['solid', 'wireframe', 'points', 'normals', 'density'] as const) {
      expect(MODE_METHOD[id].method.length).toBeGreaterThan(0);
      expect(MODE_METHOD[id].limits.length).toBeGreaterThan(0);
    }
  });
});

describe('compatibility matrix', () => {
  it('diagnostic overlays compose with mesh-backed modes, never with points', () => {
    for (const mode of ['solid', 'wireframe', 'normals', 'density'] as const) {
      expect(canComposeOverlay(mode, 'boundary')).toBe(true);
      expect(canComposeOverlay(mode, 'degenerate')).toBe(true);
    }
    expect(canComposeOverlay('points', 'boundary')).toBe(false);
    expect(canComposeOverlay('points', 'degenerate')).toBe(false);
  });
  it('transparent composes with every base mode (universal opacity field)', () => {
    for (const mode of ['solid', 'wireframe', 'points', 'normals', 'density'] as const) {
      expect(canComposeTransparent(mode)).toBe(true);
    }
  });
  it('extensions stay honest: only transparent + smooth-shading are supported', () => {
    expect(EXTENSION_SPEC.transparent.supported).toBe(true);
    expect(EXTENSION_SPEC['smooth-shading'].supported).toBe(true);
    for (const id of ['wireframe-overlay', 'flat-shading', 'normal-arrows', 'vertex-markers', 'face-orientation'] as const) {
      expect(EXTENSION_SPEC[id].supported).toBe(false);
    }
    expect(EXTENSION_SPEC['face-orientation'].exclusive).toBe(true);
  });
});

describe('record / commit / restore', () => {
  const models: MeshModeModel[] = [
    { id: 'a', renderMode: 'solid', opacity: 1 },
    { id: 'b', renderMode: 'wireframe', opacity: 0.5 },
  ];
  it('records first-wins originals without mutating the input map', () => {
    const before = new Map([['a', { renderMode: 'density' as const, opacity: 0.2 }]]);
    const next = recordOriginals(models, before);
    expect(next.get('a')).toEqual({ renderMode: 'density', opacity: 0.2 });
    expect(next.get('b')).toEqual({ renderMode: 'wireframe', opacity: 0.5 });
    expect(before.size).toBe(1);
  });
  it('modePatchFor never stomps a deliberate opacity while opaque', () => {
    expect(modePatchFor(baseState(), { renderMode: 'wireframe', opacity: 0.5 }))
      .toEqual({ renderMode: 'solid', opacity: 0.5 });
    expect(modePatchFor(baseState({ transparent: true, opacity: 0.35 }), { renderMode: 'solid', opacity: 1 }))
      .toEqual({ renderMode: 'solid', opacity: 0.35 });
  });
  it('inScopeIds mirrors the existing arch (per-model vs global)', () => {
    expect(inScopeIds(baseState({ activeModelId: 'a' }), models)).toEqual(['a']);
    expect(inScopeIds(baseState({ activeModelId: null }), models)).toEqual([]);
    expect(inScopeIds(baseState({ activeModelId: 'zzz' }), models)).toEqual([]);
    expect(inScopeIds(baseState({ scope: 'global' }), models)).toEqual(['a', 'b']);
  });
  it('commits touch in-scope models only, by reference elsewhere', () => {
    const next = applyModeCommit(models, baseState({ scope: 'global', mode: 'normals' }));
    expect(next[0]).toMatchObject({ renderMode: 'normals', opacity: 1 });
    // b keeps its deliberate 50% onion-skin: transparent is off.
    expect(next[1]).toMatchObject({ renderMode: 'normals', opacity: 0.5 });
    const per = applyModeCommit(models, baseState({ activeModelId: 'b', mode: 'points' }));
    expect(per[0]).toBe(models[0]);
    expect(per[1]).toMatchObject({ renderMode: 'points' });
    expect(applyModeCommit(models, baseState({ activeModelId: null }))).toBe(models);
  });
  it('repeated switching restores bit-for-bit (leak-free state)', () => {
    const originals = recordOriginals(models);
    let current = models;
    for (const mode of ['wireframe', 'points', 'normals', 'density', 'solid'] as const) {
      current = applyModeCommit(current, baseState({ scope: 'global', mode }));
    }
    const restored = restoreOriginals(current, originals);
    expect(restored).toEqual(models);
    // Restore is idempotent and the record never grows across switches.
    expect(recordOriginals(current, originals).size).toBe(originals.size);
    expect(restoreOriginals(restored, originals)).toEqual(models);
  });
  it('unknown ids pass through restore unchanged', () => {
    const extra: MeshModeModel[] = [...models, { id: 'new', renderMode: 'points', opacity: 0.8 }];
    const restored = restoreOriginals(extra, recordOriginals(models));
    expect(restored[2]).toBe(extra[2]);
  });
});

describe('overlay adapter', () => {
  it('forwards overlays for mesh-backed modes', () => {
    const on = baseState({ overlays: { boundary: true, degenerate: true } });
    expect(toOverlayProps(on, 'solid')).toEqual({ showBoundary: true, showDegenerate: true, refused: [] });
    expect(toOverlayProps(on, 'density')).toEqual({ showBoundary: true, showDegenerate: true, refused: [] });
  });
  it('refuses overlays for point clouds with an explicit reason', () => {
    const on = baseState({ overlays: { boundary: true, degenerate: true } });
    expect(toOverlayProps(on, 'points')).toEqual({
      showBoundary: false,
      showDegenerate: false,
      refused: ['boundary', 'degenerate'],
    });
  });
  it('off stays off without refusal noise', () => {
    expect(toOverlayProps(baseState(), 'points')).toEqual({ showBoundary: false, showDegenerate: false, refused: [] });
  });
});

describe('honest metadata', () => {
  it('measures the unit cube: 12 tris, 8+8 verts, area 6, volume 1, one shell', () => {
    const m = computeMeshMetadata(cubeSource());
    expect(m.triangles).toBe(12);
    expect(m.verticesBuffer).toBe(8);
    expect(m.verticesUnique).toBe(8);
    expect(m.degenerate).toBe(0);
    expect(m.boundaryEdges).toBe(0);
    expect(m.area).toBeCloseTo(6, 9);
    expect(m.volume).toBeCloseTo(1, 9);
    expect(m.volumeWithheld).toBeNull();
    expect(m.shells).toBe(1);
    expect(m.groupsIgnored).toBe(false);
    expect(m.sample.sampled).toBe(false);
  });
  it('flags file attributes without inventing them', () => {
    const withAll = computeMeshMetadata({
      ...cubeSource(),
      geometry: fakeGeometry(CUBE_POS, CUBE_FACES.flat(), { normal: true, uv: true, color: true }),
    });
    expect(withAll).toMatchObject({ hasNormals: true, hasUV: true, hasColor: true });
    expect(computeMeshMetadata(cubeSource())).toMatchObject({ hasNormals: false, hasUV: false, hasColor: false });
  });
  it('withholds volume on open meshes (never a fiction)', () => {
    const tri = [0, 0, 0, 1, 0, 0, 0, 1, 0];
    const m = computeMeshMetadata({
      geometry: fakeGeometry(tri, null),
      positions: posOf(tri),
      positionCount: 3,
      indexCount: null,
      faceCount: 1,
      indexOf: () => [0, 1, 2],
    });
    expect(m.triangles).toBe(1);
    expect(m.boundaryEdges).toBe(3);
    expect(m.volume).toBeNull();
    expect(m.volumeWithheld).toBe('open-mesh');
    expect(m.area).toBeCloseTo(0.5, 12);
  });
  it('withholds volume when nothing was computed (empty geometry)', () => {
    const m = computeMeshMetadata({
      geometry: { getAttribute: () => undefined, getIndex: () => null },
      positions: { count: 0, getX: () => 0, getY: () => 0, getZ: () => 0 },
      positionCount: 0,
      indexCount: null,
      faceCount: 0,
      indexOf: () => [0, 0, 0],
    });
    expect(m.triangles).toBe(0);
    expect(m.boundaryEdges).toBeNull();
    expect(m.volume).toBeNull();
    expect(m.volumeWithheld).toBe('not-computed');
  });
  it('deduplicates shared corners within tolerance, keeps distinct ones', () => {
    // Non-indexed quad: 6 buffer verts, 4 unique corners.
    const quad = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 0, 0, 1, 1, 0, 0, 1, 0];
    const m = computeMeshMetadata({
      geometry: fakeGeometry(quad, null),
      positions: posOf(quad),
      positionCount: 6,
      indexCount: null,
      faceCount: 2,
      indexOf: (f) => (f === 0 ? [0, 1, 2] : [3, 4, 5]),
    });
    expect(m.triangles).toBe(2);
    expect(m.verticesBuffer).toBe(6);
    expect(m.verticesUnique).toBe(4);
    expect(uniqueVertexCount(posOf([0, 0, 0, 4e-7, 0, 0]), 2)).toBe(1);
    expect(uniqueVertexCount(posOf([0, 0, 0, 5e-6, 0, 0]), 2)).toBe(2);
    expect(UNIQUE_VERTEX_TOLERANCE).toBe(1e-6);
  });
  it('marks declared groups/draw ranges as ignored (renderer never sets them)', () => {
    expect(computeMeshMetadata({ ...cubeSource(), groupsCount: 3 }).groupsIgnored).toBe(true);
    expect(computeMeshMetadata({ ...cubeSource(), drawRangeActive: true }).groupsIgnored).toBe(true);
  });
});

describe('deterministic sampling', () => {
  it('passes small sets through unlabeled', () => {
    const s = sampleVertexIndices(10, 100);
    expect(s).toMatchObject({ sampled: false, stride: 1 });
    expect(s.indices).toEqual([0, 1, 2, 3, 4, 5, 6, 7, 8, 9]);
  });
  it('strides deterministically and labels when sampled', () => {
    const a = sampleVertexIndices(10000, 1000);
    const b = sampleVertexIndices(10000, 1000);
    expect(a).toEqual(b);
    expect(a.sampled).toBe(true);
    expect(a.stride).toBe(10);
    expect(a.indices).toHaveLength(1000);
    for (let i = 1; i < a.indices.length; i++) expect(a.indices[i]).toBeGreaterThan(a.indices[i - 1]);
    expect(VERTEX_SAMPLE_CAP).toBeGreaterThan(0);
  });
  it('rejects non-finite input safely', () => {
    expect(sampleVertexIndices(Number.NaN).indices).toEqual([]);
  });
});

describe('copy parity (no dictionary edits)', () => {
  it('every field is non-empty in all four locales', () => {
    for (const lang of LANGS) {
      const c = makeMeshModeCopy(strings[lang]);
      for (const [key, value] of Object.entries(c)) {
        expect(typeof value).toBe('string');
        expect(value.trim().length, `${lang}.${key}`).toBeGreaterThan(0);
      }
    }
  });
  it('reuses existing dictionary keys (no raw-key leakage)', () => {
    const c = makeMeshModeCopy(fa);
    expect(c.modeSolid).toBe(fa.renderSolid);
    expect(c.opacity).toBe(fa.opacityLabel);
    expect(c.volumeOpenNote).toBe(fa.preflightOpen);
    expect(c.supportedFlag).toBe(fa.stAvailable);
    expect(c.unsupportedFlag).toBe(fa.stUnavailable);
    expect(c.readoutEmpty).toBe(fa.loadModelForStats);
  });
});

function selectorMarkup(props: Partial<Parameters<typeof MeshModeSelector>[0]> = {}): string {
  return renderToStaticMarkup(
    createElement(LangProvider, {
      children: createElement(MeshModeSelector, {
        models: [{ id: 'm1', name: 'Molar' }],
        visuals: [{ id: 'm1', renderMode: 'solid', opacity: 1 }],
        onCommitVisuals: () => {},
        onOverlaysChange: () => {},
        activeModelId: 'm1',
        ...props,
      }),
    }),
  );
}

function readoutMarkup(metadata: ReturnType<typeof computeMeshMetadata> | null): string {
  return renderToStaticMarkup(
    createElement(LangProvider, {
      children: createElement(MeshMetadataReadout, { metadata, scopeLabel: 'Molar' }),
    }),
  );
}

describe('selector states (static markup)', () => {
  it('success renders all five modes, opacity, overlays, limits, reset', () => {
    const html = selectorMarkup();
    for (const label of [fa.renderSolid, fa.renderWireframe, fa.renderPoints, fa.renderNormals, fa.renderDensity]) {
      expect(html).toContain(label);
    }
    expect(html).toContain('role="tablist"');
    expect(html).toContain('type="range"');
    expect(html).toContain(fa.showBoundary);
    expect(html).toContain(fa.showDegenerate);
    expect(html).toContain(fa.reset);
    expect(html).toContain('min-h-[44px]');
  });
  it('scope select appears for per-model scope', () => {
    expect(selectorMarkup()).toContain('<select');
  });
  it('empty state names the next step, permission stays data-free', () => {
    expect(selectorMarkup({ models: [], visuals: [] })).toContain(fa.noLoadedModels);
    const denied = selectorMarkup({ canEdit: false });
    expect(denied).toContain(fa.unavailable);
    expect(denied).not.toContain('type="range"');
  });
  it('loading and error states use the shared primitives', () => {
    expect(selectorMarkup({ loading: true })).toContain('status');
    expect(selectorMarkup({ error: new Error('boom') })).toContain('role="alert"');
  });
});

describe('readout states (static markup)', () => {
  it('renders computed cube figures with units, never bare numbers', () => {
    const html = readoutMarkup(computeMeshMetadata(cubeSource()));
    expect(html).toContain(fa.triangles);
    expect(html).toContain('1.000');
    expect(html).toContain('6.000');
    expect(html).toContain(fa.shellCount);
    expect(html).toContain('dir="ltr"');
  });
  it('withholds open-mesh volume with the honest reason', () => {
    const tri = [0, 0, 0, 1, 0, 0, 0, 1, 0];
    const html = readoutMarkup(
      computeMeshMetadata({
        geometry: fakeGeometry(tri, null),
        positions: posOf(tri),
        positionCount: 3,
        indexCount: null,
        faceCount: 1,
        indexOf: () => [0, 1, 2],
      }),
    );
    expect(html).toContain(fa.preflightOpen);
  });
  it('empty and permission states never render zeros-as-data', () => {
    const empty = readoutMarkup(null);
    expect(empty).toContain(fa.loadModelForStats);
    expect(empty).not.toContain('0.000');
    expect(
      renderToStaticMarkup(
        createElement(LangProvider, {
          children: createElement(MeshMetadataReadout, { metadata: null, canView: false }),
        }),
      ),
    ).toContain(fa.unavailable);
  });
});
