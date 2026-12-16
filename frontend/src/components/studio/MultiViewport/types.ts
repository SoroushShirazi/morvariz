// ITEM 10 — Multi-Viewport shared types (STEP B/C+D).
//
// Stable viewportId model: panes are keyed by viewportId everywhere (state,
// persistence, sync, picking). Positional slots (index-keyed panes) are
// FORBIDDEN: switching layout never reassigns identity, so camera state,
// sync source-of-truth and picking ownership survive layout changes.
//
// Rendering contract (STEP A evidence): the workspace composes one
// ModelViewport per visible pane. The SAME geometry object is passed to every
// pane (shared buffers, per-pane materials/programs owned by each
// ModelViewport instance). Per-pane disposal in ModelViewport never disposes
// parsed buffers — they belong to the caller — so tearing down one pane can
// never kill a shared buffer. No second scene ownership is introduced here:
// each ModelViewport owns its renderer/scene; this module only routes shared
// model references, camera intents and picks.

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export type ViewportId = string;

export type ViewportRole = 'primary' | 'secondary' | 'compare' | 'detail';

export type CameraType = 'perspective' | 'orthographic';

export type ProjectionKind = 'perspective' | 'orthographic';

export type ViewOrientation =
  | 'iso'
  | 'front'
  | 'back'
  | 'left'
  | 'right'
  | 'top'
  | 'bottom'
  | 'side';

/** Explicit camera-sync contract (default: independent). */
export type SyncMode = 'off' | 'orientation' | 'target' | 'zoom' | 'full';

export type ViewportLayoutKind = 'single' | 'dual-h' | 'dual-v' | 'quad';

export interface CameraState {
  position: Vec3;
  target: Vec3;
}

export interface ViewportSyncConfig {
  mode: SyncMode;
}

export interface ViewportVisibilityContext {
  /** null = every model; otherwise the allow-list for this pane. */
  visibleModelIds: string[] | null;
  annotationsVisible: boolean;
}

export interface ViewportRenderConfig {
  showGrid: boolean;
  showAxes: boolean;
}

export interface ViewportSlot {
  viewportId: ViewportId;
  role: ViewportRole;
  displayName: string;
  cameraType: CameraType;
  /** null = renderer default (ModelViewport initial pose); set on first intent. */
  cameraState: CameraState | null;
  projection: ProjectionKind;
  layoutRegion: string;
  visibilityContext: ViewportVisibilityContext;
  interactionEnabled: boolean;
  isActive: boolean;
  syncConfig: ViewportSyncConfig;
  renderConfig: ViewportRenderConfig;
  ordering: number;
}

/** Five workspace/pane states (DESIGN.md §5). */
export type PaneStatus = 'loading' | 'empty' | 'error' | 'permission' | 'success';

export const MULTIVIEW_PERSIST_VERSION = 1;

export const DEFAULT_SYNC_MODE: SyncMode = 'off';

export const DEFAULT_LAYOUT: ViewportLayoutKind = 'single';

/** Matches the ModelViewport initial camera pose (single source of intent). */
export function defaultCameraState(): CameraState {
  return {
    position: { x: 3, y: 2.2, z: 3.5 },
    target: { x: 0, y: 0, z: 0 },
  };
}

export function cloneVec(v: Vec3): Vec3 {
  return { x: v.x, y: v.y, z: v.z };
}

export function cloneCameraState(s: CameraState): CameraState {
  return { position: cloneVec(s.position), target: cloneVec(s.target) };
}
