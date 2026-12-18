import { useLang } from '../../i18n/lang';
import { ErrorBox, Section, Skeleton } from '../ui';
import { useApi } from '../useApi';
import type { CostingOverview } from './types';
import { Badge, ScopeTable, TD, TH, dateTimeText, label, money, pct, toneFor } from './shared';

export function CostingOverview({ orgId, can, onOpen }: {
  orgId: string; can: (p: string) => boolean; onOpen: (caseId: string) => void;
}) {
  const { t, lang } = useLang();
  const path = can('costing.profitability.read') ? `/orgs/${orgId}/costing/overview` : null;
  const overview = useApi<CostingOverview>(path);
  if (!path) return <Section title={t.costing_tab_overview}><p className="text-sm st-mute">{t.costing_forbidden}</p></Section>;
  if (overview.error && !overview.data) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (overview.loading && !overview.data) return <Skeleton lines={8} />;
  const d = overview.data;
  if (!d) return null;
  const cur = d.reportingCurrency;
  const cards: [string, React.ReactNode, string?][] = [
    [t.costing_ov_activeJobs, d.activeJobs],
    [t.costing_ov_awaitingFinalization, d.jobsAwaitingFinalization],
    [t.costing_ov_finalized, d.finalizedJobs],
    [t.costing_ov_estimated, money(d.totalEstimatedCost, cur, lang)],
    [t.costing_ov_actual, money(d.totalVerifiedActualCost, cur, lang)],
    [t.costing_ov_wip, money(d.wipCost, cur, lang)],
    [t.costing_ov_revenue, money(d.totalRevenue, cur, lang), label(t, 'basis', d.revenueBasis)],
    [t.costing_ov_margin, pct(d.grossMarginPercent, lang), `Target ${pct(d.targetGrossMarginPercent, lang)}`],
    [t.costing_ov_loss, d.lossMakingJobs],
    [t.costing_ov_belowTarget, d.belowTargetJobs],
    [t.costing_ov_unavailable, d.jobsWithUnavailableMargin],
    [t.costing_ov_provisional, d.provisionalEntryCount],
    [t.costing_ov_unconverted, d.unconvertedEntryCount],
    [t.costing_ov_issues, d.openDataIssues],
    [t.costing_ov_rework, money(d.reworkCost, cur, lang)],
    [t.costing_ov_scrap, money(d.scrapCost, cur, lang)],
    [t.costing_ov_variance, d.totalCostVarianceAmount == null ? '—' : money(d.totalCostVarianceAmount, cur, lang), d.totalCostVariancePercent == null ? undefined : pct(d.totalCostVariancePercent, lang)],
  ];
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.costing_tab_overview} hint={dateTimeText(d.generatedAtUtc, lang)}>
        <div className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {cards.map(([title, value, hint], i) => (
            <div key={`${i}-${title}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="text-xs break-words st-mute">{title}</div>
              <div className="mt-1 break-words text-lg font-bold tnum">{value}</div>
              {hint ? <div className="mt-1 break-words text-xs st-faint">{hint}</div> : null}
            </div>
          ))}
        </div>
      </Section>
      <div className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-2">
        <Section title={t.costing_ov_queueTitle}>
          {d.finalizationQueue.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
            <ul className="flex flex-col gap-2">
              {d.finalizationQueue.map((j) => (
                <li key={j.caseId}>
                  <button type="button" onClick={() => onOpen(j.caseId)}
                    className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="break-words text-sm font-semibold">{j.caseNumber} · {j.productName}</span>
                      <Badge tone={toneFor(j.costingStatus)}>{label(t, 'job', j.costingStatus)}</Badge>
                    </div>
                    <div className="mt-1 text-xs st-mute">{j.clinicName} · {money(j.verifiedActualCost, j.reportingCurrency, lang)}</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.costing_ov_lossTitle}>
          {d.lossMakingJobsList.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
            <ul className="flex flex-col gap-2">
              {d.lossMakingJobsList.map((j) => (
                <li key={j.caseId}>
                  <button type="button" onClick={() => onOpen(j.caseId)}
                    className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="break-words text-sm font-semibold">{j.caseNumber} · {j.productName}</span>
                      <Badge tone="err">{label(t, 'margin', j.marginCategory)}</Badge>
                    </div>
                    <div className="mt-1 text-xs st-mute">{money(j.grossProfit, cur, lang)} · {pct(j.grossMarginPercent, lang)}</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.costing_ov_highVarTitle}>
          {d.highVarianceJobs.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
            <ul className="flex flex-col gap-2">
              {d.highVarianceJobs.map((j) => (
                <li key={j.caseId}>
                  <button type="button" onClick={() => onOpen(j.caseId)}
                    className="min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-start hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <span className="break-words text-sm font-semibold">{j.caseNumber}</span>
                      <Badge tone={toneFor(j.varianceOutcome)}>{label(t, 'var', j.varianceOutcome)}</Badge>
                    </div>
                    <div className="mt-1 text-xs st-mute">{money(j.costVarianceAmount, cur, lang)} · {pct(j.costVariancePercent, lang)}</div>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.costing_ov_driversTitle}>
          {d.costDrivers.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
            <ScopeTable label={t.costing_ov_driversTitle}>
              <thead><tr><th className={TH}>{t.costing_entries_category}</th><th className={TH}>{t.costing_kind_Material}</th><th className={TH}>{t.costing_ws_verified}</th><th className={TH}>{t.costing_entry_Provisional}</th></tr></thead>
              <tbody>
                {d.costDrivers.map((b) => (
                  <tr key={`${b.classification}-${b.kind}-${b.categoryCode}`}>
                    <td className={TD}>{b.categoryName} <span className="font-mono st-mute">{b.categoryCode}</span></td>
                    <td className={TD}>{label(t, 'kind', b.kind)}</td>
                    <td className={`${TD} tnum`}>{money(b.verifiedCost, cur, lang)}</td>
                    <td className={`${TD} tnum`}>{money(b.provisionalOriginalAmount, cur, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </ScopeTable>
          )}
        </Section>
      </div>
      <Section title={t.costing_ov_definitions}>
        <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{d.definitions.map((x, i) => <li key={i} className="break-words">{x}</li>)}</ul>
      </Section>
    </div>
  );
}
