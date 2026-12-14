// First-organization creation (memberless token). After creation the user signs in again
// for a fully org-scoped session (credentials are never retained client-side).

import { useCallback, useEffect, useId, useRef, useState } from 'react';
import type { FormEvent, KeyboardEvent as ReactKeyboardEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { api } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import { ErrorBox, Field, FwdArrow, TextInput } from '../components/ui';
import { Button } from '@/components/ui/button';
import { AuthFrame } from '../components/AuthFrame';
import { TIME_ZONES } from '../theme/display';

const ORG_TIME_ZONES: string[] = TIME_ZONES.filter((z) => z !== 'system');

// One inner-panel + motion contract shared with the other anonymous flows.
const panelMotion =
  'motion-safe:transition-[opacity,translate] motion-safe:duration-[var(--dur-panel)] motion-safe:ease-[var(--ease-out)] motion-safe:starting:translate-y-1 motion-safe:starting:opacity-0';

const pressable = 'motion-safe:active:scale-[0.99]';

function CheckIcon({ className = 'h-5 w-5' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={2.2} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m5 12.5 4.4 4.4L19 7.4" />
    </svg>
  );
}

function GlobeIcon({ className = 'h-4 w-4' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.6} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <circle cx="10" cy="10" r="7.2" />
      <path d="M2.8 10h14.4M10 2.8c2 2 3 4.6 3 7.2s-1 5.2-3 7.2c-2-2-3-4.6-3-7.2s1-5.2 3-7.2Z" />
    </svg>
  );
}

function SearchIcon({ className = 'h-4 w-4' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" className={className}>
      <circle cx="8.6" cy="8.6" r="5.1" />
      <path d="m12.4 12.4 4 4" />
    </svg>
  );
}

function ChevronIcon({ className = 'h-4 w-4' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m5 8 5 5 5-5" />
    </svg>
  );
}

function TickIcon({ className = 'h-4 w-4' }: { className?: string }) {
  return (
    <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round" className={className}>
      <path d="m4.5 10.5 3.6 3.6 7.4-8" />
    </svg>
  );
}

/** Searchable timezone select. A labelled trigger (native button, 44px) opens a
 * combobox popover: type to filter, arrows/Home/End to move, Enter to commit,
 * Escape to dismiss. Identifiers stay LTR islands inside RTL Persian chrome. */
function TimeZonePicker({
  value,
  onChange,
  disabled,
}: {
  value: string;
  onChange: (zone: string) => void;
  disabled?: boolean;
}) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [active, setActive] = useState(0);
  const rootRef = useRef<HTMLDivElement | null>(null);
  const triggerRef = useRef<HTMLButtonElement | null>(null);
  const inputRef = useRef<HTMLInputElement | null>(null);
  const listRef = useRef<HTMLDivElement | null>(null);
  const triggerId = useId();
  const listId = useId();
  const optionId = (index: number) => `${listId}-opt-${index}`;

  // Filter is case-insensitive substring on the identifier itself (users type
  // "tehran", "berlin", "new"), never on translated copy.
  const needle = query.trim().toLowerCase();
  const options = needle ? ORG_TIME_ZONES.filter((zone) => zone.toLowerCase().includes(needle)) : ORG_TIME_ZONES;
  const activeOption = options[active];

  function openPanel() {
    if (disabled) return;
    setQuery('');
    setActive(Math.max(0, ORG_TIME_ZONES.indexOf(value)));
    setOpen(true);
  }

  function closePanel(restoreFocus = true) {
    setOpen(false);
    if (restoreFocus) triggerRef.current?.focus({ preventScroll: true });
  }

  function choose(zone: string) {
    onChange(zone);
    setOpen(false);
    triggerRef.current?.focus({ preventScroll: true });
  }

  // Move focus into the search field once the panel exists.
  useEffect(() => {
    if (open) inputRef.current?.focus({ preventScroll: true });
  }, [open]);

  // Keep the active option visible while arrowing or filtering.
  useEffect(() => {
    if (!open) return;
    const option = listRef.current?.querySelectorAll<HTMLElement>('[role="option"]')[active];
    option?.scrollIntoView({ block: 'nearest' });
  }, [active, open, options.length]);

  // Pointer outside dismisses (no focus steal: the user clicked elsewhere).
  useEffect(() => {
    if (!open) return;
    function onPointerDown(event: PointerEvent) {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    }
    document.addEventListener('pointerdown', onPointerDown);
    return () => document.removeEventListener('pointerdown', onPointerDown);
  }, [open]);

  function onSearchKeyDown(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      if (options.length) setActive((i) => Math.min(options.length - 1, i + 1));
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      if (options.length) setActive((i) => Math.max(0, i - 1));
    } else if (event.key === 'Home') {
      event.preventDefault();
      if (options.length) setActive(0);
    } else if (event.key === 'End') {
      event.preventDefault();
      if (options.length) setActive(options.length - 1);
    } else if (event.key === 'Enter') {
      event.preventDefault();
      if (activeOption) choose(activeOption);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      closePanel();
    } else if (event.key === 'Tab') {
      setOpen(false);
    }
  }

  return (
    <div ref={rootRef} className="relative">
      <label htmlFor={triggerId} className="mb-1.5 block text-[0.8125rem] font-semibold">
        {t.timeZone}
      </label>
      <button
        ref={triggerRef}
        id={triggerId}
        type="button"
        disabled={disabled}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? listId : undefined}
        onClick={() => (open ? closePanel(false) : openPanel())}
        className={`flex min-h-[44px] w-full items-center justify-between gap-2 rounded-[var(--r-sm)] border bg-[var(--surface)] px-3 py-2 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] hover:border-[var(--accent)] focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] disabled:opacity-55 motion-safe:transition-[border-color,box-shadow,background-color] motion-safe:duration-[var(--dur-std)] motion-safe:ease-[var(--ease-out)] ${
          open ? 'border-[var(--accent)] ring-2 ring-[var(--accent-soft)]' : 'border-[var(--border-strong)]'
        }`}
      >
        <span className="flex min-w-0 items-center gap-2">
          <GlobeIcon className="shrink-0 st-faint" />
          <span dir="ltr" className="truncate font-medium">{value}</span>
        </span>
        <ChevronIcon
          className={`shrink-0 st-faint motion-safe:transition-transform motion-safe:duration-[var(--dur-std)] ${open ? 'rotate-180' : ''}`}
        />
      </button>

      {open ? (
        <div
          className={`absolute inset-x-0 z-[var(--z-popover)] mt-2 rounded-[0.875rem] border border-[var(--border-strong)] bg-[var(--surface-elevated)] p-1.5 shadow-[var(--shadow-2)] ${panelMotion}`}
        >
          <div className="relative">
            <SearchIcon className="pointer-events-none absolute inset-y-0 start-2.5 my-auto st-faint" />
            <input
              ref={inputRef}
              type="text"
              role="combobox"
              aria-expanded="true"
              aria-controls={options.length ? listId : undefined}
              aria-autocomplete="list"
              aria-activedescendant={activeOption ? optionId(active) : undefined}
              aria-label={t.search}
              placeholder={t.search}
              value={query}
              onChange={(e) => {
                setQuery(e.target.value);
                setActive(0);
              }}
              onKeyDown={onSearchKeyDown}
              autoComplete="off"
              autoCorrect="off"
              autoCapitalize="none"
              spellCheck={false}
              dir="ltr"
              className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-transparent bg-[var(--surface-tint)] py-1.5 pe-2.5 ps-8 text-sm text-[var(--ink)] placeholder:text-[var(--ink-3)] focus:border-[var(--accent)] focus:bg-[var(--surface)] focus:outline-none"
            />
          </div>

          {options.length === 0 ? (
            // Keep the empty message OUTSIDE the listbox: a listbox may only
            // contain options, and the combobox drops its aria-controls target.
            <p role="status" className="px-3 py-2 text-sm st-mute">{t.noResults}</p>
          ) : (
            <div ref={listRef} id={listId} role="listbox" aria-label={t.timeZone} className="mt-1 max-h-56 overflow-auto">
              {options.map((zone, index) => {
                const selected = zone === value;
                const highlighted = index === active;
                return (
                  <div
                    key={zone}
                    id={optionId(index)}
                    role="option"
                    aria-selected={selected}
                    onMouseDown={(e) => {
                      // Commit before the panel's blur/close path runs.
                      e.preventDefault();
                      choose(zone);
                    }}
                    onMouseEnter={() => setActive(index)}
                    className={`flex min-h-[44px] cursor-pointer items-center justify-between gap-2 rounded-[var(--r-sm)] px-2.5 py-1.5 text-sm motion-safe:transition-colors motion-safe:duration-[var(--dur-micro)] ${
                      highlighted ? 'bg-[var(--accent-soft)] text-[var(--accent-ink)]' : 'text-[var(--ink)]'
                    } ${selected ? 'font-semibold' : ''}`}
                  >
                    <span dir="ltr" className="truncate">{zone}</span>
                    {selected ? <TickIcon className="shrink-0" /> : null}
                  </div>
                );
              })}
            </div>
          )}
        </div>
      ) : null}
    </div>
  );
}

export function NewOrgPage() {
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const { memberships, logout } = useAuth();
  const [legalName, setLegalName] = useState('');
  const [timeZone, setTimeZone] = useState('UTC');
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [touched, setTouched] = useState(false);
  const [created, setCreated] = useState<string | null>(null);
  const nameGateId = useId();
  const rtlText = lang === 'fa' || lang === 'ar';
  const nameOk = legalName.trim().length > 0;
  const showGate = touched && !busy && !nameOk;

  // The memberless token cannot enter the new organization. Clear it before
  // leaving, otherwise /login sees an authenticated (still org-less) session,
  // auto-forwards to the gate, and the gate lands right back on this form — a
  // silent loop where the success panel disappears and nothing is created.
  const leaveToLogin = useCallback(() => {
    void logout({ immediate: true });
    navigate('/login', { replace: true });
  }, [logout, navigate]);

  // Org creation ran on the limited memberless token; credentials are never
  // retained, so the only next step is a fresh sign-in. The confirmation stays
  // readable, then advances on its own (the explicit button is always there).
  useEffect(() => {
    if (!created) return;
    const id = window.setTimeout(() => leaveToLogin(), 1500);
    return () => window.clearTimeout(id);
  }, [created, leaveToLogin]);

  async function create() {
    if (busy || created) return;
    setTouched(true);
    const name = legalName.trim();
    // Missing name: the inline gate under the field is the single, localized cue.
    if (!name) return;
    setBusy(true);
    setError(null);
    try {
      await api<{ orgId: string }>('/orgs', {
        method: 'POST',
        body: JSON.stringify({ legalName: name, timeZone }),
      });
      setCreated(name);
      setBusy(false);
    } catch (err) {
      setError(err);
      setBusy(false);
    }
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    await create();
  }

  if (created) {
    return (
      <AuthFrame title={t.newOrganization} eyebrow={t.organization}>
        <div className="flex flex-col gap-4">
          <div
            role="status"
            className={`flex flex-col items-center gap-3 rounded-[1rem] border border-[var(--ok)]/25 bg-[var(--ok-soft)] px-4 py-6 text-center ${panelMotion}`}
          >
            <span
              aria-hidden
              className="flex h-11 w-11 items-center justify-center rounded-full border border-[var(--ok)]/30 bg-[var(--surface)] text-[var(--ok)] shadow-[var(--shadow-1)]"
            >
              <CheckIcon />
            </span>
            <p className={`font-display text-base font-bold st-ok ${rtlText ? 'leading-[1.7]' : 'leading-snug'}`}>
              {t.actionDone}
            </p>
            <div className={`flex w-full flex-col items-center gap-2 text-sm st-mute ${rtlText ? 'leading-7' : 'leading-6'}`}>
              <span className="flex flex-wrap items-center justify-center gap-2">
                <span className="text-xs st-mute">{t.legalName}</span>
                <span className="max-w-full truncate rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 py-1 text-xs st-mute">
                  {created}
                </span>
              </span>
              <span className="flex flex-wrap items-center justify-center gap-2">
                <span className="text-xs st-mute">{t.timeZone}</span>
                <span
                  dir="ltr"
                  className="tnum inline-flex max-w-full items-center truncate rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 py-1 text-xs st-mute"
                >
                  {timeZone}
                </span>
              </span>
            </div>
          </div>
          <div>
            <Button type="button" className={pressable} onClick={leaveToLogin}>
              {t.login} <FwdArrow />
            </Button>
          </div>
        </div>
      </AuthFrame>
    );
  }

  return (
    <AuthFrame title={t.newOrganization} eyebrow={t.organization}>
      <p
        className={`mb-4 flex gap-2.5 rounded-[1rem] border border-[var(--info)]/20 bg-[var(--info-soft)] px-3.5 py-3 text-sm st-mute ${rtlText ? 'leading-7' : 'leading-6'}`}
      >
        <svg aria-hidden viewBox="0 0 20 20" fill="none" stroke="currentColor" strokeWidth={1.7} strokeLinecap="round" className="mt-1 h-4 w-4 shrink-0 text-[var(--info)]">
          <circle cx="10" cy="10" r="7.2" />
          <path d="M10 9v4.2" />
          <circle cx="10" cy="6.4" r="0.75" fill="currentColor" stroke="none" />
        </svg>
        <span>{t.memberlessHint}</span>
      </p>
      <form onSubmit={submit} aria-busy={busy} className="flex flex-col gap-4">
        <Field label={t.legalName}>
          <TextInput
            value={legalName}
            onChange={(e) => {
              setLegalName(e.target.value);
              if (error) setError(null);
            }}
            onBlur={() => setTouched(true)}
            required
            maxLength={200}
            disabled={busy}
            autoComplete="organization"
            name="organization"
            autoFocus
            aria-invalid={showGate}
            aria-describedby={showGate ? nameGateId : undefined}
            className="aria-invalid:border-[var(--err)]"
          />
        </Field>
        {showGate ? (
          <p id={nameGateId} role="alert" className="form-feedback -mt-2" data-kind="error">
            {t.errValidation}
          </p>
        ) : null}
        <TimeZonePicker value={timeZone} onChange={setTimeZone} disabled={busy} />
        {error ? <ErrorBox error={error} onRetry={() => void create()} /> : null}
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          <Button type="submit" disabled={busy || !nameOk} aria-busy={busy} className={pressable}>
            {busy ? t.loading : (<>{t.create} <FwdArrow /></>)}
          </Button>
          {memberships.length > 0 ? (
            <Link
              to="/gate"
              className="inline-flex min-h-[44px] items-center gap-1.5 text-sm font-medium text-[var(--accent-ink)] underline decoration-[var(--accent)]/40 underline-offset-4 hover:decoration-[var(--accent)] dark:text-[var(--accent)] motion-safe:transition-colors"
            >
              {t.selectOrganization}
            </Link>
          ) : null}
        </div>
      </form>
    </AuthFrame>
  );
}
