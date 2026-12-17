// Date + time field used by incident/equipment records. The date half is the
// shared calendar; the time half is a native time control (the OS wheel is the
// best touch experience for a clock). The value keeps the `datetime-local`
// shape (`yyyy-MM-ddTHH:mm`) so call sites and the API stay unchanged.
import { useLang } from '../i18n/lang';
import { DateInput } from './DateInput';

interface Props {
  value: string;
  onChange?: (event: { target: { value: string } }) => void;
  id?: string;
  name?: string;
  className?: string;
  required?: boolean;
  disabled?: boolean;
  'aria-label'?: string;
  dir?: 'ltr' | 'rtl';
  step?: number | string;
}

export function DateTimeInput({ value, onChange, id, name, className = '', required, disabled, 'aria-label': ariaLabel, dir, step }: Props) {
  const { t } = useLang();
  const [datePart, timePart] = (value || '').split('T');
  const time = (timePart ?? '').slice(0, 5);

  function emit(nextDate: string, nextTime: string) {
    if (!nextDate) { onChange?.({ target: { value: '' } }); return; }
    onChange?.({ target: { value: `${nextDate}T${nextTime || '00:00'}` } });
  }

  return (
    <div dir={dir} className={`flex min-w-0 flex-col gap-2 sm:flex-row ${className}`}>
      <div className="min-w-0 flex-1">
        <DateInput
          id={id}
          name={name}
          value={datePart ?? ''}
          onChange={(e) => emit(e.target.value, time)}
          required={required}
          disabled={disabled}
          aria-label={ariaLabel}
          dir={dir}
        />
      </div>
      <input
        type="time"
        value={time}
        step={step}
        disabled={disabled || !datePart}
        aria-label={ariaLabel ? `${ariaLabel} — ${t.colTime}` : t.colTime}
        onChange={(e) => emit(datePart ?? '', e.target.value)}
        className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--bg)] disabled:cursor-not-allowed disabled:border-[var(--border)] disabled:bg-[var(--bg)] disabled:text-[var(--ink-3)] disabled:opacity-70 disabled:shadow-none sm:w-[8.5rem] sm:flex-none"
      />
    </div>
  );
}
