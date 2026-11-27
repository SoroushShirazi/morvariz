// Batch72 T3: Exceptions Center. The rule-based ExceptionService already covers 13
// groups; this page makes them all visible in one place with drill-downs. Every
// figure comes from GET /orgs/{id}/exceptions (permission-gated server-side — a
// group the caller may not read is simply absent, rendered as no section rather
// than an error). Item links prefer the case detail; shipment items fall back to
// the shipments list (no shipment detail route exists). No mutations, no scores.

import { ArrowUpRight, CircleAlert, Info } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { useLang } from '../i18n/lang';
import type { Lang } from '../i18n/lang';
import { formatCount, formatDateOnly } from '../i18n/format';
import { serverText } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';
import {
  Empty,
  ErrorBox,
  Page,
  Pill,
  Skeleton,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface ExceptionItem {
  title: string;
  detail: string;
  caseId?: string | null;
  shipmentId?: string | null;
  /** Stable sentence key from the API; `detail` is the English fallback. */
  detailCode?: string | null;
  detailValues?: Record<string, string> | null;
}

/** Renders an exception detail in the selected language. Values that are dates,
 * counts or enum labels are formatted here, so no English fragment or ISO date
 * reaches a Persian/Arabic/German sentence. */
export function localizeExceptionDetail(
  item: { detail: string; detailCode?: string | null; detailValues?: Record<string, string> | null },
  t: Dict,
  lang: Lang,
): string {
  const values = item.detailValues ?? {};
  const mapped: Record<string, string> = {};
  for (const [key, value] of Object.entries(values)) {
    if (key === 'date') mapped[key] = formatDateOnly(value, lang, { dateStyle: 'medium' });
    else if (key === 'method') mapped[key] = methodLabel(t, value);
    else if (/^-?\d+(\.\d+)?$/.test(value)) mapped[key] = formatCount(Number(value), lang);
    else mapped[key] = value;
  }
  return serverText(t, item.detailCode, item.detail, mapped);
}

function methodLabel(t: Dict, method: string): string {
  if (method === 'Pickup') return t.methodPickup;
  if (method === 'HandDelivery') return t.methodHandDelivery;
  if (method === 'CourierManual') return t.methodCourierManual;
  return method;
}

interface ExceptionGroup {
  kind: string;
  total: number;
  items: ExceptionItem[];
}

function kindLabel(kind: string, t: Record<string, string>): string {
  switch (kind) {
    case 'overdue-cases': return t.excOverdueCases;
    case 'awaiting-acceptance': return t.excAwaitingAcceptance;
    case 'stalled-production': return t.excStalledProduction;
    case 'failed-qc': return t.excFailedQc;
    case 'low-stock': return t.excLowStock;
    case 'unpaid-overdue': return t.excUnpaidOverdue;
    case 'delivery-failed': return t.excDeliveryFailed;
    case 'out-for-delivery': return t.excOutForDelivery;
    case 'unhappy-customers': return t.unhappyCustomers;
    case 'open-revision-requests': return t.excOpenRevisionRequests;
    case 'unusual-consumption': return t.excUnusualConsumption;
    case 'rework-spike': return t.excReworkSpike;
    case 'odd-durations': return t.excOddDurations;
    default: return kind;
  }
}

function groupLink(kind: string, orgId: string): string {
  switch (kind) {
    case 'overdue-cases': return `/org/${orgId}/queue?due=overdue`;
    case 'awaiting-acceptance': return `/org/${orgId}/cases?status=Submitted`;
    case 'stalled-production': return `/org/${orgId}/production`;
    case 'failed-qc': return `/org/${orgId}/production`;
    case 'low-stock': return `/org/${orgId}/inventory`;
    case 'unpaid-overdue': return `/org/${orgId}/finance`;
    case 'delivery-failed': return `/org/${orgId}/shipments?status=Failed`;
    case 'out-for-delivery': return `/org/${orgId}/shipments?status=HandedOver`;
    case 'unhappy-customers': return `/org/${orgId}/cases`;
    case 'open-revision-requests': return `/org/${orgId}/studio`;
    case 'unusual-consumption': return `/org/${orgId}/inventory`;
    case 'rework-spike': return `/org/${orgId}/production`;
    case 'odd-durations': return `/org/${orgId}/production`;
    default: return `/org/${orgId}/reports`;
  }
}

type Severity = 'critical' | 'attention' | 'info';

// Triage order, not a new score: the server only exposes counts, so each group
// keeps its own number and severity is presentation of the same fact.
const SEVERITY_ORDER: Severity[] = ['critical', 'attention', 'info'];

function groupSeverity(kind: string): Severity {
  switch (kind) {
    case 'delivery-failed':
    case 'unpaid-overdue':
    case 'failed-qc':
    case 'stalled-production':
      return 'critical';
    case 'overdue-cases':
    case 'low-stock':
    case 'out-for-delivery':
    case 'unhappy-customers':
    case 'open-revision-requests':
    case 'unusual-consumption':
    case 'rework-spike':
      return 'attention';
    default:
      return 'info';
  }
}

const SEVERITY_CHROME: Record<Severity, { header: string; dot: string; pill: 'err' | 'warn' | 'info' }> = {
  critical: { header: 'bg-[var(--err-soft)]', dot: 'bg-[var(--err)]', pill: 'err' },
  attention: { header: 'bg-[var(--warn-soft)]', dot: 'bg-[var(--warn)]', pill: 'warn' },
  info: { header: 'bg-[var(--info-soft)]', dot: 'bg-[var(--info)]', pill: 'info' },
};

export function ExceptionsPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const groups = useApi<ExceptionGroup[]>(`/orgs/${orgId}/exceptions`);

  const visible = (groups.data ?? []).filter((g) => g.total > 0);
  const severityLabel = (severity: Severity) =>
    severity === 'critical' ? t.pvSeverityBlocking
      : severity === 'attention' ? t.pvSeverityAttention : t.mcSeverityInfo;

  return (
    <Page title={t.exceptions} description={t.exceptionsHint}>
      <div className="flex flex-col gap-4">
        {groups.loading ? (
          <Skeleton lines={4} />
        ) : groups.error ? (
          <ErrorBox error={groups.error} onRetry={groups.refresh} />
        ) : visible.length === 0 ? (
          <Empty>{t.exceptionEmpty}</Empty>
        ) : (
          <>
            <div className="flex flex-wrap gap-1.5" aria-label={t.exceptions}>
              {SEVERITY_ORDER.map((severity) => {
                const list = visible.filter((g) => groupSeverity(g.kind) === severity);
                if (list.length === 0) return null;
                const total = list.reduce((sum, g) => sum + g.total, 0);
                return (
                  <Pill key={severity} tone={SEVERITY_CHROME[severity].pill}>
                    <span className="tnum">{severityLabel(severity)}: {formatCount(total, lang)}</span>
                  </Pill>
                );
              })}
            </div>

            {SEVERITY_ORDER.map((severity) => {
              const list = visible.filter((g) => groupSeverity(g.kind) === severity);
              if (list.length === 0) return null;
              const chrome = SEVERITY_CHROME[severity];
              return (
                <section
                  key={severity}
                  aria-label={severityLabel(severity)}
                  className="min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]"
                >
                  <header className={`flex flex-wrap items-center gap-2 border-b border-[var(--border)] px-4 py-3 ${chrome.header}`}>
                    {severity === 'critical' ? (
                      <CircleAlert aria-hidden className="size-4 text-[var(--err)]" />
                    ) : severity === 'attention' ? (
                      <CircleAlert aria-hidden className="size-4 text-[var(--warn)]" />
                    ) : (
                      <Info aria-hidden className="size-4 text-[var(--info)]" />
                    )}
                    <h2 className="font-display text-sm font-bold tracking-tight">{severityLabel(severity)}</h2>
                    <span className={`tnum rounded-[var(--r-pill)] bg-[var(--surface)] px-2 py-0.5 text-xs font-semibold ${
                      severity === 'critical' ? 'text-[var(--err)]' : severity === 'attention' ? 'text-[var(--warn)]' : 'text-[var(--info)]'
                    }`}>
                      {formatCount(list.reduce((sum, g) => sum + g.total, 0), lang)}
                    </span>
                  </header>

                  <div className="grid gap-2.5 p-3 sm:grid-cols-2">
                    {list.map((g) => (
                      <article
                        key={g.kind}
                        className="flex min-w-0 flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]"
                      >
                        <div className="flex items-start justify-between gap-2">
                          <div className="min-w-0">
                            <h3 className="flex items-center gap-1.5 truncate text-sm font-semibold">
                              <span aria-hidden className={`size-1.5 shrink-0 rounded-full ${chrome.dot}`} />
                              {kindLabel(g.kind, t as unknown as Record<string, string>)}
                            </h3>
                            <p className="tnum mt-0.5 text-xs st-faint">{formatCount(g.total, lang)}</p>
                          </div>
                          <Link
                            to={groupLink(g.kind, orgId ?? '')}
                            className="inline-flex shrink-0 items-center gap-0.5 rounded-[var(--r-sm)] px-1.5 py-1 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline dark:text-[var(--accent)]"
                          >
                            {t.viewAll}
                            <ArrowUpRight aria-hidden className="size-3" />
                          </Link>
                        </div>

                        <ul className="mt-1.5 flex flex-col divide-y divide-[var(--border)]">
                          {g.items.map((item, i) => {
                            const to = item.caseId
                              ? `/org/${orgId}/cases/${item.caseId}`
                              : (item.shipmentId ? `/org/${orgId}/shipments` : '');
                            const detail = localizeExceptionDetail(item, t, lang);
                            const body = (
                              <>
                                <span className="min-w-0">
                                  <span className="block truncate text-sm font-medium">{item.title}</span>
                                  <span className="tnum block truncate text-xs st-faint" title={detail}>{detail}</span>
                                </span>
                                {to ? (
                                  <ArrowUpRight aria-hidden className="size-3.5 shrink-0 st-faint" />
                                ) : null}
                              </>
                            );
                            return (
                              <li key={`${item.title}-${i}`}>
                                {to ? (
                                  <Link
                                    to={to}
                                    className="flex min-h-[44px] items-center justify-between gap-2 py-1.5 text-sm transition-colors hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
                                  >
                                    {body}
                                  </Link>
                                ) : (
                                  <div className="flex min-h-[44px] items-center justify-between gap-2 py-1.5 text-sm">
                                    {body}
                                  </div>
                                )}
                              </li>
                            );
                          })}
                        </ul>

                        {g.total > g.items.length ? (
                          <p className="tnum mt-1.5 border-t border-[var(--border)] pt-1.5 text-xs st-mute" role="status">
                            {formatCount(g.items.length, lang)} / {formatCount(g.total, lang)}
                          </p>
                        ) : null}
                      </article>
                    ))}
                  </div>
                </section>
              );
            })}
          </>
        )}
      </div>
    </Page>
  );
}
