// ITEM 08 — surface-analysis results (read-only readout, no fetching).
// Renders the integrity matrix (code/severity/elements), normals, area,
// volume, warnings, and provenance. Codes render verbatim (same precedent
// as MeshIntelligence check codes); status is never color-alone (Pill pairs
// colour with a severity label). 44px targets, RTL-safe, LTR numbers.

import { useMemo } from 'react';
import { useLang } from '../../../i18n/lang';
import { Empty, Pill } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import { makeSurfaceAnalysisCopy, type SurfaceAnalysisCopy } from './copy';
import type { SurfaceRunResult, SurfaceSeverity } from './types';

export interface SurfaceAnalysisResultsProps {
  result: SurfaceRunResult | null;
  showProjected?: boolean;
  copy?: Partial<SurfaceAnalysisCopy>;
}

function severityTone(severity: SurfaceSeverity): 'err' | 'warn' | 'info' {
  if (severity === 'error') return 'err';
  if (severity === 'warning') return 'warn';
  return 'info';
}

function formatCount(n: number): string {
  return n.toLocaleString('en-US');
}

function formatFloat(n: number): string {
  if (!Number.isFinite(n)) return '--';
  return n.toFixed(3);
}

export function SurfaceAnalysisResults({ result, showProjected = true, copy: copyOverride }: SurfaceAnalysisResultsProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeSurfaceAnalysisCopy(t), ...copyOverride }), [t, copyOverride]);

  if (!result) return <Empty title={copy.title}>{copy.noData}</Empty>;

  return (
    <div className="flex flex-col gap-2">
      <div className="overflow-x-auto">
        <table className="w-full min-w-[420px] border-collapse text-xs">
          <caption className="sr-only">{copy.integrity}</caption>
          <thead>
            <tr className="border-b border-[var(--border)]">
              <th scope="col" className="px-2 py-1.5 text-start st-faint">{copy.integrity}</th>
              <th scope="col" className="px-2 py-1.5 text-start st-faint">{copy.liveResult}</th>
              <th scope="col" className="px-2 py-1.5 text-start st-faint">{copy.units}</th>
            </tr>
          </thead>
          <tbody>
            {result.integrity.map((row) => (
              <tr key={row.code} className="border-b border-[var(--border)]/60">
                <td className="px-2 py-1.5">
                  <span className="tnum block font-semibold" dir="ltr">{row.code}</span>
                  <span className="mt-0.5 block">
                    <Pill tone={severityTone(row.severity)}>{row.severity}</Pill>
                  </span>
                </td>
                <td className="tnum px-2 py-1.5 font-bold" dir="ltr">{formatCount(row.count)}</td>
                <td className="tnum px-2 py-1.5 st-faint" dir="ltr">
                  {row.sample.length > 0 ? row.sample.join(', ') : '--'}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {result.normals ? (
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
          <p className="tnum font-semibold" dir="ltr">normal-consistency</p>
          <p className="tnum mt-1 st-mute" dir="ltr">
            {formatCount(result.normals.discontinuityCount)} / {formatCount(result.normals.faceCount)} faces &gt;{' '}
            {formatFloat(result.normals.thresholdDeg)} deg
          </p>
          <p className="tnum mt-0.5 st-faint" dir="ltr">skipped {formatCount(result.normals.degenerateSkipped)} degenerate</p>
        </div>
      ) : null}

      {result.area ? (
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
          <p className="tnum font-semibold" dir="ltr">area-{result.area.scope}</p>
          <p className="tnum mt-1 st-mute" dir="ltr">
            {formatFloat(result.area.surfaceArea)} {copy.rawUnits}&#178;
          </p>
          {showProjected && result.area.projectedArea !== null ? (
            <p className="tnum mt-0.5 st-faint" dir="ltr">projected {formatFloat(result.area.projectedArea)}</p>
          ) : null}
          <p className="tnum mt-0.5 st-faint" dir="ltr">{formatCount(result.area.faceCount)} faces</p>
        </div>
      ) : null}

      {result.volume ? (
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
          <p className="tnum font-semibold" dir="ltr">volume</p>
          {result.volume.available ? (
            <p className="tnum mt-1 st-mute" dir="ltr">
              |V| {formatFloat(result.volume.absolute ?? NaN)} {copy.rawUnits}&#179;
            </p>
          ) : (
            <p className="mt-1 st-mute">
              {copy.unitsUnknown} <span className="tnum" dir="ltr">({result.volume.reason})</span>
            </p>
          )}
        </div>
      ) : null}

      {result.warnings.length > 0 ? (
        <ul className="flex flex-col gap-1">
          {result.warnings.map((w, i) => (
            <li key={i} className="rounded-[var(--r-sm)] bg-[var(--warn-soft)] px-2.5 py-1.5 text-xs text-[var(--warn)]">
              <span className="tnum" dir="ltr">{w}</span>
            </li>
          ))}
        </ul>
      ) : null}

      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5 text-xs">
        <p className="font-semibold">{copy.provenance}</p>
        <ul className="mt-1.5 flex flex-col gap-1">
          <li dir="ltr">
            <DataReadout label="analyzer" value={result.analyzerVersion} />
          </li>
          <li dir="ltr">
            <DataReadout label="source" value={`${result.source.meshId}@${result.source.geometryVersion}`} />
          </li>
        </ul>
      </div>
    </div>
  );
}
