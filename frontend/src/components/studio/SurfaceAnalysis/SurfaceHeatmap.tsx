// ITEM 08 — heatmap controls (no scene ownership, no fetching).
// Normalisation switch, invalid handling note, and original-material
// restore. The coloured attribute lives on a viewport-owned clone; restore
// drops the clone (host wiring, see integration.ts). The legend carries the
// data; the gradient bar is decorative. 44px controls, keyboard-first.

import { useMemo } from 'react';
import { useLang } from '../../../i18n/lang';
import { Field, SecondaryButton, Select } from '../../ui';
import { SurfaceAnalysisLegend } from './SurfaceAnalysisLegend';
import {
  HEATMAP_OWNERSHIP_NOTE,
  buildHeatLegend,
  type HeatMapping,
} from './heatmap';
import { makeSurfaceAnalysisCopy, type SurfaceAnalysisCopy } from './copy';
import type { HeatNormalization } from './types';

export interface SurfaceHeatmapProps {
  mapping: HeatMapping | null;
  metric: string;
  unit: string;
  selection: string;
  thresholdNote: string | null;
  normalization: HeatNormalization;
  canRestore: boolean;
  onNormalizationChange?: (mode: HeatNormalization) => void;
  onRestore?: () => void;
  copy?: Partial<SurfaceAnalysisCopy>;
}

export function SurfaceHeatmap({
  mapping,
  metric,
  unit,
  selection,
  thresholdNote,
  normalization,
  canRestore,
  onNormalizationChange,
  onRestore,
  copy: copyOverride,
}: SurfaceHeatmapProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeSurfaceAnalysisCopy(t), ...copyOverride }), [t, copyOverride]);
  const legend = useMemo(
    () => (mapping ? buildHeatLegend({ metric, unit, mapping, selection, thresholdNote }) : null),
    [mapping, metric, unit, selection, thresholdNote],
  );

  return (
    <div className="flex flex-col gap-2">
      <div className="flex flex-wrap items-end gap-2">
        <div className="min-w-0 flex-1">
          <Field label="normalization">
            <Select
              value={normalization}
              onChange={(e) => onNormalizationChange?.(e.target.value as HeatNormalization)}
              className="text-xs"
            >
              <option value="minmax">minmax</option>
              <option value="p1p99">p1p99</option>
            </Select>
          </Field>
        </div>
        <SecondaryButton type="button" disabled={!canRestore} onClick={() => onRestore?.()} className="text-xs">
          {copy.heatRestore}
        </SecondaryButton>
      </div>
      <SurfaceAnalysisLegend legend={legend} copy={copy} />
      <p className="tnum text-[0.68rem] st-faint" dir="ltr">{HEATMAP_OWNERSHIP_NOTE}</p>
      <p className="text-[0.68rem] st-faint">{copy.reviewOnly}</p>
    </div>
  );
}
