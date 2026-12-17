import * as React from 'react';
import { ChevronLeft, ChevronRight } from 'lucide-react';
import { toGregorian, toJalaali, jalaaliMonthLength } from 'jalaali-js';
import { cn } from '@/lib/utils';
import { dateLocaleOf, useLang, type Lang } from '../../i18n/lang';

/**
 * Calendar — dependency-light, RTL-native, 4-language with business calendars.
 *
 * Why not react-day-picker: `fa` must render the **Jalali** calendar (the app's
 * business-calendar policy already pins `fa-IR-u-ca-persian` everywhere else),
 * and DayPicker's internal date math is Gregorian-only. This component keeps
 * one source of truth: Gregorian `Date` values, a Jalali *view* for `fa`.
 *
 * - `mode="single"` → `onSelect(date)`
 * - `mode="range"`  → `onSelect({ from, to })`; click order never matters
 * - Keyboard: arrows (RTL-aware), Home/End (week), PageUp/PageDown (month),
 *   Enter/Space (select). Focus is roving: one tab stop for the whole grid.
 * - Range highlight uses logical corners so it mirrors in RTL.
 */

export interface CalendarRange {
  from?: Date;
  to?: Date;
}

type CalendarBaseProps = {
  /** Language drives locale, digits, direction and the Jalali view. Defaults to the active app language. */
  lang?: Lang;
  /** Initial month when uncontrolled. */
  defaultMonth?: Date;
  /** Disable individual days. */
  disabled?: (date: Date) => boolean;
  /** Content rendered under the grid (e.g. a Clear action). */
  footer?: React.ReactNode;
  className?: string;
};

type SingleProps = CalendarBaseProps & {
  mode?: 'single';
  selected?: Date;
  onSelect?: (date: Date | undefined) => void;
};

type RangeProps = CalendarBaseProps & {
  mode: 'range';
  selected?: CalendarRange;
  onSelect?: (range: CalendarRange) => void;
};

export type CalendarProps = SingleProps | RangeProps;

const WEEK_START: Record<Lang, number> = { fa: 6, ar: 6, en: 0, de: 1, ru: 1 };

const startOfDay = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate());
const toView = (d: Date, jalali: boolean): { year: number; month: number } => {
  if (!jalali) return { year: d.getFullYear(), month: d.getMonth() + 1 };
  const j = toJalaali(d.getFullYear(), d.getMonth() + 1, d.getDate());
  return { year: j.jy, month: j.jm };
};
const sameDay = (a?: Date, b?: Date) =>
  !!a && !!b && a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
const addDays = (d: Date, n: number) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);

function CalendarRoot(props: CalendarProps) {
  const { lang: langProp, defaultMonth, disabled, footer, className } = props;
  const { t, lang: appLang } = useLang();
  const lang = langProp ?? appLang;
  const locale = dateLocaleOf(lang);
  const dir = lang === 'fa' || lang === 'ar' ? 'rtl' : 'ltr';
  const jalali = lang === 'fa';
  const weekStart = WEEK_START[lang];

  const selectedFrom: Date | undefined =
    props.mode === 'range' ? props.selected?.from : (props.selected as Date | undefined);
  const selectedTo: Date | undefined =
    props.mode === 'range' ? props.selected?.to : undefined;

  const initial = startOfDay(selectedFrom ?? defaultMonth ?? new Date());
  const [view, setView] = React.useState<{ year: number; month: number }>(() => toView(initial, jalali));
  const [focused, setFocused] = React.useState<Date>(initial);

  React.useEffect(() => {
    const anchor = selectedFrom ?? defaultMonth;
    if (!anchor) return;
    const d = startOfDay(anchor);
    setView(toView(d, jalali));
    setFocused(d);
  }, [selectedFrom?.getTime(), defaultMonth?.getTime(), jalali]);

  const monthLength = jalali
    ? jalaaliMonthLength(view.year, view.month)
    : new Date(view.year, view.month, 0).getDate();

  const firstOfMonth = React.useMemo(() => {
    if (jalali) {
      const g = toGregorian(view.year, view.month, 1);
      return new Date(g.gy, g.gm - 1, g.gd);
    }
    return new Date(view.year, view.month - 1, 1);
  }, [jalali, view.year, view.month]);

  const leading = (firstOfMonth.getDay() - weekStart + 7) % 7;

  const days = React.useMemo(() => {
    const out: Array<{ date: Date; dayNumber: number }> = [];
    for (let i = 0; i < monthLength; i += 1) out.push({ date: addDays(firstOfMonth, i), dayNumber: i + 1 });
    return out;
  }, [firstOfMonth, monthLength]);

  // ARIA rows must be real rows: chunk leading pads + month days into weeks of
  // seven so grid → rowgroup → row → gridcell is a valid hierarchy.
  const weeks = React.useMemo(() => {
    const slots: Array<{ date: Date; dayNumber: number } | null> = [
      ...Array.from({ length: leading }, () => null),
      ...days,
    ];
    while (slots.length % 7 !== 0) slots.push(null);
    const out: Array<Array<{ date: Date; dayNumber: number } | null>> = [];
    for (let i = 0; i < slots.length; i += 7) out.push(slots.slice(i, i + 7));
    return out;
  }, [leading, days]);

  const weekdayLabels = React.useMemo(() => {
    const fmt = new Intl.DateTimeFormat(locale, { weekday: 'narrow' });
    const base = new Date(2024, 0, 7); // a Sunday
    return Array.from({ length: 7 }, (_, i) => fmt.format(addDays(base, (weekStart + i) % 7)));
  }, [locale, weekStart]);

  const digit = React.useMemo(() => new Intl.NumberFormat(locale), [locale]);

  const title = React.useMemo(
    () => new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' }).format(firstOfMonth),
    [locale, firstOfMonth],
  );

  const shiftMonth = (delta: number) => {
    setView((v) => {
      let month = v.month + delta;
      let year = v.year;
      if (jalali) {
        if (month < 1) { month = 12; year -= 1; }
        if (month > 12) { month = 1; year += 1; }
      } else {
        if (month < 1) { month = 12; year -= 1; }
        if (month > 12) { month = 1; year += 1; }
      }
      return { year, month };
    });
  };

  const select = (date: Date) => {
    if (disabled?.(date)) return;
    const day = startOfDay(date);
    if (props.mode === 'range') {
      const from = props.selected?.from;
      const to = props.selected?.to;
      if (!from || (from && to)) props.onSelect?.({ from: day, to: undefined });
      else if (day < from) props.onSelect?.({ from: day, to: from });
      else props.onSelect?.({ from, to: day });
    } else {
      props.onSelect?.(day);
    }
    setFocused(day);
  };

  const onGridKeyDown = (event: React.KeyboardEvent<HTMLDivElement>) => {
    const keys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End', 'PageUp', 'PageDown'];
    if (!keys.includes(event.key)) return;
    event.preventDefault();
    const rtl = dir === 'rtl';
    let next = focused;
    switch (event.key) {
      case 'ArrowLeft': next = addDays(focused, rtl ? 1 : -1); break;
      case 'ArrowRight': next = addDays(focused, rtl ? -1 : 1); break;
      case 'ArrowUp': next = addDays(focused, -7); break;
      case 'ArrowDown': next = addDays(focused, 7); break;
      case 'Home': next = addDays(focused, -(((focused.getDay() - weekStart + 7) % 7))); break;
      case 'End': next = addDays(focused, 6 - ((focused.getDay() - weekStart + 7) % 7)); break;
      case 'PageUp': next = new Date(focused.getFullYear(), focused.getMonth() - 1, Math.min(focused.getDate(), 28)); break;
      case 'PageDown': next = new Date(focused.getFullYear(), focused.getMonth() + 1, Math.min(focused.getDate(), 28)); break;
    }
    setFocused(next);
    setView(toView(next, jalali));
    const el = document.getElementById(`dl-cal-${next.getTime()}`);
    el?.focus();
  };

  return (
    <div
      dir={dir}
      data-slot="calendar"
      className={cn(
        'w-full max-w-[21rem] rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-[var(--ink)] shadow-[var(--shadow-1)]',
        className,
      )}
    >
      <div className="mb-2 flex items-center justify-between gap-1">
        <button
          type="button"
          onClick={() => shiftMonth(-1)}
          aria-label={t.calPrevMonth}
          title={t.calPrevMonth}
          className="inline-flex h-10 w-10 items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          <ChevronLeft className="h-4 w-4 rtl:rotate-180" />
        </button>
        <p aria-live="polite" className="min-w-0 truncate text-sm font-bold" title={title}>{title}</p>
        <button
          type="button"
          onClick={() => shiftMonth(1)}
          aria-label={t.calNextMonth}
          title={t.calNextMonth}
          className="inline-flex h-10 w-10 items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          <ChevronRight className="h-4 w-4 rtl:rotate-180" />
        </button>
      </div>

      <div role="grid" aria-label={title} onKeyDown={onGridKeyDown} className="select-none">
        <div role="row" className="mb-1 grid grid-cols-7">
          {weekdayLabels.map((w, i) => (
            <span key={`${i}-${w}`} role="columnheader" className="py-1 text-center text-[0.66rem] font-bold uppercase tracking-wide text-[var(--ink-3)]">
              {w}
            </span>
          ))}
        </div>
        <div role="rowgroup" className="flex flex-col gap-y-0.5">
          {weeks.map((week, wi) => (
            <div key={`week-${wi}`} role="row" className="grid grid-cols-7">
              {week.map((cell, ci) => {
                if (!cell) {
                  return <div key={`pad-${wi}-${ci}`} role="gridcell" aria-disabled="true" className="h-10" />;
                }
                const { date, dayNumber } = cell;
                const isFocused = sameDay(date, focused);
                const isFrom = sameDay(date, selectedFrom);
                const isTo = sameDay(date, selectedTo);
                const inRange = !!selectedFrom && !!selectedTo && date > selectedFrom && date < selectedTo;
                const isSelected = isFrom || isTo;
                const isToday = sameDay(date, new Date());
                const isDisabled = disabled?.(date) ?? false;
                const edgeStart = isFrom;
                const edgeEnd = isTo;
                return (
                  <div key={date.getTime()} role="gridcell" aria-selected={isSelected} className="relative">
                    {inRange ? <span aria-hidden className="absolute inset-y-0 -inset-x-px bg-[var(--accent-soft)]" /> : null}
                    <button
                      id={`dl-cal-${date.getTime()}`}
                      type="button"
                      tabIndex={isFocused ? 0 : -1}
                      aria-current={isToday ? 'date' : undefined}
                      aria-disabled={isDisabled || undefined}
                      disabled={isDisabled}
                      onClick={() => select(date)}
                      onFocus={() => setFocused(date)}
                      className={cn(
                        'relative z-10 mx-auto flex h-10 w-10 items-center justify-center rounded-full text-[0.8125rem] font-semibold transition-colors',
                        'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--surface)]',
                        isSelected
                          ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                          : 'text-[var(--ink)] hover:bg-[var(--surface-tint)]',
                        inRange && !isSelected ? 'rounded-none bg-transparent hover:bg-[var(--accent-soft)]' : '',
                        edgeStart && selectedTo ? 'rounded-s-full rounded-e-none' : '',
                        edgeEnd && selectedFrom ? 'rounded-e-full rounded-s-none' : '',
                        isToday && !isSelected ? 'ring-1 ring-inset ring-[var(--accent)]' : '',
                        isDisabled ? 'cursor-not-allowed opacity-40' : '',
                      )}
                    >
                      {digit.format(dayNumber)}
                    </button>
                  </div>
                );
              })}
            </div>
          ))}
        </div>
      </div>
      {footer ? <div className="mt-2 border-t border-[var(--border)] pt-2">{footer}</div> : null}
    </div>
  );
}

export const Calendar = CalendarRoot;
export default Calendar;
