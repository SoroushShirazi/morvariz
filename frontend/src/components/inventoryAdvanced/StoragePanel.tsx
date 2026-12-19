import { useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type { StorageDeviation, StorageReading } from './types';
import {
  MutationFeedback, StatusPill, dateTimeText, num, useLocations,
} from './shared';

function textOrNull(v: string): string | null { return v.trim() === '' ? null : v.trim(); }

function metricLabel(t: Record<string, string>, code: string): string {
  if (code === 'Temperature') return t.ai_sto_temp;
  if (code === 'Humidity') return t.ai_sto_humidity;
  return t.ai_sto_other;
}

interface AffectedLot { itemId: string; lotId: string; quantity: number; sku: string; lotNumber: string; min?: number | null; max?: number | null }
function affectedLots(json?: string | null): AffectedLot[] {
  if (!json) return [];
  try {
    const parsed = JSON.parse(json);
    return Array.isArray(parsed) ? parsed as AffectedLot[] : [];
  } catch { return []; }
}

export function StoragePanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t, lang } = useLang();
  const locations = useLocations(orgId);
  const readings = useApi<StorageReading[]>(`/orgs/${orgId}/inventory-ops/storage-readings?limit=100`);
  const deviations = useApi<{ items: StorageDeviation[]; total: number }>(`/orgs/${orgId}/inventory-ops/storage-deviations?page=1&pageSize=50`);
  const canRecord = can('inventory.storage.record');
  const canManage = can('inventory.storage.manage');
  const recordMutation = useMutation();
  const [form, setForm] = useState({ locationId: '', measurementType: 'Temperature', value: '', unit: '', source: 'Manual', notes: '' });
  const activeLocations = (locations.data ?? []).filter((l) => l.isActive);

  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;

  async function record(e: FormEvent) {
    e.preventDefault();
    if (recordMutation.busy || !form.locationId || !Number.isFinite(Number(form.value))) return;
    const ok = await recordMutation.run(() => api(`/orgs/${orgId}/inventory-ops/storage-readings`, {
      method: 'POST',
      body: JSON.stringify({
        locationId: form.locationId, measurementType: form.measurementType, value: Number(form.value),
        unit: textOrNull(form.unit), recordedAtUtc: null, source: form.source.trim() || 'Manual', notes: textOrNull(form.notes),
      }),
    }), () => { readings.refresh(); deviations.refresh(); });
    if (ok) setForm((p) => ({ ...p, value: '', unit: '', notes: '' }));
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.ai_sto_title} hint={t.ai_sto_hint}>
        {canRecord ? (
          <form className="mb-4 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3" onSubmit={(e) => void record(e)}>
            <p className="mb-2 text-sm font-semibold">{t.ai_sto_recordTitle}</p>
            <MutationFeedback mutation={recordMutation} message={t.ai_saved} />
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.ai_sto_location}>
                <Select required value={form.locationId} onChange={(e) => setForm((p) => ({ ...p, locationId: e.target.value }))}>
                  <option value="">{t.ai_select}</option>
                  {activeLocations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_sto_metric}>
                <Select value={form.measurementType} onChange={(e) => setForm((p) => ({ ...p, measurementType: e.target.value }))}>
                  <option value="Temperature">{t.ai_sto_temp}</option>
                  <option value="Humidity">{t.ai_sto_humidity}</option>
                  <option value="Other">{t.ai_sto_other}</option>
                </Select>
              </Field>
              <Field label={t.ai_sto_value}>
                <TextInput required inputMode="decimal" value={form.value} onChange={(e) => setForm((p) => ({ ...p, value: e.target.value }))} />
              </Field>
              <Field label={`${t.ai_sto_unit} (${t.ai_optional})`}>
                <TextInput value={form.unit} onChange={(e) => setForm((p) => ({ ...p, unit: e.target.value }))} maxLength={16} />
              </Field>
              <Field label={t.ai_sto_source}>
                <TextInput value={form.source} onChange={(e) => setForm((p) => ({ ...p, source: e.target.value }))} maxLength={60} />
              </Field>
              <Field label={`${t.ai_sto_notes} (${t.ai_optional})`}>
                <TextInput value={form.notes} onChange={(e) => setForm((p) => ({ ...p, notes: e.target.value }))} maxLength={500} />
              </Field>
            </div>
            <div className="mt-2 flex justify-end">
              <Button type="submit" disabled={recordMutation.busy || !form.locationId || form.value.trim() === ''}>{t.ai_sto_record}</Button>
            </div>
          </form>
        ) : null}
        <p className="mb-1 text-sm font-semibold">{t.ai_sto_readings}</p>
        {readings.loading && !readings.data ? <Skeleton lines={4} /> : null}
        {readings.error ? <ErrorBox error={readings.error} onRetry={readings.refresh} /> : null}
        {readings.data && readings.data.length === 0 ? <Empty>{t.ai_sto_noReadings}</Empty> : null}
        <ul className="flex flex-col gap-1.5">
          {(readings.data ?? []).map((r) => (
            <li key={r.readingId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="min-w-0 break-words font-semibold">
                  {r.locationName} · {metricLabel(t as unknown as Record<string, string>, r.measurementType)}
                  {' · '}<span className="tnum">{num(r.value, lang)} {r.unit}</span>
                </span>
                <StatusPill code={r.alertState} />
              </div>
              <div className="mt-1 flex flex-wrap gap-x-3 gap-y-1 st-mute">
                <span>{dateTimeText(r.recordedAtUtc, lang)}</span>
                <span>{r.source}</span>
                {r.recordedByName ? <span>{r.recordedByName}</span> : null}
                {r.deviationId ? <span className="font-semibold text-[var(--warn)]">{t.ai_sto_deviations}: {r.deviationId.slice(0, 8)}</span> : null}
              </div>
              {r.notes ? <p className="mt-1 break-words st-mute">{r.notes}</p> : null}
            </li>
          ))}
        </ul>
      </Section>

      <Section title={t.ai_sto_deviations}>
        {deviations.loading && !deviations.data ? <Skeleton lines={3} /> : null}
        {deviations.error ? <ErrorBox error={deviations.error} onRetry={deviations.refresh} /> : null}
        {deviations.data && deviations.data.items.length === 0 ? <Empty>{t.ai_sto_noDeviations}</Empty> : null}
        <ul className="flex flex-col gap-2">
          {(deviations.data?.items ?? []).map((d) => (
            <li key={`${d.deviationId}:${d.rowVersion ?? ''}`}>
              <DeviationRow orgId={orgId} row={d} canManage={canManage}
                onChanged={() => { deviations.refresh(); readings.refresh(); }} />
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}

function DeviationRow({ orgId, row, canManage, onChanged }: {
  orgId: string; row: StorageDeviation; canManage: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const lots = affectedLots(row.affectedLotsJson);
  const open = row.status === 'Open' || row.status === 'UnderReview';

  async function decide(decision: 'Resolve' | 'Dismiss') {
    if (mutation.busy || note.trim().length < 3) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/storage-deviations/${row.deviationId}/decision`, {
      method: 'POST',
      body: JSON.stringify({ decision, note: note.trim(), expectedRowVersion: row.rowVersion ?? null }),
    }), onChanged);
    if (ok) setNote('');
  }

  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span className="min-w-0 break-words text-sm font-semibold">
          {row.locationName} · {metricLabel(t as unknown as Record<string, string>, row.measurementType)}
          {' · '}{t.ai_sto_observed}: <span className="tnum">{num(row.observedValue, lang)} {row.unit}</span>
        </span>
        <StatusPill code={row.status} />
      </div>
      <div className="mt-1 flex flex-wrap gap-x-3 gap-y-1 st-mute">
        <span>{t.ai_sto_detected}: {dateTimeText(row.detectedAtUtc, lang)}</span>
        <span>{t.ai_sto_allowedMin}: {row.allowedMin != null ? num(row.allowedMin, lang) : '—'}</span>
        <span>{t.ai_sto_allowedMax}: {row.allowedMax != null ? num(row.allowedMax, lang) : '—'}</span>
        {row.evaluatedByName ? <span>{row.evaluatedByName} · {dateTimeText(row.evaluatedAtUtc, lang)}</span> : null}
      </div>
      {row.resolutionNote ? <p className="mt-1 break-words st-mute">{t.ai_sto_resolution}: {row.resolutionNote}</p> : null}
      {lots.length > 0 ? (
        <div className="mt-2">
          <p className="mb-1 font-semibold">{t.ai_sto_deviations} · {t.ai_trc_batches}:</p>
          <ul className="flex flex-col gap-1">
            {lots.map((l, i) => (
              <li key={`${l.lotId}:${i}`} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1">
                <span><span className="font-mono font-semibold" dir="ltr">{l.sku}</span> · <span className="font-mono" dir="ltr">{l.lotNumber}</span></span>
                <span className="tnum st-mute">{num(l.quantity, lang)}</span>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      {canManage && open ? (
        <div className="mt-3 border-t border-[var(--border)] pt-2">
          <MutationFeedback mutation={mutation} message={t.ai_saved} />
          <Field label={`${t.ai_sto_resolution} (${t.ai_required})`}>
            <TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
          </Field>
          <div className="mt-2 flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void decide('Resolve')}>{t.ai_sto_resolve}</Button>
            <SecondaryButton type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void decide('Dismiss')}>{t.ai_sto_dismiss}</SecondaryButton>
          </div>
        </div>
      ) : null}
    </div>
  );
}
