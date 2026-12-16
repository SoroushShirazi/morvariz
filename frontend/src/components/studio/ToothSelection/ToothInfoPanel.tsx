// ITEM 02 — Tooth Selection, STEP D: info panel synced 1:1 with the arch map.
//
// Reads the same store state (selected/focused/status) the map writes — the two can
// never disagree. Shows FDI identity (LTR island), dentition/arch/quadrant/position/
// kind, the case-aware status with a text label (never color-only), persistence
// provenance (which existing server field a saved label would reuse), and the honest
// 3D limitation. Five states: loading / empty (no selection) / error / permission /
// success. The "invalid" status renders as a notice, never as a tooth.

import { Empty, ErrorBox, Loading, Pill, SecondaryButton } from '../../ui';
import type { PillTone } from '../../ui';
import { useLang, tx } from '../../../i18n/lang';
import { formatCount } from '../../../i18n/format';
import { describeFdi, resolveToothStatus } from './fdi';
import type { ToothCaseContext, ToothStatus } from './fdi';
import { EMPTY_CASE_CONTEXT } from './fdi';
import { DEFAULT_SELECTION_STRINGS, archLabel, kindLabel, statusLabel } from './labels';
import type { ToothSelectionStrings } from './labels';
import type { MapViewState } from './ToothArchMap';

const STATUS_PILL: Record<ToothStatus, PillTone> = {
  anatomical: 'mute',
  inCase: 'info',
  restoration: 'craft',
  pendingDesign: 'warn',
  blocked: 'err',
  invalid: 'err',
};

export function ToothInfoPanel({
  code,
  selected,
  caseContext = EMPTY_CASE_CONTEXT,
  viewState = 'success',
  error,
  onRetry,
  onClear,
  strings = DEFAULT_SELECTION_STRINGS,
}: {
  /** Focused/primary FDI code (single source: the store). Null = nothing selected. */
  code: string | null;
  /** Full selection set for the count line. */
  selected: string[];
  caseContext?: ToothCaseContext;
  viewState?: MapViewState;
  error?: unknown;
  onRetry?: () => void;
  onClear?: () => void;
  strings?: ToothSelectionStrings;
}) {
  const { t, lang } = useLang();

  if (viewState === 'loading') return <Loading />;
  if (viewState === 'error') return <ErrorBox error={error} onRetry={onRetry} />;
  if (viewState === 'permission') {
    return (
      <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm st-mute" role="note">
        {t.errForbidden}
      </div>
    );
  }

  const tooth = code ? describeFdi(code) : null;
  const status: ToothStatus = code ? resolveToothStatus(code, caseContext) : 'invalid';

  if (!code || !tooth) {
    return (
      <Empty title={t.chartDetails}>
        {code ? t.pfInvalidTooth : t.chartSelectTooth}
        <span className="mt-1 block text-xs st-faint">{strings.noTreatment}</span>
      </Empty>
    );
  }

  return (
    <section aria-label={t.chartDetails} className="flex min-w-0 flex-col gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <h2 className="font-display text-[1rem] font-bold tracking-tight">{t.chartDetails}</h2>
          <p className="tnum mt-0.5 text-sm st-mute" dir="ltr">
            FDI {tooth.code} · U {tooth.universal} · P {tooth.palmer}
          </p>
        </div>
        <Pill tone={STATUS_PILL[status]}>{statusLabel(t, status, strings)}</Pill>
      </div>
      <dl className="grid grid-cols-2 gap-2 text-xs">
        <div>
          <dt className="st-faint">{t.chartDentitionLabel}</dt>
          <dd className="font-semibold">{tooth.dentition === 'permanent' ? t.chartPermanent : t.chartDeciduous}</dd>
        </div>
        <div>
          <dt className="st-faint">{t.chartArch}</dt>
          <dd className="font-semibold">{archLabel(t, tooth.arch)}</dd>
        </div>
        <div>
          <dt className="st-faint">{t.chartQuadrant}</dt>
          <dd className="tnum font-semibold" dir="ltr">
            {formatCount(tooth.quadrant, lang)}
          </dd>
        </div>
        <div>
          <dt className="st-faint">{t.chartPosition}</dt>
          <dd className="tnum font-semibold" dir="ltr">
            {formatCount(tooth.position, lang)}
          </dd>
        </div>
        <div>
          <dt className="st-faint">{t.chartTableKind}</dt>
          <dd className="font-semibold">{kindLabel(t, tooth.kind)}</dd>
        </div>
        <div>
          <dt className="st-faint">{t.tooth}</dt>
          <dd className="tnum font-semibold" dir="ltr">
            {tooth.code}
          </dd>
        </div>
      </dl>
      {selected.length > 1 ? (
        <p className="tnum text-xs st-mute" dir="auto">
          {tx(strings.selectedCount, { count: formatCount(selected.length, lang) })}:{' '}
          <span dir="ltr">{selected.join(', ')}</span>
        </p>
      ) : null}
      <p className="text-xs st-faint">{strings.syncModelOnly}</p>
      <p className="text-xs st-faint">{strings.noTreatment}</p>
      <p className="text-xs st-faint">{strings.provenance}</p>
      {onClear && selected.length > 0 ? (
        <div>
          <SecondaryButton onClick={onClear}>{strings.clearSelection}</SecondaryButton>
        </div>
      ) : null}
    </section>
  );
}
