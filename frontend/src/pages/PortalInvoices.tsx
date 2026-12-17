// Feature 01 — Clinic Portal invoices and payment status (read-only).
// Draft invoices and internal fields are never returned by the server; the UI
// displays only what the clinic is authorized to see.

import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { ChevronDown, ChevronUp } from 'lucide-react';
import { useAuth } from '../auth/session';
import { usePermissions } from '../auth/usePermissions';
import { useLang } from '../i18n/lang';
import { formatDate, formatDateTime, formatMoney } from '../i18n/format';
import { Empty, ErrorBox, Page, Pill, Section, Skeleton, StatusText, type PillTone } from '../components/ui';
import { Button as PrimaryButton } from '@/components/ui/button';
import { useApi } from '../components/useApi';

interface InvoiceSummary {
  invoiceId: string;
  invoiceNumber: string;
  caseId: string;
  caseNumber: string;
  currency: string;
  total: number;
  paidAmount: number;
  balance: number;
  status: string;
  issuedAtUtc?: string | null;
  dueDate?: string | null;
  createdAtUtc: string;
}

interface InvoiceLine {
  invoiceLineId: string;
  description: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
}

interface PortalPayment {
  paymentId: string;
  amount: number;
  currency: string;
  method?: string | null;
  reference?: string | null;
  createdAtUtc: string;
}

interface InvoiceDetail extends InvoiceSummary {
  subtotal: number;
  discountAmount: number;
  lines: InvoiceLine[];
  payments: PortalPayment[];
}

interface InvoicePage {
  items: InvoiceSummary[];
  total: number;
}

const STATUSES = ['Issued', 'PartiallyPaid', 'Paid', 'Cancelled'] as const;
const PAGE_SIZE = 25;

function statusTone(status: string): PillTone {
  if (status === 'Paid') return 'ok';
  if (status === 'PartiallyPaid') return 'info';
  if (status === 'Issued') return 'warn';
  return 'mute';
}

export function PortalInvoicesPage() {
  const { t, lang } = useLang();
  const { activeOrgId } = useAuth();
  const perms = usePermissions(activeOrgId ?? undefined);
  const canRead = perms.ready && perms.can('portal.invoices.read');
  const [params] = useSearchParams();
  const caseId = params.get('caseId') ?? '';
  const [status, setStatus] = useState(params.get('status') ?? '');
  const [page, setPage] = useState(1);
  const [openId, setOpenId] = useState<string | null>(null);

  const query = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
  if (caseId) query.set('caseId', caseId);
  if (status) query.set('status', status);
  const list = useApi<InvoicePage>(canRead ? `/portal/invoices?${query.toString()}` : null);
  const detail = useApi<InvoiceDetail>(openId ? `/portal/invoices/${openId}` : null);

  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / PAGE_SIZE));
  const pageActions = (
    <PrimaryButton asChild variant="secondary">
      <Link to="/portal">{t.portalBack}</Link>
    </PrimaryButton>
  );

  if (!perms.ready) {
    return <Page title={t.pInvTitle} eyebrow={t.portal} description={t.pInvHint} actions={pageActions}><Skeleton lines={4} /></Page>;
  }
  if (!canRead) {
    return (
      <Page title={t.pInvTitle} eyebrow={t.portal} description={t.pInvHint} actions={pageActions}>
        <Empty>{t.pInvNoAccess}</Empty>
      </Page>
    );
  }

  return (
    <Page title={t.pInvTitle} eyebrow={t.portal} description={t.pInvHint} actions={pageActions}>
      <div className="flex flex-col gap-4">
        {caseId ? (
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
            <span className="font-semibold">{t.pInvFilteredCase}</span>
            <Link to="/portal/invoices" className="inline-flex min-h-[44px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-4">
              {t.pCaseInvoiceLink}
            </Link>
          </div>
        ) : null}

        <Section
          title={t.pInvTitle}
          action={
            <label className="flex items-center gap-2 text-xs st-mute">
              <span>{t.status}</span>
              <select
                value={status}
                aria-label={t.status}
                className="min-h-[44px] rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm text-[var(--ink)]"
                onChange={(e) => { setStatus(e.target.value); setPage(1); setOpenId(null); }}
              >
                <option value="">{t.all}</option>
                <option value="outstanding">{t.pDashOutstanding}</option>
                {STATUSES.map((s) => (
                  <option key={s} value={s}><StatusText code={s} /></option>
                ))}
              </select>
            </label>
          }
        >
          {list.loading && !list.data ? (
            <Skeleton lines={4} />
          ) : list.error && !list.data ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : (list.data?.items.length ?? 0) === 0 ? (
            <Empty>{t.pInvEmpty}</Empty>
          ) : (
            <>
              {list.error ? <div className="mb-2"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
              <ul className="flex flex-col gap-2">
                {(list.data?.items ?? []).map((inv) => {
                  const open = openId === inv.invoiceId;
                  return (
                    <li key={inv.invoiceId} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
                      <div className="p-3">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <div className="min-w-0">
                            <p className="flex flex-wrap items-center gap-2">
                              <span className="tnum break-all text-sm font-bold">{inv.invoiceNumber}</span>
                              <Pill tone={statusTone(inv.status)}><StatusText code={inv.status} /></Pill>
                            </p>
                            <p className="mt-1 flex flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                              <Link to={`/portal/cases/${inv.caseId}`} className="inline-flex min-h-[32px] items-center font-semibold text-[var(--accent-ink)] underline underline-offset-4">
                                {t.pInvCase}: {inv.caseNumber}
                              </Link>
                              {inv.issuedAtUtc ? <span>{t.pInvIssued}: {formatDate(inv.issuedAtUtc, lang)}</span> : null}
                              {inv.dueDate ? <span>{t.pInvDue}: {formatDate(inv.dueDate, lang)}</span> : null}
                            </p>
                          </div>
                          <div className="text-end">
                            <p className="tnum text-base font-bold">{formatMoney(inv.total, inv.currency, lang)}</p>
                            <p className="tnum text-xs st-mute">{t.pInvBalance}: {formatMoney(inv.balance, inv.currency, lang)}</p>
                          </div>
                        </div>
                        <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] pt-2">
                          <span className="tnum text-xs st-mute">{t.pInvPaid}: {formatMoney(inv.paidAmount, inv.currency, lang)}</span>
                          <button
                            type="button"
                            aria-expanded={open}
                            className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm font-semibold"
                            onClick={() => setOpenId(open ? null : inv.invoiceId)}
                          >
                            {open ? <ChevronUp aria-hidden className="h-4 w-4" /> : <ChevronDown aria-hidden className="h-4 w-4" />}
                            {open ? t.pInvHideDetails : t.pInvViewDetails}
                          </button>
                        </div>
                      </div>
                      {open ? (
                        <div className="border-t border-[var(--border)] bg-[var(--surface-tint)] p-3">
                          {detail.loading && !detail.data ? (
                            <Skeleton lines={3} />
                          ) : detail.error && !detail.data ? (
                            <ErrorBox error={detail.error} onRetry={detail.refresh} />
                          ) : detail.data ? (
                            <div className="flex flex-col gap-3">
                              <div>
                                <h3 className="text-xs font-semibold st-mute">{t.pInvLines}</h3>
                                <ul className="mt-1.5 flex flex-col gap-1.5">
                                  {detail.data.lines.map((l) => (
                                    <li key={l.invoiceLineId} className="flex flex-wrap justify-between gap-2 text-sm">
                                      <span className="min-w-0 flex-1 break-words">{l.description} <span className="tnum st-mute">× {l.quantity}</span></span>
                                      <span className="tnum shrink-0 font-semibold">{formatMoney(l.lineTotal, detail.data!.currency, lang)}</span>
                                    </li>
                                  ))}
                                </ul>
                              </div>
                              <dl className="grid grid-cols-2 gap-x-3 gap-y-1 border-t border-[var(--border)] pt-2 text-xs sm:grid-cols-4">
                                <div><dt className="st-mute">{t.pInvTotal}</dt><dd className="tnum font-semibold">{formatMoney(detail.data.total, detail.data.currency, lang)}</dd></div>
                                <div><dt className="st-mute">{t.pInvPaid}</dt><dd className="tnum font-semibold">{formatMoney(detail.data.paidAmount, detail.data.currency, lang)}</dd></div>
                                <div><dt className="st-mute">{t.pInvBalance}</dt><dd className="tnum font-semibold">{formatMoney(detail.data.balance, detail.data.currency, lang)}</dd></div>
                                <div><dt className="st-mute">{t.pInvIssued}</dt><dd className="tnum font-semibold">{detail.data.issuedAtUtc ? formatDate(detail.data.issuedAtUtc, lang) : '-'}</dd></div>
                              </dl>
                              <div>
                                <h3 className="text-xs font-semibold st-mute">{t.pInvPayments}</h3>
                                {detail.data.payments.length === 0 ? (
                                  <p className="mt-1 text-xs st-mute">{t.pInvNoPayments}</p>
                                ) : (
                                  <ul className="mt-1.5 flex flex-col gap-1.5">
                                    {detail.data.payments.map((pay) => (
                                      <li key={pay.paymentId} className="flex flex-wrap items-baseline justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
                                        <span className="tnum font-semibold">{formatMoney(pay.amount, pay.currency, lang)}</span>
                                        <span className="flex flex-wrap gap-x-2 gap-y-0.5 st-mute">
                                          {pay.method ? <span>{t.pInvMethod}: {pay.method}</span> : null}
                                          {pay.reference ? <span>{t.pInvReference}: {pay.reference}</span> : null}
                                          <span className="tnum">{formatDateTime(pay.createdAtUtc, lang)}</span>
                                        </span>
                                      </li>
                                    ))}
                                  </ul>
                                )}
                              </div>
                            </div>
                          ) : null}
                        </div>
                      ) : null}
                    </li>
                  );
                })}
              </ul>
              {pages > 1 ? (
                <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
                  <button
                    type="button"
                    disabled={page <= 1}
                    className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-40"
                    onClick={() => { setPage((p) => Math.max(1, p - 1)); setOpenId(null); }}
                  >
                    {t.prevPage}
                  </button>
                  <span className="tnum text-xs st-mute">{page} / {pages}</span>
                  <button
                    type="button"
                    disabled={page >= pages}
                    className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-semibold disabled:opacity-40"
                    onClick={() => { setPage((p) => Math.min(pages, p + 1)); setOpenId(null); }}
                  >
                    {t.nextPage}
                  </button>
                </div>
              ) : null}
            </>
          )}
        </Section>
      </div>
    </Page>
  );
}
