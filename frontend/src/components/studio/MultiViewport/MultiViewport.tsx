// ITEM 10 — Multi-Viewport workspace (STEP B/C+D).
//
// Rendering architecture:
// - One ModelViewport per visible pane (one renderer/camera/controls/loop per
//   instance, owned by ModelViewport). The SAME `models` array (same geometry
//   objects) is passed to every pane — buffers are shared, materials and GL
//   programs stay per-pane, and per-pane disposal never kills shared buffers
//   (ModelViewport disposals skip caller-owned geometry).
// - Cameras are independent by default: each pane owns its pose; sync is an
//   explicit opt-in (off/orientation/target/zoom/full) with a single-flight
//   SyncGuard so follower echoes can never loop (ModelComparison pattern).
// - Demand-driven cost: hidden panes are not mounted (no loop, no raycast);
//   off-screen canvases suspend via ModelViewport's own visibility handling.
// - Orthographic is requested in state but resolved to perspective with an
//   honest note (renderer path is perspective-only; see cameras.ts).
//
// UX: compact per-pane headers (name/active/orientation/fit/reset/
// projection), orientation control drives the camera (never decorative),
// responsive desktop dual/quad → tablet dual → narrow single + fast-switch,
// RTL via logical properties (coordinates always dir="ltr", never mirrored),
// motion limited to opacity/transform-free state swaps (no animation here;
// ModelViewport honors prefers-reduced-motion internally).
//
// Integration (02–09) is projection-only: selection (FDI verbatim,
// per-pane raycast through each pane's own camera), exploded (one offsets
// object to all panes), clip (shared engine, explicit scope), modes
// (consistent, no duplicate materials — same model refs), layers (policy
// helper), measurements (same segment objects per pane; creation via the
// active camera), overlays (per-pane legends), transforms (commit once;
// gizmo in the active pane).

import { useEffect, useMemo, useRef, useState } from 'react';
import { ModelViewport, webglAvailable } from '../../../studio/ModelViewport';
import type { Vec3 as HandleVec3, ViewportHandle, ViewportModel } from '../../../studio/ModelViewport';
import { useLang } from '../../../i18n/lang';
import { Empty, ErrorBox, SecondaryButton, Skeleton } from '../../ui';
import type { CameraState, SyncMode, ViewportLayoutKind, ViewportRole, ViewportSlot } from './types';
import { DEFAULT_LAYOUT, DEFAULT_SYNC_MODE } from './types';
import { assignRegions, bandForWidth, buildSlots, resolveResponsiveLayout, resolveVisibleIds } from './layout';
import type { Band } from './layout';
import { CANONICAL_ORDER, resetCameraState, resolveProjection } from './cameras';
import type { ViewOrientation } from './types';
import { SyncGuard, applySyncMode } from './sync';
import { overlayLegendForPane } from './integration';
import { makeMultiViewportCopy, type MultiViewportCopy } from './copy';
import { loadMultiViewport, saveMultiViewport } from './persistence';
import type { ScopeRef } from './persistence';

export interface MultiViewportWorkspaceProps {
  /** Shared model references (never cloned — same geometry in every pane). */
  models: ViewportModel[];
  loading?: boolean;
  error?: unknown;
  canView?: boolean;
  permissionHint?: string | null;
  scope?: ScopeRef;
  initialLayout?: ViewportLayoutKind;
  roleForPane?: (viewportId: string) => ViewportRole;
  legendForPane?: (viewportId: string) => readonly string[];
  /** Model that owns measurement overlays in every pane (deterministic target). */
  overlayModelId?: string | null;
  onRetry?: () => void;
  onPick?: (viewportId: string, modelId: string | null) => void;
  onCameraChange?: (viewportId: string, state: CameraState) => void;
  copy?: Partial<MultiViewportCopy>;
  webglOverride?: boolean;
}

function widthBand(): Band {
  if (typeof window === 'undefined' || typeof window.innerWidth !== 'number') return 'desktop';
  return bandForWidth(window.innerWidth);
}

interface PaneCamera {
  position: HandleVec3;
  target: HandleVec3;
}

function toHandleState(state: CameraState): PaneCamera {  return {
    position: { ...state.position },
    target: { ...state.target },
  };
}

export function MultiViewportWorkspace({
  models,
  loading = false,
  error = null,
  canView = true,
  permissionHint = null,
  scope: scopeProp = {},
  initialLayout = DEFAULT_LAYOUT,
  roleForPane,
  legendForPane,
  overlayModelId = null,
  onRetry,
  onPick,
  onCameraChange,
  copy: copyOverride,
  webglOverride,
}: MultiViewportWorkspaceProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMultiViewportCopy(t), ...(copyOverride ?? {}) }), [t, copyOverride]);
  const gl = useMemo(() => {
    if (typeof webglOverride === 'boolean') return webglOverride;
    try {
      return webglAvailable();
    } catch {
      return false;
    }
  }, [webglOverride]);

  const scope = useMemo(() => ({ ...scopeProp }),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [scopeProp.userId, scopeProp.caseId, scopeProp.sessionId]);

  // Stable slots (identity never changes) + persisted arrangement.
  const [slots, setSlots] = useState<ViewportSlot[]>(() => {
    const base = buildSlots();
    try {
      const saved = loadMultiViewport(window.localStorage, scope);
      if (!saved) return initialLayout === 'single' ? base : assignRegions(base, initialLayout);
      return assignRegions(
        base.map((s) => ({
          ...s,
          role: roleForPane ? roleForPane(s.viewportId) : s.role,
          projection: saved.cameras[s.viewportId]?.projection ?? 'perspective',
          cameraType: (saved.cameras[s.viewportId]?.projection ?? 'perspective') as ViewportSlot['cameraType'],
          cameraState: saved.cameras[s.viewportId]
            ? {
              position: { ...saved.cameras[s.viewportId].position },
              target: { ...saved.cameras[s.viewportId].target },
            }
            : null,
          isActive: s.viewportId === saved.activeViewportId,
          interactionEnabled: s.viewportId === saved.activeViewportId,
          syncConfig: { mode: saved.syncMode },
        })),
        saved.layout,
      );
    } catch {
      return base;
    }
  });
  const [layout, setLayout] = useState<ViewportLayoutKind>(() => {
    try {
      return loadMultiViewport(window.localStorage, scope)?.layout ?? initialLayout;
    } catch {
      return initialLayout;
    }
  });
  const [activeId, setActiveId] = useState<string>(() => {
    try {
      return loadMultiViewport(window.localStorage, scope)?.activeViewportId ?? 'vp-1';
    } catch {
      return 'vp-1';
    }
  });
  const [syncMode, setSyncMode] = useState<SyncMode>(() => {
    try {
      return loadMultiViewport(window.localStorage, scope)?.syncMode ?? DEFAULT_SYNC_MODE;
    } catch {
      return DEFAULT_SYNC_MODE;
    }
  });
  const [band, setBand] = useState<Band>(widthBand);
  const [showGrid, setShowGrid] = useState(true);
  const [showAxes, setShowAxes] = useState(false);

  const handles = useRef(new Map<string, ViewportHandle>());
  const guard = useRef(new SyncGuard());
  const slotsRef = useRef(slots);
  slotsRef.current = slots;
  const syncRef = useRef(syncMode);
  syncRef.current = syncMode;

  useEffect(() => {
    if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return;
    const narrow = window.matchMedia('(max-width: 767px)');
    const tablet = window.matchMedia('(min-width: 768px) and (max-width: 1023px)');
    const update = () => {
      if (narrow.matches) setBand('narrow');
      else if (tablet.matches) setBand('tablet');
      else setBand('desktop');
    };
    update();
    narrow.addEventListener('change', update);
    tablet.addEventListener('change', update);
    return () => {
      narrow.removeEventListener('change', update);
      tablet.removeEventListener('change', update);
    };
  }, []);

  // Persist arrangement (layout/camera/sync only — never pointers/buffers).
  useEffect(() => {
    try {
      const cameras: Record<string, { state: CameraState | null; projection: ViewportSlot['projection'] }> = {};
      for (const s of slots) cameras[s.viewportId] = { state: s.cameraState, projection: s.projection };
      saveMultiViewport(window.localStorage, scope, { layout, activeViewportId: activeId, syncMode, cameras });
    } catch {
      // Persistence is best-effort; the workspace works without it.
    }
  }, [slots, layout, activeId, syncMode, scope.userId, scope.caseId, scope.sessionId]);

  const responsive = useMemo(() => resolveResponsiveLayout(layout, band), [layout, band]);
  const visibleIds = useMemo(
    () => resolveVisibleIds(slots, responsive.layout, activeId),
    [slots, responsive.layout, activeId],
  );
  const visibleSet = useMemo(() => new Set(visibleIds), [visibleIds]);

  const activate = (viewportId: string) => {
    setActiveId(viewportId);
    setSlots((prev) =>
      prev.map((s) => ({ ...s, isActive: s.viewportId === viewportId, interactionEnabled: s.viewportId === viewportId })),
    );
  };

  const handlePaneCamera = (viewportId: string, state: PaneCamera) => {
    const next: CameraState = { position: { ...state.position }, target: { ...state.target } };
    setSlots((prev) => prev.map((s) => (s.viewportId === viewportId ? { ...s, cameraState: next } : s)));
    onCameraChange?.(viewportId, next);
    const mode = syncRef.current;
    if (mode === 'off') return;
    if (!guard.current.begin(viewportId)) return; // follower echo — drop (no loop).
    try {
      for (const [id, handle] of handles.current) {
        if (id === viewportId) continue;
        const follower = slotsRef.current.find((s) => s.viewportId === id)?.cameraState;
        if (!follower || !handle) continue;
        const derived = applySyncMode(next, follower, mode);
        handle.setCameraState(toHandleState(derived).position, toHandleState(derived).target);
      }
    } finally {
      guard.current.end(viewportId);
    }
  };

  const fitAll = () => {
    for (const id of visibleIds) handles.current.get(id)?.fit();
  };

  const applyPreset = (viewportId: string, orientation: ViewOrientation) => {
    const handle = handles.current.get(viewportId);
    if (!handle) return;
    // Direction-only intents (iso/front/…) map 1:1 onto the shared renderer
    // path; full framing math (cameras.ts) is exposed for hosts that need
    // model-space centering via focusPoints/frameModel.
    handle.setPreset(orientation === 'side' ? 'side' : orientation);
  };

  const resetPane = (viewportId: string) => {
    const handle = handles.current.get(viewportId);
    const fresh = resetCameraState();
    if (handle) handle.setCameraState({ ...fresh.position }, { ...fresh.target });
    setSlots((prev) => prev.map((s) => (s.viewportId === viewportId ? { ...s, cameraState: fresh } : s)));
  };

  const gridCls =
    responsive.layout === 'single'
      ? 'grid-cols-1'
      : responsive.layout === 'quad'
        ? 'grid-cols-1 sm:grid-cols-2'
        : responsive.layout === 'dual-h'
          ? 'grid-cols-1 md:grid-cols-2'
          : 'grid-cols-1';

  if (loading) {
    return (
      <div role="status" aria-live="polite" aria-label={copy.loading}>
        <span className="sr-only">{copy.loading}</span>
        <Skeleton lines={4} />
      </div>
    );
  }
  if (error) {
    return <ErrorBox error={error} onRetry={onRetry} />;
  }
  if (!canView) {
    return (
      <Empty title={copy.noModelsTitle}>
        {permissionHint ?? copy.noModelsBody}
      </Empty>
    );
  }

  const emptyWorkspace = models.length === 0;

  return (
    <div className="flex min-w-0 flex-col gap-2">
      {/* Workspace toolbar: layout + sync + grid/axes + fit-all. */}
      <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label={copy.title}>
        <div className="flex flex-wrap items-center gap-1" role="group" aria-label={copy.title}>
          {(['single', 'dual-h', 'dual-v', 'quad'] as const).map((kind) => (
            <button
              key={kind}
              type="button"
              aria-pressed={layout === kind}
              onClick={() => {
                setLayout(kind);
                setSlots((prev) => assignRegions(prev, kind));
              }}
              className={`inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border px-3 text-xs font-semibold ${
                layout === kind
                  ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                  : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--accent)]'
              }`}
            >
              {kind === 'single' ? copy.layoutSingle : kind === 'dual-h' ? copy.layoutDualH : kind === 'dual-v' ? copy.layoutDualV : copy.layoutQuad}
            </button>
          ))}
        </div>
        <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
          <span className="st-mute">{copy.syncLabel}</span>
          <select
            value={syncMode}
            onChange={(e) => {
              const mode = e.target.value as SyncMode;
              setSyncMode(mode);
              setSlots((prev) => prev.map((s) => ({ ...s, syncConfig: { mode } })));
            }}
            aria-label={copy.syncLabel}
            className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 text-xs"
          >
            <option value="off">{copy.syncOff}</option>
            <option value="orientation">{copy.syncOrientation}</option>
            <option value="target">{copy.syncTarget}</option>
            <option value="zoom">{copy.syncZoom}</option>
            <option value="full">{copy.syncFull}</option>
          </select>
        </label>
        <button
          type="button"
          aria-pressed={showGrid}
          onClick={() => setShowGrid((v) => !v)}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-medium hover:border-[var(--accent)]"
        >
          {copy.grid}
        </button>
        <button
          type="button"
          aria-pressed={showAxes}
          onClick={() => setShowAxes((v) => !v)}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-medium hover:border-[var(--accent)]"
        >
          {copy.axes}
        </button>
        <SecondaryButton type="button" onClick={fitAll}>
          {copy.fitAll}
        </SecondaryButton>
      </div>

      {/* Fast-switch rail: narrow single (and any single) keeps every pane reachable. */}
      {responsive.fastSwitch || responsive.layout === 'single' ? (
        <div className="flex flex-wrap items-center gap-1.5" role="group" aria-label={copy.fastSwitch}>
          <span className="text-xs st-mute">{copy.fastSwitch}</span>
          {slots.map((s) => (
            <button
              key={s.viewportId}
              type="button"
              aria-pressed={s.viewportId === activeId}
              aria-current={s.viewportId === activeId ? 'true' : undefined}
              onClick={() => activate(s.viewportId)}
              className={`inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] border px-3 text-xs font-semibold ${
                s.viewportId === activeId
                  ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                  : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--accent)]'
              }`}
            >
              {s.displayName}
              {s.viewportId === activeId ? <span aria-hidden>●</span> : null}
            </button>
          ))}
        </div>
      ) : null}

      {emptyWorkspace ? (
        <Empty title={copy.noModelsTitle} action={onRetry ? <SecondaryButton type="button" onClick={onRetry}>{copy.retry}</SecondaryButton> : undefined}>
          {copy.noModelsBody}
        </Empty>
      ) : (
        <div className={`grid min-w-0 gap-2 ${gridCls}`} role="group" aria-label={copy.title}>
          {slots.filter((s) => visibleSet.has(s.viewportId)).map((slot) => (
            <ViewportPane
              key={slot.viewportId}
              slot={slot}
              models={models}
              gl={gl}
              copy={copy}
              showGrid={showGrid}
              showAxes={showAxes}
              overlayModelId={overlayModelId}
              legend={legendForPane?.(slot.viewportId) ?? overlayLegendForPane({}, slot.viewportId)}
              onActivate={() => activate(slot.viewportId)}
              onPreset={(o) => applyPreset(slot.viewportId, o)}
              onFit={() => handles.current.get(slot.viewportId)?.fit()}
              onReset={() => resetPane(slot.viewportId)}
              onHandle={(h) => {
                if (h) handles.current.set(slot.viewportId, h);
                else handles.current.delete(slot.viewportId);
              }}
              onCamera={(state) => handlePaneCamera(slot.viewportId, state)}
              onPick={(modelId) => {
                // Active viewport owns picking: a pane that is not active
                // activates on pointer-down first (see section handler), so a
                // pick arriving here from a stale pane is a leak — drop it.
                if (slot.viewportId !== activeId) return;
                onPick?.(slot.viewportId, modelId);
              }}
            />
          ))}
        </div>
      )}
      <p role="status" aria-live="polite" aria-atomic="true" className="sr-only">
        {copy.saved}
      </p>
    </div>
  );
}

function ViewportPane({
  slot,
  models,
  gl,
  copy,
  showGrid,
  showAxes,
  overlayModelId,
  legend,
  onActivate,
  onPreset,
  onFit,
  onReset,
  onHandle,
  onCamera,
  onPick,
}: {
  slot: ViewportSlot;
  models: ViewportModel[];
  gl: boolean;
  copy: MultiViewportCopy;
  showGrid: boolean;
  showAxes: boolean;
  overlayModelId: string | null;
  legend: readonly string[];
  onActivate: () => void;
  onPreset: (orientation: ViewOrientation) => void;
  onFit: () => void;
  onReset: () => void;
  onHandle: (handle: ViewportHandle | null) => void;
  onCamera: (state: PaneCamera) => void;
  onPick: (modelId: string | null) => void;
}) {
  const paneModels = useMemo(() => {
    const allow = slot.visibilityContext.visibleModelIds;
    if (allow === null) return models;
    const set = new Set(allow);
    return models.filter((m) => set.has(m.id));
  }, [models, slot.visibilityContext.visibleModelIds]);

  const projection = resolveProjection(slot.projection);
  const orientationLabel = (o: ViewOrientation) =>
    o === 'iso' ? copy.iso : o === 'front' ? copy.front : o === 'top' ? copy.top : o === 'back' ? copy.back
      : o === 'left' ? copy.left : o === 'right' ? copy.right : o === 'bottom' ? copy.bottom : copy.side;

  return (
    <section
      aria-label={slot.displayName}
      aria-current={slot.isActive ? 'true' : undefined}
      onPointerDown={onActivate}
      onFocus={onActivate}
      className={`flex min-w-0 flex-col overflow-hidden rounded-[var(--r-md)] border bg-[var(--surface)] shadow-[var(--shadow-1)] ${
        slot.isActive ? 'border-[var(--accent)]' : 'border-[var(--border)]'
      }`}
    >
      {/* Compact header: name · active (text, never color-only) · orientation · fit · reset · projection. */}
      <div className="flex flex-wrap items-center gap-x-2 gap-y-1 border-b border-[var(--border)] px-2.5 py-1.5">
        <p className="min-w-0 flex-1 truncate text-xs font-bold">
          {slot.displayName}
          {slot.isActive ? <span className="ms-1.5 font-semibold text-[var(--accent-ink)]">· {copy.activePane}</span> : null}
        </p>
        <label className="flex min-h-[44px] items-center gap-1 text-xs">
          <span className="sr-only">{copy.orientationGroup}</span>
          <select
            defaultValue="iso"
            onChange={(e) => onPreset(e.target.value as ViewOrientation)}
            aria-label={`${slot.displayName} · ${copy.orientationGroup}`}
            className="min-h-[44px] max-w-[9rem] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
          >
            {CANONICAL_ORDER.map((o) => (
              <option key={o} value={o}>{orientationLabel(o)}</option>
            ))}
          </select>
        </label>
        <button
          type="button"
          onClick={onFit}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-medium hover:border-[var(--accent)]"
        >
          {copy.fit}
        </button>
        <button
          type="button"
          onClick={onReset}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 text-xs font-medium hover:border-[var(--accent)]"
        >
          {copy.reset}
        </button>
        <span
          className="tnum inline-flex min-h-[44px] items-center text-[0.68rem] st-faint"
          dir="ltr"
          title={projection.note ?? undefined}
        >
          {copy.projectionPerspective}
        </span>
      </div>

      <div className="h-[42dvh] min-h-[300px] w-full">
        {!gl ? (
          <div role="alert" className="flex h-full flex-col items-center justify-center gap-1 p-6 text-center">
            <p className="text-sm font-semibold">{copy.unavailable3D}</p>
            <p className="max-w-sm text-xs st-mute">{copy.unavailableWebgl}</p>
          </div>
        ) : paneModels.length === 0 ? (
          <Empty title={copy.empty}>{copy.noResults}</Empty>
        ) : (
          <ModelViewport
            geometry={null}
            models={paneModels}
            viewportLabel={slot.displayName}
            onHandle={onHandle}
            gridVisible={showGrid && slot.renderConfig.showGrid}
            axesVisible={showAxes || slot.renderConfig.showAxes}
            overlayModelId={overlayModelId}
            onCameraChange={onCamera}
            onPickModel={slot.interactionEnabled ? onPick : undefined}
            lighting="neutral"
          />
        )}
      </div>

      {legend.length > 0 ? (
        <ul aria-label={`${slot.displayName} · overlay`} className="flex flex-wrap gap-x-3 gap-y-0.5 border-t border-[var(--border)] px-2.5 py-1.5 text-[0.68rem] st-mute">
          {legend.map((entry) => (
            <li key={entry} className="tnum" dir="ltr">{entry}</li>
          ))}
        </ul>
      ) : null}
    </section>
  );
}
