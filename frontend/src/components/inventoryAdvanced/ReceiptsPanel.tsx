import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { DateInput } from '../DateInput';
import {
  Button, Dialog, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { GoodsReceipt, GoodsReceiptLine, GoodsReceiptLineInput } from './types';
import {
  CheckField, MutationFeedback, ScopeTable, StatusPill, TD, TH, dateText, dateTimeText,
  itemLabel, money, num, qty, sourceLabel, useItems, useLocations, useWarehouses,
} from './shared';

function todayIso(): string { return new Date().toISOString().slice(0, 10); }
function opKey(): string {
  return typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
}
function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }
function numOrNull(v: string): number | null {
  if (v.trim() === '') return null;
  const n = Number(v);
  return Number.isFinite(n) ? n : null;
}

interface LineDraft {
  itemId: string; quantity: string; lotNumber: string; supplierLot: string; manufacturerLot: string;
  expiryDate: string; unitCost: string; currency: string; incomingInspectionRequired: boolean; notes: string;
}
const emptyLine = (): LineDraft => ({
  itemId: '', quantity: '', lotNumber: '', supplierLot: '', manufacturerLot: '', expiryDate: '',
  unitCost: '', currency: 'USD', incomingInspectionRequired: false, notes: '',
});

export function ReceiptsPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const receipts = useApi<{ items: GoodsReceipt[]; total: number }>(`/orgs/${orgId}/inventory-ops/receipts?page=1&pageSize=50`);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [createOpen, setCreateOpen] = useState(false);
  const detail = useApi<GoodsReceipt>(selectedId ? `/orgs/${orgId}/inventory-ops/receipts/${selectedId}` : null);
  const canReceive = can('inventory.receive');
  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_grc_title} hint={t.ai_grc_hint}
        action={canReceive ? <Button type="button" onClick={() => setCreateOpen(true)}>{t.ai_grc_create}</Button> : null}>
        {receipts.loading && !receipts.data ? <Skeleton lines={4} /> : null}
        {receipts.error ? <ErrorBox error={receipts.error} onRetry={receipts.refresh} /> : null}
        {receipts.data && receipts.data.items.length === 0 ? <Empty>{t.ai_grc_noReceipts}</Empty> : null}
        <ul className="flex flex-col gap-1.5">
          {(receipts.data?.items ?? []).map((r) => (
            <li key={`${r.receiptId}:${r.rowVersion ?? ''}`}>
              <button type="button" aria-expanded={selectedId === r.receiptId}
                onClick={() => setSelectedId(selectedId === r.receiptId ? null : r.receiptId)}
                className={`min-h-[44px] w-full min-w-0 rounded-[var(--r-md)] border bg-[var(--surface)] p-2.5 text-start transition-colors hover:border-[var(--accent)] ${selectedId === r.receiptId ? 'border-[var(--accent)]' : 'border-[var(--border)]'}`}>
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="break-words text-sm font-semibold">{r.reference} <span className="font-normal st-mute">· {sourceLabel(t, r.sourceType)}</span></span>
                  <StatusPill code={r.status} />
                </span>
                <span className="mt-1 block break-words text-xs st-mute">
                  {r.locationName} · {dateText(r.receiptDate, lang)} · {r.lines.length} {t.ai_grc_lines}
                  {r.sourceReference ? ` · ${r.sourceReference}` : ''}
                </span>
              </button>
            </li>
          ))}
        </ul>
      </Section>

      {selectedId ? (
        <Section title={t.ai_grc_detail}>
          {detail.loading && !detail.data ? <Skeleton lines={5} /> : null}
          {detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : null}
          {detail.data ? (
            <ReceiptDetail key={`${detail.data.receiptId}:${detail.data.rowVersion ?? ''}:${detail.data.status}`}
              orgId={orgId} receipt={detail.data} canReceive={canReceive} canApprove={can('inventory.receipt.approve')}
              onChanged={() => { detail.refresh(); receipts.refresh(); }} />
          ) : null}
        </Section>
      ) : <p className="text-sm st-mute">{t.ai_grc_select}</p>}

      {createOpen ? <CreateReceiptDialog orgId={orgId} onClose={() => setCreateOpen(false)}
        onCreated={(id) => { receipts.refresh(); setSelectedId(id); }} /> : null}
    </div>
  );
}

function ReceiptDetail({ orgId, receipt, canReceive, canApprove, onChanged }: {
  orgId: string; receipt: GoodsReceipt; canReceive: boolean; canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [receiveQty, setReceiveQty] = useState<Record<string, string>>(() =>
    Object.fromEntries(receipt.lines.map((l) => [l.lineId, String(Math.max(0, l.quantity - l.receivedQuantity))])));
  const [certRef, setCertRef] = useState<Record<string, string>>({});
  const [decisionNote, setDecisionNote] = useState('');
  const canSubmit = receipt.status === 'Draft' && canReceive;
  const canReceiveNow = (receipt.status === 'Receiving' || receipt.status === 'PartiallyReceived') && canReceive;
  const awaiting = receipt.lines.some((l) => l.inspectionState === 'AwaitingInspection');

  async function receive() {
    if (mutation.busy) return;
    const lines = receipt.lines
      .map((l) => ({ lineId: l.lineId, quantity: Number(receiveQty[l.lineId] ?? '0') }))
      .filter((l) => l.quantity > 0)
      .map((l) => ({ lineId: l.lineId, quantity: l.quantity, unit: receipt.lines.find((x) => x.lineId === l.lineId)?.unit ?? null, note: null }));
    if (lines.length === 0) return;
    await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/receipts/${receipt.receiptId}/receive`, {
      method: 'POST', body: JSON.stringify({ lines }),
    }), onChanged);
  }

  async function decideLine(line: GoodsReceiptLine, accept: boolean) {
    if (mutation.busy) return;
    await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/receipts/${receipt.receiptId}/lines/${line.lineId}/${accept ? 'accept' : 'reject'}`, {
      method: 'POST',
      body: JSON.stringify({ note: textOrNull(decisionNote), inspectionReference: textOrNull(certRef[line.lineId] ?? '') }),
    }), onChanged);
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="flex flex-wrap items-center gap-2 text-xs st-mute">
        <span className="font-mono font-semibold" dir="ltr">{receipt.reference}</span>
        <StatusPill code={receipt.status} />
        <span>{receipt.locationName}</span>
        <span>{dateText(receipt.receiptDate, lang)}</span>
        {receipt.createdByName ? <span>{receipt.createdByName}</span> : null}
        {receipt.createdAtUtc ? <span>{dateTimeText(receipt.createdAtUtc, lang)}</span> : null}
      </div>
      {receipt.notes ? <p className="break-words text-xs st-mute">{receipt.notes}</p> : null}
      <div className="flex flex-wrap gap-2">
        {canSubmit ? (
          <Button type="button" disabled={mutation.busy} onClick={() => {
            void mutation.run(() => api(`/orgs/${orgId}/inventory-ops/receipts/${receipt.receiptId}/submit`, { method: 'POST' }), onChanged);
          }}>{t.ai_grc_submit}</Button>
        ) : null}
      </div>
      <ScopeTable label={t.ai_grc_lines}>
        <thead>
          <tr>
            <th className={TH}>#</th><th className={TH}>{t.ai_item}</th><th className={TH}>{t.ai_quantity}</th>
            <th className={TH}>{t.ai_grc_receivedQty}</th><th className={TH}>{t.ai_grc_acceptedQty}</th>
            <th className={TH}>{t.ai_grc_rejectedQty}</th><th className={TH}>{t.ai_grc_lot}</th>
            <th className={TH}>{t.ai_expiry}</th><th className={TH}>{t.ai_grc_inspectionState}</th><th className={TH}>{t.ai_grc_unitCost}</th>
          </tr>
        </thead>
        <tbody>
          {receipt.lines.map((l) => (
            <tr key={l.lineId}>
              <td className={TD}>{l.lineNumber}</td>
              <td className={TD}><span className="font-mono" dir="ltr">{l.itemSku}</span> {l.itemName}</td>
              <td className={`${TD} tnum`}>{qty(l.quantity, l.unit, lang)}</td>
              <td className={`${TD} tnum`}>{num(l.receivedQuantity, lang)}</td>
              <td className={`${TD} tnum`}>{num(l.acceptedQuantity, lang)}</td>
              <td className={`${TD} tnum`}>{num(l.rejectedQuantity, lang)}</td>
              <td className={TD}><span className="font-mono" dir="ltr">{l.lotNumber ?? '—'}</span>{l.manufacturerLot ? <span className="block st-faint">{l.manufacturerLot}</span> : null}</td>
              <td className={TD}>{dateText(l.expiryDate, lang)}</td>
              <td className={TD}><StatusPill code={l.inspectionState} />{l.lotStatus ? <span className="mt-1 block"><StatusPill code={l.lotStatus} /></span> : null}</td>
              <td className={`${TD} tnum`}>{l.unitCost != null ? money(l.unitCost, l.currency, lang) : '—'}</td>
            </tr>
          ))}
        </tbody>
      </ScopeTable>

      {canReceiveNow ? (
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <p className="text-sm font-semibold">{t.ai_grc_receive}</p>
          <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {receipt.lines.filter((l) => l.quantity - l.receivedQuantity > 0).map((l) => (
              <Field key={l.lineId} label={`${t.ai_grc_receiveQty} · ${l.itemSku} (${l.unit})`}>
                <TextInput inputMode="decimal" value={receiveQty[l.lineId] ?? ''} onChange={(e) => setReceiveQty((p) => ({ ...p, [l.lineId]: e.target.value }))} />
              </Field>
            ))}
          </div>
          <div className="mt-2 flex justify-end">
            <Button type="button" disabled={mutation.busy} onClick={() => void receive()}>{t.ai_grc_receive}</Button>
          </div>
        </div>
      ) : null}

      {canApprove && awaiting ? (
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <p className="text-sm font-semibold">{t.ai_grc_inspectionState}</p>
          <div className="mt-2">
            <Field label={`${t.ai_grc_inspectionRef} / ${t.ai_note}`}>
              <TextInput value={decisionNote} onChange={(e) => setDecisionNote(e.target.value)} maxLength={500} />
            </Field>
          </div>
          <ul className="mt-2 flex flex-col gap-2">
            {receipt.lines.filter((l) => l.inspectionState === 'AwaitingInspection').map((l) => (
              <li key={l.lineId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
                <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                  <span className="font-semibold">{l.itemSku} · {l.lotNumber ?? '—'} · {qty(l.receivedQuantity, l.unit, lang)}</span>
                </div>
                <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-[1fr_auto_auto] sm:items-end">
                  <Field label={t.ai_grc_inspectionRef}>
                    <TextInput value={certRef[l.lineId] ?? ''} onChange={(e) => setCertRef((p) => ({ ...p, [l.lineId]: e.target.value }))} maxLength={100} />
                  </Field>
                  <Button type="button" disabled={mutation.busy} onClick={() => void decideLine(l, true)}>{t.ai_grc_acceptLine}</Button>
                  <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void decideLine(l, false)}>{t.ai_grc_rejectLine}</SecondaryButton>
                </div>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}

function CreateReceiptDialog({ orgId, onClose, onCreated }: {
  orgId: string; onClose: () => void; onCreated: (receiptId: string) => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const items = useItems(orgId);
  const locations = useLocations(orgId);
  const warehouses = useWarehouses(orgId);
  const [form, setForm] = useState({
    sourceType: 'Manual', sourceReference: '', supplierReference: '', deliveryReference: '',
    warehouseId: '', locationId: '', receiptDate: todayIso(), notes: '',
  });
  const [lines, setLines] = useState<LineDraft[]>([emptyLine()]);
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) { setForm((p) => ({ ...p, [key]: value })); }
  function updateLine(index: number, patch: Partial<LineDraft>) {
    setLines((prev) => prev.map((l, i) => (i === index ? { ...l, ...patch } : l)));
  }
  const activeLocations = (locations.data ?? []).filter((l) => l.isActive);
  const activeItems = (items.data?.items ?? []).filter((i) => i.isActive);
  const valid = Boolean(form.locationId) && lines.length > 0 && lines.every((l) =>
    Boolean(l.itemId) && Number(l.quantity) > 0);

  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!valid || mutation.busy) return;
    let createdId: string | null = null;
    const payloadLines: GoodsReceiptLineInput[] = lines.map((l) => ({
      itemId: l.itemId, quantity: Number(l.quantity),
      unit: activeItems.find((i) => i.itemId === l.itemId)?.unit ?? null,
      lotNumber: textOrNull(l.lotNumber), supplierLot: textOrNull(l.supplierLot),
      manufacturerLot: textOrNull(l.manufacturerLot), expiryDate: textOrNull(l.expiryDate),
      unitCost: numOrNull(l.unitCost), currency: textOrNull(l.currency),
      incomingInspectionRequired: l.incomingInspectionRequired, notes: textOrNull(l.notes),
    }));
    const ok = await mutation.run(async () => {
      const res = await api<GoodsReceipt>(`/orgs/${orgId}/inventory-ops/receipts`, {
        method: 'POST',
        body: JSON.stringify({
          reference: null, sourceType: form.sourceType, sourceReference: textOrNull(form.sourceReference),
          supplierId: null, supplierReference: textOrNull(form.supplierReference),
          deliveryReference: textOrNull(form.deliveryReference), warehouseId: form.warehouseId || null,
          locationId: form.locationId, receiptDate: form.receiptDate || null, notes: textOrNull(form.notes),
          opKey: opKey(), lines: payloadLines,
        }),
      });
      createdId = res.receiptId;
    });
    if (ok && createdId) { onCreated(createdId); onClose(); }
  }

  return (
    <Dialog title={t.ai_grc_create} onClose={onClose} wide>
      <form className="flex max-h-[70vh] min-w-0 flex-col gap-3 overflow-y-auto pe-1" onSubmit={(e) => void submit(e)}>
        <MutationFeedback mutation={mutation} message={t.ai_saved} />
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
          <Field label={t.ai_grc_sourceType}>
            <Select value={form.sourceType} onChange={(e) => set('sourceType', e.target.value)}>
              {['Manual', 'PurchaseOrder'].map((s) => <option key={s} value={s}>{sourceLabel(t, s)}</option>)}
            </Select>
          </Field>
          <Field label={`${t.ai_grc_sourceRef} (${t.ai_optional})`}><TextInput value={form.sourceReference} onChange={(e) => set('sourceReference', e.target.value)} maxLength={100} /></Field>
          <Field label={`${t.ai_grc_supplierRef} (${t.ai_optional})`}><TextInput value={form.supplierReference} onChange={(e) => set('supplierReference', e.target.value)} maxLength={100} /></Field>
          <Field label={`${t.ai_grc_deliveryRef} (${t.ai_optional})`}><TextInput value={form.deliveryReference} onChange={(e) => set('deliveryReference', e.target.value)} maxLength={100} /></Field>
          <Field label={t.ai_warehouse}>
            <Select value={form.warehouseId} onChange={(e) => set('warehouseId', e.target.value)}>
              <option value="">—</option>
              {(warehouses.data ?? []).map((w) => <option key={w.warehouseId} value={w.warehouseId}>{w.code} · {w.name}</option>)}
            </Select>
          </Field>
          <Field label={t.ai_location}>
            <Select required value={form.locationId} onChange={(e) => set('locationId', e.target.value)}>
              <option value="">{t.ai_select}</option>
              {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
            </Select>
          </Field>
          <Field label={t.ai_grc_receiptDate}>
            <DateInput value={form.receiptDate} onChange={(e) => set('receiptDate', e.target.value)} />
          </Field>
          <div className="sm:col-span-2">
            <Field label={`${t.ai_grc_notes} (${t.ai_optional})`}><TextInput value={form.notes} onChange={(e) => set('notes', e.target.value)} maxLength={1000} /></Field>
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2">
          <p className="text-sm font-semibold">{t.ai_grc_lines}</p>
          <SecondaryButton type="button" onClick={() => setLines((p) => [...p, emptyLine()])}>{t.ai_grc_addLine}</SecondaryButton>
        </div>
        {lines.map((line, index) => {
          const item = activeItems.find((i) => i.itemId === line.itemId);
          return (
            <div key={index} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="text-xs font-semibold">{t.ai_grc_lines} {index + 1}</span>
                {lines.length > 1 ? (
                  <SecondaryButton type="button" onClick={() => setLines((p) => p.filter((_, i) => i !== index))}>{t.ai_remove}</SecondaryButton>
                ) : null}
              </div>
              <div className="mt-2 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
                <Field label={t.ai_item}>
                  <Select required value={line.itemId} onChange={(e) => updateLine(index, { itemId: e.target.value })}>
                    <option value="">{t.ai_select}</option>
                    {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
                  </Select>
                </Field>
                <Field label={`${t.ai_quantity} (${item?.unit ?? t.ai_unit})`}>
                  <TextInput required inputMode="decimal" value={line.quantity} onChange={(e) => updateLine(index, { quantity: e.target.value })} />
                </Field>
                <Field label={`${t.ai_grc_lot} (${t.ai_optional})`}><TextInput value={line.lotNumber} onChange={(e) => updateLine(index, { lotNumber: e.target.value })} maxLength={50} /></Field>
                <Field label={`${t.ai_grc_supplierLot} (${t.ai_optional})`}><TextInput value={line.supplierLot} onChange={(e) => updateLine(index, { supplierLot: e.target.value })} maxLength={50} /></Field>
                <Field label={`${t.ai_grc_manufacturerLot} (${t.ai_optional})`}><TextInput value={line.manufacturerLot} onChange={(e) => updateLine(index, { manufacturerLot: e.target.value })} maxLength={50} /></Field>
                <Field label={`${t.ai_grc_expiryDate} (${t.ai_optional})`}>
                  <DateInput value={line.expiryDate} onChange={(e) => updateLine(index, { expiryDate: e.target.value })} />
                </Field>
                <Field label={`${t.ai_grc_unitCost} (${t.ai_optional})`}><TextInput inputMode="decimal" value={line.unitCost} onChange={(e) => updateLine(index, { unitCost: e.target.value })} /></Field>
                <Field label={t.ai_grc_currency}><TextInput value={line.currency} onChange={(e) => updateLine(index, { currency: e.target.value.toUpperCase() })} maxLength={3} /></Field>
                <div className="flex items-end">
                  <CheckField label={t.ai_grc_incomingInspection} checked={line.incomingInspectionRequired} onChange={(v) => updateLine(index, { incomingInspectionRequired: v })} />
                </div>
              </div>
              <div className="mt-2">
                <Field label={`${t.ai_grc_lineNotes} (${t.ai_optional})`}><TextInput value={line.notes} onChange={(e) => updateLine(index, { notes: e.target.value })} maxLength={500} /></Field>
              </div>
            </div>
          );
        })}
        {!valid ? <p className="text-xs st-mute">{t.ai_grc_atLeastOneLine}</p> : null}
        <div className="flex flex-wrap justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose}>{t.ai_cancel}</SecondaryButton>
          <Button type="submit" disabled={mutation.busy || !valid}>{t.ai_grc_create}</Button>
        </div>
      </form>
    </Dialog>
  );
}
