// The one Clipping store: pure reducer + initial state (no React, no three).
//
// Undo decision (documented, no second undo system): clip state is temporary
// visualization only — like camera poses and compare slots, which Studio keeps
// outside its undo stack. This module NEVER pushes history entries (not per
// keystroke, not per drag tick). The host (Studio wiring, STEP C) owns the
// decision: recommended = a single history entry per drag, committed on
// pointer-up / numeric commit from the discrete `*_COMMIT` actions below.
// Rationale: per-tick entries would flood the stack with dozens of identical
// offsets; a single commit keeps undo meaningful while exit/wipe still restores
// exactly (renderer receives null, materials restore via ModelViewport).

import type { ClipAxis, ClippingState, ClipPlaneState, ClipVec3 } from './types';
import { axisNormal, clampAt, clampOffset, newClipId } from './planeMath';

export const initialClippingState: ClippingState = {
  active: false,
  mode: 'single',
  planes: [],
  activePlaneId: null,
  affectedModelIds: [],
};

function baseOrientation(axis: ClipAxis): ClipVec3 {
  // Display-only readout: the axis the plane faces. The renderer has no tilt;
  // arbitrary rotation is unsupported (see integration.ts) and never faked.
  return axis === 'x' ? { x: 90, y: 0, z: 0 } : axis === 'z' ? { x: 0, y: 90, z: 0 } : { x: 0, y: 0, z: 0 };
}

export function makeClipPlane(axis: ClipAxis = 'y', at = 50, size = 0): ClipPlaneState {
  const t = clampAt(at);
  const s = Number.isFinite(size) && size > 0 ? size : 0;
  const offset = s / 2 - (t / 100) * s;
  return {
    id: newClipId(),
    enabled: true,
    axis,
    normal: axisNormal(axis, false),
    offset,
    at: t,
    position: axis === 'x' ? { x: offset, y: 0, z: 0 } : axis === 'z' ? { x: 0, y: 0, z: offset } : { x: 0, y: offset, z: 0 },
    orientation: baseOrientation(axis),
    space: 'world',
    inverted: false,
    helper: false,
    locked: false,
    presetId: null,
  };
}

export type ClippingAction =
  | { type: 'ACTIVATE'; axis?: ClipAxis; size?: number }
  | { type: 'DEACTIVATE' }
  | { type: 'EXIT' }
  | { type: 'ADD_PLANE'; axis?: ClipAxis; size?: number }
  | { type: 'REMOVE_PLANE'; id: string }
  | { type: 'SET_ACTIVE'; id: string | null }
  | { type: 'SET_MODE'; mode: ClippingState['mode'] }
  | { type: 'SET_AT'; id: string; at: number; size?: number }
  | { type: 'SET_OFFSET'; id: string; offset: number; size?: number }
  | { type: 'SET_AXIS'; id: string; axis: ClipAxis; size?: number }
  | { type: 'INVERT'; id: string }
  | { type: 'SET_ENABLED'; id: string; enabled: boolean }
  | { type: 'SET_HELPER'; id: string; helper: boolean }
  | { type: 'SET_LOCKED'; id: string; locked: boolean }
  | { type: 'RESET_PLANE'; id: string; size?: number }
  | { type: 'RESET_ALL' }
  | { type: 'SET_AFFECTED'; ids: string[] }
  | { type: 'SYNC_SELECTION'; selected: string | null }
  | { type: 'WIPE' };

function withPlane(state: ClippingState, id: string, fn: (p: ClipPlaneState) => ClipPlaneState): ClippingState {
  return {
    ...state,
    planes: state.planes.map((p) => {
      if (p.id !== id || p.locked) return p;
      return fn(p);
    }),
  };
}

function refreshDerived(p: ClipPlaneState): ClipPlaneState {
  const normal = axisNormal(p.axis, p.inverted);
  const position: ClipVec3 =
    p.axis === 'x' ? { x: p.offset, y: 0, z: 0 } : p.axis === 'z' ? { x: 0, y: 0, z: p.offset } : { x: 0, y: p.offset, z: 0 };
  return { ...p, normal, position, orientation: baseOrientation(p.axis) };
}

export function clippingReducer(state: ClippingState, action: ClippingAction): ClippingState {
  switch (action.type) {
    case 'ACTIVATE': {
      if (state.planes.length > 0) {
        return { ...state, active: true, activePlaneId: state.activePlaneId ?? state.planes[0].id };
      }
      const plane = makeClipPlane(action.axis ?? 'y', 50, action.size ?? 0);
      return { ...state, active: true, planes: [plane], activePlaneId: plane.id };
    }
    case 'DEACTIVATE':
      return { ...state, active: false };
    case 'EXIT':
      // Snapshots are not kept here (temporary-only): exit clears the planes
      // so no previous-case plane can survive; the renderer is cleared by the
      // adapter effect (setClipPlanes(null)).
      return { ...state, active: false, planes: [], activePlaneId: null };
    case 'ADD_PLANE': {
      const plane = makeClipPlane(action.axis ?? 'y', 50, action.size ?? 0);
      return { ...state, active: true, mode: 'multi', planes: [...state.planes, plane], activePlaneId: plane.id };
    }
    case 'REMOVE_PLANE': {
      const planes = state.planes.filter((p) => p.id !== action.id);
      return {
        ...state,
        planes,
        activePlaneId: state.activePlaneId === action.id ? (planes[0]?.id ?? null) : state.activePlaneId,
        active: planes.length === 0 ? false : state.active,
        mode: planes.length <= 1 ? 'single' : state.mode,
      };
    }
    case 'SET_ACTIVE':
      return { ...state, activePlaneId: action.id };
    case 'SET_MODE':
      return { ...state, mode: action.mode };
    case 'SET_AT': {
      const t = clampAt(action.at);
      const s = Number.isFinite(action.size) && (action.size as number) > 0 ? (action.size as number) : 0;
      return withPlane(state, action.id, (p) => refreshDerived({
        ...p,
        at: t,
        offset: s > 0 ? s / 2 - (t / 100) * s : p.offset,
        presetId: null,
      }));
    }
    case 'SET_OFFSET': {
      const offset = clampOffset(action.offset);
      const s = Number.isFinite(action.size) && (action.size as number) > 0 ? (action.size as number) : 0;
      return withPlane(state, action.id, (p) => {
        const at = s > 0 ? clampAt(((s / 2 - offset) / s) * 100) : p.at;
        return refreshDerived({ ...p, offset, at, presetId: null });
      });
    }
    case 'SET_AXIS': {
      const s = Number.isFinite(action.size) && (action.size as number) > 0 ? (action.size as number) : 0;
      return withPlane(state, action.id, (p) => refreshDerived({
        ...p,
        axis: action.axis,
        offset: s > 0 ? s / 2 - (p.at / 100) * s : p.offset,
        presetId: null,
      }));
    }
    case 'INVERT':
      return withPlane(state, action.id, (p) => refreshDerived({ ...p, inverted: !p.inverted, presetId: p.presetId }));
    case 'SET_ENABLED':
      return withPlane(state, action.id, (p) => ({ ...p, enabled: action.enabled }));
    case 'SET_HELPER':
      // Helper is per-plane UI chrome; locked planes keep their helper state.
      return {
        ...state,
        planes: state.planes.map((p) => (p.id === action.id ? { ...p, helper: action.helper } : p)),
      };
    case 'SET_LOCKED':
      return {
        ...state,
        planes: state.planes.map((p) => (p.id === action.id ? { ...p, locked: action.locked } : p)),
      };
    case 'RESET_PLANE': {
      const s = Number.isFinite(action.size) && (action.size as number) > 0 ? (action.size as number) : 0;
      return withPlane(state, action.id, (p) => refreshDerived({
        ...p,
        at: 50,
        offset: s > 0 ? 0 : p.offset,
        inverted: false,
        enabled: true,
        presetId: 'center',
      }));
    }
    case 'RESET_ALL':
      return {
        ...state,
        planes: state.planes.map((p) => (p.locked ? p : refreshDerived({
          ...p, at: 50, offset: 0, inverted: false, enabled: true, presetId: 'center',
        }))),
      };
    case 'SET_AFFECTED':
      return { ...state, affectedModelIds: [...action.ids] };
    case 'SYNC_SELECTION':
      // Item02 sync: helper glyphs are DOM-only and never enter the scene, so
      // selection can never land on a helper as a tooth. Null clears nothing.
      return state;
    case 'WIPE':
      // Case/model switch: no previous-case plane may survive (temporary-only).
      return { ...initialClippingState, affectedModelIds: [] };
  }
}

/** Scope key: any case/model-set change wipes clip state (temporary-only). */
export function clipScopeKey(caseId: string | null, modelIds: string[]): string {
  return `${caseId ?? 'local'}::${[...modelIds].sort().join(',')}`;
}
