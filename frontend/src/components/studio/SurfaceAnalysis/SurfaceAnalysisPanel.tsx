// ITEM 08 — surface-analysis panel (categories, source, config, run/cancel,
// progress, results, warnings, unsupported). Host-owned data: the panel never
// fetches and never touches the scene — the host passes geometry provenance,
// the session state, and callbacks that run the pure engine (surfaceAnalysis)
// in chunks with real progress. Five states: loading / empty / error /
// permission / success (plus stale marking on the result). Analysis-only: no
// geometry is ever modified. 44px targets, keyboard-first, RTL-safe,
// reduced-motion safe (decorative motion is motion-safe only).

import { useMemo } from 'react';
import type { ReactNode } from 'react';
import { useLang } from '../../../i18n/lang';
import {
  Button,
  Empty,
  ErrorBox,
  Field,
  Pill,
  SecondaryButton,
  Select,
  Skeleton,
  TextInput,
} from '../../ui';
import { SUPPORTED_METRICS, UNSUPPORTED_METRICS } from './metricConfigs';
import { makeSurfaceAnalysisCopy, type SurfaceAnalysisCopy } from './copy';
import { SurfaceAnalysisResults } from './SurfaceAnalysisResults';
import type { HeatNormalization, SurfaceMetricKind, SurfaceRunResult } from './types';
import type { SurfaceSessionState } from './store';

export interface SurfaceAnalysisPanelProps {
  meshId: string | null;
  geometryVersion: string | null;
  faceCount: number;
  session: SurfaceSessionState;
  result: SurfaceRunResult | null;
  loading?: boolean;
  error?: unknown;
  canAnalyze?: boolean;
  permissionHint?: string | null;
  regionSlot?: ReactNode;
  heatSlot?: ReactNode;
  onToggleMetric?: (metric: SurfaceMetricKind) => void;
  onThresholdChange?: (thresholdDeg: number) => void;
  onNormalizationChange?: (mode: HeatNormalization) => void;
  onProjectedChange?: (show: boolean) => void;
  onBeginRun?: () => void;
  onCancelRun?: () => void;
  onRetry?: () => void;
  copy?: Partial<SurfaceAnalysisCopy>;
}

const INTEGRITY_KINDS: SurfaceMetricKind[] = [
  'invalid-coords',
  'degenerate',
  'boundary',
  'non-manifold',
  'winding',
  'components',
  'isolated-verts',
];
const NORMALS_KINDS: SurfaceMetricKind[] = ['face-normals', 'vertex-normals', 'normal-consistency'];
const AREA_KINDS: SurfaceMetricKind[] = ['area-entire', 'area-region', 'area-component', 'volume'];

function MetricGroup({
  title,
  kinds,
  selected,
  onToggle,
}: {
  title: string;
  kinds: SurfaceMetricKind[];
  selected: SurfaceMetricKind[];
  onToggle?: (metric: SurfaceMetricKind) => void;
}) {
  const supported = SUPPORTED_METRICS.filter((m) => kinds.includes(m.kind));
  return (
    <fieldset className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
      <legend className="px-1 text-xs font-bold">{title}</legend>
      <div className="flex flex-col gap-1">
        {supported.map((m) => {
          const on = selected.includes(m.kind);
          return (
            <label key={m.kind} className="flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] px-2 hover:bg-[var(--surface-tint)]">
              <input
                type="checkbox"
                checked={on}
                onChange={() => onToggle?.(m.kind)}
                className="h-4 w-4 shrink-0 accent-[var(--accent)]"
              />
              <span className="tnum min-w-0 flex-1 truncate text-xs font-medium" dir="ltr">{m.kind}</span>
              <span className="tnum shrink-0 text-[0.65rem] st-faint" dir="ltr">{m.algorithm}</span>
            </label>
          );
        })}
      </div>
    </fieldset>
  );
}

export function SurfaceAnalysisPanel({
  meshId,
  geometryVersion,
  faceCount,
  session,
  result,
  loading = false,
  error = null,
  canAnalyze = false,
  permissionHint = null,
  regionSlot,
  heatSlot,
  onToggleMetric,
  onThresholdChange,
  onNormalizationChange,
  onProjectedChange,
  onBeginRun,
  onCancelRun,
  onRetry,
  copy: copyOverride,
}: SurfaceAnalysisPanelProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeSurfaceAnalysisCopy(t), ...copyOverride }), [t, copyOverride]);
  const running = session.status === 'running';
  const progress = session.progress;

  if (loading) return <Skeleton lines={3} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canAnalyze && permissionHint) {
    return <Empty title={copy.title}>{permissionHint}</Empty>;
  }
  if (!meshId) return <Empty title={copy.title}>{copy.noModels}</Empty>;

  return (
    <div className="flex flex-col gap-2">
      <div className="flex flex-wrap items-center gap-1.5 text-xs">
        <span className="st-faint">{copy.source}</span>
        <span className="tnum min-w-0 flex-1 truncate font-semibold" dir="ltr">
          {meshId} @ {geometryVersion ?? '--'}
        </span>
        <span className="tnum st-faint" dir="ltr">{faceCount.toLocaleString('en-US')} faces</span>
        {session.stale ? <Pill tone="warn">{copy.stale}</Pill> : null}
      </div>
      {session.stale ? <p className="text-xs st-mute">{copy.staleBody}</p> : null}

      <MetricGroup title={copy.integrity} kinds={INTEGRITY_KINDS} selected={session.metrics} onToggle={onToggleMetric} />
      <MetricGroup title={copy.normals} kinds={NORMALS_KINDS} selected={session.metrics} onToggle={onToggleMetric} />
      <MetricGroup title={copy.areaVolume} kinds={AREA_KINDS} selected={session.metrics} onToggle={onToggleMetric} />

      <div className="grid gap-2 sm:grid-cols-3">
        <Field label="threshold-deg">
          <TextInput
            type="number"
            min={1}
            max={90}
            step={1}
            value={session.config.normalThresholdDeg}
            onChange={(e) => onThresholdChange?.(Number(e.target.value))}
            className="tnum text-xs"
          />
        </Field>
        <Field label="normalization">
          <Select
            value={session.config.normalization}
            onChange={(e) => onNormalizationChange?.(e.target.value as HeatNormalization)}
            className="text-xs"
          >
            <option value="minmax">minmax</option>
            <option value="p1p99">p1p99</option>
          </Select>
        </Field>
        <label className="flex min-h-[44px] cursor-pointer items-center gap-2 self-end rounded-[var(--r-sm)] border border-[var(--border)] px-2 text-xs">
          <input
            type="checkbox"
            checked={session.config.showProjected}
            onChange={(e) => onProjectedChange?.(e.target.checked)}
            className="h-4 w-4 shrink-0 accent-[var(--accent)]"
          />
          <span className="tnum" dir="ltr">projected-area</span>
        </label>
      </div>

      {regionSlot}

      <div className="flex flex-wrap items-center gap-2">
        {running ? (
          <SecondaryButton type="button" onClick={() => onCancelRun?.()} className="text-xs">
            {copy.cancel}
          </SecondaryButton>
        ) : (
          <Button type="button" onClick={() => onBeginRun?.()} disabled={!canAnalyze}>
            {result ? copy.rerun : copy.run}
          </Button>
        )}
        {running ? <span className="text-xs st-mute">{copy.running}</span> : null}
      </div>

      {running ? (
        progress && progress.total !== null ? (
          <div
            role="progressbar"
            aria-valuemin={0}
            aria-valuemax={progress.total}
            aria-valuenow={Math.min(progress.processed, progress.total)}
            aria-label={copy.running}
            className="flex flex-col gap-1"
          >
            <div className="h-1.5 w-full overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg-deep)]">
              <div
                className="h-full rounded-[var(--r-pill)] bg-[var(--accent)]"
                style={{ width: `${progress.total > 0 ? Math.min(100, (progress.processed / progress.total) * 100) : 0}%` }}
              />
            </div>
            <p className="tnum text-[0.68rem] st-faint" dir="ltr">
              {progress.processed.toLocaleString('en-US')} / {progress.total.toLocaleString('en-US')}
            </p>
          </div>
        ) : (
          <div role="status" className="flex items-center gap-2 py-1">
            <span className="dl-loading-rail"><span className="dl-loading-rail-fill" /></span>
            <span className="text-xs st-mute">{copy.loading}</span>
          </div>
        )
      ) : null}

      {result ? <SurfaceAnalysisResults result={result} showProjected={session.config.showProjected} copy={copy} /> : null}

      {heatSlot}

      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
        <p className="text-xs font-bold">{copy.unsupportedTitle}</p>
        <p className="mt-0.5 text-[0.68rem] st-mute">{copy.unsupportedBody}</p>
        <ul className="mt-1.5 flex flex-col gap-1">
          {UNSUPPORTED_METRICS.map((u) => (
            <li key={u.kind} className="text-xs st-mute">
              <span className="tnum font-semibold" dir="ltr">{u.kind}</span>
              <span className="tnum ms-1.5 st-faint" dir="ltr">{u.reason}</span>
            </li>
          ))}
        </ul>
        <p className="mt-1.5 text-[0.68rem] st-faint">{copy.selfIntersection}</p>
        <p className="mt-0.5 text-[0.68rem] st-faint">{copy.unitsUnknown}</p>
        <p className="mt-0.5 text-[0.68rem] st-faint">{copy.limits}</p>
      </div>
      <p className="text-[0.68rem] st-faint">{copy.viewerHint}</p>
    </div>
  );
}
