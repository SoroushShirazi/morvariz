// Clinics: searchable roster, create, detail link. Deactivation lives on the detail page
// (reason required). All data from the real CRM API; permission errors surface inline.

import { useMemo, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import {
  ArrowUpRight,
  Building,
  ListChecks,
  Mail,
  Phone,
  Plus,
  Search,
  Stethoscope,
  X,
} from 'lucide-react';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { formatCount } from '../i18n/format';
import { ErrorBox, Page, Pager, Pill, Section, Skeleton, parsePageSize } from '../components/ui';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/utils';
import { useApi } from '../components/useApi';

export interface Clinic {
  clinicId: string;
  name: string;
  contactName?: string | null;
  email?: string | null;
  phone?: string | null;
  isActive: boolean;
  dentistCount: number;
}

interface OnboardingGap {
  clinicId: string;
  clinicName: string;
  complete: boolean;
  completedCount: number;
  requiredCount: number;
  incompleteSteps: string[];
}

interface OnboardingData {
  items: OnboardingGap[];
  total: number;
  truncated: boolean;
}

/** Slim progress meter. Decorative: the numeric count is always rendered beside it. */
function Meter({ done, total, tone }: { done: number; total: number; tone: 'ok' | 'warn' }) {
  const pct = total > 0 ? Math.min(100, Math.round((done / total) * 100)) : 0;
  return (
    <span aria-hidden className="block h-1.5 w-full overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-2)]">
      <span
        className={cn(
          'block h-full rounded-[var(--r-pill)] transition-[width] duration-[var(--dur-panel)] ease-[var(--ease-out)] motion-reduce:transition-none',
          tone === 'ok' ? 'bg-[var(--ok)]' : 'bg-[var(--warn)]',
        )}
        style={{ width: `${pct}%` }}
      />
    </span>
  );
}

function FilterChip({ label, clearLabel, onClear }: { label: string; clearLabel: string; onClear: () => void }) {
  return (
    <span
      dir="auto"
      className="inline-flex min-h-[44px] max-w-full items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] ps-2.5 pe-0.5 text-xs font-medium text-[var(--ink-2)]"
    >
      <span className="min-w-0 truncate">{label}</span>
      <button
        type="button"
        onClick={onClear}
        aria-label={clearLabel}
        className="grid size-11 shrink-0 cursor-pointer place-items-center rounded-[var(--r-pill)] text-[var(--ink-3)] transition-colors hover:bg-[var(--surface)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
      >
        <X className="size-3.5" aria-hidden />
      </button>
    </span>
  );
}

function EmptyBlock({ icon, title, action }: { icon: ReactNode; title: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-3 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-5 py-10 text-center">
      <span
        aria-hidden
        className="grid size-12 place-items-center rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] text-[var(--ink-3)] shadow-[var(--shadow-1)]"
      >
        {icon}
      </span>
      <p className="max-w-prose text-sm font-medium st-mute">{title}</p>
      {action ? <div className="mt-1 flex flex-wrap items-center justify-center gap-2">{action}</div> : null}
    </div>
  );
}

/** Onboarding gaps — presentational; the fetch lives on the page so the roster
 * rows can reuse the same progress data for their inline meters. */
function OnboardingOverview({
  orgId,
  data,
  error,
  loading,
  onRetry,
}: {
  orgId: string;
  data: OnboardingData | null;
  error: unknown;
  loading: boolean;
  onRetry: () => void;
}) {
  const { t, lang } = useLang();
  const stepLabel = (key: string) =>
    key === 'info' ? t.stepInfo
      : key === 'users' ? t.stepUsers
        : key === 'order-method' ? t.stepOrderMethod
          : key === 'files' ? t.stepFiles
            : key === 'settings' ? t.stepSettings : key;
  const gaps = (data?.items ?? []).filter((i) => !i.complete);

  return (
    <Section title={t.onboardingOverview} hint={t.onboardingOverviewHint}>
      {loading && !data ? (
        <Skeleton lines={2} />
      ) : error ? (
        <ErrorBox error={error} onRetry={onRetry} />
      ) : !data ? null : gaps.length === 0 ? (
        <div className="flex items-center gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <span
            aria-hidden
            className="grid size-8 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--ok-soft)] text-[var(--ok)]"
          >
            <ListChecks className="size-4" />
          </span>
          <p className="text-sm st-mute">{t.noGaps}</p>
        </div>
      ) : (
        <>
          <ul className="grid gap-2 sm:grid-cols-2">
            {gaps.map((g) => {
              const steps = g.incompleteSteps.map(stepLabel);
              return (
                <li key={g.clinicId} className="min-w-0">
                  <Link
                    to={`/org/${orgId}/clinics/${g.clinicId}#clinic-onboarding`}
                    className="group flex min-h-[44px] min-w-0 flex-col gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--surface)] motion-reduce:transition-none motion-reduce:hover:transform-none"
                  >
                    <span className="flex min-w-0 items-start justify-between gap-2">
                      <span className="min-w-0 truncate font-semibold transition-colors group-hover:text-[var(--accent-ink)] dark:group-hover:text-[var(--accent)]">
                        {g.clinicName}
                      </span>
                      <Pill tone="warn">
                        <span dir="ltr" className="tnum">{formatCount(g.completedCount, lang)}/{formatCount(g.requiredCount, lang)}</span>
                      </Pill>
                    </span>
                    <Meter done={g.completedCount} total={g.requiredCount} tone="warn" />
                    {steps.length > 0 ? (
                      <span className="flex flex-wrap gap-1">
                        {steps.map((label) => (
                          <span
                            key={label}
                            className="inline-flex min-w-0 items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-[0.6875rem] font-medium st-mute"
                          >
                            <span aria-hidden className="size-1 shrink-0 rounded-full bg-[var(--warn)]" />
                            <span className="min-w-0 truncate">{label}</span>
                          </span>
                        ))}
                      </span>
                    ) : null}
                  </Link>
                </li>
              );
            })}
          </ul>
          {data.truncated ? (
            <p className="tnum mt-2 text-xs st-faint">{tx(t.totalCount, { count: formatCount(data.total, lang) })}</p>
          ) : null}
        </>
      )}
    </Section>
  );
}

export function ClinicsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const [q, setQ] = useState(() => params.get('q') ?? '');
  const [name, setName] = useState('');
  const [attempted, setAttempted] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  // Derived from the URL so back/forward never leaves the toggle/pager stale.
  // `q` stays a draft until Search commits it; empty states use committedQ below.
  const showInactive = params.get('includeInactive') === '1';
  const size = parsePageSize(params.get('size'));
  const committedQ = params.get('q') ?? '';

  function commitList(nextPage = 1, nextSize?: number) {
    const s = nextSize ?? size;
    const safePage = Math.max(1, nextPage);
    const next = new URLSearchParams();
    if (q.trim()) next.set('q', q.trim());
    if (showInactive) next.set('includeInactive', '1');
    if (s !== 25) next.set('size', String(s));
    if (safePage > 1) next.set('page', String(safePage));
    setParams(next);
  }

  function applySize(next: number) {
    commitList(1, next);
  }

  function toggleInactive(next: boolean) {
    const p = new URLSearchParams(params);
    if (next) p.set('includeInactive', '1');
    else p.delete('includeInactive');
    p.delete('page');
    setParams(p);
  }

  function removeQuery() {
    setQ('');
    const p = new URLSearchParams(params);
    p.delete('q');
    p.delete('page');
    setParams(p);
  }

  function clearFilters() {
    setQ('');
    setParams(new URLSearchParams());
  }

  function focusCreate() {
    const el = document.getElementById('new-clinic-name');
    el?.scrollIntoView({
      behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth',
      block: 'center',
    });
    (el as HTMLInputElement | null)?.focus({ preventScroll: true });
  }

  const list = useApi<{ items: Clinic[]; total: number }>(
    orgId
      ? `/orgs/${orgId}/clinics?q=${encodeURIComponent(params.get('q') ?? '')}&includeInactive=${params.get('includeInactive') === '1'}&page=${page}&pageSize=${size}`
      : null,
  );
  // Shared onboarding progress: the checklist section and each roster row read
  // the same fetch, so a create only needs one refresh for both to stay honest.
  const onboarding = useApi<OnboardingData>(
    orgId ? `/orgs/${orgId}/onboarding?page=1&pageSize=25` : null,
  );
  const gapById = useMemo(
    () => new Map((onboarding.data?.items ?? []).map((i) => [i.clinicId, i])),
    [onboarding.data],
  );
  const listPages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));

  const nameValid = name.trim().length >= 2;
  const showNameError = !nameValid && (attempted || name.length > 0);

  async function create(event: FormEvent) {
    event.preventDefault();
    setAttempted(true);
    const trimmed = name.trim();
    if (trimmed.length < 2) return;
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/clinics`, {
        method: 'POST',
        body: JSON.stringify({ name: trimmed, contactName: null, email: null, phone: null, address: null, preferences: null, contactConsent: true, preferredChannel: null }),
      });
      setName('');
      setAttempted(false);
      // New records list on page 1; drop back there so the create is visible
      // without clearing the committed search filter. The param change
      // retriggers the list fetch, so no manual refresh is needed.
      if (page > 1) {
        const p = new URLSearchParams(params);
        p.delete('page');
        setParams(p);
      } else {
        list.refresh();
      }
      onboarding.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Page
      title={t.clinics}
      eyebrow={t.navGroupCases}
      description={
        <span className="inline-flex flex-wrap items-center gap-2">
          <span className="tnum inline-flex min-h-[26px] items-center rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 text-xs font-semibold st-mute">
            {tx(t.totalCount, { count: list.data ? formatCount(list.data.total, lang) : '—' })}
          </span>
          {showInactive ? <Pill tone="warn">{t.showInactive}</Pill> : null}
        </span>
      }
    >
      <div className="flex flex-col gap-4">
        <Section title={t.newClinic} hint={t.clinic}>
          <form onSubmit={create} noValidate className="flex flex-col gap-3">
            <div className="flex max-w-xl flex-col gap-1.5">
              <label htmlFor="new-clinic-name" className="text-[0.8125rem] font-semibold">
                {t.clinic}
              </label>
              <div
                className={cn(
                  'flex min-h-[48px] items-center gap-2 rounded-[var(--r-md)] border bg-[var(--surface)] px-3 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)]',
                  showNameError
                    ? 'border-[var(--err)] ring-2 ring-[var(--err-soft)]'
                    : 'border-[var(--border-strong)] focus-within:border-[var(--accent)] focus-within:ring-2 focus-within:ring-[var(--accent-soft)]',
                )}
              >
                <Building className="size-4 shrink-0 text-[var(--ink-3)]" aria-hidden />
                <input
                  id="new-clinic-name"
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                  maxLength={200}
                  placeholder={t.clinic}
                  aria-invalid={showNameError || undefined}
                  aria-describedby={showNameError ? 'new-clinic-name-error' : undefined}
                  className="min-w-0 flex-1 bg-transparent py-2 text-sm text-[var(--ink)] outline-none placeholder:text-[var(--ink-3)]"
                />
                {name ? (
                  <button
                    type="button"
                    onClick={() => setName('')}
                    aria-label={t.clearFilters}
                    className="grid size-7 shrink-0 cursor-pointer place-items-center rounded-[var(--r-pill)] text-[var(--ink-3)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  >
                    <X className="size-3.5" aria-hidden />
                  </button>
                ) : null}
              </div>
              {showNameError ? (
                <p id="new-clinic-name-error" role="alert" className="flex items-start gap-1.5 text-xs st-err">
                  <span aria-hidden className="mt-1 size-1.5 shrink-0 rounded-full bg-[var(--err)]" />
                  {t.errValidation}
                </p>
              ) : null}
            </div>
            {error ? <ErrorBox error={error} /> : null}
            {/* Mobile: the submit stays reachable while the form is in view. */}
            <div className="sticky bottom-0 z-[1] -mx-4 -mb-4 flex items-center justify-end gap-2 rounded-b-[var(--r-lg)] border-t border-[var(--border)] bg-[var(--surface)] px-4 py-3 sm:static sm:mx-0 sm:mb-0 sm:border-0 sm:px-0 sm:py-0">
              <Button type="submit" disabled={busy || !nameValid} className="w-full sm:w-auto">
                <Plus className="size-4" aria-hidden />
                {busy ? t.loading : t.create}
              </Button>
            </div>
          </form>
        </Section>

        <OnboardingOverview
          orgId={orgId ?? ''}
          data={onboarding.data}
          error={onboarding.error}
          loading={onboarding.loading}
          onRetry={onboarding.refresh}
        />

        <Section title={t.clinics} hint={t.clinicsListHint}>
          <form
            className="mb-3 flex flex-col gap-2.5"
            onSubmit={(e) => {
              e.preventDefault();
              commitList(1);
            }}
          >
            <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
              <div className="flex min-h-[48px] min-w-0 flex-1 items-center gap-2 rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] ease-[var(--ease-out)] focus-within:border-[var(--accent)] focus-within:ring-2 focus-within:ring-[var(--accent-soft)]">
                <Search className="size-4 shrink-0 text-[var(--ink-3)]" aria-hidden />
                <input
                  value={q}
                  onChange={(e) => setQ(e.target.value)}
                  type="search"
                  maxLength={200}
                  placeholder={t.search}
                  aria-label={t.search}
                  className="min-w-0 flex-1 bg-transparent py-2 text-sm text-[var(--ink)] outline-none placeholder:text-[var(--ink-3)] [&::-webkit-search-cancel-button]:hidden"
                />
                {q ? (
                  <button
                    type="button"
                    onClick={() => setQ('')}
                    aria-label={t.clearFilters}
                    className="grid size-7 shrink-0 cursor-pointer place-items-center rounded-[var(--r-pill)] text-[var(--ink-3)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                  >
                    <X className="size-3.5" aria-hidden />
                  </button>
                ) : null}
                <Button type="submit" size="sm" className="shrink-0 rounded-[var(--r-pill)]">
                  {t.search}
                </Button>
              </div>
              <button
                type="button"
                aria-pressed={showInactive}
                onClick={() => toggleInactive(!showInactive)}
                className={cn(
                  'inline-flex min-h-[44px] cursor-pointer items-center justify-center gap-2 rounded-[var(--r-pill)] border px-3.5 text-sm font-semibold transition-[background-color,border-color,color] duration-[var(--dur-std)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--surface)]',
                  showInactive
                    ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]'
                    : 'border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]',
                )}
              >
                <span
                  aria-hidden
                  className={cn('size-2 shrink-0 rounded-full', showInactive ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]')}
                />
                {t.showInactive}
              </button>
            </div>
            {committedQ || showInactive ? (
              <div className="flex flex-wrap items-center gap-1.5">
                {committedQ ? (
                  <FilterChip label={committedQ} clearLabel={t.clearFilters} onClear={removeQuery} />
                ) : null}
                {showInactive ? (
                  <FilterChip label={t.showInactive} clearLabel={t.clearFilters} onClear={() => toggleInactive(false)} />
                ) : null}
                <button
                  type="button"
                  onClick={clearFilters}
                  className="inline-flex min-h-[32px] cursor-pointer items-center rounded-[var(--r-pill)] px-2 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 transition-colors hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] dark:text-[var(--accent)]"
                >
                  {t.clearFilters}
                </button>
              </div>
            ) : null}
          </form>

          {list.loading ? (
            <Skeleton lines={4} />
          ) : list.error ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.items.length === 0 ? (
            <>
              {committedQ.trim() ? (
                <EmptyBlock
                  icon={<Search className="size-5" />}
                  title={t.noClinicsMatch}
                  action={
                    <Button variant="secondary" onClick={clearFilters}>
                      {t.clearFilters}
                    </Button>
                  }
                />
              ) : (
                <EmptyBlock
                  icon={<Building className="size-5" />}
                  title={t.noClinicsYet}
                  action={
                    <Button onClick={focusCreate}>
                      <Plus className="size-4" aria-hidden />
                      {t.newClinic}
                    </Button>
                  }
                />
              )}
              {(list.data?.total ?? 0) > 0 ? (
                <Pager
                  page={page}
                  pages={listPages}
                  size={size}
                  prevLabel={t.prevPage}
                  nextLabel={t.nextPage}
                  sizeLabel={t.pageSize}
                  onPrev={() => commitList(Math.max(1, page - 1))}
                  onNext={() => commitList(page + 1)}
                  onSizeChange={(next) => applySize(next)}
                />
              ) : null}
            </>
          ) : (
            <>
              <ul className="flex flex-col gap-2">
                {list.data.items.map((c) => {
                  const gap = gapById.get(c.clinicId);
                  const initial = c.name.trim().charAt(0) || '·';
                  return (
                    <li key={c.clinicId} className="min-w-0">
                      <Link
                        to={`/org/${orgId}/clinics/${c.clinicId}`}
                        className="group flex min-h-[44px] min-w-0 flex-col gap-3 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] motion-reduce:transition-none motion-reduce:hover:transform-none sm:flex-row sm:items-center sm:gap-4 sm:p-3.5"
                      >
                        <span className="flex min-w-0 flex-1 items-center gap-3">
                          <span
                            aria-hidden
                            className="grid size-10 shrink-0 place-items-center rounded-[var(--r-md)] bg-[var(--accent-soft)] font-display text-base font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]"
                          >
                            {initial.toUpperCase()}
                          </span>
                          <span className="min-w-0 flex-1">
                            <span className="block min-w-0 truncate font-semibold transition-colors group-hover:text-[var(--accent-ink)] dark:group-hover:text-[var(--accent)]">
                              {c.name}
                            </span>
                            <span className="mt-1 flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 text-xs st-faint">
                              {c.email ? (
                                <span className="inline-flex min-w-0 items-center gap-1">
                                  <Mail className="size-3.5 shrink-0" aria-hidden />
                                  <span className="truncate" dir="ltr">{c.email}</span>
                                </span>
                              ) : null}
                              {c.phone ? (
                                <span className="inline-flex min-w-0 items-center gap-1">
                                  <Phone className="size-3.5 shrink-0" aria-hidden />
                                  <span className="tnum truncate" dir="ltr">{c.phone}</span>
                                </span>
                              ) : null}
                              <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 font-medium">
                                <Stethoscope className="size-3.5 shrink-0" aria-hidden />
                                <span className="tnum">{formatCount(c.dentistCount, lang)}</span>
                                <span>{t.dentists}</span>
                              </span>
                            </span>
                            {gap && gap.requiredCount > 0 ? (
                              <span className="mt-2 flex items-center gap-2">
                                <span className="min-w-0 flex-1">
                                  <Meter
                                    done={gap.completedCount}
                                    total={gap.requiredCount}
                                    tone={gap.complete ? 'ok' : 'warn'}
                                  />
                                </span>
                                <span className="tnum shrink-0 text-[0.6875rem] font-semibold st-mute">
                                  {formatCount(gap.completedCount, lang)}/{formatCount(gap.requiredCount, lang)}
                                </span>
                              </span>
                            ) : null}
                          </span>
                        </span>
                        <span className="flex shrink-0 items-center justify-between gap-2 sm:justify-end">
                          <Pill tone={c.isActive ? 'ok' : 'mute'}>{c.isActive ? t.connected : t.retired}</Pill>
                          <ArrowUpRight
                            aria-hidden
                            className="size-4 shrink-0 text-[var(--ink-3)] transition-[transform,color] duration-[var(--dur-std)] ease-[var(--ease-out)] group-hover:-translate-y-0.5 group-hover:text-[var(--accent-ink)] motion-reduce:transform-none rtl:-scale-x-100"
                          />
                        </span>
                      </Link>
                    </li>
                  );
                })}
              </ul>
              <Pager
                page={page}
                pages={listPages}
                size={size}
                prevLabel={t.prevPage}
                nextLabel={t.nextPage}
                sizeLabel={t.pageSize}
                onPrev={() => commitList(Math.max(1, page - 1))}
                onNext={() => commitList(page + 1)}
                onSizeChange={(next) => applySize(next)}
              />
            </>
          )}
        </Section>
      </div>
    </Page>
  );
}

import { ClinicDetailBody } from './ClinicDetail';

export function ClinicDetailPage() {
  return <ClinicDetailBody />;
}
