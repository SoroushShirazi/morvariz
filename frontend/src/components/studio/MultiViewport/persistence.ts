// ITEM 10 — persistence (pure except for the injected storage).
//
// What is persisted (per user/case/session, browser-local like the Studio
// prefs at `dl.studio.prefs.v1`): layout kind, active viewport, sync mode and
// per-viewport camera pose + projection. That is the whole payload — plain
// numbers and strings with a version tag. Pointer state, buffers, geometries,
// materials andTransient handles are NEVER persisted (they are not even
// accepted by the schema).
//
// No backend is used: browser-local is sufficient (view arrangement is a
// device preference, not case data), so no additive endpoint, auth, tenant
// or concurrency surface was introduced. Versioning: unknown `version`
// values and corrupt JSON resolve to safe defaults instead of throwing.

import type { CameraState, ProjectionKind, SyncMode, ViewportId, ViewportLayoutKind } from './types';

export const MULTIVIEW_STORAGE_VERSION = 1 as const;

export interface PersistedPaneCamera {
  position: { x: number; y: number; z: number };
  target: { x: number; y: number; z: number };
  projection: ProjectionKind;
}

export interface PersistedMultiViewport {
  version: typeof MULTIVIEW_STORAGE_VERSION;
  layout: ViewportLayoutKind;
  activeViewportId: ViewportId;
  syncMode: SyncMode;
  cameras: Record<ViewportId, PersistedPaneCamera>;
  savedAtUtc: string;
}

export interface ScopeRef {
  userId?: string | null;
  caseId?: string | null;
  sessionId?: string | null;
}

function seg(value: string | null | undefined): string {
  const clean = (value ?? '').trim();
  return clean === '' ? 'shared' : clean.replace(/[^\w\-.]+/g, '-').slice(0, 80);
}

/** Stable scope key: `dl.multiview.v1.u:<user>.c:<case>.s:<session>`. */
export function scopeKey(scope: ScopeRef): string {
  return `dl.multiview.v1.u:${seg(scope.userId)}.c:${seg(scope.caseId)}.s:${seg(scope.sessionId)}`;
}

export interface StorageLike {
  getItem(key: string): string | null;
  setItem(key: string, value: string): void;
}

export function defaultPersisted(): PersistedMultiViewport {
  return {
    version: MULTIVIEW_STORAGE_VERSION,
    layout: 'single',
    activeViewportId: 'vp-1',
    syncMode: 'off',
    cameras: {},
    savedAtUtc: new Date(0).toISOString(),
  };
}

function isCameraState(value: unknown): value is CameraState {
  if (typeof value !== 'object' || value === null) return false;
  const v = value as Record<string, unknown>;
  const point = (p: unknown): boolean =>
    typeof p === 'object' && p !== null &&
    ['x', 'y', 'z'].every((k) => typeof (p as Record<string, unknown>)[k] === 'number');
  return point(v.position) && point(v.target);
}

/** Load with safe defaults: missing/corrupt/versioned-out data → null. */
export function loadMultiViewport(storage: StorageLike, scope: ScopeRef): PersistedMultiViewport | null {
  let raw: string | null = null;
  try {
    raw = storage.getItem(scopeKey(scope));
  } catch {
    return null;
  }
  if (raw === null || raw === '') return null;
  let parsed: unknown;
  try {
    parsed = JSON.parse(raw);
  } catch {
    return null;
  }
  if (typeof parsed !== 'object' || parsed === null) return null;
  const p = parsed as Record<string, unknown>;
  if (p.version !== MULTIVIEW_STORAGE_VERSION) return null;
  if (p.layout !== 'single' && p.layout !== 'dual-h' && p.layout !== 'dual-v' && p.layout !== 'quad') return null;
  if (p.syncMode !== 'off' && p.syncMode !== 'orientation' && p.syncMode !== 'target' && p.syncMode !== 'zoom' && p.syncMode !== 'full') {
    return null;
  }
  if (typeof p.activeViewportId !== 'string' || p.activeViewportId === '') return null;
  const cameras: Record<ViewportId, PersistedPaneCamera> = {};
  if (typeof p.cameras === 'object' && p.cameras !== null) {
    for (const [id, cam] of Object.entries(p.cameras as Record<string, unknown>)) {
      if (typeof id !== 'string' || id === '' || !isCameraState(cam)) continue;
      const c = cam as CameraState;
      const proj = (cam as { projection?: unknown }).projection;
      cameras[id] = {
        position: { x: c.position.x, y: c.position.y, z: c.position.z },
        target: { x: c.target.x, y: c.target.y, z: c.target.z },
        projection: proj === 'orthographic' || proj === 'perspective' ? proj : 'perspective',
      };
    }
  }
  return {
    version: MULTIVIEW_STORAGE_VERSION,
    layout: p.layout as PersistedMultiViewport['layout'],
    activeViewportId: p.activeViewportId as string,
    syncMode: p.syncMode as SyncMode,
    cameras,
    savedAtUtc: typeof p.savedAtUtc === 'string' ? p.savedAtUtc : new Date(0).toISOString(),
  };
}

export interface SaveInput {
  layout: ViewportLayoutKind;
  activeViewportId: ViewportId;
  syncMode: SyncMode;
  cameras: Record<ViewportId, { state: CameraState | null; projection: ProjectionKind }>;
}

/** Save layout/camera/sync only. Never throws (quota/denied → no-op). */
export function saveMultiViewport(storage: StorageLike, scope: ScopeRef, input: SaveInput): void {
  const cameras: Record<ViewportId, PersistedPaneCamera> = {};
  for (const [id, entry] of Object.entries(input.cameras)) {
    if (!entry.state) continue;
    cameras[id] = {
      position: { ...entry.state.position },
      target: { ...entry.state.target },
      projection: entry.projection,
    };
  }
  const payload: PersistedMultiViewport = {
    version: MULTIVIEW_STORAGE_VERSION,
    layout: input.layout,
    activeViewportId: input.activeViewportId,
    syncMode: input.syncMode,
    cameras,
    savedAtUtc: new Date().toISOString(),
  };
  try {
    storage.setItem(scopeKey(scope), JSON.stringify(payload));
  } catch {
    // Storage full or unavailable: arrangement simply does not persist.
  }
}
