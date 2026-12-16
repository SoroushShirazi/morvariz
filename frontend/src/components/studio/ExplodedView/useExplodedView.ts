// Exploded View hook: the one store wired to animation + bounds cache.
//
// Responsibilities (state transitions stay in store.ts):
//   * enter/exit easing (240ms ease-out; immediate under reduced motion),
//   * bounds cache with invalidation on model change,
//   * scope wipe for case/model switches (Studio §3.1 wipe rule),
//   * Item02 selection mirror (deselect never corrupts transforms).
//
// Non-ownership (never touched here): renderer, camera, materials, overlays.
// The parent maps `positions` into its ViewportModel list (see
// integration.ts), keeps guide/label objects as children of their meshes,
// and calls `ViewportHandle.renderOnce` — via its own effect — after every
// offsets change.

import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react';
import { useReducedMotion } from 'motion/react';
import type { ExplodeAxis, ExplodeVec3, ExplodeStrategy, ModelBounds } from './types';
import { boundsCacheKey, computeExplodeOffsets } from './layout';
import { applyOffsetsToSnapshots, takeTransformSnapshots } from './snapshots';
import type { SnapshotSource } from './snapshots';
import { explodedViewReducer, initialExplodedViewState } from './store';
import type { ExplodedViewState } from './types';

const ENTER_EXIT_MS = 240;

function easeOutCubic(t: number): number {
  return 1 - Math.pow(1 - t, 3);
}

export interface UseExplodedView {
  state: ExplodedViewState;
  /** Absolute offset vectors (unit layout × amount × ease), keyed by model id. */
  offsets: Record<string, ExplodeVec3>;
  /** Full exploded positions (snapshot base + offset), keyed by model id. */
  positions: Record<string, ExplodeVec3>;
  enter: (bounds: ModelBounds[], models: SnapshotSource[], activeModelId: string | null) => void;
  exit: () => void;
  resetDefaults: () => void;
  setAmount: (amount: number) => void;
  setStrategy: (strategy: ExplodeStrategy) => void;
  setDirection: (direction: ExplodeAxis) => void;
  /** Item02 sync: mirrors selection; deselect (null) keeps all transforms. */
  syncSelection: (selected: string | null) => void;
  /** Temporary solo; refused for ids outside `eligibleIds` (locked models). */
  toggleIsolate: (id: string, eligibleIds: string[]) => void;
  setLabels: (on: boolean) => void;
  setGuides: (on: boolean) => void;
  /** Refresh the cached bounds (e.g. after a reload); recomputes layout. */
  updateBounds: (bounds: ModelBounds[]) => void;
  invalidateBounds: () => void;
  /** Case/model switch: full wipe when the scope key changes. */
  resetForScope: (scopeKey: string) => void;
}

export function useExplodedView(): UseExplodedView {
  const [state, dispatch] = useReducer(explodedViewReducer, initialExplodedViewState);
  const reduceMotion = useReducedMotion();
  const [ease, setEase] = useState(1);
  const [boundsVersion, setBoundsVersion] = useState(0);
  const boundsRef = useRef<{ key: string; list: ModelBounds[] } | null>(null);
  const rafRef = useRef(0);
  const scopeRef = useRef<string | null>(null);
  const easeRef = useRef(1);
  easeRef.current = ease;

  const stopAnim = useCallback(() => {
    if (rafRef.current) {
      cancelAnimationFrame(rafRef.current);
      rafRef.current = 0;
    }
  }, []);

  useEffect(() => stopAnim, [stopAnim]);

  const runEase = useCallback(
    (from: number, to: number, done: () => void) => {
      stopAnim();
      if (reduceMotion) {
        setEase(to);
        done();
        return;
      }
      dispatch({ type: 'SET_ANIMATING', animating: true });
      const start = performance.now();
      const tick = (now: number) => {
        const t = Math.min(1, (now - start) / ENTER_EXIT_MS);
        setEase(from + (to - from) * easeOutCubic(t));
        if (t < 1) {
          rafRef.current = requestAnimationFrame(tick);
        } else {
          rafRef.current = 0;
          dispatch({ type: 'SET_ANIMATING', animating: false });
          done();
        }
      };
      rafRef.current = requestAnimationFrame(tick);
    },
    [reduceMotion, stopAnim],
  );

  const setBoundsCache = useCallback((bounds: ModelBounds[]) => {
    const key = boundsCacheKey(bounds);
    if (boundsRef.current?.key !== key) {
      boundsRef.current = { key, list: [...bounds] };
      setBoundsVersion((v) => v + 1);
    }
  }, []);

  // Unit layout (amount = 1, ease = 1): recomputed only when the cached bounds,
  // strategy or direction change. Displayed offsets scale it afterwards, so a
  // slider drag never re-runs the layout math.
  const unitTargets = useMemo(() => {
    void boundsVersion;
    const list = boundsRef.current?.list ?? [];
    if (state.mode === 'off' || list.length === 0) return {};
    return computeExplodeOffsets(list, { strategy: state.strategy, direction: state.direction, amount: 1 });
    // boundsVersion keys the ref read; boundsRef itself is stable.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [boundsVersion, state.mode, state.strategy, state.direction]);

  const offsets = useMemo(() => {
    if (state.mode === 'off') return {};
    const k = state.amount * ease;
    const out: Record<string, ExplodeVec3> = {};
    for (const [id, v] of Object.entries(unitTargets)) {
      out[id] = { x: v.x * k, y: v.y * k, z: v.z * k };
    }
    return out;
  }, [state.mode, state.amount, ease, unitTargets]);

  const positions = useMemo(
    () => (state.mode === 'off' ? {} : applyOffsetsToSnapshots(state.snapshots, offsets)),
    [state.mode, state.snapshots, offsets],
  );

  const enter = useCallback(
    (bounds: ModelBounds[], models: SnapshotSource[], activeModelId: string | null) => {
      stopAnim();
      // Snapshots come from the models passed in (never from stale state), so
      // offsets always derive from exact pre-entry originals.
      setBoundsCache(bounds);
      dispatch({ type: 'ENTER', activeModelId, snapshots: takeTransformSnapshots(models) });
      setEase(0);
      runEase(0, 1, () => undefined);
    },
    [runEase, setBoundsCache, stopAnim],
  );

  const exit = useCallback(() => {
    runEase(easeRef.current, 0, () => {
      dispatch({ type: 'EXIT' });
      setEase(1);
    });
  }, [runEase]);

  const resetDefaults = useCallback(() => dispatch({ type: 'RESET_DEFAULTS' }), []);
  const setAmount = useCallback((amount: number) => dispatch({ type: 'SET_AMOUNT', amount }), []);
  const setStrategy = useCallback(
    (strategy: ExplodeStrategy) => dispatch({ type: 'SET_STRATEGY', strategy }),
    [],
  );
  const setDirection = useCallback(
    (direction: ExplodeAxis) => dispatch({ type: 'SET_DIRECTION', direction }),
    [],
  );
  const syncSelection = useCallback(
    (selected: string | null) => dispatch({ type: 'SYNC_SELECTION', selected }),
    [],
  );
  const toggleIsolate = useCallback(
    (id: string, eligibleIds: string[]) => dispatch({ type: 'TOGGLE_ISOLATE', id, eligibleIds }),
    [],
  );

  const setLabels = useCallback((on: boolean) => dispatch({ type: 'SET_LABELS', labels: on }), []);
  const setGuides = useCallback((on: boolean) => dispatch({ type: 'SET_GUIDES', guides: on }), []);

  const updateBounds = useCallback(
    (bounds: ModelBounds[]) => setBoundsCache(bounds),
    [setBoundsCache],
  );
  const invalidateBounds = useCallback(() => {
    boundsRef.current = null;
    setBoundsVersion((v) => v + 1);
  }, []);

  const resetForScope = useCallback(
    (scopeKey: string) => {
      if (scopeRef.current === scopeKey) return;
      scopeRef.current = scopeKey;
      stopAnim();
      boundsRef.current = null;
      setEase(1);
      dispatch({ type: 'WIPE' });
    },
    [stopAnim],
  );

  return {
    state,
    offsets,
    positions,
    enter,
    exit,
    resetDefaults,
    setAmount,
    setStrategy,
    setDirection,
    syncSelection,
    toggleIsolate,
    setLabels,
    setGuides,
    updateBounds,
    invalidateBounds,
    resetForScope,
  };
}
