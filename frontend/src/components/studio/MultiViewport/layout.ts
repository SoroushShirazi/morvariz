// ITEM 10 — deterministic layout presets (pure, no DOM, no three.js).
//
// Layouts are serializable strings ('single' | 'dual-h' | 'dual-v' | 'quad').
// Four stable viewport identities (vp-1..vp-4) always exist; a layout only
// decides which subset is VISIBLE. Switching layouts never renames, reorders
// or drops a viewportId, so camera state and sync ownership keyed by id
// survive every switch (positional slots are forbidden).
//
// Arrangement contract:
//   single  — one pane (the active viewport) + fast-switch rail.
//   dual-h  — two panes side by side in a row (logical start/end, RTL-safe).
//   dual-v  — two panes stacked in a column (top/bottom).
//   quad    — 2×2 grid.
// Region names are logical (start/end), never physical left/right, so RTL
// mirrors automatically and coordinates are never mirrored.

import type { ViewportLayoutKind, ViewportSlot } from './types';
import { DEFAULT_SYNC_MODE, defaultCameraState } from './types';

export const STABLE_VIEWPORT_IDS = ['vp-1', 'vp-2', 'vp-3', 'vp-4'] as const;

export const LAYOUT_REGIONS: Record<ViewportLayoutKind, readonly string[]> = {
  single: ['full'],
  'dual-h': ['start', 'end'],
  'dual-v': ['top', 'bottom'],
  quad: ['start-top', 'end-top', 'start-bottom', 'end-bottom'],
};

export function visibleCount(kind: ViewportLayoutKind): number {
  return LAYOUT_REGIONS[kind].length === 4 ? 4 : LAYOUT_REGIONS[kind].length === 2 ? 2 : 1;
}

function displayNameFor(index: number): string {
  return `Viewport ${index + 1}`;
}

/** Build the four stable slots once (ids never change for the workspace). */
export function buildSlots(): ViewportSlot[] {
  return STABLE_VIEWPORT_IDS.map((viewportId, index) => ({
    viewportId,
    role: index === 0 ? 'primary' : 'secondary',
    displayName: displayNameFor(index),
    cameraType: 'perspective',
    cameraState: null,
    projection: 'perspective',
    layoutRegion: 'full',
    visibilityContext: { visibleModelIds: null, annotationsVisible: true },
    interactionEnabled: index === 0,
    isActive: index === 0,
    syncConfig: { mode: DEFAULT_SYNC_MODE },
    renderConfig: { showGrid: true, showAxes: false },
    ordering: index,
  }));
}

/**
 * Assign layout regions to the stable slots. The assignment walks slots in
 * `ordering` order, so it is deterministic; camera state and every other
 * field travel with the viewportId untouched.
 */
export function assignRegions(slots: ViewportSlot[], kind: ViewportLayoutKind): ViewportSlot[] {
  const regions = LAYOUT_REGIONS[kind];
  return slots.map((slot) => ({
    ...slot,
    layoutRegion: regions[slot.ordering % regions.length],
  }));
}

function orderedIds(slots: ViewportSlot[]): string[] {
  return [...slots].sort((a, b) => a.ordering - b.ordering).map((s) => s.viewportId);
}

/**
 * Which viewportIds are visible. Always includes the active viewport (single
 * layout shows exactly it); otherwise the first K in ordering order, with the
 * active viewport pinned in. Deterministic and serializable.
 */
export function resolveVisibleIds(
  slots: ViewportSlot[],
  kind: ViewportLayoutKind,
  activeViewportId: string,
): string[] {
  const ids = orderedIds(slots);
  const k = visibleCount(kind);
  if (k >= ids.length) return ids;
  if (k === 1) {
    return ids.includes(activeViewportId) ? [activeViewportId] : [ids[0]];
  }
  const head = ids.slice(0, k);
  if (head.includes(activeViewportId)) return head;
  return [ids[0], activeViewportId].slice(0, k);
}

/** Narrow/tablet/desktop bands (match --breakpoint-sm/md: 40rem/48rem). */
export type Band = 'narrow' | 'tablet' | 'desktop';

export function bandForWidth(px: number): Band {
  if (!Number.isFinite(px) || px < 0) return 'desktop';
  if (px < 768) return 'narrow';
  if (px < 1024) return 'tablet';
  return 'desktop';
}

export interface ResponsiveLayout {
  layout: ViewportLayoutKind;
  /** Narrow single always pairs with the fast-switch rail. */
  fastSwitch: boolean;
}

/**
 * Responsive contract: desktop honors dual/quad; tablet caps quad to dual-v
 * (stacked, scroll-safe); narrow collapses to single + fast-switch so every
 * pane stays reachable without shrinking canvases below a usable size.
 */
export function resolveResponsiveLayout(requested: ViewportLayoutKind, band: Band): ResponsiveLayout {
  if (band === 'narrow') return { layout: 'single', fastSwitch: true };
  if (band === 'tablet' && requested === 'quad') return { layout: 'dual-v', fastSwitch: false };
  return { layout: requested, fastSwitch: requested === 'single' };
}

const KNOWN_LAYOUTS: readonly ViewportLayoutKind[] = ['single', 'dual-h', 'dual-v', 'quad'];

export function parseLayoutKey(value: unknown): ViewportLayoutKind {
  return typeof value === 'string' && (KNOWN_LAYOUTS as readonly string[]).includes(value)
    ? (value as ViewportLayoutKind)
    : 'single';
}

/** Seed camera intents for panes that never received one (fit-on-first-show). */
export function seedCameraForVisible(
  slots: ViewportSlot[],
  visibleIds: string[],
): ViewportSlot[] {
  const visible = new Set(visibleIds);
  return slots.map((slot) =>
    visible.has(slot.viewportId) && slot.cameraState === null
      ? { ...slot, cameraState: defaultCameraState() }
      : slot,
  );
}
