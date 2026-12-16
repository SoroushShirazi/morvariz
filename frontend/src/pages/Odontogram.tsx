// MP12 dental anatomy chart: a derived view of persisted case lines.
// FDI is the stored identity; Universal and Palmer are display-only notations supplied by the
// server. The chart is always laid out anatomically LTR (patient right on the viewer's left) even
// in FA/AR RTL UI. All clinical facts come from the API payload — an empty tooth means
// "no recorded item", never "healthy" or "no finding".

import { useRef } from 'react';
import type { KeyboardEvent as ReactKeyboardEvent } from 'react';
import { SegmentedControl } from '../components/ui';
import { tx, useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';

export type Notation = 'FDI' | 'Universal' | 'Palmer';
export type DentitionView = 'permanent' | 'deciduous';
export type ChartView = 'chart' | 'table';

export interface ChartLine {
  lineId: string;
  catalogCode: string;
  catalogName: string;
  shade: string;
  shadeSystem?: string | null;
  material?: string | null;
  implantSystem?: string | null;
  implantComponentRef?: string | null;
  prosthesisGroupId?: string | null;
  unitRole?: string | null;
  quantity: number;
  status: string;
  notes?: string | null;
  catalogCategory?: string | null;
  catalogIsActive?: boolean;
}

export interface ChartTooth {
  code: string;
  dentition: DentitionView | string;
  arch: 'maxilla' | 'mandible' | string;
  quadrant: number;
  position: number;
  kind: string;
  universal: string;
  palmer: string;
  lines: ChartLine[];
  hasLines?: boolean;
}

export interface ChartAsset {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
  role?: string | null;
  createdAtUtc: string;
}

export interface CaseChart {
  caseId: string;
  caseNumber: string;
  numberingSystem: string;
  permanentToothCount: number;
  deciduousToothCount: number;
  teeth: ChartTooth[];
  unmappedLines: ChartLine[];
  lineCount: number;
  teethWithLines: number;
  caseStatus: string;
  activeLines: number;
  cancelledLines: number;
  canAddItems: boolean;
  assets: ChartAsset[];
}

export function notationValue(tooth: ChartTooth, notation: Notation): string {
  return notation === 'Universal' ? tooth.universal : notation === 'Palmer' ? tooth.palmer : tooth.code;
}

export function toothKindLabel(t: Record<string, string>, kind: string): string {
  if (kind === 'incisor') return t.kindIncisor;
  if (kind === 'canine') return t.kindCanine;
  if (kind === 'premolar') return t.kindPremolar;
  if (kind === 'molar') return t.kindMolar;
  return kind;
}

export function activeLineCount(tooth: ChartTooth): number {
  return tooth.lines.filter((line) => line.status === 'Active').length;
}

export function cancelledLineCount(tooth: ChartTooth): number {
  return tooth.lines.filter((line) => line.status === 'Cancelled').length;
}

type GlyphTone = 'empty' | 'recorded' | 'cancelled' | 'selected';

function ToothGlyph({ kind, upper, tone }: { kind: string; upper: boolean; tone: GlyphTone }) {
  const fill = tone === 'selected'
    ? 'var(--craft-soft)'
    : tone === 'recorded'
      ? 'var(--accent-soft)'
      : tone === 'cancelled'
        ? 'var(--surface-tint)'
        : 'transparent';
  const stroke = tone === 'selected'
    ? 'var(--craft)'
    : tone === 'recorded'
      ? 'var(--accent-ink)'
      : tone === 'cancelled'
        ? 'var(--ink-3)'
        : 'var(--border-strong)';

  const crown = kind === 'incisor'
    ? 'M9.6 4.4c0-1.5 1.1-2.4 2.4-2.4h4c1.3 0 2.4.9 2.4 2.4v10.4c0 3.2-1.7 5.7-4.4 7.3-2.7-1.6-4.4-4.1-4.4-7.3Z'
    : kind === 'canine'
      ? 'M14 2.4c2.9 0 4.6 1.9 4.6 4.8 0 5-2.4 9.8-4.6 13.4-2.2-3.6-4.6-8.4-4.6-13.4 0-2.9 1.7-4.8 4.6-4.8Z'
      : kind === 'premolar'
        ? 'M8.8 5.2c0-1.9 2.2-3 5.2-3s5.2 1.1 5.2 3v9.4c0 3.4-2.1 5.8-5.2 7.5-3.1-1.7-5.2-4.1-5.2-7.5Z'
        : 'M6.8 6.2c0-2.2 2.7-3.5 7.2-3.5s7.2 1.3 7.2 3.5v8.5c0 3.6-2.9 6.3-7.2 8.2-4.3-1.9-7.2-4.6-7.2-8.2Z';

  return (
    <svg viewBox="0 0 28 30" className="h-8 w-7" aria-hidden focusable="false">
      <g transform={upper ? undefined : 'translate(0 30) scale(1 -1)'}>
        <path d={crown} fill={fill} stroke={stroke} strokeWidth="1.5" strokeLinejoin="round" />
        {kind === 'premolar' ? (
          <path d="M14 5.2v10.2M9.8 12.2h8.4" fill="none" stroke={stroke} strokeWidth="0.9" opacity="0.7" />
        ) : null}
        {kind === 'molar' ? (
          <path d="M14 4.4v12.2M8 10.4h12" fill="none" stroke={stroke} strokeWidth="0.9" opacity="0.65" />
        ) : null}
        {kind === 'incisor' ? (
          <path d="M10.5 17.4h7" fill="none" stroke={stroke} strokeWidth="0.9" opacity="0.6" />
        ) : null}
      </g>
    </svg>
  );
}

function ToothButton({
  tooth,
  notation,
  selected,
  focusable,
  onSelect,
  onKeyNav,
  upper,
}: {
  tooth: ChartTooth;
  notation: Notation;
  selected: boolean;
  focusable: boolean;
  onSelect: (code: string) => void;
  onKeyNav: (event: ReactKeyboardEvent<HTMLButtonElement>, code: string) => void;
  upper: boolean;
}) {
  const { t, lang } = useLang();
  const active = activeLineCount(tooth);
  const cancelled = cancelledLineCount(tooth);
  const recorded = active > 0;
  const cancelledOnly = !recorded && cancelled > 0;
  const tone: GlyphTone = selected ? 'selected' : recorded ? 'recorded' : cancelledOnly ? 'cancelled' : 'empty';
  const label = notationValue(tooth, notation);
  const itemCount = tooth.lines.length;
  const status = recorded
    ? `${formatCount(active, lang)} ${t.chartActiveShort}`
    : cancelledOnly
      ? `${formatCount(cancelled, lang)} ${t.chartCancelledShort}`
      : t.chartLegendEmpty;

  return (
    <button
      type="button"
      data-tooth={tooth.code}
      tabIndex={focusable ? 0 : -1}
      onClick={() => onSelect(tooth.code)}
      onKeyDown={(event) => onKeyNav(event, tooth.code)}
      aria-pressed={selected}
      aria-label={`${notation} ${label} · ${toothKindLabel(t, tooth.kind)} · ${status} · ${tx(t.chartItemsCount, { count: formatCount(itemCount, lang) })}`}
      title={`${tooth.code} · ${toothKindLabel(t, tooth.kind)} · ${status}${
        tooth.lines.length > 0 ? ` · ${tooth.lines.map((line) => line.catalogName).join(', ')}` : ''
      }`}
      className={`relative flex min-h-[68px] w-9 shrink-0 flex-col items-center justify-end gap-0.5 rounded-[var(--r-sm)] border px-0.5 pb-1 pt-1.5 transition-colors sm:w-10 ${
        selected
          ? 'border-[var(--craft)] bg-[var(--craft-soft)] shadow-[0_0_0_2px_var(--craft)]'
          : recorded
            ? 'border-[var(--accent)] bg-[var(--accent-soft)] hover:border-[var(--accent-ink)]'
            : cancelledOnly
              ? 'border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] hover:border-[var(--ink-3)]'
              : 'border-transparent hover:border-[var(--border-strong)] hover:bg-[var(--surface-tint)]'
      }`}
    >
      {itemCount > 0 ? (
        <span
          aria-hidden
          className={`tnum absolute end-0.5 top-0.5 inline-flex min-h-4 min-w-4 items-center justify-center rounded-full px-1 text-[0.58rem] font-bold ${
            recorded
              ? 'bg-[var(--accent-ink)] text-[var(--surface)]'
              : 'bg-[var(--border-strong)] text-[var(--surface)]'
          }`}
        >
          {formatCount(itemCount, lang)}
        </span>
      ) : null}
      <ToothGlyph kind={tooth.kind} upper={upper} tone={tone} />
      <bdi className="tnum max-w-full truncate text-[0.6rem] font-semibold leading-none">{label}</bdi>
    </button>
  );
}

type Quadrant = { key: string; label: string; teeth: ChartTooth[] };

function QuadrantRow({
  quadrants,
  notation,
  selected,
  focusCode,
  onSelect,
  onKeyNav,
  upper,
  align,
}: {
  quadrants: Quadrant[];
  notation: Notation;
  selected: string | null;
  focusCode: string | null;
  onSelect: (code: string) => void;
  onKeyNav: (event: ReactKeyboardEvent<HTMLButtonElement>, code: string) => void;
  upper: boolean;
  align: 'top' | 'bottom';
}) {
  return (
    <div className={`flex gap-4 sm:gap-7 ${align === 'top' ? 'items-end' : 'items-start'}`}>
      {quadrants.map((quadrant) => (
        <div key={quadrant.key} className="flex flex-col gap-1">
          {align === 'top' ? (
            <span className="text-[0.6rem] font-bold uppercase tracking-[0.14em] st-faint">{quadrant.label}</span>
          ) : null}
          <div className="flex gap-0.5 sm:gap-1" dir="ltr">
            {quadrant.teeth.map((tooth) => (
              <ToothButton
                key={tooth.code}
                tooth={tooth}
                notation={notation}
                selected={selected === tooth.code}
                focusable={focusCode === tooth.code}
                onSelect={onSelect}
                onKeyNav={onKeyNav}
                upper={upper}
              />
            ))}
          </div>
          {align === 'bottom' ? (
            <span className="text-[0.6rem] font-bold uppercase tracking-[0.14em] st-faint">{quadrant.label}</span>
          ) : null}
        </div>
      ))}
    </div>
  );
}

export function Odontogram({
  chart,
  selected,
  onSelect,
  dentition = 'permanent',
  notation = 'FDI',
}: {
  chart: CaseChart;
  selected: string | null;
  onSelect: (code: string) => void;
  dentition?: DentitionView;
  notation?: Notation;
}) {
  const { t } = useLang();
  const containerRef = useRef<HTMLDivElement>(null);
  const deciduous = dentition === 'deciduous';
  const teeth = chart.teeth.filter((tooth) => tooth.dentition === dentition);
  const quadrantCodes = deciduous ? [5, 6, 7, 8] : [1, 2, 3, 4];
  const quadrant = (code: number, reverse: boolean): ChartTooth[] => {
    const rows = teeth
      .filter((tooth) => tooth.quadrant === code)
      .sort((a, b) => (reverse ? b.position - a.position : a.position - b.position));
    return rows;
  };
  const upperRight = quadrant(quadrantCodes[0], true);
  const upperLeft = quadrant(quadrantCodes[1], false);
  const lowerLeft = quadrant(quadrantCodes[2], false);
  const lowerRight = quadrant(quadrantCodes[3], true);

  const focusCode = selected && teeth.some((tooth) => tooth.code === selected)
    ? selected
    : teeth[0]?.code ?? null;

  function onKeyNav(event: ReactKeyboardEvent<HTMLButtonElement>, code: string) {
    const keys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End'];
    if (!keys.includes(event.key)) return;
    const buttons = Array.from(
      containerRef.current?.querySelectorAll<HTMLButtonElement>('button[data-tooth]') ?? [],
    );
    if (buttons.length === 0) return;
    const index = buttons.findIndex((button) => button.dataset.tooth === code);
    if (index < 0) return;
    let next = index;
    if (event.key === 'ArrowLeft' || event.key === 'ArrowUp') next = index - 1;
    else if (event.key === 'ArrowRight' || event.key === 'ArrowDown') next = index + 1;
    else if (event.key === 'Home') next = 0;
    else if (event.key === 'End') next = buttons.length - 1;
    event.preventDefault();
    buttons[(next + buttons.length) % buttons.length]?.focus();
  }

  const upperLabel = t.chartUpperArch;
  const lowerLabel = t.chartLowerArch;

  if (teeth.length === 0) {
    return <p className="py-6 text-sm st-mute">{t.chartEmptyDentition}</p>;
  }

  return (
    <div ref={containerRef} role="region" tabIndex={0} aria-label={t.dentalChart} className="flex min-w-max flex-col gap-2" dir="ltr">
      <div className="flex items-center justify-between px-1 text-[0.62rem] font-semibold uppercase tracking-[0.14em] st-faint">
        <span dir="auto">{t.chartPatientRight}</span>
        <span dir="auto" className="text-[var(--ink-3)]">{upperLabel}</span>
        <span dir="auto">{t.chartPatientLeft}</span>
      </div>

      <div className="flex items-start justify-center gap-2 sm:gap-5">
        <QuadrantRow
          quadrants={[
            { key: 'ur', label: t.chartUpperRight, teeth: upperRight },
            { key: 'ul', label: t.chartUpperLeft, teeth: upperLeft },
          ]}
          notation={notation}
          selected={selected}
          focusCode={focusCode}
          onSelect={onSelect}
          onKeyNav={onKeyNav}
          upper
          align="top"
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
        <QuadrantRow
          quadrants={[
            { key: 'lr', label: t.chartLowerRight, teeth: lowerRight },
            { key: 'll', label: t.chartLowerLeft, teeth: lowerLeft },
          ]}
          notation={notation}
          selected={selected}
          focusCode={focusCode}
          onSelect={onSelect}
          onKeyNav={onKeyNav}
          upper={false}
          align="bottom"
        />
      </div>

      <div className="flex items-center justify-between px-1 text-[0.62rem] st-faint">
        <span dir="auto">{t.chartPatientRight}</span>
        <span dir="auto" className="text-[var(--ink-3)]">{lowerLabel}</span>
        <span dir="auto">{t.chartPatientLeft}</span>
      </div>
    </div>
  );
}

export function ChartLegend() {
  const { t } = useLang();
  const items = [
    { key: 'recorded', className: 'border border-[var(--accent)] bg-[var(--accent-soft)]' },
    { key: 'cancelled', className: 'border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)]' },
    { key: 'empty', className: 'border border-[var(--border)] bg-transparent' },
    { key: 'selected', className: 'border border-[var(--craft)] bg-[var(--craft-soft)] shadow-[0_0_0_2px_var(--craft)]' },
  ] as const;
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
      <span className="text-[0.62rem] font-bold uppercase tracking-[0.14em] st-faint">{t.chartLegend}</span>
      {items.map((item) => (
        <span key={item.key} className="inline-flex items-center gap-1.5 text-xs st-mute">
          <span aria-hidden className={`inline-block h-3.5 w-3.5 rounded-[3px] ${item.className}`} />
          {item.key === 'recorded'
            ? t.chartLegendRecorded
            : item.key === 'cancelled'
              ? t.chartLegendCancelled
              : item.key === 'empty'
                ? t.chartLegendEmpty
                : t.chartLegendSelected}
        </span>
      ))}
    </div>
  );
}

export function ChartToolbar({
  dentition,
  onDentition,
  notation,
  onNotation,
  view,
  onView,
}: {
  dentition: DentitionView;
  onDentition: (value: DentitionView) => void;
  notation: Notation;
  onNotation: (value: Notation) => void;
  view?: ChartView;
  onView?: (value: ChartView) => void;
}) {
  const { t } = useLang();
  return (
    <div className="flex flex-wrap items-end gap-x-5 gap-y-3">
      <div className="flex flex-col gap-1.5">
        <span className="eyebrow">{t.chartDentitionLabel}</span>
        <SegmentedControl
          label={t.chartDentitionLabel}
          value={dentition}
          onChange={onDentition}
          options={[
            { value: 'permanent', label: t.chartPermanent },
            { value: 'deciduous', label: t.chartDeciduous },
          ]}
        />
      </div>
      <div className="flex flex-col gap-1.5">
        <span className="eyebrow">{t.chartNotation}</span>
        <SegmentedControl
          label={t.chartNotation}
          value={notation}
          onChange={onNotation}
          options={[
            { value: 'FDI', label: t.chartNotationFdi },
            { value: 'Universal', label: t.chartNotationUniversal },
            { value: 'Palmer', label: t.chartNotationPalmer },
          ]}
        />
      </div>
      {view && onView ? (
        <div className="flex flex-col gap-1.5">
          <span className="eyebrow">{t.chartViewLabel}</span>
          <SegmentedControl
            label={t.chartViewLabel}
            value={view}
            onChange={onView}
            options={[
              { value: 'chart', label: t.chartViewChart },
              { value: 'table', label: t.chartViewTable },
            ]}
          />
        </div>
      ) : null}
    </div>
  );
}

export function ToothTable({
  chart,
  dentition,
  notation,
  selected,
  onSelect,
}: {
  chart: CaseChart;
  dentition: DentitionView;
  notation: Notation;
  selected: string | null;
  onSelect: (code: string) => void;
}) {
  const { t, lang } = useLang();
  const teeth = chart.teeth
    .filter((tooth) => tooth.dentition === dentition)
    .sort((a, b) => a.quadrant - b.quadrant || a.position - b.position);

  if (teeth.length === 0) {
    return <p className="py-6 text-sm st-mute">{t.chartEmptyDentition}</p>;
  }

  return (
    <>
    <ul className="flex flex-col gap-2 md:hidden">
      {teeth.map((tooth) => {
        const active = activeLineCount(tooth);
        const cancelled = cancelledLineCount(tooth);
        return (
          <li key={tooth.code} className={`rounded-[var(--r-md)] border border-[var(--border)] p-3 ${selected === tooth.code ? 'bg-[var(--craft-soft)]' : ''}`}>
            <button
              type="button"
              onClick={() => onSelect(tooth.code)}
              aria-pressed={selected === tooth.code}
              aria-label={`${notation} ${notationValue(tooth, notation)} · ${toothKindLabel(t, tooth.kind)}`}
              className="flex min-h-[44px] w-full flex-col justify-center rounded-[var(--r-sm)] text-start"
            >
              <bdi dir="ltr" className="tnum text-base font-bold">{notationValue(tooth, notation)}</bdi>
              <span dir="ltr" className="tnum flex flex-wrap gap-x-2 text-[0.65rem] st-faint">
                <bdi>FDI {tooth.code}</bdi>
                <bdi>U {tooth.universal}</bdi>
                <bdi>P {tooth.palmer}</bdi>
              </span>
            </button>
            <dl className="mt-2 grid grid-cols-2 gap-2 text-xs">
              <div><dt className="st-faint">{t.chartTableKind}</dt><dd className="st-mute">{toothKindLabel(t, tooth.kind)}</dd></div>
              <div><dt className="st-faint">{t.chartTableArch}</dt><dd className="st-mute">{tooth.arch === 'maxilla' ? t.jawUpper : t.jawLower} · {formatCount(tooth.quadrant, lang)}</dd></div>
              <div><dt className="st-faint">{t.chartTableItems}</dt><dd className="tnum">{formatCount(tooth.lines.length, lang)}</dd></div>
              <div><dt className="st-faint">{t.chartTableStatus}</dt><dd>{tooth.lines.length === 0 ? <span className="st-faint">{t.chartLegendEmpty}</span> : <span>{active > 0 ? <span className="text-[var(--ok)]">{formatCount(active, lang)} {t.chartActiveShort}</span> : null} {cancelled > 0 ? <span className="st-faint">{formatCount(cancelled, lang)} {t.chartCancelledShort}</span> : null}</span>}</dd></div>
            </dl>
          </li>
        );
      })}
    </ul>
    <div className="hidden overflow-x-auto md:block" role="region" tabIndex={0} aria-label={t.chartTableCaption}>
      <table className="w-full min-w-[540px] border-collapse text-sm">
        <caption className="sr-only">{t.chartTableCaption}</caption>
        <thead>
          <tr className="border-b border-[var(--border)] text-start">
            <th scope="col" className="px-2 py-2 text-start text-[0.65rem] font-bold uppercase tracking-[0.12em] st-faint">
              {t.chartTableTooth} · {notation}
            </th>
            <th scope="col" className="hidden px-2 py-2 text-start text-[0.65rem] font-bold uppercase tracking-[0.12em] st-faint sm:table-cell">
              {t.chartTableKind}
            </th>
            <th scope="col" className="hidden px-2 py-2 text-start text-[0.65rem] font-bold uppercase tracking-[0.12em] st-faint md:table-cell">
              {t.chartTableArch}
            </th>
            <th scope="col" className="px-2 py-2 text-start text-[0.65rem] font-bold uppercase tracking-[0.12em] st-faint">
              {t.chartTableItems}
            </th>
            <th scope="col" className="px-2 py-2 text-start text-[0.65rem] font-bold uppercase tracking-[0.12em] st-faint">
              {t.chartTableStatus}
            </th>
          </tr>
        </thead>
        <tbody>
          {teeth.map((tooth) => {
            const active = activeLineCount(tooth);
            const cancelled = cancelledLineCount(tooth);
            return (
              <tr
                key={tooth.code}
                className={selected === tooth.code ? 'bg-[var(--craft-soft)]' : 'hover:bg-[var(--surface-tint)]'}
              >
                <td className="px-2 py-1.5">
                  <button
                    type="button"
                    onClick={() => onSelect(tooth.code)}
                    aria-pressed={selected === tooth.code}
                    aria-label={`${notation} ${notationValue(tooth, notation)} · ${toothKindLabel(t, tooth.kind)}`}
                    className="flex min-h-[44px] w-full flex-col justify-center rounded-[var(--r-sm)] px-1 text-start"
                  >
                    <bdi dir="ltr" className="tnum text-base font-bold">{notationValue(tooth, notation)}</bdi>
                    <span dir="ltr" className="tnum flex flex-wrap gap-x-2 text-[0.65rem] st-faint">
                      <bdi>FDI {tooth.code}</bdi>
                      <bdi>U {tooth.universal}</bdi>
                      <bdi>P {tooth.palmer}</bdi>
                    </span>
                  </button>
                </td>
                <td className="hidden px-2 py-1.5 text-xs st-mute sm:table-cell">{toothKindLabel(t, tooth.kind)}</td>
                <td className="hidden px-2 py-1.5 text-xs st-mute md:table-cell">
                  {tooth.arch === 'maxilla' ? t.jawUpper : t.jawLower} · {formatCount(tooth.quadrant, lang)}
                </td>
                <td className="tnum px-2 py-1.5 text-xs">{formatCount(tooth.lines.length, lang)}</td>
                <td className="px-2 py-1.5 text-xs">
                  {tooth.lines.length === 0 ? (
                    <span className="st-faint">{t.chartLegendEmpty}</span>
                  ) : (
                    <span className="flex flex-wrap gap-x-2 gap-y-0.5">
                      {active > 0 ? <span className="text-[var(--ok)]">{formatCount(active, lang)} {t.chartActiveShort}</span> : null}
                      {cancelled > 0 ? <span className="st-faint">{formatCount(cancelled, lang)} {t.chartCancelledShort}</span> : null}
                    </span>
                  )}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
    </>
  );
}
