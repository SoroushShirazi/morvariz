// ITEM 08 — heatmap legend (read-only readout, no fetching).
// Shows metric / unit / min / max / selection / threshold-invalid for the
// active heat mapping. Values are data (LTR, tabular); the colour bar is
// decorative (aria-hidden) — meaning never travels by colour alone because
// every stop also ships as text. Short structural labels follow the Item07
// provenance-block precedent; all sentences come from the copy prop.

import { useMemo } from 'react';
import { useLang } from '../../../i18n/lang';
import { Empty } from '../../ui';
import { HEAT_INVALID_CSS, heatCss, type HeatLegendData } from './heatmap';
import { makeSurfaceAnalysisCopy, type SurfaceAnalysisCopy } from './copy';

export interface SurfaceAnalysisLegendProps {
  legend: HeatLegendData | null;
  copy?: Partial<SurfaceAnalysisCopy>;
}

function formatFloat(n: number): string {
  if (!Number.isFinite(n)) return '--';
  return n.toFixed(3);
}

export function SurfaceAnalysisLegend({ legend, copy: copyOverride }: SurfaceAnalysisLegendProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeSurfaceAnalysisCopy(t), ...copyOverride }), [t, copyOverride]);

  if (!legend) return <Empty title={copy.liveResult}>{copy.empty}</Empty>;

  return (
    <div className="flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
      <div
        aria-hidden
        className="h-2.5 w-full rounded-[var(--r-pill)]"
        style={{ background: `linear-gradient(to right, ${heatCss(0)}, ${heatCss(0.5)}, ${heatCss(1)})` }}
      />
      <dl className="grid grid-cols-2 gap-x-3 gap-y-1">
        <dt className="st-faint">metric</dt>
        <dd className="tnum min-w-0 break-all font-semibold" dir="ltr">{legend.metric}</dd>
        <dt className="st-faint">unit</dt>
        <dd className="min-w-0 break-words">{legend.unit}</dd>
        <dt className="st-faint">min</dt>
        <dd className="tnum" dir="ltr">{formatFloat(legend.min)}</dd>
        <dt className="st-faint">max</dt>
        <dd className="tnum" dir="ltr">{formatFloat(legend.max)}</dd>
        <dt className="st-faint">selection</dt>
        <dd className="tnum min-w-0 break-all" dir="ltr">{legend.selection}</dd>
        <dt className="st-faint">threshold / invalid</dt>
        <dd className="min-w-0">
          {legend.thresholdNote ? <span>{legend.thresholdNote} · </span> : null}
          <span className="tnum" dir="ltr">
            {legend.invalidCount} invalid
          </span>{' '}
          <span aria-hidden className="inline-block h-2.5 w-2.5 rounded-full align-middle" style={{ background: HEAT_INVALID_CSS }} />
          {legend.clampedCount > 0 ? (
            <span className="tnum block st-faint" dir="ltr">{legend.clampedCount} clamped (p1/p99)</span>
          ) : null}
        </dd>
      </dl>
    </div>
  );
}
