import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton, TextArea, TextInput, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { CostCategory, CostEstimate, CostEstimateLine, CostEstimateVersion } from './types';
import { Badge, ScopeTable, TD, TH, dateTimeText, label, money, toneFor } from './shared';

interface DraftLine {
  categoryCode: string; description: string; quantity: string; unit: string;
  unitRate: string; rateSource: string; assumptionNote: string;
}
const EMPTY_LINE: DraftLine = { categoryCode: 'MATERIAL-GENERAL', description: '', quantity: '1', unit: 'unit', unitRate: '', rateSource: 'ManualAssumption', assumptionNote: '' };
const RATE_SOURCES = ['ManualAssumption', 'ConfiguredRate', 'RecordedCost'];

export function CostingEstimatePanel({ orgId, caseId, can, onChanged }: {
  orgId: string; caseId: string; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const estimates = useApi<CostEstimate[]>(`/orgs/${orgId}/costing/jobs/${caseId}/estimates`);
  const categories = useApi<CostCategory[]>(`/orgs/${orgId}/costing/categories?activeOnly=true`);
  const [dialog, setDialog] = useState(false);
  const [title, setTitle] = useState('');
  const [lines, setLines] = useState<DraftLine[]>([{ ...EMPTY_LINE }]);
  const createMutation = useMutation();
  const manage = can('costing.estimates.manage');
  const cats = (categories.data ?? []).filter((c) => c.isActive);

  function setLine(i: number, patch: Partial<DraftLine>) {
    setLines((prev) => prev.map((l, idx) => (idx === i ? { ...l, ...patch } : l)));
  }
  async function createEstimate() {
    const payload = {
      policyId: null, title: title.trim(), changeReason: 'Initial estimate',
      opKey: typeof crypto !== 'undefined' && 'randomUUID' in crypto ? crypto.randomUUID() : `${Date.now()}`,
      lines: lines.map((l) => ({
        costCategoryCode: l.categoryCode, description: l.description.trim(), sourceType: 'ManualAssumption',
        sourceRecordId: null, itemId: null, caseLineId: null, quantity: Number(l.quantity),
        unit: l.unit.trim() || 'unit', unitRate: l.unitRate.trim() === '' ? null : Number(l.unitRate),
        rateSource: l.unitRate.trim() === '' ? null : l.rateSource, assumptionNote: l.assumptionNote.trim() || null,
      })),
    };
    const ok = await createMutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/estimates`, {
      method: 'POST', body: JSON.stringify(payload),
    }), () => { estimates.refresh(); onChanged(); setDialog(false); setTitle(''); setLines([{ ...EMPTY_LINE }]); });
    return ok;
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={createMutation.status} message={t.costing_ws_created} />
      {createMutation.error ? <ErrorBox error={createMutation.error} /> : null}
      <Section title={t.costing_est_title} hint={t.costing_est_hint}
        action={manage ? <Button type="button" onClick={() => setDialog(true)}>{t.costing_est_createTitle}</Button> : null}>
        {estimates.error && !estimates.data ? <ErrorBox error={estimates.error} onRetry={estimates.refresh} /> : null}
        {estimates.loading && !estimates.data ? <Skeleton lines={4} /> : null}
        {estimates.data && estimates.data.length === 0 ? <p className="text-sm st-mute">{t.costing_est_empty}</p> : null}
        <ul className="flex flex-col gap-3">
          {(estimates.data ?? []).map((e) => (
            <EstimateCard key={`${e.estimateId}:${e.rowVersion ?? ''}`} orgId={orgId} estimate={e} can={can}
              onChanged={() => { estimates.refresh(); onChanged(); }} />
          ))}
        </ul>
      </Section>
      {dialog ? (
        <Dialog title={t.costing_est_createTitle} onClose={() => setDialog(false)}>
          <div className="flex min-w-0 flex-col gap-3">
            <Field label={t.costing_est_name}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
            <div className="flex min-w-0 flex-col gap-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-sm font-semibold">{t.costing_est_lines}</h3>
                <Button type="button" onClick={() => setLines((prev) => [...prev, { ...EMPTY_LINE, categoryCode: cats[0]?.code ?? 'MATERIAL-GENERAL' }])}>{t.costing_est_addLine}</Button>
              </div>
              {lines.map((line, i) => (
                <div key={i} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                  <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                    <Field label={t.costing_est_category}>
                      <Select value={line.categoryCode} onChange={(e) => setLine(i, { categoryCode: e.target.value })}>
                        {cats.map((c) => <option key={c.categoryId} value={c.code}>{c.name} ({c.code})</option>)}
                      </Select>
                    </Field>
                    <Field label={t.costing_est_desc}><TextInput value={line.description} onChange={(e) => setLine(i, { description: e.target.value })} maxLength={300} /></Field>
                    <Field label={t.costing_est_qty}><TextInput type="number" min="0" step="0.000001" value={line.quantity} onChange={(e) => setLine(i, { quantity: e.target.value })} /></Field>
                    <Field label={t.costing_est_unit}><TextInput value={line.unit} onChange={(e) => setLine(i, { unit: e.target.value })} maxLength={16} /></Field>
                    <Field label={t.costing_est_rate}><TextInput type="number" min="0" step="0.000001" value={line.unitRate} onChange={(e) => setLine(i, { unitRate: e.target.value })} /></Field>
                    <Field label={t.costing_est_rateSource}>
                      <Select value={line.rateSource} onChange={(e) => setLine(i, { rateSource: e.target.value })} disabled={line.unitRate.trim() === ''}>
                        {RATE_SOURCES.map((s) => <option key={s} value={s}>{label(t, 'est_source', s)}</option>)}
                      </Select>
                    </Field>
                    <div className="sm:col-span-2">
                      <Field label={t.costing_est_assumption}><TextArea rows={2} value={line.assumptionNote} onChange={(e) => setLine(i, { assumptionNote: e.target.value })} maxLength={500} /></Field>
                    </div>
                  </div>
                  {lines.length > 1 ? <div className="mt-2"><Button type="button" onClick={() => setLines((prev) => prev.filter((_, idx) => idx !== i))}>{t.costing_est_remove}</Button></div> : null}
                </div>
              ))}
            </div>
            <div className="flex flex-wrap justify-end gap-2">
              <Button type="button" onClick={() => setDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void createEstimate()} disabled={createMutation.busy || title.trim().length < 2 || lines.some((l) => l.description.trim().length < 2)}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

function EstimateCard({ orgId, estimate, can, onChanged }: {
  orgId: string; estimate: CostEstimate; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [note, setNote] = useState('');
  const [changeReason, setChangeReason] = useState('');
  const [showVersions, setShowVersions] = useState(false);
  const versions = useApi<CostEstimateVersion[]>(showVersions ? `/orgs/${orgId}/costing/estimates/${estimate.estimateId}/versions` : null);
  const mutation = useMutation();
  const v = estimate.currentVersion;
  const manage = can('costing.estimates.manage');
  const approve = can('costing.estimates.approve');
  const cur = v?.costingCurrency ?? estimate.currency;

  async function run(path: string, method = 'POST', body?: unknown) {
    return mutation.run(() => api(path, { method, body: body === undefined ? undefined : JSON.stringify(body) }), () => { onChanged(); if (showVersions) versions.refresh(); });
  }

  return (
    <li className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-bold">{estimate.title} <span className="font-mono text-xs st-mute">v{estimate.currentVersionNumber}</span></div>
          <div className="text-xs st-mute">{estimate.policyCode} v{estimate.policyVersion} · {label(t, 'est', estimate.status)} · {estimate.createdByName ?? '—'}</div>
        </div>
        <div className="flex flex-wrap gap-1">
          <Badge tone={toneFor(estimate.status)}>{label(t, 'est', estimate.status)}</Badge>
          {v ? <Badge tone={v.completeness === 'Complete' ? 'ok' : v.completeness === 'EstimatedWithAssumptions' ? 'warn' : 'err'}>{label(t, 'comp', v.completeness)}</Badge> : null}
        </div>
      </div>
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <div className="my-2"><ErrorBox error={mutation.error} /></div> : null}
      {v ? (
        <>
          <div className="mt-3 grid grid-cols-2 gap-2 text-xs sm:grid-cols-4">
            <div><div className="st-mute">{t.costing_est_total}</div><div className="font-bold tnum">{money(v.totalCost, cur, lang)}</div></div>
            <div><div className="st-mute">{t.costing_est_direct}</div><div className="font-semibold tnum">{money(v.totalDirect, cur, lang)}</div></div>
            <div><div className="st-mute">{t.costing_est_indirect}</div><div className="font-semibold tnum">{money(v.totalIndirect, cur, lang)}</div></div>
            <div><div className="st-mute">{t.costing_est_draftTitle}</div><div className="font-semibold">{v.completeness ? label(t, 'comp', v.completeness) : '—'}</div></div>
          </div>
          <div className="mt-3">
            <ScopeTable label={`${t.costing_est_lines} ${estimate.title}`}>
              <thead><tr><th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_est_desc}</th><th className={TH}>{t.costing_est_qty}</th><th className={TH}>{t.costing_est_rate}</th><th className={TH}>{t.costing_est_rateSource}</th><th className={TH}>{t.costing_entries_amount}</th></tr></thead>
              <tbody>
                {v.lines.map((l: CostEstimateLine) => (
                  <tr key={l.estimateLineId}>
                    <td className={TD}>{l.categoryName} <span className="font-mono st-mute">{l.categoryCode}</span></td>
                    <td className={TD}>{l.description}{l.assumptionNote ? <div className="text-xs st-mute">{l.assumptionNote}</div> : null}</td>
                    <td className={`${TD} tnum`}>{l.quantity} {l.unit}</td>
                    <td className={`${TD} tnum`}>{l.unitRate == null ? <Badge tone="err">{t.costing_est_missing}</Badge> : money(l.unitRate, cur, lang)}</td>
                    <td className={TD}>{label(t, 'est_source', l.rateSource)}</td>
                    <td className={`${TD} tnum`}>{money(l.amount, cur, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </ScopeTable>
          </div>
          {v.missingInputs.length > 0 ? (
            <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
              <div className="font-semibold">{t.costing_est_missing}</div>
              <ul className="mt-1 list-disc space-y-0.5 ps-5">{v.missingInputs.map((m, i) => <li key={i} className="break-words">{m}</li>)}</ul>
            </div>
          ) : null}
          <div className="mt-3 flex flex-wrap items-center gap-2">
            {manage && v.status === 'Draft' ? (
              <>
                <Button type="button" onClick={() => void run(`/orgs/${orgId}/costing/estimates/${estimate.estimateId}/calculate?expectedRowVersion=${encodeURIComponent(estimate.rowVersion ?? '')}`)}>{t.costing_est_calc}</Button>
                <Button type="button" onClick={() => void run(`/orgs/${orgId}/costing/estimates/${estimate.estimateId}/submit?expectedRowVersion=${encodeURIComponent(estimate.rowVersion ?? '')}`)}>{t.costing_est_submit}</Button>
              </>
            ) : null}
            {approve && v.status === 'Submitted' ? (
              <div className="flex min-w-0 flex-1 flex-wrap items-end gap-2">
                <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field></div>
                <Button type="button" onClick={() => void run(`/orgs/${orgId}/costing/estimates/${estimate.estimateId}/approve`, 'POST', { note: note.trim() || null, expectedRowVersion: estimate.rowVersion })}>{t.costing_est_approve}</Button>
                <Button type="button" onClick={() => void run(`/orgs/${orgId}/costing/estimates/${estimate.estimateId}/reject`, 'POST', { note: note.trim(), expectedRowVersion: estimate.rowVersion })}>{t.costing_est_reject}</Button>
              </div>
            ) : null}
            {manage && (v.status === 'Approved' || v.status === 'Rejected') ? (
              <div className="flex min-w-0 flex-1 flex-wrap items-end gap-2">
                <div className="min-w-[12rem] flex-1"><Field label={t.costing_est_changeReason}><TextInput value={changeReason} onChange={(e) => setChangeReason(e.target.value)} maxLength={1000} /></Field></div>
                <Button type="button" onClick={() => void run(`/orgs/${orgId}/costing/estimates/${estimate.estimateId}/revise`, 'POST', { changeReason: changeReason.trim(), lines: null, expectedRowVersion: estimate.rowVersion })}>{t.costing_est_revise}</Button>
              </div>
            ) : null}
            <Button type="button" onClick={() => setShowVersions((x) => !x)}>{t.costing_est_versions}</Button>
          </div>
          {showVersions ? (
            <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
              {versions.error ? <ErrorBox error={versions.error} /> : null}
              {versions.loading && !versions.data ? <Skeleton lines={2} /> : null}
              <ul className="flex flex-col gap-1 text-xs">
                {(versions.data ?? []).map((x) => (
                  <li key={x.estimateVersionId} className="flex flex-wrap items-center justify-between gap-2">
                    <span>v{x.versionNumber} · {x.completeness} · {money(x.totalCost, x.costingCurrency, lang)}</span>
                    <Badge tone={toneFor(x.status)}>{label(t, 'est', x.status)}</Badge>
                    <span className="st-faint">{dateTimeText(x.approvedAtUtc ?? x.submittedAtUtc ?? x.createdAtUtc, lang)}</span>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
        </>
      ) : null}
    </li>
  );
}
