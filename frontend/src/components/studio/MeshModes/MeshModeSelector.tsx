// Mesh mode selector (STEP B/C+D frontend): compact mode state + contextual
// controls + overlays config, wired to the existing ModelViewport renderer path.
//
// What this panel owns: UI state (base mode, scope, transparency, overlay
// toggles) and the pure adapter calls that turn it into host props. What it
// never owns: materials, geometries, scenes, or selection — commits only write
// per-model { renderMode, opacity } through onCommitVisuals, and overlays only
// through onOverlaysChange. Visual-only throughout; the stored asset never
// changes (see MODE_VISIBLE_VS_SOURCE_NOTE).
//
// Non-negotiables: five states, 44px targets, native keyboard (tablist arrows
// for modes, radios/checkboxes/sliders elsewhere, Esc resets), RTL-safe
// numerics (coordinates always LTR, never mirrored), reduced-motion silent
// (no animation here), model-units labels from the host (never assumed).

import { useEffect, useMemo, useReducer, useRef } from 'react';
import { useLang } from '../../../i18n/lang';
import { Empty, ErrorBox, SecondaryButton, SegmentedControl, Skeleton } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import {
  applyModeCommit,
  canComposeOverlay,
  EXTENSION_SPEC,
  inScopeIds,
  meshModeReducer,
  meshModeScopeKey,
  MODE_METHOD,
  recordOriginals,
  restoreOriginals,
} from './modeState';
import {
  FACE_ORIENTATION_NOTE,
  FLAT_SHADING_NOTE,
  MODE_VISIBLE_VS_SOURCE_NOTE,
  NORMAL_ARROWS_NOTE,
  OVERLAY_SCOPE_NOTE,
  TRANSPARENT_DEPTH_NOTE,
  VERTEX_MARKERS_NOTE,
  WIREFRAME_OVERLAY_NOTE,
  toOverlayProps,
} from './integration';
import { makeMeshModeCopy, type MeshModeCopy } from './copy';
import {
  INITIAL_MESH_MODE_STATE,
  MESH_MODE_IDS,
  type MeshModeId,
  type MeshModeModel,
  type MeshOverlayId,
} from './types';

export interface MeshModeModelOption {
  id: string;
  name: string;
}

export interface MeshModeSelectorProps {
  /** Loaded models for empty-state + scope wipe (whole files only). */
  models: MeshModeModelOption[];
  /** Current per-model visuals (renderMode + opacity) from the host. */
  visuals: MeshModeModel[];
  /** Host applies the commit through its existing per-model patch path. */
  onCommitVisuals: (next: MeshModeModel[]) => void;
  /** Diagnostic overlay props for the viewport (showBoundary/showDegenerate). */
  onOverlaysChange: (props: { showBoundary: boolean; showDegenerate: boolean }) => void;
  activeModelId: string | null;
  onActiveModelChange?: (id: string | null) => void;
  caseId?: string | null;
  canEdit?: boolean;
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  copy?: Partial<MeshModeCopy>;
}

const EXTENSION_ROWS: { id: 'wireframe-overlay' | 'flat-shading' | 'normal-arrows' | 'vertex-markers' | 'face-orientation'; note: string }[] = [
  { id: 'wireframe-overlay', note: WIREFRAME_OVERLAY_NOTE },
  { id: 'flat-shading', note: FLAT_SHADING_NOTE },
  { id: 'normal-arrows', note: NORMAL_ARROWS_NOTE },
  { id: 'vertex-markers', note: VERTEX_MARKERS_NOTE },
  { id: 'face-orientation', note: FACE_ORIENTATION_NOTE },
];

export function MeshModeSelector({
  models,
  visuals,
  onCommitVisuals,
  onOverlaysChange,
  activeModelId,
  onActiveModelChange,
  caseId = null,
  canEdit = true,
  loading = false,
  error = null,
  onRetry,
  copy: copyOverride,
}: MeshModeSelectorProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMeshModeCopy(t), ...copyOverride }), [t, copyOverride]);
  const [state, dispatch] = useReducer(meshModeReducer, INITIAL_MESH_MODE_STATE);

  // Host callbacks live in refs so parent re-renders never retrigger commits.
  const commitRef = useRef(onCommitVisuals);
  commitRef.current = onCommitVisuals;
  const overlaysRef = useRef(onOverlaysChange);
  overlaysRef.current = onOverlaysChange;

  // Temporary-only: any case/model-set change wipes mode state (never persists
  // into a patient record). Originals are re-recorded from the fresh visuals.
  const scope = useMemo(
    () => meshModeScopeKey(caseId, models.map((m) => m.id)),
    [caseId, models],
  );
  const originalsRef = useRef(new Map<string, { renderMode: MeshModeModel['renderMode']; opacity: number }>());
  useEffect(() => {
    dispatch({ type: 'WIPE' });
    originalsRef.current = new Map();
  }, [scope]);

  // Keep the reducer's active model in sync with the host selection.
  useEffect(() => {
    dispatch({ type: 'SET_ACTIVE_MODEL', id: activeModelId });
  }, [activeModelId]);

  // Commit state to the host on every visual change; restore originals on
  // unmount (Solid reselect / exit / switch / unmount all converge here).
  const commitKey = useMemo(
    () =>
      `${state.mode}|${state.scope}|${state.activeModelId ?? ''}|${state.transparent ? 1 : 0}|${state.opacity}`,
    [state],
  );
  const visualsKey = useMemo(
    () => visuals.map((v) => `${v.id}:${v.renderMode}:${v.opacity}`).join('|'),
    [visuals],
  );
  useEffect(() => {
    originalsRef.current = recordOriginals(visuals, originalsRef.current);
    const next = applyModeCommit(visuals, state);
    const changed =
      next.length !== visuals.length ||
      next.some((n, i) => n.renderMode !== visuals[i].renderMode || n.opacity !== visuals[i].opacity);
    if (changed) commitRef.current(next);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [commitKey, visualsKey]);
  useEffect(() => {
    return () => {
      const restored = restoreOriginals(visuals, originalsRef.current);
      const changed =
        restored.some((n, i) => n.renderMode !== visuals[i].renderMode || n.opacity !== visuals[i].opacity);
      if (changed) commitRef.current(restored);
      overlaysRef.current({ showBoundary: false, showDegenerate: false });
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Forward diagnostic overlays on every toggle/mode change.
  const overlayKey = useMemo(
    () =>
      `${state.mode}|${state.overlays.boundary ? 1 : 0}|${state.overlays.degenerate ? 1 : 0}`,
    [state],
  );
  const overlayProps = useMemo(() => toOverlayProps(state, state.mode), [state]);
  useEffect(() => {
    overlaysRef.current({ showBoundary: overlayProps.showBoundary, showDegenerate: overlayProps.showDegenerate });
  }, [overlayKey, overlayProps]);

  function onKeyDown(event: React.KeyboardEvent) {
    if (event.key === 'Escape') {
      event.preventDefault();
      dispatch({ type: 'RESET' });
      return;
    }
  }

  if (loading) return <Skeleton lines={2} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canEdit) {
    return (
      <Empty title={copy.title}>
        <span role="note">{copy.permissionNote}</span>
      </Empty>
    );
  }
  if (models.length === 0) return <Empty title={copy.title}>{copy.empty}</Empty>;

  const modeLabel: Record<MeshModeId, string> = {
    solid: copy.modeSolid,
    wireframe: copy.modeWireframe,
    points: copy.modePoints,
    normals: copy.modeNormals,
    density: copy.modeDensity,
  };
  const scopedCount = inScopeIds(state, models).length;
  const overlaysBlocked = !canComposeOverlay(state.mode, 'boundary');
  const percent = Math.round(state.opacity * 100);

  return (
    <section
      aria-label={copy.title}
      onKeyDown={onKeyDown}
      className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
    >
      <h2 className="mb-1 text-sm font-semibold">{copy.title}</h2>
      <p className="mb-2 text-xs st-mute">{MODE_VISIBLE_VS_SOURCE_NOTE}</p>

      {/* Scope follows the existing arch: Studio stores renderMode per model. */}
      <div role="group" aria-label={`${copy.scopePerModel} / ${copy.scopeGlobal}`} className="flex flex-wrap items-center gap-1.5">
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-xs">
          <input
            type="radio"
            name="mesh-mode-scope"
            checked={state.scope === 'per-model'}
            onChange={() => dispatch({ type: 'SET_SCOPE', scope: 'per-model' })}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          <span>{copy.scopePerModel}</span>
        </label>
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-xs">
          <input
            type="radio"
            name="mesh-mode-scope"
            checked={state.scope === 'global'}
            onChange={() => dispatch({ type: 'SET_SCOPE', scope: 'global' })}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          <span>{copy.scopeGlobal}</span>
        </label>
        {state.scope === 'per-model' ? (
          <select
            value={state.activeModelId ?? ''}
            onChange={(e) => onActiveModelChange?.(e.target.value || null)}
            aria-label={copy.scopePerModel}
            className="min-h-[44px] max-w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
          >
            <option value="">{copy.scopePerModel}</option>
            {models.map((m) => (
              <option key={m.id} value={m.id}>{m.name}</option>
            ))}
          </select>
        ) : null}
      </div>

      {/* Compact base-mode selector: five renderer-backed modes only. */}
      <div className="mt-2.5" title={`${MODE_METHOD[state.mode].method} ${MODE_METHOD[state.mode].limits}`}>
        <SegmentedControl<MeshModeId>
          label={copy.title}
          value={state.mode}
          onChange={(mode) => dispatch({ type: 'SET_MODE', mode })}
          options={MESH_MODE_IDS.map((id) => ({ value: id, label: modeLabel[id] }))}
        />
      </div>
      <p className="mt-1.5 text-xs st-mute" role="status">
        {MODE_METHOD[state.mode].method}
      </p>
      <p className="mt-0.5 text-xs st-faint">{MODE_METHOD[state.mode].limits}</p>

      {/* Contextual controls: transparency + overlays. */}
      <div className="mt-2.5 flex flex-col gap-2.5 border-t border-[var(--border)] pt-2.5">
        <label className="inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 text-xs">
          <input
            type="checkbox"
            checked={state.transparent}
            onChange={(e) => dispatch({ type: 'SET_TRANSPARENT', on: e.target.checked })}
            className="h-4 w-4 accent-[var(--accent)]"
          />
          <span className="font-semibold">{copy.opacity}</span>
        </label>
        <label className="block text-xs st-mute">
          <span className="mb-1 flex items-center justify-between gap-2">
            <span className="font-semibold">{copy.opacity}</span>
            <span className="tnum font-semibold text-[var(--ink)]" dir="ltr">{percent}%</span>
          </span>
          <input
            type="range"
            min={10}
            max={100}
            step={1}
            value={percent}
            disabled={!state.transparent}
            onChange={(e) => dispatch({ type: 'SET_OPACITY', opacity: Number(e.target.value) / 100 })}
            aria-label={copy.opacity}
            dir="ltr"
            className="min-h-[44px] w-full accent-[var(--accent)] disabled:opacity-50"
          />
        </label>
        {state.transparent ? <p className="text-xs st-faint">{TRANSPARENT_DEPTH_NOTE}</p> : null}

        <div role="group" aria-label={copy.overlaysTitle} className="flex flex-wrap items-center gap-1.5">
          {(['boundary', 'degenerate'] as MeshOverlayId[]).map((id) => (
            <label
              key={id}
              title={overlaysBlocked ? 'Diagnostic overlays need a mesh-backed mode; point clouds are excluded.' : OVERLAY_SCOPE_NOTE}
              className="inline-flex min-h-[44px] cursor-pointer items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-xs disabled:cursor-not-allowed"
            >
              <input
                type="checkbox"
                checked={id === 'boundary' ? state.overlays.boundary : state.overlays.degenerate}
                disabled={overlaysBlocked}
                onChange={() => dispatch({ type: 'TOGGLE_OVERLAY', overlay: id })}
                className="h-4 w-4 accent-[var(--accent)]"
              />
              <span>{id === 'boundary' ? copy.showBoundary : copy.showDegenerate}</span>
            </label>
          ))}
        </div>
        <p className="text-xs st-mute">{copy.overlayNote}</p>
        <p className="text-xs st-faint">{OVERLAY_SCOPE_NOTE}</p>
        {overlayProps.refused.length > 0 ? (
          <p className="text-xs st-mute" role="status">
            {overlayProps.refused.join(', ')}: points mode shows positions only — overlays refused, nothing hidden silently.
          </p>
        ) : null}

        <details className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5">
          <summary className="inline-flex min-h-[44px] cursor-pointer items-center text-xs font-semibold">
            {copy.limitsTitle}
          </summary>
          <ul className="flex flex-col gap-1.5 pb-1.5">
            {EXTENSION_ROWS.map((row) => (
              <li key={row.id} className="text-xs">
                <p className="font-semibold">
                  {copy[row.id === 'wireframe-overlay' ? 'extWireOverlay' : row.id === 'flat-shading' ? 'extFlatShading' : row.id === 'normal-arrows' ? 'extNormalArrows' : row.id === 'vertex-markers' ? 'extVertexMarkers' : 'extFaceOrientation']}{' '}
                  <span className="st-faint">· {EXTENSION_SPEC[row.id].supported ? copy.supportedFlag : copy.unsupportedFlag}</span>
                </p>
                <p className="st-mute">{EXTENSION_SPEC[row.id].method}</p>
                <p className="st-faint">{row.note}</p>
              </li>
            ))}
          </ul>
        </details>

        <div className="flex flex-wrap items-center gap-1.5" role="status" aria-live="polite">
          <DataReadout label={copy.title} value={modeLabel[state.mode]} />
          <DataReadout label={state.scope === 'global' ? copy.scopeGlobal : copy.scopePerModel} value={scopedCount} />
        </div>
        <div className="flex flex-wrap items-center gap-1.5">
          <SecondaryButton onClick={() => dispatch({ type: 'RESET' })} title="Reset to Solid, opaque, no overlays. Restores originals on exit/unmount. (Esc)">
            {t.reset}
          </SecondaryButton>
        </div>
      </div>

      <p className="mt-2 text-[0.68rem] st-faint">
        Keyboard: arrows move between modes · Esc resets to Solid. Numbers stay LTR in RTL.
      </p>
    </section>
  );
}
