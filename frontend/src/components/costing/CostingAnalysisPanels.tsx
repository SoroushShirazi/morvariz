import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Skeleton, TextArea, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { JobDetail, ReconciliationView, WipRow } from './types';
import { Badge, ScopeTable, TD, TH, dateText, dateTimeText, label, money, pct, toneFor } from './shared';

export function CostingVariancePanel({ detail }: { detail: JobDetail }) {
  const { t, lang } = useLang();
  const v = detail.variance;
  const cur = detail.reportingCurrency;
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.costing_var_title}>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1"><Badge tone={toneFor(v.outcome)}>{label(t, 'var', v.outcome)}</Badge></div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_estimate}</div><div className="mt-1 font-bold tnum">{money(v.estimatedCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_actual}</div><div className="mt-1 font-bold tnum">{money(v.actualCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_tolerance}</div><div className="mt-1 font-bold tnum">{pct(v.tolerancePercent, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_absolute}</div><div className="mt-1 font-bold tnum">{money(v.absoluteVariance, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_var_percent}</div><div className="mt-1 font-bold tnum">{pct(v.percentageVariance, lang)}</div></div>
          <div className="col-span-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3 text-sm"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1 break-words">{v.explanation}</div></div>
        </div>
        {v.drivers.length > 0 ? (
          <div className="mt-3">
            <h3 className="text-sm font-semibold">{t.costing_var_drivers}</h3>
            <ul className="mt-1 list-disc space-y-1 ps-5 text-xs st-mute">{v.drivers.map((d, i) => <li key={i} className="break-words">{d}</li>)}</ul>
          </div>
        ) : null}
      </Section>
      <Section title={t.costing_var_breakdown}>
        {detail.breakdown.length === 0 ? <p className="text-sm st-mute">{t.costing_var_breakdownEmpty}</p> : (
          <ScopeTable label={t.costing_var_breakdown}>
            <thead><tr><th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_class_Direct}</th><th className={TH}>{t.costing_kind_Material}</th><th className={TH}>{t.costing_prof_verified}</th><th className={TH}>{t.costing_prof_provisional}</th><th className={TH}>{t.costing_entries_state}</th></tr></thead>
            <tbody>
              {detail.breakdown.map((b) => (
                <tr key={`${b.classification}-${b.kind}-${b.categoryCode}`}>
                  <td className={TD}>{b.categoryName} <span className="font-mono st-mute">{b.categoryCode}</span></td>
                  <td className={TD}>{label(t, 'class', b.classification)}</td>
                  <td className={TD}>{label(t, 'kind', b.kind)}</td>
                  <td className={`${TD} tnum`}>{money(b.verifiedCost, cur, lang)}</td>
                  <td className={`${TD} tnum`}>{money(b.provisionalOriginalAmount, cur, lang)}</td>
                  <td className={`${TD} tnum`}>{b.entryCount}</td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
        )}
      </Section>
    </div>
  );
}

export function CostingProfitabilityPanel({ detail }: { detail: JobDetail }) {
  const { t, lang } = useLang();
  const p = detail.profitability;
  const cur = detail.reportingCurrency;
  const rows: [string, string][] = [
    [t.costing_prof_revenue, money(p.revenueAmount, cur, lang)],
    [t.costing_prof_invoiced, money(p.invoicedAmount, cur, lang)],
    [t.costing_prof_paid, money(p.paidAmount, cur, lang)],
    [t.costing_prof_outstanding, money(p.outstandingAmount, cur, lang)],
    [t.costing_prof_cost, money(p.comparableCost, cur, lang)],
    [t.costing_prof_grossProfit, money(p.grossProfit, cur, lang)],
    [t.costing_prof_margin, pct(p.grossMarginPercent, lang)],
    [t.costing_prof_contribution, money(p.contributionMargin, cur, lang)],
  ];
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <Section title={t.costing_prof_title} hint={t.costing_prof_note}>
        <div className="mb-3 flex flex-wrap items-center gap-2">
          <Badge tone={toneFor(p.marginCategory)}>{label(t, 'margin', p.marginCategory)}</Badge>
          <Badge tone={p.finalized ? 'ok' : 'warn'}>{label(t, 'basis', p.basis)}</Badge>
          <span className="text-xs st-mute">{t.costing_ov_revenueBasis}: {label(t, 'basis', detail.revenueBasis)} · {t.costing_prof_margin}: {pct(p.targetGrossMarginPercent, lang)}</span>
        </div>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          {rows.map(([k, v]) => (
            <div key={k} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="text-xs break-words st-mute">{k}</div>
              <div className="mt-1 break-words font-bold tnum">{v}</div>
            </div>
          ))}
        </div>
        {p.unavailableReason ? (
          <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-sm">
            <div className="text-xs font-semibold st-mute">{t.costing_prof_reason}</div>
            <div className="mt-1 break-words">{p.unavailableReason}</div>
          </div>
        ) : null}
        {p.costBasisLabel ? <p className="mt-2 text-xs st-mute">{p.costBasisLabel}</p> : null}
        {p.warnings.length > 0 ? (
          <div className="mt-3">
            <h3 className="text-sm font-semibold">{t.costing_prof_warnings}</h3>
            <ul className="mt-1 list-disc space-y-1 ps-5 text-xs st-mute">{p.warnings.map((w, i) => <li key={i} className="break-words">{w}</li>)}</ul>
          </div>
        ) : null}
      </Section>
      <Section title={t.costing_ws_warnings}>
        {detail.warnings.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
          <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{detail.warnings.map((w, i) => <li key={i} className="break-words">{w}</li>)}</ul>
        )}
      </Section>
    </div>
  );
}

export function CostingFinalizationPanel({ orgId, caseId, detail, can, onChanged }: {
  orgId: string; caseId: string; detail: JobDetail; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const reconciliations = useApi<ReconciliationView[]>(`/orgs/${orgId}/costing/jobs/${caseId}/reconciliations`);
  const [reopen, setReopen] = useState(false);
  const [reopenReason, setReopenReason] = useState('');
  const [note, setNote] = useState('');
  const r = detail.readiness;
  const active = detail.activeFinalization;
  const cur = detail.reportingCurrency;

  async function finalize() {
    await mutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/finalize`, { method: 'POST' }), () => { onChanged(); });
  }
  async function reopenJob() {
    await mutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/reopen`, {
      method: 'POST', body: JSON.stringify({ reason: reopenReason.trim(), expectedRowVersion: active?.rowVersion ?? null }),
    }), () => { onChanged(); setReopen(false); setReopenReason(''); });
  }
  async function reconcile() {
    await mutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/reconciliation`, { method: 'POST' }), () => { reconciliations.refresh(); onChanged(); });
  }
  async function decide(approve: boolean) {
    if (!active) return;
    await mutation.run(() => api(`/orgs/${orgId}/costing/finalizations/${active.finalizationId}/${approve ? 'approve' : 'reject'}`, {
      method: 'POST', body: JSON.stringify({ note: note.trim() || null, expectedRowVersion: active.rowVersion }),
    }), () => { onChanged(); setNote(''); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_final_title} hint={t.costing_final_empty === '' ? undefined : t.costing_ws_readiness}>
        <div className="mb-3 flex flex-wrap items-center gap-2">
          <Badge tone={r.ready ? 'ok' : 'warn'}>{r.ready ? t.costing_ws_ready : t.costing_ws_notReady}</Badge>
          <Badge tone={toneFor(r.costingStatus)}>{label(t, 'job', r.costingStatus)}</Badge>
          <span className="text-xs st-mute">{t.costing_ws_verified}: <span className="tnum font-semibold">{money(r.verifiedActualCost, cur, lang)}</span></span>
        </div>
        <div className="grid grid-cols-1 gap-3 lg:grid-cols-2">
          <div>
            <h3 className="text-sm font-semibold">{t.costing_final_requirements}</h3>
            <ul className="mt-2 flex flex-col gap-1.5">
              {r.requirements.map((req) => (
                <li key={req.code} className="flex min-w-0 items-start gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
                  <Badge tone={req.passed ? 'ok' : 'err'}>{req.passed ? t.costing_approve : t.costing_reject}</Badge>
                  <div className="min-w-0"><span className="font-mono break-words">{req.code}</span><div className="break-words st-mute">{req.message}</div></div>
                </li>
              ))}
            </ul>
          </div>
          <div className="flex flex-col gap-3">
            <div className="flex flex-wrap gap-2">
              {can('costing.finalize') ? <Button type="button" onClick={() => void finalize()} disabled={mutation.busy || !r.ready || active?.status === 'Finalized' || active?.status === 'PendingApproval'}>{t.costing_ws_finalize}</Button> : null}
              {can('costing.reopen') && active?.status === 'Finalized' ? <Button type="button" onClick={() => setReopen(true)}>{t.costing_ws_reopen}</Button> : null}
              {can('costing.finalize') ? <Button type="button" onClick={() => void reconcile()} disabled={mutation.busy}>{t.costing_final_reconcile}</Button> : null}
            </div>
            {active?.status === 'PendingApproval' && can('costing.finalize') ? (
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
                <div className="text-xs font-semibold">{t.costing_ws_pendingVersion} v{active.version}</div>
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextArea rows={2} value={note} onChange={(e) => setNote(e.target.value)} /></Field></div>
                  <Button type="button" onClick={() => void decide(true)} disabled={mutation.busy}>{t.costing_final_approve}</Button>
                  <Button type="button" onClick={() => void decide(false)} disabled={mutation.busy}>{t.costing_final_reject}</Button>
                </div>
              </div>
            ) : null}
            {active ? (
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
                <div className="font-semibold">{t.costing_ws_activeVersion}: v{active.version} · {label(t, 'fin', active.status)}</div>
                <div className="mt-1 st-mute">{t.costing_ws_verified}: {money(active.totalCost, active.reportingCurrency, lang)} · {t.costing_prof_grossProfit}: {money(active.grossProfit, active.reportingCurrency, lang)}</div>
              </div>
            ) : null}
            {r.warnings.length > 0 ? (
              <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{r.warnings.map((w, i) => <li key={i} className="break-words">{w}</li>)}</ul>
            ) : null}
          </div>
        </div>
      </Section>

      <Section title={t.costing_ws_finalizationHistory}>
        {detail.finalizations.length === 0 ? <p className="text-sm st-mute">{t.costing_ws_noFinalizations}</p> : (
          <ul className="flex flex-col gap-2">
            {detail.finalizations.map((f) => (
              <li key={f.finalizationId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <div className="text-sm font-semibold">{t.costing_final_version} {f.version} · {label(t, 'fin', f.status)}</div>
                    <div className="text-xs st-mute">{t.costing_ws_verified}: {money(f.totalCost, f.reportingCurrency, lang)} · {t.costing_prof_revenue}: {money(f.revenueAmount, f.reportingCurrency, lang)} · {t.costing_prof_margin}: {pct(f.grossMarginPercent, lang)}</div>
                    <div className="text-xs st-faint">{dateTimeText(f.decidedAtUtc ?? f.requestedAtUtc, lang)} · {f.decidedByName ?? f.requestedByName ?? '—'}</div>
                    {f.outstandingExclusions ? <div className="mt-1 text-xs st-mute">{t.costing_final_exclusions}: {f.outstandingExclusions}</div> : null}
                  </div>
                  <Badge tone={toneFor(f.status)}>{label(t, 'fin', f.status)}</Badge>
                </div>
                <details className="mt-2 text-xs">
                  <summary className="min-h-[44px] cursor-pointer py-2 font-semibold">{t.costing_final_snapshot}</summary>
                  <pre dir="ltr" className="max-h-72 max-w-full overflow-auto whitespace-pre-wrap break-words rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2 text-[0.7rem]">{f.snapshotJson}</pre>
                </details>
              </li>
            ))}
          </ul>
        )}
      </Section>

      <Section title={t.costing_final_reconciliations}>
        {reconciliations.error && !reconciliations.data ? <ErrorBox error={reconciliations.error} onRetry={reconciliations.refresh} /> : null}
        {reconciliations.loading && !reconciliations.data ? <Skeleton lines={2} /> : null}
        {reconciliations.data && reconciliations.data.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(reconciliations.data ?? []).map((x) => (
            <li key={x.reconciliationId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3 text-xs">
              <div className="flex flex-wrap items-center gap-2">
                <Badge tone={x.overallStatus === 'Passed' ? 'ok' : 'err'}>{x.overallStatus === 'Passed' ? t.costing_final_reconPassed : t.costing_final_reconFailed}</Badge>
                <span className="st-mute">{dateTimeText(x.checkedAtUtc, lang)} · {x.checkedByName ?? '—'}</span>
              </div>
              {x.findings.length > 0 ? (
                <ul className="mt-2 list-disc space-y-1 ps-5">
                  {x.findings.map((f, i) => <li key={i} className="break-words"><span className="font-semibold">{f.severity}</span> · {f.code}: {f.message}</li>)}
                </ul>
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      {reopen ? (
        <Dialog title={t.costing_ws_reopen} onClose={() => setReopen(false)}>
          <div className="flex flex-col gap-3">
            <Field label={t.costing_ws_reopenReason}><TextArea rows={3} value={reopenReason} onChange={(e) => setReopenReason(e.target.value)} maxLength={1000} /></Field>
            <div className="flex flex-wrap justify-end gap-2">
              <Button type="button" onClick={() => setReopen(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void reopenJob()} disabled={mutation.busy || reopenReason.trim().length < 3}>{t.costing_ws_reopen}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

export function CostingWipPanel({ orgId, caseId, detail }: { orgId: string; caseId: string; detail: JobDetail }) {
  const { t, lang } = useLang();
  const finalized = detail.costingStatus === 'Finalized';
  const wip = useApi<WipRow>(finalized ? null : `/orgs/${orgId}/costing/wip/${caseId}`);
  if (finalized) {
    const cur = detail.reportingCurrency;
    const active = detail.activeFinalization;
    return (
      <Section title={t.costing_wip_title} hint={t.costing_wip_note}>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1 font-semibold">{label(t, 'wip', 'Finalized')}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_dir_finalized}</div><div className="mt-1 font-bold tnum">{money(active?.totalCost ?? detail.verifiedActualCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_verified}</div><div className="mt-1 font-bold tnum">{money(detail.verifiedActualCost, cur, lang)}</div></div>
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_entriesCount}</div><div className="mt-1 font-semibold tnum">{detail.entries.length}</div></div>
        </div>
        <p className="mt-3 break-words rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs st-mute">{t.costing_wip_finalizedExcluded}</p>
        <p className="mt-2 text-xs st-faint">{dateText(detail.generatedAtUtc, lang)}</p>
      </Section>
    );
  }
  if (wip.error && !wip.data) {
    const status = (wip.error as { problem?: { status?: number } } | null)?.problem?.status;
    if (status === 404) return <Section title={t.costing_wip_title}><p className="text-sm st-mute">{t.costing_wip_notInWip}</p></Section>;
    return <ErrorBox error={wip.error} onRetry={wip.refresh} />;
  }
  if (wip.loading && !wip.data) return <Skeleton lines={4} />;
  const w = wip.data;
  if (!w) return <Section title={t.costing_wip_title}><p className="text-sm st-mute">{t.costing_wip_note}</p></Section>;
  const cur = w.reportingCurrency;
  return (
    <Section title={t.costing_wip_title} hint={t.costing_wip_note}>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_wip_accumulated}</div><div className="mt-1 font-bold tnum">{money(w.accumulatedActualCost, cur, lang)}</div></div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_wip_provisional}</div><div className="mt-1 font-bold tnum">{money(w.provisionalCost, cur, lang)}</div></div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_wip_planned}</div><div className="mt-1 font-bold tnum">{money(w.plannedFutureCost, cur, lang)}</div></div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_wip_reserved}</div><div className="mt-1 font-bold tnum">{money(w.reservedInventoryValue, cur, lang)}</div></div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1 font-semibold">{label(t, 'wip', w.wipState)}</div></div>
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_ws_entriesCount}</div><div className="mt-1 font-semibold tnum">{w.entryCount}</div></div>
        <div className="col-span-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3"><div className="text-xs st-mute">{t.costing_status}</div><div className="mt-1 break-words text-xs">{w.classification}</div></div>
      </div>
      <p className="mt-2 text-xs st-faint">{dateText(w.lastCostUpdateUtc, lang)}</p>
    </Section>
  );
}
