import { useState } from 'react';
import type { ReactNode } from 'react';
import { useLang } from '../../i18n/lang';
import { ErrorBox, Section, Skeleton } from '../ui';
import { useApi } from '../useApi';
import type {
  ClinicProfitabilityRow, CostTrends, EstimationAccuracy, PricingIntelligence, ProductProfitabilityRow,
  ProfitabilityOverview, ReportPayload, ReworkAnalytics, VarianceAnalytics, WorkcenterProfitabilityRow,
} from './types';
import { Badge, ScopeTable, TD, TH, alertLabel, dateText, label, money, num, pct, toneFor } from './shared';

type Sub = 'overview' | 'profit' | 'variance' | 'trends' | 'rework' | 'accuracy' | 'pricing';
const SUBS: [Sub, string][] = [
  ['overview', 'costing_an_overview'], ['profit', 'costing_an_profit'], ['variance', 'costing_an_variance'],
  ['trends', 'costing_an_trends'], ['rework', 'costing_an_rework'], ['accuracy', 'costing_an_accuracy'], ['pricing', 'costing_an_pricing'],
];

export function CostingAnalyticsPanel({ orgId, can, onOpen }: { orgId: string; can: (p: string) => boolean; onOpen: (caseId: string) => void }) {
  const { t } = useLang();
  const [sub, setSub] = useState<Sub>('overview');
  const analytics = can('costing.analytics');
  const profit = can('costing.profitability.read');
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <div className="min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.costing_an_title} className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
          {SUBS.map(([key, keyLabel]) => (
            <button key={key} type="button" role="tab" aria-selected={sub === key} onClick={() => setSub(key)}
              className={`inline-flex min-h-[44px] items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${sub === key ? 'bg-[var(--accent)] text-[var(--on-accent)]' : 'hover:bg-[var(--bg)]'}`}>
              {(t as unknown as Record<string, string>)[keyLabel]}
            </button>
          ))}
        </div>
      </div>
      {sub === 'overview' ? (profit ? <ProfitOverview orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'profit' ? (profit ? <ProfitabilityReports orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'variance' ? (analytics ? <VarianceReport orgId={orgId} onOpen={onOpen} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'trends' ? (analytics ? <TrendsReport orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'rework' ? (analytics ? <ReworkReport orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'accuracy' ? (analytics ? <AccuracyReport orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
      {sub === 'pricing' ? (profit ? <PricingReport orgId={orgId} /> : <p className="text-sm st-mute">{t.costing_forbidden}</p>) : null}
    </div>
  );
}

function Defs({ items, title }: { items: string[]; title: string }) {
  if (items.length === 0) return null;
  return (
    <Section title={title}>
      <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{items.map((x, i) => <li key={i} className="break-words">{x}</li>)}</ul>
    </Section>
  );
}

function ProfitOverview({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const r = useApi<ProfitabilityOverview>(`/orgs/${orgId}/costing/profitability/overview`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={5} />;
  const d = r.data; if (!d) return null;
  const cur = d.reportingCurrency;
  const cards: [string, ReactNode][] = [
    [t.costing_an_totalRevenue, money(d.totalRevenue, cur, lang)], [t.costing_an_totalCost, money(d.totalFinalizedCost, cur, lang)],
    [t.costing_prof_grossProfit, money(d.grossProfit, cur, lang)], [t.costing_an_margin, pct(d.grossMarginPercent, lang)],
    [t.costing_ov_estimated, money(d.totalEstimatedCost, cur, lang)], [t.costing_ws_verified, money(d.totalVerifiedActualCost, cur, lang)],
    [t.costing_ov_wip, money(d.wipCost, cur, lang)], [t.costing_an_invoiced, money(d.totalInvoiced, cur, lang)],
    [t.costing_an_paid, money(d.totalPaid, cur, lang)], [t.costing_an_outstanding, money(d.totalOutstanding, cur, lang)],
    [t.costing_an_loss, d.lossMakingJobs], [t.costing_an_below, d.belowTargetJobs], [t.costing_an_unavailable, d.jobsWithUnavailableMargin],
    [t.costing_an_reworkCost, money(d.reworkCost, cur, lang)],
  ];
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_overview} hint={`${label(t, 'basis', d.revenueBasis)} · ${t.costing_ws_reporting}: ${cur}`}>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {cards.map(([k, v]) => <div key={k} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs break-words st-mute">{k}</div><div className="mt-1 break-words font-bold tnum">{v}</div></div>)}
        </div>
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}

function ProfitabilityReports({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const clinic = useApi<ReportPayload<ClinicProfitabilityRow>>(`/orgs/${orgId}/costing/profitability/by-clinic`);
  const product = useApi<ReportPayload<ProductProfitabilityRow>>(`/orgs/${orgId}/costing/profitability/by-product`);
  const wc = useApi<ReportPayload<WorkcenterProfitabilityRow>>(`/orgs/${orgId}/costing/profitability/by-work-center`);
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.costing_an_clinic}>
        {clinic.error && !clinic.data ? <ErrorBox error={clinic.error} onRetry={clinic.refresh} /> : null}
        {clinic.loading && !clinic.data ? <Skeleton lines={3} /> : null}
        {clinic.data && clinic.data.rows.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : null}
        {clinic.data && clinic.data.rows.length > 0 ? (
          <ScopeTable label={t.costing_an_clinic}><thead><tr><th className={TH}>{t.costing_an_clinicName}</th><th className={TH}>{t.costing_an_cases}</th><th className={TH}>{t.costing_an_totalRevenue}</th><th className={TH}>{t.costing_an_totalCost}</th><th className={TH}>{t.costing_prof_grossProfit}</th><th className={TH}>{t.costing_an_margin}</th><th className={TH}>{t.costing_an_reworkCost}</th><th className={TH}>{t.costing_an_paid}</th><th className={TH}>{t.costing_an_outstanding}</th></tr></thead>
            <tbody>{clinic.data.rows.map((r) => (
              <tr key={r.clinicId}><td className={TD}>{r.clinicName}</td><td className={`${TD} tnum`}>{r.casesCount}</td><td className={`${TD} tnum`}>{money(r.revenue, clinic.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.comparableCost, clinic.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.grossProfit, clinic.data!.reportingCurrency, lang)}</td><td className={TD}><Badge tone={toneFor(r.marginCategory)}>{pct(r.grossMarginPercent, lang)}</Badge></td><td className={`${TD} tnum`}>{money(r.reworkCost, clinic.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.paidAmount, clinic.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.outstandingAmount, clinic.data!.reportingCurrency, lang)}</td></tr>
            ))}</tbody>
          </ScopeTable>
        ) : null}
      </Section>
      <Section title={t.costing_an_product}>
        {product.error && !product.data ? <ErrorBox error={product.error} onRetry={product.refresh} /> : null}
        {product.loading && !product.data ? <Skeleton lines={3} /> : null}
        {product.data && product.data.rows.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : null}
        {product.data && product.data.rows.length > 0 ? (
          <ScopeTable label={t.costing_an_product}><thead><tr><th className={TH}>{t.costing_an_productName}</th><th className={TH}>{t.costing_an_category}</th><th className={TH}>{t.costing_an_cases}</th><th className={TH}>{t.costing_an_totalRevenue}</th><th className={TH}>{t.costing_an_actualCost}</th><th className={TH}>{t.costing_an_margin}</th><th className={TH}>{t.costing_an_variancePct}</th><th className={TH}>{t.costing_an_reworkCost}</th></tr></thead>
            <tbody>{product.data.rows.map((r) => (
              <tr key={r.productCode}><td className={TD}>{r.productName}<div className="font-mono text-[0.65rem] st-mute">{r.productCode}</div></td><td className={TD}>{r.productCategory}</td><td className={`${TD} tnum`}>{r.casesCount}</td><td className={`${TD} tnum`}>{money(r.revenue, product.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.actualCost, product.data!.reportingCurrency, lang)}</td><td className={TD}><Badge tone={toneFor(r.marginCategory)}>{pct(r.grossMarginPercent, lang)}</Badge></td><td className={`${TD} tnum`}>{pct(r.costVariancePercent, lang)}</td><td className={`${TD} tnum`}>{money(r.reworkCost, product.data!.reportingCurrency, lang)}</td></tr>
            ))}</tbody>
          </ScopeTable>
        ) : null}
      </Section>
      <Section title={t.costing_an_workcenter}>
        {wc.error && !wc.data ? <ErrorBox error={wc.error} onRetry={wc.refresh} /> : null}
        {wc.loading && !wc.data ? <Skeleton lines={3} /> : null}
        {wc.data && wc.data.rows.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : null}
        {wc.data && wc.data.rows.length > 0 ? (
          <ScopeTable label={t.costing_an_workcenter}><thead><tr><th className={TH}>{t.costing_an_workcenterName}</th><th className={TH}>{t.costing_an_cases}</th><th className={TH}>{t.costing_an_laborCost}</th><th className={TH}>{t.costing_an_equipCost}</th><th className={TH}>{t.costing_an_materialCost}</th><th className={TH}>{t.costing_an_directCost}</th><th className={TH}>{t.costing_an_laborHours}</th><th className={TH}>{t.costing_an_machineHours}</th><th className={TH}>{t.costing_an_reworkCost}</th></tr></thead>
            <tbody>{wc.data.rows.map((r) => (
              <tr key={r.workcenterId ?? r.workcenterName}><td className={TD}>{r.workcenterName}</td><td className={`${TD} tnum`}>{r.casesCount}</td><td className={`${TD} tnum`}>{money(r.laborCost, wc.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.equipmentCost, wc.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.materialAndReworkCost, wc.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(r.directCost, wc.data!.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{num(r.laborHours, lang)}</td><td className={`${TD} tnum`}>{num(r.machineHours, lang)}</td><td className={`${TD} tnum`}>{money(r.reworkCost, wc.data!.reportingCurrency, lang)}</td></tr>
            ))}</tbody>
          </ScopeTable>
        ) : null}
      </Section>
      <Defs title={t.costing_an_definitions} items={clinic.data?.definitions ?? []} />
    </div>
  );
}

function VarianceReport({ orgId, onOpen }: { orgId: string; onOpen: (caseId: string) => void }) {
  const { t, lang } = useLang();
  const r = useApi<VarianceAnalytics>(`/orgs/${orgId}/costing/analytics/variance`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={4} />;
  const d = r.data; if (!d) return null;
  const cur = d.reportingCurrency;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_variance}>
        <div className="mb-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_var_estimate}</div><div className="mt-1 font-bold tnum">{money(d.totalEstimatedCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_var_actual}</div><div className="mt-1 font-bold tnum">{money(d.totalActualCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_var_absolute}</div><div className="mt-1 font-bold tnum">{money(d.totalVariance, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_var_percent}</div><div className="mt-1 font-bold tnum">{pct(d.totalVariancePercent, lang)}</div></div>
        </div>
        <div className="flex flex-wrap gap-2">
          {Object.entries(d.byOutcome).map(([k, v]) => <Badge key={k} tone={toneFor(k)}>{label(t, 'var', k)}: {v}</Badge>)}
        </div>
      </Section>
      <Section title={t.costing_var_breakdown}>
        {d.byCategory.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ScopeTable label={t.costing_var_breakdown}><thead><tr><th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_var_estimate}</th><th className={TH}>{t.costing_var_actual}</th><th className={TH}>{t.costing_var_absolute}</th><th className={TH}>{t.costing_var_percent}</th></tr></thead>
            <tbody>{d.byCategory.map((c) => (
              <tr key={c.categoryCode}><td className={TD}>{c.categoryName} <span className="font-mono text-[0.65rem] st-mute">{c.categoryCode}</span></td><td className={`${TD} tnum`}>{money(c.estimatedCost, cur, lang)}</td><td className={`${TD} tnum`}>{money(c.actualCost, cur, lang)}</td><td className={`${TD} tnum`}>{money(c.variance, cur, lang)}</td><td className={`${TD} tnum`}>{pct(c.variancePercent, lang)}</td></tr>
            ))}</tbody>
          </ScopeTable>
        )}
      </Section>
      <Section title={t.costing_ov_highVarTitle}>
        {d.worstOverruns.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ul className="flex flex-col gap-2">
            {d.worstOverruns.map((j) => (
              <li key={j.caseId}>
                <button type="button" onClick={() => onOpen(j.caseId)} className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                  <div className="flex flex-wrap items-center justify-between gap-2"><span className="text-sm font-semibold">{j.caseNumber}</span><Badge tone={toneFor(j.outcome)}>{label(t, 'var', j.outcome)} · {pct(j.percentageVariance, lang)}</Badge></div>
                  <div className="mt-1 text-xs st-mute">{money(j.estimatedCost, cur, lang)} → {money(j.actualCost, cur, lang)}</div>
                  {j.drivers.length > 0 ? <div className="mt-1 break-words text-xs st-mute">{j.drivers[0]}</div> : null}
                </button>
              </li>
            ))}
          </ul>
        )}
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}

function TrendsReport({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const r = useApi<CostTrends>(`/orgs/${orgId}/costing/analytics/cost-trends`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={4} />;
  const d = r.data; if (!d) return null;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_trends}>
        {d.points.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ScopeTable label={t.costing_an_trends}><thead><tr><th className={TH}>{t.costing_an_period}</th><th className={TH}>{t.costing_an_jobs}</th><th className={TH}>{t.costing_var_estimate}</th><th className={TH}>{t.costing_var_actual}</th><th className={TH}>{t.costing_dir_finalized}</th><th className={TH}>{t.costing_an_totalRevenue}</th><th className={TH}>{t.costing_an_margin}</th><th className={TH}>{t.costing_an_reworkCost}</th></tr></thead>
            <tbody>{d.points.map((p) => (
              <tr key={p.period}><td className={TD}>{p.period}</td><td className={`${TD} tnum`}>{p.jobsCount}</td><td className={`${TD} tnum`}>{money(p.estimatedCost, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(p.actualCost, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(p.finalizedCost, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(p.revenue, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{pct(p.grossMarginPercent, lang)}</td><td className={`${TD} tnum`}>{money(p.reworkCost, d.reportingCurrency, lang)}</td></tr>
            ))}</tbody>
          </ScopeTable>
        )}
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}

function ReworkReport({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const r = useApi<ReworkAnalytics>(`/orgs/${orgId}/costing/analytics/rework-cost`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={4} />;
  const d = r.data; if (!d) return null;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_rework}>
        <div className="mb-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_reworkCost}</div><div className="mt-1 font-bold tnum">{money(d.totalReworkCost, d.reportingCurrency, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_scrap}</div><div className="mt-1 font-bold tnum">{money(d.totalScrapCost, d.reportingCurrency, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_reworkShare}</div><div className="mt-1 font-bold tnum">{pct(d.reworkSharePercent, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_ws_verified}</div><div className="mt-1 font-bold tnum">{money(d.totalVerifiedActualCost, d.reportingCurrency, lang)}</div></div>
        </div>
        {d.rows.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ScopeTable label={t.costing_an_rework}><thead><tr><th className={TH}>{t.costing_case}</th><th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_est_desc}</th><th className={TH}>{t.costing_entries_amount}</th><th className={TH}>{t.costing_entries_source}</th></tr></thead>
            <tbody>{d.rows.map((x, i) => (
              <tr key={`${x.sourceModule}-${i}`}><td className={TD}>{x.caseNumber ?? '—'}</td><td className={TD}>{x.categoryCode}{x.isScrap ? <Badge tone="warn"> scrap</Badge> : null}</td><td className={TD}>{x.description}<div className="text-xs st-mute">{dateText(x.recordedAtUtc, lang)} · NCR {x.nonconformanceId?.slice(0, 8) ?? '—'} · CAPA {x.capaActionId?.slice(0, 8) ?? '—'}</div></td><td className={`${TD} tnum`}>{money(x.amount, x.currency, lang)}</td><td className={TD}>{x.sourceModule}</td></tr>
            ))}</tbody>
          </ScopeTable>
        )}
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}

function AccuracyReport({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const r = useApi<EstimationAccuracy>(`/orgs/${orgId}/costing/analytics/estimation-accuracy`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={4} />;
  const d = r.data; if (!d) return null;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_accuracy}>
        <div className="mb-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_comparable}</div><div className="mt-1 font-bold tnum">{d.comparableJobs}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_avgVar}</div><div className="mt-1 font-bold tnum">{pct(d.averageVariancePercent, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_avgAbsVar}</div><div className="mt-1 font-bold tnum">{pct(d.averageAbsoluteVariancePercent, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3"><div className="text-xs st-mute">{t.costing_an_within} / {t.costing_an_outside}</div><div className="mt-1 font-bold tnum">{d.withinToleranceCount} / {d.outsideToleranceCount}</div></div>
        </div>
        {d.byProduct.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ScopeTable label={t.costing_an_accuracy}><thead><tr><th className={TH}>{t.costing_an_productName}</th><th className={TH}>{t.costing_an_comparable}</th><th className={TH}>{t.costing_an_avgVar}</th><th className={TH}>{t.costing_an_avgAbsVar}</th><th className={TH}>{t.costing_an_within}</th></tr></thead>
            <tbody>{d.byProduct.map((x) => (
              <tr key={x.productCode}><td className={TD}>{x.productName} <span className="font-mono text-[0.65rem] st-mute">{x.productCode}</span></td><td className={`${TD} tnum`}>{x.comparableJobs}</td><td className={`${TD} tnum`}>{pct(x.averageVariancePercent, lang)}</td><td className={`${TD} tnum`}>{pct(x.averageAbsoluteVariancePercent, lang)}</td><td className={`${TD} tnum`}>{x.withinTolerance}</td></tr>
            ))}</tbody>
          </ScopeTable>
        )}
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}

function PricingReport({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const r = useApi<PricingIntelligence>(`/orgs/${orgId}/costing/pricing-intelligence`);
  if (r.error && !r.data) return <ErrorBox error={r.error} onRetry={r.refresh} />;
  if (r.loading && !r.data) return <Skeleton lines={4} />;
  const d = r.data; if (!d) return null;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.costing_an_pricing}>
        {d.products.length === 0 ? <p className="text-sm st-mute">{t.costing_an_empty}</p> : (
          <ScopeTable label={t.costing_an_pricing}><thead><tr><th className={TH}>{t.costing_an_productName}</th><th className={TH}>{t.costing_an_cases}</th><th className={TH}>{t.costing_est_total}</th><th className={TH}>{t.costing_an_actualCost}</th><th className={TH}>{t.costing_an_variancePct}</th><th className={TH}>{t.costing_an_price}</th><th className={TH}>{t.costing_an_indicative}</th><th className={TH}>{t.costing_an_historicalMargin}</th><th className={TH}>{t.costing_an_alerts}</th></tr></thead>
            <tbody>{d.products.map((p) => (
              <tr key={p.productCode}><td className={TD}>{p.productName}<div className="font-mono text-[0.65rem] st-mute">{p.productCode} · {p.productCategory}</div></td><td className={`${TD} tnum`}>{p.casesWithEstimate}</td><td className={`${TD} tnum`}>{money(p.averageEstimatedCost, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(p.averageActualCost, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{pct(p.costVariationPercent, lang)}</td><td className={`${TD} tnum`}>{money(p.currentSellingPrice, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{money(p.indicativePriceAtTargetMargin, d.reportingCurrency, lang)}</td><td className={`${TD} tnum`}>{pct(p.actualHistoricalMarginPercent, lang)}</td><td className={TD}><div className="flex max-w-[18rem] flex-wrap gap-1">{p.alerts.map((a) => <Badge key={a} tone="warn">{alertLabel(t, a)}</Badge>)}</div></td></tr>
            ))}</tbody>
          </ScopeTable>
        )}
      </Section>
      <Defs title={t.costing_an_definitions} items={d.definitions} />
    </div>
  );
}
