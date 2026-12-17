// Shared date field. One calendar for the whole app: a comfortable grid on
// desktop, a bottom sheet with 44px cells on phones, Jalali months when the
// interface language is Persian (the stored value stays ISO Gregorian).
//
// The component keeps the input-like contract the pages already use
// (`value`, `onChange` receiving `{ target: { value } }`, `min`, `max`,
// `aria-label`, `className`, `required`), so a native <input type="date"> can be
// swapped without touching the form logic.
import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { CalendarDays, ChevronLeft, ChevronRight, X } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { formatDateOnly } from '../i18n/format';
import {
  JALALI_MONTHS, fromJalali, isoToYmd, jalaliMonthLength, toJalali, weekStart,
} from '../i18n/jalali';

interface Props {
  value: string;
  onChange?: (event: { target: { value: string } }) => void;
  min?: string;
  max?: string;
  required?: boolean;
  disabled?: boolean;
  id?: string;
  name?: string;
  className?: string;
  dir?: 'ltr' | 'rtl';
  placeholder?: string;
  'aria-label'?: string;
  'aria-invalid'?: boolean | 'true' | 'false';
  'aria-describedby'?: string;
}

const pad = (n: number) => String(n).padStart(2, '0');

function isoOf(y: number, m: number, d: number): string {
  const dt = new Date(Date.UTC(y, m - 1, d));
  return `${dt.getUTCFullYear()}-${pad(dt.getUTCMonth() + 1)}-${pad(dt.getUTCDate())}`;
}

function addDaysIso(iso: string, days: number): string {
  const [y, m, d] = iso.split('-').map(Number);
  const dt = new Date(Date.UTC(y, m - 1, d + days));
  return `${dt.getUTCFullYear()}-${pad(dt.getUTCMonth() + 1)}-${pad(dt.getUTCDate())}`;
}

function weekdayIndex(iso: string): number {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d)).getUTCDay();
}

function monthOf(iso: string, lang: string): { y: number; m: number } {
  const now = new Date();
  const ymd = isoToYmd(iso) ?? { y: now.getUTCFullYear(), m: now.getUTCMonth() + 1, d: now.getUTCDate() };
  if (lang === 'fa') {
    const j = toJalali(ymd);
    return { y: j.y, m: j.m };
  }
  return { y: ymd.y, m: ymd.m };
}

function monthDays(lang: string, y: number, m: number): { count: number; firstIso: string } {
  if (lang === 'fa') {
    const g = fromJalali({ y, m, d: 1 });
    return { count: jalaliMonthLength(y, m), firstIso: isoOf(g.y, g.m, g.d) };
  }
  const count = new Date(Date.UTC(y, m, 0)).getUTCDate();
  return { count, firstIso: isoOf(y, m, 1) };
}

function nextMonth(lang: string, y: number, m: number): { y: number; m: number } {
  if (lang === 'fa') return m === 12 ? { y: y + 1, m: 1 } : { y, m: m + 1 };
  return m === 12 ? { y: y + 1, m: 1 } : { y, m: m + 1 };
}

function prevMonth(lang: string, y: number, m: number): { y: number; m: number } {
  if (lang === 'fa') return m === 1 ? { y: y - 1, m: 12 } : { y, m: m - 1 };
  return m === 1 ? { y: y - 1, m: 12 } : { y, m: m - 1 };
}

function isoInMonth(lang: string, y: number, m: number, day: number): string {
  const { count } = monthDays(lang, y, m);
  const d = Math.min(Math.max(1, day), count);
  if (lang === 'fa') {
    const g = fromJalali({ y, m, d });
    return isoOf(g.y, g.m, g.d);
  }
  return isoOf(y, m, d);
}

export function DateInput({
  value, onChange, min, max, required, disabled, id, name, className = '', dir, placeholder,
  'aria-label': ariaLabel, 'aria-invalid': ariaInvalid, 'aria-describedby': describedBy,
}: Props) {
  const { t, lang } = useLang();
  const fieldId = id ?? useId();
  const [open, setOpen] = useState(false);
  const [mobile, setMobile] = useState(false);
  const [anchor, setAnchor] = useState<{ left: number; top: number; width: number } | null>(null);
  const [cursor, setCursor] = useState(() => monthOf(value, lang));
  const [focusIso, setFocusIso] = useState<string | null>(value || null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);

  const today = useMemo(() => isoOf(new Date().getFullYear(), new Date().getMonth() + 1, new Date().getDate()), []);

  useEffect(() => {
    const media = window.matchMedia('(max-width: 639px)');
    const sync = () => setMobile(media.matches);
    sync();
    media.addEventListener('change', sync);
    return () => media.removeEventListener('change', sync);
  }, []);

  useEffect(() => {
    if (!open) return;
    const onDown = (event: PointerEvent) => {
      const target = event.target as Node;
      if (panelRef.current?.contains(target) || triggerRef.current?.contains(target)) return;
      setOpen(false);
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') { setOpen(false); triggerRef.current?.focus(); }
    };
    document.addEventListener('pointerdown', onDown);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onDown);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  function place() {
    const rect = triggerRef.current?.getBoundingClientRect();
    if (!rect) return;
    const width = Math.min(Math.max(rect.width, 344), window.innerWidth - 16);
    // The rendered panel is ~470px tall at 44px cells; measure with that upper
    // bound so the footer never drops below the viewport.
    const height = 470;
    const below = rect.bottom + 8;
    const above = rect.top - height - 8;
    const top = below + height > window.innerHeight - 8 && above >= 8
      ? above
      : Math.max(8, Math.min(below, window.innerHeight - height - 8));
    const left = Math.min(window.innerWidth - width - 8, Math.max(8, rect.left));
    setAnchor({ left, top, width });
  }

  function openPanel() {
    if (disabled) return;
    setCursor(monthOf(value, lang));
    setFocusIso(value || today);
    place();
    setOpen(true);
  }

  // Move focus into the dialog on open: the day grid's arrow-key handler and
  // roving tabindex only work once focus is inside the panel. Fall back to the
  // first enabled day when the selected/today date is outside min/max.
  useEffect(() => {
    if (!open) return;
    const panel = panelRef.current;
    if (!panel) return;
    const preferred = focusIso ?? value ?? today;
    const days = Array.from(panel.querySelectorAll<HTMLButtonElement>('button[data-date]:not(:disabled)'));
    const target = days.find((button) => button.dataset.date === preferred) ?? days[0] ?? panel;
    target.focus({ preventScroll: true });
    // Only on open; later focus changes are driven by the user/grid handler.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open]);

  function pick(iso: string) {
    if ((min && iso < min) || (max && iso > max)) return;
    onChange?.({ target: { value: iso } });
    setOpen(false);
    triggerRef.current?.focus();
  }

  const label = formatDateOnly(value, lang, { dateStyle: 'medium' });

  const grid = useMemo(() => {
    const { count, firstIso } = monthDays(lang, cursor.y, cursor.m);
    const start = weekStart(lang);
    const offset = (weekdayIndex(firstIso) - start + 7) % 7;
    const cells: { iso: string; day: number; outside: boolean }[] = [];
    const daysBack = offset;
    for (let i = daysBack; i > 0; i -= 1) {
      const iso = addDaysIso(firstIso, -i);
      cells.push({ iso, day: Number(iso.slice(8, 10)), outside: true });
    }
    for (let d = 1; d <= count; d += 1) {
      const g = lang === 'fa' ? fromJalali({ y: cursor.y, m: cursor.m, d }) : { y: cursor.y, m: cursor.m, d };
      cells.push({ iso: isoOf(g.y, g.m, g.d), day: d, outside: false });
    }
    while (cells.length % 7 !== 0) {
      const iso = addDaysIso(cells[cells.length - 1].iso, 1);
      cells.push({ iso, day: Number(iso.slice(8, 10)), outside: true });
    }
    while (cells.length < 42) {
      const iso = addDaysIso(cells[cells.length - 1].iso, 1);
      cells.push({ iso, day: Number(iso.slice(8, 10)), outside: true });
    }
    return cells;
  }, [cursor, lang]);

  const weekdayLabels = useMemo(() => {
    const fmt = new Intl.DateTimeFormat(lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar-SA' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US', { weekday: 'narrow' });
    const start = weekStart(lang);
    // 2024-01-07 is a Sunday, used as a stable anchor week.
    return Array.from({ length: 7 }, (_, i) => fmt.format(new Date(Date.UTC(2024, 0, 7 + ((start + i) % 7)))));
  }, [lang]);

  const monthTitle = useMemo(() => {
    if (lang === 'fa') return `${JALALI_MONTHS.fa[cursor.m - 1]} ${new Intl.NumberFormat('fa-IR', { useGrouping: false }).format(cursor.y)}`;
    return new Intl.DateTimeFormat(lang === 'ar' ? 'ar-SA' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US', { month: 'long', year: 'numeric' })
      .format(new Date(Date.UTC(cursor.y, cursor.m - 1, 1)));
  }, [cursor, lang]);

  const dayFmt = useMemo(() => new Intl.NumberFormat(lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar-SA' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US', { useGrouping: false }), [lang]);

  function onGridKey(event: React.KeyboardEvent) {
    // Keep keyboard focus inside the open dialog (it is modal on phones, and a
    // popup on desktop) until Escape/pick/outside click closes it.
    if (event.key === 'Tab') {
      const panel = panelRef.current;
      if (!panel) return;
      const focusables = Array.from(panel.querySelectorAll<HTMLButtonElement>('button:not(:disabled)')).filter(
        (el) => el.tabIndex >= 0,
      );
      if (focusables.length === 0) {
        event.preventDefault();
        panel.focus();
        return;
      }
      const first = focusables[0];
      const last = focusables[focusables.length - 1];
      const active = document.activeElement;
      if (active === panel) {
        event.preventDefault();
        (event.shiftKey ? last : first).focus();
      } else if (event.shiftKey && active === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && active === last) {
        event.preventDefault();
        first.focus();
      }
      return;
    }
    // Only the day cells own arrow-key navigation; month/footer buttons keep
    // their native keyboard behavior.
    if (!(event.target instanceof HTMLElement) || !event.target.dataset.date) return;
    const base = focusIso ?? value ?? today;
    const baseDay = Number(base.slice(8, 10));
    let next: string | null = null;
    let nextCursor: { y: number; m: number } | null = null;
    const weekOffset = (weekdayIndex(base) - weekStart(lang) + 7) % 7;
    if (event.key === 'ArrowRight') next = addDaysIso(base, lang === 'fa' || lang === 'ar' ? -1 : 1);
    else if (event.key === 'ArrowLeft') next = addDaysIso(base, lang === 'fa' || lang === 'ar' ? 1 : -1);
    else if (event.key === 'ArrowDown') next = addDaysIso(base, 7);
    else if (event.key === 'ArrowUp') next = addDaysIso(base, -7);
    else if (event.key === 'Home') next = addDaysIso(base, -weekOffset);
    else if (event.key === 'End') next = addDaysIso(base, 6 - weekOffset);
    else if (event.key === 'PageDown' || event.key === 'PageUp') {
      const m = event.key === 'PageDown' ? nextMonth(lang, cursor.y, cursor.m) : prevMonth(lang, cursor.y, cursor.m);
      next = isoInMonth(lang, m.y, m.m, baseDay);
      nextCursor = m;
    } else if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      pick(base);
      return;
    } else return;
    event.preventDefault();
    if (!next || disabledDay(next)) return;
    setFocusIso(next);
    setCursor(nextCursor ?? monthOf(next, lang));
    requestAnimationFrame(() => {
      const day = panelRef.current?.querySelector<HTMLElement>(`[data-date="${next}"]`);
      if (day) day.focus();
    });
  }

  const disabledDay = (iso: string) => Boolean((min && iso < min) || (max && iso > max));

  const panel = (
    <div
      ref={panelRef}
      role="dialog"
      aria-label={t.datePick}
      aria-modal={mobile ? 'true' : undefined}
      tabIndex={-1}
      onKeyDown={onGridKey}
      className={
        mobile
          ? 'fixed inset-x-0 bottom-0 z-[var(--z-modal,60)] max-h-[calc(100dvh-0.75rem)] overflow-y-auto overscroll-contain rounded-t-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 pb-[max(env(safe-area-inset-bottom),0.75rem)] shadow-[var(--shadow-2)] focus-visible:outline-none'
          : 'fixed z-[var(--z-popover,50)] max-h-[calc(100dvh-1rem)] overflow-y-auto overscroll-contain rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-2)] focus-visible:outline-none'
      }
      style={mobile ? undefined : anchor ? { left: anchor.left, top: anchor.top, width: anchor.width } : undefined}
    >
      <div className="mb-2 flex items-center justify-between gap-1">
        <button
          type="button"
          onClick={() => { const m = prevMonth(lang, cursor.y, cursor.m); setCursor(m); }}
          aria-label={t.datePrevMonth}
          className="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          <ChevronLeft aria-hidden className="h-4 w-4 rtl:rotate-180" />
        </button>
        <p className="min-w-0 truncate px-1 text-center text-sm font-bold" aria-live="polite">{monthTitle}</p>
        <button
          type="button"
          onClick={() => { const m = nextMonth(lang, cursor.y, cursor.m); setCursor(m); }}
          aria-label={t.dateNextMonth}
          className="inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-[var(--r-sm)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          <ChevronRight aria-hidden className="h-4 w-4 rtl:rotate-180" />
        </button>
      </div>
      <div className="grid grid-cols-7 gap-1 text-center">
        {weekdayLabels.map((w, i) => (
          <span key={`${w}-${i}`} className="py-1 text-[0.625rem] font-bold uppercase st-faint" aria-hidden>{w}</span>
        ))}
        {grid.map((cell) => {
          const selected = cell.iso === value;
          const isToday = cell.iso === today;
          const isFocused = cell.iso === focusIso;
          const isDisabled = disabledDay(cell.iso);
          return (
            <button
              key={cell.iso}
              type="button"
              data-date={cell.iso}
              tabIndex={isFocused ? 0 : -1}
              aria-pressed={selected}
              aria-current={isToday ? 'date' : undefined}
              aria-label={formatDateOnly(cell.iso, lang, { dateStyle: 'full' })}
              disabled={isDisabled}
              onFocus={() => setFocusIso(cell.iso)}
              onClick={() => pick(cell.iso)}
              className={`tnum flex h-11 min-w-0 items-center justify-center rounded-[var(--r-sm)] px-0 text-sm transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                selected
                  ? 'bg-[var(--accent)] font-bold text-[var(--on-accent)]'
                  : isDisabled
                    ? 'cursor-not-allowed opacity-35'
                    : cell.outside
                      ? 'st-faint hover:bg-[var(--surface-tint)]'
                      : 'hover:bg-[var(--surface-tint)]'
              } ${!selected && isToday ? 'ring-1 ring-[var(--accent)]' : ''}`}
            >
              {dayFmt.format(cell.day)}
            </button>
          );
        })}
      </div>
      <div className="mt-2 flex items-center justify-between gap-2 border-t border-[var(--border)] pt-2">
        <button
          type="button"
          onClick={() => { onChange?.({ target: { value: '' } }); setOpen(false); triggerRef.current?.focus(); }}
          className="min-h-[44px] rounded-[var(--r-sm)] px-3 text-sm font-semibold st-mute transition-colors hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          {t.dateClear}
        </button>
        <button
          type="button"
          onClick={() => { setCursor(monthOf(today, lang)); setFocusIso(today); pick(today); }}
          className="min-h-[44px] rounded-[var(--r-sm)] px-3 text-sm font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
        >
          {t.dateToday}
        </button>
      </div>
    </div>
  );

  return (
    <div className={`relative min-w-0 ${className}`} dir={dir}>
      <button
        ref={triggerRef}
        id={fieldId}
        name={name}
        type="button"
        disabled={disabled}
        onClick={() => (open ? setOpen(false) : openPanel())}
        aria-haspopup="dialog"
        aria-expanded={open}
        // WCAG 2.5.3: the visible date/placeholder must be part of the button's
        // accessible name. aria-required is not allowed on a button.
        aria-label={ariaLabel ? `${ariaLabel}: ${value ? label : (placeholder ?? t.datePick)}` : undefined}
        aria-invalid={ariaInvalid}
        aria-describedby={describedBy}
        className="flex min-h-[44px] w-full min-w-0 items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-start text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--bg)] disabled:cursor-not-allowed disabled:border-[var(--border)] disabled:bg-[var(--bg)] disabled:text-[var(--ink-3)] disabled:opacity-70 disabled:shadow-none"
      >
        <span className={`min-w-0 flex-1 whitespace-normal break-words text-start leading-5 ${value ? '' : 'st-faint'}`}>{value ? label : (placeholder ?? t.datePick)}</span>
        <span className="flex shrink-0 items-center gap-1">
          {value && !required ? (
            // Mouse-only affordance inside the trigger button: no role/tabIndex
            // (nested interactive controls inside a button are invalid); the
            // keyboard/AT clear action lives in the dialog footer.
            <span
              aria-hidden
              onClick={(e) => { e.stopPropagation(); onChange?.({ target: { value: '' } }); }}
              className="inline-flex h-6 w-6 items-center justify-center rounded-full st-faint hover:bg-[var(--surface-tint)]"
            >
              <X className="h-3.5 w-3.5" />
            </span>
          ) : null}
          <CalendarDays aria-hidden className="h-4 w-4 st-faint" />
        </span>
      </button>
      {open ? (
        mobile ? (
          <>
            <div className="fixed inset-0 z-[calc(var(--z-modal,60)-1)] bg-[rgb(4_11_20/0.45)]" aria-hidden onClick={() => { setOpen(false); triggerRef.current?.focus(); }} />
            {panel}
          </>
        ) : panel
      ) : null}
    </div>
  );
}
