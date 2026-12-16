// ITEM 10 — Multi-Viewport public surface (owner-only directory).
export type { Vec3, ViewportId, ViewportRole, CameraType, ProjectionKind, ViewOrientation, SyncMode, ViewportLayoutKind, CameraState, ViewportSyncConfig, ViewportVisibilityContext, ViewportRenderConfig, ViewportSlot, PaneStatus } from './types';
export { MULTIVIEW_PERSIST_VERSION, DEFAULT_SYNC_MODE, DEFAULT_LAYOUT, defaultCameraState, cloneVec, cloneCameraState } from './types';
export { STABLE_VIEWPORT_IDS, LAYOUT_REGIONS, visibleCount, buildSlots, assignRegions, resolveVisibleIds, bandForWidth, resolveResponsiveLayout, parseLayoutKey, seedCameraForVisible } from './layout';
export type { Band, ResponsiveLayout } from './layout';
export { CANONICAL_DIRS, CANONICAL_ORDER, PERSPECTIVE_FOV_DEG, RENDERER_SUPPORTS_ORTHOGRAPHIC, ORTHOGRAPHIC_NOTE, resolveProjection, fitDistance, computeNearFar, aspectFromBounds, frameCamera, applyOrientation, resetCameraState, cameraDistance } from './cameras';
export type { ResolvedProjection } from './cameras';
export { applySyncMode, SyncGuard, propagateToFollowers } from './sync';
export type { PropagateArgs } from './sync';
export { toNDC, paneAtPoint, ownsPick, routePick, nextFocusId, touchActionFor } from './pointer';
export type { PaneRect, Ndc, NormalizeOptions } from './pointer';
export { MULTIVIEW_STORAGE_VERSION, scopeKey, defaultPersisted, loadMultiViewport, saveMultiViewport } from './persistence';
export type { PersistedPaneCamera, PersistedMultiViewport, ScopeRef, StorageLike, SaveInput } from './persistence';
export { fdiStable, selectionForPane, explodePositionsAllPanes, clipAppliesToPane, renderModeForPane, visibilityForPane, measurementsForPane, creationPaneId, overlayLegendForPane, applyTransformOnce, gizmoPaneId } from './integration';
export type { VecLike, OffsetLike, ClipScope, ConsistentRenderMode } from './integration';
export { makeMultiViewportCopy } from './copy';
export type { MultiViewportCopy } from './copy';
export { MultiViewportWorkspace } from './MultiViewport';
export type { MultiViewportWorkspaceProps } from './MultiViewport';
