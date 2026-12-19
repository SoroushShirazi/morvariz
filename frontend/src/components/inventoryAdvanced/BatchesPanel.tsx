import { useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { AdvancedLot, Quarantine } from './types';
import {
  CheckField, MutationFeedback, StatusPill, dateText, dateTimeText, num, qty, useLocations,
} from './shared';

function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }
function numOrNull(v: string): number | null {
  if (v.trim() === '') return null;
  const n = Number(v);
  return Number.isFinite(n) ? n : null;
}
function opKey(): string {
  return typeof crypto.randomUUID === 'function' ? crypto.randomUUID() : `${Date.now()}-${Math.random()}`;
}

export function BatchesPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const locations = useLocations(orgId);
  const [queryDraft, setQueryDraft] = useState('');
  const [query, setQuery] = useState('');
  const [expiryFilter, setExpiryFilter] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const params = new URLSearchParams({ query, expiryFilter, includeExpired: 'true', page: '1', pageSize: '100' });
  const batches = useApi<{ items: AdvancedLot[]; total: number }>(`/orgs/${orgId}/inventory-ops/batches?${params.toString()}`);
  const detail = useApi<AdvancedLot>(selectedId ? `/orgs/${orgId}/inventory-ops/batches/${selectedId}` : null);
  const quarantines = useApi<{ items: Quarantine[]; total: number }>(`/orgs/${orgId}/inventory-ops/quarantines?page=1&pageSize=50`);
  const canBatch = can('inventory.batch.manage');
  const canQuarantineManage = can('inventory.quarantine.manage');
  const canQuarantineRelease = can('inventory.quarantine.release');

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  function applySearch(e: FormEvent) {
    e.preventDefault();
    setQuery(queryDraft.trim());
  }

  const refreshAll = () => { batches.refresh(); detail.refresh(); quarantines.refresh(); };

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_lot_title} hint={t.ai_lot_hint}>
        <form className="mb-3 grid grid-cols-1 gap-2 sm:grid-cols-[1fr_auto_auto]" onSubmit={applySearch}>
          <Field label={t.ai_lot_search}>
            <TextInput value={queryDraft} onChange={(e) => setQueryDraft(e.target.value)} maxLength={100} />
          </Field>
          <Field label={t.ai_lot_expiryFilter}>
            <Select value={expiryFilter} onChange={(e) => setExpiryFilter(e.target.value)}>
              <option value="">{t.ai_all}</option>
              <option value="expiring">{t.ai_lot_expiring}</option>
              <option value="expired">{t.ai_lot_expired}</option>
              <option value="opened">{t.ai_lot_openPackage}</option>
            </Select>
          </Field>
          <div className="flex items-end">
            <Button type="submit" className="w-full sm:w-auto">{t.ai_search}</Button>
          </div>
        </form>
        {batches.loading && !batches.data ? <Skeleton lines={5} /> : null}
        {batches.error ? <ErrorBox error={batches.error} onRetry={batches.refresh} /> : null}
        {batches.data && batches.data.items.length === 0 ? <Empty>{t.ai_lot_noBatches}</Empty> : null}
        <ul className="flex flex-col gap-1.5">
          {(batches.data?.items ?? []).map((lot) => (
            <li key={`${lot.lotId}:${lot.rowVersion ?? ''}`}>
              <button type="button" aria-expanded={selectedId === lot.lotId}
                onClick={() => setSelectedId(selectedId === lot.lotId ? null : lot.lotId)}
                className={`min-h-[44px] w-full min-w-0 rounded-[var(--r-md)] border bg-[var(--surface)] p-2.5 text-start transition-colors hover:border-[var(--accent)] ${selectedId === lot.lotId ? 'border-[var(--accent)]' : 'border-[var(--border)]'}`}>
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 break-words text-sm font-semibold">
                    <span className="font-mono" dir="ltr">{lot.lotNumber}</span> · {lot.itemSku} {lot.itemName}
                  </span>
                  <span className="flex flex-wrap gap-1"><StatusPill code={lot.status} /></span>
                </span>
                <span className="mt-1 flex flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  <span>{t.ai_lot_onHand}: {qty(lot.onHand, lot.itemUnit, lang)}</span>
                  <span>{t.ai_lot_available}: {qty(lot.available, lot.itemUnit, lang)}</span>
                  <span>{t.ai_lot_effectiveExpiry}: {dateText(lot.effectiveExpiryDate, lang)}</span>
                  {lot.manufacturerLot ? <span>{t.ai_lot_manufacturerLot}: <span className="font-mono" dir="ltr">{lot.manufacturerLot}</span></span> : null}
                </span>
                {lot.expiringSoon && !lot.isExpired ? <span className="mt-1 inline-block text-xs font-semibold text-[var(--warn)]">{t.ai_lot_expiring}</span> : null}
                {lot.isExpired ? <span className="mt-1 inline-block text-xs font-semibold text-[var(--err)]">{t.ai_lot_expired}</span> : null}
              </button>
            </li>
          ))}
        </ul>
      </Section>

      {selectedId ? (
        <Section title={t.ai_details}>
          {detail.loading && !detail.data ? <Skeleton lines={6} /> : null}
          {detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : null}
          {detail.data ? (
            <LotDetail key={`${detail.data.lotId}:${detail.data.rowVersion ?? ''}`}
              orgId={orgId} lot={detail.data} allLots={batches.data?.items ?? []}
              locations={locations.data ?? []} canBatch={canBatch}
              canQuarantineManage={canQuarantineManage} onChanged={refreshAll} />
          ) : null}
        </Section>
      ) : <p className="text-sm st-mute">{t.ai_lot_select}</p>}

      <Section title={t.ai_lot_quarTitle}>
        {quarantines.loading && !quarantines.data ? <Skeleton lines={3} /> : null}
        {quarantines.error ? <ErrorBox error={quarantines.error} onRetry={quarantines.refresh} /> : null}
        {quarantines.data && quarantines.data.items.length === 0 ? <Empty>{t.ai_lot_quarNoRecords}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(quarantines.data?.items ?? []).map((q) => (
            <li key={`${q.quarantineId}:${q.rowVersion ?? ''}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <QuarantineRow orgId={orgId} row={q} canRelease={canQuarantineRelease} canManage={canQuarantineManage} onChanged={refreshAll} />
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}

function geneLabel(t: { [key: string]: string }, relation: string): string {
  const key = `ai_gene_${relation}`;
  return t[key] ?? relation;
}

function LotDetail({ orgId, lot, allLots, locations, canBatch, canQuarantineManage, onChanged }: {
  orgId: string; lot: AdvancedLot; allLots: AdvancedLot[];
  locations: { locationId: string; name: string; isActive: boolean }[];
  canBatch: boolean; canQuarantineManage: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [panel, setPanel] = useState<'none' | 'open' | 'split' | 'repackage' | 'merge' | 'quarantine'>('none');
  const [openDays, setOpenDays] = useState(lot.postOpeningExpiryDays?.toString() ?? '');
  const [openNote, setOpenNote] = useState('');
  const [split, setSplit] = useState({
    sourceLocationId: lot.locations[0]?.locationId ?? '', destinationLocationId: '', quantity: '', newLotNumber: '', note: '',
  });
  const [repkg, setRepkg] = useState({
    sourceLocationId: lot.locations[0]?.locationId ?? '', destinationLocationId: '', quantity: '', newLotNumber: '', packageNote: '',
  });
  const [merge, setMerge] = useState({
    otherLotIds: [] as string[], destinationLocationId: '', quantity: '', newLotNumber: '', note: '',
  });
  const [quar, setQuar] = useState({
    locationId: lot.locations[0]?.locationId ?? '', quantity: '', reasonCategory: 'Quality', reason: '', sourceReference: '', wholeLot: false,
  });
  const mutation = useMutation();
  const activeLocations = locations.filter((l) => l.isActive);
  const mergeCandidates = allLots.filter((l) => l.lotId !== lot.lotId && l.itemId === lot.itemId && l.status === 'Accepted');
  const canOpen = canBatch && !lot.openedAtUtc && lot.status === 'Accepted';
  const canTransform = canBatch && lot.status === 'Accepted';

  async function runAction(action: () => Promise<unknown>) {
    if (mutation.busy) return;
    const ok = await mutation.run(action, onChanged);
    if (ok) setPanel('none');
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-mono text-sm font-semibold" dir="ltr">{lot.lotNumber}</span>
        <span className="break-words text-sm">{lot.itemSku} · {lot.itemName}</span>
        <StatusPill code={lot.status} />
        <StatusPill code={lot.traceabilityStatus} />
      </div>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
          <span className="block st-mute">{t.ai_lot_onHand}</span><span className="tnum font-semibold">{qty(lot.onHand, lot.itemUnit, lang)}</span>
        </div>
        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
          <span className="block st-mute">{t.ai_lot_reserved}</span><span className="tnum font-semibold">{qty(lot.reserved, lot.itemUnit, lang)}</span>
        </div>
        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
          <span className="block st-mute">{t.ai_lot_quarantined}</span><span className="tnum font-semibold">{qty(lot.quarantined, lot.itemUnit, lang)}</span>
        </div>
        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs">
          <span className="block st-mute">{t.ai_lot_available}</span><span className="tnum font-semibold">{qty(lot.available, lot.itemUnit, lang)}</span>
        </div>
      </div>
      <div className="grid grid-cols-1 gap-1 text-xs st-mute sm:grid-cols-2">
        <span>{t.ai_lot_manufacturerLot}: <span className="font-mono" dir="ltr">{lot.manufacturerLot ?? '—'}</span></span>
        <span>{t.ai_lot_supplierLot}: <span className="font-mono" dir="ltr">{lot.supplierLot ?? '—'}</span></span>
        <span>{t.ai_expiry}: {dateText(lot.expiryDate, lang)}</span>
        <span>{t.ai_lot_usableUntil}: {dateText(lot.usableUntilDate, lang)}</span>
        <span>{t.ai_lot_openedAt}: {dateTimeText(lot.openedAtUtc, lang)}</span>
        <span>{t.ai_lot_effectiveExpiry}: {dateText(lot.effectiveExpiryDate, lang)}</span>
        {lot.parentLotId ? <span>{t.ai_lot_parentLot}: <span className="font-mono" dir="ltr">{lot.parentLotId.slice(0, 8)}</span></span> : null}
        {lot.openedPolicyNote ? <span>{t.ai_lot_policyNote}: {lot.openedPolicyNote}</span> : null}
      </div>

      <div className="flex flex-wrap gap-2">
        {canOpen ? <SecondaryButton type="button" onClick={() => setPanel(panel === 'open' ? 'none' : 'open')}>{t.ai_lot_openPackage}</SecondaryButton> : null}
        {canTransform ? <SecondaryButton type="button" onClick={() => setPanel(panel === 'split' ? 'none' : 'split')}>{t.ai_lot_split}</SecondaryButton> : null}
        {canTransform ? <SecondaryButton type="button" onClick={() => setPanel(panel === 'repackage' ? 'none' : 'repackage')}>{t.ai_lot_repackage}</SecondaryButton> : null}
        {canTransform ? <SecondaryButton type="button" onClick={() => setPanel(panel === 'merge' ? 'none' : 'merge')}>{t.ai_lot_merge}</SecondaryButton> : null}
        {canQuarantineManage ? <SecondaryButton type="button" onClick={() => setPanel(panel === 'quarantine' ? 'none' : 'quarantine')}>{t.ai_lot_quarCreate}</SecondaryButton> : null}
      </div>

      {panel === 'open' ? (
        <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          onSubmit={(e) => { e.preventDefault(); void runAction(() => api(`/orgs/${orgId}/inventory-ops/batches/${lot.lotId}/open`, {
            method: 'POST', body: JSON.stringify({ openedAtUtc: null, postOpeningExpiryDays: numOrNull(openDays), policyNote: textOrNull(openNote) }),
          })); }}>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={`${t.ai_lot_postOpeningDays} (${t.ai_optional})`}><TextInput inputMode="numeric" value={openDays} onChange={(e) => setOpenDays(e.target.value)} /></Field>
            <Field label={`${t.ai_lot_policyNote} (${t.ai_optional})`}><TextInput value={openNote} onChange={(e) => setOpenNote(e.target.value)} maxLength={500} /></Field>
          </div>
          <div className="mt-2 flex justify-end"><Button type="submit" disabled={mutation.busy}>{t.ai_lot_openPackage}</Button></div>
        </form>
      ) : null}

      {panel === 'split' ? (
        <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (!split.sourceLocationId || !split.destinationLocationId || !split.newLotNumber.trim() || !(Number(split.quantity) > 0)) return;
            void runAction(() => api(`/orgs/${orgId}/inventory-ops/batches/${lot.lotId}/split`, {
              method: 'POST',
              body: JSON.stringify({
                lines: [{
                  sourceLocationId: split.sourceLocationId, quantity: Number(split.quantity), unit: lot.itemUnit,
                  destinationLocationId: split.destinationLocationId, newLotNumber: split.newLotNumber.trim(), note: textOrNull(split.note),
                }],
                note: textOrNull(split.note), opKey: opKey(),
              }),
            }));
          }}>
          <p className="mb-2 text-sm font-semibold">{t.ai_lot_split}</p>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <Field label={t.ai_lot_sourceLocation}>
              <Select value={split.sourceLocationId} onChange={(e) => setSplit((p) => ({ ...p, sourceLocationId: e.target.value }))}>
                <option value="">{t.ai_select}</option>
                {lot.locations.map((l) => <option key={l.locationId} value={l.locationId}>{l.locationName} ({num(l.available, lang)})</option>)}
              </Select>
            </Field>
            <Field label={t.ai_lot_destinationLocation}>
              <Select value={split.destinationLocationId} onChange={(e) => setSplit((p) => ({ ...p, destinationLocationId: e.target.value }))}>
                <option value="">{t.ai_select}</option>
                {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
              </Select>
            </Field>
            <Field label={`${t.ai_quantity} (${lot.itemUnit})`}><TextInput inputMode="decimal" value={split.quantity} onChange={(e) => setSplit((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.ai_lot_newLot}><TextInput value={split.newLotNumber} onChange={(e) => setSplit((p) => ({ ...p, newLotNumber: e.target.value }))} maxLength={50} /></Field>
            <Field label={`${t.ai_note} (${t.ai_optional})`}><TextInput value={split.note} onChange={(e) => setSplit((p) => ({ ...p, note: e.target.value }))} maxLength={500} /></Field>
          </div>
          <div className="mt-2 flex justify-end"><Button type="submit" disabled={mutation.busy}>{t.ai_lot_split}</Button></div>
        </form>
      ) : null}

      {panel === 'repackage' ? (
        <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (!repkg.destinationLocationId || !repkg.newLotNumber.trim() || !(Number(repkg.quantity) > 0)) return;
            void runAction(() => api(`/orgs/${orgId}/inventory-ops/batches/${lot.lotId}/repackage`, {
              method: 'POST',
              body: JSON.stringify({
                sourceLocationId: repkg.sourceLocationId || null, quantity: Number(repkg.quantity), unit: lot.itemUnit,
                destinationLocationId: repkg.destinationLocationId, newLotNumber: repkg.newLotNumber.trim(),
                packageNote: textOrNull(repkg.packageNote), childVariantId: lot.variantId ?? null, note: null, opKey: opKey(),
              }),
            }));
          }}>
          <p className="mb-2 text-sm font-semibold">{t.ai_lot_repackage}</p>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <Field label={t.ai_lot_sourceLocation}>
              <Select value={repkg.sourceLocationId} onChange={(e) => setRepkg((p) => ({ ...p, sourceLocationId: e.target.value }))}>
                <option value="">{t.ai_select}</option>
                {lot.locations.map((l) => <option key={l.locationId} value={l.locationId}>{l.locationName} ({num(l.available, lang)})</option>)}
              </Select>
            </Field>
            <Field label={t.ai_lot_destinationLocation}>
              <Select value={repkg.destinationLocationId} onChange={(e) => setRepkg((p) => ({ ...p, destinationLocationId: e.target.value }))}>
                <option value="">{t.ai_select}</option>
                {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
              </Select>
            </Field>
            <Field label={`${t.ai_quantity} (${lot.itemUnit})`}><TextInput inputMode="decimal" value={repkg.quantity} onChange={(e) => setRepkg((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.ai_lot_newLot}><TextInput value={repkg.newLotNumber} onChange={(e) => setRepkg((p) => ({ ...p, newLotNumber: e.target.value }))} maxLength={50} /></Field>
            <Field label={`${t.ai_note} (${t.ai_optional})`}><TextInput value={repkg.packageNote} onChange={(e) => setRepkg((p) => ({ ...p, packageNote: e.target.value }))} maxLength={500} /></Field>
          </div>
          <div className="mt-2 flex justify-end"><Button type="submit" disabled={mutation.busy}>{t.ai_lot_repackage}</Button></div>
        </form>
      ) : null}

      {panel === 'merge' ? (
        <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (merge.otherLotIds.length === 0 || !merge.destinationLocationId || !merge.newLotNumber.trim() || !(Number(merge.quantity) > 0)) return;
            void runAction(() => api(`/orgs/${orgId}/inventory-ops/batches/merge`, {
              method: 'POST',
              body: JSON.stringify({
                sourceLotIds: [lot.lotId, ...merge.otherLotIds], destinationLocationId: merge.destinationLocationId,
                newLotNumber: merge.newLotNumber.trim(), quantity: Number(merge.quantity), unit: lot.itemUnit,
                note: textOrNull(merge.note), opKey: opKey(),
              }),
            }));
          }}>
          <p className="mb-1 text-sm font-semibold">{t.ai_lot_merge}</p>
          <p className="mb-2 text-xs st-mute">{t.ai_lot_mergeHint}</p>
          {mergeCandidates.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
            <div className="mb-2 grid grid-cols-1 gap-1 sm:grid-cols-2">
              {mergeCandidates.map((c) => (
                <CheckField key={c.lotId} label={`${c.lotNumber} · ${qty(c.available, c.itemUnit, lang)} · ${dateText(c.effectiveExpiryDate, lang)}`}
                  checked={merge.otherLotIds.includes(c.lotId)}
                  onChange={(v) => setMerge((p) => ({ ...p, otherLotIds: v ? [...p.otherLotIds, c.lotId] : p.otherLotIds.filter((x) => x !== c.lotId) }))} />
              ))}
            </div>
          )}
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Field label={t.ai_lot_destinationLocation}>
              <Select value={merge.destinationLocationId} onChange={(e) => setMerge((p) => ({ ...p, destinationLocationId: e.target.value }))}>
                <option value="">{t.ai_select}</option>
                {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
              </Select>
            </Field>
            <Field label={`${t.ai_quantity} (${lot.itemUnit})`}><TextInput inputMode="decimal" value={merge.quantity} onChange={(e) => setMerge((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.ai_lot_newLot}><TextInput value={merge.newLotNumber} onChange={(e) => setMerge((p) => ({ ...p, newLotNumber: e.target.value }))} maxLength={50} /></Field>
            <Field label={`${t.ai_note} (${t.ai_optional})`}><TextInput value={merge.note} onChange={(e) => setMerge((p) => ({ ...p, note: e.target.value }))} maxLength={500} /></Field>
          </div>
          <div className="mt-2 flex justify-end"><Button type="submit" disabled={mutation.busy || merge.otherLotIds.length === 0}>{t.ai_lot_merge}</Button></div>
        </form>
      ) : null}

      {panel === 'quarantine' ? (
        <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (!quar.locationId || !quar.reason.trim() || (!quar.wholeLot && !(Number(quar.quantity) > 0))) return;
            void runAction(() => api(`/orgs/${orgId}/inventory-ops/quarantines`, {
              method: 'POST',
              body: JSON.stringify({
                itemId: lot.itemId, lotId: lot.lotId, locationId: quar.locationId,
                quantity: quar.wholeLot ? Math.max(lot.onHand, 1) : Number(quar.quantity), unit: lot.itemUnit,
                reasonCategory: quar.reasonCategory.trim() || 'Other', reason: quar.reason.trim(),
                sourceEventType: 'Manual', sourceReference: textOrNull(quar.sourceReference), wholeLot: quar.wholeLot,
              }),
            }));
          }}>
          <p className="mb-2 text-sm font-semibold">{t.ai_lot_quarCreate}</p>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            <Field label={t.ai_location}>
              <Select value={quar.locationId} onChange={(e) => setQuar((p) => ({ ...p, locationId: e.target.value }))}>
                {lot.locations.map((l) => <option key={l.locationId} value={l.locationId}>{l.locationName} ({num(l.onHand, lang)})</option>)}
              </Select>
            </Field>
            <Field label={`${t.ai_lot_quarReasonCat}`}><TextInput value={quar.reasonCategory} onChange={(e) => setQuar((p) => ({ ...p, reasonCategory: e.target.value }))} maxLength={60} /></Field>
            <Field label={`${t.ai_quantity} (${lot.itemUnit})`}><TextInput inputMode="decimal" value={quar.quantity} disabled={quar.wholeLot} onChange={(e) => setQuar((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.ai_lot_quarSourceRef}><TextInput value={quar.sourceReference} onChange={(e) => setQuar((p) => ({ ...p, sourceReference: e.target.value }))} maxLength={100} /></Field>
            <div className="sm:col-span-2"><CheckField label={t.ai_lot_quarWholeLot} checked={quar.wholeLot} onChange={(v) => setQuar((p) => ({ ...p, wholeLot: v }))} /></div>
          </div>
          <div className="mt-2"><Field label={t.ai_lot_quarReason}><TextArea rows={2} value={quar.reason} onChange={(e) => setQuar((p) => ({ ...p, reason: e.target.value }))} maxLength={500} /></Field></div>
          <div className="mt-2 flex justify-end"><Button type="submit" disabled={mutation.busy}>{t.ai_lot_quarApply}</Button></div>
        </form>
      ) : null}

      <div className="grid min-w-0 grid-cols-1 gap-3 lg:grid-cols-2">
        <div className="min-w-0">
          <p className="mb-1 text-xs font-semibold">{t.ai_lot_locations}</p>
          {lot.locations.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
            <ul className="flex flex-col gap-1 text-xs">
              {lot.locations.map((l) => (
                <li key={l.locationId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  <span className="min-w-0 break-words font-semibold">{l.locationName}</span>
                  <span className="tnum st-mute">{t.ai_lot_onHand}: {num(l.onHand, lang)} · {t.ai_lot_available}: {num(l.available, lang)} · {t.ai_lot_quarantined}: {num(l.quarantined, lang)}</span>
                </li>
              ))}
            </ul>
          )}
        </div>
        <div className="min-w-0">
          <p className="mb-1 text-xs font-semibold">{t.ai_lot_genealogy}</p>
          {lot.genealogy.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
            <ul className="flex flex-col gap-1 text-xs">
              {lot.genealogy.map((g) => (
                <li key={g.genealogyId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                  <span className="font-semibold">{geneLabel(t as unknown as Record<string, string>, g.relationType)}</span>
                  {' · '}<span className="tnum">{qty(g.quantity, g.unit, lang)}</span>
                  {' · '}<span className="font-mono" dir="ltr">{g.parentLotId.slice(0, 8)} → {g.childLotId.slice(0, 8)}</span>
                  {g.note ? <span className="block break-words st-mute">{g.note}</span> : null}
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>
    </div>
  );
}

function QuarantineRow({ orgId, row, canRelease, canManage, onChanged }: {
  orgId: string; row: Quarantine; canRelease: boolean; canManage: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [note, setNote] = useState('');
  const [decision, setDecision] = useState('release');
  const mutation = useMutation();
  const options = [
    ...(canRelease ? [{ value: 'release', label: t.ai_lot_quarRelease }] : []),
    ...(canManage ? [{ value: 'reject', label: t.ai_lot_quarReject }, { value: 'dispose', label: t.ai_lot_quarDispose }] : []),
  ];
  const effectiveDecision = options.some((o) => o.value === decision) ? decision : (options[0]?.value ?? '');
  const requiresNote = effectiveDecision !== 'release';
  const disabled = options.length === 0 || (requiresNote && note.trim().length < 3);

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (disabled || mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/quarantines/${row.quarantineId}/decision`, {
      method: 'POST',
      body: JSON.stringify({ decision: effectiveDecision, note: textOrNull(note), expectedRowVersion: row.rowVersion ?? null }),
    }), onChanged);
    if (ok) setNote('');
  }

  return (
    <div className="flex min-w-0 flex-col gap-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <span className="break-words text-sm font-semibold">
            <span className="font-mono" dir="ltr">{row.lotNumber ?? row.itemSku}</span> · {row.itemName} · {qty(row.quantity, row.unit, lang)}
          </span>
          <div className="mt-1 flex flex-wrap items-center gap-2 text-xs st-mute">
            <StatusPill code={row.status} />
            <span>{row.locationName}</span>
            <span>{row.reasonCategory}: {row.reason}</span>
            <span>{dateTimeText(row.createdAtUtc, lang)}</span>
          </div>
        </div>
      </div>
      {row.status === 'Open' ? (
        <form className="grid grid-cols-1 gap-2 sm:grid-cols-[auto_1fr_auto] sm:items-end" onSubmit={(e) => void submit(e)}>
          <Field label={t.ai_lot_quarDecision}>
            <Select value={effectiveDecision} onChange={(e) => setDecision(e.target.value)} disabled={options.length === 0}>
              {options.length === 0 ? <option value="">{t.ai_notAvailable}</option> : null}
              {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
            </Select>
          </Field>
          <Field label={`${t.ai_lot_quarDecisionNote}${requiresNote ? '' : ` (${t.ai_optional})`}`}>
            <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
          </Field>
          <Button type="submit" disabled={mutation.busy || disabled}>{t.ai_lot_quarApplyDecision}</Button>
        </form>
      ) : row.decisionNote ? <p className="break-words text-xs st-mute">{row.decisionNote}</p> : null}
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
    </div>
  );
}
