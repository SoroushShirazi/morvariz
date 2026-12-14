// ITEM 08 — surface-analysis session store (pure reducer + chunked runner).
//
// Run/cancel/progress contract:
//   * progress is REAL: the host reports processed/total face counts from its
//     chunked loop (chunkedLoop below). When the total is unknown (server
//     fallback), the session is indeterminate — the panel shows the rail,
//     never a fake percentage.
//   * cancel is cooperative: the host checks the AbortSignal between chunks;
//     the store only records the outcome.
//   * pending region edits are LOCAL only (region face sets live in the host
//     until a run starts). Completed runs are client working-set records
//     (analysis-only — no server write, see integration.ts).

import type { HeatNormalization, SurfaceConfig, SurfaceMetricKind } from './types';
import { DEFAULT_SURFACE_CONFIG } from './types';

export type SurfaceRunStatus = 'idle' | 'running' | 'done' | 'error' | 'cancelled';

export interface SurfaceProgress {
  processed: number;
  total: number | null;
}

export interface SurfaceSessionState {
  /** Selected metric kinds for the next run (empty = integrity only). */
  metrics: SurfaceMetricKind[];
  /** Selected region id (null = entire mesh). */
  regionId: string | null;
  status: SurfaceRunStatus;
  /** Real progress (null = not started / indeterminate server path). */
  progress: SurfaceProgress | null;
  /** True when the total is unknown (indeterminate rail, never fake %). */
  indeterminate: boolean;
  /** True when the geometry version moved on since the last run. */
  stale: boolean;
  config: SurfaceConfig;
  error: unknown;
}

export const initialSurfaceSession: SurfaceSessionState = {
  metrics: [],
  regionId: null,
  status: 'idle',
  progress: null,
  indeterminate: false,
  stale: false,
  config: DEFAULT_SURFACE_CONFIG,
  error: null,
};

export type SurfaceSessionAction =
  | { type: 'TOGGLE_METRIC'; metric: SurfaceMetricKind }
  | { type: 'SET_METRICS'; metrics: SurfaceMetricKind[] }
  | { type: 'SET_REGION'; regionId: string | null }
  | { type: 'SET_THRESHOLD'; thresholdDeg: number }
  | { type: 'SET_NORMALIZATION'; normalization: HeatNormalization }
  | { type: 'SET_PROJECTED'; show: boolean }
  | { type: 'BEGIN_RUN'; indeterminate: boolean }
  | { type: 'PROGRESS'; processed: number; total: number | null }
  | { type: 'COMPLETE' }
  | { type: 'FAIL'; error: unknown }
  | { type: 'CANCEL' }
  | { type: 'MARK_STALE' }
  | { type: 'RESET' };

export function surfaceSessionReducer(
  state: SurfaceSessionState,
  action: SurfaceSessionAction,
): SurfaceSessionState {
  switch (action.type) {
    case 'TOGGLE_METRIC':
      return {
        ...state,
        metrics: state.metrics.includes(action.metric)
          ? state.metrics.filter((m) => m !== action.metric)
          : [...state.metrics, action.metric],
      };
    case 'SET_METRICS':
      return { ...state, metrics: [...action.metrics] };
    case 'SET_REGION':
      return { ...state, regionId: action.regionId };
    case 'SET_THRESHOLD': {
      const thresholdDeg = Math.min(90, Math.max(1, action.thresholdDeg));
      return { ...state, config: { ...state.config, normalThresholdDeg: thresholdDeg } };
    }
    case 'SET_NORMALIZATION':
      return { ...state, config: { ...state.config, normalization: action.normalization } };
    case 'SET_PROJECTED':
      return { ...state, config: { ...state.config, showProjected: action.show } };
    case 'BEGIN_RUN':
      return { ...state, status: 'running', progress: null, indeterminate: action.indeterminate, error: null, stale: false };
    case 'PROGRESS':
      return { ...state, progress: { processed: action.processed, total: action.total } };
    case 'COMPLETE':
      return { ...state, status: 'done', indeterminate: false };
    case 'FAIL':
      return { ...state, status: 'error', error: action.error, indeterminate: false };
    case 'CANCEL':
      return { ...state, status: 'cancelled', progress: null, indeterminate: false };
    case 'MARK_STALE':
      return { ...state, stale: true };
    case 'RESET':
      return { ...initialSurfaceSession, config: state.config };
    default:
      return state;
  }
}

/**
 * Cooperative chunked loop for hosts: yields between chunks so cancel and
 * progress stay live. Returns `done` or `cancelled` — never throws for
 * cancellation. Progress callbacks carry real processed/total counts.
 */
export async function chunkedLoop(
  total: number,
  chunkSize: number,
  signal: AbortSignal,
  onChunk: (processed: number) => void,
): Promise<'done' | 'cancelled'> {
  let processed = 0;
  const step = Math.max(1, Math.floor(chunkSize));
  while (processed < total) {
    if (signal.aborted) return 'cancelled';
    processed = Math.min(total, processed + step);
    onChunk(processed);
    await Promise.resolve();
  }
  return signal.aborted ? 'cancelled' : 'done';
}

/** Scope key: the session resets when the mesh or its version changes. */
export function surfaceSessionScope(meshId: string | null, geometryVersion: string | null): string {
  return `${meshId ?? 'none'}@${geometryVersion ?? 'none'}`;
}
