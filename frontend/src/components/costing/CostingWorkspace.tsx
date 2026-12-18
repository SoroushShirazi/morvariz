import { useState } from 'react';
import { ArrowLeft } from 'lucide-react';
import { useLang } from '../../i18n/lang';
import { Button, ErrorBox, Page, Section, Skeleton } from '../ui';
import { useApi } from '../useApi';
import type { JobDetail, MemberOption } from './types';
import { Badge, StatusBadge, dateText, dateTimeText, label, money, pct } from './shared';
import { CostingEstimatePanel } from './CostingEstimatePanel';
import { CostingEntriesPanel, CostingMaterialsPanel, CostingAdjustmentsPanel } from './CostingLedgerPanels';
import { CostingLaborPanel, CostingEquipmentPanel } from './CostingLaborEquipmentPanels';
import { CostingOverheadPanel } from './CostingOverheadPanel';
import { CostingVariancePanel, CostingProfitabilityPanel, CostingFinalizationPanel, CostingWipPanel } from './CostingAnalysisPanels';

const TABS = [
  ['summary', 'costing_ws_summary'], ['estimate', 'costing_ws_estimate'], ['entries', 'costing_ws_entries'],
  ['materials', 'costing_ws_materials'], ['labor', 'costing_ws_labor'], ['equipment', 'costing_ws_equipment'],
  ['overhead', 'costing_ws_overhead'], ['variance', 'costing_ws_variance'], ['profitability', 'costing_ws_profitability'],
  ['finalization', 'costing_ws_finalization'], ['adjustments', 'costing_ws_adjustments'], ['wip', 'costing_ws_wip'],
] as const;
type TabKey = typeof TABS[number][0];

export function CostingWorkspace({ orgId, caseId, can, members, onBack, onMutated }: {
  orgId: string; caseId: string; can: (p: string) => boolean; members: MemberOption[];
  onBack: () => void; onMutated: () => void;
}) {
  const { t, lang } = useLang();
  const [tab, setTab] = useState<TabKey>('summary');
  const detail = useApi<JobDetail>(`/orgs/${orgId}/costing/jobs/${caseId}`);
  function refresh() { detail.refresh(); onMutated(); }
  if (detail.error && !detail.data) {
    return (
      <Page title={t.costing_title} eyebrow={t.costing_eyebrow} actions={<Button type="button" onClick={onBack}><ArrowLeft size={14} aria-hidden="true" />{t.costing_back}</Button>}>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </Page>
    );
  }
  if (detail.loading && !detail.data) {
    return <Page title={t.costing_title} eyebrow={t.costing_eyebrow}><Skeleton lines={8} /></Page>;
  }
  const d = detail.data;
  if (!d) return null;
  const cur = d.reportingCurrency;
  return (
    <Page title={`${d.caseNumber} · ${d.lines[0]?.itemName ?? d.clinicName}`} eyebrow={t.costing_eyebrow}
      description={`${d.clinicName} · ${dateText(d.acceptedAtUtc, lang)}`}
      actions={(
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone={d.costingStatus === 'Finalized' ? 'ok' : d.costingStatus === 'ReadyForFinalization' ? 'info' : 'warn'}>{label(t, 'job', d.costingStatus)}</Badge>
          <Button type="button" onClick={onBack}><ArrowLeft size={14} aria-hidden="true" />{t.costing_back}</Button>
        </div>
      )}>
      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={d.caseNumber} className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
          {TABS.map(([key, labelKey]) => {
            const selected = tab === key;
            return (
              <button key={key} type="button" role="tab" id={`costing-tab-${key}`} aria-selected={selected}
                aria-controls={`costing-panel-${key}`} onClick={() => setTab(key)}
                className={`inline-flex min-h-[44px] items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${selected ? 'bg-[var(--accent)] text-[var(--on-accent)]' : 'hover:bg-[var(--bg)]'}`}>
                {t[labelKey]}
              </button>
            );
          })}
        </div>
      </div>
      <div id={`costing-panel-${tab}`} role="tabpanel" aria-labelledby={`costing-tab-${tab}`} className="min-w-0">
        {tab === 'summary' ? (
          <div className="flex min-w-0 flex-col gap-3">
            <Section title={t.costing_ws_summary}>
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1"><StatusBadge prefix="job" code={d.costingStatus} /></div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_caseStatus}</div><div className="mt-1 font-semibold">{d.caseStatus}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_reporting}</div><div className="mt-1 font-semibold">{d.reportingCurrency}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ov_revenueBasis}</div><div className="mt-1 font-semibold">{label(t, 'basis', d.revenueBasis)}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_verified}</div><div className="mt-1 font-bold tnum">{money(d.verifiedActualCost, cur, lang)}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_provisional}</div><div className="mt-1 font-bold tnum">{money(d.provisionalAmount, cur, lang)}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_unconverted}</div><div className="mt-1 font-bold tnum">{d.unconvertedEntryCount}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_entries_title}</div><div className="mt-1 font-bold tnum">{d.entries.length}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_estimate}</div><div className="mt-1 font-bold tnum">{money(d.approvedEstimate?.currentVersion?.totalCost, cur, lang)}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ov_margin}</div><div className="mt-1 font-bold tnum">{pct(d.profitability.grossMarginPercent, lang)}</div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_margin_Unavailable}</div><div className="mt-1"><Badge tone={d.profitability.marginCategory === 'Healthy' ? 'ok' : d.profitability.marginCategory === 'Unavailable' ? 'warn' : 'err'}>{label(t, 'margin', d.profitability.marginCategory)}</Badge></div></div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_openIssues}</div><div className="mt-1 font-bold tnum">{d.openIssues.length}</div></div>
              </div>
              <p className="mt-2 text-xs st-faint">{t.costing_ws_synced !== '' ? dateTimeText(d.generatedAtUtc, lang) : ''}</p>
              {d.openIssues.length > 0 ? (
                <div className="mt-3">
                  <h3 className="text-sm font-semibold">{t.costing_ws_openIssues}</h3>
                  <ul className="mt-1 flex flex-col gap-1 text-xs">
                    {d.openIssues.map((i) => <li key={i.issueId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2"><Badge tone="warn">{i.category}</Badge> <span className="break-words">{i.description}</span></li>)}
                  </ul>
                </div>
              ) : null}
              {d.warnings.length > 0 ? (
                <div className="mt-3">
                  <h3 className="text-sm font-semibold">{t.costing_ws_warnings}</h3>
                  <ul className="mt-1 list-disc space-y-1 ps-5 text-xs st-mute">{d.warnings.map((w, i) => <li key={i} className="break-words">{w}</li>)}</ul>
                </div>
              ) : null}
            </Section>
          </div>
        ) : null}
        {tab === 'estimate' ? <CostingEstimatePanel orgId={orgId} caseId={caseId} can={can} onChanged={refresh} /> : null}
        {tab === 'entries' ? <CostingEntriesPanel orgId={orgId} caseId={caseId} detail={d} can={can} onChanged={refresh} /> : null}
        {tab === 'materials' ? <CostingMaterialsPanel orgId={orgId} caseId={caseId} detail={d} can={can} onChanged={refresh} /> : null}
        {tab === 'labor' ? <CostingLaborPanel orgId={orgId} caseId={caseId} can={can} members={members} onChanged={refresh} /> : null}
        {tab === 'equipment' ? <CostingEquipmentPanel orgId={orgId} caseId={caseId} can={can} onChanged={refresh} /> : null}
        {tab === 'overhead' ? <CostingOverheadPanel orgId={orgId} caseId={caseId} currency={cur} can={can} onChanged={refresh} /> : null}
        {tab === 'variance' ? <CostingVariancePanel detail={d} /> : null}
        {tab === 'profitability' ? <CostingProfitabilityPanel detail={d} /> : null}
        {tab === 'finalization' ? <CostingFinalizationPanel orgId={orgId} caseId={caseId} detail={d} can={can} onChanged={refresh} /> : null}
        {tab === 'adjustments' ? <CostingAdjustmentsPanel orgId={orgId} caseId={caseId} can={can} onChanged={refresh} /> : null}
        {tab === 'wip' ? <CostingWipPanel orgId={orgId} caseId={caseId} detail={d} /> : null}
      </div>
    </Page>
  );
}
