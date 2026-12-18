import { useState } from 'react';
import { apiUrl, getAccessToken } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, ErrorBox, Field, Section, Select, Skeleton, TextInput } from '../ui';
import { useApi } from '../useApi';
import type { JobPage, JobListItem } from './types';
import { Badge, dateText, label, money, pct, toneFor } from './shared';

const JOB_STATES = ['Open', 'AwaitingData', 'AwaitingReview', 'ReadyForFinalization', 'Finalized', 'AdjustmentPending', 'Reopened'];
const MARGINS = ['Healthy', 'BelowTarget', 'Zero', 'Negative', 'Unavailable'];
const VARIANCES = ['UnderBudget', 'OnEstimate', 'OverEstimate', 'Provisional', 'MissingActualData', 'MissingEstimate', 'NotComparable'];

export function CostingDirectory({ orgId, can, onOpen }: {
  orgId: string; can: (p: string) => boolean; onOpen: (caseId: string) => void;
}) {
  const { t } = useLang();
  const [query, setQuery] = useState('');
  const [costingStatus, setCostingStatus] = useState('');
  const [margin, setMargin] = useState('');
  const [variance, setVariance] = useState('');
  const [applied, setApplied] = useState({ query: '', costingStatus: '', margin: '', variance: '', page: 1 });
  const [exportError, setExportError] = useState<string | null>(null);
  const params = new URLSearchParams();
  if (applied.query.trim()) params.set('query', applied.query.trim());
  if (applied.costingStatus) params.set('costingStatus', applied.costingStatus);
  if (applied.margin) params.set('marginCategory', applied.margin);
  if (applied.variance) params.set('varianceOutcome', applied.variance);
  params.set('page', String(applied.page));
  params.set('pageSize', '12');
  const list = useApi<JobPage>(`/orgs/${orgId}/costing/jobs?${params.toString()}`);
  const totalPages = list.data ? Math.max(1, Math.ceil(list.data.total / list.data.pageSize)) : 1;

  function apply() {
    setApplied({ query, costingStatus, margin, variance, page: 1 });
  }
  function reset() {
    setQuery(''); setCostingStatus(''); setMargin(''); setVariance('');
    setApplied({ query: '', costingStatus: '', margin: '', variance: '', page: 1 });
  }
  function goPage(next: number) {
    const p = Math.max(1, Math.min(totalPages, next));
    setApplied((a) => ({ ...a, page: p }));
  }
  async function exportCsv() {
    setExportError(null);
    try {
      const p = new URLSearchParams(params); p.delete('page'); p.delete('pageSize');
      const res = await fetch(apiUrl(`/orgs/${orgId}/costing/export/jobs.csv?${p.toString()}`), {
        headers: { Authorization: `Bearer ${getAccessToken() ?? ''}` },
      });
      if (!res.ok) { setExportError(`${res.status}`); return; }
      const blob = await res.blob();
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = `job-costing-${new Date().toISOString().slice(0, 10)}.csv`;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(a.href), 1000);
    } catch (e) {
      setExportError(e instanceof Error ? e.message : 'Export failed');
    }
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.costing_dir_title} action={can('costing.export') ? (
        <Button type="button" onClick={() => void exportCsv()}>{t.costing_dir_export}</Button>
      ) : null}>
        <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label={t.costing_dir_search}><TextInput value={query} onChange={(e) => setQuery(e.target.value)} maxLength={120} /></Field>
          <Field label={t.costing_dir_costingStatus}>
            <Select value={costingStatus} onChange={(e) => setCostingStatus(e.target.value)}>
              <option value="">{t.costing_na}</option>
              {JOB_STATES.map((s) => <option key={s} value={s}>{label(t, 'job', s)}</option>)}
            </Select>
          </Field>
          <Field label={t.costing_dir_margin}>
            <Select value={margin} onChange={(e) => setMargin(e.target.value)}>
              <option value="">{t.costing_na}</option>
              {MARGINS.map((m) => <option key={m} value={m}>{label(t, 'margin', m)}</option>)}
            </Select>
          </Field>
          <Field label={t.costing_dir_variance}>
            <Select value={variance} onChange={(e) => setVariance(e.target.value)}>
              <option value="">{t.costing_na}</option>
              {VARIANCES.map((v) => <option key={v} value={v}>{label(t, 'var', v)}</option>)}
            </Select>
          </Field>
          <div className="flex flex-wrap items-end gap-2 sm:col-span-2 lg:col-span-4">
            <Button type="button" onClick={apply}>{t.costing_dir_apply}</Button>
            <Button type="button" onClick={reset}>{t.costing_dir_reset}</Button>
          </div>
        </div>
        {exportError ? <p role="alert" className="mt-2 text-xs tone-err">{t.costing_dir_export}: {exportError}</p> : null}
        {list.error && !list.data ? <div className="mt-3"><ErrorBox error={list.error} onRetry={list.refresh} /></div> : null}
        {list.loading && !list.data ? <div className="mt-3"><Skeleton lines={5} /></div> : null}
        {list.data ? <p className="mt-3 text-xs st-mute">{t.costing_dir_total}: <span className="tnum">{list.data.total}</span> · {t.costing_dir_page} {applied.page}/{totalPages}</p> : null}
      </Section>
      {list.data && list.data.items.length === 0 ? <Section title={t.costing_tab_directory}><p className="text-sm st-mute">{t.costing_dir_empty}</p></Section> : null}
      {list.data && list.data.items.length > 0 ? (
        <div className="grid min-w-0 grid-cols-1 gap-3 lg:grid-cols-2">
          {list.data.items.map((j) => <JobCard key={j.caseId} job={j} onOpen={onOpen} />)}
        </div>
      ) : null}
      {list.data && list.data.total > list.data.pageSize ? (
        <div className="flex items-center justify-between gap-2">
          <Button type="button" onClick={() => goPage(applied.page - 1)} disabled={applied.page <= 1}>{t.costing_dir_prev}</Button>
          <Button type="button" onClick={() => goPage(applied.page + 1)} disabled={applied.page >= totalPages}>{t.costing_dir_next}</Button>
        </div>
      ) : null}
    </div>
  );
}

function JobCard({ job, onOpen }: { job: JobListItem; onOpen: (id: string) => void }) {
  const { t, lang } = useLang();
  const cur = job.reportingCurrency;
  return (
    <article className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <h3 className="break-words text-sm font-bold">{job.caseNumber} · {job.productName}</h3>
          <p className="text-xs st-mute">{job.clinicName} · {job.productCategory ?? '—'} · {job.caseStatus}</p>
        </div>
        <div className="flex flex-wrap gap-1">
          <Badge tone={toneFor(job.costingStatus)}>{label(t, 'job', job.costingStatus)}</Badge>
          <Badge tone={toneFor(job.marginCategory)}>{label(t, 'margin', job.marginCategory)}</Badge>
        </div>
      </div>
      <div className="grid grid-cols-2 gap-2 text-xs sm:grid-cols-4">
        <div><div className="st-mute">{t.costing_dir_estimated}</div><div className="font-semibold tnum">{money(job.estimatedCost, cur, lang)}</div></div>
        <div><div className="st-mute">{t.costing_dir_actual}</div><div className="font-semibold tnum">{money(job.verifiedActualCost, cur, lang)}</div></div>
        <div><div className="st-mute">{t.costing_dir_finalized}</div><div className="font-semibold tnum">{money(job.finalizedCost, cur, lang)}</div></div>
        <div><div className="st-mute">{t.costing_dir_varianceCol}</div><div className="font-semibold tnum">{job.costVariancePercent == null ? '—' : pct(job.costVariancePercent, lang)}</div></div>
        <div><div className="st-mute">{t.costing_ov_revenue}</div><div className="font-semibold tnum">{money(job.revenueAmount, cur, lang)}</div></div>
        <div><div className="st-mute">{t.costing_dir_marginCol}</div><div className="font-semibold tnum">{pct(job.grossMarginPercent, lang)}</div></div>
        <div><div className="st-mute">{t.costing_ws_entries}</div><div className="font-semibold tnum">{job.entryCount}</div></div>
        <div><div className="st-mute">{t.costing_ov_issues}</div><div className="font-semibold tnum">{job.openIssues}</div></div>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="text-xs st-faint">{dateText(job.lastCostUpdateUtc, lang)} · {label(t, 'basis', job.revenueBasis)}</span>
        <button type="button" onClick={() => onOpen(job.caseId)}
          className="min-h-[44px] rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
          {t.costing_dir_open}
        </button>
      </div>
    </article>
  );
}
