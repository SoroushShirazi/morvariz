// Multi-layer scan panel (STEP B/C+D frontend): compact layer management.
//
// Wires the pure store + alignment workflow + comparison + adapter to the
// host's existing Studio paths (LoadedModel list, ViewportModel mapping,
// compare slots, gizmo). The panel owns NO scene, NO renderer, NO files.
//
// Non-negotiables: five states (loading/empty/error/permission/success via
// props), 44px targets, keyboard (Enter/Space native; Esc clears isolate +
// exits picking), RTL-safe (coordinates/units always LTR islands, never
// mirrored), reduced-motion immediate (no animation here), model-units labels
// unless the host passes a declared-mm label (never assumed).
//
// Visibility ≠ deletion: hiding/isolating a layer never deletes the file.
// Authorized file deletion stays on the existing server attachments path and
// is not reachable from this panel.

import { useEffect, useMemo, useReducer, useState } from 'react';
import { Check, Eye, EyeOff, Lock, RotateCcw, X } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { Button, Empty, ErrorBox, SecondaryButton, Skeleton } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import { multiLayerReducer, initialMultiLayerState, layerScopeKey } from './store';
import {
  beginAlignmentSession,
  clearAlignmentPairs,
  ICP_STATUS,
  previewToTransform,
  solveAlignment,
  translatePoint,
  type AlignmentSession,
  type Vec3,
} from './alignmentWorkflow';
import {
  availableCompareModes,
  formatDeviationLabel,
  pickOverlayPair,
  resolveBeforeAfter,
  resolveSideBySide,
  type CompareMode,
  type DeviationLabel,
} from './comparison';
import { toViewportVisuals, type LayerViewportVisual } from './integration';
import { makeMultiLayerCopy, type MultiLayerCopy } from './copy';
import type { LayerSourceModel } from './types';

export interface MultiLayerPanelProps {
  /** Host models (Studio LoadedModel subset). Never edited here. */
  models: LayerSourceModel[];
  caseId?: string | null;
  /** Unit label for numeric fields. Defaults to model units; pass mm ONLY when declared. */
  unitLabel?: string;
  canEdit?: boolean;
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  copy?: Partial<MultiLayerCopy>;
  /** Host split-slot capability (side-by-side only when true). */
  hostHasSplit?: boolean;
  /** Forwarded visuals for the host's existing ViewportModel mapping. */
  onVisuals?: (visuals: LayerViewportVisual[]) => void;
  /** Numeric translate entry commits (visual only; host records history). */
  onTranslate?: (id: string, position: Vec3) => void;
  /** Alignment accept/reset commits (visual only; host records history). */
  onAlignmentCommit?: (movingId: string, transform: { position: Vec3; rotationY: number; rotationX: number; quaternion?: [number, number, number, number] }) => void;
  onAlignmentReset?: (movingId: string) => void;
  /** Compare slot wiring (host-owned slots). */
  onOverlayPick?: (baseId: string, overlayId: string) => void;
  onSideBySidePick?: (slotA: string, slotB: string) => void;
  /** Already-computed sampled deviation for the current pair (host-owned). */
  deviation?: DeviationLabel | null;
  onDeviationRun?: () => void;
}

export function MultiLayerPanel({
  models,
  caseId = null,
  unitLabel,
  canEdit = true,
  loading = false,
  error = null,
  onRetry,
  copy: copyOverride,
  hostHasSplit = false,
  onVisuals,
  onTranslate,
  onAlignmentCommit,
  onAlignmentReset,
  onOverlayPick,
  onSideBySidePick,
  deviation = null,
  onDeviationRun,
}: MultiLayerPanelProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMultiLayerCopy(t), ...copyOverride }), [t, copyOverride]);
  const units = unitLabel ?? copy.units;
  const [state, dispatch] = useReducer(multiLayerReducer, initialMultiLayerState);
  const [session, setSession] = useState<AlignmentSession | null>(null);
  const [picking, setPicking] = useState(false);
  const [compareMode, setCompareMode] = useState<CompareMode>('overlay');
  const [move, setMove] = useState<{ dx: string; dy: string; dz: string }>({ dx: '0', dy: '0', dz: '0' });

  // Temporary-only: any case/model-set change wipes layer UI state (layers are
  // never mixed across cases). The adapter effect below re-forwards visuals.
  const scope = useMemo(
    () => layerScopeKey(caseId, models.map((m) => m.id)),
    [caseId, models],
  );
  useEffect(() => {
    dispatch({ type: 'WIPE' });
    setSession(null);
    setPicking(false);
  }, [scope]);

  useEffect(() => {
    dispatch({ type: 'SYNC_MODELS', models });
  }, [models]);

  const visuals = useMemo(() => toViewportVisuals(state), [state]);
  useEffect(() => {
    onVisuals?.(visuals);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [visuals]);

  const modes = useMemo(
    () => availableCompareModes(state.layers.length, hostHasSplit),
    [state.layers.length, hostHasSplit],
  );

  function onKeyDown(event: React.KeyboardEvent) {
    if (event.key === 'Escape') {
      event.preventDefault();
      if (picking) setPicking(false);
      else if (state.isolatedId) dispatch({ type: 'ISOLATE', id: null });
      return;
    }
  }

  if (loading) return <Skeleton lines={3} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canEdit) {
    return (
      <Empty title={copy.title}>
        <span role="note">{copy.permissionNote}</span>
      </Empty>
    );
  }
  if (state.layers.length === 0) return <Empty title={copy.title}>{copy.empty}</Empty>;

  const selected = state.layers.find((l) => l.id === state.selectedId) ?? null;
  const reference = state.layers.find((l) => l.id === state.referenceId) ?? null;
  const moving = state.layers.find((l) => l.id === state.movingId) ?? null;

  function startSession() {
    if (!state.referenceId || !state.movingId) return;
    const m = state.layers.find((l) => l.id === state.movingId);
    if (!m) return;
    setSession(
      beginAlignmentSession(state.referenceId, state.movingId, {
        position: { ...m.transform.position },
        rotationY: m.transform.rotationY,
        rotationX: m.transform.rotationX,
        ...(m.transform.quaternion ? { quaternion: m.transform.quaternion } : {}),
      }),
    );
    setPicking(true);
  }

  return (
    <section
      aria-label={copy.title}
      onKeyDown={onKeyDown}
      className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
    >
      <h2 className="mb-1 text-sm font-semibold">{copy.title}</h2>
      <p className="mb-2 text-xs st-mute">{copy.subtitle}</p>

      <ul className="flex flex-col gap-1.5">
        {state.layers.map((layer) => {
          const isSel = layer.id === state.selectedId;
          const isIso = layer.id === state.isolatedId;
          const isRef = layer.id === state.referenceId;
          const isMov = layer.id === state.movingId;
          const name = layer.display.label ?? layer.provenance.fileName;
          return (
            <li
              key={layer.id}
              className={`rounded-[var(--r-sm)] border px-2 py-1.5 ${
                isSel ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)]'
              }`}
            >
              <div className="flex min-h-[44px] items-center gap-1.5">
                <button
                  type="button"
                  onClick={() => dispatch({ type: 'SET_SELECTED', id: isSel ? null : layer.id })}
                  aria-pressed={isSel}
                  title={name}
                  className="min-w-0 flex-1 truncate text-start text-xs font-semibold"
                >
                  {name}
                </button>
                <span className="tnum shrink-0 text-[0.68rem] st-faint" dir="ltr">
                  {layer.scanRole ?? copy.roleUnassigned}
                </span>
                {isRef ? (
                  <span className="shrink-0 rounded-[var(--r-pill)] bg-[var(--info-soft)] px-2 py-0.5 text-[0.68rem] font-bold text-[var(--info)]">
                    {copy.reference}
                  </span>
                ) : null}
                {isMov ? (
                  <span className="shrink-0 rounded-[var(--r-pill)] bg-[var(--warn-soft)] px-2 py-0.5 text-[0.68rem] font-bold text-[var(--warn)]">
                    {copy.moving}
                  </span>
                ) : null}
                <button
                  type="button"
                  onClick={() => dispatch({ type: 'SET_VISIBLE', id: layer.id, visible: !layer.display.visible })}
                  aria-pressed={layer.display.visible}
                  aria-label={`${layer.display.visible ? copy.hide : copy.show}: ${name}`}
                  title={`${layer.display.visible ? copy.hide : copy.show} — hiding never deletes the file.`}
                  className="flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--bg)]"
                >
                  {layer.display.visible ? (
                    <Eye aria-hidden className="h-4 w-4 shrink-0" />
                  ) : (
                    <EyeOff aria-hidden className="h-4 w-4 shrink-0" />
                  )}
                </button>
                <button
                  type="button"
                  onClick={() => dispatch({ type: 'ISOLATE', id: isIso ? null : layer.id })}
                  aria-pressed={isIso}
                  aria-label={`${copy.isolate}: ${name}`}
                  title={`${copy.isolate} — solo view; visibility prefs are preserved.`}
                  className={`flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--bg)] ${isIso ? 'text-[var(--accent-ink)]' : ''}`}
                >
                  {isIso ? <Check aria-hidden className="h-4 w-4 shrink-0" /> : <span aria-hidden className="text-xs font-bold">◉</span>}
                </button>
              </div>

              {isSel ? (
                <div className="mt-1.5 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
                  <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
                    <span className="w-20 shrink-0 st-mute">{copy.rename}</span>
                    <input
                      type="text"
                      defaultValue={layer.display.label ?? ''}
                      placeholder={layer.provenance.fileName}
                      maxLength={80}
                      onBlur={(e) => dispatch({ type: 'RENAME', id: layer.id, label: e.target.value || null })}
                      onKeyDown={(e) => {
                        if (e.key === 'Enter') (e.target as HTMLInputElement).blur();
                      }}
                      aria-label={`${copy.rename}: ${name}`}
                      className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                    />
                  </label>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <label className="flex min-h-[44px] items-center gap-1.5 text-xs" dir="ltr">
                      <span className="tnum flex h-6 w-6 items-center justify-center rounded border border-[var(--border)]" style={{ backgroundColor: `#${layer.display.color.toString(16).padStart(6, '0')}` }} aria-hidden />
                      <input
                        type="color"
                        value={`#${layer.display.color.toString(16).padStart(6, '0')}`}
                        onChange={(e) => dispatch({ type: 'SET_COLOR', id: layer.id, color: parseInt(e.target.value.slice(1), 16) })}
                        aria-label={`${copy.renderMode} color: ${name}`}
                        className="h-[44px] w-[44px] cursor-pointer"
                      />
                    </label>
                    <label className="flex min-h-[44px] flex-1 items-center gap-1.5 text-xs">
                      <span className="shrink-0 st-mute">{copy.opacity}</span>
                      <input
                        type="range"
                        min={5}
                        max={100}
                        step={1}
                        value={Math.round(layer.display.opacity * 100)}
                        onChange={(e) => dispatch({ type: 'SET_OPACITY', id: layer.id, opacity: Number(e.target.value) / 100 })}
                        aria-label={`${copy.opacity}: ${name}`}
                        dir="ltr"
                        className="w-full accent-[var(--accent)]"
                      />
                      <span className="tnum w-10 shrink-0 text-end" dir="ltr">{Math.round(layer.display.opacity * 100)}%</span>
                    </label>
                  </div>
                  <div className="flex flex-wrap items-center gap-1.5">
                    <SecondaryButton
                      onClick={() => dispatch({ type: 'SET_REFERENCE', id: layer.id })}
                      aria-pressed={isRef}
                      title={`${copy.reference} — the reference never moves.`}
                      className="!min-h-[44px] !py-1 text-xs"
                    >
                      {copy.reference}
                    </SecondaryButton>
                    <SecondaryButton
                      onClick={() => dispatch({ type: 'SET_MOVING', id: layer.id })}
                      aria-pressed={isMov}
                      title={`${copy.moving} — only the moving layer is transformed.`}
                      className="!min-h-[44px] !py-1 text-xs"
                    >
                      {copy.moving}
                    </SecondaryButton>
                    <SecondaryButton
                      onClick={() => dispatch({ type: 'RESET_TRANSFORM', id: layer.id })}
                      disabled={isRef}
                      title={`${copy.resetTransform} — visual only; the stored file is unchanged.`}
                      className="!min-h-[44px] !py-1 text-xs"
                    >
                      <RotateCcw aria-hidden className="h-4 w-4 shrink-0" />
                      {copy.resetTransform}
                    </SecondaryButton>
                    <SecondaryButton
                      onClick={() => dispatch({ type: 'SET_LOCKED', id: layer.id, locked: !layer.locked })}
                      aria-pressed={layer.locked}
                      title={copy.lockNote}
                      className="!min-h-[44px] !py-1 text-xs"
                    >
                      <Lock aria-hidden className="h-4 w-4 shrink-0" />
                      {layer.locked ? copy.unlock : copy.lock}
                    </SecondaryButton>
                  </div>
                  <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] p-2 text-[0.68rem] st-mute" role="note">
                    <div className="flex flex-wrap gap-1.5" dir="ltr">
                      <DataReadout label="id" value={layer.id} />
                      <DataReadout label="sha" value={layer.provenance.sha256 ? `${layer.provenance.sha256.slice(0, 12)}…` : '—'} />
                      <DataReadout label="v" value={layer.provenance.assetVersion ?? '—'} />
                      <DataReadout label="at" value={layer.provenance.importedAtUtc || '—'} />
                    </div>
                    <p className="tnum mt-1" dir="ltr">
                      ({layer.transform.position.x.toFixed(2)}, {layer.transform.position.y.toFixed(2)}, {layer.transform.position.z.toFixed(2)}) {units}
                    </p>
                  </div>
                </div>
              ) : null}
            </li>
          );
        })}
      </ul>

      <div className="mt-2 flex flex-wrap gap-1.5">
        <SecondaryButton
          onClick={() => dispatch({ type: 'ISOLATE', id: null })}
          disabled={!state.isolatedId}
          className="!min-h-[44px] !py-1 text-xs"
        >
          {copy.showAll}
        </SecondaryButton>
        <SecondaryButton
          onClick={() => dispatch({ type: 'SHOW_ALL' })}
          className="!min-h-[44px] !py-1 text-xs"
        >
          <Eye aria-hidden className="h-4 w-4 shrink-0" />
          {copy.show}
        </SecondaryButton>
      </div>

      {/* Manual alignment workflow (reference vs moving explicit). */}
      <div className="mt-3 border-t border-[var(--border)] pt-2.5">
        <h3 className="mb-1 text-xs font-bold">{copy.preview}</h3>
        {state.layers.length < 2 ? (
          <p className="text-xs st-mute">{copy.needTwo}</p>
        ) : !(reference && moving) ? (
          <p className="text-xs st-mute">{copy.needTwo}</p>
        ) : (
          <div className="flex flex-col gap-1.5 text-xs">
            <p className="tnum st-mute" dir="ltr">
              {reference.id} → {moving.id}
            </p>
            {!session ? (
              <SecondaryButton onClick={startSession} className="!min-h-[44px] !py-1 text-xs" aria-pressed={false}>
                {copy.pickPairs}
              </SecondaryButton>
            ) : (
              <>
                <div className="flex flex-wrap gap-1.5">
                  <SecondaryButton
                    onClick={() => { setPicking((v) => !v); }}
                    aria-pressed={picking}
                    className="!min-h-[44px] !py-1 text-xs"
                  >
                    {picking ? copy.stopPicking : copy.pickPairs}
                  </SecondaryButton>
                  <SecondaryButton
                    onClick={() => setSession((s) => (s ? solveAlignment(s) : s))}
                    disabled={session.pairs.length < 3}
                    title={copy.preview}
                    className="!min-h-[44px] !py-1 text-xs"
                  >
                    {copy.validate}
                  </SecondaryButton>
                  <SecondaryButton
                    onClick={() => setSession((s) => (s ? clearAlignmentPairs(s) : s))}
                    disabled={session.pairs.length === 0}
                    className="!min-h-[44px] !py-1 text-xs"
                  >
                    <X aria-hidden className="h-4 w-4 shrink-0" />
                    {copy.clearPairs}
                  </SecondaryButton>
                </div>
                <p className="tnum st-mute">{copy.pairs}: {session.pairs.length}{session.staged ? ' + 1…' : ''}</p>
                {session.status === 'invalid' ? <p className="text-xs st-err">{copy.invalid}</p> : null}
                {session.result ? (
                  <>
                    <p className="tnum st-mute" dir="ltr">{copy.rms}: {session.result.rms.toFixed(4)} {units}</p>
                    <div className="flex flex-wrap gap-1.5">
                      <Button
                        onClick={() => {
                          if (!moving) return;
                          const solved = previewToTransform(session, moving.transform.position);
                          if (!solved) return;
                          dispatch({ type: 'APPLY_TRANSFORM', id: session.movingId, transform: solved });
                          onAlignmentCommit?.(session.movingId, {
                            position: { ...solved.position },
                            rotationY: 0,
                            rotationX: 0,
                            ...(solved.quaternion ? { quaternion: solved.quaternion } : {}),
                          });
                          setSession({ ...session, status: 'applied' });
                        }}
                      >
                        <Check aria-hidden className="h-4 w-4 shrink-0" />
                        {copy.apply}
                      </Button>
                      <SecondaryButton
                        onClick={() => {
                          if (session.preTransform) {
                            dispatch({
                              type: 'APPLY_TRANSFORM',
                              id: session.movingId,
                              transform: {
                                position: { ...session.preTransform.position },
                                rotationY: session.preTransform.rotationY,
                                rotationX: session.preTransform.rotationX,
                                ...(session.preTransform.quaternion ? { quaternion: session.preTransform.quaternion } : {}),
                              },
                            });
                          } else {
                            dispatch({ type: 'RESET_TRANSFORM', id: session.movingId });
                          }
                          onAlignmentReset?.(session.movingId);
                          setSession(null);
                          setPicking(false);
                        }}
                        className="!min-h-[44px] !py-1 text-xs"
                      >
                        <RotateCcw aria-hidden className="h-4 w-4 shrink-0" />
                        {copy.resetAlign}
                      </SecondaryButton>
                    </div>
                    <p className="text-xs st-faint">{copy.lockNote}</p>
                  </>
                ) : null}
                <SecondaryButton
                  onClick={() => { setSession(null); setPicking(false); }}
                  className="!min-h-[44px] !py-1 text-xs"
                >
                  {copy.stopPicking}
                </SecondaryButton>
                {/* Numeric translate entry (moving layer only, visual only). */}
                {moving && !moving.locked && moving.id !== state.referenceId ? (
                  <form
                    className="flex flex-wrap items-end gap-1.5"
                    dir="ltr"
                    onSubmit={(e) => {
                      e.preventDefault();
                      const dx = Number(move.dx); const dy = Number(move.dy); const dz = Number(move.dz);
                      if (![dx, dy, dz].every(Number.isFinite)) return;
                      const next = translatePoint(moving.transform.position, dx, dy, dz);
                      dispatch({ type: 'APPLY_TRANSFORM', id: moving.id, transform: { ...moving.transform, position: next } });
                      onTranslate?.(moving.id, next);
                      setMove({ dx: '0', dy: '0', dz: '0' });
                    }}
                  >
                    {(['dx', 'dy', 'dz'] as const).map((axis) => (
                      <label key={axis} className="flex min-h-[44px] flex-1 items-center gap-1 text-xs">
                        <span className="tnum font-bold">{axis}</span>
                        <input
                          type="number"
                          step={0.1}
                          value={move[axis]}
                          onChange={(e) => setMove((m) => ({ ...m, [axis]: e.target.value }))}
                          aria-label={`translate ${axis} (${units})`}
                          className="tnum min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                        />
                      </label>
                    ))}
                    <SecondaryButton type="submit" className="!min-h-[44px] !py-1 text-xs">
                      {copy.apply}
                    </SecondaryButton>
                  </form>
                ) : null}
              </>
            )}
            <p className="text-xs st-faint">{copy.browserLocal}</p>
            <p className="text-xs st-faint">{ICP_STATUS.available ? '' : copy.icpAbsent}</p>
          </div>
        )}
      </div>

      {/* Comparison (overlay independent prefs + metadata-dated before/after). */}
      <div className="mt-3 border-t border-[var(--border)] pt-2.5">
        <h3 className="mb-1 text-xs font-bold">{copy.compare}</h3>
        {modes.length === 0 ? (
          <p className="text-xs st-mute">{copy.needTwo}</p>
        ) : (
          <div className="flex flex-col gap-1.5 text-xs">
            <div role="group" aria-label={copy.compare} className="flex flex-wrap gap-1.5">
              {modes.map((m) => (
                <SecondaryButton
                  key={m}
                  onClick={() => setCompareMode(m)}
                  aria-pressed={compareMode === m}
                  title={m === 'overlay' ? copy.manualNote : undefined}
                  className={`!min-h-[44px] !py-1 text-xs ${compareMode === m ? '!border-[var(--accent)]' : ''}`}
                >
                  {m === 'overlay' ? copy.overlay : m === 'before-after' ? copy.beforeAfter : copy.sideBySide}
                </SecondaryButton>
              ))}
            </div>
            {compareMode === 'overlay' && selected && state.layers.length >= 2 ? (
              <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
                <span className="w-20 shrink-0 st-mute">{copy.overlay}</span>
                <select
                  value=""
                  onChange={(e) => {
                    if (!e.target.value) return;
                    const pair = pickOverlayPair(state.layers, selected.id, e.target.value);
                    if (pair) onOverlayPick?.(pair.baseId, pair.overlayId);
                    e.target.value = '';
                  }}
                  aria-label={copy.overlay}
                  className="min-h-[44px] flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  <option value="">—</option>
                  {state.layers.filter((l) => l.id !== selected.id).map((l) => (
                    <option key={l.id} value={l.id}>{l.display.label ?? l.provenance.fileName}</option>
                  ))}
                </select>
              </label>
            ) : null}
            {compareMode === 'before-after' && selected && state.layers.length >= 2 ? (
              <ul className="flex flex-col gap-1">
                {state.layers.filter((l) => l.id !== selected.id).map((l) => {
                  const ba = resolveBeforeAfter(selected, l);
                  const earlierFirst = ba.order === 'b-before-a';
                  return (
                    <li key={l.id} className="tnum text-xs st-mute" dir="ltr">
                      {earlierFirst ? `${l.id} → ${selected.id}` : `${selected.id} → ${l.id}`}
                      {!ba.dated ? ` · ${copy.undated}` : ''}
                    </li>
                  );
                })}
              </ul>
            ) : null}
            {compareMode === 'side-by-side' && selected && state.layers.length >= 2 ? (
              <label className="flex min-h-[44px] items-center gap-1.5 text-xs">
                <span className="w-20 shrink-0 st-mute">{copy.sideBySide}</span>
                <select
                  value=""
                  onChange={(e) => {
                    if (!e.target.value) return;
                    const slots = resolveSideBySide(selected, state.layers.find((l) => l.id === e.target.value) ?? null, hostHasSplit);
                    if (slots?.supported) onSideBySidePick?.(slots.slotA, slots.slotB);
                    e.target.value = '';
                  }}
                  aria-label={copy.sideBySide}
                  className="min-h-[44px] flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  <option value="">—</option>
                  {state.layers.filter((l) => l.id !== selected.id).map((l) => (
                    <option key={l.id} value={l.id}>{l.display.label ?? l.provenance.fileName}</option>
                  ))}
                </select>
              </label>
            ) : null}
            <p className="text-xs st-faint">{copy.manualNote}</p>
            {onDeviationRun ? (
              <div className="flex flex-wrap items-center gap-1.5">
                <SecondaryButton onClick={onDeviationRun} className="!min-h-[44px] !py-1 text-xs">
                  {copy.deviation}
                </SecondaryButton>
                {deviation ? (
                  <span className="tnum st-mute" dir="ltr">{formatDeviationLabel(deviation, copy.sampled)}</span>
                ) : null}
              </div>
            ) : null}
            <p className="text-xs st-faint">{copy.deviationNote}</p>
          </div>
        )}
      </div>

      <p className="mt-2 text-[0.68rem] st-faint">
        Esc clears isolate / exits picking. Axes and coordinates never mirror for RTL.
      </p>
    </section>
  );
}
