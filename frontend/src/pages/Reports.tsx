// Reports: read-only operations center. Every figure comes from the same list
// endpoints the operations pages read — count queries use pageSize=1 and display
// the server-computed `total`, never a client estimate. Clinic statements reuse
// the finance.read aggregation (cap-500 truncation is disclosed, not silent).
// CSV exports are generated from the exact JSON the user already sees, with a
// BOM so Excel opens them correctly. No mutations, no new backend.

import type { ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { ApiError, apiDownload } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDate, formatDateOnly, formatMoney } from '../i18n/format';
import {
  Empty,
  ErrorBox,
  Field,
  Page,
  Pill,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  TableCaption,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';

/** A 403 from a reports endpoint is a permission denial, never a generic fetch
 *  failure. Callers render the denied copy inside an Empty instead of an
 *  ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}
import { downloadCsvFile } from '../utils/csv';

interface PagedTotal {
  total: number;
}

interface LeaveRow {
  status: string;
}

interface DetectorGroup {
  kind: string;
  items: { caseId?: string | null }[];
}

interface ClinicOption {
  clinicId: string;
  name: string;
}

interface StatementLine {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  status: string;
  currency: string;
  total: number;
  paid: number;
  balance: number;
  dueDate?: string | null;
  issuedAtUtc?: string | null;
  createdAtUtc: string;
}

interface StatementTotal {
  currency: string;
  total: number;
  paid: number;
  outstanding: number;
}

interface ClinicStatement {
  clinicId: string;
  clinicName: string;
  asOfUtc: string;
  lines: StatementLine[];
  totals: StatementTotal[];
  truncated: boolean;
}

interface Balance {
  itemId: string;
  sku: string;
  itemName: string;
  unit: string;
  locationId: string;
  locationName: string;
  onHand: number;
  reserved: number;
  available: number;
  belowReorder: boolean;
}

/** QA-02: a cancelled invoice keeps its historical total/paid but owes nothing. */
function openBalance(line: StatementLine): number {
  return line.status === 'Cancelled' ? 0 : Math.max(0, line.balance);
}

/** One source for the BALANCE card, the table and the CSV: the exact rows the
 * statement returns, per currency. The server's `totals` array filters to
 * Issued/PartiallyPaid, which made the card contradict the rows next to it. */
function statementTotals(lines: StatementLine[]): StatementTotal[] {
  const byCurrency = new Map<string, StatementTotal>();
  for (const line of lines) {
    const currency = line.currency?.trim().toUpperCase() || '—';
    const row = byCurrency.get(currency) ?? { currency, total: 0, paid: 0, outstanding: 0 };
    row.total += line.total;
    row.paid += line.paid;
    row.outstanding += openBalance(line);
    byCurrency.set(currency, row);
  }
  return Array.from(byCurrency.values());
}

function safeFilePart(value: string): string {
  return value.replace(/[\\/:*?"<>|]/g, '_').slice(0, 60);
}

/** Report count tile: label + tabular count in one drill-down link. The accent
 * edge and lift keep dense report grids scannable without competing colors. */
function CountTile({ label, to, value }: { label: ReactNode; to: string; value: ReactNode }) {
  return (
    <li className="group min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)]">
      <Link to={to} className="flex min-h-[52px] items-center justify-between gap-2 px-3 py-2">
        <span className="min-w-0 truncate st-mute group-hover:text-[var(--ink)]">{label}</span>
        <strong className="tnum shrink-0 text-lg font-bold leading-none" dir="ltr">{value}</strong>
      </Link>
    </li>
  );
}

function invoiceTone(status: string): 'ok' | 'warn' | 'info' | 'mute' | 'craft' {
  switch (status) {
    case 'Paid': return 'ok';
    case 'PartiallyPaid': return 'warn';
    case 'Issued': return 'info';
    case 'Draft': return 'craft';
    default: return 'mute';
  }
}

function CountCell({ label, url, to }: { label: ReactNode; url: string; to: string }) {
  const { t, lang } = useLang();
  const q = useApi<PagedTotal>(url);
  // Every count drills into the filtered list that produced it, so the report
  // answers both "what is happening" and "which records explain it".
  return (
    <CountTile
      label={label}
      to={to}
      value={
        q.loading ? (
          <span className="st-mute">…</span>
        ) : q.error || q.data === null ? (
          <span title={t.unavailable}>—</span>
        ) : (
          formatCount(q.data.total, lang)
        )
      }
    />
  );
}

function StatusCounts({ title, hint, items }: { title: string; hint?: string; items: { key: string; label: ReactNode; url: string; to: string }[] }) {
  return (
    <Section title={title} hint={hint}>
      <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
        {items.map((c) => (
          <CountCell key={c.key} label={c.label} url={c.url} to={c.to} />
        ))}
      </ul>
    </Section>
  );
}

// Batch75: counts over registry-style endpoints that return bare arrays
// (equipment, maintenance queue). Grouped client-side from the one bounded
// fetch; every cell drills into the owning filtered list.
function ArrayCounts<T extends { status: string }>({ title, hint, url, statuses, labelOf, toOf, allTo, cappedAt }: {
  title: string;
  hint?: string;
  url: string;
  statuses: string[];
  labelOf: (s: string) => ReactNode;
  toOf: (s: string) => string;
  allTo: string;
  cappedAt?: number;
}) {
  const { t, lang } = useLang();
  const q = useApi<T[]>(url);
  const countOf = (s: string | null) =>
    (q.data ?? []).filter((r) => s === null || r.status === s).length;
  return (
    <Section title={title} hint={hint ?? (q.data ? formatCount(q.data.length, lang) : undefined)}>
      <ul className="grid gap-1.5 sm:grid-cols-2 lg:grid-cols-3">
        {[{ key: 'all', label: t.all, to: allTo }, ...statuses.map((s) => ({ key: s, label: labelOf(s), to: toOf(s) }))].map((c) => (
          <CountTile
            key={c.key}
            label={c.label}
            to={c.to}
            value={
              q.loading ? (
                <span className="st-mute">…</span>
              ) : q.error || q.data === null ? (
                <span title={t.unavailable}>—</span>
              ) : c.key === 'all' ? (
                formatCount(q.data.length, lang)
              ) : (
                formatCount(countOf(c.key), lang)
              )
            }
          />
        ))}
      </ul>
      {cappedAt !== undefined && (q.data?.length ?? 0) >= cappedAt ? (
        <p className="tnum mt-2 text-xs st-mute" role="status">{t.queueTruncated}</p>
      ) : null}
    </Section>
  );
}

function AttentionSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const leave = useApi<LeaveRow[]>(`/orgs/${orgId}/leave-requests`);
  const exceptions = useApi<DetectorGroup[]>(`/orgs/${orgId}/exceptions`);
  const pending = (leave.data ?? []).filter((r) => r.status === 'Submitted').length;
  const overdue = (exceptions.data ?? [])
    .filter((g) => g.kind === 'overdue-cases')
    .reduce((n, g) => n + g.items.length, 0);
  // Both cells drill into the list that owns the records (members roster for
  // leave, case queue pre-filtered to overdue for cases).
  const cells = [
    { label: t.pendingLeave, to: `/org/${orgId}/members`, loading: leave.loading, failed: !!leave.error || leave.data === null, value: pending },
    { label: t.overdueCases, to: `/org/${orgId}/queue?due=overdue`, loading: exceptions.loading, failed: !!exceptions.error || exceptions.data === null, value: overdue },
  ];
  return (
    <Section title={t.needsAttention} hint={t.needsAttentionHint}>
      {!!(leave.error || exceptions.error) && (
        <div className="mb-2">
          <ErrorBox error={leave.error ?? exceptions.error} onRetry={() => { leave.refresh(); exceptions.refresh(); }} />
        </div>
      )}
      <ul className="grid gap-1.5 sm:grid-cols-2">
        {cells.map((c) => (
          <CountTile
            key={c.to}
            label={c.label}
            to={c.to}
            value={
              c.loading ? (
                <span className="st-mute">…</span>
              ) : c.failed ? (
                <span>—</span>
              ) : (
                formatCount(c.value, lang)
              )
            }
          />
        ))}
      </ul>
    </Section>
  );
}

function StatementSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const clinics = useApi<{ items: ClinicOption[]; total: number }>(
    `/orgs/${orgId}/clinics?page=1&pageSize=200`,
  );
  // Clinic selection lives in the URL (Desk/Cases/Inventory pattern): refresh-
  // and share-safe, and the statement reloads from the same address.
  const [params, setParams] = useSearchParams();
  const clinicId = params.get('stmtClinic') ?? '';
  const statement = useApi<ClinicStatement>(
    clinicId ? `/orgs/${orgId}/clinics/${clinicId}/statement` : null,
  );
  const pdf = useMutation();
  // Card, table and CSV share `lines` + `openBalance`; they cannot diverge.
  const lines = statement.data?.lines ?? [];
  const totals = statementTotals(lines);

  function pickClinic(next: string) {
    const draft = new URLSearchParams(params);
    if (next) draft.set('stmtClinic', next);
    else draft.delete('stmtClinic');
    setParams(draft);
  }

  async function downloadPdf(invoiceId: string, invoiceNumber: string) {
    const blob = await apiDownload(`/invoices/${invoiceId}/pdf`);
    const url = URL.createObjectURL(blob);
    try {
      const a = document.createElement('a');
      a.href = url;
      a.download = `${invoiceNumber}.pdf`;
      document.body.appendChild(a);
      a.click();
      a.remove();
    } finally {
      window.setTimeout(() => URL.revokeObjectURL(url), 5000);
    }
  }

  function downloadCsv() {
    const s = statement.data;
    if (!s) return;
    const day = s.asOfUtc.slice(0, 10);
    downloadCsvFile(
      `statement-${safeFilePart(s.clinicName)}-${day}.csv`,
      ['Invoice', 'CaseId', 'Status', 'Currency', 'Total', 'Paid', 'Balance', 'DueDate', 'IssuedAtUtc'],
      s.lines.map((l) => [l.invoiceNumber, l.caseId, l.status, l.currency, l.total, l.paid, openBalance(l), l.dueDate ?? '', l.issuedAtUtc ?? '']),
    );
  }

  return (
    <Section title={t.statements} hint={t.statementHint}>
      <div className="mb-3 max-w-2xl rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
        <div className="grid gap-2.5 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
          <Field label={t.selectClinic}>
            <Select
              value={clinicId}
              onChange={(e) => pickClinic(e.target.value)}
              aria-label={t.selectClinic}
              disabled={clinics.loading || (clinics.data?.items.length ?? 0) === 0}
            >
              <option value="">{t.selectClinic}</option>
              {(clinics.data?.items ?? []).map((c) => (
                <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
              ))}
            </Select>
          </Field>
          <SecondaryButton
            type="button"
            disabled={statement.loading || !statement.data || statement.data.lines.length === 0}
            onClick={downloadCsv}
          >
            {t.exportCsv}
          </SecondaryButton>
        </div>
        {clinics.error ? (
          <div className="mt-1.5"><ErrorBox error={clinics.error} onRetry={clinics.refresh} /></div>
        ) : null}
      </div>
      {!clinicId ? (
        <Empty title={t.statements}>{t.selectClinic}</Empty>
      ) : statement.loading ? (
        <Skeleton lines={4} />
      ) : statement.error ? (
        isForbidden(statement.error) ? (
          <Empty title={t.statements}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={statement.error} onRetry={statement.refresh} />
        )
      ) : !statement.data ? (
        <Empty title={t.statements}>{t.clinicStatement}</Empty>
      ) : (
        <>
          <p className="mb-2 text-sm st-mute">
            {statement.data.clinicName} · {t.asOf} <span className="tnum" dir="ltr">{formatDate(statement.data.asOfUtc, lang)}</span>
          </p>
          {statement.data.truncated ? (
            <p role="note" className="mb-2 rounded-[var(--r-md)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
              {t.truncatedWarning}
            </p>
          ) : null}
          {pdf.error ? <div className="mb-2"><ErrorBox error={pdf.error} onRetry={pdf.clearError} /></div> : null}
          <div className="mb-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {totals.map((x) => (
              <div
                key={x.currency}
                className="relative min-w-0 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)]"
              >
                <span
                  aria-hidden
                  className="absolute inset-y-0 start-0 w-1"
                  style={{ background: x.outstanding > 0 ? 'var(--warn)' : 'var(--ok)' }}
                />
                <div className="flex items-center justify-between gap-2">
                  <span className="tnum text-sm font-bold" dir="ltr">{x.currency}</span>
                  <span className="text-[0.68rem] font-semibold st-faint">{t.balance}</span>
                </div>
                <p
                  className="tnum mt-1 text-2xl font-bold leading-none"
                  dir="ltr"
                  style={{ color: x.outstanding > 0 ? 'var(--warn)' : undefined }}
                >
                  {formatMoney(x.outstanding, x.currency, lang)}
                </p>
                <p className="tnum mt-1 truncate text-xs st-mute" dir="ltr">
                  {t.total}: {formatMoney(x.total, x.currency, lang)} · {t.paid}: {formatMoney(x.paid, x.currency, lang)}
                </p>
              </div>
            ))}
          </div>
          {statement.data.lines.length === 0 ? (
            <Empty title={t.invoices}>{t.noInvoices}</Empty>
          ) : (
            <div className="table-scroll max-h-[65vh] overflow-y-auto" role="region" tabIndex={0} aria-label={t.invoices}>
              <table className="w-full min-w-[720px] text-sm">
                <TableCaption>{t.invoices}</TableCaption>
                <thead>
                  <tr>
                    <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.invoices}</th>
                    <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.status}</th>
                    <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.currency}</th>
                    <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.total}</th>
                    <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.paid}</th>
                    <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.balance}</th>
                    <th scope="col" className="px-3 py-2.5 text-end font-semibold"><span className="sr-only">{t.details}</span></th>
                  </tr>
                </thead>
                <tbody>
                  {statement.data.lines.map((l, index) => (
                    <tr key={l.invoiceId} className={index % 2 === 1 ? 'bg-[var(--surface-tint)]' : undefined}>
                      <td className="px-3 py-2.5">
                        <Link to={`/org/${orgId}/cases/${l.caseId}`} dir="ltr" className="tnum block truncate font-semibold underline-offset-4 hover:underline">
                          {l.invoiceNumber}
                        </Link>
                        <span className="tnum block truncate text-xs st-faint" dir="ltr">{l.dueDate ? formatDateOnly(l.dueDate, lang) : '—'}</span>
                      </td>
                      <td className="px-3 py-2.5"><Pill tone={invoiceTone(l.status)}><StatusText code={l.status} /></Pill></td>
                      <td className="px-3 py-2.5">
                        <span className="tnum text-xs font-semibold st-mute" dir="ltr">{l.currency?.trim() || '—'}</span>
                      </td>
                      <td className="tnum whitespace-nowrap px-3 py-2.5 text-end" dir="ltr">{formatMoney(l.total, l.currency, lang)}</td>
                      <td className="tnum whitespace-nowrap px-3 py-2.5 text-end" dir="ltr">{formatMoney(l.paid, l.currency, lang)}</td>
                      <td className="px-3 py-2.5 text-end">
                        <span
                          className="tnum whitespace-nowrap font-bold"
                          dir="ltr"
                          style={{ color: openBalance(l) > 0 ? 'var(--warn)' : 'var(--ink-2)' }}
                        >
                          {formatMoney(openBalance(l), l.currency, lang)}
                        </span>
                      </td>
                      <td className="px-3 py-2.5 text-end">
                        <SecondaryButton
                          type="button"
                          disabled={pdf.busy}
                          onClick={() => void pdf.run(() => downloadPdf(l.invoiceId, l.invoiceNumber))}
                        >
                          {t.invoicePdf}
                        </SecondaryButton>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </Section>
  );
}

function StockSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const balances = useApi<Balance[]>(`/orgs/${orgId}/inventory/balances`);

  function downloadCsv() {
    const rows = balances.data ?? [];
    const day = new Date().toISOString().slice(0, 10);
    downloadCsvFile(
      `stock-${day}.csv`,
      ['SKU', 'Item', 'Unit', 'Location', 'OnHand', 'Reserved', 'Available', 'BelowReorder'],
      rows.map((b) => [b.sku, b.itemName, b.unit, b.locationName, b.onHand, b.reserved, b.available, b.belowReorder ? 'yes' : 'no']),
    );
  }

  return (
    <Section
      title={t.stockReport}
      hint={t.stockHint}
      action={
        <SecondaryButton
          type="button"
          disabled={balances.loading || (balances.data ?? []).length === 0}
          onClick={downloadCsv}
        >
          {t.exportCsv}
        </SecondaryButton>
      }
    >
      {balances.loading ? (
        <Skeleton lines={4} />
      ) : balances.error ? (
        isForbidden(balances.error) ? (
          <Empty title={t.stockReport}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={balances.error} onRetry={balances.refresh} />
        )
      ) : !balances.data || balances.data.length === 0 ? (
        <Empty title={t.stockReport}>{t.noRecords}</Empty>
      ) : (
        <>
          <div className="table-scroll max-h-[70vh] overflow-y-auto" role="region" tabIndex={0} aria-label={t.stockReport}>
            <table className="w-full min-w-[640px] text-sm">
              <TableCaption>{t.stockReport}</TableCaption>
              <thead>
                <tr>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">SKU</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.locations}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.onHand}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.available}</th>
                </tr>
              </thead>
              <tbody>
                {balances.data.map((b, index) => (
                  <tr key={`${b.itemId}:${b.locationId}`} className={index % 2 === 1 ? 'bg-[var(--surface-tint)]' : undefined}>
                    <td className="px-3 py-2.5">
                      <span className="tnum block truncate font-semibold" dir="ltr">{b.sku}</span>
                      <span className="block truncate text-xs st-faint">{b.itemName}</span>
                    </td>
                    <td className="px-3 py-2.5"><span className="block truncate">{b.locationName}</span></td>
                    <td className="px-3 py-2.5 text-end">
                      <span className="tnum font-semibold" dir="ltr">{b.onHand}</span> {b.unit}{' '}
                      {b.belowReorder ? <Pill tone="warn">{t.belowReorder}</Pill> : null}
                    </td>
                    <td className="px-3 py-2.5 text-end">
                      <span className="tnum" dir="ltr">{b.available}</span> {b.unit}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </Section>
  );
}

const CASE_STATUSES = ['Draft', 'Submitted', 'Accepted', 'Rejected', 'Cancelled', 'Completed'];
const TASK_STATUSES = ['Open', 'InProgress', 'Blocked', 'Completed', 'Cancelled'];
const SHIPMENT_STATUSES = ['Draft', 'Ready', 'HandedOver', 'Delivered', 'Failed', 'Returned'];
const INVOICE_STATUSES = ['Draft', 'Issued', 'PartiallyPaid', 'Paid', 'Cancelled'];
// Batch72 T4: desk ticket lifecycle (support.manage-gated server-side; the count
// cells degrade to "unavailable" without the permission — never fabricated).
const TICKET_STATUSES = ['Open', 'InProgress', 'WaitingOnClinic', 'Resolved', 'Closed'];
// Batch77: procurement + reservation counts reuse the exact-totals StatusCounts
// pattern (pageSize=1 per status; drill links land on the new URL-persisted
// procurement filters). Reservation statuses come from the domain enum.
const REQUEST_STATUSES = ['Draft', 'Submitted', 'Approved', 'Rejected', 'Cancelled'];
const ORDER_STATUSES = ['Draft', 'Sent', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'];
const RESERVATION_STATUSES = ['Active', 'Consumed', 'Released'];

export function ReportsPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const base = `/orgs/${orgId}`;
  const ui = `/org/${orgId}`;
  const withAll = (
    allUrl: string, allTo: string, statuses: string[],
    urlOf: (s: string) => string, toOf: (s: string) => string,
  ) => [
    { key: 'all', label: t.all, url: allUrl, to: allTo },
    ...statuses.map((s) => ({ key: s, label: <StatusText code={s} />, url: urlOf(s), to: toOf(s) })),
  ];
  return (
    <Page title={t.reports} description={t.reportsHint}>
      <div className="flex flex-col gap-4">
        <StatusCounts
          title={t.cases}
          items={withAll(
            `${base}/cases?includeClosed=true&page=1&pageSize=1`,
            `${ui}/cases?includeClosed=1`,
            CASE_STATUSES,
            (s) => `${base}/cases?status=${s}&includeClosed=true&page=1&pageSize=1`,
            (s) => `${ui}/cases?status=${s}&includeClosed=1`,
          )}
        />
        <StatusCounts
          title={t.tasks}
          items={withAll(
            `${base}/tasks?page=1&pageSize=1`,
            `${ui}/queue?view=tasks`,
            TASK_STATUSES,
            (s) => `${base}/tasks?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/queue?view=tasks&taskStatus=${s}`,
          )}
        />
        <StatusCounts
          title={t.shipments}
          items={withAll(
            `${base}/shipments?page=1&pageSize=1`,
            `${ui}/shipments`,
            SHIPMENT_STATUSES,
            (s) => `${base}/shipments?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/shipments?status=${s}`,
          )}
        />
        <StatusCounts
          title={t.invoices}
          items={withAll(
            `${base}/invoices?page=1&pageSize=1`,
            `${ui}/finance`,
            INVOICE_STATUSES,
            (s) => `${base}/invoices?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/finance?invStatus=${s}`,
          )}
        />
        <StatusCounts
          title={t.ticketsByStatus}
          items={withAll(
            `${base}/tickets?page=1&pageSize=1`,
            `${ui}/desk`,
            TICKET_STATUSES,
            (s) => `${base}/tickets?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/desk?status=${s}`,
          )}
        />
        <StatusCounts
          title={t.purchaseRequests}
          items={withAll(
            `${base}/purchase-requests?page=1&pageSize=1`,
            `${ui}/procurement?view=requests`,
            REQUEST_STATUSES,
            (s) => `${base}/purchase-requests?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/procurement?view=requests&reqStatus=${s}`,
          )}
        />
        <StatusCounts
          title={t.purchaseOrders}
          items={withAll(
            `${base}/purchase-orders?page=1&pageSize=1`,
            `${ui}/procurement?view=orders`,
            ORDER_STATUSES,
            (s) => `${base}/purchase-orders?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/procurement?view=orders&ordStatus=${s}`,
          )}
        />
        <StatusCounts
          title={t.kindRework}
          hint={t.reworkHint}
          items={[
            { key: 'all', label: t.all, url: `${base}/tasks?kind=Rework&page=1&pageSize=1`, to: `${ui}/production?tab=board&kind=Rework` },
            { key: 'Open', label: <StatusText code="Open" />, url: `${base}/tasks?kind=Rework&status=Open&page=1&pageSize=1`, to: `${ui}/production?tab=board&kind=Rework` },
            { key: 'InProgress', label: <StatusText code="InProgress" />, url: `${base}/tasks?kind=Rework&status=InProgress&page=1&pageSize=1`, to: `${ui}/production?tab=board&kind=Rework` },
          ]}
        />
        <StatusCounts
          title={t.reservations}
          items={withAll(
            `${base}/inventory/reservations?page=1&pageSize=1`,
            `${ui}/inventory`,
            RESERVATION_STATUSES,
            (s) => `${base}/inventory/reservations?status=${s}&page=1&pageSize=1`,
            (s) => `${ui}/inventory?resStatus=${s}`,
          )}
        />
        <ArrayCounts<{ status: string }>
          title={t.equipment}
          url={`${base}/equipment`}
          statuses={['Active', 'OutOfService', 'Retired']}
          labelOf={(s) => <StatusText code={s} />}
          toOf={(s) => `${ui}/equipment?eqstatus=${s}`}
          allTo={`${ui}/equipment`}
        />
        <ArrayCounts<{ status: string }>
          title={t.maintenanceQueue}
          url={`${base}/maintenance`}
          cappedAt={200}
          statuses={['Open', 'Done', 'Cancelled']}
          labelOf={(s) => <StatusText code={s} />}
          toOf={(s) => `${ui}/equipment?qstatus=${s}`}
          allTo={`${ui}/equipment`}
        />
        <AttentionSection orgId={orgId ?? ''} />
        <StatementSection orgId={orgId ?? ''} />
        <StockSection orgId={orgId ?? ''} />
      </div>
    </Page>
  );
}
