// ITEM 02 — Tooth Selection, STEP C: 2D arch map (single source: the selection store).
//
// Geography: anatomical LTR grid (patient-right on the viewer's left) inside a
// `dir="ltr"` island; FDI codes are LTR `.tnum` islands. Surrounding prose (arch names,
// patient-right/left markers) keeps page direction via `dir="auto"`.
// Keyboard: roving tabindex across all tooth buttons; Enter/Space selects; arrows move
// in DOM order; Home/End jump to the ends. Reduced-motion: no entrance animation, no
// hover transform — state changes are instant (the global reduced-motion guard in
// index.css additionally zeroes transitions).

import { useRef } from 'react';
import type { KeyboardEvent as ReactKeyboardEvent } from 'react';
import { Empty, ErrorBox, Loading, SegmentedControl } from '../../ui';
import { useLang } from '../../../i18n/lang';
import { archDisplayRows, resolveToothStatus, screenReaderLabel } from './fdi';
import type { Dentition, ToothCaseContext, ToothDescriptor, ToothNotation } from './fdi';
import { DEFAULT_SELECTION_STRINGS, kindLabel, statusLabel } from './labels';
import type { ToothSelectionStrings } from './labels';
import { ToothButton } from './ToothButton';
import { EMPTY_CASE_CONTEXT } from './fdi';

export type MapViewState = 'loading' | 'empty' | 'error' | 'permission' | 'success';

function QuadrantGroup({
  id,
  label,
  teeth,
  selected,
  focusCode,
  statusOf,
  onSelect,
  onFocusCode,
  onHoverCode,
  onKeyNav,
  strings,
  notation,
}: {
  id: string;
  label: string;
  teeth: ToothDescriptor[];
  selected: ReadonlySet<string>;
  focusCode: string | null;
  statusOf: (code: string) => ReturnType<typeof resolveToothStatus>;
  onSelect: (code: string) => void;
  onFocusCode: (code: string) => void;
  onHoverCode: (code: string | null) => void;
  onKeyNav: (event: ReactKeyboardEvent<HTMLButtonElement>, code: string) => void;
  strings: ToothSelectionStrings;
  notation: ToothNotation;
}) {
  const { t } = useLang();
  return (
    <div className="flex flex-col gap-1">
      <span className="text-[0.6rem] font-bold uppercase tracking-[0.14em] st-faint">{label}</span>
      <div className="flex gap-0.5 sm:gap-1" dir="ltr" role="group" aria-label={label}>
        {teeth.map((tooth) => {
          const status = statusOf(tooth.code);
          return (
            <ToothButton
              key={`${id}-${tooth.code}`}
              tooth={tooth}
              kindLabel={kindLabel(t, tooth.kind)}
              status={status}
              statusLabel={statusLabel(t, status, strings)}
              selected={selected.has(tooth.code)}
              tabIndex={focusCode === tooth.code ? 0 : -1}
              onSelect={onSelect}
              onFocusCode={onFocusCode}
              onHoverCode={onHoverCode}
              onKeyNavigate={onKeyNav}
              notation={notation}
            />
          );
        })}
      </div>
    </div>
  );
}

export function ToothArchMap({
  dentition,
  onDentitionChange,
  caseContext = EMPTY_CASE_CONTEXT,
  selected,
  focused,
  onSelect,
  onFocusCode,
  onHoverCode,
  viewState = 'success',
  error,
  onRetry,
  strings = DEFAULT_SELECTION_STRINGS,
  notation = 'fdi',
}: {
  dentition: Dentition;
  onDentitionChange: (dentition: Dentition) => void;
  caseContext?: ToothCaseContext;
  /** Selected FDI codes (single source: the store). */
  selected: string[];
  focused: string | null;
  onSelect: (code: string) => void;
  onFocusCode: (code: string) => void;
  onHoverCode: (code: string | null) => void;
  viewState?: MapViewState;
  error?: unknown;
  onRetry?: () => void;
  strings?: ToothSelectionStrings;
  /** Display-only notation; selection remains canonical FDI. */
  notation?: ToothNotation;
}) {
  const { t } = useLang();
  const containerRef = useRef<HTMLDivElement>(null);
  const rows = archDisplayRows(dentition);
  const ordered: ToothDescriptor[] = [...rows.upperRight, ...rows.upperLeft, ...rows.lowerLeft, ...rows.lowerRight];
  const selectedSet = new Set(selected);
  const statusOf = (code: string) => resolveToothStatus(code, caseContext);
  const focusCode =
    focused && ordered.some((tooth) => tooth.code === focused)
      ? focused
      : (selected.find((code) => ordered.some((tooth) => tooth.code === code)) ?? ordered[0]?.code ?? null);

  function onKeyNav(event: ReactKeyboardEvent<HTMLButtonElement>, code: string) {
    const keys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End'];
    if (!keys.includes(event.key)) return;
    const buttons = Array.from(containerRef.current?.querySelectorAll<HTMLButtonElement>('button[data-tooth]') ?? []);
    if (buttons.length === 0) return;
    const index = buttons.findIndex((button) => button.dataset.tooth === code);
    if (index < 0) return;
    let next = index;
    if (event.key === 'ArrowLeft' || event.key === 'ArrowUp') next = index - 1;
    else if (event.key === 'ArrowRight' || event.key === 'ArrowDown') next = index + 1;
    else if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = buttons.length - 1;
    event.preventDefault();
    const target = buttons[(next + buttons.length) % buttons.length];
    target?.focus();
  }

  if (viewState === 'loading') return <Loading />;
  if (viewState === 'error') return <ErrorBox error={error} onRetry={onRetry} />;
  if (viewState === 'permission') {
    return (
      <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-4 text-sm st-mute" role="note">
        {t.errForbidden}
      </div>
    );
  }
  if (viewState === 'empty' || ordered.length === 0) {
    return <Empty title={t.chartDetails}>{t.chartEmptyDentition}</Empty>;
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <SegmentedControl
        label={t.chartDentitionLabel}
        value={dentition}
        onChange={onDentitionChange}
        options={[
          { value: 'permanent', label: t.chartPermanent },
          { value: 'deciduous', label: t.chartDeciduous },
        ]}
      />
      <div ref={containerRef} role="region" aria-label={t.dentalChart} className="flex min-w-max flex-col gap-2" dir="ltr">
        <span className="sr-only">{strings.selectHint}</span>
        <div className="flex items-center justify-between px-1 text-[0.62rem] font-semibold uppercase tracking-[0.14em] st-faint">
          <span dir="auto">{t.chartPatientRight}</span>
          <span dir="auto">{t.chartUpperArch}</span>
          <span dir="auto">{t.chartPatientLeft}</span>
        </div>
        <div className="flex items-start justify-center gap-2 sm:gap-5">
          <QuadrantGroup
            id="ur"
            label={t.chartUpperRight}
            teeth={rows.upperRight}
            selected={selectedSet}
            focusCode={focusCode}
            statusOf={statusOf}
            onSelect={onSelect}
            onFocusCode={onFocusCode}
            onHoverCode={onHoverCode}
            onKeyNav={onKeyNav}
            strings={strings}
            notation={notation}
          />
          <QuadrantGroup
            id="ul"
            label={t.chartUpperLeft}
            teeth={rows.upperLeft}
            selected={selectedSet}
            focusCode={focusCode}
            statusOf={statusOf}
            onSelect={onSelect}
            onFocusCode={onFocusCode}
            onHoverCode={onHoverCode}
            onKeyNav={onKeyNav}
            strings={strings}
            notation={notation}
          />
        </div>
        <div className="flex items-center gap-3 py-0.5" aria-hidden>
          <span className="h-px flex-1 bg-[var(--border)]" />
          <span className="text-[0.6rem] font-bold uppercase tracking-[0.18em] st-faint">R</span>
          <span className="h-0.5 w-10 rounded-full bg-[var(--border-strong)]" />
          <span className="text-[0.6rem] font-bold uppercase tracking-[0.18em] st-faint">L</span>
          <span className="h-px flex-1 bg-[var(--border)]" />
        </div>
        <div className="flex items-start justify-center gap-2 sm:gap-5">
          <QuadrantGroup
            id="ll"
            label={t.chartLowerLeft}
            teeth={rows.lowerLeft}
            selected={selectedSet}
            focusCode={focusCode}
            statusOf={statusOf}
            onSelect={onSelect}
            onFocusCode={onFocusCode}
            onHoverCode={onHoverCode}
            onKeyNav={onKeyNav}
            strings={strings}
            notation={notation}
          />
          <QuadrantGroup
            id="lr"
            label={t.chartLowerRight}
            teeth={rows.lowerRight}
            selected={selectedSet}
            focusCode={focusCode}
            statusOf={statusOf}
            onSelect={onSelect}
            onFocusCode={onFocusCode}
            onHoverCode={onHoverCode}
            onKeyNav={onKeyNav}
            strings={strings}
            notation={notation}
          />
        </div>
        <div className="flex items-center justify-between px-1 text-[0.62rem] st-faint">
          <span dir="auto">{t.chartPatientRight}</span>
          <span dir="auto">{t.chartLowerArch}</span>
          <span dir="auto">{t.chartPatientLeft}</span>
        </div>
      </div>
      <p className="sr-only" role="status">
        {ordered
          .filter((tooth) => selectedSet.has(tooth.code))
          .map((tooth) => screenReaderLabel(t, tooth))
          .join('; ')}
      </p>
      <div className="flex flex-wrap items-center gap-x-4 gap-y-2" aria-label={t.chartLegend}>
        <span className="text-[0.62rem] font-bold uppercase tracking-[0.14em] st-faint">{t.chartLegend}</span>
        <span className="inline-flex items-center gap-1.5 text-xs st-mute">
          <span aria-hidden className="inline-block h-3.5 w-3.5 rounded-[3px] border border-[var(--border)] bg-transparent" />
          {statusLabel(t, 'anatomical', strings)}
        </span>
        <span className="inline-flex items-center gap-1.5 text-xs st-mute">
          <span aria-hidden className="inline-block h-3.5 w-3.5 rounded-[3px] border border-[var(--accent)] bg-[var(--accent-soft)]" />
          {t.chartLegendRecorded}
        </span>
        <span className="inline-flex items-center gap-1.5 text-xs st-mute">
          <span aria-hidden className="inline-block h-3.5 w-3.5 rounded-[3px] border border-[var(--craft)] bg-[var(--craft-soft)] shadow-[0_0_0_2px_var(--craft)]" />
          {t.chartLegendSelected}
        </span>
      </div>
    </div>
  );
}
