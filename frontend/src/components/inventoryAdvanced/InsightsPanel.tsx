import { useState } from 'react';
import type { FormEvent } from 'react';
import { api } from '../../api/client';
import { useLang } from '../../i18n/lang';
import {
  Button, Empty, ErrorBox, Field, Section, Select, SecondaryButton,
  Skeleton, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import type {
  InventoryAnalytics, InventoryOverview, InventoryReconciliation, InventorySettings,
  MaintenanceResult, Replenishment, Valuation,
} from './types';
import {
  CheckField, MutationFeedback, ScopeTable, StatusPill, SummaryCard, TD, TH, dateText, dateTimeText,
  movementLabel, num, policyLabel, qty, statusLabel, valuationPolicyLabel,
} from './shared';

function optionalInt(v: string): number | null {
  if (v.trim() === '') return null;
  const n = Number(v);
  return Number.isFinite(n) ? Math.trunc(n) : null;
}

export function InsightsPanel({ orgId, can }: { orgId: string; can: (p: string) => boolean }) {
  const { t } = useLang();
  if (!can('inventory.read')) return <Empty>{t.ai_forbidden}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <OverviewSection orgId={orgId} />
      <ValuationSection orgId={orgId} allowed={can('inventory.valuation.read')} />
      <ReplenishmentSection orgId={orgId} />
      <AnalyticsSection orgId={orgId} />
      <ReconciliationSection orgId={orgId} />
      <MaintenanceSection orgId={orgId} allowed={can('inventory.warehouse.manage')} />
      <SettingsSection orgId={orgId} canEdit={can('inventory.warehouse.manage')} />
    </div>
  );
}

function OverviewSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const overview = useApi<InventoryOverview>(`/orgs/${orgId}/inventory-ops/overview`);
  if (overview.loading && !overview.data) return <Section title={t.ai_in_overview}><Skeleton lines={5} /></Section>;
  if (overview.error) return <Section title={t.ai_in_overview}><ErrorBox error={overview.error} onRetry={overview.refresh} /></Section>;
  if (!overview.data) return null;
  const o = overview.data;
  const cur = o.reportingCurrency;
  return (
    <Section title={t.ai_in_overview} hint={t.ai_in_hint}>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
        <SummaryCard label={t.ai_in_activeMaterials} value={num(o.activeMaterials, lang, 0)} />
        <SummaryCard label={t.ai_in_stockItems} value={num(o.stockItems, lang, 0)} />
        <SummaryCard label={t.ai_in_lotTracked} value={num(o.lotTrackedItems, lang, 0)} />
        <SummaryCard label={t.ai_in_warehouses} value={num(o.warehouseCount, lang, 0)} />
        <SummaryCard label={t.ai_in_locations} value={num(o.locationCount, lang, 0)} />
        <SummaryCard label={t.ai_in_currency} value={cur} />
        <SummaryCard label={t.ai_in_onHandUnits} value={num(o.onHandUnits, lang)} />
        <SummaryCard label={t.ai_in_reservedUnits} value={num(o.reservedUnits, lang)} />
        <SummaryCard label={t.ai_in_availableUnits} value={num(o.availableUnits, lang)} tone="ok" />
        <SummaryCard label={t.ai_in_awaitingInspection} value={num(o.awaitingInspectionUnits, lang)} tone="warn" />
        <SummaryCard label={t.ai_in_quarantinedUnits} value={num(o.quarantinedUnits, lang)} tone="warn" />
        <SummaryCard label={t.ai_in_expiredUnits} value={num(o.expiredUnits, lang)} tone="err" />
        <SummaryCard label={t.ai_in_expiringLots} value={num(o.expiringSoonLots, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_expiredLots} value={num(o.expiredLots, lang, 0)} tone="err" />
        <SummaryCard label={t.ai_in_quarantinedLots} value={num(o.quarantinedLots, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_openReceipts} value={num(o.openReceipts, lang, 0)} />
        <SummaryCard label={t.ai_in_activeTransfers} value={num(o.activeTransfers, lang, 0)} />
        <SummaryCard label={t.ai_in_pendingCounts} value={num(o.pendingCounts, lang, 0)} />
        <SummaryCard label={t.ai_in_activeReservations} value={num(o.activeReservations, lang, 0)} />
        <SummaryCard label={t.ai_in_openQuarantines} value={num(o.openQuarantines, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_openRecalls} value={num(o.openRecalls, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_openStorageDeviations} value={num(o.openStorageDeviations, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_lowStock} value={num(o.lowStockItems, lang, 0)} tone="warn" />
        <SummaryCard label={t.ai_in_unvalued} value={num(o.unvaluedStockItems, lang, 0)} tone={o.unvaluedStockItems > 0 ? 'warn' : undefined} />
        <SummaryCard label={t.ai_in_totalValue} value={o.totalInventoryValue == null ? t.ai_notAvailable : `${num(o.totalInventoryValue, lang)} ${cur}`} tone={o.totalInventoryValue == null ? 'warn' : undefined} />
        <SummaryCard label={t.ai_in_valuationStatus} value={statusLabel(t, o.valuationStatus)} hint={valuationPolicyLabel(t, o.valuationPolicy)} />
      </div>
      <div className="mt-4">
        <p className="mb-1 text-sm font-semibold">{t.ai_in_recentMovements}</p>
        {o.recentMovements.length === 0 ? <p className="text-xs st-mute">{t.ai_none}</p> : (
          <ScopeTable label={t.ai_in_recentMovements}>
            <thead><tr>
              <th className={TH}>{t.ai_date}</th><th className={TH}>{t.ai_type}</th><th className={TH}>{t.ai_quantity}</th>
              <th className={TH}>{t.ai_location}</th><th className={TH}>{t.ai_trc_caseNumber}</th><th className={TH}>{t.ai_reference}</th><th className={TH}>{t.ai_reason}</th>
            </tr></thead>
            <tbody>
              {o.recentMovements.map((m) => (
                <tr key={m.movementId}>
                  <td className={TD}>{dateTimeText(m.createdAtUtc, lang)}</td>
                  <td className={TD}>{movementLabel(t, m.type)}</td>
                  <td className={`${TD} tnum`}>{qty(m.quantity, m.unit, lang)}</td>
                  <td className={TD}>{m.locationName ?? '—'}</td>
                  <td className={TD}>{m.caseNumber ?? '—'}</td>
                  <td className={TD}>{m.reference ?? '—'}</td>
                  <td className={TD}>{m.reason ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
        )}
      </div>
      {o.notes.length > 0 ? (
        <div className="mt-3">
          <p className="text-xs font-semibold">{t.ai_in_notes}</p>
          <ul className="list-disc space-y-1 ps-5 text-xs st-mute">{o.notes.map((n, i) => <li key={i} className="break-words">{n}</li>)}</ul>
        </div>
      ) : null}
    </Section>
  );
}

function ValuationSection({ orgId, allowed }: { orgId: string; allowed: boolean }) {
  const { t, lang } = useLang();
  const valuation = useApi<Valuation>(allowed ? `/orgs/${orgId}/inventory-ops/valuation` : null);
  return (
    <Section title={t.ai_in_valuation} hint={t.ai_in_hint}>
      {!allowed ? <Empty>{t.ai_forbidden}</Empty> : null}
      {allowed && valuation.loading && !valuation.data ? <Skeleton lines={4} /> : null}
      {allowed && valuation.error ? <ErrorBox error={valuation.error} onRetry={valuation.refresh} /> : null}
      {allowed && valuation.data ? (
        <>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
            <SummaryCard label={t.ai_in_totalValue} value={valuation.data.totalValue == null ? t.ai_notAvailable : `${num(valuation.data.totalValue, lang)} ${valuation.data.reportingCurrency}`} tone={valuation.data.totalValue == null ? 'warn' : undefined} />
            <SummaryCard label={t.ai_in_valuationStatus} value={statusLabel(t, valuation.data.status)} tone={valuation.data.status === 'Complete' ? 'ok' : 'warn'} />
            <SummaryCard label={t.ai_in_valuationPolicy} value={valuationPolicyLabel(t, valuation.data.valuationPolicy)} />
            <SummaryCard label={t.ai_in_onHandUnits} value={num(valuation.data.totalOnHandQuantity, lang)} />
            <SummaryCard label={t.ai_in_availableUnits} value={num(valuation.data.valuedQuantity, lang)} />
            <SummaryCard label={t.ai_in_unvalued} value={num(valuation.data.unvaluedQuantity, lang)} />
          </div>
          <div className="mt-3">
            {valuation.data.lines.length === 0 ? <p className="text-xs st-mute">{t.ai_in_noValuation}</p> : (
              <ScopeTable label={t.ai_in_valuation}>
                <thead><tr>
                  <th className={TH}>{t.ai_item}</th><th className={TH}>{t.ai_trc_lot}</th><th className={TH}>{t.ai_location}</th>
                  <th className={TH}>{t.ai_in_valLineQty}</th><th className={TH}>{t.ai_in_valLineCost}</th>
                  <th className={TH}>{t.ai_in_valLineValue}</th><th className={TH}>{t.ai_in_valLineSource}</th>
                  <th className={TH}>{t.ai_in_valLineStatus}</th><th className={TH}>{t.ai_in_valLineLimitation}</th>
                </tr></thead>
                <tbody>
                  {valuation.data.lines.map((l, i) => (
                    <tr key={`${l.itemId}:${l.lotId ?? 'none'}:${l.locationId}:${i}`}>
                      <td className={TD}><span className="font-mono" dir="ltr">{l.itemSku}</span> {l.itemName}</td>
                      <td className={TD}><span className="font-mono" dir="ltr">{l.lotNumber ?? '—'}</span></td>
                      <td className={TD}>{l.locationName}</td>
                      <td className={`${TD} tnum`}>{num(l.quantity, lang)}</td>
                      <td className={`${TD} tnum`}>{l.unitCost == null ? '—' : num(l.unitCost, lang)}</td>
                      <td className={`${TD} tnum`}>{l.value == null ? '—' : `${num(l.value, lang)} ${l.currency ?? ''}`}</td>
                      <td className={TD}>{l.costSource ?? '—'}</td>
                      <td className={TD}><StatusPill code={l.valued ? 'Complete' : 'Unavailable'} /></td>
                      <td className={TD}>{l.limitation ?? '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </ScopeTable>
            )}
          </div>
          {valuation.data.definitions.length > 0 ? (
            <ul className="mt-2 list-disc space-y-1 ps-5 text-xs st-mute">{valuation.data.definitions.map((d, i) => <li key={i} className="break-words">{d}</li>)}</ul>
          ) : null}
        </>
      ) : null}
    </Section>
  );
}

function ReplenishmentSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const replenishment = useApi<Replenishment>(`/orgs/${orgId}/inventory-ops/replenishment`);
  return (
    <Section title={t.ai_in_replenishment}>
      {replenishment.loading && !replenishment.data ? <Skeleton lines={4} /> : null}
      {replenishment.error ? <ErrorBox error={replenishment.error} onRetry={replenishment.refresh} /> : null}
      {replenishment.data ? (
        <>
          {replenishment.data.suggestions.length === 0 ? <p className="text-xs st-mute">{t.ai_in_noSuggestions}</p> : (
            <ul className="flex flex-col gap-2">
              {replenishment.data.suggestions.map((s) => (
                <li key={s.itemId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <span className="min-w-0 break-words text-sm font-semibold"><span className="font-mono" dir="ltr">{s.itemSku}</span> · {s.itemName}</span>
                    <StatusPill code={s.status} />
                  </div>
                  <div className="mt-2 grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-6">
                    <Mini label={t.ai_lot_onHand} value={qty(s.onHand, s.unit, lang)} />
                    <Mini label={t.ai_lot_reserved} value={qty(s.reserved, s.unit, lang)} />
                    <Mini label={t.ai_lot_quarantined} value={qty(s.quarantined, s.unit, lang)} />
                    <Mini label={t.ai_lot_available} value={qty(s.available, s.unit, lang)} />
                    <Mini label={t.ai_item_reorderPoint} value={s.reorderPoint == null ? '—' : qty(s.reorderPoint, s.unit, lang)} />
                    <Mini label={t.ai_in_forecast} value={qty(s.forecastDemand, s.unit, lang)} />
                    <Mini label={t.ai_in_incoming} value={qty(s.expectedIncoming, s.unit, lang)} />
                    <Mini label={t.ai_in_suggested} value={qty(s.suggestedReplenishment, s.unit, lang)} />
                    <Mini label={t.ai_item_leadTime} value={s.leadTimeDays == null ? '—' : num(s.leadTimeDays, lang, 0)} />
                    <Mini label={t.ai_in_totalConsumed} value={qty(s.historicalConsumption, s.unit, lang)} />
                  </div>
                  {s.reasons.length > 0 ? (
                    <p className="mt-2 break-words st-mute">{t.ai_in_reasons}: {s.reasons.join(' · ')}</p>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
          {replenishment.data.definitions.length > 0 ? (
            <div className="mt-3">
              <p className="text-xs font-semibold">{t.ai_in_definitions}</p>
              <ul className="mt-1 list-disc space-y-1 ps-5 text-xs st-mute">{replenishment.data.definitions.map((d, i) => <li key={i} className="break-words">{d}</li>)}</ul>
            </div>
          ) : null}
        </>
      ) : null}
    </Section>
  );
}

function AnalyticsSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const analytics = useApi<InventoryAnalytics>(`/orgs/${orgId}/inventory-ops/analytics`);
  return (
    <Section title={t.ai_in_analytics}>
      {analytics.loading && !analytics.data ? <Skeleton lines={4} /> : null}
      {analytics.error ? <ErrorBox error={analytics.error} onRetry={analytics.refresh} /> : null}
      {analytics.data ? (
        <>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-5">
            <SummaryCard label={t.ai_in_totalMovements} value={num(analytics.data.totalMovements, lang, 0)} />
            <SummaryCard label={t.ai_in_totalConsumed} value={num(analytics.data.totalConsumedQuantity, lang)} />
            <SummaryCard label={t.ai_in_totalWasted} value={num(analytics.data.totalWastedQuantity, lang)} tone="warn" />
            <SummaryCard label={t.ai_in_consumptionValue} value={analytics.data.consumptionValue == null ? t.ai_notAvailable : `${num(analytics.data.consumptionValue, lang)} ${analytics.data.reportingCurrency}`} />
            <SummaryCard label={t.ai_in_currency} value={analytics.data.reportingCurrency} />
          </div>
          <div className="mt-3 grid min-w-0 grid-cols-1 gap-3 lg:grid-cols-3">
            <KeyList title={t.ai_in_movementsByType} rows={analytics.data.movementsByType} lang={lang} />
            <KeyList title={t.ai_in_consumptionByItem} rows={analytics.data.consumptionByItem} lang={lang} />
            <KeyList title={t.ai_in_wasteByItem} rows={analytics.data.wasteByItem} lang={lang} />
          </div>
          {analytics.data.turnover.length > 0 ? (
            <div className="mt-4">
              <p className="mb-1 text-sm font-semibold">{t.ai_in_turnover}</p>
              <ScopeTable label={t.ai_in_turnover}>
                <thead><tr>
                  <th className={TH}>{t.ai_date}</th><th className={TH}>{t.ai_mov_Receipt}</th><th className={TH}>{t.ai_mov_Issue}</th>
                  <th className={TH}>{t.ai_mov_Consume}</th><th className={TH}>{t.ai_mov_Waste}</th><th className={TH}>{t.ai_lot_onHand}</th>
                </tr></thead>
                <tbody>
                  {analytics.data.turnover.map((r) => (
                    <tr key={r.period}>
                      <td className={TD}>{r.period}</td>
                      <td className={`${TD} tnum`}>{num(r.receiptQuantity, lang)}</td>
                      <td className={`${TD} tnum`}>{num(r.issueQuantity, lang)}</td>
                      <td className={`${TD} tnum`}>{num(r.consumedQuantity, lang)}</td>
                      <td className={`${TD} tnum`}>{num(r.wastedQuantity, lang)}</td>
                      <td className={`${TD} tnum`}>{num(r.closingOnHand, lang)}</td>
                    </tr>
                  ))}
                </tbody>
              </ScopeTable>
            </div>
          ) : null}
          {analytics.data.expiryRisk.length > 0 ? (
            <div className="mt-4">
              <p className="mb-1 text-sm font-semibold">{t.ai_in_expiryRisk}</p>
              <ul className="flex flex-col gap-1 text-xs">
                {analytics.data.expiryRisk.map((r) => (
                  <li key={r.lotId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                    <span><span className="font-mono font-semibold" dir="ltr">{r.lotNumber}</span> · {r.itemSku} {r.itemName}</span>
                    <span className="tnum st-mute">{qty(r.onHand, '', lang)} · {dateText(r.effectiveExpiryDate, lang)} · {r.daysToExpiry == null ? '—' : `${num(r.daysToExpiry, lang, 0)} ${t.ai_date}`}</span>
                    <StatusPill code={r.status} />
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          {analytics.data.traceabilityCompleteness.length > 0 ? (
            <div className="mt-4">
              <p className="mb-1 text-sm font-semibold">{t.ai_in_traceCompleteness}</p>
              <ul className="flex flex-col gap-1 text-xs">
                {analytics.data.traceabilityCompleteness.map((r) => (
                  <li key={r.status} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                    <span><StatusPill code={r.status} /></span>
                    <span className="tnum st-mute">{t.ai_trc_batches}: {num(r.lotCount, lang, 0)} · {t.ai_lot_onHand}: {num(r.onHandQuantity, lang)}</span>
                  </li>
                ))}
              </ul>
            </div>
          ) : null}
          {analytics.data.definitions.length > 0 ? (
            <ul className="mt-3 list-disc space-y-1 ps-5 text-xs st-mute">{analytics.data.definitions.map((d, i) => <li key={i} className="break-words">{d}</li>)}</ul>
          ) : null}
        </>
      ) : null}
    </Section>
  );
}

function KeyList({ title, rows, lang }: { title: string; rows: { key: string; label: string; quantity: number; count: number; value?: number | null }[]; lang: 'fa' | 'ar' | 'en' | 'de' | 'ru' }) {
  return (
    <div className="min-w-0">
      <p className="mb-1 text-xs font-semibold">{title}</p>
      {rows.length === 0 ? <p className="text-xs st-mute">—</p> : (
        <ul className="flex flex-col gap-1 text-xs">
          {rows.map((r) => (
            <li key={r.key} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
              <span className="min-w-0 break-words">{r.label || r.key}</span>
              <span className="tnum st-mute">{num(r.quantity, lang)} · {num(r.count, lang, 0)}</span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function ReconciliationSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const reconciliation = useApi<InventoryReconciliation>(`/orgs/${orgId}/inventory-ops/reconciliation`);
  const [runResult, setRunResult] = useState<InventoryReconciliation | null>(null);
  const mutation = useMutation();
  const data = runResult ?? reconciliation.data;

  async function run() {
    if (mutation.busy) return;
    let next: InventoryReconciliation | null = null;
    const ok = await mutation.run(async () => {
      next = await api<InventoryReconciliation>(`/orgs/${orgId}/inventory-ops/reconciliation/run`, { method: 'POST' });
    }, () => reconciliation.refresh());
    if (ok && next) setRunResult(next);
  }

  return (
    <Section title={t.ai_in_reconciliation}
      action={<Button type="button" onClick={() => void run()} disabled={mutation.busy}>{t.ai_in_runReconciliation}</Button>}>
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      {reconciliation.loading && !data ? <Skeleton lines={3} /> : null}
      {reconciliation.error ? <ErrorBox error={reconciliation.error} onRetry={reconciliation.refresh} /> : null}
      {data ? (
        <>
          <div className="mb-2 flex flex-wrap items-center gap-2 text-xs st-mute">
            <StatusPill code={data.overallStatus} />
            {data.checkedAtUtc ? <span>{t.ai_in_lastChecked}: {dateTimeText(data.checkedAtUtc)}</span> : null}
          </div>
          <ScopeTable label={t.ai_in_reconciliation}>
            <thead><tr>
              <th className={TH}>{t.ai_in_check}</th><th className={TH}>{t.ai_code}</th><th className={TH}>{t.ai_in_result}</th>
              <th className={TH}>{t.ai_in_issueCount}</th><th className={TH}>{t.ai_in_detail}</th>
            </tr></thead>
            <tbody>
              {data.checks.map((c) => (
                <tr key={c.code}>
                  <td className={TD}>{c.title}</td>
                  <td className={TD}><span className="font-mono" dir="ltr">{c.code}</span></td>
                  <td className={TD}><StatusPill code={c.status} /></td>
                  <td className={`${TD} tnum`}>{num(c.issueCount, undefined, 0)}</td>
                  <td className={TD}>{c.detail}</td>
                </tr>
              ))}
            </tbody>
          </ScopeTable>
          <div className="mt-3">
            <p className="mb-1 text-xs font-semibold">{t.ai_in_findings}</p>
            {data.findings.length === 0 ? <p className="text-xs st-mute">{t.ai_in_noFindings}</p> : (
              <ul className="flex flex-col gap-1 text-xs">
                {data.findings.map((f, i) => (
                  <li key={`${f.code}:${i}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5">
                    <StatusPill code={f.severity} /> <span className="font-mono" dir="ltr">{f.code}</span>
                    <span className="block break-words">{f.message}</span>
                    {f.reference ? <span className="block break-words st-mute">{f.reference}</span> : null}
                  </li>
                ))}
              </ul>
            )}
          </div>
        </>
      ) : null}
    </Section>
  );
}

function MaintenanceSection({ orgId, allowed }: { orgId: string; allowed: boolean }) {
  const { t, lang } = useLang();
  const [result, setResult] = useState<MaintenanceResult | null>(null);
  const [jobId, setJobId] = useState<string | null>(null);
  const mutation = useMutation();

  async function scan() {
    if (mutation.busy) return;
    let next: MaintenanceResult | null = null;
    const ok = await mutation.run(async () => {
      next = await api<MaintenanceResult>(`/orgs/${orgId}/inventory-ops/maintenance/scan`, { method: 'POST' });
    });
    if (ok && next) { setResult(next); setJobId(null); }
  }

  async function enqueue() {
    if (mutation.busy) return;
    let next: string | null = null;
    const ok = await mutation.run(async () => {
      const res = await api<{ jobId: string }>(`/orgs/${orgId}/inventory-ops/maintenance/scan-job`, { method: 'POST' });
      next = res.jobId;
    });
    if (ok && next) { setJobId(next); setResult(null); }
  }

  return (
    <Section title={t.ai_in_maintenance}>
      <MutationFeedback mutation={mutation} message={t.ai_saved} />
      {allowed ? (
        <div className="flex flex-wrap gap-2">
          <Button type="button" disabled={mutation.busy} onClick={() => void scan()}>{t.ai_in_scanNow}</Button>
          <SecondaryButton type="button" disabled={mutation.busy} onClick={() => void enqueue()}>{t.ai_in_scanJob}</SecondaryButton>
        </div>
      ) : <p className="text-xs st-mute">{t.ai_forbidden}</p>}
      {jobId ? <p className="mt-2 break-words text-xs st-mute">Job: <span className="font-mono" dir="ltr">{jobId}</span></p> : null}
      {result ? (
        <div className="mt-3">
          <p className="mb-1 text-xs font-semibold">{t.ai_in_scanResult} · {dateTimeText(result.scannedAtUtc, lang)}</p>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-5">
            <SummaryCard label={t.ai_in_expiringNotified} value={num(result.expiringNotified, lang, 0)} />
            <SummaryCard label={t.ai_in_expiredMarked} value={num(result.expiredMarked, lang, 0)} tone="warn" />
            <SummaryCard label={t.ai_in_replenishmentAlerts} value={num(result.replenishmentAlerts, lang, 0)} tone="warn" />
            <SummaryCard label={t.ai_in_reconStatus} value={statusLabel(t, result.reconciliationStatus)} />
            <SummaryCard label={t.ai_in_reconFindings} value={num(result.reconciliationFindings, lang, 0)} />
          </div>
          {result.messages.length > 0 ? (
            <ul className="mt-2 list-disc space-y-1 ps-5 text-xs st-mute">{result.messages.map((m, i) => <li key={i} className="break-words">{m}</li>)}</ul>
          ) : null}
        </div>
      ) : null}
    </Section>
  );
}

function SettingsSection({ orgId, canEdit }: { orgId: string; canEdit: boolean }) {
  const { t, lang } = useLang();
  const settings = useApi<InventorySettings>(`/orgs/${orgId}/inventory-ops/settings`);
  const [form, setForm] = useState<InventorySettings | null>(null);
  const mutation = useMutation();
  const data = form ?? settings.data;

  function edit<K extends keyof InventorySettings>(key: K, value: InventorySettings[K]) {
    if (!settings.data) return;
    setForm({ ...(form ?? settings.data), [key]: value });
  }

  async function save(e: FormEvent) {
    e.preventDefault();
    if (mutation.busy || !data) return;
    const ok = await mutation.run(() => api(`/orgs/${orgId}/inventory-ops/settings`, {
      method: 'PUT',
      body: JSON.stringify({
        advancedInventoryEnabled: data.advancedInventoryEnabled, requireBatchTracking: data.requireBatchTracking,
        requireExpiryTracking: data.requireExpiryTracking, defaultSelectionPolicy: data.defaultSelectionPolicy,
        expiryWarningDays: data.expiryWarningDays, expirySafetyBufferDays: data.expirySafetyBufferDays,
        requireIncomingInspection: data.requireIncomingInspection,
        autoQuarantineOnStorageDeviation: data.autoQuarantineOnStorageDeviation,
        allowPartialReservations: data.allowPartialReservations,
        requireAdjustmentApproval: data.requireAdjustmentApproval, valuationPolicy: data.valuationPolicy,
        valuationCurrency: data.valuationCurrency, recallEnabled: data.recallEnabled,
        replenishmentEnabled: data.replenishmentEnabled, expectedRowVersion: data.rowVersion ?? null,
      }),
    }), () => {
      setForm(null);
      settings.refresh();
    });
    if (ok) setForm(null);
  }

  return (
    <Section title={t.ai_in_settings}>
      {settings.loading && !settings.data ? <Skeleton lines={4} /> : null}
      {settings.error ? <ErrorBox error={settings.error} onRetry={settings.refresh} /> : null}
      {data ? (
        <form className="flex flex-col gap-3" onSubmit={(e) => void save(e)}>
          <MutationFeedback mutation={mutation} message={t.ai_saved} />
          <fieldset disabled={!canEdit} className="m-0 min-w-0 border-0 p-0">
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
              <CheckField label={t.ai_set_advancedEnabled} checked={data.advancedInventoryEnabled} onChange={(v) => edit('advancedInventoryEnabled', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_batch} checked={data.requireBatchTracking} onChange={(v) => edit('requireBatchTracking', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_expiry} checked={data.requireExpiryTracking} onChange={(v) => edit('requireExpiryTracking', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_incomingInspection} checked={data.requireIncomingInspection} onChange={(v) => edit('requireIncomingInspection', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_autoQuarantine} checked={data.autoQuarantineOnStorageDeviation} onChange={(v) => edit('autoQuarantineOnStorageDeviation', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_partialReservations} checked={data.allowPartialReservations} onChange={(v) => edit('allowPartialReservations', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_adjustmentApproval} checked={data.requireAdjustmentApproval} onChange={(v) => edit('requireAdjustmentApproval', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_recallEnabled} checked={data.recallEnabled} onChange={(v) => edit('recallEnabled', v)} disabled={!canEdit} />
              <CheckField label={t.ai_set_replenishmentEnabled} checked={data.replenishmentEnabled} onChange={(v) => edit('replenishmentEnabled', v)} disabled={!canEdit} />
            </div>
            <div className="mt-3 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.ai_set_policy}>
                <Select value={data.defaultSelectionPolicy} onChange={(e) => edit('defaultSelectionPolicy', e.target.value)} disabled={!canEdit}>
                  {['Fefo', 'Fifo', 'SpecificBatch'].map((p) => <option key={p} value={p}>{policyLabel(t, p)}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_set_warnDays}>
                <TextInput inputMode="numeric" value={String(data.expiryWarningDays)} onChange={(e) => edit('expiryWarningDays', optionalInt(e.target.value) ?? 0)} disabled={!canEdit} />
              </Field>
              <Field label={t.ai_set_safetyDays}>
                <TextInput inputMode="numeric" value={String(data.expirySafetyBufferDays)} onChange={(e) => edit('expirySafetyBufferDays', optionalInt(e.target.value) ?? 0)} disabled={!canEdit} />
              </Field>
              <Field label={t.ai_set_valuationPolicy}>
                <Select value={data.valuationPolicy} onChange={(e) => edit('valuationPolicy', e.target.value)} disabled={!canEdit}>
                  {['SpecificLotReceiptCost', 'Fifo', 'WeightedAverage'].map((p) => <option key={p} value={p}>{valuationPolicyLabel(t, p)}</option>)}
                </Select>
              </Field>
              <Field label={t.ai_set_valuationCurrency}>
                <TextInput value={data.valuationCurrency} onChange={(e) => edit('valuationCurrency', e.target.value.toUpperCase())} maxLength={3} disabled={!canEdit} />
              </Field>
            </div>
          </fieldset>
          <p className="text-xs st-mute">{t.ai_updatedAt}: {dateTimeText(data.updatedAtUtc, lang)}</p>
          {canEdit ? (
            <div className="flex justify-end">
              <Button type="submit" disabled={mutation.busy}>{t.ai_set_save}</Button>
            </div>
          ) : null}
        </form>
      ) : null}
    </Section>
  );
}

function Mini({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2">
      <div className="break-words text-[0.6875rem] st-mute">{label}</div>
      <div className="tnum mt-0.5 break-words text-xs font-bold">{value}</div>
    </div>
  );
}
