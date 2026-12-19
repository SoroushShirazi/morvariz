import { useState } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Dialog, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { ItemProfile, LocationProfile, UnitDefinition, Warehouse, WarehouseMember } from './types';
import {
  CheckField, MutationFeedback, StatusPill, classificationLabel, itemLabel,
  memberName, memberRows, returnPolicyLabel, useItems, useLocations, useMembers,
  useWarehouses,
} from './shared';

function optionalNumber(value: string): number | null {
  const trimmed = value.trim();
  if (trimmed === '') return null;
  const n = Number(trimmed);
  return Number.isFinite(n) ? n : null;
}
function optionalInt(value: string): number | null {
  const n = optionalNumber(value);
  return n === null ? null : Math.trunc(n);
}
function textOrNull(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === '' ? null : trimmed;
}
function parseStringArray(json?: string | null): string[] | null {
  if (!json) return null;
  try {
    const parsed = JSON.parse(json);
    return Array.isArray(parsed) && parsed.every((x) => typeof x === 'string') ? parsed : null;
  } catch { return null; }
}

export function WarehousesPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t } = useLang();
  const [createOpen, setCreateOpen] = useState(false);
  const [expanded, setExpanded] = useState<string | null>(null);
  const warehouses = useWarehouses(orgId);
  const locations = useLocations(orgId);
  const profiles = useApi<LocationProfile[]>(`/orgs/${orgId}/inventory-ops/locations`);
  const units = useApi<UnitDefinition[]>(`/orgs/${orgId}/inventory-ops/units`);
  const canManage = can('inventory.warehouse.manage');
  const canManageItems = can('inventory.item.manage');
  const [unitOpen, setUnitOpen] = useState(false);

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_wh_title} hint={t.ai_wh_hint}
        action={canManage ? <Button type="button" onClick={() => setCreateOpen(true)}>{t.ai_wh_create}</Button> : null}>
        {warehouses.loading && !warehouses.data ? <Skeleton lines={4} /> : null}
        {warehouses.error ? <ErrorBox error={warehouses.error} onRetry={warehouses.refresh} /> : null}
        {warehouses.data && warehouses.data.length === 0 ? <Empty>{t.ai_wh_noWarehouses}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(warehouses.data ?? []).map((w) => (
            <li key={`${w.warehouseId}:${w.rowVersion ?? ''}`}
              className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="min-w-0">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-mono text-xs font-semibold" dir="ltr">{w.code}</span>
                    <span className="break-words text-sm font-semibold">{w.name}</span>
                    <StatusPill code={w.status} />
                  </div>
                  <div className="mt-1 break-words text-xs st-mute">
                    {w.locationCount} {t.ai_in_locations} · {w.explicitMembershipOnly ? t.ai_wh_explicit : t.ai_all}
                    {w.managerName ? ` · ${t.ai_wh_manager}: ${w.managerName}` : ''}
                  </div>
                  {w.description ? <div className="mt-1 break-words text-xs st-faint">{w.description}</div> : null}
                </div>
                <div className="flex flex-wrap gap-2">
                  <SecondaryButton type="button" onClick={() => setExpanded(expanded === w.warehouseId ? null : w.warehouseId)}
                    aria-expanded={expanded === w.warehouseId}>
                    {t.ai_wh_members}
                  </SecondaryButton>
                  {canManage ? <WarehouseStatusButton orgId={orgId} row={w} onDone={() => warehouses.refresh()} /> : null}
                </div>
              </div>
              {expanded === w.warehouseId ? (
                <WarehouseMembers orgId={orgId} warehouseId={w.warehouseId} canManage={canManage} />
              ) : null}
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.ai_loc_title} hint={t.ai_loc_hint}>
        {locations.loading && !locations.data ? <Skeleton lines={3} /> : null}
        {locations.error ? <ErrorBox error={locations.error} onRetry={locations.refresh} /> : null}
        {profiles.error ? <ErrorBox error={profiles.error} onRetry={profiles.refresh} /> : null}
        {locations.data && locations.data.length === 0 ? <Empty>{t.ai_loc_noLocations}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(locations.data ?? []).map((loc) => (
            <LocationProfileRow key={`${loc.locationId}:${loc.name}`} orgId={orgId} location={loc}
              profile={(profiles.data ?? []).find((p) => p.locationId === loc.locationId)}
              warehouses={warehouses.data ?? []} canManage={canManage}
              onProfilesChanged={() => profiles.refresh()} />
          ))}
        </ul>
      </Section>

      <Section title={t.ai_item_title} hint={t.ai_item_hint}>
        <MaterialProfileSection orgId={orgId} canManage={canManageItems} warehouses={warehouses.data ?? []} locations={locations.data ?? []} />
      </Section>

      <Section title={t.ai_unit_title} hint={t.ai_unit_hint}
        action={canManageItems ? <Button type="button" onClick={() => setUnitOpen(true)}>{t.ai_unit_add}</Button> : null}>
        {units.loading && !units.data ? <Skeleton lines={3} /> : null}
        {units.error ? <ErrorBox error={units.error} onRetry={units.refresh} /> : null}
        {units.data && units.data.length === 0 ? <Empty>{t.ai_unit_noUnits}</Empty> : null}
        {(units.data ?? []).length > 0 ? (
          <ul className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
            {(units.data ?? []).map((u) => (
              <li key={u.unitId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="break-words font-semibold"><span className="font-mono" dir="ltr">{u.symbol}</span> {u.name}</span>
                  <span className="font-mono st-mute" dir="ltr">{u.code}</span>
                </div>
                <div className="mt-1 st-mute">{u.dimension} · {t.ai_unit_precision}: {u.precision}</div>
              </li>
            ))}
          </ul>
        ) : null}
      </Section>

      {createOpen ? <CreateWarehouseDialog orgId={orgId} onClose={() => setCreateOpen(false)} onDone={() => warehouses.refresh()} /> : null}
      {unitOpen ? <CreateUnitDialog orgId={orgId} onClose={() => setUnitOpen(false)} onDone={() => units.refresh()} /> : null}
    </div>
  );
}

function WarehouseStatusButton({ orgId, row, onDone }: { orgId: string; row: Warehouse; onDone: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const next = row.status === 'Active' ? 'Inactive' : 'Active';
  return (
    <>
      <SecondaryButton type="button" disabled={mutation.busy} onClick={() => {
        void mutation.run(() => api(`/orgs/${orgId}/inventory-ops/warehouses/${row.warehouseId}`, {
          method: 'PUT',
          body: JSON.stringify({
            code: row.code, name: row.name, description: row.description ?? null,
            locationReference: row.locationReference ?? null, status: next, timeZone: row.timeZone ?? null,
            defaultStoragePolicy: row.defaultStoragePolicy ?? null, managerMembershipId: row.managerMembershipId ?? null,
            branchId: row.branchId ?? null, expectedRowVersion: row.rowVersion ?? null,
          }),
        }), onDone);
      }}>{next === 'Inactive' ? t.ai_status_Inactive : t.ai_status_Active}</SecondaryButton>
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
    </>
  );
}

function CreateWarehouseDialog({ orgId, onClose, onDone }: { orgId: string; onClose: () => void; onDone: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ code: '', name: '', description: '', locationReference: '', timeZone: '' });
  function set(key: keyof typeof form, value: string) { setForm((p) => ({ ...p, [key]: value })); }
  const valid = form.code.trim().length >= 2 && form.name.trim().length >= 2;
  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!valid || mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/warehouses`, {
      method: 'POST',
      body: JSON.stringify({
        code: form.code.trim(), name: form.name.trim(), description: textOrNull(form.description),
        locationReference: textOrNull(form.locationReference), status: 'Active', timeZone: textOrNull(form.timeZone),
        defaultStoragePolicy: null, managerMembershipId: null, branchId: null, expectedRowVersion: null,
      }),
    }));
    if (ok) { onDone(); onClose(); }
  }
  return (
    <Dialog title={t.ai_wh_create} onClose={onClose}>
      <form className="flex flex-col gap-3" onSubmit={(e) => void submit(e)}>
        <MutationFeedback mutation={mutation} message={t.ai_saved} />
        <Field label={t.ai_wh_code}><TextInput required value={form.code} onChange={(e) => set('code', e.target.value)} maxLength={32} /></Field>
        <Field label={t.ai_wh_name}><TextInput required value={form.name} onChange={(e) => set('name', e.target.value)} maxLength={120} /></Field>
        <Field label={`${t.ai_wh_description} (${t.ai_optional})`}><TextInput value={form.description} onChange={(e) => set('description', e.target.value)} maxLength={500} /></Field>
        <Field label={`${t.ai_wh_locationRef} (${t.ai_optional})`}><TextInput value={form.locationReference} onChange={(e) => set('locationReference', e.target.value)} maxLength={200} /></Field>
        <Field label={`${t.ai_wh_timeZone} (${t.ai_optional})`}><TextInput value={form.timeZone} onChange={(e) => set('timeZone', e.target.value)} maxLength={64} /></Field>
        <div className="flex flex-wrap justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose}>{t.ai_cancel}</SecondaryButton>
          <Button type="submit" disabled={mutation.busy || !valid}>{t.ai_create}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function WarehouseMembers({ orgId, warehouseId, canManage }: { orgId: string; warehouseId: string; canManage: boolean }) {
  const { t } = useLang();
  const members = useApi<WarehouseMember[]>(`/orgs/${orgId}/inventory-ops/warehouses/${warehouseId}/members`);
  const roster = useMembers(orgId, canManage);
  const mutation = useMutation();
  const [selected, setSelected] = useState('');
  const existing = new Set((members.data ?? []).map((m) => m.membershipId));
  const options = memberRows(roster.data).filter((m) => !existing.has(m.membershipId));
  return (
    <div className="mt-3 border-t border-[var(--border)] pt-3">
      <p className="text-xs font-semibold">{t.ai_wh_members}</p>
      <MutationFeedback mutation={mutation} />
      {members.loading && !members.data ? <Skeleton lines={2} /> : null}
      {members.error ? <ErrorBox error={members.error} onRetry={members.refresh} /> : null}
      {(members.data ?? []).length === 0 ? <p className="mt-1 text-xs st-mute">{t.ai_wh_noMembers}</p> : (
        <ul className="mt-1 flex flex-col gap-1">
          {(members.data ?? []).map((m) => (
            <li key={m.membershipId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5 text-xs">
              <span className="min-w-0 break-words">{m.memberName ?? m.membershipId.slice(0, 8)}</span>
              {canManage ? (
                <SecondaryButton type="button" disabled={mutation.busy} onClick={() => {
                  void mutation.run(() => api(`/orgs/${orgId}/inventory-ops/warehouses/${warehouseId}/members/${m.membershipId}`, { method: 'DELETE' }), () => members.refresh());
                }}>{t.ai_remove}</SecondaryButton>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      {canManage ? (
        <div className="mt-2 flex flex-wrap items-end gap-2">
          <div className="min-w-[12rem] grow">
            <Field label={t.ai_wh_member}>
              <Select value={selected} onChange={(e) => setSelected(e.target.value)}>
                <option value="">{t.ai_select}</option>
                {options.map((m) => <option key={m.membershipId} value={m.membershipId}>{memberName(m)}</option>)}
              </Select>
            </Field>
          </div>
          <Button type="button" disabled={!selected || mutation.busy} onClick={() => {
            void mutation.run(() => api(`/orgs/${orgId}/inventory-ops/warehouses/${warehouseId}/members`, {
              method: 'POST', body: JSON.stringify({ membershipId: selected }),
            }), () => { setSelected(''); members.refresh(); roster.refresh(); });
          }}>{t.ai_wh_addMember}</Button>
        </div>
      ) : null}
    </div>
  );
}

function LocationProfileRow({ orgId, location, profile, warehouses, canManage, onProfilesChanged }: {
  orgId: string; location: { locationId: string; name: string; isActive: boolean; isQuarantine?: boolean };
  profile?: LocationProfile; warehouses: Warehouse[]; canManage: boolean; onProfilesChanged: () => void;
}) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  return (
    <li className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <span className="break-words text-sm font-semibold">{location.name}</span>
            {location.isQuarantine ? <span className="text-xs st-mute">({t.ai_status_Quarantined})</span> : null}
          </div>
          {profile ? (
            <div className="mt-1 break-words text-xs st-mute">
              {profile.warehouseId ? `${t.ai_warehouse}: ${warehouses.find((w) => w.warehouseId === profile.warehouseId)?.name ?? profile.warehouseId.slice(0, 8)} · ` : ''}
              {profile.tempMinC != null || profile.tempMaxC != null ? `${t.ai_sto_temp}: ${profile.tempMinC ?? '—'}…${profile.tempMaxC ?? '—'}°C · ` : ''}
              {profile.humidityMinPct != null || profile.humidityMaxPct != null ? `${t.ai_sto_humidity}: ${profile.humidityMinPct ?? '—'}…${profile.humidityMaxPct ?? '—'}%` : ''}
            </div>
          ) : null}
        </div>
        {canManage && profile ? (
          <SecondaryButton type="button" onClick={() => setOpen((v) => !v)} aria-expanded={open}>
            {open ? t.ai_cancel : t.ai_details}
          </SecondaryButton>
        ) : null}
      </div>
      {open && canManage && profile ? (
        <LocationProfileForm orgId={orgId} row={profile} warehouses={warehouses} onDone={() => { onProfilesChanged(); setOpen(false); }} />
      ) : null}
    </li>
  );
}

function LocationProfileForm({ orgId, row, warehouses, onDone }: {
  orgId: string; row: LocationProfile; warehouses: Warehouse[]; onDone: () => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({
    warehouseId: row.warehouseId ?? '', tempMinC: row.tempMinC?.toString() ?? '', tempMaxC: row.tempMaxC?.toString() ?? '',
    humidityMinPct: row.humidityMinPct?.toString() ?? '', humidityMaxPct: row.humidityMaxPct?.toString() ?? '',
    lightRestricted: row.lightRestricted, moistureProtected: row.moistureProtected,
    capacityQuantity: row.capacityQuantity?.toString() ?? '', capacityUnit: row.capacityUnit ?? '', notes: row.notes ?? '',
  });
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) { setForm((p) => ({ ...p, [key]: value })); }
  async function save(e: React.FormEvent) {
    e.preventDefault();
    if (mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/locations/${row.locationId}/profile`, {
      method: 'PUT',
      body: JSON.stringify({
        warehouseId: form.warehouseId || null, allowedCategories: parseStringArray(row.allowedCategoriesJson),
        tempMinC: optionalNumber(form.tempMinC), tempMaxC: optionalNumber(form.tempMaxC),
        humidityMinPct: optionalNumber(form.humidityMinPct), humidityMaxPct: optionalNumber(form.humidityMaxPct),
        lightRestricted: form.lightRestricted, moistureProtected: form.moistureProtected,
        capacityQuantity: optionalNumber(form.capacityQuantity), capacityUnit: textOrNull(form.capacityUnit),
        notes: textOrNull(form.notes), expectedRowVersion: row.rowVersion ?? null,
      }),
    }), onDone);
    if (ok) onDone();
  }
  return (
    <form className="mt-3 border-t border-[var(--border)] pt-3" onSubmit={(e) => void save(e)}>
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <div className="sm:col-span-2 lg:col-span-1">
          <Field label={t.ai_warehouse}>
            <Select value={form.warehouseId} onChange={(e) => set('warehouseId', e.target.value)}>
              <option value="">—</option>
              {warehouses.map((w) => <option key={w.warehouseId} value={w.warehouseId}>{w.code} · {w.name}</option>)}
            </Select>
          </Field>
        </div>
        <Field label={t.ai_loc_tempMin}><TextInput inputMode="decimal" value={form.tempMinC} onChange={(e) => set('tempMinC', e.target.value)} /></Field>
        <Field label={t.ai_loc_tempMax}><TextInput inputMode="decimal" value={form.tempMaxC} onChange={(e) => set('tempMaxC', e.target.value)} /></Field>
        <Field label={t.ai_loc_humMin}><TextInput inputMode="decimal" value={form.humidityMinPct} onChange={(e) => set('humidityMinPct', e.target.value)} /></Field>
        <Field label={t.ai_loc_humMax}><TextInput inputMode="decimal" value={form.humidityMaxPct} onChange={(e) => set('humidityMaxPct', e.target.value)} /></Field>
        <Field label={t.ai_loc_capacity}><TextInput inputMode="decimal" value={form.capacityQuantity} onChange={(e) => set('capacityQuantity', e.target.value)} /></Field>
        <Field label={t.ai_loc_capacityUnit}><TextInput value={form.capacityUnit} onChange={(e) => set('capacityUnit', e.target.value)} maxLength={20} /></Field>
      </div>
      <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
        <CheckField label={t.ai_loc_light} checked={form.lightRestricted} onChange={(v) => set('lightRestricted', v)} />
        <CheckField label={t.ai_loc_moisture} checked={form.moistureProtected} onChange={(v) => set('moistureProtected', v)} />
      </div>
      <div className="mt-2">
        <Field label={`${t.ai_notes} (${t.ai_optional})`}><TextArea rows={2} value={form.notes} onChange={(e) => set('notes', e.target.value)} maxLength={1000} /></Field>
      </div>
      <div className="mt-3 flex justify-end">
        <Button type="submit" disabled={mutation.busy}>{t.ai_loc_save}</Button>
      </div>
    </form>
  );
}

function MaterialProfileSection({ orgId, canManage, warehouses, locations }: {
  orgId: string; canManage: boolean; warehouses: Warehouse[]; locations: { locationId: string; name: string }[];
}) {
  const { t } = useLang();
  const items = useItems(orgId);
  const [itemId, setItemId] = useState('');
  const profile = useApi<ItemProfile>(itemId ? `/orgs/${orgId}/inventory-ops/items/${itemId}/profile` : null);
  return (
    <div className="flex flex-col gap-3">
      <Field label={t.ai_item_select}>
        <Select value={itemId} onChange={(e) => setItemId(e.target.value)}>
          <option value="">{t.ai_select}</option>
          {(items.data?.items ?? []).map((i) => <option key={i.itemId} value={i.itemId}>{itemLabel(i)}</option>)}
        </Select>
      </Field>
      {items.error ? <ErrorBox error={items.error} onRetry={items.refresh} /> : null}
      {itemId && profile.loading && !profile.data ? <Skeleton lines={5} /> : null}
      {profile.error ? <ErrorBox error={profile.error} onRetry={profile.refresh} /> : null}
      {profile.data ? (
        <ItemProfileForm key={`${profile.data.itemId}:${profile.data.rowVersion ?? 'new'}`} orgId={orgId}
          row={profile.data} canManage={canManage} warehouses={warehouses} locations={locations}
          onDone={() => profile.refresh()} />
      ) : null}
    </div>
  );
}

function ItemProfileForm({ orgId, row, canManage, warehouses, locations, onDone }: {
  orgId: string; row: ItemProfile; canManage: boolean;
  warehouses: Warehouse[]; locations: { locationId: string; name: string }[]; onDone: () => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({
    classification: row.classification, purchaseUnit: row.purchaseUnit ?? '', issueUnit: row.issueUnit ?? '',
    minStock: row.minStock?.toString() ?? '', maxStock: row.maxStock?.toString() ?? '',
    reorderPoint: row.reorderPoint?.toString() ?? '', safetyStock: row.safetyStock?.toString() ?? '',
    leadTimeDays: row.leadTimeDays?.toString() ?? '', preferredWarehouseId: row.preferredWarehouseId ?? '',
    preferredLocationId: row.preferredLocationId ?? '', tempMinC: row.tempMinC?.toString() ?? '',
    tempMaxC: row.tempMaxC?.toString() ?? '', humidityMinPct: row.humidityMinPct?.toString() ?? '',
    humidityMaxPct: row.humidityMaxPct?.toString() ?? '', lightSensitive: row.lightSensitive,
    moistureProtected: row.moistureProtected, containerRequirement: row.containerRequirement ?? '',
    specialHandling: row.specialHandling ?? '', manufacturerStorageInstructions: row.manufacturerStorageInstructions ?? '',
    storageSourceDocument: row.storageSourceDocument ?? '', returnPolicy: row.returnPolicy,
    reservationPolicy: row.reservationPolicy ?? '', openedShelfLifeDays: row.openedShelfLifeDays?.toString() ?? '',
    requiresOpenedExpiry: row.requiresOpenedExpiry, notes: row.notes ?? '',
  });
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) { setForm((p) => ({ ...p, [key]: value })); }
  async function save(e: React.FormEvent) {
    e.preventDefault();
    if (mutation.busy || !canManage) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/items/${row.itemId}/profile`, {
      method: 'PUT',
      body: JSON.stringify({
        classification: form.classification, purchaseUnit: textOrNull(form.purchaseUnit), issueUnit: textOrNull(form.issueUnit),
        minStock: optionalNumber(form.minStock), maxStock: optionalNumber(form.maxStock),
        reorderPoint: optionalNumber(form.reorderPoint), safetyStock: optionalNumber(form.safetyStock),
        leadTimeDays: optionalInt(form.leadTimeDays), preferredWarehouseId: form.preferredWarehouseId || null,
        preferredLocationId: form.preferredLocationId || null, tempMinC: optionalNumber(form.tempMinC),
        tempMaxC: optionalNumber(form.tempMaxC), humidityMinPct: optionalNumber(form.humidityMinPct),
        humidityMaxPct: optionalNumber(form.humidityMaxPct), lightSensitive: form.lightSensitive,
        moistureProtected: form.moistureProtected, containerRequirement: textOrNull(form.containerRequirement),
        specialHandling: textOrNull(form.specialHandling),
        manufacturerStorageInstructions: textOrNull(form.manufacturerStorageInstructions),
        storageSourceDocument: textOrNull(form.storageSourceDocument), returnPolicy: form.returnPolicy,
        reservationPolicy: form.reservationPolicy || null, openedShelfLifeDays: optionalInt(form.openedShelfLifeDays),
        requiresOpenedExpiry: form.requiresOpenedExpiry, isActive: row.isActive, notes: textOrNull(form.notes),
        expectedRowVersion: row.rowVersion ?? null,
      }),
    }), onDone);
    if (ok) onDone();
  }
  return (
    <form className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void save(e)}>
      <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <span className="break-words text-sm font-semibold">{row.sku} · {row.name}</span>
        <span className="text-xs st-mute">{t.ai_item_classification}: {classificationLabel(t, row.classification)} · v{row.policyVersion}</span>
      </div>
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      <fieldset disabled={!canManage} className="m-0 min-w-0 border-0 p-0">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
          <Field label={t.ai_item_classification}>
            <Select value={form.classification} onChange={(e) => set('classification', e.target.value)}>
              {['StockItem', 'NonStockConsumable', 'Service', 'Virtual', 'Discontinued'].map((c) => (
                <option key={c} value={c}>{classificationLabel(t, c)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.ai_item_purchaseUnit}><TextInput value={form.purchaseUnit} onChange={(e) => set('purchaseUnit', e.target.value)} maxLength={20} /></Field>
          <Field label={t.ai_item_issueUnit}><TextInput value={form.issueUnit} onChange={(e) => set('issueUnit', e.target.value)} maxLength={20} /></Field>
          <Field label={t.ai_item_minStock}><TextInput inputMode="decimal" value={form.minStock} onChange={(e) => set('minStock', e.target.value)} /></Field>
          <Field label={t.ai_item_maxStock}><TextInput inputMode="decimal" value={form.maxStock} onChange={(e) => set('maxStock', e.target.value)} /></Field>
          <Field label={t.ai_item_reorderPoint}><TextInput inputMode="decimal" value={form.reorderPoint} onChange={(e) => set('reorderPoint', e.target.value)} /></Field>
          <Field label={t.ai_item_safetyStock}><TextInput inputMode="decimal" value={form.safetyStock} onChange={(e) => set('safetyStock', e.target.value)} /></Field>
          <Field label={t.ai_item_leadTime}><TextInput inputMode="numeric" value={form.leadTimeDays} onChange={(e) => set('leadTimeDays', e.target.value)} /></Field>
          <Field label={t.ai_item_prefWh}>
            <Select value={form.preferredWarehouseId} onChange={(e) => set('preferredWarehouseId', e.target.value)}>
              <option value="">—</option>
              {warehouses.map((w) => <option key={w.warehouseId} value={w.warehouseId}>{w.code} · {w.name}</option>)}
            </Select>
          </Field>
          <Field label={t.ai_item_prefLoc}>
            <Select value={form.preferredLocationId} onChange={(e) => set('preferredLocationId', e.target.value)}>
              <option value="">—</option>
              {locations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
            </Select>
          </Field>
          <Field label={t.ai_item_tempMin}><TextInput inputMode="decimal" value={form.tempMinC} onChange={(e) => set('tempMinC', e.target.value)} /></Field>
          <Field label={t.ai_item_tempMax}><TextInput inputMode="decimal" value={form.tempMaxC} onChange={(e) => set('tempMaxC', e.target.value)} /></Field>
          <Field label={t.ai_item_humMin}><TextInput inputMode="decimal" value={form.humidityMinPct} onChange={(e) => set('humidityMinPct', e.target.value)} /></Field>
          <Field label={t.ai_item_humMax}><TextInput inputMode="decimal" value={form.humidityMaxPct} onChange={(e) => set('humidityMaxPct', e.target.value)} /></Field>
          <Field label={t.ai_item_returnPolicy}>
            <Select value={form.returnPolicy} onChange={(e) => set('returnPolicy', e.target.value)}>
              {['ReturnToStock', 'InspectBeforeReturn', 'NonReturnable'].map((x) => (
                <option key={x} value={x}>{returnPolicyLabel(t, x)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.ai_item_reservationPolicy}>
            <Select value={form.reservationPolicy} onChange={(e) => set('reservationPolicy', e.target.value)}>
              <option value="">—</option>
              {['Fefo', 'Fifo', 'SpecificBatch'].map((x) => <option key={x} value={x}>{x}</option>)}
            </Select>
          </Field>
          <Field label={t.ai_item_openedShelfLife}><TextInput inputMode="numeric" value={form.openedShelfLifeDays} onChange={(e) => set('openedShelfLifeDays', e.target.value)} /></Field>
          <Field label={t.ai_item_container}><TextInput value={form.containerRequirement} onChange={(e) => set('containerRequirement', e.target.value)} maxLength={200} /></Field>
          <Field label={t.ai_item_handling}><TextInput value={form.specialHandling} onChange={(e) => set('specialHandling', e.target.value)} maxLength={300} /></Field>
          <Field label={t.ai_item_storageDoc}><TextInput value={form.storageSourceDocument} onChange={(e) => set('storageSourceDocument', e.target.value)} maxLength={200} /></Field>
        </div>
        <div className="mt-2 grid grid-cols-1 gap-3 sm:grid-cols-2">
          <Field label={t.ai_item_storageInstr}><TextArea rows={2} value={form.manufacturerStorageInstructions} onChange={(e) => set('manufacturerStorageInstructions', e.target.value)} maxLength={1000} /></Field>
          <Field label={t.ai_notes}><TextArea rows={2} value={form.notes} onChange={(e) => set('notes', e.target.value)} maxLength={1000} /></Field>
        </div>
        <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
          <CheckField label={t.ai_item_light} checked={form.lightSensitive} onChange={(v) => set('lightSensitive', v)} disabled={!canManage} />
          <CheckField label={t.ai_item_moisture} checked={form.moistureProtected} onChange={(v) => set('moistureProtected', v)} disabled={!canManage} />
          <CheckField label={t.ai_item_requiresOpenedExpiry} checked={form.requiresOpenedExpiry} onChange={(v) => set('requiresOpenedExpiry', v)} disabled={!canManage} />
        </div>
        {canManage ? (
          <div className="mt-3 flex justify-end">
            <Button type="submit" disabled={mutation.busy}>{t.ai_item_save}</Button>
          </div>
        ) : null}
      </fieldset>
    </form>
  );
}

function CreateUnitDialog({ orgId, onClose, onDone }: { orgId: string; onClose: () => void; onDone: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ code: '', name: '', dimension: '', precision: '2', symbol: '' });
  function set(key: keyof typeof form, value: string) { setForm((p) => ({ ...p, [key]: value })); }
  const valid = form.code.trim() !== '' && form.name.trim() !== '' && form.dimension.trim() !== '' && form.symbol.trim() !== '';
  async function submit(e: React.FormEvent) {
    e.preventDefault();
    if (!valid || mutation.busy) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/units`, {
      method: 'POST',
      body: JSON.stringify({
        code: form.code.trim(), name: form.name.trim(), dimension: form.dimension.trim(),
        precision: optionalInt(form.precision) ?? 2, symbol: form.symbol.trim(), isActive: true,
      }),
    }));
    if (ok) { onDone(); onClose(); }
  }
  return (
    <Dialog title={t.ai_unit_add} onClose={onClose}>
      <form className="flex flex-col gap-3" onSubmit={(e) => void submit(e)}>
        <MutationFeedback mutation={mutation} message={t.ai_saved} />
        <Field label={t.ai_unit_code}><TextInput required value={form.code} onChange={(e) => set('code', e.target.value)} maxLength={20} /></Field>
        <Field label={t.ai_unit_name}><TextInput required value={form.name} onChange={(e) => set('name', e.target.value)} maxLength={100} /></Field>
        <Field label={t.ai_unit_dimension}><TextInput required value={form.dimension} onChange={(e) => set('dimension', e.target.value)} maxLength={40} /></Field>
        <Field label={t.ai_unit_precision}><TextInput required inputMode="numeric" value={form.precision} onChange={(e) => set('precision', e.target.value)} maxLength={2} /></Field>
        <Field label={t.ai_unit_symbol}><TextInput required value={form.symbol} onChange={(e) => set('symbol', e.target.value)} maxLength={12} /></Field>
        <div className="flex flex-wrap justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose}>{t.ai_cancel}</SecondaryButton>
          <Button type="submit" disabled={mutation.busy || !valid}>{t.ai_create}</Button>
        </div>
      </form>
    </Dialog>
  );
}
