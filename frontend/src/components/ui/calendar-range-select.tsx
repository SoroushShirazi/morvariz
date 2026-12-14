import { CalendarRange as CalendarRangeIcon, X } from 'lucide-react';
import { cn } from '@/lib/utils';
import { formatDate } from '../../i18n/format';
import { useLang, type Lang } from '../../i18n/lang';
import { Calendar, type CalendarRange } from './calendar';
import { Button } from './button';

/**
 * CalendarRangeSelect — range picker card used by forecast / reporting filters.
 * Replaces two raw `<input type="date">` fields with one visual range, on the
 * app's business calendar (Jalali for fa, Gregorian elsewhere) and with the
 * same accent pill language as the calendar.
 */
export function CalendarRangeSelect({
  value,
  onChange,
  lang: langProp,
  label,
  clearLabel,
  className,
}: {
  value: CalendarRange;
  onChange: (range: CalendarRange) => void;
  lang?: Lang;
  /** Accessible name for the group. */
  label?: string;
  clearLabel?: string;
  className?: string;
}) {
  const { t, lang: appLang } = useLang();
  const lang = langProp ?? appLang;
  const hasRange = !!value.from || !!value.to;

  return (
    <div
      role="group"
      aria-label={label}
      className={cn(
        'w-full rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 shadow-[var(--shadow-1)]',
        className,
      )}
    >
      <div className="mb-2 flex items-center justify-between gap-2 px-0.5">
        <p className="flex min-w-0 items-center gap-1.5 text-xs font-semibold text-[var(--ink-2)]">
          <CalendarRangeIcon aria-hidden className="h-3.5 w-3.5 shrink-0" />
          <span className="truncate tnum" dir="ltr" title={`${value.from ? formatDate(value.from.toISOString(), lang) : '—'} – ${value.to ? formatDate(value.to.toISOString(), lang) : '—'}`}>
            {value.from ? formatDate(value.from.toISOString(), lang) : '—'}
            <span aria-hidden className="px-1">–</span>
            {value.to ? formatDate(value.to.toISOString(), lang) : '—'}
          </span>
        </p>
        {hasRange ? (
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => onChange({ from: undefined, to: undefined })}
            className="gap-1 px-2"
          >
            <X aria-hidden className="h-3.5 w-3.5" />
            {clearLabel ?? t.clearFilters}
          </Button>
        ) : null}
      </div>
      <Calendar mode="range" selected={value} onSelect={onChange} lang={lang} className="max-w-none border-0 p-0 shadow-none" />
    </div>
  );
}

export default CalendarRangeSelect;
