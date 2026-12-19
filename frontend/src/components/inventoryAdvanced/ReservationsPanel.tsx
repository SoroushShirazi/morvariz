import { useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { AdvancedLot, AvailabilityEvaluation, ReservationRequest } from './types';
import {
  CheckField, MutationFeedback, ScopeTable, StatusPill, TD, TH, itemLabel, num, policyLabel,
  qty, useItems, useWarehouses,
} from './shared';

function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }
function opKey(): string {
  return typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
}

export function ReservationsPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const items = useItems(orgId);
  const warehouses = useWarehouses(orgId);
  const requests = useApi<{ items: ReservationRequest[]; total: number }>(`/orgs/${orgId}/inventory-ops/reservations?page=1&pageSize=50`);
  const [evalForm, setEvalForm] = useState({ itemId: '', quantity: '', policy: 'Fefo', warehouseId: '', specificLotId: '', specificReason: '' });
  const [evaluation, setEvaluation] = useState<AvailabilityEvaluation | null>(null);
  const evalLots = useApi<{ items: AdvancedLot[]; total: number }>(evalForm.itemId
    ? `/orgs/${orgId}/inventory-ops/batches?itemId=${evalForm.itemId}&includeExpired=true&page=1&pageSize=100` : null);
  const evalMutation = useMutation();
  const [createForm, setCreateForm] = useState({
    reference: '', itemId: '', quantity: '', policy: 'Fefo', warehouseId: '', specificLotId: '',
    specificReason: '', caseId: '', taskId: '', allocateNow: true, note: '',
  });
  const createLots = useApi<{ items: AdvancedLot[]; total: number }>(createForm.itemId
    ? `/orgs/${orgId}/inventory-ops/batches?itemId=${createForm.itemId}&includeExpired=true&page=1&pageSize=100` : null);
  const cases = useApi<{ items: { caseId: string; caseNumber: string }[]; total: number }>(
    can('cases.read') ? `/orgs/${orgId}/cases?includeClosed=false&page=1&pageSize=100` : null);
  const tasks = useApi<{ items: { taskId: string; title: string }[]; total: number }>(
    can('tasks.read') ? `/orgs/${orgId}/tasks?page=1&pageSize=100` : null);
  const createMutation = useMutation();
  const activeItems = (items.data?.items ?? []).filter((i) => i.isActive);
  const evalItem = activeItems.find((i) => i.itemId === evalForm.itemId);
  const createItem = activeItems.find((i) => i.itemId === createForm.itemId);
  const [expanded, setExpanded] = useState<string | null>(null);

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  function setEval<K extends keyof typeof evalForm>(key: K, value: (typeof evalForm)[K]) {
    setEvalForm((p) => ({ ...p, [key]: value, ...(key === 'itemId' ? { specificLotId: '' } : {}) }));
  }
  function setCreate<K extends keyof typeof createForm>(key: K, value: (typeof createForm)[K]) {
    setCreateForm((p) => ({ ...p, [key]: value, ...(key === 'itemId' ? { specificLotId: '' } : {}) }));
  }

  async function evaluate(e: FormEvent) {
    e.preventDefault();
    if (evalMutation.busy || !evalForm.itemId || !(Number(evalForm.quantity) > 0)) return;
    await evalMutation.run(async () => {
      const res = await api<AvailabilityEvaluation>(`/orgs/${orgId}/inventory-ops/availability/evaluate`, {
        method: 'POST',
        body: JSON.stringify({
          itemId: evalForm.itemId, quantity: Number(evalForm.quantity), unit: evalItem?.unit ?? null,
          policy: evalForm.policy, warehouseId: evalForm.warehouseId || null,
          specificLotId: evalForm.specificLotId || null, specificReason: textOrNull(evalForm.specificReason),
        }),
      });
      setEvaluation(res);
    });
  }

  async function createRequest(e: FormEvent) {
    e.preventDefault();
    if (createMutation.busy || !createForm.itemId || !(Number(createForm.quantity) > 0)) return;
    if (createForm.policy === 'SpecificBatch' && !createForm.specificLotId) return;
    const ok = await createMutation.run(() => api(`/orgs/${orgId}/inventory-ops/reservations`, {
      method: 'POST',
      body: JSON.stringify({
        reference: textOrNull(createForm.reference), itemId: createForm.itemId,
        quantity: Number(createForm.quantity), unit: createItem?.unit ?? null,
        caseId: createForm.caseId || null, taskId: createForm.taskId || null,
        warehouseId: createForm.warehouseId || null, requiredAtUtc: null,
        policy: createForm.policy, specificLotId: createForm.specificLotId || null,
        specificReason: textOrNull(createForm.specificReason), note: textOrNull(createForm.note),
        opKey: opKey(), allocateNow: createForm.allocateNow,
      }),
    }), () => requests.refresh());
    if (ok) {
      setCreateForm((p) => ({ ...p, reference: '', quantity: '', specificLotId: '', specificReason: '', note: '' }));
    }
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_rv_title} hint={t.ai_rv_hint}>
        <div className="grid min-w-0 grid-cols-1 gap-4 xl:grid-cols-2">
          <div className="min-w-0">
            <p className="mb-2 text-sm font-semibold">{t.ai_rv_evalTitle}</p>
            <form className="flex flex-col gap-3" onSubmit={(e) => void evaluate(e)}>
              <MutationFeedback mutation={evalMutation} />
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div className="sm:col-span-2">
                  <Field label={t.ai_rv_item}>
                    <Select required value={evalForm.itemId} onChange={(e) => setEval('itemId', e.target.value)}>
                      <option value="">{t.ai_select}</option>
                      {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
                    </Select>
                  </Field>
                </div>
                <Field label={`${t.ai_rv_qty} (${evalItem?.unit ?? t.ai_unit})`}>
                  <TextInput required inputMode="decimal" value={evalForm.quantity} onChange={(e) => setEval('quantity', e.target.value)} />
                </Field>
                <Field label={t.ai_rv_policy}>
                  <Select value={evalForm.policy} onChange={(e) => setEval('policy', e.target.value)}>
                    {['Fefo', 'Fifo', 'SpecificBatch'].map((p) => <option key={p} value={p}>{policyLabel(t, p)}</option>)}
                  </Select>
                </Field>
                <Field label={t.ai_rv_warehouse}>
                  <Select value={evalForm.warehouseId} onChange={(e) => setEval('warehouseId', e.target.value)}>
                    <option value="">{t.ai_all}</option>
                    {(warehouses.data ?? []).filter((w) => w.status === 'Active').map((w) => (
                      <option key={w.warehouseId} value={w.warehouseId}>{w.code} · {w.name}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.ai_rv_specificLot}>
                  <Select value={evalForm.specificLotId} onChange={(e) => setEval('specificLotId', e.target.value)} disabled={!evalForm.itemId}>
                    <option value="">{t.ai_select}</option>
                    {(evalLots.data?.items ?? []).map((l) => (
                      <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {num(l.available, lang)} {l.itemUnit}</option>
                    ))}
                  </Select>
                </Field>
                <div className="sm:col-span-2">
                  <Field label={`${t.ai_rv_specificReason} (${t.ai_optional})`}>
                    <TextInput value={evalForm.specificReason} onChange={(e) => setEval('specificReason', e.target.value)} maxLength={300} />
                  </Field>
                </div>
              </div>
              <div className="flex justify-end">
                <Button type="submit" disabled={evalMutation.busy}>{t.ai_rv_evaluate}</Button>
              </div>
            </form>
          </div>

          <div className="min-w-0">
            <p className="mb-2 text-sm font-semibold">{t.ai_rv_createTitle}</p>
            <form className="flex flex-col gap-3" onSubmit={(e) => void createRequest(e)}>
              <MutationFeedback mutation={createMutation} message={t.ai_saved} />
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={`${t.ai_rv_reference} (${t.ai_optional})`}>
                  <TextInput value={createForm.reference} onChange={(e) => setCreate('reference', e.target.value)} maxLength={80} />
                </Field>
                <Field label={t.ai_rv_item}>
                  <Select required value={createForm.itemId} onChange={(e) => setCreate('itemId', e.target.value)}>
                    <option value="">{t.ai_select}</option>
                    {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
                  </Select>
                </Field>
                <Field label={`${t.ai_rv_qty} (${createItem?.unit ?? t.ai_unit})`}>
                  <TextInput required inputMode="decimal" value={createForm.quantity} onChange={(e) => setCreate('quantity', e.target.value)} />
                </Field>
                <Field label={t.ai_rv_policy}>
                  <Select value={createForm.policy} onChange={(e) => setCreate('policy', e.target.value)}>
                    {['Fefo', 'Fifo', 'SpecificBatch'].map((p) => <option key={p} value={p}>{policyLabel(t, p)}</option>)}
                  </Select>
                </Field>
                <Field label={t.ai_rv_warehouse}>
                  <Select value={createForm.warehouseId} onChange={(e) => setCreate('warehouseId', e.target.value)}>
                    <option value="">{t.ai_all}</option>
                    {(warehouses.data ?? []).filter((w) => w.status === 'Active').map((w) => (
                      <option key={w.warehouseId} value={w.warehouseId}>{w.code} · {w.name}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.ai_rv_specificLot}>
                  <Select value={createForm.specificLotId} onChange={(e) => setCreate('specificLotId', e.target.value)} disabled={!createForm.itemId}>
                    <option value="">{t.ai_select}</option>
                    {(createLots.data?.items ?? []).map((l) => (
                      <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {num(l.available, lang)} {l.itemUnit}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.ai_rv_case}>
                  <Select value={createForm.caseId} onChange={(e) => setCreate('caseId', e.target.value)}>
                    <option value="">—</option>
                    {(cases.data?.items ?? []).map((c) => <option key={c.caseId} value={c.caseId}>{c.caseNumber}</option>)}
                  </Select>
                </Field>
                <Field label={`${t.ai_rv_task} (${t.ai_optional})`}>
                  <Select value={createForm.taskId} onChange={(e) => setCreate('taskId', e.target.value)}>
                    <option value="">—</option>
                    {(tasks.data?.items ?? []).map((task) => <option key={task.taskId} value={task.taskId}>{task.title}</option>)}
                  </Select>
                </Field>
                <div className="sm:col-span-2">
                  <Field label={`${t.ai_rv_specificReason} (${t.ai_optional})`}>
                    <TextInput value={createForm.specificReason} onChange={(e) => setCreate('specificReason', e.target.value)} maxLength={300} />
                  </Field>
                </div>
                <div className="sm:col-span-2">
                  <Field label={`${t.ai_note} (${t.ai_optional})`}>
                    <TextArea rows={2} value={createForm.note} onChange={(e) => setCreate('note', e.target.value)} maxLength={1000} />
                  </Field>
                </div>
                <CheckField label={t.ai_rv_allocateNow} checked={createForm.allocateNow} onChange={(v) => setCreate('allocateNow', v)} />
              </div>
              <div className="flex justify-end">
                <Button type="submit" disabled={createMutation.busy || !createForm.itemId || !(Number(createForm.quantity) > 0)
                  || (createForm.policy === 'SpecificBatch' && !createForm.specificLotId)}>{t.ai_rv_create}</Button>
              </div>
            </form>
          </div>
        </div>
      </Section>

      {evaluation ? (
        <Section title={t.ai_rv_evalResult}>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
            <SummaryMini label={t.ai_lot_onHand} value={qty(evaluation.onHand, evaluation.unit, lang)} />
            <SummaryMini label={t.ai_lot_reserved} value={qty(evaluation.reserved, evaluation.unit, lang)} />
            <SummaryMini label={t.ai_lot_quarantined} value={qty(evaluation.quarantined, evaluation.unit, lang)} />
            <SummaryMini label={t.ai_lot_available} value={qty(evaluation.eligibleAvailable, evaluation.unit, lang)} />
            <SummaryMini label={t.ai_rv_shortage} value={qty(evaluation.shortage, evaluation.unit, lang)} tone={evaluation.shortage > 0 ? 'warn' : 'ok'} />
            <SummaryMini label={t.ai_rv_canFulfil} value={evaluation.canFulfil ? t.ai_yes : t.ai_no} tone={evaluation.canFulfil ? 'ok' : 'err'} />
          </div>
          <p className="mt-2 text-xs st-mute">{evaluation.itemSku} · {evaluation.itemName} · {policyLabel(t, evaluation.policy)} · {num(evaluation.requiredBaseQuantity, lang)} {evaluation.unit}</p>
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_rv_eligible}</p>
            {evaluation.eligible.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
              <ScopeTable label={t.ai_rv_eligible}>
                <thead><tr>
                  <th className={TH}>{t.ai_lot_locations}</th><th className={TH}>{t.ai_lot_onHand}</th>
                  <th className={TH}>{t.ai_lot_reserved}</th><th className={TH}>{t.ai_lot_quarantined}</th>
                  <th className={TH}>{t.ai_lot_available}</th><th className={TH}>{t.ai_rv_allocated}</th>
                  <th className={TH}>{t.ai_rv_selectionReason}</th>
                </tr></thead>
                <tbody>
                  {evaluation.eligible.map((c) => (
                    <tr key={`${c.lotId}:${c.locationId}`}>
                      <td className={TD}><span className="font-mono" dir="ltr">{c.lotNumber}</span><span className="block st-faint">{c.locationName}</span></td>
                      <td className={`${TD} tnum`}>{num(c.onHand, lang)}</td>
                      <td className={`${TD} tnum`}>{num(c.reserved, lang)}</td>
                      <td className={`${TD} tnum`}>{num(c.quarantined, lang)}</td>
                      <td className={`${TD} tnum`}>{num(c.available, lang)}</td>
                      <td className={`${TD} tnum`}>{num(c.allocated, lang)}</td>
                      <td className={TD}>{c.selectionReason ?? '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </ScopeTable>
            )}
          </div>
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_rv_excluded}</p>
            {evaluation.excluded.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
              <ul className="flex flex-col gap-1 text-xs">
                {evaluation.excluded.map((x, i) => (
                  <li key={`${x.lotId ?? 'none'}-${x.locationId}-${i}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                    <span className="font-mono" dir="ltr">{x.lotNumber ?? '—'}</span> · {x.locationName ?? '—'} · {t.ai_rv_reason}: {x.reason}
                  </li>
                ))}
              </ul>
            )}
          </div>
          {evaluation.notes.length > 0 ? <ul className="mt-2 list-disc space-y-1 ps-5 text-xs st-mute">{evaluation.notes.map((n, i) => <li key={i}>{n}</li>)}</ul> : null}
        </Section>
      ) : null}

      <Section title={t.ai_rv_listTitle}>
        {requests.loading && !requests.data ? <Skeleton lines={4} /> : null}
        {requests.error ? <ErrorBox error={requests.error} onRetry={requests.refresh} /> : null}
        {requests.data && requests.data.items.length === 0 ? <Empty>{t.ai_rv_noRequests}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(requests.data?.items ?? []).map((r) => (
            <li key={`${r.reservationRequestId}:${r.rowVersion ?? ''}`}
              className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <button type="button" aria-expanded={expanded === r.reservationRequestId}
                  onClick={() => setExpanded(expanded === r.reservationRequestId ? null : r.reservationRequestId)}
                  className="min-h-[44px] min-w-0 grow text-start">
                  <span className="break-words text-sm font-semibold">{r.reference} · <span className="font-mono" dir="ltr">{r.itemSku}</span> {r.itemName}</span>
                  <span className="mt-1 block text-xs st-mute">
                    {t.ai_rv_requiredQty}: {qty(r.requiredQuantity, r.unit, lang)} · {t.ai_rv_allocatedQty}: {qty(r.allocatedQuantity, r.unit, lang)} · {t.ai_rv_shortageQty}: {qty(r.shortageQuantity, r.unit, lang)}
                  </span>
                </button>
                <StatusPill code={r.status} />
              </div>
              {expanded === r.reservationRequestId ? (
                <ReservationActions orgId={orgId} row={r} canReserve={can('inventory.reserve')} onChanged={() => requests.refresh()} />
              ) : null}
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}

function SummaryMini({ label, value, tone }: { label: string; value: string; tone?: 'ok' | 'err' | 'warn' }) {
  const cls = tone === 'ok' ? 'text-[var(--ok)]' : tone === 'err' ? 'text-[var(--err)]' : tone === 'warn' ? 'text-[var(--warn)]' : '';
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
      <div className="break-words text-xs st-mute">{label}</div>
      <div className={`tnum mt-1 break-words text-sm font-bold ${cls}`}>{value}</div>
    </div>
  );
}

function ReservationActions({ orgId, row, canReserve, onChanged }: {
  orgId: string; row: ReservationRequest; canReserve: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [reason, setReason] = useState('');
  const closed = ['Released', 'Cancelled', 'Consumed', 'Expired'].includes(row.status);
  const fullyAllocated = row.allocatedQuantity >= row.requiredQuantity - 0.0001;
  const canAllocate = canReserve && !closed && !fullyAllocated && row.selectionPolicy !== 'SpecificBatch';
  const canConfirm = canReserve && (row.status === 'Allocated' || row.status === 'PartiallyAllocated');
  const canRelease = canReserve && !closed;
  const reasonOk = reason.trim().length >= 3;

  async function act(path: string, body: Record<string, unknown>) {
    if (mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/reservations/${row.reservationRequestId}/${path}`, {
      method: 'POST', body: JSON.stringify(body),
    }), onChanged);
    if (ok) setReason('');
  }

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="grid grid-cols-1 gap-1 text-xs st-mute sm:grid-cols-2">
        <span>{t.ai_rv_effectiveStatus}: {row.effectiveStatus}</span>
        <span>{t.ai_rv_policy}: {policyLabel(t, row.selectionPolicy)}</span>
        {row.caseNumber ? <span>{t.ai_rv_case}: {row.caseNumber}</span> : null}
        {row.note ? <span>{t.ai_note}: {row.note}</span> : null}
      </div>
      <p className="mt-2 text-xs font-semibold">{t.ai_rv_allocations}</p>
      {row.allocations.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
        <ul className="mt-1 flex flex-col gap-1 text-xs">
          {row.allocations.map((a) => (
            <li key={a.allocationId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
              <span className="font-mono" dir="ltr">{a.lotNumber ?? '—'}</span> · {a.locationName} · {qty(a.quantity, a.unit, lang)}
              {' · '}{policyLabel(t, a.appliedPolicy)} · <StatusPill code={a.reservationStatus} />
              <span className="block break-words st-mute">{a.selectionReason}</span>
            </li>
          ))}
        </ul>
      )}
      {canReserve ? (
        <div className="mt-3 flex flex-col gap-2">
          <Field label={`${t.ai_reason} (${t.ai_optional})`}>
            <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} />
          </Field>
          <div className="flex flex-wrap gap-2">
            {canAllocate ? (
              <Button type="button" disabled={mutation.busy} onClick={() => void act('allocate', {
                policy: row.selectionPolicy, specificLotId: null, specificReason: null, note: null,
              })}>{t.ai_rv_allocate}</Button>
            ) : null}
            {canConfirm ? (
              <Button type="button" disabled={mutation.busy} onClick={() => void act('confirm', {
                reason: textOrNull(reason), expectedRowVersion: row.rowVersion ?? null,
              })}>{t.ai_rv_confirm}</Button>
            ) : null}
            {canRelease ? (
              <>
                <SecondaryButton type="button" disabled={mutation.busy || !reasonOk} onClick={() => void act('release', {
                  reason, expectedRowVersion: row.rowVersion ?? null,
                })}>{t.ai_rv_release}</SecondaryButton>
                <SecondaryButton type="button" disabled={mutation.busy || !reasonOk} onClick={() => void act('cancel', {
                  reason, expectedRowVersion: row.rowVersion ?? null,
                })}>{t.ai_rv_cancel}</SecondaryButton>
              </>
            ) : null}
          </div>
        </div>
      ) : null}
    </div>
  );
}
