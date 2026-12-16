// ITEM 10 — camera math (pure, no DOM, no three.js).
//
// Cameras are independent by default: every helper below is a pure function
// of (previous state, intent) and never touches another pane, so a move, zoom,
// projection request or reset on one viewport cannot leak into a sibling.
// Sync is opt-in and lives in sync.ts with an explicit source-of-truth.
//
// Renderer path: ModelViewport owns a PerspectiveCamera per instance (fov 45,
// near 0.01, far 1000 at init, reframed by fit). There is NO orthographic
// camera in the renderer path, so `resolveProjection` documents the fallback:
// an orthographic request resolves to perspective and reports `fellBack` so
// the UI can say so honestly instead of pretending. Perspective is the
// default everywhere. If an orthographic path lands in ModelViewport later,
// flip RENDERER_SUPPORTS_ORTHOGRAPHIC and add carry-over tests.

import type { CameraState, ProjectionKind, Vec3, ViewOrientation } from './types';
import { cloneCameraState } from './types';

/** Canonical view directions — identical values to ModelViewport PRESET_DIRS. */
export const CANONICAL_DIRS: Record<ViewOrientation, readonly [number, number, number]> = {
  iso: [1, 0.7, 1.15],
  front: [0, 0.1, 1.4],
  back: [0, 0.1, -1.4],
  side: [1.4, 0.1, 0],
  left: [-1.4, 0.1, 0],
  right: [1.4, 0.1, 0],
  top: [0, 1.5, 0.001],
  bottom: [0, -1.5, -0.001],
};

export const CANONICAL_ORDER: readonly ViewOrientation[] = [
  'iso',
  'front',
  'back',
  'left',
  'right',
  'side',
  'top',
  'bottom',
];

/** Matches the ModelViewport PerspectiveCamera. */
export const PERSPECTIVE_FOV_DEG = 45;

export const RENDERER_SUPPORTS_ORTHOGRAPHIC = false;

export const ORTHOGRAPHIC_NOTE =
  'Orthographic projection is not available in the current renderer path ' +
  '(ModelViewport owns one PerspectiveCamera per pane); the request falls back ' +
  'to perspective. Reported as mvpProjectionFallback.';

export interface ResolvedProjection {
  projection: ProjectionKind;
  fellBack: boolean;
  note: string | null;
}

export function resolveProjection(requested: ProjectionKind): ResolvedProjection {
  if (requested === 'orthographic' && !RENDERER_SUPPORTS_ORTHOGRAPHIC) {
    return { projection: 'perspective', fellBack: true, note: ORTHOGRAPHIC_NOTE };
  }
  return { projection: requested, fellBack: false, note: null };
}

function toRad(deg: number): number {
  return (deg * Math.PI) / 180;
}

/** Fit distance for a bounding-sphere radius (mirrors ModelViewport frameAll). */
export function fitDistance(radius: number, fovDeg: number = PERSPECTIVE_FOV_DEG, margin: number = 1.35): number {
  const safe = Number.isFinite(radius) && radius > 0 ? radius : 1;
  const fov = Number.isFinite(fovDeg) && fovDeg > 0 && fovDeg < 179 ? fovDeg : PERSPECTIVE_FOV_DEG;
  const m = Number.isFinite(margin) && margin > 0 ? margin : 1.35;
  return (safe / Math.tan(toRad(fov) / 2)) * m;
}

/** Near/far for a bounding-sphere radius (mirrors ModelViewport frameAll). */
export function computeNearFar(radius: number): { near: number; far: number } {
  const safe = Number.isFinite(radius) && radius > 0 ? radius : 1;
  return {
    near: Math.max(safe / 1000, 0.001),
    far: Math.max(safe * 1000, 100),
  };
}

/** Aspect from pane bounds; degenerate bounds fall back to square (never NaN). */
export function aspectFromBounds(width: number, height: number): number {
  if (!Number.isFinite(width) || !Number.isFinite(height) || width <= 0 || height <= 0) return 1;
  return width / height;
}

function normalize(dir: readonly [number, number, number]): Vec3 {
  const len = Math.hypot(dir[0], dir[1], dir[2]);
  if (!Number.isFinite(len) || len < 1e-8) return { x: 1, y: 0.7, z: 1.15 };
  return { x: dir[0] / len, y: dir[1] / len, z: dir[2] / len };
}

/**
 * Frame a model-space bounding sphere from a canonical direction. The
 * distance accounts for the pane aspect in the vertical-fit renderer: wider
 * panes need no extra distance (horizontal FOV only grows), narrower panes
 * keep the sphere fit by the vertical measure — the per-pane ResizeObserver
 * in ModelViewport owns the live aspect; this intent carries the direction.
 */
export function frameCamera(
  center: Vec3,
  radius: number,
  direction: readonly [number, number, number],
  fovDeg: number = PERSPECTIVE_FOV_DEG,
): CameraState {
  const dir = normalize(direction);
  const distance = fitDistance(radius, fovDeg);
  return {
    position: {
      x: center.x + dir.x * distance,
      y: center.y + dir.y * distance,
      z: center.z + dir.z * distance,
    },
    target: { x: center.x, y: center.y, z: center.z },
  };
}

/** Apply a canonical orientation to one pane (isolated: returns a new state). */
export function applyOrientation(
  center: Vec3,
  radius: number,
  orientation: ViewOrientation,
  fovDeg: number = PERSPECTIVE_FOV_DEG,
): CameraState {
  return frameCamera(center, radius, CANONICAL_DIRS[orientation], fovDeg);
}

/** Reset intent: a fresh default pose (caller applies via the pane handle). */
export function resetCameraState(): CameraState {
  return {
    position: { x: 3, y: 2.2, z: 3.5 },
    target: { x: 0, y: 0, z: 0 },
  };
}

export function cameraDistance(state: CameraState): number {
  const dx = state.position.x - state.target.x;
  const dy = state.position.y - state.target.y;
  const dz = state.position.z - state.target.z;
  return Math.hypot(dx, dy, dz);
}

export { cloneCameraState };
