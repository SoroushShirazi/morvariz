// Digital Craft primitives: editorial page headers, status pills, stats, sections,
// timelines, skeletons — all on theme tokens. Every screen keeps loading/empty/error
// states; dialogs via motion (reduced-motion safe).

import { motion, useReducedMotion } from 'motion/react';
import { createContext, useContext, useEffect, useId, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { ApiError } from '../api/client';
import { interpretApiError } from '../i18n/errors';
import { LANGS, LANG_NAMES, useLang } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import { CubeLoader } from './ui/cube-loader';
import { ArrowLeft, ArrowRight, Check, ChevronDown, Globe, Inbox } from 'lucide-react';

/** Everything the browser lets the user Tab to inside a container, in DOM order.
 * Used by the Dialog Tab loop: disabled controls, hidden inputs, decorative
 * nodes and inert subtrees are skipped so the wrap always lands on something
 * the user can actually operate. */
const FOCUSABLE_SELECTOR = [
  'a[href]',
  'area[href]',
  'button',
  'input:not([type="hidden"])',
  'select',
  'textarea',
  'iframe',
  'audio[controls]',
  'video[controls]',
  '[contenteditable="true"]',
  '[tabindex]',
].join(',');

function tabbablesIn(root: HTMLElement): HTMLElement[] {
  return Array.from(root.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)).filter((el) => {
    if (el.hasAttribute('disabled')) return false;
    if (el.getAttribute('aria-hidden') === 'true') return false;
    if (el.tabIndex < 0) return false;
    if (el.closest('[inert]')) return false;
    return el.getClientRects().length > 0;
  });
}

/** Background inertness for a modal: marks every sibling along the dialog's
 * ancestor chain inert, then restores exactly the states it found — so stacked
 * dialogs unwind correctly whatever order they close in. `data-dialog-live`
 * opts a sibling out (live-region portals that must stay audible). Returns the
 * cleanup; the caller runs it before returning focus to the trigger, otherwise
 * the restored trigger would still be inert when `.focus()` is attempted. */
function inertOutside(node: HTMLElement): () => void {
  const touched: { el: HTMLElement; was: boolean }[] = [];
  let current: HTMLElement | null = node;
  while (current !== null) {
    const parent: HTMLElement | null = current.parentElement;
    if (parent === null || parent === document.documentElement) break;
    for (const sibling of Array.from(parent.children)) {
      if (sibling === current || !(sibling instanceof HTMLElement)) continue;
      if (sibling.hasAttribute('data-dialog-live')) continue;
      touched.push({ el: sibling, was: sibling.hasAttribute('inert') });
      sibling.setAttribute('inert', '');
    }
    current = parent;
  }
  return () => {
    for (const { el, was } of touched) {
      if (!was) el.removeAttribute('inert');
    }
  };
}

/** Scroll-triggered reveal: opacity + translate only, fires once. Reduced-motion → plain div. */
export function Reveal({
  children,
  delay = 0,
  className,
}: {
  children: ReactNode;
  delay?: number;
  className?: string;
}) {
  const reduce = useReducedMotion();
  if (reduce) return <div className={className}>{children}</div>;
  return (
    <motion.div
      className={className}
      initial={{ opacity: 0, y: 16 }}
      whileInView={{ opacity: 1, y: 0 }}
      viewport={{ once: true, margin: '-32px' }}
      transition={{ duration: 0.45, delay, ease: [0.2, 0.7, 0.3, 1] }}
    >
      {children}
    </motion.div>
  );
}

/** Count-up that always lands exactly on target; re-runs only when target changes.
 * Reduced-motion → final value immediately, never a wrong intermediate. */
export function useCountUp(target: number, duration = 800): number {
  const reduce = useReducedMotion();
  const [value, setValue] = useState(reduce ? target : 0);
  useEffect(() => {
    if (reduce) {
      setValue(target);
      return;
    }
    let raf = 0;
    const start = performance.now();
    const tick = (now: number) => {
      const progress = Math.min(1, (now - start) / duration);
      setValue(Math.round(target * (1 - Math.pow(1 - progress, 3))));
      if (progress < 1) raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [target, duration, reduce]);
  return value;
}

export function Page({
  title,
  eyebrow,
  description,
  actions,
  children,
}: {
  title: string;
  eyebrow?: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
  children: ReactNode;
}) {
  return (
    <div className="mx-auto w-full max-w-6xl p-4 sm:p-6 lg:p-8">
      <div className="mb-5 flex flex-wrap items-end justify-between gap-x-4 gap-y-3 border-b border-[var(--border)] pb-5">
        <div className="min-w-0">
          {eyebrow ? <p className="eyebrow mb-1.5">{eyebrow}</p> : null}
          <h1 className="font-display text-2xl font-bold tracking-tight sm:text-[1.7rem]">{title}</h1>
          {description ? <div className="mt-1.5 max-w-prose text-sm st-mute">{description}</div> : null}
        </div>
        {/* min-w-0 lets wide toolbar strips (e.g. Studio camera presets) shrink
            into their inner overflow-x-auto instead of forcing page overflow. */}
        {actions ? <div className="flex min-w-0 flex-wrap items-center gap-2">{actions}</div> : null}
      </div>
      {children}
    </div>
  );
}

export function Section({
  title,
  hint,
  action,
  children,
  anchor,
}: {
  title: string;
  hint?: ReactNode;
  action?: ReactNode;
  children: ReactNode;
  anchor?: string;
}) {
  return (
    // min-w-0: sections routinely live inside flex/grid column stacks; without it
    // the automatic minimum size (min-content of the widest table) forces the
    // whole document wider than narrow viewports instead of letting inner
    // overflow-x-auto containers do their job (mobile hit-testing breaks too).
    <section id={anchor} className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] sm:p-5 scroll-mt-20">
      <header className="mb-3 flex flex-wrap items-start justify-between gap-x-3 gap-y-2">
        <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
          <h2 className="font-display text-[1.0625rem] leading-snug font-bold tracking-tight text-[var(--ink)]">{title}</h2>
          {hint ? <div className="mt-1 text-xs leading-5 st-mute">{hint}</div> : null}
        </div>
        {action ? <div className="flex min-w-0 max-w-full flex-wrap items-center gap-2">{action}</div> : null}
      </header>
      {children}
    </section>
  );
}

/** Accessible name for a data table. Table headers carry `scope` throughout the
 * app, which names cells but not the table itself; a `<caption>` is the most
 * broadly supported name and is announced when assistive tech enters the table.
 * Visually hidden by design — the surrounding `Section`/`Page` heading already
 * names the region on screen, so nothing changes visually.
 *
 * Render it as the FIRST child of `<table>` (a caption after thead/tbody is
 * dropped by the HTML parser):
 *
 *   <table>
 *     <TableCaption>{label}</TableCaption>
 *     <thead>…</thead>
 *   </table>
 *
 * Skip it when the table already has an accessible name via
 * `aria-labelledby` — one name per table. */
export function TableCaption({ children, className }: { children: ReactNode; className?: string }) {
  return <caption className={className ? `sr-only ${className}` : 'sr-only'}>{children}</caption>;
}

export type PillTone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';

/** Shared domain-status presentation: stable server codes map to localized
 * labels; unknown codes fall back to the raw code so new server states degrade
 * to readable (if untranslated) text instead of blanks. Tones stay per-usage. */
const STATUS_KEYS: Record<string, string> = {
  Draft: 'stDraft',
  Submitted: 'stSubmitted',
  Accepted: 'stAccepted',
  Rejected: 'stRejected',
  Completed: 'taskCompleted',
  Cancelled: 'stCancelled',
  Closed: 'stClosed',
  Open: 'taskOpen',
  New: 'wsNew',
  InProgress: 'taskInProgress',
  WaitingApproval: 'wsWaiting',
  Blocked: 'taskBlocked',
  WaitingOnClinic: 'ticketWaiting',
  Resolved: 'ticketResolved',
  Request: 'catRequest',
  Complaint: 'catComplaint',
  Correction: 'catCorrection',
  DeliveryFollowUp: 'catDeliveryFollowUp',
  Normal: 'normal',
  Rush: 'rush',
  Issued: 'stIssued',
  PartiallyPaid: 'stPartiallyPaid',
  Paid: 'stPaid',
  Ready: 'stReady',
  HandedOver: 'stHandedOver',
  Delivered: 'stDelivered',
  Failed: 'stFailed',
  Returned: 'stReturned',
  Sent: 'stSent',
  PartiallyReceived: 'stPartiallyReceived',
  Received: 'stReceived',
  Approved: 'stApproved',
  Active: 'stActive',
  OutOfService: 'stOutOfService',
  Retired: 'retired',
  Published: 'autoStPublished',
  Enabled: 'autoStEnabled',
  Disabled: 'autoStDisabled',
  Paused: 'autoStPaused',
  InReview: 'autoStInReview',
  Running: 'autoStRunning',
  Succeeded: 'autoStSucceeded',
  Pending: 'autoStPending',
  Superseded: 'stSuperseded',
  Archived: 'stArchived',
  Suspended: 'stSuspended',
  Terminated: 'stTerminated',
  Trialing: 'stTrialing',
  PastDue: 'stPastDue',
  Partial: 'stPartial',
  Quarantined: 'stQuarantined',
  AwaitingInspection: 'stAwaitingInspection',
  Counting: 'stCounting',
  Review: 'stReview',
  Done: 'stDone',
  Consumed: 'stConsumed',
  Released: 'stReleased',
  Previewed: 'stPreviewed',
  Executed: 'stExecuted',
  available: 'stAvailable',
  degraded: 'stDegraded',
  unavailable: 'stUnavailable',
  unverified: 'stUnverified',
  valid: 'stValid',
  invalid: 'stInvalid',
  duplicate: 'stDuplicate',
  created: 'stCreated',
  'skipped-duplicate': 'stSkippedDuplicate',
  Opening: 'stOpening',
  Receipt: 'stReceipt',
  Reserve: 'stReserve',
  Release: 'stRelease',
  Consume: 'stConsume',
  Waste: 'stWaste',
  Adjust: 'stAdjust',
  TransferOut: 'stTransferOut',
  TransferIn: 'stTransferIn',
  UnderInvestigation: 'stUnderInvestigation',
  ActionRequired: 'stActionRequired',
  InRework: 'stInRework',
  AwaitingVerification: 'stAwaitingVerification',
  Verified: 'stVerified',
  Live: 'stLive',
  RequiresReview: 'stRequiresReview',
  EvidenceAvailable: 'stEvidenceAvailable',
  EvidenceMissing: 'stEvidenceMissing',
  UnderReview: 'stUnderReview',
  Mitigated: 'stMitigated',
  Observation: 'stObservation',
  Confirmed: 'stConfirmed',
  Suspected: 'stSuspected',
  Monitoring: 'stMonitoring',
};

export function statusText(t: Record<string, unknown>, code: string): string {
  const key = STATUS_KEYS[code];
  const dict = t as Record<string, string>;
  return key === undefined ? code : (dict[key] ?? code);
}

export function StatusText({ code }: { code: string }) {
  const { t } = useLang();
  return <>{statusText(t as unknown as Record<string, unknown>, code)}</>;
}

/** Direction-aware progress arrows: forward points inline-end, back points
 * inline-start. Decorative (aria-hidden) — the adjacent label names the action.
 * Optional className is appended (additive) so landing/detail surfaces can
 * size or tint the glyph without duplicating markup; default rendering is
 * unchanged when no className is passed. */
export function FwdArrow({ className }: { className?: string }) {
  return (
    <span
      aria-hidden
      className={className ? `inline-block rtl:rotate-180 ${className}` : 'inline-block rtl:rotate-180'}
    >
      <ArrowRight className="h-4 w-4 shrink-0" />
    </span>
  );
}

export function BackArrow({ className }: { className?: string }) {
  return (
    <span
      aria-hidden
      className={className ? `inline-block rtl:rotate-180 ${className}` : 'inline-block rtl:rotate-180'}
    >
      <ArrowLeft className="h-4 w-4 shrink-0" />
    </span>
  );
}

const pillTone: Record<PillTone, string> = {
  ok: 'bg-[var(--ok-soft)] text-[var(--ok)]',
  warn: 'bg-[var(--warn-soft)] text-[var(--warn)]',
  err: 'bg-[var(--err-soft)] text-[var(--err)]',
  info: 'bg-[var(--info-soft)] text-[var(--info)]',
  mute: 'bg-[var(--bg)] text-[var(--ink-2)]',
  craft: 'bg-[var(--craft-soft)] text-[var(--craft)]',
};

export function Pill({ tone = 'mute', children }: { tone?: PillTone; children: ReactNode }) {
  return (
    <span
      className={`inline-flex min-h-[1.625rem] items-center gap-1 rounded-[var(--r-pill)] px-2.5 text-xs font-semibold ${pillTone[tone]}`}
    >
      <span aria-hidden className="inline-block h-1.5 w-1.5 rounded-full bg-current" />
      {children}
    </span>
  );
}

/** Loading placeholders. The bars are decorative (`aria-hidden`), while the
 *  group carries a single polite status with a visually-hidden "loading" label —
 *  six skeletons no longer mean six "loading" announcements from the bars.
 *  When several skeleton groups render at once, keep `announce` (default) on the
 *  first and pass `announce={false}` to the rest so only one is spoken. The
 *  pulse is `motion-safe:` only; reduced-motion users get static bars. */
export function Skeleton({ lines = 3, announce = true }: { lines?: number; announce?: boolean }) {
  const { t } = useLang();
  return (
    <div
      className="flex flex-col gap-2 overflow-hidden py-2"
      {...(announce
        ? ({ role: 'status', 'aria-live': 'polite', 'aria-atomic': true } as const)
        : ({ 'aria-hidden': true } as const))}
    >
      {announce ? <span className="sr-only">{t.loading}</span> : null}
      {Array.from({ length: lines }).map((_, i) => (
        <div
          key={i}
          aria-hidden
          className="h-9 rounded-[var(--r-sm)] bg-[var(--bg-deep)] motion-safe:animate-pulse"
          style={{ opacity: Math.max(0.15, 1 - i * 0.18) }}
        />
      ))}
    </div>
  );
}

export function Timeline({ items }: { items: { key: string; title: ReactNode; meta?: ReactNode; tone?: PillTone }[] }) {
  if (items.length === 0) return null;
  const dot: Record<PillTone, string> = {
    ok: 'bg-[var(--ok)]',
    warn: 'bg-[var(--warn)]',
    err: 'bg-[var(--err)]',
    info: 'bg-[var(--info)]',
    mute: 'bg-[var(--ink-3)]',
    craft: 'bg-[var(--craft)]',
  };
  return (
    <ol className="flex flex-col gap-3.5">
      {items.map((item) => (
        <li key={item.key} className="flex gap-2.5">
          <span aria-hidden className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${item.tone ? dot[item.tone] : 'bg-[var(--accent)]'}`} />
          <div className="min-w-0">
            <div className="truncate text-sm font-medium">{item.title}</div>
            {item.meta ? <div className="mt-0.5 text-xs st-mute">{item.meta}</div> : null}
          </div>
        </li>
      ))}
    </ol>
  );
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="block">
      <span className="mb-1.5 block text-[0.8125rem] font-semibold">{label}</span>
      {children}
    </label>
  );
}

const fieldCls =
  'w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors placeholder:text-[var(--ink-3)] hover:border-[var(--accent)] focus:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--bg)] disabled:cursor-not-allowed disabled:border-[var(--border)] disabled:bg-[var(--bg)] disabled:text-[var(--ink-3)] disabled:opacity-70 disabled:shadow-none';
const inputCls = `${fieldCls} min-h-[44px]`;

export function TextInput(props: React.InputHTMLAttributes<HTMLInputElement>) {
  return <input {...props} className={`${inputCls} ${props.className ?? ''}`} />;
}

export function Select(props: React.SelectHTMLAttributes<HTMLSelectElement>) {
  return <select {...props} className={`${inputCls} ${props.className ?? ''}`} />;
}

/** Searchable single-select (ARIA combobox). A native `<select>` over a long
 *  server list makes the operator scroll hundreds of rows and hides the fact
 *  that more rows exist; this control filters the options already in hand as
 *  the operator types. Arrow/Home/End move the active row, Enter picks it,
 *  Escape closes without changing the value, and "no matches" is stated
 *  explicitly instead of leaving a silently empty popup.
 *
 *  Render it outside `Field`: the control owns its label so the input keeps a
 *  single accessible name. That visible `<label>` is the only name source
 *  (`aria-labelledby` points at it); a second `aria-label` would be a duplicate
 *  name path that can drift from the visible text. `hint` is metadata (unit,
 *  location) shown at the row end and included in the match, never the
 *  accessible name. */
export function SearchSelect({
  label,
  value,
  onChange,
  options,
  placeholder,
  disabled,
  emptyLabel,
}: {
  label: string;
  value: string;
  onChange: (value: string) => void;
  options: { value: string; label: string; hint?: string }[];
  placeholder?: string;
  disabled?: boolean;
  emptyLabel?: string;
}) {
  const { t } = useLang();
  const id = useId();
  const labelId = `${id}-label`;
  const inputId = `${id}-input`;
  const listId = `${id}-list`;
  const optionId = (index: number) => `${id}-opt-${index}`;
  const rootRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const optionRefs = useRef<(HTMLDivElement | null)[]>([]);
  const [open, setOpen] = useState(false);
  // `null` means "not filtering yet": the full list stays available while the
  // input still shows the current selection (an empty query would look like the
  // selection had been cleared).
  const [query, setQuery] = useState<string | null>(null);
  const [active, setActive] = useState(0);
  const selected = options.find((option) => option.value === value);
  const terms = (query ?? '').trim().toLocaleLowerCase().split(/\s+/).filter(Boolean);
  const matches =
    terms.length === 0
      ? options
      : options.filter((option) => {
          const haystack = `${option.label} ${option.hint ?? ''} ${option.value}`.toLocaleLowerCase();
          return terms.every((term) => haystack.includes(term));
        });
  const activeIndex = matches.length === 0 ? -1 : Math.min(active, matches.length - 1);

  function close() {
    setOpen(false);
    setQuery(null);
  }

  function openList() {
    setOpen(true);
    setQuery(null);
    // Reopening highlights the current selection instead of resetting the
    // operator to the top of a 200-row page.
    const at = options.findIndex((option) => option.value === value);
    setActive(at >= 0 ? at : 0);
  }

  function choose(option: { value: string }) {
    onChange(option.value);
    close();
    setActive(0);
  }

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: PointerEvent) => {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) {
        setOpen(false);
        setQuery(null);
      }
    };
    document.addEventListener('pointerdown', onPointer);
    return () => document.removeEventListener('pointerdown', onPointer);
  }, [open]);

  // Keep the active row inside the popup's own viewport as the operator walks
  // the list with the keyboard.
  useEffect(() => {
    if (!open || activeIndex < 0) return;
    optionRefs.current[activeIndex]?.scrollIntoView({ block: 'nearest' });
  }, [open, activeIndex]);

  function onKeyDown(event: React.KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Escape') {
      if (!open) return;
      event.preventDefault();
      close();
      return;
    }
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (!open) {
        openList();
        return;
      }
      if (matches.length === 0) return;
      const step = event.key === 'ArrowDown' ? 1 : -1;
      setActive(((activeIndex < 0 ? 0 : activeIndex) + step + matches.length) % matches.length);
      return;
    }
    if (event.key === 'Home' || event.key === 'End') {
      if (!open || matches.length === 0) return;
      event.preventDefault();
      setActive(event.key === 'Home' ? 0 : matches.length - 1);
      return;
    }
    if (event.key === 'Enter' && open) {
      // Never let Enter inside an open picker submit the surrounding form.
      event.preventDefault();
      if (activeIndex >= 0) choose(matches[activeIndex]);
    }
  }

  return (
    <div ref={rootRef} className="block">
      <label id={labelId} htmlFor={inputId} className="mb-1.5 block text-[0.8125rem] font-semibold">
        {label}
      </label>
      <div className="relative">
        <input
          ref={inputRef}
          id={inputId}
          type="text"
          role="combobox"
          aria-labelledby={labelId}
          aria-haspopup="listbox"
          aria-expanded={open}
          aria-controls={open && matches.length > 0 ? listId : undefined}
          aria-autocomplete="list"
          aria-activedescendant={open && activeIndex >= 0 ? optionId(activeIndex) : undefined}
          autoComplete="off"
          spellCheck={false}
          disabled={disabled}
          placeholder={placeholder}
          value={open && query !== null ? query : selected?.label ?? value}
          onChange={(event) => {
            setQuery(event.target.value);
            setOpen(true);
            setActive(0);
          }}
          onKeyDown={onKeyDown}
          onFocus={(event) => {
            // Tabbing in then typing replaces the shown label instead of
            // appending to it; a click while closed does the same below.
            event.currentTarget.select();
          }}
          onClick={() => {
            if (open) return;
            openList();
            inputRef.current?.select();
          }}
          onBlur={(event) => {
            if (rootRef.current?.contains(event.relatedTarget as Node | null)) return;
            close();
          }}
          className={`${inputCls} pe-10`}
        />
        <ChevronDown
          aria-hidden
          className="pointer-events-none absolute inset-y-0 end-3 my-auto h-4 w-4 st-faint"
        />
        {open ? (
          matches.length === 0 ? (
            // Outside a listbox: a listbox with no options is an ARIA error,
            // and this message must be announced, not just drawn.
            <div
              id={listId}
              role="status"
              className="absolute inset-x-0 top-full z-[var(--z-popover)] mt-1 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 py-3 text-sm shadow-[var(--shadow-2)] st-faint"
            >
              {emptyLabel ?? t.noResults}
            </div>
          ) : (
            <div
              id={listId}
              role="listbox"
              aria-label={label}
              className="absolute inset-x-0 top-full z-[var(--z-popover)] mt-1 max-h-[min(18rem,50dvh)] overflow-y-auto overscroll-contain rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] p-1 shadow-[var(--shadow-2)]"
            >
              {matches.map((option, index) => (
                <div
                  key={option.value}
                  ref={(node) => {
                    optionRefs.current[index] = node;
                  }}
                  id={optionId(index)}
                  role="option"
                  aria-selected={option.value === value}
                  data-value={option.value}
                  // Keep focus on the input so the combobox keeps both its text
                  // query and its active-descendant announcement.
                  onMouseDown={(event) => event.preventDefault()}
                  onMouseEnter={() => setActive(index)}
                  onClick={() => choose(option)}
                  className={`flex min-h-[44px] cursor-pointer items-center gap-2 rounded-[var(--r-sm)] px-2.5 py-2 text-sm ${
                    index === activeIndex
                      ? 'bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                      : 'hover:bg-[var(--surface-tint)]'
                  }`}
                >
                  <span className="min-w-0 flex-1 truncate text-start">{option.label}</span>
                  {option.hint ? (
                    <span className="tnum shrink-0 text-[0.6875rem] st-faint">
                      <span className="sr-only"> · </span>
                      {option.hint}
                    </span>
                  ) : null}
                  {option.value === value ? (
                    <span aria-hidden className="shrink-0"><Check className="h-4 w-4" strokeWidth={2.5} /></span>
                  ) : null}
                </div>
              ))}
            </div>
          )
        ) : null}
      </div>
    </div>
  );
}

export function TextArea(props: React.TextareaHTMLAttributes<HTMLTextAreaElement>) {
  return <textarea {...props} className={`${fieldCls} min-h-[96px] resize-y leading-6 ${props.className ?? ''}`} />;
}

export function Button({
  children,
  onClick,
  type,
  disabled,
  form,
  className = '',
}: {
  children: React.ReactNode;
  onClick?: React.MouseEventHandler<HTMLButtonElement>;
  type?: 'submit' | 'button' | 'reset';
  disabled?: boolean;
  form?: string;
  className?: string;
}) {
  const reduce = useReducedMotion();
  return (
    <motion.button
      whileTap={reduce ? undefined : { scale: 0.97 }}
      transition={reduce ? { duration: 0 } : { duration: 0.12 }}
      type={type ?? 'button'}
      disabled={disabled}
      form={form}
      onClick={onClick}
      className={`inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:pointer-events-none disabled:opacity-55 ${className}`.trim()}
    >
      {children}
    </motion.button>
  );
}

export function SecondaryButton({
  children,
  className,
  ...props
}: React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return (
    <button
      {...props}
      className={`inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 py-2 text-sm font-semibold text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-hover)] hover:text-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:pointer-events-none disabled:opacity-55 dark:hover:text-[var(--accent)] ${className ?? ''}`.trim()}
    >
      {children}
    </button>
  );
}

/** Default loading state: the CAD cube, centred. Use `Skeleton` where a shape
 *  hint beats a spinner (lists, tables, cards). `compact` sizes it for inline
 *  rows (chip bars, tool strips) instead of a page section. */
export function Loading({
  size = 'md',
  compact = false,
  className = '',
}: {
  size?: 'sm' | 'md' | 'lg';
  compact?: boolean;
  className?: string;
} = {}) {
  const { t } = useLang();
  return (
    <div
      className={`flex w-full items-center justify-center ${compact ? 'py-1' : 'py-8'} ${className}`}
    >
      <CubeLoader size={compact ? 'sm' : size} label={t.loading} />
    </div>
  );
}

/** Accessible two-or-more-way view switch (tablist semantics with arrow-key
 * navigation, RTL-aware). Replaces hand-rolled tab buttons so every view
 * switch in the app shares one behavior, one style, one keyboard contract. */
export function SegmentedControl<T extends string>({
  label,
  options,
  value,
  onChange,
}: {
  label: string;
  options: { value: T; label: string }[];
  value: T;
  onChange: (value: T) => void;
}) {
  const { dir } = useLang();
  const refs = useRef<(HTMLButtonElement | null)[]>([]);
  function focusAt(index: number) {
    const at = (index + options.length) % options.length;
    refs.current[at]?.focus();
    const next = options[at];
    if (next && next.value !== value) onChange(next.value);
  }
  function onKeyDown(event: React.KeyboardEvent) {
    const current = options.findIndex((o) => o.value === value);
    const rtl = dir === 'rtl';
    if (event.key === 'ArrowRight') { event.preventDefault(); focusAt(current + (rtl ? -1 : 1)); }
    else if (event.key === 'ArrowLeft') { event.preventDefault(); focusAt(current + (rtl ? 1 : -1)); }
    else if (event.key === 'Home') { event.preventDefault(); focusAt(0); }
    else if (event.key === 'End') { event.preventDefault(); focusAt(options.length - 1); }
  }
  return (
    <div role="tablist" aria-label={label} onKeyDown={onKeyDown} className="flex flex-wrap gap-2">
      {options.map((o, i) => (
        <button
          key={o.value}
          ref={(el) => { refs.current[i] = el; }}
          type="button"
          role="tab"
          aria-selected={value === o.value}
          tabIndex={value === o.value ? 0 : -1}
          onClick={() => { if (o.value !== value) onChange(o.value); }}
          className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] border px-4 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] ${
            value === o.value
              ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
              : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--accent)]'
          }`}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}

/** Empty surface. `action` is the next real step (a link or button) and
 *  `title` distinguishes "nothing yet" from "nothing matched"; both are
 *  optional so the existing text-only call sites keep working. */
export function Empty({ children, action, title }: { children?: ReactNode; action?: ReactNode; title?: string }) {
  const { t } = useLang();
  return (
    <div
      className="flex flex-col items-center gap-1.5 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-8 text-center"
    >
      <span aria-hidden className="mb-1 inline-flex h-10 w-10 items-center justify-center rounded-full border border-[var(--border)] bg-[var(--surface)] st-faint">
        <Inbox className="h-5 w-5" />
      </span>
      {title ? <p className="text-sm font-semibold text-[var(--ink)]">{title}</p> : null}
      <p className="max-w-[52ch] break-words text-sm st-mute">{children ?? t.empty}</p>
      {action ? <div className="mt-2 flex max-w-full flex-wrap justify-center gap-2">{action}</div> : null}
    </div>
  );
}

export function ErrorBox({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { t } = useLang();
  // Single localized message per failure via the shared interpreter: ApiError resolves from
  // the stable problem `code` (backend titles/details are never displayed — they stay in the
  // request locale for diagnostics, not as UI copy). Plain Errors are authored client-side
  // with dictionary strings, so they render as-is. Raw transport text never reaches the UI.
  const interpreted = interpretApiError(error, t);
  const isApi = error instanceof ApiError;
  // Verbatim only for authored client-side messages; everything else (API problems,
  // transport failures, unexpected values) renders the localized interpretation.
  const plainMessage =
    interpreted.verbatim && error instanceof Error && error.message ? error.message : null;
  return (
    <div
      className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3.5 text-sm st-err"
      role="alert"
    >
      <p className="break-words font-medium">{plainMessage ?? interpreted.message}</p>
      {isApi && interpreted.fields.length > 0 ? (
        <p className="mt-1 text-xs st-mute">
          {t.errCheckFields} <span className="tnum" dir="ltr">{interpreted.fields.join(', ')}</span>
        </p>
      ) : null}
      {isApi && interpreted.reference ? (
        <details className="group/ref mt-2">
          <summary className="inline-flex min-h-[44px] cursor-pointer list-none items-center gap-1 rounded-[var(--r-sm)] text-xs font-medium st-faint underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] [&::-webkit-details-marker]:hidden">
            {t.errTechDetails}
          </summary>
          <p className="tnum mt-0.5 break-all font-mono text-[0.68rem] leading-5 st-faint" dir="ltr">
            {interpreted.reference}
          </p>
        </details>
      ) : null}
      {onRetry ? (
        <button
          type="button"
          onClick={onRetry}
          className="mt-2 inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 py-2 text-xs font-semibold text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-hover)] hover:text-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
        >
          {t.retry}
        </button>
      ) : null}
    </div>
  );
}

/** Accessible modal dialog: the background is inert while open, Tab is contained
 * (wraps first↔last focusable), Escape closes, focus enters on open and returns
 * to the trigger on close. Scale/translate motion is zeroed under
 * `prefers-reduced-motion`. */
export function Dialog({
  title,
  onClose,
  children,
  wide,
  fill,
  describedBy,
}: {
  title: string;
  onClose: () => void;
  children: ReactNode;
  /** Opt-in wider panel for content-rich overlays (command center). Default stays narrow. */
  wide?: boolean;
  /** Fixed header + internally scrolling body (command palette). The panel
   *  itself never scrolls, so there is exactly one scrollbar inside the body
   *  and the title/search stays pinned while results move. */
  fill?: boolean;
  /** id of the body copy that explains the consequence; exposes it as the
   * dialog's accessible description. Omit for self-explanatory panels. */
  describedBy?: string;
}) {
  const reduce = useReducedMotion();
  const rootRef = useRef<HTMLDivElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  // Capture the opener during render, before a child's `autoFocus` moves focus
  // into the panel. Capturing in the mount effect recorded the search input for
  // the command palette, so closing it restored focus to a node that unmounted
  // (activeElement fell to <body>). Render runs before children commit focus.
  const returnFocus = useRef<Element | null>(null);
  if (returnFocus.current === null) returnFocus.current = document.activeElement;
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') onClose();
    };
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [onClose]);

  // Focus contract and background inertness, in one effect so the cleanup runs
  // in the right order: un-inert the page, then restore the trigger's focus.
  // (Two effects would restore focus while the trigger is still inert, which
  // silently drops it to <body>.) A descendant that asked for autofocus keeps
  // focus; otherwise the panel itself takes it.
  useEffect(() => {
    const root = rootRef.current;
    const panel = panelRef.current;
    if (!root || !panel) return;
    const restoreBackground = inertOutside(root);
    // Modal scroll lock: without this, wheel/touch scroll chains to the page
    // behind the dialog (the drawer and landing modals already do this).
    const previousOverflow = document.documentElement.style.overflow;
    document.documentElement.style.overflow = 'hidden';
    if (!panel.contains(document.activeElement)) {
      const auto = panel.querySelector<HTMLElement>('[data-autofocus], [autofocus]');
      (auto ?? panel).focus();
    }
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Tab') return;
      // Only the dialog that owns focus wraps. A second dialog mounted above
      // this one (or focus sitting outside) must not steal the key press, and
      // the nearest dialog ancestor is the correct owner in nested cases.
      const active = document.activeElement;
      if (!(active instanceof Element) || active.closest('[role="dialog"]') !== panel) return;
      const items = tabbablesIn(panel);
      if (items.length === 0) {
        event.preventDefault();
        panel.focus();
        return;
      }
      const first = items[0];
      const last = items[items.length - 1];
      if (active === panel) {
        // The panel itself holds focus on open; Shift+Tab from here would leave
        // the document entirely, so send it to the end of the dialog instead.
        event.preventDefault();
        (event.shiftKey ? last : first)?.focus();
      } else if (event.shiftKey && active === first) {
        event.preventDefault();
        last?.focus();
      } else if (!event.shiftKey && active === last) {
        event.preventDefault();
        first?.focus();
      }
    };
    root.addEventListener('keydown', onKeyDown);
    return () => {
      root.removeEventListener('keydown', onKeyDown);
      document.documentElement.style.overflow = previousOverflow;
      restoreBackground();
      // StrictMode replays mount effects in development while the panel is
      // still connected; restoring here would fight that second run and pull
      // focus off an autofocused input. A real close has already detached it.
      if (panelRef.current && document.contains(panelRef.current)) return;
      const target = returnFocus.current;
      if (
        target instanceof HTMLElement &&
        target !== document.body &&
        document.contains(target)
      ) {
        target.focus();
        return;
      }
      // The opener was removed by the navigation this dialog triggered (or the
      // palette opened from a non-focusable area). Land on a visible palette
      // trigger or a stable landmark instead of leaving activeElement on <body>.
      const triggers = Array.from(document.querySelectorAll<HTMLElement>('[data-palette-trigger]'));
      const fallback =
        triggers.find((el) => el.getClientRects().length > 0) ??
        document.getElementById('main-content');
      fallback?.focus();
    };
  }, []);

  return (
    <motion.div
      ref={rootRef}
      className="fixed inset-0 z-[var(--z-modal)] flex items-end justify-center overscroll-contain bg-black/50 p-0 sm:items-center sm:p-4"
      initial={reduce ? false : { opacity: 0 }}
      animate={{ opacity: 1 }}
      exit={reduce ? { opacity: 1 } : { opacity: 0 }}
      transition={reduce ? { duration: 0 } : { duration: 0.2 }}
      onClick={onClose}
      role="presentation"
    >
      <motion.div
        initial={reduce ? false : { y: 24, opacity: 0 }}
        animate={{ y: 0, opacity: 1 }}
        exit={reduce ? { y: 0, opacity: 1 } : { y: 24, opacity: 0 }}
        transition={reduce ? { duration: 0 } : { duration: 0.24, ease: [0.2, 0.7, 0.3, 1] }}
        ref={panelRef}
        tabIndex={-1}
        className={`max-h-[92dvh] w-full min-w-0 ${wide ? 'max-w-xl' : 'max-w-md'} ${fill ? 'flex flex-col overflow-hidden' : 'overflow-auto overscroll-contain'} rounded-t-[1.75rem] border border-[var(--border)] bg-[var(--surface)] p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))] shadow-[var(--shadow-2)] before:mx-auto before:mb-3 before:block before:h-1.5 before:w-11 before:shrink-0 before:rounded-full before:bg-[var(--border-strong)] before:content-[''] focus-visible:outline-none sm:rounded-[1.5rem] sm:p-5 sm:before:hidden`}
        role="dialog"
        aria-modal="true"
        aria-label={title}
        aria-describedby={describedBy}
        onClick={(e) => e.stopPropagation()}
      >
        <h2 className="font-display mb-3 shrink-0 text-base font-bold">{title}</h2>
        {fill ? <div className="flex min-h-0 flex-1 flex-col">{children}</div> : children}
      </motion.div>
    </motion.div>
  );
}

/** Lets menu entries close the popover that owns them. */
const PopoverCloseContext = createContext<(() => void) | null>(null);

/** Compact button-anchored popover for topbar/shell controls (language, theme,
 * typography, profile). One open at a time per trigger; Escape + outside click
 * close; focus moves into the panel on open and returns to the trigger on close.
 * Positioned at the inline-end edge so RTL mirrors automatically.
 *
 * `menu` selects the panel semantics: only panels whose children really are
 * `PopoverItem` menu entries (language, role switcher) opt into menu/menuitemradio
 * so arrow-key semantics are not claimed by content panels (notifications,
 * appearance, profile) that hold ordinary links, paragraphs and controls. */
export function Popover({
  label,
  icon,
  children,
  wide,
  menu = false,
  closeOnSelect = false,
}: {
  label: string;
  icon: ReactNode;
  children: ReactNode;
  wide?: boolean;
  menu?: boolean;
  /** Close after a click inside the panel (settings menus made of buttons, no
   *  native select). The trigger takes focus back through the effect below. */
  closeOnSelect?: boolean;
}) {
  const { dir } = useLang();
  const panelId = useId();
  const [open, setOpen] = useState(false);
  // Near either viewport edge the anchored panel can bleed off-screen. Measure
  // in physical pixels and shift it back inside the viewport (works for both
  // LTR and RTL, and for panels inside constrained containers).
  const [shift, setShift] = useState(0);
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const panelRef = useRef<HTMLDivElement>(null);
  const wasOpen = useRef(false);

  function menuItems(): HTMLButtonElement[] {
    return Array.from(
      panelRef.current?.querySelectorAll<HTMLButtonElement>('[role="menuitemradio"]:not([disabled])') ?? [],
    );
  }

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    const onPointer = (event: PointerEvent) => {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    // Deliberately no auto-focus into the panel on open: moving focus on open
    // stole the drawer's initial focus in testing (auto-open races with the
    // mount focus). Keyboard users reach panel items with Tab; Escape closes
    // and focus returns to the trigger via the effect below.
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
    };
  }, [open ]);

  useEffect(() => {
    // Return focus only on close-after-open; never steal it on mount.
    if (wasOpen.current && !open) triggerRef.current?.focus();
    wasOpen.current = open;
  }, [open ]);

  useEffect(() => {
    if (!open) {
      setShift(0);
      return;
    }
    const panel = panelRef.current;
    if (!panel) return;
    const measure = () => {
      if (!panelRef.current) return;
      const el = panelRef.current;
      const previous = el.style.transform;
      el.style.transform = '';
      const rect = el.getBoundingClientRect();
      el.style.transform = previous;
      const pad = 8;
      const vw = window.innerWidth;
      let delta = 0;
      if (rect.left < pad) delta = pad - rect.left;
      else if (rect.right > vw - pad) delta = vw - pad - rect.right;
      setShift((prev) => (prev === Math.round(delta) ? prev : Math.round(delta)));
    };
    measure();
    window.addEventListener('resize', measure);
    window.addEventListener('scroll', measure, true);
    return () => {
      window.removeEventListener('resize', measure);
      window.removeEventListener('scroll', measure, true);
    };
  }, [open, dir, wide]);

  return (
    <div
      ref={rootRef}
      data-popover-root
      className="relative"
      // Popover interactions must not bubble to containers that close on any
      // click (e.g. the mobile drawer body closes on navigation taps; picking
      // a language must not dismiss the drawer mid-interaction). Escape and
      // outside-pointer still close via the document listeners above.
      onClick={(e) => e.stopPropagation()}
    >
      <button
        ref={triggerRef}
        type="button"
        aria-label={label}
        title={label}
        aria-haspopup={menu ? 'menu' : undefined}
        aria-expanded={open}
        aria-controls={open ? panelId : undefined}
        onClick={() => setOpen((v) => !v)}
        onKeyDown={(event) => {
          if (!menu || (event.key !== 'ArrowDown' && event.key !== 'ArrowUp')) return;
          event.preventDefault();
          if (open) {
            const items = menuItems();
            (event.key === 'ArrowUp' ? items[items.length - 1] : items[0])?.focus();
            return;
          }
          setOpen(true);
          requestAnimationFrame(() => {
            const items = menuItems();
            (event.key === 'ArrowUp' ? items[items.length - 1] : items[0])?.focus();
          });
        }}
        className="flex min-h-[44px] min-w-[44px] items-center justify-center gap-1 rounded-[var(--r-sm)] px-2 text-sm st-mute transition-colors hover:bg-[var(--bg)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
      >
        {icon}
      </button>
      {open ? (
        <PopoverCloseContext.Provider value={() => setOpen(false)}>
          <div
            ref={panelRef}
            id={panelId}
            data-popover-panel
            role={menu ? 'menu' : 'group'}
            aria-label={label}
            onClick={closeOnSelect ? () => setOpen(false) : undefined}
            onKeyDown={(event) => {
              if (!menu) return;
              if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;
              const items = menuItems();
              if (items.length === 0) return;
              event.preventDefault();
              const current = items.indexOf(document.activeElement as HTMLButtonElement);
              let next: number;
              if (event.key === 'Home') next = 0;
              else if (event.key === 'End') next = items.length - 1;
              else if (event.key === 'ArrowDown') next = current < 0 ? 0 : (current + 1) % items.length;
              else next = current < 0 ? items.length - 1 : (current - 1 + items.length) % items.length;
              items[next]?.focus();
            }}
            className={`absolute end-0 top-[calc(100%+6px)] z-[var(--z-popover)] ${wide ? 'w-72' : 'w-60'} max-h-[min(70dvh,30rem)] max-w-[calc(100vw-2rem)] overflow-y-auto overscroll-contain rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2 text-[var(--ink)] shadow-[var(--shadow-2)]`}
            style={shift ? { transform: `translateX(${shift}px)` } : undefined}
          >
            {children}
          </div>
        </PopoverCloseContext.Provider>
      ) : null}
    </div>
  );
}

/** One selectable row inside a Popover menu. */
export function PopoverItem({
  selected,
  onSelect,
  children,
}: {
  selected?: boolean;
  onSelect: () => void;
  children: ReactNode;
}) {
  const close = useContext(PopoverCloseContext);
  return (
    <button
      type="button"
      role="menuitemradio"
      aria-checked={selected ?? false}
      onClick={() => {
        onSelect();
        // A chosen menu entry ends the request; the trigger regains focus.
        close?.();
      }}
      className={`flex min-h-[44px] w-full items-center justify-between gap-2 rounded-[var(--r-sm)] px-3 py-2 text-start text-sm transition-colors hover:bg-[var(--bg)] focus-visible:bg-[var(--bg)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-inset ${selected ? 'font-bold text-[var(--accent-ink)]' : ''}`}
    >
      <span className="min-w-0 truncate">{children}</span>
      {selected ? (
        <span aria-hidden className="shrink-0 font-bold"><Check className="h-4 w-4" strokeWidth={2.5} /></span>
      ) : null}
    </button>
  );
}

/** Confirm dialog for destructive/consequential actions: explains the effect first,
 * requires an explicit confirmation click. Rendered through the shared Dialog
 * (Escape + overlay close, focus semantics). */
/** Safe in-app file preview (Phase 70). Only server-sniffed image/pdf blobs are
 * rendered, fetched through the existing authorized download endpoint — the
 * same bytes the Download button serves, never a public URL. HTML/SVG/office
 * formats are deliberately excluded (script/style execution surface). Blob
 * URLs are caller-owned memory; the caller revokes on dialog close. */
export function FilePreviewDialog({ file, onClose }: {
  file: { url: string; name: string; contentType: string };
  onClose: () => void;
}) {
  const isImage = file.contentType === 'image/png' || file.contentType === 'image/jpeg';
  const isPdf = file.contentType === 'application/pdf';
  return (
    <Dialog title={file.name} onClose={onClose}>
      {isImage ? (
        <img src={file.url} alt={file.name} className="max-h-[70dvh] w-full rounded-[var(--r-sm)] border border-[var(--border)] object-contain" />
      ) : isPdf ? (
        <iframe src={file.url} title={file.name} className="h-[70dvh] w-full rounded-[var(--r-sm)] border border-[var(--border)]" />
      ) : null}
    </Dialog>
  );
}

/** Shared page-size options + URL parsing for list pagers (Phase 71). Size
 * lives in the URL (`size`, default 25) so deep links and reloads keep the
 * density choice; `page * size >= total` is the end-of-list gate. */
export const PAGE_SIZES = [10, 25, 50, 100];
export function parsePageSize(value: string | null): number {
  const n = Number(value);
  return PAGE_SIZES.includes(n) ? n : 25;
}

/** MP09 shared list pager: one prev/next + page/size contract for every
 * server-paginated list (replaces five hand-rolled copies). Visual no-op by
 * design — same 44px targets, same tnum counter, same size picker. */
export function Pager({ page, pages, size, prevLabel, nextLabel, sizeLabel, onPrev, onNext, onSizeChange }: {
  page: number;
  pages: number;
  size: number;
  prevLabel: string;
  nextLabel: string;
  sizeLabel: string;
  onPrev: () => void;
  onNext: () => void;
  onSizeChange: (next: number) => void;
}) {
  const { lang } = useLang();
  const navBtn =
    'inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 text-sm transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:pointer-events-none disabled:opacity-45';
  return (
    <div className="mt-2.5 grid grid-cols-[auto_minmax(0,1fr)_auto] items-center gap-x-2 gap-y-1.5">
      <button
        type="button"
        disabled={page <= 1}
        onClick={onPrev}
        aria-label={prevLabel}
        title={prevLabel}
        className={navBtn}
      >
        <BackArrow />
      </button>
      <span className="tnum flex min-w-0 flex-wrap items-center justify-center gap-x-2 gap-y-1 text-xs st-mute" dir="ltr">
        <span className="whitespace-nowrap">{formatCount(page, lang)} / {formatCount(pages, lang)}</span>
        <label className="flex min-w-0 items-center gap-1">
          <span className="sr-only">{sizeLabel}</span>
          <Select
            value={String(size)}
            onChange={(e) => onSizeChange(Number(e.target.value))}
            aria-label={sizeLabel}
            className="!w-auto !min-w-[4.25rem] !py-1 text-xs"
          >
            {PAGE_SIZES.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </Select>
        </label>
      </span>
      <button
        type="button"
        disabled={page >= pages}
        onClick={onNext}
        aria-label={nextLabel}
        title={nextLabel}
        className={navBtn}
      >
        <FwdArrow />
      </button>
    </div>
  );
}

export function ConfirmDialog({
  title,
  body,
  confirmLabel,
  cancelLabel,
  danger = true,
  busy = false,
  onConfirm,
  onCancel,
}: {
  title: string;
  body: ReactNode;
  confirmLabel: string;
  cancelLabel: string;
  danger?: boolean;
  busy?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  // The consequence text is the dialog's accessible description: screen readers
  // hear what the action does when the dialog opens, not just its title.
  const bodyId = useId();
  return (
    <Dialog title={title} onClose={onCancel} describedBy={bodyId}>
      <div id={bodyId} className="text-sm st-mute">{body}</div>
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton type="button" onClick={onCancel} disabled={busy}>
          {cancelLabel}
        </SecondaryButton>
        <button
          type="button"
          disabled={busy}
          onClick={onConfirm}
          className={`inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] px-4 py-2 text-sm font-semibold shadow-[var(--shadow-1)] transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:pointer-events-none disabled:opacity-55 ${
            danger
              ? 'bg-[var(--err)] text-[var(--on-err)] hover:brightness-110'
              : 'bg-[var(--accent)] text-[var(--on-accent)] hover:bg-[var(--accent-ink)]'
          }`}
        >
          {confirmLabel}
        </button>
      </div>
    </Dialog>
  );
}

/** Reason dialog: like ConfirmDialog but requires a typed reason (min 3 chars).
 * Replaces window.prompt: accessible, localized, cancellable, validation-announced. */
export function ReasonDialog({
  title,
  reasonLabel,
  tooShortLabel,
  reason,
  onReasonChange,
  confirmLabel,
  cancelLabel,
  busy = false,
  onConfirm,
  onCancel,
  consequence,
}: {
  title: string;
  reasonLabel: string;
  tooShortLabel: string;
  reason: string;
  onReasonChange: (value: string) => void;
  confirmLabel: string;
  cancelLabel: string;
  busy?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
  /** Consequence copy shown above the input; exposed as the dialog's
   * accessible description alongside the reason hint. */
  consequence?: ReactNode;
}) {
  const valid = reason.trim().length >= 3;
  const consequenceId = useId();
  const hintId = useId();
  return (
    <Dialog title={title} onClose={onCancel} describedBy={consequence ? consequenceId : undefined}>
      {consequence ? (
        <p id={consequenceId} className="mb-3 break-words text-sm st-mute">{consequence}</p>
      ) : null}
      <Field label={reasonLabel}>
        <TextInput
          value={reason}
          onChange={(e) => onReasonChange(e.target.value)}
          maxLength={1000}
          aria-required="true"
          aria-invalid={reason.length > 0 && !valid ? true : undefined}
          aria-describedby={hintId}
          autoFocus
        />
      </Field>
      <p id={hintId} className="mt-1 text-xs st-faint" role={valid ? undefined : 'alert'}>
        {valid ? '' : tooShortLabel}
      </p>
      <div className="mt-4 flex flex-wrap justify-end gap-2">
        <SecondaryButton type="button" onClick={onCancel} disabled={busy}>
          {cancelLabel}
        </SecondaryButton>
        <button
          type="button"
          disabled={busy || !valid}
          onClick={onConfirm}
          className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--err)] px-4 py-2 text-sm font-semibold text-[var(--on-err)] shadow-[var(--shadow-1)] transition-colors hover:brightness-110 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] disabled:pointer-events-none disabled:opacity-55"
        >
          {confirmLabel}
        </button>
      </div>
    </Dialog>
  );
}

/** Mutation lifecycle, exposed as a string so pages can gate UI on it and hand
 * it straight to `MutationStatus` without inventing their own flags. */
export type MutationStatusValue = 'idle' | 'pending' | 'success' | 'error';

/** Shared mutation runner: busy guard + single error slot + refresh-on-success (§17.2).
 * Success always refreshes the displayed data; failure surfaces exactly once via ErrorBox.
 * Replaces the per-page `run()` copies (Members/Governance/ClinicDetail/CatalogItemDetail).
 * Returns true on success so callers can gate post-success UI (dialog close, draft
 * clear) — chaining `.then(close)` unconditionally discards errors and user input.
 * `status` adds the success channel: render `<MutationStatus status={mutation.status} />`
 * to announce success politely (errors still go through `ErrorBox`, role=alert). */
export function useMutation(): {
  error: unknown;
  busy: boolean;
  status: MutationStatusValue;
  run: (action: () => Promise<unknown>, refresh?: () => void) => Promise<boolean>;
  clearError: () => void;
} {
  const [, setError] = useState<unknown>(null);
  const errorRef = useRef<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [status, setStatus] = useState<MutationStatusValue>('idle');
  const busyRef = useRef(false);
  async function run(action: () => Promise<unknown>, refresh?: () => void) {
    if (busyRef.current) return false;
    busyRef.current = true;
    setBusy(true);
    setStatus('pending');
    errorRef.current = null;
    setError(null);
    try {
      await action();
      refresh?.();
      setStatus('success');
      return true;
    } catch (err) {
      // Update the ref synchronously so `const ok = await mutation.run(...)`
      // callers reading `mutation.error` right after the await see the
      // failure on the first attempt (not the next render's closure value).
      errorRef.current = err;
      setError(err);
      setStatus('error');
      return false;
    } finally {
      busyRef.current = false;
      setBusy(false);
    }
  }
  const clearError = () => {
    errorRef.current = null;
    setError(null);
  };
  return {
    get error() { return errorRef.current; },
    busy, status, run, clearError,
  };
}

/** Polite live region for a mutation's success channel. Render it once per
 * `useMutation` (inside the same dialog/section as the action) and always —
 * conditional mounting is what makes live regions unreliable. Stays silent for
 * idle/pending/error: failures are already announced by `ErrorBox` (role=alert),
 * so announcing here too would double every error. Visually hidden.
 *
 *   const mutation = useMutation();
 *   …
 *   <MutationStatus status={mutation.status} />
 *   <MutationStatus status={mutation.status} message={t.someLabel} /> */
export function MutationStatus({
  status,
  message,
  className = '',
}: {
  status: MutationStatusValue;
  /** Localized success copy; defaults to the shared "Saved." string. */
  message?: string;
  className?: string;
}) {
  const { t } = useLang();
  return (
    <p role="status" aria-live="polite" aria-atomic="true" className={`sr-only ${className}`}>
      {status === 'success' ? (message ?? t.docSaved) : ''}
    </p>
  );
}

/** Four-language selector: native names (never translated), keeps the current route and form
 * state — only the dictionary, dir, locale and fonts change. The active language lists
 * first (visible without scrolling); the rest keep the shared LANGS order. `narrow` swaps
 * the native names for code-only labels (FA/EN/AR/DE) with a native-name tooltip — for
 * tight landing-header widths where full names would crowd the sign-in/register pair.
 * The wrapping <label> is the single accessible name (no aria-label duplication); the
 * globe pictogram is reserved for `compact`, where the text label goes sr-only. */
export function LanguageSelect({
  compact = false,
  dark = false,
  narrow = false,
  quiet = false,
}: {
  compact?: boolean;
  dark?: boolean;
  narrow?: boolean;
  /** Landing header variant: no glint, no color transitions, no paint work. */
  quiet?: boolean;
}) {
  const { t, lang, setLang } = useLang();
  // Active language first; remaining entries keep the product order (fa, en, ar, de).
  const ordered = [lang, ...LANGS.filter((code) => code !== lang)];
  // Full native names span ~4rem (فارسی) to ~5rem (English/العربية/Deutsch): pin a
  // min-width so switching language never reflows the header/sheet row around the pill.
  // Code-only (narrow) labels are uniform, so no pin is needed there.
  const widthStable = narrow ? '' : 'min-w-[6rem] ';
  const options = ordered.map((code) => (
    <option key={code} value={code} aria-label={narrow ? LANG_NAMES[code] : undefined}>
      {narrow ? code.toUpperCase() : LANG_NAMES[code]}
    </option>
  ));
  return (
    <label className={`flex items-center gap-2 text-xs ${dark ? 'text-[var(--m-night-body)]' : 'st-mute'} ${compact ? '' : 'min-h-[44px]'}`}>
      {compact ? <span aria-hidden><Globe className="h-4 w-4" /></span> : null}
      <span className={compact ? 'sr-only' : ''}>{t.language}</span>
      {dark ? (
        // Midnight variant (landing header/sheet only): pill radius, logical ps/pe so
        // the dropdown indicator always gets inline-end room and text starts off the
        // rounded edge in both directions. The native arrow is replaced by a custom
        // currentColor chevron (appearance-none): the light color-scheme's native glyph
        // is dark-on-dark and effectively invisible on the blue-black pill. Focus is
        // pinned to a cyan ring with !important because the marketing focus rules in
        // index.css are unlayered (they beat ordinary utilities), and the mobile sheet
        // inherits the wrong backdrop color otherwise. The cyan border brighten on
        // hover echoes the studio's focus accent; a 250%-wide diagonal glint band
        // (parked off-pill at rest) sweeps across on hover via a background-position
        // transition — CSS only, gated behind motion-safe so prefers-reduced-motion
        // users get the plain wash. Options stay forced white-on-black so the list
        // stays readable whatever the surrounding dark chrome does.
        <span className="group relative">
          <select
            title={narrow ? LANG_NAMES[lang] : undefined}
            value={lang}
            onChange={(e) => {
              const next = e.target.value;
              if (next === 'fa' || next === 'en' || next === 'ar' || next === 'de' || next === 'ru') setLang(next);
            }}
            className={
              quiet
                ? `${widthStable}min-h-[44px] cursor-pointer appearance-none rounded-full border border-white/15 bg-transparent ps-3 pe-6 py-1.5 text-[0.86rem] font-semibold text-white focus-visible:border-[var(--m-cyan)] focus-visible:outline-none! focus-visible:ring-2! focus-visible:ring-[var(--m-cyan)]/60! [&>option]:bg-white [&>option]:text-black`
                : `${widthStable}min-h-[44px] cursor-pointer appearance-none rounded-full border border-[var(--m-night-line)] bg-transparent ps-3 pe-6 py-1.5 text-[0.86rem] font-semibold text-white bg-[linear-gradient(105deg,transparent_48%,rgb(255_255_255/0.14)_54%,transparent_60%)] [background-size:250%_100%] [background-position:100%_0%] hover:border-[var(--m-cyan)]/45 hover:bg-white/5 hover:[background-position:0%_0%] focus-visible:border-[var(--m-cyan)] focus-visible:outline-none! focus-visible:ring-2! focus-visible:ring-[var(--m-cyan)]/60! [&>option]:bg-white [&>option]:text-black motion-safe:[transition:background-position_0.7s_cubic-bezier(0.22,1,0.36,1),background-color_0.25s_ease,border-color_0.25s_ease,color_0.25s_ease]`
            }
          >
            {options}
          </select>
          <svg
            aria-hidden
            viewBox="0 0 16 16"
            className={`pointer-events-none absolute end-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-white ${quiet ? '' : 'transition-colors group-hover:text-[var(--m-cyan)]'}`}
            fill="none"
            stroke="currentColor"
            strokeWidth={2}
            strokeLinecap="round"
            strokeLinejoin="round"
          >
            <path d="m4 6 4 4 4-4" />
          </svg>
        </span>
      ) : (
        <select
          title={narrow ? LANG_NAMES[lang] : undefined}
          value={lang}
          onChange={(e) => {
            const next = e.target.value;
            if (next === 'fa' || next === 'en' || next === 'ar' || next === 'de' || next === 'ru') setLang(next);
          }}
          className={`${widthStable}min-h-[44px] cursor-pointer rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] ps-2 pe-3 py-1.5 text-[var(--ink)]`}
        >
          {options}
        </select>
      )}
    </label>
  );
}
