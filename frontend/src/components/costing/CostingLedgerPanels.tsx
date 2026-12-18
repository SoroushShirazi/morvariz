import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton, TextArea, TextInput, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { CostAdjustment, CostCategory, CostEntryHistory, CostEntryPage, JobDetail } from './types';
import { Badge, ScopeTable, TD, TH, dateText, dateTimeText, label, money, toneFor } from './shared';

const SOURCE_MODULES = ['External', 'Packaging', 'Dispatch', 'Quality', 'Capa', 'Manual'];
const SOURCE_TYPES = ['ExternalInvoice', 'ShippingCharge', 'PackagingCost', 'QualityPlanNonconformance', 'CapaAction', 'ManualSourceRecord'];
const ENTRY_STATES = ['Provisional', 'Verified', 'Finalized', 'Reversed'];

export function CostingEntriesPanel({ orgId, caseId, detail, can, onChanged }: {
  orgId: string; caseId: string; detail: JobDetail; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const categories = useApi<CostCategory[]>(`/orgs/${orgId}/costing/categories?activeOnly=true`);
  const [state, setState] = useState('');
  const [module, setModule] = useState('');
  const [page, setPage] = useState(1);
  const p = new URLSearchParams({ page: String(page), pageSize: '20' });
  if (state) p.set('entryState', state);
  if (module) p.set('sourceModule', module);
  const entries = useApi<CostEntryPage>(`/orgs/${orgId}/costing/jobs/${caseId}/entries?${p.toString()}`);
  const [dialog, setDialog] = useState(false);
  const [reverseTarget, setReverseTarget] = useState<{ id: string; rowVersion?: string | null } | null>(null);
  const [reverseReason, setReverseReason] = useState('');
  const [historyTarget, setHistoryTarget] = useState<string | null>(null);
  const [history, setHistory] = useState<CostEntryHistory[]>([]);
  const [historyError, setHistoryError] = useState<unknown>(null);
  const [form, setForm] = useState({
    categoryCode: 'EXTERNAL-SERVICE', sourceModule: 'External', sourceRecordType: 'ExternalInvoice',
    sourceRecordId: '', sourceReference: '', description: '', quantity: '1', unit: 'service', amount: '',
    currency: detail.reportingCurrency, effectiveDate: new Date().toISOString().slice(0, 10), notes: '',
    relatedNonconformanceId: '', relatedCapaActionId: '', opKey: `ui-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  });
  const mutation = useMutation();
  const cats = (categories.data ?? []).filter((c) => c.isActive);
  const totalPages = entries.data ? Math.max(1, Math.ceil(entries.data.total / entries.data.pageSize)) : 1;

  function patch(k: keyof typeof form, v: string) { setForm((f) => ({ ...f, [k]: v })); }

  async function createManual() {
    const body = {
      caseId, productionTaskId: null, productionOperationId: null, workcenterId: null, equipmentId: null,
      technicianMembershipId: null, costCategoryCode: form.categoryCode, sourceModule: form.sourceModule,
      sourceRecordType: form.sourceRecordType.trim(), sourceRecordId: form.sourceRecordId.trim() || null,
      sourceReference: form.sourceReference.trim(), description: form.description.trim(),
      quantity: Number(form.quantity), unit: form.unit.trim(), amount: Number(form.amount),
      currency: form.currency.trim(), effectiveDate: form.effectiveDate || null, notes: form.notes.trim() || null,
      relatedNonconformanceId: form.relatedNonconformanceId.trim() || null,
      relatedCapaActionId: form.relatedCapaActionId.trim() || null, relatedInspectionId: null, opKey: form.opKey,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/entries`, { method: 'POST', body: JSON.stringify(body) }), () => {
      entries.refresh(); onChanged(); setDialog(false);
      setForm((f) => ({ ...f, sourceReference: '', description: '', amount: '', notes: '', relatedNonconformanceId: '', relatedCapaActionId: '', sourceRecordId: '', opKey: `ui-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function verify(id: string, rv?: string | null) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/entries/${id}/verify?expectedRowVersion=${encodeURIComponent(rv ?? '')}`, { method: 'POST' }), () => { entries.refresh(); onChanged(); });
  }
  async function convert(id: string, rv?: string | null) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/entries/${id}/convert?expectedRowVersion=${encodeURIComponent(rv ?? '')}`, { method: 'POST' }), () => { entries.refresh(); onChanged(); });
  }
  async function reverse() {
    if (!reverseTarget) return;
    await mutation.run(() => api(`/orgs/${orgId}/costing/entries/${reverseTarget.id}/reverse`, {
      method: 'POST', body: JSON.stringify({ reason: reverseReason.trim(), effectiveDate: null, opKey: null }),
    }), () => { entries.refresh(); onChanged(); setReverseTarget(null); setReverseReason(''); });
  }
  async function loadHistory(id: string) {
    setHistoryTarget(id); setHistoryError(null); setHistory([]);
    try { setHistory(await api<CostEntryHistory[]>(`/orgs/${orgId}/costing/entries/${id}/history`)); }
    catch (e) { setHistoryError(e); }
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_entries_title} hint={t.costing_entries_manualHint}
        action={can('costing.entries.manual') ? <Button type="button" onClick={() => setDialog(true)}>{t.costing_entries_add}</Button> : null}>
        <div className="mb-3 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
          <Field label={t.costing_entries_state}>
            <Select value={state} onChange={(e) => { setState(e.target.value); setPage(1); }}>
              <option value="">{t.costing_na}</option>
              {ENTRY_STATES.map((s) => <option key={s} value={s}>{label(t, 'entry', s)}</option>)}
            </Select>
          </Field>
          <Field label={t.costing_entries_sourceModule}>
            <Select value={module} onChange={(e) => { setModule(e.target.value); setPage(1); }}>
              <option value="">{t.costing_na}</option>
              {['Inventory', 'Labor', 'Equipment', 'Overhead', 'Quality', 'Capa', 'Dispatch', 'External', 'Packaging', 'Manual', 'Adjustment'].map((m) => <option key={m} value={m}>{m}</option>)}
            </Select>
          </Field>
          <div className="flex items-end gap-2">
            <Button type="button" onClick={() => entries.refresh()}>{t.costing_refresh}</Button>
          </div>
        </div>
        {entries.error && !entries.data ? <ErrorBox error={entries.error} onRetry={entries.refresh} /> : null}
        {entries.loading && !entries.data ? <Skeleton lines={4} /> : null}
        {entries.data && entries.data.items.length === 0 ? <p className="text-sm st-mute">{t.costing_entries_empty}</p> : null}
        {entries.data && entries.data.items.length > 0 ? (
          <ScopeTable label={t.costing_entries_title}>
            <thead><tr>
              <th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_entries_desc}</th>
              <th className={TH}>{t.costing_entries_source}</th><th className={TH}>{t.costing_entries_original}</th>
              <th className={TH}>{t.costing_entries_converted}</th><th className={TH}>{t.costing_entries_state}</th><th className={TH}>{t.costing_ws_actions}</th>
            </tr></thead>
            <tbody>
              {entries.data.items.map((e) => (
                <tr key={e.entryId}>
                  <td className={TD}>{e.categoryName}<div className="font-mono text-[0.65rem] st-mute">{e.categoryCode}</div></td>
                  <td className={TD}>{e.description}<div className="text-xs st-mute">{e.sourceReference} · {dateText(e.effectiveDate, lang)}</div></td>
                  <td className={TD}>{e.sourceModule}<div className="text-xs st-mute">{e.sourceRecordType}</div></td>
                  <td className={`${TD} tnum`}>{money(e.originalAmount, e.originalCurrency, lang)}</td>
                  <td className={`${TD} tnum`}>{e.convertedAmount == null ? <Badge tone="warn">{t.costing_na}</Badge> : money(e.convertedAmount, e.reportingCurrency, lang)}</td>
                  <td className={TD}><Badge tone={toneFor(e.entryState)}>{label(t, 'entry', e.entryState)}</Badge></td>
                  <td className={TD}>
                    <div className="flex flex-wrap gap-1">
                      {e.convertedAmount == null && can('costing.entries.approve') ? <Button type="button" onClick={() => void convert(e.entryId, e.rowVersion)}>{t.costing_entries_convert}</Button> : null}
                      {e.entryState === 'Provisional' && e.convertedAmount != null && can('costing.entries.approve') ? <Button type="button" onClick={() => void verify(e.entryId, e.rowVersion)}>{t.costing_entries_verify}</Button> : null}
                      {(e.entryState === 'Provisional' || e.entryState === 'Verified') && can('costing.entries.adjust') ? (
                        <Button type="button" onClick={() => { setReverseTarget({ id: e.entryId, rowVersion: e.rowVersion }); setReverseReason(''); }}>{t.costing_entries_reverse}</Button>
                      ) : null}
                      <Button type="button" onClick={() => void loadHistory(e.entryId)}>{t.costing_entries_history}</Button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
        ) : null}
        {entries.data && entries.data.total > entries.data.pageSize ? (
          <div className="mt-3 flex items-center justify-between gap-2">
            <Button type="button" onClick={() => setPage((n) => Math.max(1, n - 1))} disabled={page <= 1}>{t.costing_dir_prev}</Button>
            <span className="text-xs st-mute">{t.costing_dir_page} {page}/{totalPages}</span>
            <Button type="button" onClick={() => setPage((n) => Math.min(totalPages, n + 1))} disabled={page >= totalPages}>{t.costing_dir_next}</Button>
          </div>
        ) : null}
      </Section>

      {dialog ? (
        <Dialog title={t.costing_entries_add} onClose={() => setDialog(false)} wide>
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_entries_category}>
              <Select value={form.categoryCode} onChange={(e) => patch('categoryCode', e.target.value)}>
                {cats.map((c) => <option key={c.categoryId} value={c.code}>{c.name} ({c.code})</option>)}
              </Select>
            </Field>
            <Field label={t.costing_entries_sourceModule}>
              <Select value={form.sourceModule} onChange={(e) => patch('sourceModule', e.target.value)}>
                {SOURCE_MODULES.map((m) => <option key={m} value={m}>{m}</option>)}
              </Select>
            </Field>
            <Field label={t.costing_entries_sourceType}>
              <Select value={form.sourceRecordType} onChange={(e) => patch('sourceRecordType', e.target.value)}>
                {SOURCE_TYPES.map((s) => <option key={s} value={s}>{s}</option>)}
              </Select>
            </Field>
            <Field label={t.costing_entries_sourceRef}><TextInput value={form.sourceReference} onChange={(e) => patch('sourceReference', e.target.value)} maxLength={300} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_entries_desc}><TextInput value={form.description} onChange={(e) => patch('description', e.target.value)} maxLength={500} /></Field></div>
            <Field label={t.costing_entries_qty}><TextInput type="number" step="0.000001" min="0" value={form.quantity} onChange={(e) => patch('quantity', e.target.value)} /></Field>
            <Field label={t.costing_entries_unit}><TextInput value={form.unit} onChange={(e) => patch('unit', e.target.value)} maxLength={16} /></Field>
            <Field label={t.costing_entries_amount}><TextInput type="number" step="0.0001" min="0" value={form.amount} onChange={(e) => patch('amount', e.target.value)} /></Field>
            <Field label={t.costing_entries_currency}><TextInput value={form.currency} onChange={(e) => patch('currency', e.target.value.toUpperCase())} maxLength={3} /></Field>
            <Field label={t.costing_entries_date}><TextInput type="date" value={form.effectiveDate} onChange={(e) => patch('effectiveDate', e.target.value)} /></Field>
            <Field label={t.costing_entries_sourceId}><TextInput value={form.sourceRecordId} onChange={(e) => patch('sourceRecordId', e.target.value)} maxLength={36} /></Field>
            <Field label={t.costing_entries_nonconformance}><TextInput value={form.relatedNonconformanceId} onChange={(e) => patch('relatedNonconformanceId', e.target.value)} maxLength={36} /></Field>
            <Field label={t.costing_entries_capaAction}><TextInput value={form.relatedCapaActionId} onChange={(e) => patch('relatedCapaActionId', e.target.value)} maxLength={36} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_entries_notes}><TextArea rows={2} value={form.notes} onChange={(e) => patch('notes', e.target.value)} maxLength={1000} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void createManual()} disabled={mutation.busy || form.sourceReference.trim().length < 3 || form.description.trim().length < 2 || Number(form.amount) <= 0 || Number(form.quantity) <= 0}>{t.costing_entries_add}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {reverseTarget ? (
        <Dialog title={t.costing_entries_reverse} onClose={() => setReverseTarget(null)}>
          <div className="flex flex-col gap-3">
            <Field label={t.costing_entries_reverseReason}><TextArea rows={3} value={reverseReason} onChange={(e) => setReverseReason(e.target.value)} maxLength={1000} /></Field>
            <div className="flex flex-wrap justify-end gap-2">
              <Button type="button" onClick={() => setReverseTarget(null)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void reverse()} disabled={mutation.busy || reverseReason.trim().length < 3}>{t.costing_entries_reverse}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {historyTarget ? (
        <Dialog title={t.costing_entries_historyTitle} onClose={() => { setHistoryTarget(null); setHistory([]); }}>
          {historyError ? <ErrorBox error={historyError} /> : null}
          {history.length === 0 && !historyError ? <Skeleton lines={3} /> : null}
          <ul className="flex flex-col gap-2 text-xs">
            {history.map((h) => (
              <li key={h.historyId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
                <div className="font-semibold">{h.action} · {dateTimeText(h.occurredAtUtc, lang)} · {h.actorName ?? '—'}</div>
                {h.reason ? <div className="mt-1 break-words st-mute">{h.reason}</div> : null}
              </li>
            ))}
          </ul>
        </Dialog>
      ) : null}
    </div>
  );
}

export function CostingMaterialsPanel({ orgId, caseId, detail, can, onChanged }: {
  orgId: string; caseId: string; detail: JobDetail; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const entries = useApi<CostEntryPage>(`/orgs/${orgId}/costing/jobs/${caseId}/entries?sourceModule=Inventory&pageSize=50`);
  const mutation = useMutation();
  async function sync() {
    await mutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/sync-sources`, { method: 'POST' }), () => { entries.refresh(); onChanged(); });
  }
  const inventoryIssues = detail.openIssues.filter((i) => i.sourceModule === 'Inventory');
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_ws_synced} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_materials_title} hint={t.costing_materials_hint}
        action={can('costing.entries.manual') ? <Button type="button" onClick={() => void sync()} disabled={mutation.busy}>{t.costing_materials_sync}</Button> : null}>
        {entries.error && !entries.data ? <ErrorBox error={entries.error} onRetry={entries.refresh} /> : null}
        {entries.loading && !entries.data ? <Skeleton lines={3} /> : null}
        {entries.data && entries.data.items.length === 0 ? <p className="text-sm st-mute">{t.costing_materials_empty}</p> : null}
        {entries.data && entries.data.items.length > 0 ? (
          <ScopeTable label={t.costing_materials_title}>
            <thead><tr><th className={TH}>{t.costing_est_desc}</th><th className={TH}>{t.costing_est_category}</th><th className={TH}>{t.costing_entries_qty}</th><th className={TH}>{t.costing_entries_original}</th><th className={TH}>{t.costing_materials_valuation}</th></tr></thead>
            <tbody>
              {entries.data.items.map((e) => (
                <tr key={e.entryId}>
                  <td className={TD}>{e.description}<div className="text-xs st-mute">{e.sourceReference} · {dateText(e.effectiveDate, lang)}</div></td>
                  <td className={TD}>{e.categoryName}</td>
                  <td className={`${TD} tnum`}>{e.quantity} {e.unit}</td>
                  <td className={`${TD} tnum`}>{money(e.originalAmount, e.originalCurrency, lang)}</td>
                  <td className={TD}><div className="max-w-[28rem] break-words text-xs st-mute">{e.notes ?? '—'}</div></td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
        ) : null}
      </Section>
      <Section title={t.costing_ws_openIssues}>
        {inventoryIssues.length === 0 ? <p className="text-sm st-mute">{t.costing_none}</p> : (
          <ul className="flex flex-col gap-2 text-xs">
            {inventoryIssues.map((i) => (
              <li key={i.issueId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
                <Badge tone="warn">{i.category}</Badge> <span className="break-words">{i.description}</span>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

export function CostingAdjustmentsPanel({ orgId, caseId, can, onChanged }: {
  orgId: string; caseId: string; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const categories = useApi<CostCategory[]>(`/orgs/${orgId}/costing/categories?activeOnly=true`);
  const adjustments = useApi<CostAdjustment[]>(`/orgs/${orgId}/costing/adjustments?caseId=${caseId}`);
  const [dialog, setDialog] = useState(false);
  const [notes, setNotes] = useState<Record<string, string>>({});
  const [form, setForm] = useState({
    categoryCode: 'EXTERNAL-SERVICE', description: '', amount: '', currency: 'USD',
    effectiveDate: new Date().toISOString().slice(0, 10), reason: '', evidenceReference: '',
    originalEntryId: '', opKey: `adj-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  });
  const mutation = useMutation();
  const cats = (categories.data ?? []).filter((c) => c.isActive);
  const cur = adjustments.data?.[0]?.reportingCurrency ?? 'USD';
  async function create() {
    const body = {
      originalEntryId: form.originalEntryId.trim() || null, description: form.description.trim(),
      amount: Number(form.amount), currency: form.currency.trim(), costCategoryCode: form.categoryCode,
      effectiveDate: form.effectiveDate || null, reason: form.reason.trim(),
      evidenceReference: form.evidenceReference.trim(), opKey: form.opKey,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/jobs/${caseId}/adjustments`, { method: 'POST', body: JSON.stringify(body) }), () => {
      adjustments.refresh(); onChanged(); setDialog(false);
      setForm((f) => ({ ...f, description: '', amount: '', reason: '', evidenceReference: '', originalEntryId: '', opKey: `adj-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function decide(id: string, rv: string | null | undefined, approve: boolean) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/adjustments/${id}/${approve ? 'approve' : 'reject'}`, {
      method: 'POST', body: JSON.stringify({ note: (notes[id] ?? '').trim() || null, expectedRowVersion: rv }),
    }), () => { adjustments.refresh(); onChanged(); });
  }
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_adj_title} hint={t.costing_adj_note}
        action={can('costing.entries.adjust') ? <Button type="button" onClick={() => setDialog(true)}>{t.costing_adj_add}</Button> : null}>
        {adjustments.error && !adjustments.data ? <ErrorBox error={adjustments.error} onRetry={adjustments.refresh} /> : null}
        {adjustments.loading && !adjustments.data ? <Skeleton lines={3} /> : null}
        {adjustments.data && adjustments.data.length === 0 ? <p className="text-sm st-mute">{t.costing_adj_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(adjustments.data ?? []).map((a) => (
            <li key={`${a.adjustmentId}:${a.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{a.description} · <span className="tnum">{money(a.amount, a.currency, lang)}</span></div>
                  <div className="text-xs st-mute">{a.reason} · {a.evidenceReference} · {a.categoryName} · {dateText(a.effectiveDate, lang)}</div>
                  <div className="text-xs st-faint">{t.costing_adj_evidence}: {a.convertedAmount == null ? '—' : money(a.convertedAmount, a.reportingCurrency, lang)} · {a.requestedByName ?? '—'} · {dateTimeText(a.requestedAtUtc, lang)}</div>
                </div>
                <Badge tone={toneFor(a.status)}>{label(t, 'state', a.status)}</Badge>
              </div>
              {a.status === 'PendingApproval' && can('costing.adjustments.approve') ? (
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  <div className="min-w-[12rem] flex-1"><Field label={t.costing_adj_note}><TextInput value={notes[a.adjustmentId] ?? ''} onChange={(e) => setNotes((n) => ({ ...n, [a.adjustmentId]: e.target.value }))} /></Field></div>
                  <Button type="button" onClick={() => void decide(a.adjustmentId, a.rowVersion, true)}>{t.costing_adj_approve}</Button>
                  <Button type="button" onClick={() => void decide(a.adjustmentId, a.rowVersion, false)}>{t.costing_adj_reject}</Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
        {cur ? null : null}
      </Section>
      {dialog ? (
        <Dialog title={t.costing_adj_add} onClose={() => setDialog(false)}>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_entries_category}><Select value={form.categoryCode} onChange={(e) => setForm({ ...form, categoryCode: e.target.value })}>{cats.map((c) => <option key={c.categoryId} value={c.code}>{c.name}</option>)}</Select></Field>
            <Field label={t.costing_adj_amount}><TextInput type="number" step="0.0001" value={form.amount} onChange={(e) => setForm({ ...form, amount: e.target.value })} /></Field>
            <Field label={t.costing_adj_currency}><TextInput value={form.currency} onChange={(e) => setForm({ ...form, currency: e.target.value.toUpperCase() })} maxLength={3} /></Field>
            <Field label={t.costing_adj_date}><TextInput type="date" value={form.effectiveDate} onChange={(e) => setForm({ ...form, effectiveDate: e.target.value })} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_adj_desc}><TextInput value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })} maxLength={500} /></Field></div>
            <div className="sm:col-span-2"><Field label={t.costing_adj_reason}><TextArea rows={2} value={form.reason} onChange={(e) => setForm({ ...form, reason: e.target.value })} maxLength={1000} /></Field></div>
            <div className="sm:col-span-2"><Field label={t.costing_adj_evidence}><TextInput value={form.evidenceReference} onChange={(e) => setForm({ ...form, evidenceReference: e.target.value })} maxLength={300} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void create()} disabled={mutation.busy || Number(form.amount) === 0 || form.description.trim().length < 2 || form.reason.trim().length < 3 || form.evidenceReference.trim().length < 3}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
