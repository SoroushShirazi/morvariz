// ITEM 07 — measurement labels (readout chips; presentation only).
//
// Numbers + units are always LTR (`dir="ltr"` + `.tnum`); surrounding layout
// stays logical so RTL mirrors correctly. Display rounding only — full
// precision lives in the saved record and its provenance block. Stale and
// superseded records carry a text badge (never color alone); preview chips
// are visually distinct from saved chips.

import { useMemo } from 'react';
import { useLang } from '../../../i18n/lang';
import { DataReadout } from '../../../studio/ViewerChrome';
import { Pill } from '../../ui';
import type { SavedMeasurement } from './types';
import { formatDisplay } from './math';
import { makeMeasurementsCopy, type MeasurementsCopy } from './copy';

export interface MeasurementLabelsProps {
  measurements: SavedMeasurement[];
  selectedId: string | null;
  preview: { label: string; value: string; unit: string } | null;
  explodedActive: boolean;
  copy?: Partial<MeasurementsCopy>;
}

export function MeasurementLabels({
  measurements,
  selectedId,
  preview,
  explodedActive,
  copy: copyOverride,
}: MeasurementLabelsProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMeasurementsCopy(t), ...copyOverride }), [t, copyOverride]);
  const visible = measurements.filter((m) => m.visible);
  return (
    <div className="flex flex-col gap-1.5" aria-label={copy.title}>
      {preview ? (
        <div className="flex flex-wrap gap-1.5" role="status" aria-live="polite">
          <DataReadout label={copy.liveResult} value={preview.value} unit={preview.unit} className="border-dashed" />
        </div>
      ) : null}
      {visible.length === 0 && !preview ? (
        <p className="text-xs st-mute">{copy.empty}</p>
      ) : null}
      <ul className="flex flex-col gap-1.5">
        {visible.map((m) => (
          <li
            key={m.id}
            className={`flex flex-wrap items-center gap-1.5 rounded-[var(--r-sm)] border px-2 py-1.5 ${
              m.id === selectedId ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)]'
            }`}
          >
            <span className="min-w-0 flex-1 truncate text-xs font-semibold">{m.label}</span>
            <span dir="ltr" className="tnum font-mono text-xs font-semibold">
              {m.kind === 'angle' ? `${formatDisplay(m.value, 2)}°` : formatDisplay(m.value)}
              <span className="ms-1 font-normal st-faint">
                {m.kind === 'angle' ? '' : m.unitState === 'declared' ? 'mm' : copy.rawUnits}
              </span>
            </span>
            {m.stale ? <Pill tone="err">{copy.stale}</Pill> : null}
            {m.superseded ? <Pill tone="warn">{copy.superseded}</Pill> : null}
            {explodedActive ? (
              <span className="tnum text-[0.66rem] st-faint" dir="ltr">exploded-display</span>
            ) : (
              <span className="tnum text-[0.66rem] st-faint" dir="ltr">mesh-local</span>
            )}
          </li>
        ))}
      </ul>
      {visible.some((m) => m.stale) ? (
        <p className="text-[0.68rem] text-[var(--err)]">{copy.staleBody}</p>
      ) : null}
    </div>
  );
}
