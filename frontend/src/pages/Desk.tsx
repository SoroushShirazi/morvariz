// G37: org-level service desk (support.manage). Filterable ticket queue across
// cases with drill-down to the case; creation and transitions live on the case
// detail section where the case context exists. Response/resolution times are
// measured facts from the server; overdue is a rule flag on the manual target.

import { useEffect, useState } from 'react';
import type { ChangeEvent, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { CalendarDays, ChevronDown, Clock, Inbox, RotateCcw, Search, X } from 'lucide-react';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime } from '../i18n/format';
import { useDisplayPrefs } from '../theme/display';
import { BackArrow, ErrorBox, FwdArrow, PAGE_SIZES, Page, Pill, Select, StatusText, parsePageSize } from '../components/ui';
import { Avatar } from '../components/ui/avatar';
import { Button as ConsoleButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { FilterViews } from '../components/FilterViews';

interface DeskTicket {
  ticketId: string;
  caseId: string;
  clinicId: string;
  category: string;
  priority: string;
  title: string;
  description?: string | null;
  status: string;
  statusNote?: string | null;
  ownerMembershipId?: string | null;
  dueDate?: string | null;
  createdAtUtc: string;
  firstResponseAtUtc?: string | null;
  resolvedAtUtc?: string | null;
  closedAtUtc?: string | null;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  switch (status) {
    case 'Closed':
    case 'Resolved': return 'ok';
    case 'WaitingOnClinic': return 'warn';
    case 'Cancelled': return 'mute';
    default: return 'info';
  }
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

// --- Modern service-desk presentation helpers (local to this page) ---------

/** Status accent rail for board cards: one server status → one token. */
const STATUS_ACCENT: Record<string, string> = {
  Open: 'bg-[var(--info)]',
  InProgress: 'bg-[var(--accent)]',
  WaitingOnClinic: 'bg-[var(--warn)]',
  Resolved: 'bg-[var(--ok)]',
  Closed: 'bg-[var(--ok)]',
  Cancelled: 'bg-[var(--ink-3)]',
};

function deskAccent(status: string): string {
  return STATUS_ACCENT[status] ?? 'bg-[var(--accent)]';
}

function PillSelect({ label, value, onChange, active, children }: {
  label: string;
  value: string;
  onChange: (event: ChangeEvent<HTMLSelectElement>) => void;
  active?: boolean;
  children: ReactNode;
}) {
  return (
    <span className="relative inline-flex min-w-0 max-w-full items-center">
      <select
        value={value}
        onChange={onChange}
        aria-label={label}
        className={`min-h-[44px] max-w-full cursor-pointer appearance-none truncate rounded-[var(--r-pill)] border ps-3 pe-7 text-xs font-semibold transition-colors focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] xl:min-h-0 xl:h-9 ${
          active
            ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
            : 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]'
        }`}
      >
        {children}
      </select>
      <ChevronDown aria-hidden className="pointer-events-none absolute end-2 size-3.5 opacity-70" />
    </span>
  );
}

function pillToggleClass(active: boolean): string {
  return `inline-flex min-h-[44px] max-w-full items-center gap-1.5 rounded-[var(--r-pill)] border px-3 py-1.5 text-start text-xs font-semibold leading-snug transition-colors focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] sm:py-0 xl:min-h-0 xl:h-9 ${
    active
      ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
      : 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]'
  }`;
}

/** Local modern pager (call-site look; the shared Pager stays untouched). */
function DeskPager({ page, pages, size, prevLabel, nextLabel, sizeLabel, onPrev, onNext, onSize }: {
  page: number;
  pages: number;
  size: number;
  prevLabel: string;
  nextLabel: string;
  sizeLabel: string;
  onPrev: () => void;
  onNext: () => void;
  onSize: (next: number) => void;
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2 py-2 shadow-[var(--shadow-1)] sm:py-1.5">
      <ConsoleButton
        variant="secondary"
        size="sm"
        disabled={page <= 1}
        onClick={onPrev}
        aria-label={prevLabel}
        title={prevLabel}
        className="order-1 rounded-full !min-h-[44px] !min-w-[44px] !px-0 sm:order-none"
      >
        <BackArrow />
      </ConsoleButton>
      <div className="tnum order-2 flex min-w-0 flex-1 flex-wrap items-center justify-center gap-2 text-xs st-mute sm:order-none">
        <span className="rounded-full bg-[var(--surface-tint)] px-2.5 py-1 font-semibold text-[var(--ink)]">
          {page} / {pages}
        </span>
        <label className="flex items-center gap-1">
          <span className="sr-only">{sizeLabel}</span>
          <Select
            value={String(size)}
            onChange={(e) => onSize(Number(e.target.value))}
            aria-label={sizeLabel}
            className="!min-h-[44px] !w-auto !rounded-full !border-[var(--border)] !bg-[var(--bg)] !px-2.5 !py-1 text-xs xl:!min-h-[32px]"
          >
            {PAGE_SIZES.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </Select>
        </label>
      </div>
      <ConsoleButton
        variant="secondary"
        size="sm"
        disabled={page >= pages}
        onClick={onNext}
        aria-label={nextLabel}
        title={nextLabel}
        className="order-3 rounded-full !min-h-[44px] !min-w-[44px] !px-0 sm:order-none"
      >
        <FwdArrow />
      </ConsoleButton>
    </div>
  );
}

function DeskSkeleton({ label }: { label: string }) {
  return (
    <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3" role="status" aria-live="polite" aria-label={label}>
      {[0, 1, 2, 3, 4, 5].map((i) => (
        <div
          key={i}
          className="flex flex-col gap-2.5 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
          style={{ opacity: 1 - i * 0.08 }}
        >
          <span className="h-3 w-1/3 animate-pulse rounded-full bg-[var(--bg-deep)]" />
          <span className="h-4 w-4/5 animate-pulse rounded-full bg-[var(--bg-deep)]" />
          <span className="h-2.5 w-3/5 animate-pulse rounded-full bg-[var(--bg-deep)]" />
          <span className="mt-2 h-6 w-full animate-pulse rounded-full bg-[var(--bg-deep)]" />
        </div>
      ))}
    </div>
  );
}

function DeskEmpty({ title, hint, action }: { title: string; hint: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-2 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-4 py-12 text-center">
      <span className="grid h-12 w-12 place-items-center rounded-full bg-[var(--surface-tint)] text-[var(--ink-2)]">
        <Inbox aria-hidden className="size-5" />
      </span>
      <p className="font-display text-sm font-bold">{title}</p>
      <p className="max-w-sm text-xs st-mute">{hint}</p>
      {action}
    </div>
  );
}

export function DeskPage() {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  // URL-persisted filters (Queue/Shipments/Audit pattern): refresh- and
  // share-safe; the form edits drafts until Apply commits them to the URL.
  const [status, setStatus] = useState(() => params.get('status') ?? '');
  const [category, setCategory] = useState(() => params.get('category') ?? '');
  const [priority, setPriority] = useState(() => params.get('priority') ?? '');
  const [owner, setOwner] = useState(() => params.get('owner') ?? '');
  const [overdue, setOverdue] = useState(() => params.get('overdueOnly') === '1');
  // Server-side ticket search (existing `q` parameter on the tickets endpoint).
  const [q, setQ] = useState(() => params.get('q') ?? '');
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const [size, setSize] = useState(() => parsePageSize(params.get('size')));

  // Back/forward sync: drafts initialize from the URL once, but
  // popstate/shared-link navigation swaps the URL without remounting. Mirror
  // it back so the form never disagrees with the address bar or the query
  // that actually ran. Typing never touches the URL — only Apply/navigation
  // does — so in-progress drafts are never clobbered.
  useEffect(() => {
    setStatus(params.get('status') ?? '');
    setCategory(params.get('category') ?? '');
    setPriority(params.get('priority') ?? '');
    setOwner(params.get('owner') ?? '');
    setOverdue(params.get('overdueOnly') === '1');
    setQ(params.get('q') ?? '');
    setSize(parsePageSize(params.get('size')));
  }, [params]);

  /** Commit drafts to the URL. `overrides` lets a control commit its next value
   * in the same tick (state setters are async), so pill filters apply instantly. */
  function commit(
    nextPage = 1,
    nextSize?: number,
    overrides?: {
      status?: string;
      category?: string;
      priority?: string;
      owner?: string;
      overdue?: boolean;
      q?: string;
    },
  ) {
    const s = nextSize ?? size;
    const vStatus = overrides?.status ?? status;
    const vCategory = overrides?.category ?? category;
    const vPriority = overrides?.priority ?? priority;
    const vOwner = overrides?.owner ?? owner;
    const vOverdue = overrides?.overdue ?? overdue;
    const vQ = (overrides?.q ?? q).trim().slice(0, 100);
    const next = new URLSearchParams();
    if (vQ) next.set('q', vQ);
    if (vStatus) next.set('status', vStatus);
    if (vCategory) next.set('category', vCategory);
    if (vPriority) next.set('priority', vPriority);
    if (vOwner) next.set('owner', vOwner);
    if (vOverdue) next.set('overdueOnly', '1');
    if (s !== 25) next.set('size', String(s));
    if (nextPage > 1) next.set('page', String(nextPage));
    setParams(next);
  }

  // Debounced search: 420ms after the last keystroke, always page 1.
  useEffect(() => {
    const current = params.get('q') ?? '';
    if (q === current) return;
    const id = window.setTimeout(() => commit(1, undefined, { q }), 420);
    return () => window.clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [q]);

  function resetFilters() {
    setStatus('');
    setCategory('');
    setPriority('');
    setOwner('');
    setOverdue(false);
    setQ('');
    setParams(new URLSearchParams(size !== 25 ? { size: String(size) } : {}));
  }

  const hasFilters = Boolean(q.trim() || status || category || priority || owner || overdue);

  function applySize(next: number) {
    setSize(next);
    commit(1, next);
  }

  const query =
    `/orgs/${orgId}/tickets?page=${page}&pageSize=${size}` +
    (params.get('q') ? `&q=${encodeURIComponent(params.get('q')!)}` : '') +
    (params.get('status') ? `&status=${encodeURIComponent(params.get('status')!)}` : '') +
    (params.get('category') ? `&category=${encodeURIComponent(params.get('category')!)}` : '') +
    (params.get('priority') ? `&priority=${encodeURIComponent(params.get('priority')!)}` : '') +
    (params.get('owner') ? `&owner=${encodeURIComponent(params.get('owner')!)}` : '') +
    (params.get('overdueOnly') === '1' ? '&overdueOnly=true' : '');
  const desk = useApi<{ items: DeskTicket[]; total: number }>(query);
  const deskPages = Math.max(1, Math.ceil((desk.data?.total ?? 0) / size));
  // Owner names are roster-gated: without users.read the server 403s and rows
  // fall back to Assigned/Unassigned — the server still enforces every action.
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const ownerName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? t.assigned : t.unassigned);
  const ownerOf = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? null;

  const categoryLabel = (c: string) =>
    c === 'Complaint' ? t.catComplaint : c === 'Correction' ? t.catCorrection
      : c === 'DeliveryFollowUp' ? t.catDeliveryFollowUp : t.catRequest;

  function duration(from?: string | null, to?: string | null): string {
    if (!from || !to) return '—';
    const ms = new Date(to).getTime() - new Date(from).getTime();
    if (ms < 0) return '—';
    const h = Math.floor(ms / 3600000);
    if (h < 1) return `${formatCount(Math.max(1, Math.floor(ms / 60000)), lang)} ${t.durationMinute}`;
    if (h < 48) return `${formatCount(h, lang)} ${t.durationHour}`;
    return `${formatCount(Math.floor(h / 24), lang)} ${t.durationDay}`;
  }

  // Dashboard counts: cheap pageSize=1 totals with deep links into the
  // matching filtered queue (Batch61 HomePage pattern). No new endpoints.
  const openCount = useApi<{ items: never[]; total: number }>(
    `/orgs/${orgId}/tickets?status=Open&page=1&pageSize=1`,
  );
  const inProgressCount = useApi<{ items: never[]; total: number }>(
    `/orgs/${orgId}/tickets?status=InProgress&page=1&pageSize=1`,
  );
  const waitingCount = useApi<{ items: never[]; total: number }>(
    `/orgs/${orgId}/tickets?status=WaitingOnClinic&page=1&pageSize=1`,
  );
  const unassignedCount = useApi<{ items: never[]; total: number }>(
    `/orgs/${orgId}/tickets?status=Open&owner=unassigned&page=1&pageSize=1`,
  );

  const [assignError, setAssignError] = useState<unknown>(null);

  async function assign(ticketId: string, membershipId: string, refresh: () => void) {
    setAssignError(null);
    try {
      await api(`/tickets/${ticketId}/assign`, {
        method: 'POST',
        body: JSON.stringify({ ownerMembershipId: membershipId || null }),
      });
      refresh();
    } catch (err) {
      setAssignError(err);
      refresh();
    }
  }

  // Board-style quick status filters, with counts where the page already
  // fetched them (no extra requests).
  const quickStatuses: { value: string; label: string; count?: number }[] = [
    { value: '', label: t.allStatuses },
    { value: 'Open', label: t.ticketOpen, count: openCount.data?.total },
    { value: 'InProgress', label: t.ticketInProgress, count: inProgressCount.data?.total },
    { value: 'WaitingOnClinic', label: t.ticketWaiting, count: waitingCount.data?.total },
    { value: 'Resolved', label: t.ticketResolved },
    { value: 'Closed', label: t.ticketClosed },
    { value: 'Cancelled', label: t.ticketCancelled },
  ];

  return (
    <Page title={t.desk} eyebrow={t.navGroupCases} description={t.deskHint}>
      <div className="flex flex-col gap-4">
        {/* Workload strip: live counts, each a deep link into the filtered queue. */}
        <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-4">
          {[
            { count: openCount.data?.total, label: t.ticketOpen, to: `/org/${orgId}/desk?status=Open`, accent: 'bg-[var(--info)]' },
            { count: inProgressCount.data?.total, label: t.ticketInProgress, to: `/org/${orgId}/desk?status=InProgress`, accent: 'bg-[var(--accent)]' },
            { count: waitingCount.data?.total, label: t.ticketWaiting, to: `/org/${orgId}/desk?status=WaitingOnClinic`, accent: 'bg-[var(--warn)]' },
            { count: unassignedCount.data?.total, label: t.unassigned, to: `/org/${orgId}/desk?status=Open&owner=unassigned`, accent: 'bg-[var(--ink-3)]' },
          ].map((m) => (
            <div
              key={m.to}
              className="group relative min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition motion-safe:hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] sm:p-3.5"
            >
              <span aria-hidden className={`absolute inset-y-0 start-0 w-[3px] ${m.accent}`} />
              <p className="tnum whitespace-nowrap font-display text-2xl font-bold leading-none">{m.count ?? '—'}</p>
              <p className="mt-1.5 break-words text-xs font-semibold leading-snug st-mute">
                <Link to={m.to} className="after:absolute after:inset-0 hover:text-[var(--accent-ink)]">
                  {m.label}
                </Link>
              </p>
            </div>
          ))}
        </div>
        {assignError ? <div><ErrorBox error={assignError} /></div> : null}
        {/* Console toolbar: server search, quick status board filters, pill selects. */}
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <form
            role="search"
            className="flex flex-wrap items-center gap-2"
            onSubmit={(e) => {
              e.preventDefault();
              commit(1, undefined, { q });
            }}
          >
            <span className="relative min-w-0 basis-full sm:min-w-[12rem] sm:flex-1">
              <Search aria-hidden className="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 st-faint" />
              <input
                value={q}
                onChange={(e) => setQ(e.target.value)}
                placeholder={`${t.search}…`}
                aria-label={t.search}
                maxLength={100}
                className="h-11 w-full rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] ps-9 pe-11 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] placeholder:text-[var(--ink-3)] focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] xl:h-10 sm:pe-9"
              />
              {q ? (
                <button
                  type="button"
                  aria-label={t.clearFilters}
                  onClick={() => {
                    setQ('');
                    commit(1, undefined, { q: '' });
                  }}
                  className="absolute end-0.5 top-1/2 grid h-10 w-10 -translate-y-1/2 place-items-center rounded-full st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] sm:end-1 xl:h-8 xl:w-8"
                >
                  <X aria-hidden className="size-4" />
                </button>
              ) : null}
            </span>
            {hasFilters ? (
              <ConsoleButton variant="ghost" size="sm" className="rounded-full" onClick={resetFilters}>
                <RotateCcw aria-hidden />
                {t.clearFilters}
              </ConsoleButton>
            ) : null}
          </form>

          <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
            {quickStatuses.map((s) => (
              <button
                key={s.value || 'all'}
                type="button"
                aria-pressed={status === s.value}
                onClick={() => {
                  setStatus(s.value);
                  commit(1, undefined, { status: s.value });
                }}
                className={pillToggleClass(status === s.value)}
              >
                {s.label}
                {s.count !== undefined ? (
                  <span className="tnum rounded-full bg-[var(--surface)] px-1.5 text-[0.6875rem] font-bold">
                    {s.count ?? '—'}
                  </span>
                ) : null}
              </button>
            ))}
          </div>

          <div className="mt-2 flex flex-wrap items-center gap-2">
            <PillSelect
              label={t.ticketCategory}
              value={category}
              active={!!category}
              onChange={(e) => {
                const next = e.target.value;
                setCategory(next);
                commit(1, undefined, { category: next });
              }}
            >
              <option value="">{t.ticketCategory}: {t.all}</option>
              <option value="Request">{t.catRequest}</option>
              <option value="Complaint">{t.catComplaint}</option>
              <option value="Correction">{t.catCorrection}</option>
              <option value="DeliveryFollowUp">{t.catDeliveryFollowUp}</option>
            </PillSelect>
            <PillSelect
              label={t.ticketPriority}
              value={priority}
              active={!!priority}
              onChange={(e) => {
                const next = e.target.value;
                setPriority(next);
                commit(1, undefined, { priority: next });
              }}
            >
              <option value="">{t.ticketPriority}: {t.all}</option>
              <option value="Normal">{t.normal}</option>
              <option value="Rush">{t.rush}</option>
            </PillSelect>
            <PillSelect
              label={t.ticketOwner}
              value={owner}
              active={!!owner}
              onChange={(e) => {
                const next = e.target.value;
                setOwner(next);
                commit(1, undefined, { owner: next });
              }}
            >
              <option value="">{t.ticketOwner}: {t.anyone}</option>
              <option value="me">{t.assignedToMe}</option>
              <option value="unassigned">{t.unassigned}</option>
              {owner && owner !== 'me' && owner !== 'unassigned' ? (
                <option value={owner}>{ownerName(owner)}</option>
              ) : null}
            </PillSelect>
            <button
              type="button"
              aria-pressed={overdue}
              onClick={() => {
                const next = !overdue;
                setOverdue(next);
                commit(1, undefined, { overdue: next });
              }}
              className={pillToggleClass(overdue)}
            >
              {t.overdue}
            </button>
            <span className="tnum ms-auto shrink-0 whitespace-nowrap rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs font-semibold text-[var(--ink-2)]">
              {desk.data?.total ?? '—'}
            </span>
          </div>

          <div className="mt-2.5 border-t border-[var(--border)] pt-2.5">
            <FilterViews
              scope="desk"
              current={() => ({
                q: q.trim(), status, category, priority, owner, overdueOnly: overdue ? '1' : '',
              })}
              onApply={(p) => {
                setQ(p.q ?? '');
                setStatus(p.status ?? '');
                setCategory(p.category ?? '');
                setPriority(p.priority ?? '');
                setOwner(p.owner ?? '');
                setOverdue(p.overdueOnly === '1');
                const next = new URLSearchParams();
                if (p.q) next.set('q', p.q);
                if (p.status) next.set('status', p.status);
                if (p.category) next.set('category', p.category);
                if (p.priority) next.set('priority', p.priority);
                if (p.owner) next.set('owner', p.owner);
                if (p.overdueOnly === '1') next.set('overdueOnly', '1');
                // Keep the page-size choice: dropping it would silently reset
                // the pager to 25 while the size state still says otherwise.
                if (size !== 25) next.set('size', String(size));
                setParams(next);
              }}
            />
          </div>
        </div>

        <div className="flex flex-col gap-3">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="font-display text-[1rem] font-bold tracking-tight">{t.tickets}</h2>
            <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs font-semibold text-[var(--ink-2)]">
              {desk.data?.total ?? '—'}
            </span>
            {desk.loading && desk.data ? <span role="status" className="text-xs st-mute">{t.loading}</span> : null}
          </div>
          {desk.loading && !desk.data ? (
            <DeskSkeleton label={t.loading} />
          ) : desk.error && !desk.data ? (
            <ErrorBox error={desk.error} onRetry={desk.refresh} />
          ) : !desk.data || desk.data.items.length === 0 ? (
            <>
              {desk.error ? <div><ErrorBox error={desk.error} onRetry={desk.refresh} /></div> : null}
              <DeskEmpty
                title={hasFilters ? t.noResults : t.empty}
                hint={t.noTickets}
                action={hasFilters ? (
                  <ConsoleButton variant="secondary" size="sm" className="mt-1 rounded-full" onClick={resetFilters}>
                    <RotateCcw aria-hidden />
                    {t.clearFilters}
                  </ConsoleButton>
                ) : null}
              />
            </>
          ) : (
            <>
              {desk.error ? <div><ErrorBox error={desk.error} onRetry={desk.refresh} /></div> : null}
              <ul className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3" aria-busy={desk.loading}>
                {desk.data.items.map((k) => (
                  <li key={k.ticketId} className="min-w-0">
                    <article className="group relative flex h-full flex-col gap-2.5 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]">
                      <span aria-hidden className={`absolute inset-x-0 top-0 h-[3px] ${deskAccent(k.status)}`} />
                      <div className="flex items-start justify-between gap-2">
                        <div className="flex min-w-0 flex-1 flex-wrap items-center gap-1.5">
                          <span className="inline-flex min-h-[1.5rem] max-w-full items-center break-words rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.6875rem] font-semibold leading-snug text-[var(--ink-2)]">
                            {categoryLabel(k.category)}
                          </span>
                          {k.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                        </div>
                        <span className="shrink-0">
                          <Pill tone={statusTone(k.status)}><StatusText code={k.status} /></Pill>
                        </span>
                      </div>
                      <Link
                        to={`/org/${orgId}/cases/${k.caseId}`}
                        className="min-w-0 rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                      >
                        <h3 className="line-clamp-2 text-sm font-semibold leading-snug transition-colors group-hover:text-[var(--accent-ink)]" title={k.title}>
                          {k.title}
                        </h3>
                        {k.description ? (
                          <p className="mt-1 line-clamp-2 text-xs st-faint">{k.description}</p>
                        ) : null}
                      </Link>
                      <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs st-faint">
                        {k.dueDate ? (
                          <span className="tnum inline-flex min-h-[1.5rem] items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 font-semibold text-[var(--ink-2)]">
                            <CalendarDays aria-hidden className="size-3" />
                            <span className="sr-only">{t.dueDate}: </span>
                            {formatDateOnly(k.dueDate, lang, { dateStyle: 'medium' })}
                          </span>
                        ) : null}
                        <span className="tnum inline-flex items-center gap-1">
                          <Clock aria-hidden className="size-3" />
                          {formatDateTime(k.createdAtUtc, lang)}
                        </span>
                      </div>
                      <dl className="tnum grid grid-cols-2 gap-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2.5 py-2 text-[0.6875rem]">
                        <div className="min-w-0">
                          <dt className="st-faint">{t.responseTime}</dt>
                          <dd className="break-words font-semibold text-[var(--ink-2)]">
                            {k.firstResponseAtUtc ? duration(k.createdAtUtc, k.firstResponseAtUtc) : '—'}
                          </dd>
                        </div>
                        <div className="min-w-0">
                          <dt className="st-faint">{t.resolutionTime}</dt>
                          <dd className="break-words font-semibold text-[var(--ink-2)]">
                            {k.resolvedAtUtc || k.closedAtUtc
                              ? duration(k.firstResponseAtUtc ?? k.createdAtUtc, k.resolvedAtUtc ?? k.closedAtUtc)
                              : '—'}
                          </dd>
                        </div>
                      </dl>
                      {k.statusNote ? (
                        <p className="rounded-[var(--r-sm)] bg-[var(--bg)] px-2 py-1.5 text-xs st-mute">{k.statusNote}</p>
                      ) : null}
                      <div className="mt-auto flex items-center gap-2 border-t border-[var(--border)] pt-2.5">
                        <Avatar name={ownerOf(k.ownerMembershipId)} size="sm" tone="accent" />
                        <span className="min-w-0 flex-1 truncate text-xs st-mute" title={ownerName(k.ownerMembershipId)}>{ownerName(k.ownerMembershipId)}</span>
                        <Select
                          value={k.ownerMembershipId ?? ''}
                          onChange={(e) => void assign(k.ticketId, e.target.value, desk.refresh)}
                          aria-label={`${t.ticketOwner}: ${k.title}`}
                          className="!min-h-[44px] !w-auto !max-w-[55%] !rounded-full !border-[var(--border)] !bg-[var(--bg)] !px-2 !py-1 text-xs xl:!min-h-[32px] sm:!max-w-[150px]"
                        >
                          <option value="">{t.unassigned}</option>
                          {k.ownerMembershipId && !(roster.data ?? []).some((m) => m.membershipId === k.ownerMembershipId) ? (
                            <option value={k.ownerMembershipId}>{ownerName(k.ownerMembershipId)}</option>
                          ) : null}
                          {(roster.data ?? []).map((m) => (
                            <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                          ))}
                        </Select>
                      </div>
                    </article>
                  </li>
                ))}
              </ul>
              <DeskPager
                page={page}
                pages={deskPages}
                size={size}
                prevLabel={t.prevPage}
                nextLabel={t.nextPage}
                sizeLabel={t.pageSize}
                onPrev={() => commit(page - 1)}
                onNext={() => commit(page + 1)}
                onSize={applySize}
              />
            </>
          )}
        </div>
      </div>
    </Page>
  );
}
