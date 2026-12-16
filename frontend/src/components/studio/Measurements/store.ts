// ITEM 07 — measurement session store (pure reducer; no React, no three.js).
//
// Undo decision (documented, no second undo system): pending-point edits are
// LOCAL only (pop last / clear). Completed saves are server records
// (Precision endpoints, archive-instead-of-delete) — this module never owns a
// global undo stack. The host (Studio wiring, STEP C) may push ONE history
// entry per completed/cancelled session from the discrete `COMPLETE`/`CANCEL`
// actions below, matching the Clipping store's per-drag-commit rule. Per-tick
// entries are never produced here.

import type { MeasurementAnchor, MeasureVec3, SavedMeasurement, SupportedKind, ToolSession } from './types';
import { angleDeg, euclidean, polylineLength } from './math';

export interface MeasureSessionState {
  tool: SupportedKind | null;
  session: ToolSession;
  pending: MeasureVec3[];
  /** Snapping hint for the toolbar indicator (vertex / edge / surface / none). */
  snap: 'vertex' | 'edge' | 'surface' | 'none';
  selectedId: string | null;
  filter: string;
  groupFilter: string | null;
}

export const initialMeasureSession: MeasureSessionState = {
  tool: null,
  session: 'idle',
  pending: [],
  snap: 'none',
  selectedId: null,
  filter: '',
  groupFilter: null,
};

export type MeasureSessionAction =
  | { type: 'START_TOOL'; tool: SupportedKind }
  | { type: 'ADD_POINT'; point: MeasureVec3 }
  | { type: 'UNDO_POINT' }
  | { type: 'CLEAR_POINTS' }
  | { type: 'COMPLETE' }
  | { type: 'CANCEL' }
  | { type: 'BEGIN_EDIT'; id: string }
  | { type: 'SET_SNAP'; snap: MeasureSessionState['snap'] }
  | { type: 'SELECT'; id: string | null }
  | { type: 'SET_FILTER'; filter: string }
  | { type: 'SET_GROUP_FILTER'; groupId: string | null };

export function measureSessionReducer(
  state: MeasureSessionState,
  action: MeasureSessionAction,
): MeasureSessionState {
  switch (action.type) {
    case 'START_TOOL':
      return { ...state, tool: action.tool, session: 'selecting', pending: [] };
    case 'ADD_POINT': {
      if (!state.tool || state.session === 'idle' || state.session === 'cancel') return state;
      const limit = state.tool === 'angle' || state.tool === 'section' ? 3 : state.tool === 'polyline' ? 24 : 2;
      if (state.pending.length >= limit) return { ...state, pending: [action.point], session: 'selecting' };
      const pending = [...state.pending, action.point];
      const need = state.tool === 'angle' || state.tool === 'section' ? 3 : 2;
      return { ...state, pending, session: pending.length >= need ? 'preview' : 'selecting' };
    }
    case 'UNDO_POINT': {
      const pending = state.pending.slice(0, -1);
      return { ...state, pending, session: pending.length === 0 ? 'selecting' : state.session };
    }
    case 'CLEAR_POINTS':
      return { ...state, pending: [], session: state.tool ? 'selecting' : 'idle' };
    case 'COMPLETE':
      return state.pending.length === 0 ? state : { ...state, session: 'completing' };
    case 'CANCEL':
      return { ...state, session: 'cancel', pending: [] };
    case 'BEGIN_EDIT':
      return { ...state, session: 'editing', selectedId: action.id };
    case 'SET_SNAP':
      return state.snap === action.snap ? state : { ...state, snap: action.snap };
    case 'SELECT':
      return { ...state, selectedId: action.id };
    case 'SET_FILTER':
      return { ...state, filter: action.filter };
    case 'SET_GROUP_FILTER':
      return { ...state, groupFilter: action.groupId };
    default:
      return state;
  }
}

/** Live preview value for the toolbar/labels (null = not enough points yet).
 *  Polyline needs ≥ 2; angle needs 3 non-degenerate; distance needs 2. */
export function previewValue(tool: SupportedKind | null, pending: MeasureVec3[]): number | null {
  if (!tool) return null;
  if (tool === 'distance' && pending.length >= 2) return euclidean(pending[0], pending[1]);
  if (tool === 'polyline' && pending.length >= 2) return polylineLength(pending);
  if (tool === 'angle' && pending.length >= 3) return angleDeg(pending[0], pending[1], pending[2]);
  return null;
}

/** Filter + group a saved list for the management panel (pure). */
export function filterMeasurements(
  list: SavedMeasurement[],
  filter: string,
  groupId: string | null,
): SavedMeasurement[] {
  const q = filter.trim().toLocaleLowerCase();
  return list.filter((m) => {
    if (groupId && m.groupId !== groupId) return false;
    if (!q) return true;
    return m.label.toLocaleLowerCase().includes(q) || m.kind.includes(q);
  });
}

/** Scope key: measurements reset when the case-asset scope changes. */
export function measureScopeKey(caseId: string | null, assetId: string | null): string {
  return `${caseId ?? 'local'}:${assetId ?? 'none'}`;
}

/** Staleness gate: no barycentric/UV remap exists, so ANY geometry-version
 *  mismatch marks the record stale — never silently moved. */
export function isStaleRecord(record: { geometryVersion: string }, currentGeometryVersion: string): boolean {
  return record.geometryVersion !== currentGeometryVersion;
}

export type { MeasurementAnchor };
