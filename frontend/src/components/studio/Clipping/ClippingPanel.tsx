// Clipping panel (STEP B/C+D frontend): compact visual-section controls.
//
// Wires the pure store + adapter to the existing ModelViewport renderer path.
// Visual clipping ONLY (world-space THREE.Plane pool); never a CAD cut, no
// cap-fill or contour extraction (none exists — never faked). Server section
// (Precision, mesh-local) is separate and never mixed here.
//
// Non-negotiables: five states, 44px targets, keyboard (C toggle / I invert /
// R reset / Esc exit), RTL-safe axes (coordinates always LTR, never mirrored),
// reduced-motion immediate (no animation here), model-units labels unless the
// host passes a declared-mm label (never assumed).

import { useEffect, useMemo, useReducer } from 'react';
import { Crosshair, Eye, EyeOff, Plus, RotateCcw, Scissors, X } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { Button, Empty, ErrorBox, SecondaryButton, Skeleton } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import type { ClipAxis, ClipVec3 } from './types';
import { clippingReducer, clipScopeKey, initialClippingState } from './store';
import { applyClip, clearClip, VISIBLE_VS_SOURCE_NOTE, type ClipViewport } from './integration';
import { CLIP_PRESETS, PRESET_CENTER_AT } from './presets';
import { makeClippingCopy, type ClipCopy } from './copy';

export interface ClippingPanelModel {
  id: string;
  name: string;
}

export interface ClippingPanelProps {
  /** Minimal viewport handle (setClipPlanes only — never touches materials). */
  viewport: ClipViewport | null;
  /** Loaded models for empty-state + scope wipe (whole files only). */
  models: ClippingPanelModel[];
  /** Model extent for % ↔ world mapping (Studio dims). Null = % only. */
  boundsSize: ClipVec3 | null;
  /** Unit label for numeric fields. Defaults to model units; pass mm ONLY when declared. */
  unitLabel?: string;
  canClip?: boolean;
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  copy?: Partial<ClipCopy>;
  caseId?: string | null;
}

const AXES: ClipAxis[] = ['x', 'y', 'z'];

function sizeOf(size: ClipVec3 | null, axis: ClipAxis): number {
  if (!size) return 0;
  return axis === 'x' ? size.x : axis === 'y' ? size.y : size.z;
}

export function ClippingPanel({
  viewport,
  models,
  boundsSize,
  unitLabel,
  canClip = true,
  loading = false,
  error = null,
  onRetry,
  copy: copyOverride,
  caseId = null,
}: ClippingPanelProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeClippingCopy(t), ...copyOverride }), [t, copyOverride]);
  const [state, dispatch] = useReducer(clippingReducer, initialClippingState);
  const units = unitLabel ?? copy.units;

  // Temporary-only: any case/model-set change wipes clip state (never persists
  // into a patient record). The adapter effect below clears the renderer too.
  const scope = useMemo(
    () => clipScopeKey(caseId, models.map((m) => m.id)),
    [caseId, models],
  );
  useEffect(() => {
    dispatch({ type: 'WIPE' });
  }, [scope]);

  // Forward state to the renderer on every change; clear on unmount.
  const applyKey = useMemo(
    () =>
      state.active
        ? state.planes
            .map((p) => `${p.id}:${p.enabled ? 1 : 0}:${p.axis}:${p.offset}:${p.inverted ? 1 : 0}`)
            .sort()
            .join('|') + `#${state.mode}`
        : 'off',
    [state],
  );
  useEffect(() => {
    applyClip(viewport, state);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [viewport, applyKey]);
  useEffect(() => () => clearClip(viewport), [viewport]);

  const activePlane = state.planes.find((p) => p.id === state.activePlaneId) ?? state.planes[0] ?? null;
  const enabledCount = state.planes.filter((p) => p.enabled).length;

  function onKeyDown(event: React.KeyboardEvent) {
    if (event.key === 'Escape') {
      event.preventDefault();
      dispatch({ type: 'EXIT' });
      return;
    }
    const tag = (event.target as HTMLElement | null)?.tagName;
    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
    const key = event.key.toLowerCase();
    if (key === 'c') {
      event.preventDefault();
      dispatch(state.active ? { type: 'DEACTIVATE' } : { type: 'ACTIVATE', size: 0 });
    } else if (key === 'i' && activePlane) {
      event.preventDefault();
      dispatch({ type: 'INVERT', id: activePlane.id });
    } else if (key === 'r') {
      event.preventDefault();
      dispatch({ type: 'RESET_ALL' });
    }
  }

  if (loading) return <Skeleton lines={2} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canClip) {
    return (
      <Empty title={copy.title}>
        <span role="note">{copy.reviewOnly}</span>
      </Empty>
    );
  }
  if (models.length === 0 && !state.active) return <Empty title={copy.title}>{copy.empty}</Empty>;

  const axisSize = activePlane ? sizeOf(boundsSize, activePlane.axis) : 0;

  return (
    <section
      aria-label={copy.title}
      onKeyDown={onKeyDown}
      className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
    >
      <h2 className="mb-1 text-sm font-semibold">{copy.title}</h2>
      <p className="mb-2 text-xs st-mute">{copy.reviewOnly}</p>

      <div className="flex flex-wrap items-center gap-1.5">
        {!state.active ? (
          <span title={`${copy.activate} — visual only; the stored model is unchanged. (C)`}>
            <Button onClick={() => dispatch({ type: 'ACTIVATE', size: axisSize || 0 })}>
              <Scissors aria-hidden className="h-4 w-4 shrink-0" />
              {copy.activate}
            </Button>
          </span>
        ) : (
          <SecondaryButton
            onClick={() => dispatch({ type: 'DEACTIVATE' })}
            title={`${copy.deactivate} — clears the renderer planes. (C)`}
          >
            <EyeOff aria-hidden className="h-4 w-4 shrink-0" />
            {copy.deactivate}
          </SecondaryButton>
        )}
        <SecondaryButton
          onClick={() => dispatch({ type: 'RESET_ALL' })}
          title={`${copy.reset} — every plane back to centre, flip cleared. (R)`}
          disabled={!state.active || state.planes.length === 0}
        >
          <RotateCcw aria-hidden className="h-4 w-4 shrink-0" />
          {copy.reset}
        </SecondaryButton>
        <SecondaryButton
          onClick={() => dispatch({ type: 'EXIT' })}
          title={`${copy.exit} — removes all planes (temporary only). (Esc)`}
          disabled={state.planes.length === 0}
        >
          <X aria-hidden className="h-4 w-4 shrink-0" />
          {copy.exit}
        </SecondaryButton>
      </div>

      {state.active && activePlane ? (
        <div className="mt-2.5 flex flex-col gap-2.5">
          {/* Axes never mirror for RTL: coordinates render LTR. */}
          <div role="group" aria-label={copy.axisGroup} dir="ltr" className="flex flex-wrap items-center gap-1.5">
            {AXES.map((axis) => (
              <SecondaryButton
                key={axis}
                onClick={() => dispatch({ type: 'SET_AXIS', id: activePlane.id, axis, size: sizeOf(boundsSize, axis) })}
                aria-pressed={activePlane.axis === axis}
                title={`${copy.axisGroup} ${axis.toUpperCase()} — plane normal ±${axis.toUpperCase()}; visual only.`}
                aria-label={`${copy.axisGroup} ${axis.toUpperCase()}`}
                className={activePlane.axis === axis ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
              >
                <span className="tnum font-bold" dir="ltr">
                  {axis.toUpperCase()}
                </span>
              </SecondaryButton>
            ))}
            <SecondaryButton
              onClick={() => dispatch({ type: 'INVERT', id: activePlane.id })}
              aria-pressed={activePlane.inverted}
              title={`${copy.invert} — flip the kept half-space. Visual only. (I)`}
              className={activePlane.inverted ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
            >
              {copy.invert}
            </SecondaryButton>
            <SecondaryButton
              onClick={() => dispatch({ type: 'SET_ENABLED', id: activePlane.id, enabled: !activePlane.enabled })}
              aria-pressed={activePlane.enabled}
              title={activePlane.enabled ? `${copy.hide} — plane stays, renderer skips it.` : `${copy.show} — plane clips again.`}
            >
              {activePlane.enabled ? (
                <Eye aria-hidden className="h-4 w-4 shrink-0" />
              ) : (
                <EyeOff aria-hidden className="h-4 w-4 shrink-0" />
              )}
              {activePlane.enabled ? copy.hide : copy.show}
            </SecondaryButton>
            <SecondaryButton
              onClick={() => dispatch({ type: 'SET_HELPER', id: activePlane.id, helper: !activePlane.helper })}
              aria-pressed={activePlane.helper}
              title="Toggle the DOM-only position readout. The helper is never added to the scene, so it can never be selected as a tooth."
            >
              <Crosshair aria-hidden className="h-4 w-4 shrink-0" />
              {activePlane.helper ? copy.hide : copy.show}
            </SecondaryButton>
          </div>

          <label className="block text-xs st-mute">
            <span className="mb-1 flex items-center justify-between gap-2">
              <span className="font-semibold">{copy.position}</span>
              <span className="tnum font-semibold text-[var(--ink)]" dir="ltr">
                {activePlane.at.toFixed(0)}% · {activePlane.offset.toFixed(2)} {units}
              </span>
            </span>
            <input
              type="range"
              min={0}
              max={100}
              step={1}
              value={activePlane.at}
              onChange={(e) =>
                dispatch({ type: 'SET_AT', id: activePlane.id, at: Number(e.target.value), size: axisSize })
              }
              aria-label={copy.position}
              dir="ltr"
              className="min-h-[44px] w-full accent-[var(--accent)]"
            />
          </label>

          <div className="grid gap-2 sm:grid-cols-2" dir="ltr">
            <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
              <span className="w-16 shrink-0 st-mute">at %</span>
              <input
                type="number"
                min={0}
                max={100}
                step={1}
                value={activePlane.at}
                onChange={(e) =>
                  dispatch({ type: 'SET_AT', id: activePlane.id, at: Number(e.target.value), size: axisSize })
                }
                aria-label={`${copy.position} %`}
                className="tnum min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
            </label>
            <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
              <span className="w-16 shrink-0 st-mute">
                {units}
              </span>
              <input
                type="number"
                step={0.1}
                value={Number(activePlane.offset.toFixed(3))}
                onChange={(e) =>
                  dispatch({ type: 'SET_OFFSET', id: activePlane.id, offset: Number(e.target.value), size: axisSize })
                }
                aria-label={`${copy.position} (${units})`}
                className="tnum min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
            </label>
          </div>

          <div role="group" aria-label={copy.presets} className="flex flex-wrap items-center gap-1.5">
            {CLIP_PRESETS.map((p) => (
              <SecondaryButton
                key={p.id}
                onClick={() => {
                  dispatch({ type: 'SET_AXIS', id: activePlane.id, axis: p.axis, size: sizeOf(boundsSize, p.axis) });
                  dispatch({ type: 'SET_AT', id: activePlane.id, at: p.at, size: sizeOf(boundsSize, p.axis) });
                  if (activePlane.inverted !== p.flip) dispatch({ type: 'INVERT', id: activePlane.id });
                }}
                aria-pressed={activePlane.presetId === p.id}
                title={`${p.id} — ${p.axis.toUpperCase()} at ${p.at}%. Recomputed from current bounds; visual only.`}
              >
                <span dir="ltr">{p.id}</span>
              </SecondaryButton>
            ))}
            <SecondaryButton
              onClick={() => dispatch({ type: 'SET_AT', id: activePlane.id, at: PRESET_CENTER_AT, size: axisSize })}
              title={`center — re-centre on the current axis at ${PRESET_CENTER_AT}%.`}
            >
              center
            </SecondaryButton>
            <SecondaryButton
              onClick={() => dispatch({ type: 'ADD_PLANE', axis: 'x', size: sizeOf(boundsSize, 'x') })}
              title={`${copy.extra} — add an independent world-space plane (intersection of kept halves).`}
            >
              <Plus aria-hidden className="h-4 w-4 shrink-0" />
              {copy.extra}
            </SecondaryButton>
          </div>

          {state.planes.length > 1 ? (
            <ul className="flex max-h-32 flex-col gap-1 overflow-auto" aria-label={copy.extra}>
              {state.planes.map((p) => (
                <li key={p.id} className="flex min-h-[44px] items-center justify-between gap-2 text-xs">
                  <button
                    type="button"
                    onClick={() => dispatch({ type: 'SET_ACTIVE', id: p.id })}
                    aria-pressed={p.id === activePlane.id}
                    title={`Select plane ${p.id.slice(-4)} (${p.axis.toUpperCase()}, ${p.at.toFixed(0)}%). Stable id — never an array index.`}
                    className={`min-w-0 flex-1 truncate rounded-[var(--r-sm)] border px-2 py-2 text-start ${
                      p.id === activePlane.id ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)]'
                    }`}
                  >
                    <span className="tnum" dir="ltr">
                      {p.axis.toUpperCase()} · {p.at.toFixed(0)}% · {p.offset.toFixed(2)} {units}
                      {p.inverted ? ' · inv' : ''} {!p.enabled ? ` · ${copy.hide}` : ''}
                    </span>
                  </button>
                  <SecondaryButton
                    onClick={() => dispatch({ type: 'REMOVE_PLANE', id: p.id })}
                    aria-label={`remove plane ${p.axis.toUpperCase()}`}
                    title="Remove this plane. The renderer pool rebuilds from the remaining planes."
                    className="!min-h-[44px]"
                  >
                    <X aria-hidden className="h-4 w-4 shrink-0" />
                  </SecondaryButton>
                </li>
              ))}
            </ul>
          ) : null}

          {activePlane.helper ? (
            <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs" role="status">
              <div className="flex flex-wrap gap-1.5" dir="ltr">
                <DataReadout label="normal" value={`${activePlane.normal.x}, ${activePlane.normal.y}, ${activePlane.normal.z}`} />
                <DataReadout label="d" value={(-activePlane.offset).toFixed(3)} unit={units} />
              </div>
              <p className="mt-1 st-mute">
                n·p+d=0 · DOM readout only — never added to the scene, never selectable as a tooth.
              </p>
            </div>
          ) : null}

          <div className="border-t border-[var(--border)] pt-2" role="status" aria-live="polite">
            <div className="flex flex-wrap items-center gap-1.5">
              <DataReadout label={copy.presets} value={state.planes.length} />
              <DataReadout label="enabled" value={enabledCount} />
              <DataReadout label={copy.axisGroup} value={activePlane.axis.toUpperCase()} />
            </div>
            <p className="mt-1 text-xs st-mute">{VISIBLE_VS_SOURCE_NOTE}</p>
            <p className="mt-0.5 text-xs st-faint">
              No cap-fill or contour is rendered — the hollow interior is the honest renderer output, never a solid cut.
            </p>
            {state.mode === 'multi' && state.planes.length <= 1 ? (
              <p className="mt-0.5 text-xs st-faint">Single-plane mode: the first enabled plane clips.</p>
            ) : null}
            {state.mode === 'multi' && state.planes.length > 1 ? (
              <p className="mt-0.5 text-xs st-faint">
                Multi-plane: intersection of the kept half-spaces (every enabled plane clips).
              </p>
            ) : null}
          </div>
        </div>
      ) : null}

      <p className="mt-2 text-[0.68rem] st-faint">
        Keyboard: C toggle · I invert · R reset · Esc exit. Axes never mirror for RTL.
      </p>
    </section>
  );
}
