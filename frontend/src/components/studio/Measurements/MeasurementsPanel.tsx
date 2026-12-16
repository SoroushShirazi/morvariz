// ITEM 07 — measurements management panel (list/group/rename/show/delete/
// recalc/details/filter). Host-owned data: the panel never fetches — the host
// passes saved records + callbacks that hit the existing Studio / Precision
// endpoints. Five states: loading / empty / error / permission / success.
// Archive-instead-of-delete; recalc = server recomputation (never a client
// value). 44px targets, keyboard-first, RTL-safe, reduced-motion safe.

import { useMemo, useState } from 'react';
import { Eye, EyeOff, Pencil, RotateCw } from 'lucide-react';
import { useLang } from '../../../i18n/lang';
import { Empty, ErrorBox, SecondaryButton, Skeleton, TextInput } from '../../ui';
import { DataReadout } from '../../../studio/ViewerChrome';
import { MeasurementLabels } from './MeasurementLabels';
import type { SavedMeasurement } from './types';
import { filterMeasurements } from './store';
import { formatDisplay } from './math';
import { VISIBLE_VS_SOURCE_NOTE } from './integration';
import { makeMeasurementsCopy, type MeasurementsCopy } from './copy';

export interface MeasurementsPanelProps {
  measurements: SavedMeasurement[];
  selectedId: string | null;
  groups: { id: string; name: string }[];
  loading?: boolean;
  error?: unknown;
  canWrite?: boolean;
  permissionHint?: string | null;
  filter?: string;
  groupFilter?: string | null;
  explodedActive?: boolean;
  onSelect?: (id: string | null) => void;
  onRename?: (id: string, label: string) => void;
  onToggleVisibility?: (id: string) => void;
  onDelete?: (id: string) => void;
  onRecalc?: (id: string) => void;
  onFilterChange?: (filter: string) => void;
  onGroupFilterChange?: (groupId: string | null) => void;
  onRetry?: () => void;
  copy?: Partial<MeasurementsCopy>;
}

export function MeasurementsPanel({
  measurements,
  selectedId,
  groups,
  loading = false,
  error = null,
  canWrite = false,
  permissionHint = null,
  filter = '',
  groupFilter = null,
  explodedActive = false,
  onSelect,
  onRename,
  onToggleVisibility,
  onDelete,
  onRecalc,
  onFilterChange,
  onGroupFilterChange,
  onRetry,
  copy: copyOverride,
}: MeasurementsPanelProps) {
  const { t } = useLang();
  const copy = useMemo(() => ({ ...makeMeasurementsCopy(t), ...copyOverride }), [t, copyOverride]);
  const [renamingId, setRenamingId] = useState<string | null>(null);
  const [renameText, setRenameText] = useState('');
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);

  const rows = useMemo(
    () => filterMeasurements(measurements, filter, groupFilter),
    [measurements, filter, groupFilter],
  );
  const selected = measurements.find((m) => m.id === selectedId) ?? null;

  if (loading) return <Skeleton lines={3} />;
  if (error) return <ErrorBox error={error} onRetry={onRetry} />;
  if (!canWrite && permissionHint) {
    return (
      <div className="flex flex-col gap-2">
        <Empty title={copy.history}>{permissionHint}</Empty>
        <MeasurementLabels measurements={measurements} selectedId={selectedId} preview={null} explodedActive={explodedActive} copy={copy} />
      </div>
    );
  }

  function commitRename(id: string) {
    const label = renameText.trim();
    if (label.length === 0 || !onRename) return;
    onRename(id, label);
    setRenamingId(null);
    setRenameText('');
  }

  return (
    <div className="flex flex-col gap-2">
      <div className="flex flex-wrap items-center gap-1.5">
        <TextInput
          value={filter}
          onChange={(e) => onFilterChange?.(e.target.value)}
          placeholder={copy.history}
          aria-label={copy.history}
          className="min-w-0 flex-1 !min-h-[44px] text-xs"
        />
        <select
          value={groupFilter ?? ''}
          onChange={(e) => onGroupFilterChange?.(e.target.value || null)}
          aria-label="group"
          className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2 text-xs"
        >
          <option value="">all</option>
          {groups.map((g) => (
            <option key={g.id} value={g.id}>{g.name}</option>
          ))}
        </select>
      </div>

      {rows.length === 0 ? (
        <Empty title={copy.history}>{copy.empty}</Empty>
      ) : (
        <ul className="flex max-h-80 flex-col gap-1.5 overflow-auto">
          {rows.map((m) => (
            <li
              key={m.id}
              className={`rounded-[var(--r-sm)] border px-2 py-1.5 text-xs ${
                m.id === selectedId ? 'border-[var(--accent)] bg-[var(--surface-2)]' : 'border-[var(--border)]'
              }`}
            >
              {renamingId === m.id ? (
                <div className="flex items-center gap-1.5">
                  <TextInput
                    value={renameText}
                    onChange={(e) => setRenameText(e.target.value)}
                    aria-label={copy.rename}
                    autoFocus
                    maxLength={80}
                    className="min-w-0 flex-1 !min-h-[44px] text-xs"
                    onKeyDown={(e) => {
                      if (e.key === 'Enter') commitRename(m.id);
                      if (e.key === 'Escape') { setRenamingId(null); setRenameText(''); }
                    }}
                  />
                  <SecondaryButton
                    type="button"
                    className="!min-h-[44px] text-xs"
                    disabled={renameText.trim().length === 0}
                    onClick={() => commitRename(m.id)}
                  >
                    {copy.save}
                  </SecondaryButton>
                </div>
              ) : (
                <button
                  type="button"
                  onClick={() => onSelect?.(m.id === selectedId ? null : m.id)}
                  aria-pressed={m.id === selectedId}
                  className="block min-w-0 w-full text-start"
                >
                  <span className="block truncate font-semibold">{m.label}</span>
                  <span className="tnum mt-0.5 block text-[0.68rem] st-faint" dir="ltr">
                    {m.kind} · {formatDisplay(m.value, m.kind === 'angle' ? 2 : 3)}
                    {m.kind === 'angle' ? '°' : m.unitState === 'declared' ? ' mm' : ''} · {m.anchors.length} pts · {m.id.slice(0, 8)}
                  </span>
                </button>
              )}
              <div className="mt-1 flex flex-wrap items-center gap-1.5">
                <SecondaryButton
                  type="button"
                  className="!min-h-[44px] !px-2 !py-1 text-xs"
                  aria-pressed={m.visible}
                  title={m.visible ? 'hide' : 'show'}
                  onClick={() => onToggleVisibility?.(m.id)}
                >
                  {m.visible ? <Eye aria-hidden className="h-3.5 w-3.5" /> : <EyeOff aria-hidden className="h-3.5 w-3.5" />}
                </SecondaryButton>
                {canWrite ? (
                  <>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[44px] !px-2 !py-1 text-xs"
                      title={copy.rename}
                      onClick={() => { setRenamingId(m.id); setRenameText(m.label); }}
                    >
                      <Pencil aria-hidden className="h-3.5 w-3.5" />
                    </SecondaryButton>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[44px] !px-2 !py-1 text-xs"
                      title="recalc"
                      onClick={() => onRecalc?.(m.id)}
                    >
                      <RotateCw aria-hidden className="h-3.5 w-3.5" />
                    </SecondaryButton>
                    {confirmDeleteId === m.id ? (
                      <>
                        <SecondaryButton
                          type="button"
                          className="!min-h-[44px] !px-2 !py-1 text-xs text-[var(--err)]"
                          onClick={() => { onDelete?.(m.id); setConfirmDeleteId(null); }}
                        >
                          {copy.delete}
                        </SecondaryButton>
                        <SecondaryButton
                          type="button"
                          className="!min-h-[44px] !px-2 !py-1 text-xs"
                          onClick={() => setConfirmDeleteId(null)}
                        >
                          {copy.cancel}
                        </SecondaryButton>
                      </>
                    ) : (
                      <button
                        type="button"
                        onClick={() => setConfirmDeleteId(m.id)}
                        aria-label={`${copy.delete}: ${m.label}`}
                        className="inline-flex min-h-[44px] items-center px-2 text-xs text-[var(--err)]"
                      >
                        {copy.delete}
                      </button>
                    )}
                  </>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
      )}

      {selected ? (
        <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
          <p className="font-semibold">{copy.provenance}</p>
          <dl className="mt-1 grid grid-cols-2 gap-x-3 gap-y-1">
            <dt className="st-faint">kind</dt><dd className="tnum" dir="ltr">{selected.kind}</dd>
            <dt className="st-faint">frame</dt><dd className="tnum" dir="ltr">{selected.anchors[0]?.frame ?? 'mesh-local'}</dd>
            <dt className="st-faint">unit</dt>
            <dd>{selected.unitState === 'declared' ? copy.declaredMm : copy.rawUnits}</dd>
            <dt className="st-faint">version</dt>
            <dd className="tnum break-all" dir="ltr">{selected.anchors[0]?.geometryVersion ?? '—'}</dd>
          </dl>
          <ul className="mt-1.5 flex flex-col gap-1">
            {selected.anchors.map((a, i) => (
              <li key={a.id} dir="ltr">
                <DataReadout
                  label={`p${i + 1}`}
                  value={`${a.local.x.toFixed(6)}, ${a.local.y.toFixed(6)}, ${a.local.z.toFixed(6)}`}
                />
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      <p className="text-[0.68rem] st-faint">{VISIBLE_VS_SOURCE_NOTE}</p>
    </div>
  );
}
