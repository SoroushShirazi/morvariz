// G24: cash forecast over live receivables (read-only; never a guaranteed balance).
// Every figure comes from GET finance/forecast; buckets drill down to real invoices.
// The limitations box states what the forecast is NOT (no outflows, eligible-only).

import { Fragment, useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { CalendarRange as CalendarRangeIcon, ChevronDown } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime, formatMoney } from '../i18n/format';
import { CalendarRangeSelect } from '../components/ui/calendar-range-select';
import type { CalendarRange } from '../components/ui/calendar';
import {
  BackArrow,
  Button,
  Empty,
  ErrorBox,
  Field,
  FwdArrow,
  Page,
  Pill,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  TableCaption,
  PAGE_SIZES,
  parsePageSize,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { FilterViews } from '../components/FilterViews';
import { api, apiDownload } from '../api/client';
import { csvCell, downloadCsvFile } from '../utils/csv';

interface ForecastLine {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  clinicId: string;
  clinicName: string;
  dueDate?: string | null;
  balance: number;
  status: string;
  // Required (upper-normalized ISO code from the server): overdue/bucket
  // consumers use it directly, never a totals-derived fallback.
  currency: string;
}

interface ForecastBucket {
  weekStarting: string;
  currency: string;
  expected: number;
  lines: ForecastLine[];
}

interface ForecastTotals {
  currency: string;
  collectedInPeriod: number;
  overdueOutstanding: number;
  expectedInPeriod: number;
  undatedOutstanding: number;
  outstandingTotal: number;
}

interface CashForecast {
  from: string;
  to: string;
  clinicId?: string | null;
  clinicName?: string | null;
  asOfUtc: string;
  totals: ForecastTotals[];
  buckets: ForecastBucket[];
  overdue: ForecastLine[];
  truncated: boolean;
}

interface Clinic {
  clinicId: string;
  name: string;
}

/** Local calendar date (never a UTC slice): the API takes business days, so a
 * date picked in the calendar must round-trip without a timezone shift. */
function localDateToIso(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function isoToLocalDate(iso: string): Date | undefined {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso);
  if (!match) return undefined;
  const date = new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
  return Number.isNaN(date.getTime()) ? undefined : date;
}

function todayIso(): string {
  return localDateToIso(new Date());
}

function plusDaysIso(days: number): string {
  const now = new Date();
  return localDateToIso(new Date(now.getFullYear(), now.getMonth(), now.getDate() + days));
}

const TONE_COLOR: Record<'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft', string> = {
  ok: 'var(--ok)',
  warn: 'var(--warn)',
  err: 'var(--err)',
  info: 'var(--info)',
  craft: 'var(--craft)',
  mute: 'var(--ink-3)',
};

/** Compact money figure with a tone accent. The amount goes through the shared
 *  currency formatter (locale grouping + the currency's own minor units); the
 *  stored value is never converted or re-rounded here. */
function StatFigure({ label, value, currency, tone }: {
  label: string;
  value: number;
  currency: string;
  tone: keyof typeof TONE_COLOR;
}) {
  const { lang } = useLang();
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2">
      <dt className="break-words text-[0.68rem] font-semibold leading-tight st-faint">{label}</dt>
      <dd className="mt-1 flex items-baseline gap-1.5">
        <span aria-hidden className="h-3.5 w-1 shrink-0 rounded-full" style={{ background: TONE_COLOR[tone] }} />
        <span className="tnum min-w-0 break-words text-base font-bold leading-tight sm:text-lg" dir="ltr">{formatMoney(value, currency, lang)}</span>
      </dd>
    </div>
  );
}

export function FinancePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  // URL-persisted forecast window (Desk/Cases/Inventory pattern): refresh- and
  // share-safe; the form edits drafts until Apply commits them to the URL.
  const [from, setFrom] = useState(() => params.get('from') ?? todayIso());
  const [to, setTo] = useState(() => params.get('to') ?? plusDaysIso(30));
  const [clinicId, setClinicId] = useState(() => params.get('clinicId') ?? '');
  const applied = {
    from: params.get('from') ?? todayIso(),
    to: params.get('to') ?? plusDaysIso(30),
    clinicId: params.get('clinicId') ?? '',
  };
  const [openWeek, setOpenWeek] = useState<string | null>(null);
  const [rangeOpen, setRangeOpen] = useState(false);
  // ISO date inputs compare lexicographically; only flag when both are set so
  // clearing a field does not flash a validation error mid-edit.
  const rangeInvalid = from !== '' && to !== '' && from > to;

  const clinics = useApi<{ items: Clinic[]; total: number }>(
    `/orgs/${orgId}/clinics?page=1&pageSize=200`,
  );
  const query =
    `/orgs/${orgId}/finance/forecast?from=${encodeURIComponent(applied.from)}` +
    `&to=${encodeURIComponent(applied.to)}` +
    (applied.clinicId ? `&clinicId=${encodeURIComponent(applied.clinicId)}` : '');
  const forecast = useApi<CashForecast>(query);
  const pdf = useMutation();

  // Server-rendered invoice PDF (same authorized read model as the JSON view,
  // so the printed numbers always match what the user is allowed to see).
  async function downloadInvoicePdf(line: ForecastLine) {
    const blob = await apiDownload(`/invoices/${line.invoiceId}/pdf`);
    const url = URL.createObjectURL(blob);
    try {
      const a = document.createElement('a');
      a.href = url;
      a.download = `${line.invoiceNumber}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
    } finally {
      window.setTimeout(() => URL.revokeObjectURL(url), 5000);
    }
  }

  function downloadCsv() {
    const fc = forecast.data;
    if (!fc) return;
    const lines = [
      [`forecast ${fc.from}..${fc.to}`, `asOf ${fc.asOfUtc}`].map(csvCell).join(','),
      ['section', 'currency', 'collected', 'overdue', 'expected', 'undated', 'outstanding'].join(','),
      ...fc.totals.map((x) =>
        ['totals', x.currency, x.collectedInPeriod, x.overdueOutstanding, x.expectedInPeriod, x.undatedOutstanding, x.outstandingTotal].map(csvCell).join(',')),
      ['week', 'currency', 'expected', 'invoice', 'clinic', 'due', 'balance', 'status'].join(','),
      ...fc.buckets.flatMap((b) =>
        b.lines.map((l) =>
          [b.weekStarting, b.currency, b.expected, l.invoiceNumber, l.clinicName, l.dueDate ?? '', l.balance, l.status].map(csvCell).join(','))),
      ['overdue-invoice', 'clinic', 'due', 'balance', 'status', 'currency'].join(','),
      ...fc.overdue.map((l) =>
        [l.invoiceNumber, l.clinicName, l.dueDate ?? '', l.balance, l.status, l.currency].map(csvCell).join(',')),
    ];
    const blob = new Blob(['\uFEFF' + lines.join('\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `forecast-${fc.from}-${fc.to}.csv`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  }

  return (
    <Page title={t.finance} eyebrow={t.navGroupCommercial} description={t.forecastHint}>
      <div className="flex flex-col gap-4">
        <Section title={t.forecast} hint={t.forecastHint}>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              if (rangeInvalid) return;
              const next = new URLSearchParams();
              if (from) next.set('from', from);
              if (to) next.set('to', to);
              if (clinicId) next.set('clinicId', clinicId);
              setParams(next);
              setOpenWeek(null);
              setRangeOpen(false);
            }}
            className="max-w-3xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          >
            <div className="grid gap-2.5 sm:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)_auto] sm:items-end">
              <div className="min-w-0">
                <span className="mb-1.5 block text-[0.8125rem] font-semibold">{`${t.periodFrom} – ${t.periodTo}`}</span>
                <details
                  className="group relative"
                  open={rangeOpen}
                  onToggle={(e) => setRangeOpen(e.currentTarget.open)}
                >
                  <summary className="flex min-h-[44px] cursor-pointer list-none items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] [&::-webkit-details-marker]:hidden">
                    <span className="flex min-w-0 items-center gap-1.5">
                      <CalendarRangeIcon aria-hidden className="h-4 w-4 shrink-0 text-[var(--ink-2)]" />
                      <span className="tnum flex min-w-0 flex-wrap items-center gap-x-1 text-xs font-semibold leading-tight" dir="ltr" title={`${from ? formatDateOnly(from, lang) : '—'} – ${to ? formatDateOnly(to, lang) : '—'}`}>
                        <span className="whitespace-nowrap">{from ? formatDateOnly(from, lang) : '—'}</span>
                        <span aria-hidden>–</span>
                        <span className="whitespace-nowrap">{to ? formatDateOnly(to, lang) : '—'}</span>
                      </span>
                    </span>
                    <ChevronDown aria-hidden className="h-4 w-4 shrink-0 text-[var(--ink-2)] transition-transform duration-200 group-open:rotate-180" />
                  </summary>
                  <div className="absolute start-0 top-[calc(100%+6px)] z-30 w-[21rem] max-w-[calc(100vw-2rem)] max-sm:fixed max-sm:inset-x-3 max-sm:bottom-4 max-sm:top-auto max-sm:z-[60] max-sm:max-h-[72dvh] max-sm:w-auto max-sm:max-w-none max-sm:overflow-y-auto max-sm:rounded-[var(--r-lg)] max-sm:bg-[var(--bg)] max-sm:p-1 max-sm:shadow-[var(--shadow-2)]">
                    <CalendarRangeSelect
                      value={{ from: isoToLocalDate(from), to: isoToLocalDate(to) }}
                      onChange={(range: CalendarRange) => {
                        // Store the same YYYY-MM-DD business days the API expects.
                        setFrom(range.from ? localDateToIso(range.from) : '');
                        setTo(range.to ? localDateToIso(range.to) : '');
                      }}
                      lang={lang}
                      label={`${t.periodFrom} – ${t.periodTo}`}
                      clearLabel={t.clearFilters}
                      className="shadow-[var(--shadow-2)]"
                    />
                  </div>
                </details>
              </div>
              <Field label={t.clinics}>
                <Select value={clinicId} onChange={(e) => setClinicId(e.target.value)} aria-label={t.clinics} disabled={clinics.loading}>
                  <option value="">{t.allClinics}</option>
                  {(clinics.data?.items ?? []).map((c) => (
                    <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
                  ))}
                </Select>
                {clinics.error ? (
                  <div className="mt-1.5">
                    <ErrorBox error={clinics.error} onRetry={clinics.refresh} />
                  </div>
                ) : null}
              </Field>
              <div className="flex items-end [&>button]:w-full sm:[&>button]:w-auto">
                <Button type="submit" disabled={forecast.loading || rangeInvalid}>{t.apply}</Button>
              </div>
            </div>
          </form>
          {rangeInvalid ? (
            <div className="mt-2 max-w-3xl">
              <ErrorBox error={new Error(t.invalidDateRange)} />
            </div>
          ) : null}
          <p className="mt-2 text-xs st-faint">{t.forecastLimits}</p>
        </Section>

        {forecast.loading ? (
          <Skeleton lines={4} />
        ) : forecast.error ? (
          <ErrorBox error={forecast.error} onRetry={forecast.refresh} />
        ) : !forecast.data ? (
          <Empty>{t.noForecast}</Empty>
        ) : (
          <>
            <OverviewSection orgId={orgId ?? ''} forecast={forecast.data} />
            <Section
              title={t.forecast}
              hint={<span className="tnum" dir="ltr">{formatDateOnly(forecast.data.from, lang)} → {formatDateOnly(forecast.data.to, lang)}</span>}
              action={<SecondaryButton onClick={downloadCsv} disabled={!forecast.data || forecast.loading}>{t.exportCsv}</SecondaryButton>}
            >
              {pdf.error ? (
                <div className="mb-2">
                  <ErrorBox error={pdf.error} onRetry={pdf.clearError} />
                </div>
              ) : null}
              <p className="mb-2 text-xs st-faint">{t.asOf} <span className="tnum" dir="ltr">{formatDateTime(forecast.data.asOfUtc, lang)}</span></p>
              {forecast.data.totals.length === 0 ? (
                <p className="text-sm st-mute">{t.noInvoices}</p>
              ) : (
                <div className="grid gap-2 lg:grid-cols-2 xl:grid-cols-3">
                  {forecast.data.totals.map((x) => (
                    <div key={x.currency} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                      <div className="mb-2 flex items-center justify-between gap-2">
                        <span className="tnum text-sm font-bold" dir="ltr">{x.currency}</span>
                        <span className="text-[0.68rem] font-semibold st-faint">{t.forecast}</span>
                      </div>
                      <dl className="grid grid-cols-2 gap-1.5">
                        <StatFigure label={t.collectedInPeriod} value={x.collectedInPeriod} currency={x.currency} tone="ok" />
                        <StatFigure label={t.expectedInPeriod} value={x.expectedInPeriod} currency={x.currency} tone="info" />
                        <StatFigure label={t.overdueOutstanding} value={x.overdueOutstanding} currency={x.currency} tone={x.overdueOutstanding > 0 ? 'warn' : 'mute'} />
                        <StatFigure label={t.outstandingTotal} value={x.outstandingTotal} currency={x.currency} tone="craft" />
                        {x.undatedOutstanding > 0 ? (
                          <StatFigure label={t.undatedOutstanding} value={x.undatedOutstanding} currency={x.currency} tone="mute" />
                        ) : null}
                      </dl>
                    </div>
                  ))}
                </div>
              )}
              {forecast.data.truncated ? (
                <p className="tnum mt-2 text-xs st-faint" dir="ltr">… (500+)</p>
              ) : null}
            </Section>

            <Section title={t.expectedInPeriod} hint={<span className="tnum" dir="ltr">{formatCount(forecast.data.buckets.length, lang)}</span>}>
              {forecast.data.buckets.length === 0 ? (
                <Empty>{t.noForecast}</Empty>
              ) : (
                <ul className="flex flex-col gap-2">
                  {forecast.data.buckets.map((b) => (
                    <li key={`${b.weekStarting}-${b.currency}`} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <button
                          type="button"
                          onClick={() => setOpenWeek(openWeek === `${b.weekStarting}-${b.currency}` ? null : `${b.weekStarting}-${b.currency}`)}
                          className="min-h-[44px] min-w-0 flex-1 break-words text-start font-semibold leading-snug underline-offset-4 hover:underline"
                          aria-expanded={openWeek === `${b.weekStarting}-${b.currency}`}
                        >
                          {t.weekStarting}: <span className="tnum" dir="ltr">{formatDateOnly(b.weekStarting, lang)}</span> <span className="tnum st-faint" dir="ltr">({formatCount(b.lines.length, lang)})</span>
                        </button>
                        <Pill tone="info">
                          <span className="tnum" dir="ltr">{formatMoney(b.expected, b.currency, lang)}</span>
                        </Pill>
                      </div>
                      {openWeek === `${b.weekStarting}-${b.currency}` ? (
                        <ul className="mt-2 flex flex-col gap-1.5 border-t border-[var(--border)] pt-2">
                          {b.lines.map((l) => (
                            <li key={l.invoiceId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                              <span className="min-w-0 grow shrink basis-[min(100%,9.5rem)]">
                                <span className="block break-words font-medium leading-snug">
                                  <Link
                                    to={`/org/${orgId}/cases/${l.caseId}`}
                                    className="tnum underline-offset-4 hover:underline"
                                    dir="ltr"
                                    aria-label={`${t.finOpenCase}: ${l.invoiceNumber}`}
                                  >
                                    {l.invoiceNumber}
                                  </Link>
                                  <span aria-hidden> · </span>
                                  {l.clinicName}
                                </span>
                                <span className="block st-faint">
                                  {t.dueDate}: <span className="tnum" dir="ltr">{l.dueDate ? formatDateOnly(l.dueDate, lang) : '—'}</span> · <StatusText code={l.status} />
                                </span>
                              </span>
                              <Pill tone="craft">
                                <span className="tnum" dir="ltr">{formatMoney(l.balance, b.currency, lang)}</span>
                              </Pill>
                              <SecondaryButton
                                disabled={pdf.busy}
                                onClick={() => void pdf.run(() => downloadInvoicePdf(l))}
                              >
                                {t.invoicePdf}
                              </SecondaryButton>
                            </li>
                          ))}
                        </ul>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
            </Section>

            {forecast.data.overdue.length > 0 ? (
              <Section title={t.overdueOutstanding} hint={<span className="tnum" dir="ltr">{formatCount(forecast.data.overdue.length, lang)}</span>}>
                <ul className="flex flex-col gap-1.5">
                  {forecast.data.overdue.map((l) => (
                    <li key={l.invoiceId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                      <span className="min-w-0 grow shrink basis-[min(100%,9.5rem)]">
                        <span className="block break-words font-semibold leading-snug">
                          <Link
                            to={`/org/${orgId}/cases/${l.caseId}`}
                            className="tnum underline-offset-4 hover:underline"
                            dir="ltr"
                            aria-label={`${t.finOpenCase}: ${l.invoiceNumber}`}
                          >
                            {l.invoiceNumber}
                          </Link>
                          <span aria-hidden> · </span>
                          <Link
                            to={`/org/${orgId}/clinics/${l.clinicId}`}
                            className="font-medium underline-offset-4 hover:underline"
                          >
                            {l.clinicName}
                          </Link>
                        </span>
                        <span className="block text-xs st-faint">
                          {t.dueDate}: <span className="tnum" dir="ltr">{l.dueDate ? formatDateOnly(l.dueDate, lang) : '—'}</span> · <StatusText code={l.status} />
                        </span>
                      </span>
                      <Pill tone="warn">
                        <span className="tnum" dir="ltr">{formatMoney(l.balance, l.currency, lang)}</span>
                      </Pill>
                      <SecondaryButton
                        disabled={pdf.busy}
                        onClick={() => void pdf.run(() => downloadInvoicePdf(l))}
                      >
                        {t.invoicePdf}
                      </SecondaryButton>
                    </li>
                  ))}
                </ul>
              </Section>
            ) : null}
            <AgingSection forecast={forecast.data} />
          </>
        )}
        <InvoicesSection orgId={orgId ?? ''} />
      </div>
    </Page>
  );
}

function OverviewSection({ orgId, forecast }: { orgId: string; forecast: CashForecast }) {
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const draft = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/invoices?status=Draft&page=1&pageSize=1`);
  const issued = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/invoices?status=Issued&page=1&pageSize=1`);
  const partial = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/invoices?status=PartiallyPaid&page=1&pageSize=1`);
  const paid = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/invoices?status=Paid&page=1&pageSize=1`);
  const cancelled = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/invoices?status=Cancelled&page=1&pageSize=1`);
  const counts: Record<string, number | null> = {
    Draft: draft.data?.total ?? null,
    Issued: issued.data?.total ?? null,
    PartiallyPaid: partial.data?.total ?? null,
    Paid: paid.data?.total ?? null,
    Cancelled: cancelled.data?.total ?? null,
  };
  const countsKnown = LEDGER_STATUSES.every((s) => counts[s] != null);
  const outstanding = countsKnown
    ? (counts['Issued'] as number) + (counts['PartiallyPaid'] as number)
    : null;

  function drill(status: string) {
    // Preserve the forecast window: only the ledger filter changes, visibly.
    const next = new URLSearchParams(params);
    next.set('invStatus', status);
    next.delete('invPage');
    setParams(next);
    const reduceMotion = typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    document.getElementById('finance-ledger')?.scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'start' });
  }

  return (
    <Section title={t.finOverview} hint={t.finOverviewHint}>
      <dl className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-3 lg:grid-cols-6">
        {LEDGER_STATUSES.map((s) => (
          <div
            key={s}
            className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]"
          >
            <span aria-hidden className="absolute inset-y-0 start-0 w-1" style={{ background: TONE_COLOR[ledgerTone(s)] }} />
            <dd className="tnum text-2xl font-bold leading-none" dir="ltr">{counts[s] === null ? '—' : formatCount(counts[s] as number, lang)}</dd>
            <dt className="mt-1 break-words text-xs leading-tight st-mute"><StatusText code={s} /></dt>
            <dd className="mt-1.5">
              <button
                type="button"
                onClick={() => drill(s)}
                aria-label={`${t.viewDetails}: ${s}`}
                className="min-h-[44px] text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4 hover:underline"
              >
                {t.viewDetails}
              </button>
            </dd>
          </div>
        ))}
        <div className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--accent-soft)] p-3 ps-4">
          <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--accent)]" />
          <dd className="tnum text-2xl font-bold leading-none" dir="ltr">{outstanding === null ? '—' : formatCount(outstanding, lang)}</dd>
          <dt className="mt-1 break-words text-xs leading-tight st-mute">{t.outstanding}</dt>
          <dd className="mt-1 text-xs st-faint">{t.invoices}</dd>
        </div>
      </dl>
      {forecast.truncated ? <p className="tnum mt-2 text-xs st-faint" dir="ltr">… (500+)</p> : null}
    </Section>
  );
}

// Org-wide invoice ledger (Deliverable A): the read side of the existing
// GET /orgs/{id}/invoices search — clinic + status filters, pagination, and
// deep links to the case (issue/collect) and the clinic (statement). Creation
// stays on the case page where snapshot validation lives; this ledger never
// invents postings. Filters live in the URL so the view survives refresh.
interface InvoiceRow {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  caseNumber: string;
  clinicId: string;
  clinicName: string;
  currency: string;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  createdAtUtc: string;
}

const LEDGER_STATUSES = ['Draft', 'Issued', 'PartiallyPaid', 'Paid', 'Cancelled'];
const LEDGER_EXPORT_PAGES = 5;
const LEDGER_EXPORT_SIZE = 200;

function ledgerTone(status: string): 'ok' | 'warn' | 'info' | 'mute' | 'craft' {
  switch (status) {
    case 'Paid': return 'ok';
    case 'PartiallyPaid': return 'warn';
    case 'Issued': return 'info';
    case 'Draft': return 'craft';
    default: return 'mute';
  }
}

function InvoicesSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const [clinic, setClinic] = useState(() => params.get('invClinic') ?? '');
  const [status, setStatus] = useState(() => params.get('invStatus') ?? '');
  const [size, setSize] = useState(() => parsePageSize(params.get('invSize')));
  // Drill-downs (overview cards) commit applied filters straight to the URL;
  // sync drafts so the form always shows what the list is actually filtered by.
  useEffect(() => {
    setClinic(params.get('invClinic') ?? '');
    setStatus(params.get('invStatus') ?? '');
  }, [params]);
  const page = Math.max(1, Number(params.get('invPage') ?? 1) || 1);
  const appliedClinic = params.get('invClinic') ?? '';
  const appliedStatus = params.get('invStatus') ?? '';

  const clinics = useApi<{ items: Clinic[]; total: number }>(
    `/orgs/${orgId}/clinics?page=1&pageSize=200`,
  );
  const query =
    `/orgs/${orgId}/invoices?` +
    `page=${page}&pageSize=${size}` +
    (appliedClinic ? `&clinicId=${encodeURIComponent(appliedClinic)}` : '') +
    (appliedStatus ? `&status=${encodeURIComponent(appliedStatus)}` : '');
  const ledger = useApi<{ items: InvoiceRow[]; total: number }>(query);
  const pdf = useMutation();
  const csv = useMutation();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const ledgerPages = Math.max(1, Math.ceil((ledger.data?.total ?? 0) / size));

  function commit(nextPage = 1, nextSize?: number) {
    const s = nextSize ?? size;
    const next = new URLSearchParams(params);
    if (clinic) next.set('invClinic', clinic); else next.delete('invClinic');
    if (status) next.set('invStatus', status); else next.delete('invStatus');
    if (s !== 25) next.set('invSize', String(s)); else next.delete('invSize');
    if (nextPage > 1) next.set('invPage', String(nextPage)); else next.delete('invPage');
    setParams(next);
  }

  function applySize(next: number) {
    setSize(next);
    commit(1, next);
  }

  async function downloadLedgerCsv() {
    // Bounded full-filter export: page through the SAME filtered query (cap disclosed).
    // Numbers pass through bare (never formulas); csvCell guards text cells.
    // Currency rides along per row so multi-currency ledgers stay unambiguous
    // (the screen already formats each row in its own currency).
    const header = [t.invoiceNumber, t.clinics, t.caseNumber, t.status, t.invoiceTotal, t.paidAmount, t.balanceDue, t.currency];
    const rows: (string | number)[][] = [];
    let truncated = false;
    for (let p = 1; p <= LEDGER_EXPORT_PAGES; p++) {
      const res = await api<{ items: InvoiceRow[]; total: number }>(
        `/orgs/${orgId}/invoices?page=${p}&pageSize=${LEDGER_EXPORT_SIZE}` +
        (appliedClinic ? `&clinicId=${encodeURIComponent(appliedClinic)}` : '') +
        (appliedStatus ? `&status=${encodeURIComponent(appliedStatus)}` : ''),
      );
      for (const r of res.items) {
        rows.push([r.invoiceNumber, r.clinicName, r.caseNumber, r.status, r.total, r.paidAmount, r.balance, r.currency]);
      }
      if (res.items.length < LEDGER_EXPORT_SIZE) break;
      if (p === LEDGER_EXPORT_PAGES) truncated = true;
    }
    if (truncated) rows.push([t.exportCappedNote]);
    downloadCsvFile(`ledger-${appliedStatus || 'all'}-${appliedClinic || 'all'}.csv`, header, rows);
    ledger.refresh();
  }

  async function downloadPdf(row: InvoiceRow) {
    const blob = await apiDownload(`/invoices/${row.invoiceId}/pdf`);
    const url = URL.createObjectURL(blob);
    try {
      const a = document.createElement('a');
      a.href = url;
      a.download = `${row.invoiceNumber}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
    } finally {
      window.setTimeout(() => URL.revokeObjectURL(url), 5000);
    }
  }

  return (
    <Section title={t.invoices} hint={t.ledgerHint} anchor="finance-ledger">
      {pdf.error ? (
        <div className="mb-2">
          <ErrorBox error={pdf.error} onRetry={pdf.clearError} />
        </div>
      ) : null}
      <form
        onSubmit={(e) => {
          e.preventDefault();
          commit(1);
        }}
        className="mb-3 grid max-w-3xl gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:grid-cols-3"
      >
        <Field label={t.clinics}>
          <Select value={clinic} onChange={(e) => setClinic(e.target.value)} aria-label={t.clinics} disabled={clinics.loading}>
            <option value="">{t.allClinics}</option>
            {(clinics.data?.items ?? []).map((c) => (
              <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.status}>
          <Select value={status} onChange={(e) => setStatus(e.target.value)} aria-label={t.status}>
            <option value="">{t.allStatuses}</option>
            {LEDGER_STATUSES.map((s) => (
              <option key={s} value={s}><StatusText code={s} /></option>
            ))}
          </Select>
        </Field>
        <div className="flex flex-wrap items-end gap-2">
          <Button type="submit" disabled={ledger.loading}>{t.apply}</Button>
          <SecondaryButton type="button" disabled={csv.busy} onClick={() => void csv.run(downloadLedgerCsv)}>{t.exportLedger}</SecondaryButton>
        </div>
      </form>
      <div className="mb-2.5 max-w-3xl">
        <FilterViews
          scope="finance"
          current={() => ({ invClinic: clinic, invStatus: status })}
          onApply={(p) => {
            setClinic(p.invClinic ?? '');
            setStatus(p.invStatus ?? '');
            const next = new URLSearchParams(params);
            if (p.invClinic) next.set('invClinic', p.invClinic); else next.delete('invClinic');
            if (p.invStatus) next.set('invStatus', p.invStatus); else next.delete('invStatus');
            next.delete('invPage');
            setParams(next);
          }}
        />
      </div>
      {csv.error ? (
        <div className="mb-2 max-w-3xl"><ErrorBox error={csv.error} onRetry={csv.clearError} /></div>
      ) : null}
      {ledger.loading ? (
        <Skeleton lines={4} />
      ) : ledger.error ? (
        <ErrorBox error={ledger.error} onRetry={ledger.refresh} />
      ) : !ledger.data || ledger.data.items.length === 0 ? (
        <Empty>{t.noInvoices}</Empty>
      ) : (
        <>
          <ul className="flex flex-col gap-2 md:hidden">
            {ledger.data.items.map((r) => (
              <li key={r.invoiceId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <p className="flex min-w-0 items-center justify-between gap-2">
                  <Link
                    to={`/org/${orgId}/cases/${r.caseId}`}
                    className="tnum inline-flex min-h-[44px] min-w-0 items-center truncate font-semibold underline-offset-4 hover:underline"
                    dir="ltr"
                  >
                    {r.invoiceNumber}
                  </Link>
                  <span className="shrink-0">
                    <Pill tone={ledgerTone(r.status)}><StatusText code={r.status} /></Pill>
                  </span>
                </p>
                <p className="mt-1 flex flex-wrap items-center gap-x-1 text-xs">
                  <Link to={`/org/${orgId}/clinics/${r.clinicId}`} className="inline-flex min-h-[44px] max-w-full items-center break-words text-start underline-offset-4 hover:underline">
                    {r.clinicName}
                  </Link>
                  <span className="tnum st-faint" dir="ltr">· {r.caseNumber}</span>
                </p>
                <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1.5 text-xs">
                  <div className="min-w-0">
                    <dt className="st-faint">{t.invoiceTotal}</dt>
                    <dd className="tnum break-words font-semibold" dir="ltr">{formatMoney(r.total, r.currency, lang)}</dd>
                  </div>
                  <div className="min-w-0">
                    <dt className="st-faint">{t.paidAmount}</dt>
                    <dd className="tnum break-words" dir="ltr">{formatMoney(r.paidAmount, r.currency, lang)}</dd>
                  </div>
                  <div className="col-span-2 flex min-w-0 flex-wrap items-baseline justify-between gap-x-2 gap-y-0.5 border-t border-[var(--border)] pt-1.5">
                    <dt className="st-faint">{t.balanceDue}</dt>
                    <dd
                      className="tnum break-words text-sm font-bold"
                      dir="ltr"
                      style={{ color: r.balance > 0 ? 'var(--warn)' : 'var(--ink-2)' }}
                    >
                      {formatMoney(r.balance, r.currency, lang)}
                    </dd>
                  </div>
                </dl>
                <p className="tnum mt-1 text-[0.7rem] st-mute" dir="ltr">{formatDateTime(r.createdAtUtc, lang)}</p>
                <span className="mt-2 flex flex-wrap gap-2">
                  <SecondaryButton
                    type="button"
                    onClick={() => setSelectedId(selectedId === r.invoiceId ? null : r.invoiceId)}
                    aria-expanded={selectedId === r.invoiceId}
                    aria-controls={`inv-detail-${r.invoiceId}`}
                    aria-label={`${t.viewDetails}: ${r.invoiceNumber}`}
                    className="min-h-[44px]"
                  >
                    {t.viewDetails}
                  </SecondaryButton>
                  <SecondaryButton disabled={pdf.busy} onClick={() => void pdf.run(() => downloadPdf(r))} className="min-h-[44px]">
                    {t.invoicePdf}
                  </SecondaryButton>
                </span>
                {selectedId === r.invoiceId ? (
                  <div id={`inv-detail-${r.invoiceId}`} role="region" aria-label={`${t.viewDetails}: ${r.invoiceNumber}`} className="mt-2 border-t border-[var(--border)] pt-2">
                    <InvoiceDetail orgId={orgId} invoiceId={r.invoiceId} onClose={() => setSelectedId(null)} />
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
          <div
            className="table-scroll hidden max-h-[68vh] overflow-y-auto md:block"
            role="region"
            tabIndex={0}
            aria-label={t.invoices}
          >
            <table className="w-full min-w-[860px] text-sm">
              <TableCaption>{t.invoices}</TableCaption>
              <thead>
                <tr>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.invoiceNumber}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.clinics}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.status}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.invoiceTotal}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.paidAmount}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.balanceDue}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.createdOn}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold"><span className="sr-only">{t.details}</span></th>
                </tr>
              </thead>
              <tbody>
                {ledger.data.items.map((r, index) => (
                  <Fragment key={r.invoiceId}>
                    <tr className={index % 2 === 1 ? 'bg-[var(--surface-tint)]' : undefined}>
                      <td className="px-3 py-2.5">
                        <Link
                          to={`/org/${orgId}/cases/${r.caseId}`}
                          className="tnum block truncate font-semibold underline-offset-4 hover:underline"
                          dir="ltr"
                        >
                          {r.invoiceNumber}
                        </Link>
                        <span className="tnum mt-0.5 block truncate text-xs st-faint" dir="ltr">{r.caseNumber}</span>
                      </td>
                      <td className="max-w-[12rem] truncate px-3 py-2.5">
                        <Link to={`/org/${orgId}/clinics/${r.clinicId}`} className="underline-offset-4 hover:underline">
                          {r.clinicName}
                        </Link>
                      </td>
                      <td className="px-3 py-2.5">
                        <Pill tone={ledgerTone(r.status)}><StatusText code={r.status} /></Pill>
                      </td>
                      <td className="tnum whitespace-nowrap px-3 py-2.5 text-end" dir="ltr">
                        {formatMoney(r.total, r.currency, lang)}
                      </td>
                      <td className="tnum whitespace-nowrap px-3 py-2.5 text-end" dir="ltr">{formatMoney(r.paidAmount, r.currency, lang)}</td>
                      <td className="px-3 py-2.5 text-end">
                        <span
                          className="tnum whitespace-nowrap font-bold"
                          dir="ltr"
                          style={{ color: r.balance > 0 ? 'var(--warn)' : 'var(--ink-2)' }}
                        >
                          {formatMoney(r.balance, r.currency, lang)}
                        </span>
                      </td>
                      <td className="tnum whitespace-nowrap px-3 py-2.5 text-xs st-mute" dir="ltr">
                        {formatDateTime(r.createdAtUtc, lang)}
                      </td>
                      <td className="whitespace-nowrap px-3 py-2.5 text-end">
                        <div className="flex items-center justify-end gap-1.5">
                          <SecondaryButton
                            type="button"
                            onClick={() => setSelectedId(selectedId === r.invoiceId ? null : r.invoiceId)}
                            aria-expanded={selectedId === r.invoiceId}
                            aria-controls={`inv-detail-${r.invoiceId}`}
                            aria-label={`${t.viewDetails}: ${r.invoiceNumber}`}
                            className="min-h-[44px]"
                          >
                            {t.viewDetails}
                          </SecondaryButton>
                          <SecondaryButton disabled={pdf.busy} onClick={() => void pdf.run(() => downloadPdf(r))} className="min-h-[44px]">
                            {t.invoicePdf}
                          </SecondaryButton>
                        </div>
                      </td>
                    </tr>
                    {selectedId === r.invoiceId ? (
                      <tr>
                        <td colSpan={8} className="p-0">
                          <div className="border-t border-[var(--border)] bg-[var(--surface)] p-3">
                            <div id={`inv-detail-${r.invoiceId}`} role="region" aria-label={`${t.viewDetails}: ${r.invoiceNumber}`}>
                              <InvoiceDetail orgId={orgId} invoiceId={r.invoiceId} onClose={() => setSelectedId(null)} />
                            </div>
                          </div>
                        </td>
                      </tr>
                    ) : null}
                  </Fragment>
                ))}
              </tbody>
            </table>
          </div>
          <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2">
            <button
              type="button"
              disabled={page <= 1}
              onClick={() => commit(page - 1)}
              aria-label={t.prevPage}
              title={t.prevPage}
              className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm disabled:opacity-50"
            >
              <BackArrow />
            </button>
            <span className="tnum flex items-center gap-2 text-xs st-mute" dir="ltr">
              <span>{formatCount(page, lang)} / {formatCount(ledgerPages, lang)}</span>
              <label className="flex items-center gap-1">
                <span className="sr-only">{t.pageSize}</span>
                <Select
                  value={String(size)}
                  onChange={(e) => applySize(Number(e.target.value))}
                  aria-label={t.pageSize}
                  className="!min-h-[44px] !w-auto !py-1 text-xs"
                >
                  {PAGE_SIZES.map((s) => (
                    <option key={s} value={s}>{s}</option>
                  ))}
                </Select>
              </label>
            </span>
            <button
              type="button"
              disabled={page >= ledgerPages}
              onClick={() => commit(page + 1)}
              aria-label={t.nextPage}
              title={t.nextPage}
              className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] px-3 text-sm disabled:opacity-50"
            >
              <FwdArrow />
            </button>
          </div>
        </>
      )}
    </Section>
  );
}

interface InvoiceLineRow {
  invoiceLineId: string;
  caseLineId?: string | null;
  description: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

interface PaymentRow {
  paymentId: string;
  amount: number;
  currency: string;
  method?: string | null;
  reference?: string | null;
  createdByMembershipId: string;
  createdAtUtc: string;
}

interface InvoiceDetailData {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  caseNumber: string;
  clinicId: string;
  clinicName: string;
  currency: string;
  subtotal: number;
  discountAmount: number;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  issuedAtUtc?: string | null;
  dueDate?: string | null;
  cancelReason?: string | null;
  lines: InvoiceLineRow[];
  payments: PaymentRow[];
  createdAtUtc: string;
}

function InvoiceDetail({ orgId, invoiceId, onClose }: {
  orgId: string;
  invoiceId: string;
  onClose: () => void;
}) {
  const { t, lang } = useLang();
  const detail = useApi<InvoiceDetailData>(`/invoices/${invoiceId}`);
  const roster = useApi<{ membershipId: string; userName: string }[]>(`/orgs/${orgId}/members`);
  const actorName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');
  const pdf = useMutation();

  async function downloadPdf() {
    if (!detail.data) return;
    const blob = await apiDownload(`/invoices/${detail.data.invoiceId}/pdf`);
    const url = URL.createObjectURL(blob);
    try {
      const a = document.createElement('a');
      a.href = url;
      a.download = `${detail.data.invoiceNumber}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
    } finally {
      window.setTimeout(() => URL.revokeObjectURL(url), 5000);
    }
  }

  return (
    <div className="mt-2 w-full border-t border-[var(--border)] pt-2">
      {detail.loading && !detail.data ? (
        <Skeleton lines={3} />
      ) : detail.error || !detail.data ? (
        <ErrorBox error={detail.error ?? new Error(t.errUnexpected)} onRetry={detail.refresh} />
      ) : (
        <>
          <dl className="grid gap-2 text-sm sm:grid-cols-2">
            <div>
              <dt className="st-faint text-xs">{t.invoiceNumber}</dt>
              <dd className="tnum font-semibold" dir="ltr">{detail.data.invoiceNumber}</dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.status}</dt>
              <dd><Pill tone={ledgerTone(detail.data.status)}><StatusText code={detail.data.status} /></Pill></dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.clinics}</dt>
              <dd>
                <Link to={`/org/${orgId}/clinics/${detail.data.clinicId}`} className="text-xs font-semibold underline decoration-dotted underline-offset-4">
                  {detail.data.clinicName}
                </Link>
              </dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.cases}</dt>
              <dd>
                <Link to={`/org/${orgId}/cases/${detail.data.caseId}`} className="tnum text-xs font-semibold underline decoration-dotted underline-offset-4" dir="ltr">
                  {detail.data.caseNumber}
                </Link>
              </dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.invoiceTotal}</dt>
              <dd className="tnum" dir="ltr">{formatMoney(detail.data.total, detail.data.currency, lang)}</dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.paidAmount}</dt>
              <dd className="tnum" dir="ltr">{formatMoney(detail.data.paidAmount, detail.data.currency, lang)}</dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.balanceDue}</dt>
              <dd className="tnum" dir="ltr">{formatMoney(detail.data.balance, detail.data.currency, lang)}</dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.dueDate}</dt>
              <dd className="tnum" dir="ltr">{detail.data.dueDate ? formatDateOnly(detail.data.dueDate, lang) : '—'}</dd>
            </div>
            <div>
              <dt className="st-faint text-xs">{t.createdOn}</dt>
              <dd className="tnum" dir="ltr">{formatDateTime(detail.data.createdAtUtc, lang)}</dd>
            </div>
          </dl>
          {detail.data.cancelReason ? (
            <p className="mt-1.5 text-xs st-mute">{t.reason}: {detail.data.cancelReason}</p>
          ) : null}
          <p className="mt-2.5 text-xs font-semibold st-mute">{t.invoiceLines} <span className="tnum" dir="ltr">({formatCount(detail.data.lines.length, lang)})</span></p>
          {detail.data.lines.length === 0 ? (
            <p className="text-xs st-faint">—</p>
          ) : (
            <ul className="mt-1 flex flex-col gap-1">
              {detail.data.lines.map((l) => (
                <li key={l.invoiceLineId} className="flex items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <span className="min-w-0 flex-1 break-words leading-snug">{l.description} <span className="tnum" dir="ltr">× {formatCount(l.quantity, lang)}</span></span>
                  <span className="tnum shrink-0 text-end" dir="ltr">{formatMoney(l.lineTotal, detail.data!.currency, lang)}</span>
                </li>
              ))}
            </ul>
          )}
          <p className="mt-2.5 text-xs font-semibold st-mute">{t.paymentHistory} <span className="tnum" dir="ltr">({formatCount(detail.data.payments.length, lang)})</span></p>
          {detail.data.payments.length === 0 ? (
            <p className="text-xs st-faint">—</p>
          ) : (
            <ul className="mt-1 flex flex-col gap-1">
              {detail.data.payments.map((p) => (
                <li key={p.paymentId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                  <span className="tnum block break-words font-semibold" dir="ltr">{formatMoney(p.amount, p.currency, lang)}</span>
                  <span className="block break-words leading-snug st-faint">
                    {[p.method, p.reference].filter(Boolean).join(' · ') || '—'} · {actorName(p.createdByMembershipId)} · <span className="tnum" dir="ltr">{formatDateTime(p.createdAtUtc, lang)}</span>
                  </span>
                </li>
              ))}
            </ul>
          )}
          <div className="mt-2.5 flex flex-wrap gap-2">
            <SecondaryButton type="button" disabled={pdf.busy} onClick={() => void pdf.run(downloadPdf)}>
              {t.invoicePdf}
            </SecondaryButton>
            <Link to={`/org/${orgId}/cases/${detail.data.caseId}`} className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium underline-offset-4 hover:border-[var(--accent)] hover:underline">
              {t.cases}: <span className="tnum" dir="ltr">{detail.data.caseNumber}</span>
            </Link>
            <SecondaryButton type="button" onClick={onClose}>{t.close}</SecondaryButton>
          </div>
          {pdf.error ? <div className="mt-2"><ErrorBox error={pdf.error} onRetry={pdf.clearError} /></div> : null}
        </>
      )}
    </div>
  );
}

/** Receivables aging from real due dates + balances (local calendar days).
 * Overdue buckets count forecast overdue lines (all have due dates by construction);
 * undated outstanding comes from forecast totals per currency (no cross-currency sums). */
function AgingSection({ forecast }: { forecast: CashForecast }) {
  const { t, lang } = useLang();
  // Same local business day as the period pickers (localDateToIso), never a UTC
  // slice: a UTC "today" is already tomorrow for a viewer behind UTC.
  const today = todayIso();
  const daysOverdue = (due?: string | null) => {
    if (!due) return null;
    // Both sides are calendar days, so the difference is a pure day count.
    return Math.floor((Date.parse(`${today}T00:00:00Z`) - Date.parse(`${due}T00:00:00Z`)) / 86400000);
  };
  const buckets: { key: string; label: string; lines: ForecastLine[] }[] = [
    { key: 'current', label: t.ageCurrent, lines: [] },
    { key: 'd30', label: t.age1to30, lines: [] },
    { key: 'd60', label: t.age31to60, lines: [] },
    { key: 'd90', label: t.age61to90, lines: [] },
    { key: 'd91', label: t.ageOver90, lines: [] },
  ];
  const seen = new Set<string>();
  // Overdue first (more urgent classification wins), then in-window bucket lines.
  for (const line of [...forecast.overdue, ...forecast.buckets.flatMap((b) => b.lines)]) {
    if (seen.has(line.invoiceId)) continue;
    const d = daysOverdue(line.dueDate);
    if (d === null) continue;
    seen.add(line.invoiceId);
    const target =
      d <= 0 ? buckets[0] :
      d <= 30 ? buckets[1] :
      d <= 60 ? buckets[2] :
      d <= 90 ? buckets[3] : buckets[4];
    target.lines.push(line);
  }
  const undated = forecast.totals.filter((x) => x.undatedOutstanding > 0);
  const agingTone: Record<string, keyof typeof TONE_COLOR> = {
    current: 'ok',
    d30: 'info',
    d60: 'craft',
    d90: 'warn',
    d91: 'err',
  };
  return (
    <Section title={t.agingTitle} hint={t.agingHint}>
      <dl className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-3 lg:grid-cols-6">
        {buckets.map((b) => (
          <div
            key={b.key}
            className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]"
          >
            <span aria-hidden className="absolute inset-y-0 start-0 w-1" style={{ background: TONE_COLOR[agingTone[b.key] ?? 'mute'] }} />
            <dd className="tnum text-2xl font-bold leading-none" dir="ltr">{formatCount(b.lines.length, lang)}</dd>
            <dt className="mt-1 break-words text-xs leading-tight st-mute">{b.label}</dt>
          </div>
        ))}
        <div className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]">
          <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--ink-3)]" />
          <dd className="tnum text-2xl font-bold leading-none" dir="ltr">{formatCount(undated.length, lang)}</dd>
          <dt className="mt-1 break-words text-xs leading-tight st-mute">{t.ageUndated}</dt>
          {undated.map((x) => (
            <dd key={x.currency} className="tnum mt-0.5 break-words text-xs st-faint" dir="ltr">{formatMoney(x.undatedOutstanding, x.currency, lang)}</dd>
          ))}
        </div>
      </dl>
    </Section>
  );
}
