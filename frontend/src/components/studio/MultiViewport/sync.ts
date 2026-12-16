// ITEM 10 — camera sync engine (pure, no DOM, no three.js).
//
// Sync modes are explicit; default is 'off' (cameras independent). When a
// mode is on, the pane that the user drives is the source-of-truth for that
// gesture and followers are derived from it — the source state object is
// never mutated. Loop guard: the workspace holds one SyncGuard (same pattern
// as ModelComparison's `syncing` ref). A follower echo that arrives while a
// propagation is open is refused, so two synced panes can never ping-pong.
//
// Mode semantics (all preserve the follower's identity unless stated):
//   off         — follower untouched (same reference returned).
//   full        — follower becomes the source pose.
//   target      — follower translates so its target equals the source target
//                 (orientation + zoom preserved).
//   orientation — follower keeps its own target and distance, adopts the
//                 source view direction.
//   zoom        — follower keeps its own target and direction, adopts the
//                 source distance.

import type { CameraState, SyncMode, ViewportId } from './types';
import { cloneCameraState, cloneVec } from './types';
import type { Vec3 } from './types';

const FALLBACK_DIR: Vec3 = { x: 1, y: 0.7, z: 1.15 };

function sub(a: Vec3, b: Vec3): Vec3 {
  return { x: a.x - b.x, y: a.y - b.y, z: a.z - b.z };
}

function length(v: Vec3): number {
  return Math.hypot(v.x, v.y, v.z);
}

function directionOf(state: CameraState): Vec3 {
  const d = sub(state.position, state.target);
  const len = length(d);
  if (!Number.isFinite(len) || len < 1e-8) {
    const fallbackLen = length(FALLBACK_DIR);
    return { x: FALLBACK_DIR.x / fallbackLen, y: FALLBACK_DIR.y / fallbackLen, z: FALLBACK_DIR.z / fallbackLen };
  }
  return { x: d.x / len, y: d.y / len, z: d.z / len };
}

export function applySyncMode(source: CameraState, follower: CameraState, mode: SyncMode): CameraState {
  if (mode === 'off') return follower;
  if (mode === 'full') return cloneCameraState(source);
  if (mode === 'target') {
    const delta = sub(source.target, follower.target);
    return {
      position: {
        x: follower.position.x + delta.x,
        y: follower.position.y + delta.y,
        z: follower.position.z + delta.z,
      },
      target: cloneVec(source.target),
    };
  }
  if (mode === 'orientation') {
    const dir = directionOf(source);
    const dist = length(sub(follower.position, follower.target));
    const safe = Number.isFinite(dist) && dist > 1e-8 ? dist : 1;
    return {
      position: {
        x: follower.target.x + dir.x * safe,
        y: follower.target.y + dir.y * safe,
        z: follower.target.z + dir.z * safe,
      },
      target: cloneVec(follower.target),
    };
  }
  // mode === 'zoom'
  const dir = directionOf(follower);
  const dist = length(sub(source.position, source.target));
  const safe = Number.isFinite(dist) && dist > 1e-8 ? dist : 1;
  return {
    position: {
      x: follower.target.x + dir.x * safe,
      y: follower.target.y + dir.y * safe,
      z: follower.target.z + dir.z * safe,
    },
    target: cloneVec(follower.target),
  };
}

/**
 * Single-flight loop guard. `begin` returns false while a propagation is
 * open (the echo must be dropped); every accepted `begin` needs a matching
 * `end`. Mirrors the ModelComparison syncing-ref discipline as a testable
 * unit so the workspace stays a thin wiring layer.
 */
export class SyncGuard {
  private activeSource: ViewportId | null = null;

  begin(sourceId: ViewportId): boolean {
    if (this.activeSource !== null) return false;
    this.activeSource = sourceId;
    return true;
  }

  end(sourceId: ViewportId): void {
    if (this.activeSource === sourceId) this.activeSource = null;
  }

  get syncing(): boolean {
    return this.activeSource !== null;
  }
}

export interface PropagateArgs {
  states: Record<ViewportId, CameraState>;
  sourceId: ViewportId;
  mode: SyncMode;
}

/**
 * Derive follower states from the source-of-truth. The source entry keeps
 * its reference (never rewritten); 'off' or an unknown source returns the
 * input record untouched (same identity, so callers can skip re-render).
 */
export function propagateToFollowers({ states, sourceId, mode }: PropagateArgs): Record<ViewportId, CameraState> {
  const source = states[sourceId];
  if (mode === 'off' || !source) return states;
  let changed = false;
  const next: Record<ViewportId, CameraState> = { ...states };
  for (const id of Object.keys(states)) {
    if (id === sourceId) continue;
    next[id] = applySyncMode(source, states[id], mode);
    changed = true;
  }
  return changed ? next : states;
}
