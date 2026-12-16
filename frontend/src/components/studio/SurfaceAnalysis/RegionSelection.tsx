// ITEM 08 — face-region selection list (no picking, no fetching).
// The host owns picking (faceSelectMode / onFaceSelect); this component
// lists regions with ownership (mesh id + geometry version), face counts,
// region-boundary counts (host-computed via regionBoundaryEdges), and
// stale/invalid states. Selecting a region scopes area + heatmap; clearing
// returns to the entire mesh. 44px targets, keyboard-first, RTL-safe.

import { useMemo } from 'react';
import type { ReactNode } from 'react';
import { useLang } from '../../../i18n/lang';
import { Empty, Pill, SecondaryButton } from '../../ui';
import { makeSurfaceAnalysisCopy, type SurfaceAnalysisCopy } from './copy';
import type { FaceRegion } from './types';

export interface RegionSelectionProps {
  regions: FaceRegion[];
  selectedId: string | null;
  /** Region-boundary edge count for the selected region (host-computed). */
  boundaryEdgeCount: number | null;
  onSelect?: (id: string | null) => void;
  onClear?: (id: string) => void;
  action?: ReactNode;
  copy?: Partial<SurfaceAnalysisCopy>;
}

export function RegionSelection({
  regions,
  selectedId,
  boundaryEdgeCount,
  onSelect,
  onClear,
  action,
  copy: copyOverride,
}: RegionSelectionProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeSurfaceAnalysisCopy(t), ...copyOverride }), [t, copyOverride]);
  const selected = regions.find((r) => r.id === selectedId) ?? null;

  if (regions.length === 0) {
    return (
      <Empty title={copy.history} action={action}>
        {copy.empty}
      </Empty>
    );
  }

  return (
    <div className="flex flex-col gap-2">
      <ul className="flex max-h-80 flex-col gap-1.5 overflow-auto">
        {regions.map((region) => (
          <li
            key={region.id}
            className={`rounded-[var(--r-sm)] border px-2 py-1.5 text-xs ${
              region.id === selectedId ? 'border-[var(--accent)] bg-[var(--surface-2)]' : 'border-[var(--border)]'
            }`}
          >
            <button
              type="button"
              onClick={() => onSelect?.(region.id === selectedId ? null : region.id)}
              aria-pressed={region.id === selectedId}
              className="block min-h-[44px] w-full min-w-0 text-start"
            >
              <span className="flex flex-wrap items-center gap-1.5">
                <span className="tnum min-w-0 flex-1 truncate font-semibold" dir="ltr">{region.id}</span>
                {region.stale ? <Pill tone="warn">{copy.stale}</Pill> : null}
              </span>
              <span className="tnum mt-0.5 block st-faint" dir="ltr">
                {region.meshId} @ {region.geometryVersion} · {region.faces.length.toLocaleString('en-US')} faces
              </span>
            </button>
            {onClear ? (
              <div className="mt-1">
                <SecondaryButton type="button" className="!min-h-[44px] text-xs" onClick={() => onClear(region.id)}>
                  {copy.reset}
                </SecondaryButton>
              </div>
            ) : null}
          </li>
        ))}
      </ul>
      {selected ? (
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
          <p className="font-semibold">{copy.provenance}</p>
          <dl className="mt-1 grid grid-cols-2 gap-x-3 gap-y-1">
            <dt className="st-faint">faces</dt>
            <dd className="tnum" dir="ltr">{selected.faces.length.toLocaleString('en-US')}</dd>
            <dt className="st-faint">boundary</dt>
            <dd className="tnum" dir="ltr">{boundaryEdgeCount === null ? '--' : boundaryEdgeCount.toLocaleString('en-US')}</dd>
            <dt className="st-faint">version</dt>
            <dd className="tnum break-all" dir="ltr">{selected.geometryVersion}</dd>
          </dl>
          {selected.stale ? <p className="mt-1.5 text-[0.68rem] st-mute">{copy.staleBody}</p> : null}
        </div>
      ) : null}
    </div>
  );
}
