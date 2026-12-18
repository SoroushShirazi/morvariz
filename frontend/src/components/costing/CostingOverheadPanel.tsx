import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton, TextArea, TextInput, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { CostCategory, OverheadAllocation, OverheadPolicy } from './types';
import { Badge, ScopeTable, TD, TH, dateText, label, money, num, toneFor } from './shared';

const METHODS = ['LaborHours', 'MachineHours', 'DirectCost', 'FixedPerJob', 'ProductionVolume', 'ProductionOperations', 'DeclarativeFormula'];

export function CostingOverheadPanel({ orgId, caseId, currency, can, onChanged }: {
  orgId: string; caseId: string; currency: string; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const policies = useApi<OverheadPolicy[]>(`/orgs/${orgId}/costing/overhead/policies`);
  const categories = useApi<CostCategory[]>(`/orgs/${orgId}/costing/categories?activeOnly=true`);
  const allocations = useApi<OverheadAllocation[]>(`/orgs/${orgId}/costing/overhead/allocations?caseId=${caseId}`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState(false);
  const [reverseTarget, setReverseTarget] = useState<OverheadAllocation | null>(null);
  const [reverseReason, setReverseReason] = useState('');
  const [notes, setNotes] = useState<Record<string, string>>({});
  const [form, setForm] = useState({
    code: '', name: '', categoryCode: 'OVERHEAD-GENERAL', method: 'LaborHours', rate: '',
    formulaJson: '', currency, sourceDocument: '',
    effectiveFrom: new Date().toISOString().slice(0, 10), description: '',
  });
  const [runForm, setRunForm] = useState({
    policyId: '', periodStart: new Date().toISOString().slice(0, 10), periodEnd: new Date().toISOString().slice(0, 10),
    sourceExpenseAmount: '', sourceReference: '', idempotencyKey: `ovh-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  });
  const overheadCats = (categories.data ?? []).filter((c) => c.isActive && c.kind === 'Overhead');
  const published = (policies.data ?? []).filter((p) => p.status === 'Published');
  const manage = can('costing.overhead.manage');
  const approvePerm = can('costing.overhead.approve');
  const runPerm = can('costing.overhead.run');

  async function createPolicy() {
    const body = {
      code: form.code.trim().toUpperCase(), name: form.name.trim(), description: form.description.trim() || null,
      categoryCode: form.categoryCode, allocationMethod: form.method,
      rate: form.rate.trim() === '' ? null : Number(form.rate), formulaJson: form.formulaJson.trim() || null,
      currency: form.currency.trim().toUpperCase(), sourceDocument: form.sourceDocument.trim(),
      effectiveFrom: form.effectiveFrom || null, effectiveTo: null, changeReason: null, expectedRowVersion: null,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/overhead/policies`, { method: 'POST', body: JSON.stringify(body) }), () => {
      policies.refresh(); setDialog(false);
      setForm((f) => ({ ...f, code: '', name: '', formulaJson: '', sourceDocument: '', description: '' }));
    });
  }
  async function policyAction(p: OverheadPolicy, action: 'submit' | 'publish' | 'approve' | 'reject') {
    const note = (notes[p.policyId] ?? '').trim();
    const path = `/orgs/${orgId}/costing/overhead/policies/${p.policyId}/${action}`;
    if (action === 'submit' || action === 'publish') {
      await mutation.run(() => api(`${path}?expectedRowVersion=${encodeURIComponent(p.rowVersion ?? '')}`, { method: 'POST' }), () => policies.refresh());
    } else {
      await mutation.run(() => api(path, { method: 'POST', body: JSON.stringify({ note: note || null, expectedRowVersion: p.rowVersion }) }), () => policies.refresh());
    }
  }
  async function runAllocation() {
    const body = {
      policyId: runForm.policyId, periodStart: runForm.periodStart, periodEnd: runForm.periodEnd,
      sourceExpenseAmount: runForm.sourceExpenseAmount.trim() === '' ? null : Number(runForm.sourceExpenseAmount),
      sourceReference: runForm.sourceReference.trim(), idempotencyKey: runForm.idempotencyKey,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/overhead/allocations/calculate`, { method: 'POST', body: JSON.stringify(body) }), () => {
      allocations.refresh(); onChanged();
      setRunForm((f) => ({ ...f, sourceReference: '', sourceExpenseAmount: '', idempotencyKey: `ovh-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function reverseAllocation() {
    if (!reverseTarget) return;
    await mutation.run(() => api(`/orgs/${orgId}/costing/overhead/allocations/${reverseTarget.allocationId}/reverse`, {
      method: 'POST', body: JSON.stringify({ reason: reverseReason.trim(), effectiveDate: null, opKey: null }),
    }), () => { allocations.refresh(); onChanged(); setReverseTarget(null); setReverseReason(''); });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_oh_policies} hint={t.costing_oh_formulaHint}
        action={manage ? <Button type="button" onClick={() => setDialog(true)}>{t.costing_oh_addPolicy}</Button> : null}>
        {policies.error && !policies.data ? <ErrorBox error={policies.error} onRetry={policies.refresh} /> : null}
        {policies.loading && !policies.data ? <Skeleton lines={3} /> : null}
        {policies.data && policies.data.length === 0 ? <p className="text-sm st-mute">{t.costing_oh_policyEmpty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(policies.data ?? []).map((p) => (
            <li key={`${p.policyId}:${p.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{p.name} <span className="font-mono text-xs st-mute">{p.code} v{p.version}</span></div>
                  <div className="text-xs st-mute">{label(t, 'method', p.allocationMethod)} · {p.categoryName} · {p.rate == null ? '—' : num(p.rate, lang, 6)} {p.currency} · {dateText(p.effectiveFrom, lang)}</div>
                  {p.description ? <p className="mt-1 break-words text-xs st-mute">{p.description}</p> : null}
                  {p.formulaJson ? <p className="mt-1 break-all font-mono text-[0.7rem] st-faint">{p.formulaJson}</p> : null}
                </div>
                <Badge tone={toneFor(p.status)}>{label(t, 'state', p.status)}</Badge>
              </div>
              {(manage || approvePerm) ? (
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  {p.status === 'Submitted' && approvePerm ? (
                    <>
                      <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={notes[p.policyId] ?? ''} onChange={(e) => setNotes((n) => ({ ...n, [p.policyId]: e.target.value }))} /></Field></div>
                      <Button type="button" onClick={() => void policyAction(p, 'approve')}>{t.costing_oh_approve}</Button>
                      <Button type="button" onClick={() => void policyAction(p, 'reject')}>{t.costing_oh_policyEmpty ? t.costing_reject : t.costing_reject}</Button>
                    </>
                  ) : null}
                  {p.status === 'Draft' && manage ? <Button type="button" onClick={() => void policyAction(p, 'submit')}>{t.costing_oh_submit}</Button> : null}
                  {p.status === 'Approved' && manage ? <Button type="button" onClick={() => void policyAction(p, 'publish')}>{t.costing_oh_publish}</Button> : null}
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.costing_oh_run}>
        {runPerm ? (
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <Field label={t.costing_oh_policy}>
              <Select value={runForm.policyId} onChange={(e) => setRunForm({ ...runForm, policyId: e.target.value })}>
                <option value="">{t.costing_na}</option>
                {published.map((p) => <option key={p.policyId} value={p.policyId}>{p.name} ({p.code} v{p.version})</option>)}
              </Select>
            </Field>
            <Field label={t.costing_oh_periodStart}><TextInput type="date" value={runForm.periodStart} onChange={(e) => setRunForm({ ...runForm, periodStart: e.target.value })} /></Field>
            <Field label={t.costing_oh_periodEnd}><TextInput type="date" value={runForm.periodEnd} onChange={(e) => setRunForm({ ...runForm, periodEnd: e.target.value })} /></Field>
            <Field label={t.costing_oh_expense}><TextInput type="number" min="0" step="0.0001" value={runForm.sourceExpenseAmount} onChange={(e) => setRunForm({ ...runForm, sourceExpenseAmount: e.target.value })} /></Field>
            <Field label={t.costing_oh_sourceRef}><TextInput value={runForm.sourceReference} onChange={(e) => setRunForm({ ...runForm, sourceReference: e.target.value })} maxLength={300} /></Field>
            <div className="flex items-end"><Button type="button" onClick={() => void runAllocation()} disabled={mutation.busy || !runForm.policyId || runForm.sourceReference.trim().length < 3}>{t.costing_oh_runButton}</Button></div>
          </div>
        ) : <p className="text-sm st-mute">{t.costing_forbidden}</p>}
      </Section>

      <Section title={t.costing_oh_allocations}>
        {allocations.error && !allocations.data ? <ErrorBox error={allocations.error} onRetry={allocations.refresh} /> : null}
        {allocations.loading && !allocations.data ? <Skeleton lines={3} /> : null}
        {allocations.data && allocations.data.length === 0 ? <p className="text-sm st-mute">{t.costing_oh_empty}</p> : null}
        {allocations.data && allocations.data.length > 0 ? (
          <ScopeTable label={t.costing_oh_allocations}>
            <thead><tr><th className={TH}>{t.costing_oh_policy}</th><th className={TH}>{t.costing_oh_periodStart}</th><th className={TH}>{t.costing_oh_totalPool}</th><th className={TH}>{t.costing_entries_amount}</th><th className={TH}>{t.costing_status}</th><th className={TH}>{t.costing_status}</th></tr></thead>
            <tbody>
              {allocations.data.map((a) => (
                <tr key={a.allocationId}>
                  <td className={TD}>{label(t, 'method', a.allocationMethod)}<div className="text-xs st-mute">{a.sourceReference}</div></td>
                  <td className={TD}>{dateText(a.periodStart, lang)} – {dateText(a.periodEnd, lang)}</td>
                  <td className={`${TD} tnum`}>{money(a.totalPool, a.currency, lang)}</td>
                  <td className={`${TD} tnum`}>{money(a.allocatedAmount, a.currency, lang)}</td>
                  <td className={TD}><Badge tone={a.status === 'Allocated' ? 'ok' : 'mute'}>{a.status}</Badge></td>
                  <td className={TD}>
                    {a.status === 'Allocated' && runPerm ? <Button type="button" onClick={() => { setReverseTarget(a); setReverseReason(''); }}>{t.costing_oh_reverse}</Button> : null}
                  </td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
        ) : null}
      </Section>

      {dialog ? (
        <Dialog title={t.costing_oh_addPolicy} onClose={() => setDialog(false)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_oh_code}><TextInput value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} maxLength={40} /></Field>
            <Field label={t.costing_oh_name}><TextInput value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} maxLength={160} /></Field>
            <Field label={t.costing_oh_category}>
              <Select value={form.categoryCode} onChange={(e) => setForm({ ...form, categoryCode: e.target.value })}>
                {overheadCats.map((c) => <option key={c.categoryId} value={c.code}>{c.name}</option>)}
              </Select>
            </Field>
            <Field label={t.costing_oh_method}>
              <Select value={form.method} onChange={(e) => setForm({ ...form, method: e.target.value })}>
                {METHODS.map((m) => <option key={m} value={m}>{label(t, 'method', m)}</option>)}
              </Select>
            </Field>
            <Field label={t.costing_oh_rate}><TextInput type="number" step="0.000001" min="0" value={form.rate} onChange={(e) => setForm({ ...form, rate: e.target.value })} disabled={form.method === 'DeclarativeFormula'} /></Field>
            <Field label={t.costing_oh_currency}><TextInput value={form.currency} onChange={(e) => setForm({ ...form, currency: e.target.value.toUpperCase() })} maxLength={3} /></Field>
            <Field label={t.costing_oh_effectiveFrom}><TextInput type="date" value={form.effectiveFrom} onChange={(e) => setForm({ ...form, effectiveFrom: e.target.value })} /></Field>
            <Field label={t.costing_oh_sourceDoc}><TextInput value={form.sourceDocument} onChange={(e) => setForm({ ...form, sourceDocument: e.target.value })} maxLength={500} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_oh_formula}><TextArea rows={3} value={form.formulaJson} onChange={(e) => setForm({ ...form, formulaJson: e.target.value })} disabled={form.method !== 'DeclarativeFormula'} /></Field></div>
            <div className="sm:col-span-2"><Field label={t.costing_est_desc}><TextInput value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} maxLength={2000} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void createPolicy()} disabled={mutation.busy || form.code.trim().length < 2 || form.name.trim().length < 2 || form.sourceDocument.trim().length < 3}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {reverseTarget ? (
        <Dialog title={t.costing_oh_reverse} onClose={() => setReverseTarget(null)}>
          <div className="flex flex-col gap-3">
            <Field label={t.costing_oh_reverseReason}><TextArea rows={3} value={reverseReason} onChange={(e) => setReverseReason(e.target.value)} maxLength={1000} /></Field>
            <div className="flex flex-wrap justify-end gap-2">
              <Button type="button" onClick={() => setReverseTarget(null)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void reverseAllocation()} disabled={mutation.busy || reverseReason.trim().length < 3}>{t.costing_oh_reverse}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
