// ITEM 10 — integration adapters for workspace items 02–09 (pure).
//
// The multi-viewport never owns domain state. It projects the SAME
// workspace objects into every pane and routes creation/intent through the
// ACTIVE pane only. Every helper below is referentially transparent over
// shared references: overlays/measurements keep their object identity across
// panes (values unchanged, rendered per pane), exploded offsets are one
// object applied to all panes, and transforms commit once with the gizmo
// living in the active pane.

export interface VecLike {
  x: number;
  y: number;
  z: number;
}

export interface OffsetLike extends VecLike {
  [axis: string]: number;
}

/** 02 — selection: FDI tooth codes pass through verbatim, never remapped per pane. */
export function fdiStable(tooth: string | null | undefined): string | null {
  if (typeof tooth !== 'string') return null;
  const clean = tooth.trim();
  return clean === '' ? null : clean;
}

/** 02 — a pane shows the workspace selection only when the model is visible there. */
export function selectionForPane(
  selectedModelId: string | null,
  paneVisibleModelIds: readonly string[] | null,
): string | null {
  if (!selectedModelId) return null;
  if (paneVisibleModelIds === null) return selectedModelId;
  return paneVisibleModelIds.includes(selectedModelId) ? selectedModelId : null;
}

/**
 * 03 — exploded view: ONE offsets record applied to every pane. Models keep
 * their references unless their position actually moves (compare panes and
 * memo identity stay stable); same offsets object → same result in all panes.
 */
export function explodePositionsAllPanes<T extends { id: string; position: VecLike }>(
  models: readonly T[],
  offsets: Readonly<Record<string, OffsetLike>>,
): T[] {
  let changed = false;
  const next = models.map((m) => {
    const off = offsets[m.id];
    if (!off) return m;
    changed = true;
    return { ...m, position: { x: m.position.x + (off.x ?? 0), y: m.position.y + (off.y ?? 0), z: m.position.z + (off.z ?? 0) } };
  });
  return changed ? next : (models as T[]);
}

/** 04 — clip: the existing clip engine planes are shared; scope says where. */
export type ClipScope = 'all-panes' | string;

export function clipAppliesToPane(scope: ClipScope, paneId: string): boolean {
  return scope === 'all-panes' || scope === paneId;
}

/** 05 — render modes stay consistent: unknown pane requests fall back to solid. */
export type ConsistentRenderMode = 'solid' | 'wireframe' | 'points' | 'normals' | 'density';

export function renderModeForPane(requested: string | null | undefined): ConsistentRenderMode {
  return requested === 'solid' ||
    requested === 'wireframe' ||
    requested === 'points' ||
    requested === 'normals' ||
    requested === 'density'
    ? requested
    : 'solid';
}

/** 06 — layer visibility policy per pane (workspace flag AND pane filter). */
export function visibilityForPane(
  modelVisible: boolean,
  layerVisible: boolean,
  paneVisibleModelIds: readonly string[] | null,
  modelId: string,
): boolean {
  if (!modelVisible || !layerVisible) return false;
  if (paneVisibleModelIds === null) return true;
  return paneVisibleModelIds.includes(modelId);
}

/**
 * 07 — measurements render per pane from the SAME segment objects (values
 * unchanged: identity preserved, never recomputed per pane). Creation is
 * routed through the active pane's camera.
 */
export function measurementsForPane<T extends { id: string }>(
  segments: readonly T[],
  paneVisibleModelIds: readonly string[] | null,
  annotationsVisible: boolean,
  ownerModelId: string | null,
): readonly T[] {
  if (!annotationsVisible) return [];
  if (paneVisibleModelIds === null) return segments;
  if (ownerModelId !== null && !paneVisibleModelIds.includes(ownerModelId)) return [];
  return segments;
}

/** 07 — measurement creation always uses the active viewport's camera. */
export function creationPaneId(activeViewportId: string): string {
  return activeViewportId;
}

/** 08 — each pane renders only its own overlay legend (no wrong-pane legends). */
export function overlayLegendForPane(
  legends: Readonly<Record<string, readonly string[]>>,
  paneId: string,
): readonly string[] {
  return legends[paneId] ?? [];
}

/**
 * 09 — transforms apply ONCE: the first commit for a (model, nonce) pair
 * wins; replays (e.g. a second pane echoing the same intent) are no-ops.
 * The gizmo lives in the active pane only.
 */
export function applyTransformOnce(
  applied: ReadonlySet<string>,
  modelId: string,
  nonce: string,
): { key: string; fresh: boolean } {
  const key = `${modelId}::${nonce}`;
  return { key, fresh: !applied.has(key) };
}

export function gizmoPaneId(activeViewportId: string, gizmoModelId: string | null): string | null {
  return gizmoModelId === null ? null : activeViewportId;
}
