// Owner/CEO executive view: attention, delivery, money at risk and capacity.
// Every figure comes from an existing read-only endpoint. A number the caller
// cannot read (403) or the server could not answer renders as an em dash with
// the missing scope named — never as zero and never as a fabricated estimate.

import { useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime, formatMoney } from '../i18n/format';
import {
  ErrorBox,
  Page,
  Pill,
  SecondaryButton,
  Section,
  StatusText,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { api, ApiError } from '../api/client';

interface ControlMetric {
  key: string;
  label: string;
  value: number;
  unit: string;
  basis: string;
  window: string;
  availability: string;
  limitation?: string | null;
  drilldown: string;
}

interface ControlOverview {
  scope: { orgId: string; branchId?: string | null; businessDate: string };
  dueSoonDays: number;
  periodDays: number;
  metrics: ControlMetric[];
  generatedAtUtc: string;
  definitionVersion: string;
  timeZone: string;
}

interface CustomerSuccessOverview {
  from: string;
  to: string;
  windowDays: number;
  orders: {
    submitted: number;
    accepted: number;
    completed: number;
    delivered: number;
    rejected: number;
    cancelled: number;
    awaitingAcceptance: number;
    revised: number;
  };
  quality: {
    reworkTasks: number;
    completedCasesInWindow: number;
    onTimeCompletionPercent?: number | null;
    onTimeCompletionSamples: number;
    onTimeDeliveryPercent?: number | null;
    onTimeDeliverySamples: number;
    missingDueDateExcluded: number;
    note?: string | null;
  };
  delays: {
    currentlyOverdue: number;
    completedLate: number;
    deliveredLate: number;
    averageLatenessDays?: number | null;
    latenessSamples: number;
    activeDelayClinics: number;
  };
  dataQuality: { computedAtUtc: string; metricVersion: number };
}

interface InvoiceBucket {
  status: string;
  count: number;
}

interface CurrencyOutstanding {
  currency: string;
  outstanding: number;
  overdue: number;
}

interface FinanceSummary {
  byStatus: InvoiceBucket[];
  outstanding: CurrencyOutstanding[];
  truncated: boolean;
  note: string;
}

interface Workcell {
  workcellId: string;
  name: string;
  isActive: boolean;
}

interface AutomationDefinition {
  automationId: string;
  name: string;
  activation: string;
  publishedVersionId?: string | null;
}

interface AutomationExecution {
  executionId: string;
  status: string;
  startedAtUtc: string;
  completedAtUtc?: string | null;
}

interface AutomationFailureState {
  loading: boolean;
  count: number | null;
  failingIds: string[];
  denied: boolean;
}

function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

function isoDate(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function windowStart(days: number): string {
  const start = new Date();
  start.setDate(start.getDate() - (days - 1));
  return isoDate(start);
}

function controlMetric(data: ControlOverview | null, key: string): number | null {
  const metric = data?.metrics.find((item) => item.key === key);
  if (!metric || metric.availability !== 'available') return null;
  return metric.value;
}

type KpiTone = 'ok' | 'warn' | 'err' | 'info' | 'mute';

const KPI_COLOR: Record<KpiTone, string> = {
  ok: 'var(--ok)',
  warn: 'var(--warn)',
  err: 'var(--err)',
  info: 'var(--accent)',
  mute: 'var(--ink-3)',
};

function countTone(value: number | null): KpiTone {
  if (value === null) return 'mute';
  return value > 0 ? 'warn' : 'ok';
}

/** A single linked KPI. `value === null` is the only unavailable state: a real
 * zero is rendered as 0, never confused with "could not read". */
function KpiTile({
  label,
  value,
  unit,
  hint,
  missingHint,
  to,
  tone = 'info',
  loading = false,
}: {
  label: ReactNode;
  value: ReactNode | null;
  unit?: ReactNode;
  hint?: ReactNode;
  missingHint?: ReactNode;
  to: string;
  tone?: KpiTone;
  loading?: boolean;
}) {
  const { lang } = useLang();
  const missing = value === null || value === undefined;
  const shown = typeof value === 'number' ? formatCount(value, lang) : value;
  const shownHint = missing ? missingHint : hint;
  return (
    <Link
      to={to}
      aria-busy={loading || undefined}
      className="group relative flex min-h-[44px] min-w-0 flex-col overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 ps-4 shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] motion-safe:hover:-translate-y-0.5"
    >
      <span aria-hidden className="absolute inset-y-0 start-0 w-1" style={{ background: KPI_COLOR[tone] }} />
      <span className="flex items-start justify-between gap-2">
        <span className="min-w-0 text-[0.68rem] font-semibold st-faint">{label}</span>
        <span
          aria-hidden
          className="shrink-0 text-[var(--ink-3)] opacity-0 transition-opacity duration-200 group-hover:opacity-100 group-focus-visible:opacity-100 rtl:rotate-180"
        >
          →
        </span>
      </span>
      {loading ? (
        <span
          aria-hidden
          className="mt-1.5 block h-7 w-20 rounded-[var(--r-sm)] bg-[var(--bg-deep)] motion-safe:animate-pulse"
        />
      ) : (
        <span className="tnum mt-1.5 block truncate font-display text-2xl font-bold leading-none" dir="ltr">
          {missing ? '-' : shown}
          {!missing && unit ? <span className="ms-1 text-xs font-medium st-mute">{unit}</span> : null}
        </span>
      )}
      {!loading && shownHint ? (
        <span className="mt-1.5 block break-words text-[0.7rem] leading-snug st-faint">{shownHint}</span>
      ) : null}
    </Link>
  );
}

/**
 * Failed automation count: the automations list is one real read; each
 * published automation's execution history is another. Only Failed runs in
 * the last seven days count. If any history read fails the whole figure is
 * unavailable (never a partial count presented as complete).
 */
function useFailedAutomations(orgId: string | undefined) {
  const list = useApi<AutomationDefinition[]>(orgId ? `/orgs/${orgId}/automations` : null);
  const [failure, setFailure] = useState<AutomationFailureState>({
    loading: true,
    count: null,
    failingIds: [],
    denied: false,
  });

  const automations = list.data;
  useEffect(() => {
    if (!orgId) return;
    if (!automations) {
      if (list.error) {
        setFailure({
          loading: false,
          count: null,
          failingIds: [],
          denied: isForbidden(list.error),
        });
      } else {
        setFailure({ loading: true, count: null, failingIds: [], denied: false });
      }
      return;
    }

    const published = automations.filter((automation) => automation.publishedVersionId);
    let cancelled = false;
    setFailure({ loading: true, count: null, failingIds: [], denied: false });
    if (published.length === 0) {
      setFailure({ loading: false, count: 0, failingIds: [], denied: false });
      return;
    }

    const since = Date.now() - 7 * 24 * 60 * 60 * 1000;
    void Promise.allSettled(
      published.map((automation) =>
        api<AutomationExecution[]>(`/orgs/${orgId}/automations/${automation.automationId}/executions`),
      ),
    ).then((results) => {
      if (cancelled) return;
      const rejected = results.find((result) => result.status === 'rejected');
      if (rejected) {
        setFailure({
          loading: false,
          count: null,
          failingIds: [],
          denied: isForbidden(rejected.reason),
        });
        return;
      }
      const failingIds: string[] = [];
      results.forEach((result, index) => {
        if (result.status !== 'fulfilled') return;
        const hasFailure = result.value.some((execution) => {
          if (execution.status !== 'Failed') return false;
          const finishedAt = Date.parse(execution.completedAtUtc ?? execution.startedAtUtc);
          return Number.isFinite(finishedAt) && finishedAt >= since;
        });
        if (hasFailure) failingIds.push(published[index].automationId);
      });
      setFailure({ loading: false, count: failingIds.length, failingIds, denied: false });
    });

    return () => {
      cancelled = true;
    };
  }, [orgId, automations, list.error]);

  return { list, failure, refresh: list.refresh };
}

export function ExecutivePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const org = orgId ?? '';
  const [period] = useState(() => ({ from: windowStart(30), to: isoDate(new Date()) }));

  const control = useApi<ControlOverview>(
    orgId ? `/orgs/${orgId}/production-control/overview?days=30&dueSoonDays=3` : null,
  );
  const customerSuccess = useApi<CustomerSuccessOverview>(
    orgId
      ? `/orgs/${orgId}/analytics/customer-success/overview?from=${period.from}&to=${period.to}`
      : null,
  );
  const finance = useApi<FinanceSummary>(orgId ? `/orgs/${orgId}/analytics/finance/summary` : null);
  const workcells = useApi<Workcell[]>(orgId ? `/orgs/${orgId}/enterprise/workcells?isActive=true` : null);
  const automation = useFailedAutomations(orgId);

  const controlForbidden = isForbidden(control.error);
  const successForbidden = isForbidden(customerSuccess.error);
  const financeForbidden = isForbidden(finance.error);
  const workcellsForbidden = isForbidden(workcells.error);

  const activeWorkcells = workcells.data ? workcells.data.filter((workcell) => workcell.isActive).length : null;
  const overdueWork = controlMetric(control.data, 'work.overdue');
  const blockedWork = controlMetric(control.data, 'work.blocked');
  const activeHolds = controlMetric(control.data, 'quality.active-holds');
  const openWork = controlMetric(control.data, 'work.open');
  const waitingWork = controlMetric(control.data, 'work.waiting');

  const issuedInvoices = finance.data?.byStatus.find((bucket) => bucket.status === 'Issued')?.count ?? null;
  const partialInvoices =
    finance.data?.byStatus.find((bucket) => bucket.status === 'PartiallyPaid')?.count ?? null;
  const openInvoices =
    issuedInvoices !== null && partialInvoices !== null ? issuedInvoices + partialInvoices : null;

  const onTimePercent = customerSuccess.data?.quality.onTimeDeliveryPercent;
  const onTimeValue =
    onTimePercent === null || onTimePercent === undefined
      ? null
      : formatCount(Math.round(onTimePercent), lang);
  const onTimeSamples = customerSuccess.data?.quality.onTimeDeliverySamples;

  function denied(scope: string): ReactNode {
    return (
      <>
        {t.ctNoAccess} <span className="tnum" dir="ltr">{scope}</span>
      </>
    );
  }

  function refreshAll() {
    control.refresh();
    customerSuccess.refresh();
    finance.refresh();
    workcells.refresh();
    automation.refresh();
  }

  return (
    <Page
      title={t.an_executive}
      eyebrow={t.navGroupWorkspace}
      description={t.reportsHint}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          {control.data ? (
            <span className="text-xs st-mute">
              {t.ctUpdated}:{' '}
              <span className="tnum" dir="ltr">{formatDateTime(control.data.generatedAtUtc, lang)}</span>
            </span>
          ) : null}
          <SecondaryButton
            type="button"
            onClick={refreshAll}
            disabled={
              control.loading ||
              customerSuccess.loading ||
              finance.loading ||
              workcells.loading ||
              automation.failure.loading
            }
          >
            {t.ctRefresh}
          </SecondaryButton>
        </div>
      }
    >
      <div className="flex flex-col gap-4">
        <Section title={t.attention} hint={t.attentionHint}>
          {control.error && !controlForbidden ? (
            <div className="mb-2"><ErrorBox error={control.error} onRetry={control.refresh} /></div>
          ) : null}
          {automation.list.error && !isForbidden(automation.list.error) ? (
            <div className="mb-2"><ErrorBox error={automation.list.error} onRetry={automation.refresh} /></div>
          ) : null}
          <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
            <KpiTile
              label={t.ctM_work_overdue}
              value={overdueWork}
              tone={countTone(overdueWork)}
              loading={control.loading && !control.data}
              hint={t.ctD_work_overdue}
              missingHint={controlForbidden ? denied('tasks.read + cases.read') : t.ctPartial}
              to={`/org/${org}/control-tower`}
            />
            <KpiTile
              label={t.ctM_work_blocked}
              value={blockedWork}
              tone={countTone(blockedWork)}
              loading={control.loading && !control.data}
              hint={t.ctD_work_blocked}
              missingHint={controlForbidden ? denied('tasks.read + cases.read') : t.ctPartial}
              to={`/org/${org}/control-tower`}
            />
            <KpiTile
              label={t.ctM_quality_active_holds}
              value={activeHolds}
              tone={countTone(activeHolds)}
              loading={control.loading && !control.data}
              hint={t.ctBlockersHint}
              missingHint={controlForbidden ? denied('tasks.read + cases.read') : t.ctPartial}
              to={`/org/${org}/quality-center?tab=holds`}
            />
            <KpiTile
              label={t.automations}
              value={automation.failure.count}
              tone={countTone(automation.failure.count)}
              loading={automation.failure.loading}
              hint={<><StatusText code="Failed" /> · {t.ctDays7}</>}
              missingHint={automation.failure.denied ? denied('automation.read') : t.ctPartial}
              to={
                automation.failure.failingIds.length === 1
                  ? `/org/${org}/automations/${automation.failure.failingIds[0]}`
                  : `/org/${org}/automations`
              }
            />
          </div>
          {overdueWork === 0 && blockedWork === 0 && activeHolds === 0 && automation.failure.count === 0 ? (
            <p className="mt-2 text-sm st-mute">{t.ctNoAttention}</p>
          ) : null}
        </Section>

        <Section
          title={t.an_throughput}
          hint={t.an_window30}
          action={<Pill tone="info">{t.ctDays30}</Pill>}
        >
          {customerSuccess.error && !successForbidden ? (
            <div className="mb-2"><ErrorBox error={customerSuccess.error} onRetry={customerSuccess.refresh} /></div>
          ) : null}
          <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
            <KpiTile
              label={t.completedCases}
              value={customerSuccess.data?.orders.completed ?? null}
              loading={customerSuccess.loading && !customerSuccess.data}
              hint={t.an_window30}
              missingHint={successForbidden ? denied('customer-success.read') : t.ctPartial}
              to={`/org/${org}/cases?status=Completed`}
            />
            <KpiTile
              label={t.pt_deliveries}
              value={customerSuccess.data?.orders.delivered ?? null}
              loading={customerSuccess.loading && !customerSuccess.data}
              hint={t.an_window30}
              missingHint={successForbidden ? denied('customer-success.read') : t.ctPartial}
              to={`/org/${org}/shipments?status=Delivered`}
            />
            <KpiTile
              label={t.onTimeCount}
              value={onTimeValue}
              unit="%"
              loading={customerSuccess.loading && !customerSuccess.data}
              hint={
                onTimeSamples !== undefined
                  ? <>n=<span className="tnum" dir="ltr">{formatCount(onTimeSamples, lang)}</span> {t.pt_deliveries}</>
                  : undefined
              }
              missingHint={
                successForbidden
                  ? denied('customer-success.read')
                  : onTimeSamples === 0
                    ? t.forecastInsufficientHistory
                    : t.ctPartial
              }
              to={`/org/${org}/customer-success`}
            />
            <KpiTile
              label={t.overdueCases}
              value={customerSuccess.data?.delays.currentlyOverdue ?? null}
              tone={countTone(customerSuccess.data?.delays.currentlyOverdue ?? null)}
              loading={customerSuccess.loading && !customerSuccess.data}
              hint={
                customerSuccess.data
                  ? <>{t.asOf} <span className="tnum">{formatDateOnly(customerSuccess.data.to, lang)}</span></>
                  : undefined
              }
              missingHint={successForbidden ? denied('customer-success.read') : t.ctPartial}
              to={`/org/${org}/queue?due=overdue`}
            />
          </div>
        </Section>

        <Section title={t.finOverview} hint={t.an_financeHint}>
          {finance.error && !financeForbidden ? (
            <div className="mb-2"><ErrorBox error={finance.error} onRetry={finance.refresh} /></div>
          ) : null}
          <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
            <KpiTile
              label={t.invoices}
              value={openInvoices}
              loading={finance.loading && !finance.data}
              hint={<><StatusText code="Issued" /> + <StatusText code="PartiallyPaid" /></>}
              missingHint={financeForbidden && !finance.data ? denied('finance.read') : t.ctPartial}
              to={`/org/${org}/finance#finance-ledger`}
            />
            {financeForbidden && !finance.data ? (
              <KpiTile
                label={t.outstandingTotal}
                value={null}
                missingHint={denied('finance.read')}
                to={`/org/${org}/finance`}
              />
            ) : null}
            {(finance.data?.outstanding ?? []).map((currency) => (
              <KpiTile
                key={currency.currency}
                label={<>{t.outstandingTotal} · <span className="tnum" dir="ltr">{currency.currency}</span></>}
                value={formatMoney(currency.outstanding, currency.currency, lang)}
                tone={currency.overdue > 0 ? 'warn' : 'ok'}
                hint={
                  <>
                    {t.overdueOutstanding}:{' '}
                    <span className="tnum" dir="ltr">{formatMoney(currency.overdue, currency.currency, lang)}</span>
                  </>
                }
                to={`/org/${org}/finance`}
              />
            ))}
          </div>
          {finance.data && finance.data.outstanding.length === 0 ? (
            <p className="mt-2 text-sm st-mute">{t.empty}</p>
          ) : null}
          {finance.data?.truncated ? (
            <p className="mt-2 text-xs st-faint">{t.truncatedWarning}</p>
          ) : null}
        </Section>

        <Section title={t.forecastTargetCapacity} hint={t.forecastLimitNoCapacity}>
          {workcells.error && !workcellsForbidden ? (
            <div className="mb-2"><ErrorBox error={workcells.error} onRetry={workcells.refresh} /></div>
          ) : null}
          <div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
            <KpiTile
              label={t.ex_workcells}
              value={activeWorkcells}
              loading={workcells.loading && !workcells.data}
              hint={activeWorkcells === 0 ? t.forecastWorkcellNone : t.forecastWorkcellBoundary}
              missingHint={workcellsForbidden ? denied('equipment.read') : t.ctPartial}
              to={`/org/${org}/equipment-center?tab=workcells`}
            />
            <KpiTile
              label={t.ctM_work_open}
              value={openWork}
              loading={control.loading && !control.data}
              hint={t.ctD_work_open}
              missingHint={controlForbidden ? denied('tasks.read + cases.read') : t.ctPartial}
              to={`/org/${org}/control-tower`}
            />
            <KpiTile
              label={t.ctM_work_waiting}
              value={waitingWork}
              loading={control.loading && !control.data}
              hint={t.ctD_work_waiting}
              missingHint={controlForbidden ? denied('tasks.read + cases.read') : t.ctPartial}
              to={`/org/${org}/control-tower`}
            />
          </div>
        </Section>

      </div>
    </Page>
  );
}
