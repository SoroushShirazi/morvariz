import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { Button, Dialog, ErrorBox, Field, MutationStatus, Section, Select, Skeleton, TextArea, TextInput, useMutation } from '../ui';
import { useApi } from '../useApi';
import type { EquipmentUsage, JobPage, LaborEntry, MemberOption, SharedBatch } from './types';
import { Badge, ScopeTable, TD, TH, dateText, label, money, num, toneFor } from './shared';

const LABOR_CATEGORIES = ['Setup', 'Production', 'Inspection', 'Rework', 'Packaging', 'Other'];
const BATCH_METHODS = ['ProRataQuantity', 'ProRataRuntime', 'Equal'];

function localInput(offsetMin = 0): string {
  const d = new Date(Date.now() + offsetMin * 60000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}
function toIso(local: string): string | null {
  if (!local.trim()) return null;
  const d = new Date(local);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}
function today(): string { return new Date().toISOString().slice(0, 10); }

export function CostingLaborPanel({ orgId, caseId, can, members, onChanged }: {
  orgId: string; caseId: string; can: (p: string) => boolean; members: MemberOption[]; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const entries = useApi<LaborEntry[]>(`/orgs/${orgId}/costing/labor/entries?caseId=${caseId}`);
  const mutation = useMutation();
  const [dialog, setDialog] = useState(false);
  const [notes, setNotes] = useState<Record<string, string>>({});
  const [adjustTarget, setAdjustTarget] = useState<LaborEntry | null>(null);
  const [form, setForm] = useState({
    technicianMembershipId: members[0]?.membershipId ?? '', workDate: today(),
    startAt: localInput(-90), endAt: localInput(0), breakMinutes: '0', laborCategory: 'Production',
    isRework: false, note: '', opKey: `lab-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  });
  const [adjust, setAdjust] = useState({ startAt: localInput(-90), endAt: localInput(0), breakMinutes: '0', laborCategory: 'Production', isRework: false, note: '', reason: '' });

  async function create() {
    const body = {
      caseId, taskId: null, operationId: null, workcenterId: null,
      technicianMembershipId: form.technicianMembershipId, workDate: form.workDate,
      startAtUtc: toIso(form.startAt), endAtUtc: toIso(form.endAt), breakMinutes: Number(form.breakMinutes),
      laborCategory: form.laborCategory, isRework: form.isRework, note: form.note.trim() || null, opKey: form.opKey,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/labor/entries`, { method: 'POST', body: JSON.stringify(body) }), () => {
      entries.refresh(); onChanged(); setDialog(false);
      setForm((f) => ({ ...f, note: '', opKey: `lab-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function decide(id: string, rv: string | null | undefined, approve: boolean) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/labor/entries/${id}/${approve ? 'approve' : 'reject'}`, {
      method: 'POST', body: JSON.stringify({ note: (notes[id] ?? '').trim() || null, expectedRowVersion: rv }),
    }), () => { entries.refresh(); onChanged(); });
  }
  async function saveAdjust() {
    if (!adjustTarget) return;
    const body = {
      startAtUtc: toIso(adjust.startAt), endAtUtc: toIso(adjust.endAt), breakMinutes: Number(adjust.breakMinutes),
      laborCategory: adjust.laborCategory, isRework: adjust.isRework, note: adjust.note.trim() || null, reason: adjust.reason.trim(),
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/labor/entries/${adjustTarget.laborEntryId}/adjust`, { method: 'POST', body: JSON.stringify(body) }), () => {
      entries.refresh(); onChanged(); setAdjustTarget(null);
    });
  }
  const approvePerm = can('costing.labor.approve');
  const recordPerm = can('costing.labor.record');
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_labor_title} hint={t.costing_labor_hint}
        action={recordPerm ? <Button type="button" onClick={() => setDialog(true)}>{t.costing_labor_add}</Button> : null}>
        {entries.error && !entries.data ? <ErrorBox error={entries.error} onRetry={entries.refresh} /> : null}
        {entries.loading && !entries.data ? <Skeleton lines={3} /> : null}
        {entries.data && entries.data.length === 0 ? <p className="text-sm st-mute">{t.costing_labor_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(entries.data ?? []).map((l) => (
            <li key={`${l.laborEntryId}:${l.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{l.technicianName ?? l.technicianMembershipId} · {num(l.durationMinutes, lang, 0)} {t.costing_labor_minutes} · {label(t, 'labor', l.laborCategory)}</div>
                  <div className="text-xs st-mute">{dateText(l.workDate, lang)} · {num(l.durationHours, lang)} h · {l.isRework ? t.costing_labor_rework : ''}</div>
                  {l.note ? <p className="mt-1 break-words text-xs st-mute">{l.note}</p> : null}
                  {l.rejectionReason ? <p className="mt-1 break-words text-xs tone-err">{l.rejectionReason}</p> : null}
                  {l.adjustmentOfLaborEntryId ? <p className="text-xs st-faint">{t.costing_labor_adjust}: {l.adjustmentOfLaborEntryId.slice(0, 8)} · {l.adjustmentReason}</p> : null}
                </div>
                <div className="flex flex-wrap items-center gap-1">
                  <Badge tone={toneFor(l.status)}>{label(t, 'state', l.status)}</Badge>
                  {l.missingRate ? <Badge tone="warn">{t.costing_labor_missingRate}</Badge> : null}
                  {l.costEntryId ? <Badge tone="ok">{t.costing_labor_approve}</Badge> : null}
                </div>
              </div>
              {l.status === 'PendingApproval' && approvePerm ? (
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={notes[l.laborEntryId] ?? ''} onChange={(e) => setNotes((n) => ({ ...n, [l.laborEntryId]: e.target.value }))} /></Field></div>
                  <Button type="button" onClick={() => void decide(l.laborEntryId, l.rowVersion, true)}>{t.costing_labor_approve}</Button>
                  <Button type="button" onClick={() => void decide(l.laborEntryId, l.rowVersion, false)}>{t.costing_labor_reject}</Button>
                </div>
              ) : null}
              {l.status === 'Approved' && recordPerm ? (
                <div className="mt-2">
                  <Button type="button" onClick={() => { setAdjustTarget(l); setAdjust({ ...adjust, laborCategory: l.laborCategory, isRework: l.isRework, note: l.note ?? '', reason: '' }); }}>{t.costing_labor_adjust}</Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      </Section>
      {dialog ? (
        <Dialog title={t.costing_labor_add} onClose={() => setDialog(false)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_labor_technician}>
              <Select value={form.technicianMembershipId} onChange={(e) => setForm({ ...form, technicianMembershipId: e.target.value })}>
                <option value="">{t.costing_na}</option>
                {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
              </Select>
            </Field>
            <Field label={t.costing_labor_workDate}><TextInput type="date" value={form.workDate} onChange={(e) => setForm({ ...form, workDate: e.target.value })} /></Field>
            <Field label={t.costing_labor_start}><TextInput type="datetime-local" value={form.startAt} onChange={(e) => setForm({ ...form, startAt: e.target.value })} /></Field>
            <Field label={t.costing_labor_end}><TextInput type="datetime-local" value={form.endAt} onChange={(e) => setForm({ ...form, endAt: e.target.value })} /></Field>
            <Field label={t.costing_labor_break}><TextInput type="number" min="0" value={form.breakMinutes} onChange={(e) => setForm({ ...form, breakMinutes: e.target.value })} /></Field>
            <Field label={t.costing_labor_category}>
              <Select value={form.laborCategory} onChange={(e) => setForm({ ...form, laborCategory: e.target.value })}>
                {LABOR_CATEGORIES.map((c) => <option key={c} value={c}>{label(t, 'labor', c)}</option>)}
              </Select>
            </Field>
            <div className="flex items-end"><label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold"><input type="checkbox" className="h-5 w-5" checked={form.isRework} onChange={(e) => setForm({ ...form, isRework: e.target.checked })} /><span>{t.costing_labor_rework}</span></label></div>
            <div className="sm:col-span-2"><Field label={t.costing_labor_note}><TextArea rows={2} value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} maxLength={1000} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void create()} disabled={mutation.busy || !form.technicianMembershipId || !toIso(form.startAt) || !toIso(form.endAt)}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
      {adjustTarget ? (
        <Dialog title={t.costing_labor_adjust} onClose={() => setAdjustTarget(null)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_labor_start}><TextInput type="datetime-local" value={adjust.startAt} onChange={(e) => setAdjust({ ...adjust, startAt: e.target.value })} /></Field>
            <Field label={t.costing_labor_end}><TextInput type="datetime-local" value={adjust.endAt} onChange={(e) => setAdjust({ ...adjust, endAt: e.target.value })} /></Field>
            <Field label={t.costing_labor_break}><TextInput type="number" min="0" value={adjust.breakMinutes} onChange={(e) => setAdjust({ ...adjust, breakMinutes: e.target.value })} /></Field>
            <Field label={t.costing_labor_category}><Select value={adjust.laborCategory} onChange={(e) => setAdjust({ ...adjust, laborCategory: e.target.value })}>{LABOR_CATEGORIES.map((c) => <option key={c} value={c}>{label(t, 'labor', c)}</option>)}</Select></Field>
            <div className="sm:col-span-2"><Field label={t.costing_labor_note}><TextArea rows={2} value={adjust.note} onChange={(e) => setAdjust({ ...adjust, note: e.target.value })} /></Field></div>
            <div className="sm:col-span-2"><Field label={t.costing_labor_adjustReason}><TextInput value={adjust.reason} onChange={(e) => setAdjust({ ...adjust, reason: e.target.value })} maxLength={500} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setAdjustTarget(null)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void saveAdjust()} disabled={mutation.busy || adjust.reason.trim().length < 3 || !toIso(adjust.startAt) || !toIso(adjust.endAt)}>{t.costing_save}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

export function CostingEquipmentPanel({ orgId, caseId, can, onChanged }: {
  orgId: string; caseId: string; can: (p: string) => boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const usages = useApi<EquipmentUsage[]>(`/orgs/${orgId}/costing/equipment/usage?caseId=${caseId}`);
  const batches = useApi<SharedBatch[]>(`/orgs/${orgId}/costing/equipment/batches`);
  const jobs = useApi<JobPage>(`/orgs/${orgId}/costing/jobs?pageSize=100`);
  const mutation = useMutation();
  const [usageDialog, setUsageDialog] = useState(false);
  const [batchDialog, setBatchDialog] = useState(false);
  const [notes, setNotes] = useState<Record<string, string>>({});
  const [adjustTarget, setAdjustTarget] = useState<EquipmentUsage | null>(null);
  const [form, setForm] = useState({
    equipmentId: '', workDate: today(), startAt: localInput(-60), endAt: localInput(0),
    setupMinutes: '10', runtimeMinutes: '50', note: '', opKey: `use-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
  });
  const [adjust, setAdjust] = useState({ startAt: localInput(-60), endAt: localInput(0), setupMinutes: '10', runtimeMinutes: '50', note: '', reason: '' });
  const [batchForm, setBatchForm] = useState({
    equipmentId: '', workDate: today(), startAt: localInput(-60), endAt: localInput(0), setupMinutes: '10', runtimeMinutes: '50',
    method: 'ProRataQuantity', note: '', opKey: `batch-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`,
    allocations: [{ caseId: '', quantity: '1', runtimeMinutes: '' }, { caseId: '', quantity: '1', runtimeMinutes: '' }],
  });
  const jobOptions = jobs.data?.items ?? [];

  async function createUsage() {
    const body = {
      caseId, taskId: null, operationId: null, workcenterId: null, equipmentId: form.equipmentId.trim(),
      workDate: form.workDate, startedAtUtc: toIso(form.startAt), endedAtUtc: toIso(form.endAt),
      setupMinutes: Number(form.setupMinutes), runtimeMinutes: Number(form.runtimeMinutes),
      note: form.note.trim() || null, opKey: form.opKey,
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/equipment/usage`, { method: 'POST', body: JSON.stringify(body) }), () => {
      usages.refresh(); onChanged(); setUsageDialog(false);
      setForm((f) => ({ ...f, note: '', opKey: `use-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function decideUsage(id: string, rv: string | null | undefined, approve: boolean) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/equipment/usage/${id}/${approve ? 'approve' : 'reject'}`, {
      method: 'POST', body: JSON.stringify({ note: (notes[id] ?? '').trim() || null, expectedRowVersion: rv }),
    }), () => { usages.refresh(); onChanged(); });
  }
  async function saveAdjust() {
    if (!adjustTarget) return;
    const body = {
      startedAtUtc: toIso(adjust.startAt), endedAtUtc: toIso(adjust.endAt),
      setupMinutes: Number(adjust.setupMinutes), runtimeMinutes: Number(adjust.runtimeMinutes),
      note: adjust.note.trim() || null, reason: adjust.reason.trim(),
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/equipment/usage/${adjustTarget.usageId}/adjust`, { method: 'POST', body: JSON.stringify(body) }), () => {
      usages.refresh(); onChanged(); setAdjustTarget(null);
    });
  }
  async function createBatch() {
    const body = {
      equipmentId: batchForm.equipmentId.trim(), workcenterId: null, workDate: batchForm.workDate,
      startedAtUtc: toIso(batchForm.startAt), endedAtUtc: toIso(batchForm.endAt),
      setupMinutes: Number(batchForm.setupMinutes), runtimeMinutes: Number(batchForm.runtimeMinutes),
      allocationMethod: batchForm.method, note: batchForm.note.trim() || null, opKey: batchForm.opKey,
      allocations: batchForm.allocations.filter((a) => a.caseId).map((a) => ({
        caseId: a.caseId, taskId: null, quantity: Number(a.quantity || '0'),
        runtimeMinutes: a.runtimeMinutes.trim() === '' ? null : Number(a.runtimeMinutes),
      })),
    };
    await mutation.run(() => api(`/orgs/${orgId}/costing/equipment/batches`, { method: 'POST', body: JSON.stringify(body) }), () => {
      batches.refresh(); onChanged(); setBatchDialog(false);
      setBatchForm((f) => ({ ...f, note: '', opKey: `batch-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` }));
    });
  }
  async function decideBatch(id: string, rv: string | null | undefined, approve: boolean) {
    await mutation.run(() => api(`/orgs/${orgId}/costing/equipment/batches/${id}/${approve ? 'approve' : 'reject'}`, {
      method: 'POST', body: JSON.stringify({ note: (notes[id] ?? '').trim() || null, expectedRowVersion: rv }),
    }), () => { batches.refresh(); onChanged(); });
  }
  const approvePerm = can('costing.equipment.approve');
  const recordPerm = can('costing.equipment.record');
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.costing_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.costing_equip_title} hint={t.costing_equip_hint}
        action={recordPerm ? <Button type="button" onClick={() => setUsageDialog(true)}>{t.costing_equip_add}</Button> : null}>
        {usages.error && !usages.data ? <ErrorBox error={usages.error} onRetry={usages.refresh} /> : null}
        {usages.loading && !usages.data ? <Skeleton lines={3} /> : null}
        {usages.data && usages.data.length === 0 ? <p className="text-sm st-mute">{t.costing_equip_empty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(usages.data ?? []).map((u) => (
            <li key={`${u.usageId}:${u.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{u.equipmentName ?? u.equipmentId} · {num(u.setupMinutes, lang, 0)}+{num(u.runtimeMinutes, lang, 0)} {t.costing_labor_minutes}</div>
                  <div className="text-xs st-mute">{dateText(u.workDate, lang)} · {u.billableMinutes} min</div>
                  {u.note ? <p className="mt-1 break-words text-xs st-mute">{u.note}</p> : null}
                  {u.rejectionReason ? <p className="mt-1 text-xs tone-err">{u.rejectionReason}</p> : null}
                  {u.adjustmentOfUsageId ? <p className="text-xs st-faint">{t.costing_equip_adjust}: {u.usageId.slice(0, 8)}</p> : null}
                </div>
                <div className="flex flex-wrap items-center gap-1">
                  <Badge tone={toneFor(u.status)}>{label(t, 'state', u.status)}</Badge>
                  {u.missingRate ? <Badge tone="warn">{t.costing_equip_missingRate}</Badge> : null}
                  {u.costEntryId ? <Badge tone="ok">{t.costing_equip_approve}</Badge> : null}
                </div>
              </div>
              {u.status === 'PendingApproval' && approvePerm ? (
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={notes[u.usageId] ?? ''} onChange={(e) => setNotes((n) => ({ ...n, [u.usageId]: e.target.value }))} /></Field></div>
                  <Button type="button" onClick={() => void decideUsage(u.usageId, u.rowVersion, true)}>{t.costing_equip_approve}</Button>
                  <Button type="button" onClick={() => void decideUsage(u.usageId, u.rowVersion, false)}>{t.costing_equip_reject}</Button>
                </div>
              ) : null}
              {u.status === 'Approved' && recordPerm ? (
                <div className="mt-2">
                  <Button type="button" onClick={() => { setAdjustTarget(u); setAdjust({ ...adjust, note: u.note ?? '', reason: '' }); }}>{t.costing_equip_adjust}</Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.costing_equip_batches} hint={t.costing_equip_hint}
        action={recordPerm ? <Button type="button" onClick={() => setBatchDialog(true)}>{t.costing_equip_batchAdd}</Button> : null}>
        {batches.error && !batches.data ? <ErrorBox error={batches.error} onRetry={batches.refresh} /> : null}
        {batches.loading && !batches.data ? <Skeleton lines={3} /> : null}
        {batches.data && batches.data.length === 0 ? <p className="text-sm st-mute">{t.costing_equip_batchEmpty}</p> : null}
        <ul className="flex flex-col gap-2">
          {(batches.data ?? []).map((b) => (
            <li key={`${b.batchId}:${b.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{b.equipmentName ?? b.equipmentId} · {label(t, 'alloc', b.allocationMethod)}</div>
                  <div className="text-xs st-mute">{dateText(b.workDate, lang)} · {b.setupMinutes}+{b.runtimeMinutes} min · {t.costing_equip_batchQty}: {num(b.totalQuantity, lang, 4)}</div>
                  {b.note ? <p className="text-xs st-mute">{b.note}</p> : null}
                </div>
                <div className="flex flex-wrap gap-1">
                  <Badge tone={toneFor(b.status)}>{label(t, 'state', b.status)}</Badge>
                  {b.missingRate ? <Badge tone="warn">{t.costing_equip_missingRate}</Badge> : null}
                </div>
              </div>
              <div className="mt-2">
                <ScopeTable label={t.costing_equip_batches}>
                  <thead><tr><th className={TH}>{t.costing_case}</th><th className={TH}>{t.costing_equip_batchQty}</th><th className={TH}>{t.costing_equip_batchRuntime}</th><th className={TH}>{t.costing_entries_amount}</th></tr></thead>
                  <tbody>
                    {b.allocations.map((a) => (
                      <tr key={a.allocationId}>
                        <td className={TD}>{a.caseNumber}</td><td className={`${TD} tnum`}>{num(a.quantity, lang, 4)}</td>
                        <td className={`${TD} tnum`}>{a.runtimeMinutes == null ? '—' : num(a.runtimeMinutes, lang)}</td>
                        <td className={`${TD} tnum`}>{money(a.allocatedCost, 'USD', lang)}</td>
                      </tr>
                    ))}
                  </tbody>
                </ScopeTable>
              </div>
              {b.status === 'PendingApproval' && approvePerm ? (
                <div className="mt-2 flex flex-wrap items-end gap-2">
                  <div className="min-w-[12rem] flex-1"><Field label={t.costing_note}><TextInput value={notes[b.batchId] ?? ''} onChange={(e) => setNotes((n) => ({ ...n, [b.batchId]: e.target.value }))} /></Field></div>
                  <Button type="button" onClick={() => void decideBatch(b.batchId, b.rowVersion, true)}>{t.costing_equip_batchApprove}</Button>
                  <Button type="button" onClick={() => void decideBatch(b.batchId, b.rowVersion, false)}>{t.costing_equip_batchReject}</Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      {usageDialog ? (
        <Dialog title={t.costing_equip_add} onClose={() => setUsageDialog(false)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_equip_equipment}><TextInput value={form.equipmentId} onChange={(e) => setForm({ ...form, equipmentId: e.target.value })} maxLength={36} /></Field>
            <Field label={t.costing_equip_workDate}><TextInput type="date" value={form.workDate} onChange={(e) => setForm({ ...form, workDate: e.target.value })} /></Field>
            <Field label={t.costing_equip_start}><TextInput type="datetime-local" value={form.startAt} onChange={(e) => setForm({ ...form, startAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_end}><TextInput type="datetime-local" value={form.endAt} onChange={(e) => setForm({ ...form, endAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_setup}><TextInput type="number" min="0" value={form.setupMinutes} onChange={(e) => setForm({ ...form, setupMinutes: e.target.value })} /></Field>
            <Field label={t.costing_equip_runtime}><TextInput type="number" min="0" value={form.runtimeMinutes} onChange={(e) => setForm({ ...form, runtimeMinutes: e.target.value })} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_equip_note}><TextArea rows={2} value={form.note} onChange={(e) => setForm({ ...form, note: e.target.value })} maxLength={1000} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setUsageDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void createUsage()} disabled={mutation.busy || !form.equipmentId.trim() || !toIso(form.startAt) || !toIso(form.endAt)}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {adjustTarget ? (
        <Dialog title={t.costing_equip_adjust} onClose={() => setAdjustTarget(null)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_equip_start}><TextInput type="datetime-local" value={adjust.startAt} onChange={(e) => setAdjust({ ...adjust, startAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_end}><TextInput type="datetime-local" value={adjust.endAt} onChange={(e) => setAdjust({ ...adjust, endAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_setup}><TextInput type="number" min="0" value={adjust.setupMinutes} onChange={(e) => setAdjust({ ...adjust, setupMinutes: e.target.value })} /></Field>
            <Field label={t.costing_equip_runtime}><TextInput type="number" min="0" value={adjust.runtimeMinutes} onChange={(e) => setAdjust({ ...adjust, runtimeMinutes: e.target.value })} /></Field>
            <div className="sm:col-span-2"><Field label={t.costing_equip_note}><TextArea rows={2} value={adjust.note} onChange={(e) => setAdjust({ ...adjust, note: e.target.value })} /></Field></div>
            <div className="sm:col-span-2"><Field label={t.costing_equip_adjustReason}><TextInput value={adjust.reason} onChange={(e) => setAdjust({ ...adjust, reason: e.target.value })} maxLength={500} /></Field></div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setAdjustTarget(null)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void saveAdjust()} disabled={mutation.busy || adjust.reason.trim().length < 3 || !toIso(adjust.startAt) || !toIso(adjust.endAt)}>{t.costing_save}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {batchDialog ? (
        <Dialog title={t.costing_equip_batchAdd} onClose={() => setBatchDialog(false)} wide>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.costing_equip_equipment}><TextInput value={batchForm.equipmentId} onChange={(e) => setBatchForm({ ...batchForm, equipmentId: e.target.value })} maxLength={36} /></Field>
            <Field label={t.costing_equip_workDate}><TextInput type="date" value={batchForm.workDate} onChange={(e) => setBatchForm({ ...batchForm, workDate: e.target.value })} /></Field>
            <Field label={t.costing_equip_start}><TextInput type="datetime-local" value={batchForm.startAt} onChange={(e) => setBatchForm({ ...batchForm, startAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_end}><TextInput type="datetime-local" value={batchForm.endAt} onChange={(e) => setBatchForm({ ...batchForm, endAt: e.target.value })} /></Field>
            <Field label={t.costing_equip_setup}><TextInput type="number" min="0" value={batchForm.setupMinutes} onChange={(e) => setBatchForm({ ...batchForm, setupMinutes: e.target.value })} /></Field>
            <Field label={t.costing_equip_runtime}><TextInput type="number" min="0" value={batchForm.runtimeMinutes} onChange={(e) => setBatchForm({ ...batchForm, runtimeMinutes: e.target.value })} /></Field>
            <Field label={t.costing_equip_batchMethod}><Select value={batchForm.method} onChange={(e) => setBatchForm({ ...batchForm, method: e.target.value })}>{BATCH_METHODS.map((m) => <option key={m} value={m}>{label(t, 'alloc', m)}</option>)}</Select></Field>
            <Field label={t.costing_equip_note}><TextInput value={batchForm.note} onChange={(e) => setBatchForm({ ...batchForm, note: e.target.value })} maxLength={1000} /></Field>
            <div className="sm:col-span-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-sm font-semibold">{t.costing_equip_batches}</h3>
                <Button type="button" onClick={() => setBatchForm((f) => ({ ...f, allocations: [...f.allocations, { caseId: '', quantity: '1', runtimeMinutes: '' }] }))}>{t.costing_equip_batchAddAlloc}</Button>
              </div>
              {batchForm.allocations.map((a, i) => (
                <div key={i} className="mt-2 grid grid-cols-1 gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 sm:grid-cols-3">
                  <Field label={t.costing_equip_batchCase}>
                    <Select value={a.caseId} onChange={(e) => setBatchForm((f) => ({ ...f, allocations: f.allocations.map((x, idx) => idx === i ? { ...x, caseId: e.target.value } : x) }))}>
                      <option value="">{t.costing_na}</option>
                      {jobOptions.map((j) => <option key={j.caseId} value={j.caseId}>{j.caseNumber} · {j.productName}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.costing_equip_batchQty}><TextInput type="number" step="0.000001" min="0" value={a.quantity} onChange={(e) => setBatchForm((f) => ({ ...f, allocations: f.allocations.map((x, idx) => idx === i ? { ...x, quantity: e.target.value } : x) }))} /></Field>
                  <Field label={t.costing_equip_batchRuntime}><TextInput type="number" step="0.000001" min="0" value={a.runtimeMinutes} onChange={(e) => setBatchForm((f) => ({ ...f, allocations: f.allocations.map((x, idx) => idx === i ? { ...x, runtimeMinutes: e.target.value } : x) }))} /></Field>
                </div>
              ))}
            </div>
            <div className="flex flex-wrap justify-end gap-2 sm:col-span-2">
              <Button type="button" onClick={() => setBatchDialog(false)}>{t.costing_cancel}</Button>
              <Button type="button" onClick={() => void createBatch()} disabled={mutation.busy || !batchForm.equipmentId.trim() || !toIso(batchForm.startAt) || !toIso(batchForm.endAt) || batchForm.allocations.filter((a) => a.caseId).length < 2}>{t.costing_create}</Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
