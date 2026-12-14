// Exploded View controls panel (light surface, page-panel pattern).
//
// Fully functional via props: the parent (Studio wiring, STEP C) passes the
// hook instance, whole-file models with snapshot fields, and renderable
// bounds. Parent merges `exploded.positions` into its ViewportModel lists as
// derived data (never written back), so exit restores originals
// automatically; it also calls `ViewportHandle.renderOnce()` on offsets
// change and `resetForScope(caseId)` in the case wipe effect.
//
// Copy: every label defaults to an existing dictionary key (see copy.ts);
// pass `copy` to override once dedicated `explode*` keys land.
// Coordinates are scene units rendered LTR (`.tnum`, `dir="ltr"`) — RTL never
// mirrors them. All targets are ≥44px; motion is transform/opacity only via
// the shared primitives (none custom here).

import { useMemo } from 'react';
import { Expand, Maximize2, Minimize2, RotateCcw, Crosshair, Tag, Waypoints } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { Empty, ErrorBox, SecondaryButton, Button, Skeleton } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import type { UseExplodedView } from './useExplodedView';
import type { ExplodeAxis, ExplodeCopy, ModelBounds } from './types';
import type { SnapshotSource } from './snapshots';
import { makeExplodedViewCopy } from './copy';
import { offsetLengths } from './layout';
import { selectEligibleIds } from './integration';

export interface ExplodedViewPanelModel extends SnapshotSource {
  name: string;
}

export interface ExplodedViewPanelProps {
  exploded: UseExplodedView;
  /** Whole loaded files with live snapshot fields (position/quaternion/...). */
  models: ExplodedViewPanelModel[];
  /** Renderable bounds for the eligible models (parent-computed boxes). */
  bounds: ModelBounds[];
  loading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  copy?: Partial<ExplodeCopy>;
}

const AXES: ExplodeAxis[] = ['x', 'y', 'z'];

export function ExplodedViewPanel({
  exploded,
  models,
  bounds,
  loading = false,
  error = null,
  onRetry,
  copy: copyOverride,
}: ExplodedViewPanelProps) {
  const { t } = useLang();
  const copy = useMemo(
    () => ({ ...makeExplodedViewCopy(t), ...copyOverride }),
    [t, copyOverride],
  );
  const { state, offsets } = exploded;

  const byId = useMemo(() => new Map(models.map((m) => [m.id, m])), [models]);
  const eligibleIds = useMemo(
    () => selectEligibleIds(models.map((m) => ({ id: m.id, visible: true, locked: m.locked }))),
    // Visibility for explode eligibility is the parent's scene concern: the
    // panel receives only models the parent renders, so eligibility here is
    // locked-vs-unlocked. Hidden-scene filtering stays in Studio wiring.
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [models],
  );
  const selectedModel = state.selected ? byId.get(state.selected) ?? null : null;
  const selectedLocked = !!selectedModel?.locked;
  const distances = useMemo(() => offsetLengths(offsets), [offsets]);
  const explodedCount = Object.keys(offsets).length;

  const activeAxis = state.strategy === 'axis' ? state.direction : null;

  function handleEnter() {
    const eligibleBounds = bounds.filter((b) => eligibleIds.includes(b.id));
    if (eligibleBounds.length === 0) return;
    const anchor = state.selected ?? eligibleBounds[0].id;
    exploded.enter(eligibleBounds, models, anchor);
  }

  if (loading) return <Skeleton lines={2} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (eligibleIds.length === 0 && state.mode === 'off') {
    return <Empty title={t.models}>{t.noLoadedModels}</Empty>;
  }

  return (
    <section
      aria-label={copy.title}
      aria-busy={state.animating}
      className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
    >
      <h2 className="mb-2 text-sm font-semibold">{copy.title}</h2>
      {selectedLocked ? (
        <p className="mb-2 text-xs st-mute" role="note">
          {t.lockedModel}
        </p>
      ) : null}

      <div className="flex flex-wrap items-center gap-1.5">
        {state.mode === 'off' ? (
          <Button onClick={handleEnter} disabled={eligibleIds.length === 0}>
            <Maximize2 aria-hidden className="h-4 w-4 shrink-0" />
            {copy.enter}
          </Button>
        ) : (
          <SecondaryButton onClick={() => exploded.exit()}>
            <Minimize2 aria-hidden className="h-4 w-4 shrink-0" />
            {copy.exit}
          </SecondaryButton>
        )}
        <SecondaryButton
          onClick={() => exploded.resetDefaults()}
          title={copy.resetDefaults}
          disabled={state.mode === 'off' && eligibleIds.length === 0}
        >
          <RotateCcw aria-hidden className="h-4 w-4 shrink-0" />
          {copy.resetDefaults}
        </SecondaryButton>
        <SecondaryButton
          onClick={() => state.selected && exploded.toggleIsolate(state.selected, eligibleIds)}
          aria-pressed={state.isolated !== null}
          title={copy.isolate}
          disabled={!state.selected || !eligibleIds.includes(state.selected)}
          className={state.isolated !== null ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
        >
          <Crosshair aria-hidden className="h-4 w-4 shrink-0" />
          {copy.isolate}
        </SecondaryButton>
      </div>

      <div className="mt-2.5 flex flex-col gap-2.5">
        <label className="block text-xs st-mute">
          <span className="mb-1 flex items-center justify-between gap-2">
            <span className="font-semibold">{copy.amount}</span>
            <span className="tnum font-semibold text-[var(--ink)]" dir="ltr">
              ×{state.amount.toFixed(1)} · {t.modelUnits}
            </span>
          </span>
          <input
            type="range"
            min={0}
            max={3}
            step={0.1}
            value={state.amount}
            onChange={(e) => exploded.setAmount(Number(e.target.value))}
            aria-label={copy.amount}
            dir="ltr"
            className="min-h-[44px] w-full accent-[var(--accent)]"
          />
        </label>

        <div role="group" aria-label={copy.directionGroup} className="flex flex-wrap items-center gap-1.5">
          <SecondaryButton
            onClick={() => exploded.setStrategy('radial')}
            aria-pressed={state.strategy === 'radial'}
            title={copy.radial}
            className={state.strategy === 'radial' ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
          >
            <Expand aria-hidden className="h-4 w-4 shrink-0" />
            {copy.radial}
          </SecondaryButton>
          {AXES.map((axis) => (
            <SecondaryButton
              key={axis}
              onClick={() => {
                exploded.setStrategy('axis');
                exploded.setDirection(axis);
              }}
              aria-pressed={activeAxis === axis}
              title={`${copy.directionGroup} ${axis.toUpperCase()}`}
              aria-label={`${copy.directionGroup} ${axis.toUpperCase()}`}
              className={activeAxis === axis ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
            >
              <span className="tnum font-bold" dir="ltr">
                {axis.toUpperCase()}
              </span>
            </SecondaryButton>
          ))}
        </div>

        <div role="group" aria-label={`${copy.guides} / ${copy.labels}`} className="flex flex-wrap items-center gap-1.5">
          <SecondaryButton
            onClick={() => exploded.setGuides(!state.guides)}
            aria-pressed={state.guides}
            title={copy.guides}
            className={state.guides ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
          >
            <Waypoints aria-hidden className="h-4 w-4 shrink-0" />
            {copy.guides}: {state.guides ? copy.hide : copy.show}
          </SecondaryButton>
          <SecondaryButton
            onClick={() => exploded.setLabels(!state.labels)}
            aria-pressed={state.labels}
            title={copy.labels}
            className={state.labels ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : ''}
          >
            <Tag aria-hidden className="h-4 w-4 shrink-0" />
            {copy.labels}: {state.labels ? copy.hide : copy.show}
          </SecondaryButton>
        </div>
      </div>

      {state.mode === 'on' ? (
        <div className="mt-2.5 border-t border-[var(--border)] pt-2" role="status" aria-live="polite">
          <div className="flex flex-wrap items-center gap-1.5">
            <DataReadout label={t.models} value={explodedCount} />
          </div>
          <ul className="mt-1.5 flex max-h-32 flex-col gap-1 overflow-auto">
            {Object.entries(distances).map(([id, d]) => (
              <li key={id} className="flex min-h-[44px] items-center justify-between gap-2 text-xs">
                <span className="min-w-0 flex-1 truncate" title={byId.get(id)?.name ?? id}>
                  {byId.get(id)?.name ?? id}
                </span>
                <span className="tnum shrink-0 st-mute" dir="ltr">
                  <DistanceValue value={d} unit={t.modelUnits} />
                </span>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </section>
  );
}

function DistanceValue({ value, unit }: { value: number; unit: string }) {
  if (!Number.isFinite(value)) return <>{`0.00 ${unit}`}</>;
  return <>{`${value.toFixed(2)} ${unit}`}</>;
}
