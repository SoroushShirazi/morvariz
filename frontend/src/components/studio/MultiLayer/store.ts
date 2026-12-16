// The one MultiLayer store: pure reducer + initial state (no React, no three).
//
// Undo decision (documented, no second undo system): layer UI state
// (visibility, display prefs, selection, isolate, reference/moving choice) is
// temporary visualization — like camera poses and compare slots, which Studio
// keeps outside its undo stack. This module NEVER pushes history entries. The
// host (future STEP wiring) owns the decision for *transform commits*: the
// recommended granularity is one history entry per accept/reset, committed
// from the discrete alignment actions in alignmentWorkflow.ts — never per
// keystroke or per gizmo tick.
//
// Visibility ≠ deletion: hiding a layer never removes the file. Authorized
// file deletion stays on the existing server path (attachments API) and is
// never reachable from this store (no REMOVE action exists on purpose).

import type { RenderMode } from '../../../studio/ModelViewport';
import { layerScopeKey, toScanLayer } from './layerIds';
import type { LayerSourceModel, ScanLayer } from './types';

export interface MultiLayerState {
  layers: ScanLayer[];
  selectedId: string | null;
  /** Solo-view gate: only this layer renders (visibility prefs preserved). */
  isolatedId: string | null;
  /** Alignment parties: reference never moves (enforced by the workflow). */
  referenceId: string | null;
  movingId: string | null;
}

export const initialMultiLayerState: MultiLayerState = {
  layers: [],
  selectedId: null,
  isolatedId: null,
  referenceId: null,
  movingId: null,
};

export type MultiLayerAction =
  | { type: 'SYNC_MODELS'; models: LayerSourceModel[] }
  | { type: 'SET_VISIBLE'; id: string; visible: boolean }
  | { type: 'SET_OPACITY'; id: string; opacity: number }
  | { type: 'SET_COLOR'; id: string; color: number }
  | { type: 'SET_MODE'; id: string; renderMode: RenderMode }
  | { type: 'RENAME'; id: string; label: string | null }
  | { type: 'SET_SELECTED'; id: string | null }
  | { type: 'ISOLATE'; id: string | null }
  | { type: 'SET_REFERENCE'; id: string | null }
  | { type: 'SET_MOVING'; id: string | null }
  | { type: 'APPLY_TRANSFORM'; id: string; transform: ScanLayer['transform'] }
  | { type: 'RESET_TRANSFORM'; id: string }
  | { type: 'SET_LOCKED'; id: string; locked: boolean }
  | { type: 'SHOW_ALL' }
  | { type: 'WIPE' };

function clampOpacity(v: number): number {
  if (!Number.isFinite(v)) return 1;
  return Math.min(1, Math.max(0.05, v));
}

function withLayer(
  state: MultiLayerState,
  id: string,
  fn: (l: ScanLayer) => ScanLayer,
): MultiLayerState {
  return { ...state, layers: state.layers.map((l) => (l.id === id ? fn(l) : l)) };
}

function validId(state: MultiLayerState, id: string | null): string | null {
  return id !== null && state.layers.some((l) => l.id === id) ? id : null;
}

export function multiLayerReducer(state: MultiLayerState, action: MultiLayerAction): MultiLayerState {
  switch (action.type) {
    case 'SYNC_MODELS': {
      // Rebuild views from the host list; preserve per-id display prefs,
      // selection, isolate and alignment parties across re-syncs.
      const prev = new Map(state.layers.map((l) => [l.id, l]));
      const layers = action.models.map((m) => {
        const fresh = toScanLayer(m);
        const kept = prev.get(m.id);
        if (!kept) return fresh;
        return {
          ...fresh,
          display: { ...fresh.display, ...kept.display, renderMode: kept.display.renderMode },
          transform: kept.transform,
        };
      });
      const next: MultiLayerState = {
        layers,
        selectedId: validId({ ...state, layers }, state.selectedId),
        isolatedId: validId({ ...state, layers }, state.isolatedId),
        referenceId: validId({ ...state, layers }, state.referenceId),
        movingId: validId({ ...state, layers }, state.movingId),
      };
      // Reference and moving must differ; moving defaults to the selection.
      if (next.referenceId !== null && next.referenceId === next.movingId) {
        next.movingId = null;
      }
      return next;
    }
    case 'SET_VISIBLE':
      return withLayer(state, action.id, (l) => ({
        ...l,
        display: { ...l.display, visible: action.visible },
      }));
    case 'SET_OPACITY':
      return withLayer(state, action.id, (l) => ({
        ...l,
        display: { ...l.display, opacity: clampOpacity(action.opacity) },
      }));
    case 'SET_COLOR':
      return withLayer(state, action.id, (l) => ({
        ...l,
        display: { ...l.display, color: action.color >>> 0 },
      }));
    case 'SET_MODE':
      return withLayer(state, action.id, (l) => ({
        ...l,
        display: { ...l.display, renderMode: action.renderMode },
      }));
    case 'RENAME': {
      const label = action.label === null ? null : action.label.trim().slice(0, 80);
      return withLayer(state, action.id, (l) => ({
        ...l,
        display: { ...l.display, label: label ? label : null },
      }));
    }
    case 'SET_SELECTED':
      return { ...state, selectedId: validId(state, action.id) };
    case 'ISOLATE':
      return { ...state, isolatedId: validId(state, action.id) };
    case 'SET_REFERENCE': {
      const id = validId(state, action.id);
      // The reference is explicit and never equals the moving layer.
      return {
        ...state,
        referenceId: id,
        movingId: id !== null && id === state.movingId ? null : state.movingId,
      };
    }
    case 'SET_MOVING': {
      const id = validId(state, action.id);
      return {
        ...state,
        movingId: id,
        referenceId: id !== null && id === state.referenceId ? null : state.referenceId,
      };
    }
    case 'APPLY_TRANSFORM':
      // Reference transforms are refused here (defense in depth — the workflow
      // is the primary guard). Moving-layer only.
      if (action.id === state.referenceId) return state;
      return withLayer(state, action.id, (l) => ({
        ...l,
        transform: {
          position: { ...action.transform.position },
          rotationY: action.transform.rotationY,
          rotationX: action.transform.rotationX,
          ...(action.transform.quaternion ? { quaternion: action.transform.quaternion } : {}),
          ...(action.transform.scale !== undefined ? { scale: action.transform.scale } : {}),
        },
      }));
    case 'RESET_TRANSFORM':
      if (action.id === state.referenceId) return state;
      return withLayer(state, action.id, (l) => ({
        ...l,
        transform: {
          position: { x: 0, y: 0, z: 0 },
          rotationY: 0,
          rotationX: 0,
        },
      }));
    case 'SET_LOCKED':
      return withLayer(state, action.id, (l) => ({ ...l, locked: action.locked }));
    case 'SHOW_ALL':
      return {
        ...state,
        isolatedId: null,
        layers: state.layers.map((l) => ({ ...l, display: { ...l.display, visible: true } })),
      };
    case 'WIPE':
      return { ...initialMultiLayerState, layers: [] };
    default:
      return state;
  }
}

/** Re-exported for the panel's scope effect (case/model-set change → WIPE). */
export { layerScopeKey };
