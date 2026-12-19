import { useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { AdvancedLot, StockAdjustment, StockTransfer } from './types';
import {
  MutationFeedback, StatusPill, dateTimeText, itemLabel, num, qty, useItems, useLocations,
} from './shared';

function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }
function opKey(): string {
  return typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
}

export function OperationsPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const items = useItems(orgId);
  const locations = useLocations(orgId);
  const transfers = useApi<{ items: StockTransfer[]; total: number }>(`/orgs/${orgId}/inventory-ops/transfers?page=1&pageSize=50`);
  const adjustments = useApi<{ items: StockAdjustment[]; total: number }>(`/orgs/${orgId}/inventory-ops/adjustments?page=1&pageSize=50`);
  const [trForm, setTrForm] = useState({
    sourceLocationId: '', destinationLocationId: '', itemId: '', lotId: '', quantity: '', notes: '',
  });
  const [adjForm, setAdjForm] = useState({
    itemId: '', lotId: '', locationId: '', newQuantity: '', reasonCategory: 'Reconciliation', reason: '', evidenceReference: '',
  });
  const transferLots = useApi<{ items: AdvancedLot[]; total: number }>(trForm.itemId
    ? `/orgs/${orgId}/inventory-ops/batches?itemId=${trForm.itemId}&includeExpired=true&page=1&pageSize=100` : null);
  const adjustLots = useApi<{ items: AdvancedLot[]; total: number }>(adjForm.itemId
    ? `/orgs/${orgId}/inventory-ops/batches?itemId=${adjForm.itemId}&includeExpired=true&page=1&pageSize=100` : null);
  const trMutation = useMutation();
  const adjMutation = useMutation();
  const [expandedTr, setExpandedTr] = useState<string | null>(null);
  const [expandedAdj, setExpandedAdj] = useState<string | null>(null);
  const activeItems = (items.data?.items ?? []).filter((i) => i.isActive);
  const activeLocations = (locations.data ?? []).filter((l) => l.isActive);
  const trItem = activeItems.find((i) => i.itemId === trForm.itemId);
  const adjItem = activeItems.find((i) => i.itemId === adjForm.itemId);
  const canAdjust = can('inventory.adjust');
  const canApprove = can('inventory.adjust.approve');

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  async function createTransfer(e: FormEvent) {
    e.preventDefault();
    if (trMutation.busy || !trForm.sourceLocationId || !trForm.destinationLocationId || !trForm.itemId || !(Number(trForm.quantity) > 0)) return;
    const ok = await trMutation.run(() => api(`/orgs/${orgId}/inventory-ops/transfers`, {
      method: 'POST',
      body: JSON.stringify({
        reference: null, sourceLocationId: trForm.sourceLocationId, destinationLocationId: trForm.destinationLocationId,
        itemId: trForm.itemId, lotId: trForm.lotId || null, quantity: Number(trForm.quantity),
        unit: trItem?.unit ?? null, notes: textOrNull(trForm.notes), opKey: opKey(),
      }),
    }), () => transfers.refresh());
    if (ok) setTrForm((p) => ({ ...p, lotId: '', quantity: '', notes: '' }));
  }

  async function createAdjustment(e: FormEvent) {
    e.preventDefault();
    if (adjMutation.busy || !adjForm.itemId || !adjForm.locationId || !(Number.isFinite(Number(adjForm.newQuantity)))
      || adjForm.reason.trim().length < 3) return;
    const ok = await adjMutation.run(() => api(`/orgs/${orgId}/inventory-ops/adjustments`, {
      method: 'POST',
      body: JSON.stringify({
        reference: null, itemId: adjForm.itemId, lotId: adjForm.lotId || null, locationId: adjForm.locationId,
        newQuantity: Number(adjForm.newQuantity), unit: adjItem?.unit ?? null,
        reasonCategory: adjForm.reasonCategory.trim() || 'Other', reason: adjForm.reason.trim(),
        evidenceReference: textOrNull(adjForm.evidenceReference), opKey: opKey(),
      }),
    }), () => adjustments.refresh());
    if (ok) setAdjForm((p) => ({ ...p, newQuantity: '', reason: '', evidenceReference: '' }));
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_tr_title} hint={t.ai_tr_hint}>
        {canAdjust ? (
          <form className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void createTransfer(e)}>
            <p className="mb-2 text-sm font-semibold">{t.ai_tr_create}</p>
            <MutationFeedback mutation={trMutation} message={t.ai_saved} />
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.ai_tr_source}>
                <Select required value={trForm.sourceLocationId} onChange={(e) => setTrForm((p) => ({ ...p, sourceLocationId: e.target.value }))}>
                  <option value="">{t.ai_select}</option>
                  {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_tr_destination}>
                <Select required value={trForm.destinationLocationId} onChange={(e) => setTrForm((p) => ({ ...p, destinationLocationId: e.target.value }))}>
                  <option value="">{t.ai_select}</option>
                  {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_tr_item}>
                <Select required value={trForm.itemId} onChange={(e) => setTrForm((p) => ({ ...p, itemId: e.target.value, lotId: '' }))}>
                  <option value="">{t.ai_select}</option>
                  {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_tr_lot}>
                <Select value={trForm.lotId} onChange={(e) => setTrForm((p) => ({ ...p, lotId: e.target.value }))} disabled={!trForm.itemId}>
                  <option value="">—</option>
                  {(transferLots.data?.items ?? []).map((l) => (
                    <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {num(l.available, lang)} {l.itemUnit}</option>
                  ))}
                </Select>
              </Field>
              <Field label={`${t.ai_tr_qty} (${trItem?.unit ?? t.ai_unit})`}>
                <TextInput required inputMode="decimal" value={trForm.quantity} onChange={(e) => setTrForm((p) => ({ ...p, quantity: e.target.value }))} />
              </Field>
              <Field label={`${t.ai_tr_notes} (${t.ai_optional})`}>
                <TextInput value={trForm.notes} onChange={(e) => setTrForm((p) => ({ ...p, notes: e.target.value }))} maxLength={1000} />
              </Field>
            </div>
            <div className="mt-2 flex justify-end">
              <Button type="submit" disabled={trMutation.busy || !trForm.sourceLocationId || !trForm.destinationLocationId || !trForm.itemId || !(Number(trForm.quantity) > 0)}>{t.ai_tr_create}</Button>
            </div>
          </form>
        ) : null}
        {transfers.loading && !transfers.data ? <Skeleton lines={4} /> : null}
        {transfers.error ? <ErrorBox error={transfers.error} onRetry={transfers.refresh} /> : null}
        {transfers.data && transfers.data.items.length === 0 ? <Empty>{t.ai_tr_noTransfers}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(transfers.data?.items ?? []).map((tr) => (
            <li key={`${tr.transferId}:${tr.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <button type="button" aria-expanded={expandedTr === tr.transferId}
                  onClick={() => setExpandedTr(expandedTr === tr.transferId ? null : tr.transferId)}
                  className="min-h-[44px] min-w-0 grow text-start">
                  <span className="break-words text-sm font-semibold">{tr.reference} · <span className="font-mono" dir="ltr">{tr.itemSku}</span> {tr.itemName}</span>
                  <span className="mt-1 block break-words text-xs st-mute">
                    {tr.sourceLocationName} → {tr.destinationLocationName} · {qty(tr.quantity, tr.unit, lang)} · {t.ai_tr_receivedQty}: {qty(tr.receivedQuantity, tr.unit, lang)}
                  </span>
                </button>
                <StatusPill code={tr.status} />
              </div>
              {expandedTr === tr.transferId ? (
                <TransferActions orgId={orgId} row={tr} canAdjust={canAdjust} canApprove={canApprove}
                  onChanged={() => transfers.refresh()} />
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.ai_adj_title} hint={t.ai_adj_hint}>
        {canAdjust ? (
          <form className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void createAdjustment(e)}>
            <p className="mb-2 text-sm font-semibold">{t.ai_adj_create}</p>
            <MutationFeedback mutation={adjMutation} message={t.ai_saved} />
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.ai_item}>
                <Select required value={adjForm.itemId} onChange={(e) => setAdjForm((p) => ({ ...p, itemId: e.target.value, lotId: '' }))}>
                  <option value="">{t.ai_select}</option>
                  {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_tr_lot}>
                <Select value={adjForm.lotId} onChange={(e) => setAdjForm((p) => ({ ...p, lotId: e.target.value }))} disabled={!adjForm.itemId}>
                  <option value="">—</option>
                  {(adjustLots.data?.items ?? []).map((l) => (
                    <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {num(l.onHand, lang)} {l.itemUnit}</option>
                  ))}
                </Select>
              </Field>
              <Field label={t.ai_location}>
                <Select required value={adjForm.locationId} onChange={(e) => setAdjForm((p) => ({ ...p, locationId: e.target.value }))}>
                  <option value="">{t.ai_select}</option>
                  {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
                </Select>
              </Field>
              <Field label={`${t.ai_adj_newQty} (${adjItem?.unit ?? t.ai_unit})`}>
                <TextInput required inputMode="decimal" value={adjForm.newQuantity} onChange={(e) => setAdjForm((p) => ({ ...p, newQuantity: e.target.value }))} />
              </Field>
              <Field label={t.ai_adj_reasonCat}>
                <TextInput value={adjForm.reasonCategory} onChange={(e) => setAdjForm((p) => ({ ...p, reasonCategory: e.target.value }))} maxLength={60} />
              </Field>
              <Field label={`${t.ai_adj_evidence} (${t.ai_optional})`}>
                <TextInput value={adjForm.evidenceReference} onChange={(e) => setAdjForm((p) => ({ ...p, evidenceReference: e.target.value }))} maxLength={200} />
              </Field>
              <div className="sm:col-span-2 lg:col-span-3">
                <Field label={t.ai_adj_reason}>
                  <TextArea rows={2} value={adjForm.reason} onChange={(e) => setAdjForm((p) => ({ ...p, reason: e.target.value }))} maxLength={1000} />
                </Field>
              </div>
            </div>
            <div className="mt-2 flex justify-end">
              <Button type="submit" disabled={adjMutation.busy || !adjForm.itemId || !adjForm.locationId
                || !Number.isFinite(Number(adjForm.newQuantity)) || adjForm.reason.trim().length < 3}>{t.ai_adj_create}</Button>
            </div>
          </form>
        ) : null}
        {adjustments.loading && !adjustments.data ? <Skeleton lines={4} /> : null}
        {adjustments.error ? <ErrorBox error={adjustments.error} onRetry={adjustments.refresh} /> : null}
        {adjustments.data && adjustments.data.items.length === 0 ? <Empty>{t.ai_adj_noAdjustments}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(adjustments.data?.items ?? []).map((adj) => (
            <li key={`${adj.adjustmentId}:${adj.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <button type="button" aria-expanded={expandedAdj === adj.adjustmentId}
                  onClick={() => setExpandedAdj(expandedAdj === adj.adjustmentId ? null : adj.adjustmentId)}
                  className="min-h-[44px] min-w-0 grow text-start">
                  <span className="break-words text-sm font-semibold">{adj.reference} · <span className="font-mono" dir="ltr">{adj.itemSku}</span> {adj.itemName}</span>
                  <span className="mt-1 block break-words text-xs st-mute">
                    {adj.locationName} · {t.ai_adj_previous}: {qty(adj.previousQuantity, adj.unit, lang)} → {t.ai_adj_newQty}: {qty(adj.newQuantity, adj.unit, lang)} · {t.ai_adj_difference}: {num(adj.quantityDifference, lang)}
                  </span>
                </button>
                <StatusPill code={adj.status} />
              </div>
              {expandedAdj === adj.adjustmentId ? (
                <AdjustmentActions orgId={orgId} row={adj} canAdjust={canAdjust} canApprove={canApprove}
                  onChanged={() => adjustments.refresh()} />
              ) : null}
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}

function TransferActions({ orgId, row, canAdjust, canApprove, onChanged }: {
  orgId: string; row: StockTransfer; canAdjust: boolean; canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const [receiveQty, setReceiveQty] = useState(String(Math.max(0, row.quantity - row.receivedQuantity)));
  const [discrepancyQty, setDiscrepancyQty] = useState(String(Math.max(0, row.quantity - row.receivedQuantity)));
  const [discrepancyReason, setDiscrepancyReason] = useState('');
  const remaining = Math.max(0, row.quantity - row.receivedQuantity);
  const canDecide = canApprove && row.status === 'Requested';
  const canDispatch = canAdjust && row.status === 'Approved';
  const canReceive = canAdjust && ['InTransit', 'PartiallyReceived', 'Discrepancy'].includes(row.status);
  const canDiscrepancy = canAdjust && ['InTransit', 'PartiallyReceived'].includes(row.status);
  const canCancel = canAdjust && ['Requested', 'Approved'].includes(row.status);

  async function act(path: string, body: Record<string, unknown>, clear = true) {
    if (mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/transfers/${row.transferId}/${path}`, {
      method: 'POST', body: JSON.stringify(body),
    }), onChanged);
    if (ok && clear) setNote('');
  }

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="grid grid-cols-1 gap-1 text-xs st-mute sm:grid-cols-2">
        <span>{t.ai_tr_requestedQty}: {qty(row.quantity, row.unit, lang)}</span>
        <span>{t.ai_tr_receivedQty}: {qty(row.receivedQuantity, row.unit, lang)}</span>
        {row.lotNumber ? <span>{t.ai_tr_lot}: <span className="font-mono" dir="ltr">{row.lotNumber}</span></span> : null}
        {row.requestedByName ? <span>{t.ai_createdAt}: {row.requestedByName} · {dateTimeText(row.requestedAtUtc, lang)}</span> : null}
        {row.approvedByName ? <span>{t.ai_approve}: {row.approvedByName}</span> : null}
        {row.dispatchedByName ? <span>{t.ai_tr_dispatch}: {row.dispatchedByName}</span> : null}
        {row.receivedByName ? <span>{t.ai_tr_receive}: {row.receivedByName}</span> : null}
        {row.notes ? <span>{t.ai_notes}: {row.notes}</span> : null}
        {row.discrepancyNote ? <span className="text-[var(--warn)]">{t.ai_tr_discrepancy}: {row.discrepancyNote}</span> : null}
      </div>
      {canDecide || canDispatch || canCancel ? (
        <div className="mt-3 flex flex-col gap-2">
          <Field label={`${t.ai_note} (${t.ai_optional})`}>
            <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
          </Field>
          <div className="flex flex-wrap gap-2">
            {canDecide ? (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => void act('approve', { note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null })}>{t.ai_tr_approve}</Button>
                <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act('reject', { note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null })}>{t.ai_tr_reject}</SecondaryButton>
              </>
            ) : null}
            {canDispatch ? <Button type="button" disabled={mutation.busy} onClick={() => void act('dispatch', {})}>{t.ai_tr_dispatch}</Button> : null}
            {canCancel ? <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act('cancel', { note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null })}>{t.ai_tr_cancel}</SecondaryButton> : null}
          </div>
        </div>
      ) : null}
      {canReceive ? (
        <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
          <p className="text-xs font-semibold">{t.ai_tr_receive}</p>
          <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-[1fr_auto] sm:items-end">
            <Field label={`${t.ai_tr_receiveQty} / ${t.ai_tr_receivedQty} (${row.unit}, max ${num(remaining, lang)})`}>
              <TextInput inputMode="decimal" value={receiveQty} onChange={(e) => setReceiveQty(e.target.value)} />
            </Field>
            <Button type="button" disabled={mutation.busy || !(Number(receiveQty) > 0)} onClick={() => void act('receive', {
              quantity: Number(receiveQty), unit: row.unit, note: textOrNull(note),
            })}>{t.ai_tr_receive}</Button>
          </div>
          {canDiscrepancy ? (
            <div className="mt-3 grid grid-cols-1 gap-2 border-t border-[var(--border)] pt-2 sm:grid-cols-2">
              <Field label={t.ai_tr_discrepancyQty}>
                <TextInput inputMode="decimal" value={discrepancyQty} onChange={(e) => setDiscrepancyQty(e.target.value)} />
              </Field>
              <Field label={t.ai_tr_discrepancyReason}>
                <TextInput value={discrepancyReason} onChange={(e) => setDiscrepancyReason(e.target.value)} maxLength={1000} />
              </Field>
              <div className="sm:col-span-2 flex justify-end">
                <SecondaryButton type="button" disabled={mutation.busy || discrepancyReason.trim().length < 3}
                  onClick={() => void act('discrepancy', { receivedQuantity: Number(discrepancyQty), unit: row.unit, reason: discrepancyReason.trim() })}>
                  {t.ai_tr_discrepancy}
                </SecondaryButton>
              </div>
            </div>
          ) : null}
        </div>
      ) : null}
    </div>
  );
}

function AdjustmentActions({ orgId, row, canAdjust, canApprove, onChanged }: {
  orgId: string; row: StockAdjustment; canAdjust: boolean; canApprove: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const canDecide = canApprove && row.status === 'Requested';
  const canPost = canAdjust && row.status === 'Approved';

  async function act(path: string, body: Record<string, unknown>) {
    if (mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/adjustments/${row.adjustmentId}/${path}`, {
      method: 'POST', body: JSON.stringify(body),
    }), onChanged);
    if (ok) setNote('');
  }

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="grid grid-cols-1 gap-1 text-xs st-mute sm:grid-cols-2">
        <span>{t.ai_adj_previous}: {qty(row.previousQuantity, row.unit, lang)}</span>
        <span>{t.ai_adj_newQty}: {qty(row.newQuantity, row.unit, lang)}</span>
        <span>{t.ai_adj_reasonCat}: {row.reasonCategory}</span>
        <span>{t.ai_reason}: {row.reason}</span>
        {row.lotNumber ? <span>{t.ai_tr_lot}: <span className="font-mono" dir="ltr">{row.lotNumber}</span></span> : null}
        {row.evidenceReference ? <span>{t.ai_adj_evidence}: {row.evidenceReference}</span> : null}
        {row.requestedByName ? <span>{t.ai_createdAt}: {row.requestedByName} · {dateTimeText(row.requestedAtUtc, lang)}</span> : null}
        {row.approvedByName ? <span>{t.ai_approve}: {row.approvedByName}</span> : null}
        {row.postedByName ? <span>{t.ai_post}: {row.postedByName} · {dateTimeText(row.postedAtUtc, lang)}</span> : null}
        {row.decisionNote ? <span>{t.ai_note}: {row.decisionNote}</span> : null}
      </div>
      {canDecide || canPost ? (
        <div className="mt-3 flex flex-col gap-2">
          <Field label={`${t.ai_adj_reason} / ${t.ai_note}`}>
            <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
          </Field>
          <div className="flex flex-wrap gap-2">
            {canDecide ? (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => void act('approve', { note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null })}>{t.ai_adj_approve}</Button>
                <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void act('reject', { note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null })}>{t.ai_adj_reject}</SecondaryButton>
              </>
            ) : null}
            {canPost ? <Button type="button" disabled={mutation.busy} onClick={() => void act('post', {})}>{t.ai_adj_post}</Button> : null}
          </div>
        </div>
      ) : null}
    </div>
  );
}
