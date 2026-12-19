// Phase 33: Smart Inventory & Material Traceability workspace.
// Every quantity is derived by the server from the stock ledger; this page never
// computes or submits an authoritative balance. Quality decisions require the
// existing quality permissions and are never hidden behind inventory actions.

import { useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { ApiError, api } from '../api/client';
import { usePermissions } from '../auth/usePermissions';
import {
  ConfirmDialog,
  Dialog,
  Empty,
  ErrorBox,
  Field,
  Page,
  Pill,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  TableCaption,
  TextInput,
  useMutation,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button } from '../components/ui/button';
import { useApi } from '../components/useApi';
import { WarehousesPanel } from '../components/inventoryAdvanced/WarehousesPanel';
import { ReceiptsPanel } from '../components/inventoryAdvanced/ReceiptsPanel';
import { BatchesPanel } from '../components/inventoryAdvanced/BatchesPanel';
import { ReservationsPanel } from '../components/inventoryAdvanced/ReservationsPanel';
import { OperationsPanel } from '../components/inventoryAdvanced/OperationsPanel';
import { TraceRecallPanel } from '../components/inventoryAdvanced/TraceRecallPanel';
import { StoragePanel } from '../components/inventoryAdvanced/StoragePanel';
import { InsightsPanel } from '../components/inventoryAdvanced/InsightsPanel';

/** A 403 from an inventory endpoint is a permission denial, never a generic
 *  fetch failure. Callers render the denied copy inside an Empty instead of
 *  an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

/** Server data-limitation notes are stable English sentences; show them in
 *  the active locale and keep unknown future notes visible as-is. */
import { formatDate, formatDateTime } from '../i18n/format';
import { useLang, tx } from '../i18n/lang';
import { serverTextList } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';

type Tab = 'overview' | 'catalog' | 'receiving' | 'lots' | 'issues' | 'counts'
  | 'warehouses' | 'receipts' | 'batches' | 'reservations' | 'operations' | 'trace' | 'storage' | 'insights';

const TAB_KEYS: Tab[] = [
  'overview', 'catalog', 'receiving', 'lots', 'issues', 'counts',
  'warehouses', 'receipts', 'batches', 'reservations', 'operations', 'trace', 'storage', 'insights',
];

// ---- Shared chrome for this workspace (local, not global styles) ----------
const panelCls = 'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3';
const cardCls =
  'min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] ease-[var(--ease-out)]';

/** Unit is metadata: one compact chip keeps quantity columns aligned. */
function UnitChip({ unit }: { unit: string }) {
  if (!unit) return null;
  return (
    <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] font-semibold st-mute">
      {unit}
    </span>
  );
}

/** Invalid-field treatment shared by every numeric/reason input here. */
const invalidCls = 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]';

/** Stable server enums are displayed through the dictionary, never raw. */
function trackingLabel(t: Dict, mode: string): string {
  return mode === 'Lot' ? t.icTrackingLot : mode === 'None' ? t.icTrackingNone : mode;
}

function itemStatusLabel(t: Dict, status: string): string {
  const labels: Record<string, string> = {
    Active: t.icStatusActive, Restricted: t.icStatusRestricted,
    Inactive: t.icStatusInactive, Discontinued: t.icStatusDiscontinued,
    Archived: t.icStatusArchived,
  };
  return labels[status] ?? status;
}

interface ApiState<T> { data: T | null; error: unknown; loading: boolean; refresh: () => void }

interface Item {
  itemId: string; sku: string; name: string; category: string; unit: string;
  supplier?: string | null; manufacturer?: string | null; isActive: boolean;
  trackingMode?: string; itemStatus?: string; barcode?: string | null;
  requiresExpiry?: boolean; requiresInspection?: boolean; reorderThreshold?: number | null;
}
interface Location {
  locationId: string; name: string; isActive: boolean; code?: string | null;
  branchId?: string | null; parentLocationId?: string | null;
  locationType?: string; isQuarantine?: boolean;
}
interface Overview {
  activeItems: number; trackedItems: number; activeLots: number; expiringLots: number;
  expiredLots: number; quarantinedLots: number; awaitingInspectionLots: number;
  lowStockItems: number; activeReservations: number; openIssues: number;
  activeQualityHolds: number; calculatedAtUtc: string; dataNotes: string[];
  dataNoteCodes?: string[] | null;
}
interface Shortage {
  itemId: string; sku: string; name: string; unit: string; onHand: number;
  reserved: number; available: number; reorderThreshold?: number | null;
  belowReorder: boolean; activeLots: number;
}
interface LotStockPosition {
  locationId: string; locationName: string; onHand: number; reserved: number;
  available: number; isQuarantineLocation: boolean;
}
interface Lot {
  lotId: string; itemId: string; itemSku: string; itemName: string; lotNumber: string;
  supplierLot?: string | null; manufacturerLot?: string | null; supplierId?: string | null;
  purchaseOrderId?: string | null; receiptMovementId?: string | null;
  initialLocationId?: string | null; status: string; inspectionRequired: boolean;
  manufactureDate?: string | null; expiryDate?: string | null; receivedAtUtc: string;
  notes?: string | null; onHand: number; reserved: number; available: number;
  isExpired: boolean; expiryUnknown: boolean; hasActiveQualityHold: boolean;
  locations: LotStockPosition[];
}
interface Disposal {
  disposalId: string; itemId: string; lotId?: string | null; locationId: string;
  locationName: string; quantity: number; unit: string; reason: string;
  processReference?: string | null; notes?: string | null; movementId?: string | null;
  actorMembershipId: string; createdAtUtc: string;
}
interface Conversion {
  conversionId: string; itemId: string; fromUnit: string; toUnit: string;
  factor: number; approved: boolean; effectiveFrom: string; effectiveTo?: string | null;
  note?: string | null;
}
interface TraceMovement {
  movementId: string; type: string; quantity: number; unit: string;
  locationId?: string | null; locationName?: string | null; caseId?: string | null;
  caseNumber?: string | null; taskId?: string | null; reservationId?: string | null;
  lot?: string | null; createdAtUtc: string; relatedIssueId?: string | null;
}
interface IssueTx {
  transactionId: string; kind: string; quantity: number; unit: string;
  destinationLocationId?: string | null; destinationLocationName?: string | null;
  movementId?: string | null; reason: string; note?: string | null; source: string;
  actorMembershipId: string; createdAtUtc: string;
}
interface Issue {
  issueId: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null; locationId: string;
  locationName: string; reservationId?: string | null; caseId?: string | null;
  caseNumber?: string | null; taskId?: string | null; reference?: string | null;
  quantity: number; unit: string; status: string; consumedQuantity: number;
  returnedQuantity: number; wastedQuantity: number; remainingQuantity: number;
  notes?: string | null; issuedByMembershipId: string; issuedAtUtc: string;
  transactions: IssueTx[];
}
interface ForwardTrace {
  lot: Lot; movements: TraceMovement[]; issues: Issue[]; caseIds: string[];
  caseNumbers: string[]; taskIds: string[]; completenessNotes: string[];
  completenessNoteCodes?: string[] | null;
}
interface BackwardTrace {
  lot: Lot; receipts: TraceMovement[]; completenessNotes: string[];
  completenessNoteCodes?: string[] | null;
}
interface RecallImpact {
  lotId: string; lotNumber: string; itemId: string; itemSku: string; itemName: string;
  currentOnHand: number; reserved: number; issued: number; consumed: number;
  returned: number; wasted: number; disposed: number; locations: LotStockPosition[];
  issues: Issue[]; caseIds: string[]; caseNumbers: string[]; taskIds: string[];
  qualityHoldIds: string[]; completenessNotes: string[];
  completenessNoteCodes?: string[] | null;
}

function tabLabel(t: Dict, tab: Tab): string {
  const map: Record<Tab, keyof Dict> = {
    overview: 'icTabOverview', catalog: 'icTabCatalog', receiving: 'icTabReceiving',
    lots: 'icTabLots', issues: 'icTabIssues', counts: 'icTabCounts',
    warehouses: 'ai_tab_warehouses', receipts: 'ai_tab_receipts', batches: 'ai_tab_batches',
    reservations: 'ai_tab_reservations', operations: 'ai_tab_operations', trace: 'ai_tab_trace',
    storage: 'ai_tab_storage', insights: 'ai_tab_insights',
  };
  return t[map[tab]];
}

function qty(value: number, unit: string, lang: string): string {
  const formatted = new Intl.NumberFormat(lang === 'fa' ? 'fa-IR' : lang === 'ar' ? 'ar-SA' : lang === 'de' ? 'de-DE' : lang === 'ru' ? 'ru-RU' : 'en-US', {
    maximumFractionDigits: 4,
  }).format(value);
  return `${formatted} ${unit}`;
}

function lotTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Accepted') return 'ok';
  if (status === 'AwaitingInspection') return 'info';
  if (status === 'Quarantined' || status === 'Expired') return 'warn';
  if (status === 'Rejected' || status === 'Recalled' || status === 'Disposed') return 'err';
  return 'mute';
}

function uuid(): string {
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random()}`;
}

function useEffectivePermissions(orgId: string | undefined) {
  const { can } = usePermissions(orgId);
  return can;
}

function Metric({ label, value, tone, onClick }: {
  label: string; value: number | string; tone?: 'ok' | 'warn' | 'err' | 'info'; onClick?: () => void;
}) {
  const valueTone =
    tone === 'err' ? 'text-[var(--err)]'
      : tone === 'warn' ? 'text-[var(--warn)]'
        : tone === 'ok' ? 'text-[var(--ok)]'
          : tone === 'info' ? 'text-[var(--info)]'
            : '';
  const dot = tone === 'err' ? 'bg-[var(--err)]' : tone === 'warn' ? 'bg-[var(--warn)]' : tone === 'ok' ? 'bg-[var(--ok)]' : 'bg-[var(--info)]';
  const body = (
    <>
      <span className="flex items-start justify-between gap-2">
        <span className="block min-w-0 break-words text-[0.65rem] font-semibold uppercase leading-snug tracking-[0.06em] st-faint min-[380px]:text-[0.6875rem]">{label}</span>
        {tone ? <span aria-hidden className={`mt-1 h-1.5 w-1.5 shrink-0 rounded-full ${dot}`} /> : null}
      </span>
      <span className={`tnum mt-1.5 block break-words font-display text-xl leading-tight font-bold min-[380px]:text-2xl ${valueTone}`}>{value}</span>
    </>
  );
  const cls = `${cardCls} min-w-0 p-2.5 text-start min-[380px]:p-3 ${onClick ? 'hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]' : ''}`;
  return onClick
    ? <button type="button" onClick={onClick} className={`min-h-[44px] ${cls}`}>{body}</button>
    : <div className={cls}>{body}</div>;
}

export function InventoryCenterPage() {
  const { orgId } = useParams();
  const { t } = useLang();
  const [params, setParams] = useSearchParams();
  const tabParam = params.get('tab');
  const tab: Tab = TAB_KEYS.includes(tabParam as Tab) ? (tabParam as Tab) : 'overview';
  const can = useEffectivePermissions(orgId);
  const id = orgId ?? '';

  const overview = useApi<Overview>(`/orgs/${id}/inventory-center/overview`);
  const items = useApi<{ items: Item[]; total: number }>(`/orgs/${id}/inventory/items?page=1&pageSize=200`);
  const locations = useApi<Location[]>(`/orgs/${id}/inventory-center/locations/tree`);

  function setTab(next: Tab) {
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p);
  }

  return (
    <Page
      title={t.icTitle}
      eyebrow={t.icEyebrow}
      description={t.icDescription}
      actions={<Link className="inline-flex min-h-[44px] items-center text-sm font-semibold text-[var(--accent-ink)] underline underline-offset-4" to={`/org/${id}/inventory`}>{t.icOpenLegacy}</Link>}
    >
      <div className="flex flex-col gap-4">
        <div role="tablist" aria-label={t.icTitle} className="grid grid-cols-2 gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 min-[440px]:grid-cols-3 sm:flex sm:flex-wrap">
          {TAB_KEYS.map((key) => (
            <button
              key={key}
              type="button"
              id={`inventory-center-tab-${key}`}
              role="tab"
              aria-selected={tab === key}
              aria-controls={`inventory-center-panel-${key}`}
              onClick={() => setTab(key)}
              className={`inline-flex min-h-[44px] min-w-0 items-center justify-center break-words rounded-[var(--r-pill)] px-3 py-1.5 text-center text-sm font-semibold leading-tight transition-colors duration-[var(--dur-std)] ${tab === key ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]' : 'st-mute hover:bg-[var(--surface)] hover:text-[var(--ink)]'}`}
            >
              {tabLabel(t, key)}
            </button>
          ))}
        </div>

        <div id={`inventory-center-panel-${tab}`} role="tabpanel" aria-labelledby={`inventory-center-tab-${tab}`} className="min-w-0">
        {tab === 'overview' ? (
          <OverviewTab orgId={id} overview={overview} items={items} onOpen={setTab} />
        ) : tab === 'catalog' ? (
          <CatalogTab orgId={id} items={items} canManage={can('inventory.item.manage')}
            canApproveConversions={can('inventory.count.approve')} />
        ) : tab === 'receiving' ? (
          <ReceivingTab orgId={id} items={items} locations={locations} canReceive={can('inventory.receive')} />
        ) : tab === 'lots' ? (
          <LotsTab orgId={id} itemsState={items} canInspect={can('quality.inspect')}
            canRelease={can('quality.override')} canAdjust={can('inventory.adjust')} />
        ) : tab === 'counts' ? (
          <CountsTab orgId={id} itemsState={items} locations={locations}
            canPerform={can('inventory.count.perform')} canApprove={can('inventory.count.approve')} />
        ) : tab === 'issues' ? (
          <IssuesTab orgId={id} itemsState={items} locations={locations} canIssue={can('inventory.consume')} canInspect={can('quality.inspect')} />
        ) : tab === 'warehouses' ? (
          <WarehousesPanel orgId={id} can={can} />
        ) : tab === 'receipts' ? (
          <ReceiptsPanel orgId={id} can={can} />
        ) : tab === 'batches' ? (
          <BatchesPanel orgId={id} can={can} />
        ) : tab === 'reservations' ? (
          <ReservationsPanel orgId={id} can={can} />
        ) : tab === 'operations' ? (
          <OperationsPanel orgId={id} can={can} />
        ) : tab === 'trace' ? (
          <TraceRecallPanel orgId={id} can={can} />
        ) : tab === 'storage' ? (
          <StoragePanel orgId={id} can={can} />
        ) : (
          <InsightsPanel orgId={id} can={can} />
        )}
        </div>
      </div>
    </Page>
  );
}

function OverviewTab({ orgId, overview, items, onOpen }: {
  orgId: string; overview: ApiState<Overview>; items: ApiState<{ items: Item[]; total: number }>;
  onOpen: (tab: Tab) => void;
}) {
  const { t, lang } = useLang();
  const shortages = useApi<Shortage[]>(`/orgs/${orgId}/inventory-center/shortages`);
  const expiring = useApi<{ items: Lot[]; total: number }>(`/orgs/${orgId}/inventory-center/lots?expiringOnly=true&page=1&pageSize=20`);
  if (overview.loading) return <Skeleton lines={8} />;
  if (overview.error) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  if (!overview.data) return <Empty>{t.icNoData}</Empty>;
  const o = overview.data;
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-3 sm:gap-2.5 lg:grid-cols-6">
        <Metric label={t.icActiveItems} value={o.activeItems} onClick={() => onOpen('catalog')} />
        <Metric label={t.icTrackedItems} value={o.trackedItems} onClick={() => onOpen('catalog')} />
        <Metric label={t.icActiveLots} value={o.activeLots} onClick={() => onOpen('lots')} />
        <Metric label={t.icExpiringLots} value={o.expiringLots} tone="warn" onClick={() => onOpen('lots')} />
        <Metric label={t.icExpiredLots} value={o.expiredLots} tone="err" onClick={() => onOpen('lots')} />
        <Metric label={t.icQuarantinedLots} value={o.quarantinedLots} tone="warn" onClick={() => onOpen('lots')} />
        <Metric label={t.icAwaitingInspection} value={o.awaitingInspectionLots} tone="warn" onClick={() => onOpen('lots')} />
        <Metric label={t.icLowStock} value={o.lowStockItems} tone="warn" onClick={() => onOpen('catalog')} />
        <Metric label={t.icReservations} value={o.activeReservations} onClick={() => onOpen('issues')} />
        <Metric label={t.icOpenIssues} value={o.openIssues} onClick={() => onOpen('issues')} />
        <Metric label={t.icActiveHolds} value={o.activeQualityHolds} tone="err" onClick={() => onOpen('lots')} />
        <Metric label={t.icShortages} value={shortages.data?.length ?? 0} tone="warn" />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.icShortages} hint={t.icLotQuantityHint}>
          {shortages.loading ? <Skeleton lines={3} /> : shortages.error ? <ErrorBox error={shortages.error} onRetry={shortages.refresh} /> : (shortages.data ?? []).length === 0 ? (
            <Empty>{t.icNoShortages}</Empty>
          ) : (
            <>
            <ul className="flex flex-col gap-2 md:hidden">
              {(shortages.data ?? []).map((row) => (
                <li key={row.itemId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                  <p className="flex min-w-0 items-center gap-2">
                    <span aria-hidden className={`h-5 w-1 shrink-0 rounded-[var(--r-pill)] ${row.available <= 0 ? 'bg-[var(--err)]' : row.belowReorder ? 'bg-[var(--warn)]' : 'bg-[var(--ok)]'}`} />
                    <span className="tnum min-w-0 flex-1 truncate font-semibold" dir="ltr">{row.sku}</span>
                    <span className={`tnum shrink-0 whitespace-nowrap text-end font-semibold ${row.available <= 0 ? 'text-[var(--err)]' : row.belowReorder ? 'text-[var(--warn)]' : ''}`}>{qty(row.available, row.unit, lang)}</span>
                  </p>
                  <p className="mt-1 break-words text-sm leading-snug">{row.name}</p>
                  <dl className="tnum mt-2 grid grid-cols-2 gap-2 text-xs">
                    <div className="min-w-0"><dt className="st-faint">{t.icOnHand}</dt><dd className="break-words">{qty(row.onHand, row.unit, lang)}</dd></div>
                    <div className="min-w-0"><dt className="st-faint">{t.icReserved}</dt><dd className="break-words">{qty(row.reserved, row.unit, lang)}</dd></div>
                  </dl>
                </li>
              ))}
            </ul>
            <div className="table-scroll hidden md:block" role="region" tabIndex={0} aria-label={t.icShortages}>
              <table className="w-full min-w-[32rem] text-sm">
                <TableCaption>{t.icShortages}</TableCaption>
                <thead><tr><th scope="col" className="p-2 text-start">{t.sku}</th><th scope="col" className="p-2 text-start">{t.icItem}</th><th scope="col" className="p-2 text-end">{t.icOnHand}</th><th scope="col" className="p-2 text-end">{t.icReserved}</th><th scope="col" className="p-2 text-end">{t.icAvailable}</th></tr></thead>
                <tbody>
                  {(shortages.data ?? []).map((row) => (
                    <tr key={row.itemId}>
                      <td className="p-2 tnum" dir="ltr">
                        <span className="flex items-center gap-2">
                          <span aria-hidden className={`h-5 w-1 shrink-0 rounded-[var(--r-pill)] ${row.available <= 0 ? 'bg-[var(--err)]' : row.belowReorder ? 'bg-[var(--warn)]' : 'bg-[var(--ok)]'}`} />
                          {row.sku}
                        </span>
                      </td>
                      <td className="p-2">{row.name}
                        {row.reorderThreshold != null ? (
                          <span className="tnum block text-xs st-faint">≤ {qty(row.reorderThreshold, row.unit, lang)}</span>
                        ) : null}
                      </td>
                      <td className="p-2 text-end tnum">{qty(row.onHand, row.unit, lang)}</td>
                      <td className="p-2 text-end tnum">{qty(row.reserved, row.unit, lang)}</td>
                      <td className={`p-2 text-end tnum font-semibold ${row.available <= 0 ? 'text-[var(--err)]' : row.belowReorder ? 'text-[var(--warn)]' : ''}`}>{qty(row.available, row.unit, lang)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            </>
          )}
        </Section>

        <Section title={t.icExpiring} hint={t.icExpiringHint}>
          {expiring.loading ? <Skeleton lines={3} /> : expiring.error ? <ErrorBox error={expiring.error} onRetry={expiring.refresh} /> : (expiring.data?.items ?? []).length === 0 ? (
            <Empty>{t.icNoExpiring}</Empty>
          ) : (
            <ul className="flex flex-col gap-1">
              {(expiring.data?.items ?? []).map((lot) => (
                <li
                  key={lot.lotId}
                  className={`relative overflow-hidden ${cardCls} p-2.5`}
                >
                  <span
                    aria-hidden
                    className={`absolute inset-y-0 start-0 w-1 ${lot.isExpired ? 'bg-[var(--err)]' : 'bg-[var(--warn)]'}`}
                  />
                  <div className="flex flex-wrap items-center justify-between gap-2 ps-1.5">
                    <span className="min-w-0 grow shrink basis-full sm:basis-auto">
                      <span className="tnum font-semibold" dir="ltr">{lot.itemSku}</span>{' '}
                      <span className="break-words font-medium">{lot.lotNumber}</span>
                      <span className="block break-words text-xs leading-snug st-faint">{lot.itemName}</span>
                      <span className="tnum mt-0.5 inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] st-mute">
                        {lot.expiryDate ? formatDate(lot.expiryDate, lang) : t.icExpiryUnknown}
                      </span>
                    </span>
                    <span className="flex flex-wrap items-center gap-1.5 max-sm:w-full max-sm:justify-between">
                      <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-semibold">
                        {qty(lot.onHand, itemUnit(lot, items.data?.items ?? []), lang)}
                      </span>
                      <Pill tone={lotTone(lot.status)}>{lot.status}</Pill>
                    </span>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      <Section title={t.icDataNotes} hint={formatDateTime(o.calculatedAtUtc, lang)}>
        <ul className="flex list-disc flex-col gap-2 ps-5 text-xs st-mute">
          {serverTextList(t, o.dataNoteCodes, o.dataNotes).map((note, i) => <li key={i}>{note}</li>)}
        </ul>
      </Section>

      <Section title={t.icTabCatalog} hint={t.icCatalogSummaryHint}>
        {items.loading ? <Skeleton lines={3} /> : items.error ? <ErrorBox error={items.error} onRetry={items.refresh} /> : (
          <p className="text-sm st-mute">{items.data?.total ?? 0} · {t.icActiveItems}</p>
        )}
      </Section>
    </div>
  );
}

function CatalogTab({ orgId, items, canManage, canApproveConversions }: {
  orgId: string; items: ApiState<{ items: Item[]; total: number }>; canManage: boolean;
  canApproveConversions: boolean;
}) {
  const { t, lang } = useLang();
  const [open, setOpen] = useState(false);
  const [selected, setSelected] = useState<string | null>(null);
  const conversions = useApi<Conversion[]>(selected ? `/orgs/${orgId}/inventory-center/items/${selected}/conversions` : null);
  const draftConversions = useApi<{ items: Conversion[]; total: number }>(
    `/orgs/${orgId}/inventory-center/conversions?status=Draft&page=1&pageSize=50`);
  function refreshConversions() {
    conversions.refresh();
    draftConversions.refresh();
  }
  if (items.loading) return <Skeleton lines={6} />;
  if (items.error) return <ErrorBox error={items.error} onRetry={items.refresh} />;
  return (
    <div className="flex flex-col gap-4">
      <Section
        title={t.icTabCatalog}
        hint={t.icLotQuantityHint}
        action={canManage ? <Button type="button" onClick={() => setOpen(true)}>{t.icNewItem}</Button> : null}
      >
        {(items.data?.items ?? []).length === 0 ? <Empty>{t.icNoData}</Empty> : (
          <>
          <ul className="flex flex-col gap-2 md:hidden">
            {(items.data?.items ?? []).map((item) => (
              <li key={item.itemId} className="rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <p className="flex min-w-0 items-center justify-between gap-2">
                  <span className="tnum truncate font-semibold" dir="ltr">{item.sku}</span>
                  <Pill tone={item.isActive ? 'ok' : 'mute'}>{item.isActive ? t.stActive : t.stInactive}</Pill>
                </p>
                <p className="mt-1 break-words text-sm leading-snug">{item.name}</p>
                <p className="mt-0.5 break-words text-xs leading-snug st-faint">{item.category}{item.manufacturer ? ` · ${item.manufacturer}` : ''} · <UnitChip unit={item.unit} /></p>
                <p className="tnum mt-1 break-words text-xs st-faint" dir="ltr">{item.barcode ?? '—'}</p>
                <SecondaryButton type="button" onClick={() => setSelected(selected === item.itemId ? null : item.itemId)} className="mt-2 min-h-[44px]">
                  {t.icConversions}
                </SecondaryButton>
              </li>
            ))}
          </ul>
          <div className="table-scroll hidden md:block" role="region" tabIndex={0} aria-label={t.icTabCatalog}>
            <table className="w-full min-w-[46rem] text-sm">
              <TableCaption>{t.icTabCatalog}</TableCaption>
              <thead>
                <tr>
                  <th scope="col" className="p-2 text-start">{t.sku}</th>
                  <th scope="col" className="p-2 text-start">{t.icItem}</th>
                  <th scope="col" className="p-2 text-start">{t.icTrackingMode}</th>
                  <th scope="col" className="p-2 text-start">{t.icUnit}</th>
                  <th scope="col" className="p-2 text-start">{t.icItemStatus}</th>
                  <th scope="col" className="p-2 text-start">{t.icBarcode}</th>
                  <th scope="col" className="p-2 text-end">{t.icActions}</th>
                </tr>
              </thead>
              <tbody>
                {(items.data?.items ?? []).map((item) => (
                  <tr key={item.itemId}>
                    <td className="p-2 tnum" dir="ltr">{item.sku}</td>
                    <td className="p-2">
                      {item.name}
                      <span className="block text-xs st-faint">{item.category}{item.manufacturer ? ` · ${item.manufacturer}` : ''}</span>
                    </td>
                    <td className="p-2">
                      <span className="flex flex-wrap items-center gap-1">
                        <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-[0.6875rem] font-semibold">
                          {trackingLabel(t, item.trackingMode ?? 'None')}
                        </span>
                        {item.requiresExpiry ? (
                          <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--warn-soft)] px-2 py-0.5 text-[0.6875rem] font-semibold text-[var(--warn)]">
                            {t.icRequiresExpiry}
                          </span>
                        ) : null}
                        {item.requiresInspection ? (
                          <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--info-soft)] px-2 py-0.5 text-[0.6875rem] font-semibold text-[var(--info)]">
                            {t.icRequiresInspection}
                          </span>
                        ) : null}
                      </span>
                    </td>
                    <td className="p-2"><UnitChip unit={item.unit} /></td>
                    <td className="p-2"><Pill tone={item.isActive ? 'ok' : 'mute'}>{item.isActive ? t.stActive : t.stInactive}</Pill></td>
                    <td className="p-2 tnum text-xs" dir="ltr">{item.barcode ?? '—'}</td>
                    <td className="p-2 text-end">
                      <SecondaryButton type="button" onClick={() => setSelected(selected === item.itemId ? null : item.itemId)} className="min-h-[44px]">
                        {t.icConversions}
                      </SecondaryButton>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          </>
        )}
      </Section>

      <DraftConversions orgId={orgId} items={items.data?.items ?? []}
        canApprove={canApproveConversions} queue={draftConversions} onChanged={refreshConversions} />

      {selected ? (
        <Section title={t.icConversions} hint={`${t.icLotQuantityHint} · ${t.icApproved}`}>
          {conversions.loading ? <Skeleton lines={3} /> : conversions.error ? <ErrorBox error={conversions.error} onRetry={conversions.refresh} /> : (
            <>
              {(conversions.data ?? []).length === 0 ? <Empty>{t.icNoConversions}</Empty> : (
                <ul className="mb-3 flex flex-col gap-1 text-sm">
                  {(conversions.data ?? []).map((c) => (
                    <li key={c.conversionId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                      <span className="tnum" dir="ltr">1 {c.fromUnit} = {c.factor} {c.toUnit}</span>
                      <span className="flex items-center gap-2 text-xs st-mute">
                        <Pill tone={c.approved ? 'ok' : 'warn'}>{c.approved ? t.icApproved : t.stDraft}</Pill>
                        {formatDate(c.effectiveFrom, lang)} — {c.effectiveTo ? formatDate(c.effectiveTo, lang) : '—'}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
              {canManage ? <ConversionForm orgId={orgId} itemId={selected} onDone={refreshConversions} items={items.data?.items ?? []} /> : null}
            </>
          )}
        </Section>
      ) : null}

      {open ? <CreateItemDialog orgId={orgId} onClose={() => setOpen(false)} onDone={items.refresh} /> : null}
    </div>
  );
}

function CreateItemDialog({ orgId, onClose, onDone }: { orgId: string; onClose: () => void; onDone: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({
    sku: '', name: '', description: '', category: 'General', unit: 'pc',
    supplier: '', manufacturer: '', manufacturerProductCode: '', barcode: '',
    reorderThreshold: '', trackingMode: 'None', itemStatus: 'Active',
    requiresExpiry: false, requiresInspection: false,
  });
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) {
    setForm((prev) => ({ ...prev, [key]: value }));
  }
  return (
    <Dialog title={t.icCreateItem} onClose={onClose} wide>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className="flex flex-col gap-3"
        onSubmit={(event: FormEvent) => {
          event.preventDefault();
          if (mutation.busy) return;
          void mutation.run(() => api(`/orgs/${orgId}/inventory/items`, {
            method: 'POST',
            body: JSON.stringify({
              sku: form.sku.trim(), name: form.name.trim(),
              description: form.description.trim() || null,
              category: form.category.trim() || 'General', unit: form.unit,
              supplier: form.supplier.trim() || null,
              manufacturer: form.manufacturer.trim() || null,
              manufacturerProductCode: form.manufacturerProductCode.trim() || null,
              barcode: form.barcode.trim() || null,
              reorderThreshold: form.reorderThreshold ? Number(form.reorderThreshold) : null,
              trackingMode: form.trackingMode,
              requiresExpiry: form.requiresExpiry && form.trackingMode === 'Lot',
              requiresInspection: form.requiresInspection && form.trackingMode === 'Lot',
              itemStatus: form.itemStatus,
            }),
          }), () => { onDone(); onClose(); });
        }}
      >
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label={t.sku}><TextInput required value={form.sku} onChange={(e) => set('sku', e.target.value)} maxLength={32} /></Field>
          <Field label={t.icItem}><TextInput required value={form.name} onChange={(e) => set('name', e.target.value)} maxLength={200} /></Field>
          <Field label={t.icCategory}><TextInput value={form.category} onChange={(e) => set('category', e.target.value)} /></Field>
          <Field label={t.icUnit}>
            <Select value={form.unit} onChange={(e) => set('unit', e.target.value)}>
              {['pc', 'pack', 'box', 'set', 'pair', 'disc', 'block', 'g', 'kg', 'mg', 'ml', 'l', 'm', 'cm', 'mm', 'bottle', 'tube', 'cartridge', 'roll'].map((u) => <option key={u} value={u}>{u}</option>)}
            </Select>
          </Field>
          <Field label={t.icTrackingMode}>
            <Select value={form.trackingMode} onChange={(e) => set('trackingMode', e.target.value)}>
              <option value="None">{t.icTrackingNone}</option><option value="Lot">{t.icTrackingLot}</option>
            </Select>
          </Field>
          <Field label={t.icBarcode}><TextInput value={form.barcode} onChange={(e) => set('barcode', e.target.value)} maxLength={64} /></Field>
          <Field label={t.icItemStatus}>
            <Select value={form.itemStatus} onChange={(e) => set('itemStatus', e.target.value)}>
              {['Active', 'Restricted', 'Inactive', 'Discontinued', 'Archived'].map((s) => <option key={s} value={s}>{itemStatusLabel(t, s)}</option>)}
            </Select>
          </Field>
          <Field label={t.reorderLevel}><TextInput inputMode="decimal" value={form.reorderThreshold} onChange={(e) => set('reorderThreshold', e.target.value)} /></Field>
        </div>
        <Field label={t.icNotes}><TextInput value={form.description} onChange={(e) => set('description', e.target.value)} maxLength={500} /></Field>
        <div className="flex flex-wrap gap-x-4 text-sm">
          <label className="flex min-h-[44px] items-center gap-2"><input type="checkbox" checked={form.requiresExpiry} onChange={(e) => set('requiresExpiry', e.target.checked)} />{t.icRequiresExpiry}</label>
          <label className="flex min-h-[44px] items-center gap-2"><input type="checkbox" checked={form.requiresInspection} onChange={(e) => set('requiresInspection', e.target.checked)} />{t.icRequiresInspection}</label>
        </div>
        <div className="flex justify-end gap-2">
          <SecondaryButton type="button" onClick={onClose}>{t.cancel}</SecondaryButton>
          <Button type="submit" disabled={mutation.busy}>{mutation.busy ? '…' : t.icCreateItem}</Button>
        </div>
      </form>
    </Dialog>
  );
}

function ConversionForm({ orgId, itemId, onDone, items }: {
  orgId: string; itemId: string; onDone: () => void; items: Item[];
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const item = items.find((i) => i.itemId === itemId);
  const units = ['pc', 'pack', 'box', 'set', 'pair', 'disc', 'block', 'g', 'kg', 'mg', 'ml', 'l', 'm', 'cm', 'mm', 'bottle', 'tube', 'cartridge', 'roll'];
  const [fromUnit, setFromUnit] = useState('box');
  const [toUnit, setToUnit] = useState(item?.unit ?? 'pc');
  const [factor, setFactor] = useState('');
  const [effectiveFrom, setEffectiveFrom] = useState(new Date().toISOString().slice(0, 10));
  const factorNum = Number(factor);
  const conversionValid = fromUnit !== toUnit && factor.trim() !== '' && Number.isFinite(factorNum) && factorNum > 0 && effectiveFrom !== '';
  return (
    <form
      className={`grid items-end gap-2 sm:grid-cols-5 ${panelCls}`}
      onSubmit={(e) => {
        e.preventDefault();
        if (mutation.busy || !conversionValid) return;
        void mutation.run(() => api(`/orgs/${orgId}/inventory-center/items/${itemId}/conversions`, {
          method: 'POST',
          body: JSON.stringify({
            fromUnit, toUnit, factor: Number(factor), effectiveFrom,
            // A conversion is a proposal: approval is a separate authority action,
            // never granted by the same person who typed the factor.
            effectiveTo: null, note: null, approved: false,
          }),
        }), onDone);
      }}
    >
      {mutation.error ? <div className="sm:col-span-5"><ErrorBox error={mutation.error} /></div> : null}
      <Field label={t.icFromUnit}><Select value={fromUnit} aria-invalid={fromUnit === toUnit || undefined} className={fromUnit === toUnit ? invalidCls : ''} onChange={(e) => setFromUnit(e.target.value)}>{units.map((u) => <option key={u} value={u}>{u}</option>)}</Select></Field>
      <Field label={t.icToUnit}><Select value={toUnit} aria-invalid={fromUnit === toUnit || undefined} className={fromUnit === toUnit ? invalidCls : ''} onChange={(e) => setToUnit(e.target.value)}>{units.map((u) => <option key={u} value={u}>{u}</option>)}</Select></Field>
      <Field label={t.icFactor}>
        <TextInput
          inputMode="decimal"
          required
          value={factor}
          onChange={(e) => setFactor(e.target.value)}
          aria-invalid={(factor.trim() !== '' && !(factorNum > 0)) || undefined}
          className={`tnum ${factor.trim() !== '' && !(factorNum > 0) ? invalidCls : ''}`}
        />
        {factor.trim() !== '' && !(factorNum > 0) ? (
          <span role="alert" className="mt-1 block text-xs text-[var(--err)]"><span className="tnum">{t.icFactor} ≤ 0</span></span>
        ) : null}
      </Field>
      <Field label={t.icEffectiveFrom}><DateInput  value={effectiveFrom} onChange={(e) => setEffectiveFrom(e.target.value)} /></Field>
      <Button type="submit" disabled={mutation.busy || !conversionValid}>{mutation.busy ? '…' : t.icAddConversion}</Button>
    </form>
  );
}

/** Org-wide approval queue for draft unit conversions. Approval is a separate
 * authority action (`inventory.count.approve`), never offered on the create form. */
function DraftConversions({ orgId, items, canApprove, queue, onChanged }: {
  orgId: string; items: Item[]; canApprove: boolean;
  queue: ApiState<{ items: Conversion[]; total: number }>; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const decision = useMutation();
  const [rejecting, setRejecting] = useState<Conversion | null>(null);
  const [reason, setReason] = useState('');
  const reasonInvalid = reason.trim() !== '' && reason.trim().length < 3;
  const reasonReady = reason.trim().length >= 3;
  function itemLabel(itemId: string) {
    const item = items.find((i) => i.itemId === itemId);
    return item ? `${item.sku} · ${item.name}` : itemId.slice(0, 8);
  }
  return (
    <Section title={`${t.icConversions} · ${t.stDraft}`} hint={t.icLotQuantityHint}>
      {decision.error ? <ErrorBox error={decision.error} /> : null}
      {queue.loading ? <Skeleton lines={3} /> : queue.error ? (
        <ErrorBox error={queue.error} onRetry={queue.refresh} />
      ) : (queue.data?.items ?? []).length === 0 ? (
        <Empty>{t.icNoData}</Empty>
      ) : (
        <ul className="flex flex-col gap-1 text-sm">
          {(queue.data?.items ?? []).map((c) => (
            <li key={c.conversionId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
              <span className="min-w-0">
                <span className="tnum block" dir="ltr">1 {c.fromUnit} = {c.factor} {c.toUnit}</span>
                <span className="block text-xs st-faint">
                  {itemLabel(c.itemId)} · {formatDate(c.effectiveFrom, lang)} — {c.effectiveTo ? formatDate(c.effectiveTo, lang) : '—'}
                </span>
              </span>
              {canApprove ? (
                <span className="flex flex-wrap items-center gap-2">
                  <Button type="button" disabled={decision.busy} onClick={() => {
                    if (decision.busy) return;
                    void decision.run(() => api(
                      `/orgs/${orgId}/inventory-center/conversions/${c.conversionId}/approve`,
                      { method: 'POST' }), onChanged);
                  }}>{t.wfApprove}</Button>
                  <SecondaryButton type="button" disabled={decision.busy}
                    onClick={() => { setRejecting(c); setReason(''); }}>{t.icReject}</SecondaryButton>
                </span>
              ) : <Pill tone="warn">{t.stDraft}</Pill>}
            </li>
          ))}
        </ul>
      )}
      {rejecting ? (
        <ConfirmDialog
          title={t.icReject}
          body={
            <div className="flex flex-col gap-2">
              <p className="tnum" dir="ltr">1 {rejecting.fromUnit} = {rejecting.factor} {rejecting.toUnit}</p>
              <p>{itemLabel(rejecting.itemId)}</p>
              <Field label={t.icReason}>
                <TextInput
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  maxLength={1000}
                  autoFocus
                  aria-invalid={reasonInvalid || undefined}
                  aria-describedby="ic-conversion-reject-reason-hint"
                  className={reasonInvalid ? invalidCls : ''}
                />
              </Field>
              <p
                id="ic-conversion-reject-reason-hint"
                role={reasonInvalid ? 'alert' : undefined}
                className={`text-xs ${reasonInvalid ? 'text-[var(--err)]' : 'st-faint'}`}
              >
                {t.reasonTooShort}
              </p>
            </div>
          }
          confirmLabel={t.icReject}
          cancelLabel={t.cancel}
          busy={decision.busy}
          onConfirm={() => {
            if (!reasonReady) return;
            void decision.run(() => api(
              `/orgs/${orgId}/inventory-center/conversions/${rejecting.conversionId}/reject`,
              { method: 'POST', body: JSON.stringify({ reason: reason.trim() }) }), onChanged)
              .then((ok) => {
                if (!ok) return;
                setRejecting(null);
                setReason('');
              });
          }}
          onCancel={() => { setRejecting(null); setReason(''); }}
        />
      ) : null}
    </Section>
  );
}

function ReceivingTab({ orgId, items, locations, canReceive }: {
  orgId: string; items: ApiState<{ items: Item[]; total: number }>;
  locations: ApiState<Location[]>; canReceive: boolean;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const lots = useApi<{ items: Lot[]; total: number }>(`/orgs/${orgId}/inventory-center/lots?page=1&pageSize=25`);
  const activeItems = (items.data?.items ?? []).filter((i) => i.isActive);
  const locationRows = (locations.data ?? []).filter((l) => l.isActive);
  const [form, setForm] = useState({
    itemId: '', locationId: '', quantity: '', unit: '', lotNumber: '', supplierLot: '',
    manufacturerLot: '', manufactureDate: '', expiryDate: '', unitCost: '', currency: '',
    reference: '', notes: '',
  });
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) {
    setForm((prev) => ({ ...prev, [key]: value }));
  }
  const item = activeItems.find((i) => i.itemId === form.itemId);
  const receiveValid = form.itemId !== '' && form.locationId !== '' && Number(form.quantity) > 0;
  const qtyInvalid = form.quantity.trim() !== '' && !(Number(form.quantity) > 0);
  // One idempotency key per submission attempt: it is held until the server
  // answers, so retrying after a dropped response replays that key while a
  // genuine second delivery of the same content mints a fresh one.
  const pendingReceipt = useRef<{ signature: string; opKey: string } | null>(null);
  if (items.loading || locations.loading) return <Skeleton lines={6} />;
  if (items.error) return <ErrorBox error={items.error} onRetry={items.refresh} />;
  if (locations.error) return <ErrorBox error={locations.error} onRetry={locations.refresh} />;
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.icReceiveLot} hint={t.icLotQuantityHint}>
        {!canReceive ? <p className="text-sm st-mute">{t.icNoPermission}</p> : (
          <form
            className={`flex flex-col gap-3 ${panelCls}`}
            onSubmit={(e) => {
              e.preventDefault();
              if (mutation.busy || !receiveValid) return;
              const payload = {
                itemId: form.itemId, locationId: form.locationId,
                quantity: Number(form.quantity), unit: form.unit || item?.unit || null,
                lotNumber: form.lotNumber.trim() || null,
                supplierLot: form.supplierLot.trim() || null,
                manufacturerLot: form.manufacturerLot.trim() || null,
                supplierId: null, purchaseOrderId: null,
                manufactureDate: form.manufactureDate || null,
                expiryDate: form.expiryDate || null,
                unitCost: form.unitCost ? Number(form.unitCost) : null,
                currency: form.currency.trim() || null,
                reference: form.reference.trim() || null,
                notes: form.notes.trim() || null,
              };
              const signature = JSON.stringify(payload);
              const pending = pendingReceipt.current;
              const opKey = pending && pending.signature === signature ? pending.opKey : uuid();
              pendingReceipt.current = { signature, opKey };
              void mutation.run(() => api(`/orgs/${orgId}/inventory-center/lots/receive`, {
                method: 'POST',
                body: JSON.stringify({ ...payload, opKey }),
              }), () => {
                lots.refresh();
                pendingReceipt.current = null;
                setForm((prev) => ({ ...prev, quantity: '', lotNumber: '', supplierLot: '', manufacturerLot: '', reference: '', notes: '' }));
              });
            }}
          >
            {mutation.error ? <ErrorBox error={mutation.error} /> : null}
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.icItem}>
                <Select required value={form.itemId} onChange={(e) => {
                  const next = activeItems.find((i) => i.itemId === e.target.value);
                  setForm((prev) => ({ ...prev, itemId: e.target.value, unit: next?.unit ?? '', expiryDate: '' }));
                }}>
                  <option value="">—</option>
                  {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>)}
                </Select>
              </Field>
              <Field label={t.icLocation}>
                <Select required value={form.locationId} onChange={(e) => set('locationId', e.target.value)}>
                  <option value="">—</option>
                  {locationRows.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}{l.isQuarantine ? ` (${t.icQuarantine})` : ''}</option>)}
                </Select>
              </Field>
              <Field label={`${t.icQuantity} (${form.unit || item?.unit || t.icUnit})`}>
                <div className="flex items-start gap-2">
                  <div className="min-w-0 flex-1">
                    <TextInput
                      required
                      inputMode="decimal"
                      value={form.quantity}
                      onChange={(e) => set('quantity', e.target.value)}
                      aria-invalid={qtyInvalid || undefined}
                      aria-describedby={qtyInvalid ? 'ic-receive-qty-err' : undefined}
                      className={`tnum ${qtyInvalid ? invalidCls : ''}`}
                    />
                    {qtyInvalid ? (
                      <span id="ic-receive-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                        <span className="tnum">{t.icQuantity} ≤ 0</span>
                      </span>
                    ) : null}
                  </div>
                  <TextInput aria-label={t.icUnit} className="tnum max-w-[6rem]" value={form.unit || item?.unit || ''} onChange={(e) => set('unit', e.target.value)} />
                </div>
              </Field>
              <Field label={t.icLotNumber}><TextInput value={form.lotNumber} onChange={(e) => set('lotNumber', e.target.value)} maxLength={50} /></Field>
              <Field label={t.icSupplierLot}><TextInput value={form.supplierLot} onChange={(e) => set('supplierLot', e.target.value)} maxLength={50} /></Field>
              <Field label={t.icManufacturerLot}><TextInput value={form.manufacturerLot} onChange={(e) => set('manufacturerLot', e.target.value)} maxLength={50} /></Field>
              <Field label={t.icManufactureDate}><DateInput  value={form.manufactureDate} onChange={(e) => set('manufactureDate', e.target.value)} /></Field>
              <Field label={t.icExpiryDate}><DateInput  value={form.expiryDate} onChange={(e) => set('expiryDate', e.target.value)} /></Field>
              <Field label={t.icReference}><TextInput value={form.reference} onChange={(e) => set('reference', e.target.value)} maxLength={100} /></Field>
              <Field label={t.unitCost}><TextInput inputMode="decimal" value={form.unitCost} onChange={(e) => set('unitCost', e.target.value)} /></Field>
              <Field label={t.currency}><TextInput value={form.currency} onChange={(e) => set('currency', e.target.value)} maxLength={3} placeholder="USD" /></Field>
              <Field label={t.icNotes}><TextInput value={form.notes} onChange={(e) => set('notes', e.target.value)} maxLength={1000} /></Field>
            </div>
            <p className="text-xs st-mute">{t.icManualSource} · {t.icLotQuantityHint}</p>
            <div className="flex justify-end">
              <Button type="submit" disabled={mutation.busy || !receiveValid}>{mutation.busy ? '…' : t.icReceive}</Button>
            </div>
          </form>
        )}
      </Section>

      <Section title={t.icLocation} hint={t.icTabReceiving}>
        <LocationForm orgId={orgId} onDone={locations.refresh} />
        {locationRows.length === 0 ? <Empty>{t.icNoData}</Empty> : (
        <ul className="mt-3 grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {locationRows.map((l) => (
            <li key={l.locationId} className={`${cardCls} flex items-center justify-between gap-2 p-2.5 text-sm`}>
              <span className="flex min-w-0 flex-1 items-center gap-2">
                <span
                  aria-hidden
                  className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] text-xs font-bold ${l.isQuarantine ? 'bg-[var(--warn-soft)] text-[var(--warn)]' : 'bg-[var(--accent-soft)] text-[var(--accent-ink)]'}`}
                >
                  {l.name.slice(0, 1).toUpperCase()}
                </span>
                <span className="min-w-0">
                  <span className="block break-words font-medium leading-snug">{l.name}</span>
                  <span className="tnum block break-words text-[0.6875rem] st-faint" dir="ltr">{l.code ?? l.locationId.slice(0, 8)}</span>
                </span>
              </span>
              <span className="flex shrink-0 flex-col items-end gap-1">
                <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-[0.6875rem] font-semibold">
                  {l.locationType ?? 'General'}
                </span>
                {l.isQuarantine ? <Pill tone="warn">{t.icQuarantine}</Pill> : null}
              </span>
            </li>
          ))}
        </ul>
        )}
      </Section>

      <Section title={t.icReceivedLots} hint={t.icReceivedLotsHint}>
        {lots.loading ? <Skeleton lines={4} /> : lots.error ? <ErrorBox error={lots.error} onRetry={lots.refresh} /> : (lots.data?.items ?? []).length === 0 ? <Empty>{t.icNoLots}</Empty> : (
          <ul className="flex flex-col gap-1.5">
            {(lots.data?.items ?? []).map((lot) => (
              <li key={lot.lotId} className={`${cardCls} p-2.5 text-sm`}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 grow shrink basis-full sm:basis-auto">
                    <span className="tnum font-semibold" dir="ltr">{lot.itemSku}</span>
                    <span className="ms-1 break-words font-medium">{lot.lotNumber}</span>
                    <span className="block break-words text-xs leading-snug st-faint">{lot.itemName}</span>
                  </span>
                  <span className="flex flex-wrap items-center gap-1.5 max-sm:w-full max-sm:justify-between">
                    <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-semibold">
                      {qty(lot.onHand, itemUnit(lot, activeItems), lang)}
                    </span>
                    <Pill tone={lotTone(lot.status)}>{lot.status}</Pill>
                  </span>
                </div>
                <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-[0.6875rem] st-faint">
                  <span className="tnum">{formatDateTime(lot.receivedAtUtc, lang)}</span>
                  {lot.expiryDate ? (
                    <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                      {formatDate(lot.expiryDate, lang)}
                    </span>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function itemUnit(lot: Lot, items: Item[]): string {
  return items.find((i) => i.itemId === lot.itemId)?.unit ?? '';
}

function LocationForm({ orgId, onDone }: { orgId: string; onDone: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [form, setForm] = useState({ name: '', code: '', locationType: 'Shelf', isQuarantine: false });
  return (
    <form
      className={`grid items-end gap-2 sm:grid-cols-4 ${panelCls}`}
      onSubmit={(e) => {
        e.preventDefault();
        if (mutation.busy) return;
        void mutation.run(() => api(`/orgs/${orgId}/inventory-center/locations`, {
          method: 'POST',
          body: JSON.stringify({
            name: form.name.trim(), code: form.code.trim() || null, branchId: null,
            parentLocationId: null, locationType: form.locationType, isQuarantine: form.isQuarantine,
          }),
        }), () => { onDone(); setForm((p) => ({ ...p, name: '', code: '' })); });
      }}
    >
      {mutation.error ? <div className="sm:col-span-4"><ErrorBox error={mutation.error} /></div> : null}
      <Field label={t.icLocation}><TextInput required value={form.name} onChange={(e) => setForm((p) => ({ ...p, name: e.target.value }))} maxLength={100} /></Field>
      <Field label={t.code}><TextInput value={form.code} onChange={(e) => setForm((p) => ({ ...p, code: e.target.value }))} maxLength={32} /></Field>
      <Field label={t.icStatus}>
        <Select value={form.locationType} onChange={(e) => setForm((p) => ({ ...p, locationType: e.target.value }))}>
          {['General', 'Warehouse', 'Zone', 'Shelf', 'Bin', 'Receiving', 'Quarantine', 'Production', 'Dispatch'].map((s) => <option key={s} value={s}>{s}</option>)}
        </Select>
      </Field>
      <div className="flex items-center gap-3">
        <label className="flex min-h-[44px] items-center gap-2 text-sm"><input type="checkbox" checked={form.isQuarantine} onChange={(e) => setForm((p) => ({ ...p, isQuarantine: e.target.checked }))} />{t.icQuarantine}</label>
        <Button type="submit" disabled={mutation.busy}>{t.create}</Button>
      </div>
    </form>
  );
}

function LotsTab({ orgId, itemsState, canInspect, canRelease, canAdjust }: {
  orgId: string; itemsState: ApiState<{ items: Item[]; total: number }>;
  canInspect: boolean; canRelease: boolean; canAdjust: boolean;
}) {
  const { t, lang } = useLang();
  const [params, setParams] = useSearchParams();
  const query = params.get('lq') ?? '';
  const status = params.get('lstatus') ?? '';
  const [draft, setDraft] = useState(query);
  const lots = useApi<{ items: Lot[]; total: number }>(`/orgs/${orgId}/inventory-center/lots?q=${encodeURIComponent(query)}&status=${encodeURIComponent(status)}&page=1&pageSize=50`);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const detail = useApi<Lot>(selectedId ? `/orgs/${orgId}/inventory-center/lots/${selectedId}` : null);
  const itemRows = itemsState.data?.items ?? [];
  function applySearch(event: FormEvent) {
    event.preventDefault();
    const p = new URLSearchParams(params);
    if (draft.trim()) p.set('lq', draft.trim());
    else p.delete('lq');
    setParams(p);
  }
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.icTabLots} hint={t.icExpiringHint}>
        <form onSubmit={applySearch} className={`mb-3 grid gap-2 ${panelCls} sm:flex sm:flex-wrap sm:items-end`}>
          <div className="min-w-0 sm:min-w-[12rem] sm:flex-1">
            <Field label={t.icSearch}><TextInput value={draft} onChange={(e) => setDraft(e.target.value)} /></Field>
          </div>
          <Field label={t.icStatus}>
            <Select value={status} onChange={(e) => { const p = new URLSearchParams(params); if (e.target.value) p.set('lstatus', e.target.value); else p.delete('lstatus'); setParams(p); }}>
              <option value="">{t.icAll}</option>
              {['AwaitingInspection', 'Accepted', 'Quarantined', 'Rejected', 'Expired', 'Depleted', 'Recalled', 'Disposed'].map((s) => <option key={s} value={s}>{s}</option>)}
            </Select>
          </Field>
          <div className="[&>button]:w-full sm:[&>button]:w-auto"><Button type="submit">{t.icSearch}</Button></div>
        </form>
        {lots.loading ? <Skeleton lines={5} /> : lots.error ? <ErrorBox error={lots.error} onRetry={lots.refresh} /> : (lots.data?.items ?? []).length === 0 ? <Empty>{t.icNoLots}</Empty> : (
          <ul className="flex flex-col gap-1.5">
            {(lots.data?.items ?? []).map((lot) => (
              <li key={lot.lotId}>
                <button
                  type="button"
                  onClick={() => setSelectedId(selectedId === lot.lotId ? null : lot.lotId)}
                  aria-expanded={selectedId === lot.lotId}
                  aria-label={`${lot.itemSku} ${lot.lotNumber}`}
                  className={`relative flex min-h-[44px] w-full flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border p-2.5 ps-3.5 text-start text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] ${selectedId === lot.lotId ? 'border-[var(--accent)] bg-[var(--surface)]' : 'border-[var(--border)] bg-[var(--surface)]'}`}
                >
                  <span
                    aria-hidden
                    className={`absolute inset-y-0 start-0 w-1 ${lot.isExpired || lot.status === 'Rejected' || lot.status === 'Recalled' ? 'bg-[var(--err)]' : lot.hasActiveQualityHold || lot.status === 'Quarantined' || lot.status === 'AwaitingInspection' ? 'bg-[var(--warn)]' : lot.status === 'Accepted' ? 'bg-[var(--ok)]' : 'bg-[var(--border-strong)]'}`}
                  />
                  <span className="min-w-0 grow shrink basis-full sm:basis-auto">
                    <span className="flex flex-wrap items-center gap-1.5">
                      <span className="tnum font-semibold" dir="ltr">{lot.itemSku}</span>
                      <span className="break-words font-medium">{lot.lotNumber}</span>
                    </span>
                    <span className="block break-words text-xs leading-snug st-faint">
                      {lot.itemName} · {lot.expiryDate ? formatDate(lot.expiryDate, lang) : t.icExpiryUnknown}
                      {lot.supplierLot ? ` · ${t.icSupplierLot}: ${lot.supplierLot}` : ''}
                    </span>
                    <span className="mt-1 flex flex-wrap items-center gap-1.5 text-[0.6875rem]">
                      <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                        {t.icOnHand}: {qty(lot.onHand, itemUnit(lot, itemRows), lang)}
                      </span>
                      <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                        {t.icAvailable}: {qty(lot.available, itemUnit(lot, itemRows), lang)}
                      </span>
                    </span>
                  </span>
                  <span className="flex flex-wrap items-center gap-1.5 text-xs max-sm:w-full max-sm:justify-between">
                    <Pill tone={lotTone(lot.status)}>{lot.status}</Pill>
                    {lot.hasActiveQualityHold ? <Pill tone="err">{t.icQualityHoldActive}</Pill> : null}
                    <span aria-hidden className="tnum inline-flex h-6 w-6 items-center justify-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] font-bold st-mute">
                      {selectedId === lot.lotId ? '−' : '+'}
                    </span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </Section>

      {selectedId ? (
        detail.loading ? <Skeleton lines={8} /> : detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : detail.data ? (
          <LotDetail
            orgId={orgId}
            lot={detail.data}
            unit={itemUnit(detail.data, itemRows)}
            canInspect={canInspect}
            canRelease={canRelease}
            canAdjust={canAdjust}
            onChanged={detail.refresh}
          />
        ) : <Empty>{t.icNoLots}</Empty>
      ) : null}
    </div>
  );
}

function LotDetail({ orgId, lot, unit, canInspect, canRelease, canAdjust, onChanged }: {
  orgId: string; lot: Lot; unit: string; canInspect: boolean; canRelease: boolean;
  canAdjust: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  // Quality decisions never share a free-text field: an optional acceptance
  // note cannot silently become a quarantine/rejection reason.
  const [acceptNote, setAcceptNote] = useState('');
  const [quarantineReason, setQuarantineReason] = useState('');
  const [releaseNote, setReleaseNote] = useState('');
  const [rejectOpen, setRejectOpen] = useState(false);
  const [rejectReason, setRejectReason] = useState('');
  const [showTrace, setShowTrace] = useState<'forward' | 'impact' | 'backward' | null>(null);
  const [disposal, setDisposal] = useState({ locationId: '', quantity: '', reason: '', processReference: '', notes: '' });
  const disposeMutation = useMutation();
  const disposals = useApi<Disposal[]>(`/orgs/${orgId}/inventory-center/lots/${lot.lotId}/disposals`);
  const forward = useApi<ForwardTrace>(showTrace === 'forward' ? `/orgs/${orgId}/inventory-center/lots/${lot.lotId}/trace/forward` : null);
  const backward = useApi<BackwardTrace>(showTrace === 'backward' ? `/orgs/${orgId}/inventory-center/lots/${lot.lotId}/trace/backward` : null);
  const impact = useApi<RecallImpact>(showTrace === 'impact' ? `/orgs/${orgId}/inventory-center/lots/${lot.lotId}/impact` : null);
  const disposalQtyInvalid = disposal.quantity.trim() !== '' && !(Number(disposal.quantity) > 0);
  const disposalReasonInvalid = disposal.reason.trim() !== '' && disposal.reason.trim().length < 3;
  const quarantineInvalid = quarantineReason.trim() !== '' && quarantineReason.trim().length < 3;
  const quarantineReady = quarantineReason.trim().length >= 3;
  const rejectInvalid = rejectReason.trim() !== '' && rejectReason.trim().length < 3;
  const rejectReady = rejectReason.trim().length >= 3;
  // Only locations that actually hold this lot can be offered; the caller must
  // pick one explicitly instead of relying on an implicit "first" fallback.
  const disposalLocations = lot.locations.filter((l) => l.onHand > 0);

  async function action(path: string, body: unknown): Promise<boolean> {
    return mutation.run(
      () => api(`/orgs/${orgId}/inventory-center/lots/${lot.lotId}/${path}`, {
        method: 'POST', body: JSON.stringify(body),
      }),
      onChanged,
    );
  }

  function acceptLot() {
    void action('accept', { note: acceptNote.trim() || null }).then((ok) => {
      if (ok) setAcceptNote('');
    });
  }

  function quarantineLot() {
    if (!quarantineReady) return;
    void action('quarantine', { reason: quarantineReason.trim() }).then((ok) => {
      if (ok) setQuarantineReason('');
    });
  }

  function releaseLot() {
    void action('release', { note: releaseNote.trim() || null }).then((ok) => {
      if (ok) setReleaseNote('');
    });
  }

  return (
    <div className="flex flex-col gap-4">
      <Section
        title={`${t.icLotDetail} · ${lot.lotNumber}`}
        hint={`${lot.itemSku} · ${lot.itemName}`}
        action={<Pill tone={lotTone(lot.status)}>{lot.status}</Pill>}
      >
        {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
        <dl className="grid gap-2 text-sm min-[380px]:grid-cols-2 lg:grid-cols-4">
          <div className={`${cardCls} p-2.5`}>
            <dt className="break-words text-[0.6875rem] font-semibold uppercase leading-snug tracking-[0.06em] st-faint">{t.icOnHand}</dt>
            <dd className="tnum mt-1 break-words text-lg font-bold">{qty(lot.onHand, unit, lang)}</dd>
          </div>
          <div className={`${cardCls} p-2.5`}>
            <dt className="break-words text-[0.6875rem] font-semibold uppercase leading-snug tracking-[0.06em] st-faint">{t.icReserved}</dt>
            <dd className="tnum mt-1 break-words text-lg font-semibold">{qty(lot.reserved, unit, lang)}</dd>
          </div>
          <div className={`${cardCls} p-2.5`}>
            <dt className="break-words text-[0.6875rem] font-semibold uppercase leading-snug tracking-[0.06em] st-faint">{t.icAvailable}</dt>
            <dd className="tnum mt-1 break-words text-lg font-bold">{qty(lot.available, unit, lang)}</dd>
          </div>
          <div className={`${cardCls} p-2.5`}>
            <dt className="break-words text-[0.6875rem] font-semibold uppercase leading-snug tracking-[0.06em] st-faint">{t.icExpiryDate}</dt>
            <dd className="tnum mt-1 break-words text-sm font-semibold">{lot.expiryDate ? formatDate(lot.expiryDate, lang) : t.icExpiryUnknown}</dd>
          </div>
          <div><dt className="text-xs st-mute">{t.icSupplierLot}</dt><dd className="tnum" dir="ltr">{lot.supplierLot ?? '—'}</dd></div>
          <div><dt className="text-xs st-mute">{t.icManufacturerLot}</dt><dd className="tnum" dir="ltr">{lot.manufacturerLot ?? '—'}</dd></div>
          <div><dt className="text-xs st-mute">{t.icManufactureDate}</dt><dd className="tnum">{lot.manufactureDate ? formatDate(lot.manufactureDate, lang) : '—'}</dd></div>
          <div><dt className="text-xs st-mute">{t.icReceivedLots}</dt><dd className="tnum">{formatDateTime(lot.receivedAtUtc, lang)}</dd></div>
        </dl>
        {lot.notes ? <p className="mt-3 rounded-[var(--r-sm)] bg-[var(--surface-tint)] p-2 text-xs st-mute">{lot.notes}</p> : null}

        <div className="mt-4 grid gap-3 md:grid-cols-2">
          {canInspect ? (
            <>
              <div className="flex flex-wrap items-end gap-2">
                <div className="min-w-[min(100%,9rem)] flex-1">
                  <Field label={t.icNote}>
                    <TextInput value={acceptNote} onChange={(e) => setAcceptNote(e.target.value)} maxLength={1000} />
                  </Field>
                </div>
                <Button type="button" disabled={mutation.busy} onClick={acceptLot}>{t.icAccept}</Button>
              </div>
              <div className="flex flex-wrap items-end gap-2">
                <div className="min-w-[min(100%,9rem)] flex-1">
                  <Field label={t.icReason}>
                    <TextInput
                      value={quarantineReason}
                      onChange={(e) => setQuarantineReason(e.target.value)}
                      maxLength={1000}
                      aria-invalid={quarantineInvalid || undefined}
                      aria-describedby={quarantineInvalid ? 'ic-quarantine-reason-err' : undefined}
                      className={quarantineInvalid ? invalidCls : ''}
                    />
                  </Field>
                  {quarantineInvalid ? (
                    <span id="ic-quarantine-reason-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                      {t.reasonTooShort}
                    </span>
                  ) : null}
                </div>
                <SecondaryButton type="button" disabled={mutation.busy || !quarantineReady} onClick={quarantineLot}>{t.icQuarantine}</SecondaryButton>
                <SecondaryButton type="button" disabled={mutation.busy} onClick={() => setRejectOpen(true)}>{t.icReject}</SecondaryButton>
              </div>
            </>
          ) : <p className="text-xs st-mute">{t.icQualityAuthority}</p>}
          {canRelease ? (
            <div className="flex flex-wrap items-end gap-2">
              <div className="min-w-[min(100%,9rem)] flex-1">
                <Field label={`${t.icRelease} · ${t.icNote}`}>
                  <TextInput value={releaseNote} onChange={(e) => setReleaseNote(e.target.value)} maxLength={1000} />
                </Field>
              </div>
              <SecondaryButton type="button" disabled={mutation.busy} onClick={releaseLot}>{t.icRelease}</SecondaryButton>
            </div>
          ) : null}
        </div>

        <div className="mt-4 flex flex-wrap gap-2">
          <SecondaryButton type="button" onClick={() => setShowTrace(showTrace === 'forward' ? null : 'forward')}>{t.icForwardTrace}</SecondaryButton>
          <SecondaryButton type="button" onClick={() => setShowTrace(showTrace === 'backward' ? null : 'backward')}>{t.icBackwardTrace}</SecondaryButton>
          <SecondaryButton type="button" onClick={() => setShowTrace(showTrace === 'impact' ? null : 'impact')}>{t.icImpact}</SecondaryButton>
        </div>
      </Section>

      <Section title={t.icLocation} hint={t.icLotLocationsHint}>
        {(lot.locations ?? []).length === 0 ? <Empty>{t.icNoData}</Empty> : (
          <ul className="flex flex-col gap-1.5 text-sm">
            {lot.locations.map((row) => (
              <li key={row.locationId} className={`${cardCls} flex flex-wrap items-center justify-between gap-2 p-2.5`}>
                <span className="flex min-w-0 flex-wrap items-center gap-2">
                  <span aria-hidden className={`h-5 w-1 shrink-0 rounded-[var(--r-pill)] ${row.isQuarantineLocation ? 'bg-[var(--warn)]' : 'bg-[var(--accent)]'}`} />
                  <span className="break-words font-medium">{row.locationName}</span>
                  {row.isQuarantineLocation ? <Pill tone="warn">{t.icQuarantine}</Pill> : null}
                </span>
                <span className="flex flex-wrap items-center gap-1.5 text-[0.6875rem]">
                  <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                    {t.icOnHand}: {qty(row.onHand, unit, lang)}
                  </span>
                  <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                    {t.icReserved}: {qty(row.reserved, unit, lang)}
                  </span>
                  <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 font-semibold">
                    {t.icAvailable}: {qty(row.available, unit, lang)}
                  </span>
                </span>
              </li>
            ))}
          </ul>
        )}
      </Section>

      <Section title={t.icDisposal} hint={t.icDisposalHint}>
        {disposeMutation.error ? <div className="mb-2"><ErrorBox error={disposeMutation.error} /></div> : null}
        {canAdjust ? (
          <form
            className={`mb-4 grid items-end gap-2 sm:grid-cols-2 lg:grid-cols-5 ${panelCls}`}
            onSubmit={(event) => {
              event.preventDefault();
              if (disposeMutation.busy) return;
              // No implicit fallback: the disposal is posted to the location the
              // operator picked, never to "whatever location holds stock first".
              const locationId = disposal.locationId;
              if (!locationId || !(Number(disposal.quantity) > 0) || disposal.reason.trim().length < 3) return;
              void disposeMutation.run(() => api(`/orgs/${orgId}/inventory-center/lots/${lot.lotId}/dispose`, {
                method: 'POST',
                body: JSON.stringify({
                  locationId, quantity: Number(disposal.quantity), unit,
                  reason: disposal.reason.trim(), processReference: disposal.processReference.trim() || null,
                  notes: disposal.notes.trim() || null, opKey: uuid(),
                }),
              }), () => {
                disposals.refresh();
                onChanged();
                setDisposal((p) => ({ ...p, quantity: '', reason: '', processReference: '', notes: '' }));
              });
            }}
          >
            <Field label={t.icLocation}>
              <Select required value={disposal.locationId}
                onChange={(e) => setDisposal((p) => ({ ...p, locationId: e.target.value }))}>
                <option value="">{t.selectLocation}</option>
                {disposalLocations.map((l) => (
                  <option key={l.locationId} value={l.locationId}>{l.locationName}</option>
                ))}
              </Select>
            </Field>
            <Field label={`${t.icDisposalQuantity} (${unit})`}>
              <TextInput
                required
                inputMode="decimal"
                value={disposal.quantity}
                onChange={(e) => setDisposal((p) => ({ ...p, quantity: e.target.value }))}
                aria-invalid={disposalQtyInvalid || undefined}
                aria-describedby={disposalQtyInvalid ? 'ic-disposal-qty-err' : undefined}
                className={`tnum ${disposalQtyInvalid ? invalidCls : ''}`}
              />
              {disposalQtyInvalid ? (
                <span id="ic-disposal-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                  <span className="tnum">{t.icDisposalQuantity} ≤ 0</span>
                </span>
              ) : null}
            </Field>
            <Field label={t.icDisposalReason}>
              <TextInput
                required
                value={disposal.reason}
                onChange={(e) => setDisposal((p) => ({ ...p, reason: e.target.value }))}
                maxLength={1000}
                aria-invalid={disposalReasonInvalid || undefined}
                aria-describedby={disposalReasonInvalid ? 'ic-disposal-reason-err' : undefined}
                className={disposalReasonInvalid ? invalidCls : ''}
              />
              {disposalReasonInvalid ? (
                <span id="ic-disposal-reason-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                  {t.reasonTooShort}
                </span>
              ) : null}
            </Field>
            <Field label={t.icProcessReference}>
              <TextInput value={disposal.processReference}
                onChange={(e) => setDisposal((p) => ({ ...p, processReference: e.target.value }))} maxLength={100} />
            </Field>
            <div className="flex items-end gap-2">
              <Button type="submit" disabled={disposeMutation.busy || disposal.locationId === '' || !(Number(disposal.quantity) > 0) || disposal.reason.trim().length < 3}>{t.icDispose}</Button>
            </div>
            <div className="sm:col-span-2 lg:col-span-5">
              <Field label={t.icNotes}><TextInput value={disposal.notes}
                onChange={(e) => setDisposal((p) => ({ ...p, notes: e.target.value }))} maxLength={1000} /></Field>
            </div>
          </form>
        ) : <p className="mb-3 text-xs st-mute">{t.icNoPermission}</p>}
        <p className="mb-2 text-xs st-mute">{t.icDisposalRecorded}</p>
        {disposals.loading ? <Skeleton lines={2} /> : disposals.error ? <ErrorBox error={disposals.error} onRetry={disposals.refresh} /> : (disposals.data ?? []).length === 0 ? (
          <Empty>{t.icNoDisposals}</Empty>
        ) : (
          <ul className="flex flex-col gap-1.5 text-sm">
            {(disposals.data ?? []).map((row) => (
              <li key={row.disposalId} className={`${cardCls} flex flex-wrap items-center justify-between gap-2 p-2.5`}>
                <span className="flex min-w-0 items-center gap-2">
                  <span aria-hidden className="h-5 w-1 shrink-0 rounded-[var(--r-pill)] bg-[var(--err)]" />
                  <span className="min-w-0">
                    <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-semibold">
                      {qty(row.quantity, row.unit, lang)}
                    </span>
                    <span className="ms-1.5 break-words">{row.reason}</span>
                    <span className="block break-words text-xs leading-snug st-faint">{row.locationName}{row.processReference ? ` · ${row.processReference}` : ''}</span>
                  </span>
                </span>
                <span className="tnum text-[0.6875rem] st-faint">{formatDateTime(row.createdAtUtc, lang)}</span>
              </li>
            ))}
          </ul>
        )}
      </Section>

      {showTrace === 'forward' ? <TracePanel state={forward} title={t.icForwardTrace} unit={unit} /> : null}
      {showTrace === 'backward' ? <TracePanel state={backward} title={t.icBackwardTrace} unit={unit} /> : null}
      {showTrace === 'impact' ? (
        <Section title={t.icRecallImpact} hint={t.icTraceabilityHint}>
          {impact.loading ? <Skeleton lines={4} /> : impact.error ? <ErrorBox error={impact.error} onRetry={impact.refresh} /> : impact.data ? (
            <div className="flex flex-col gap-3 text-sm">
              <dl className="grid gap-2 sm:grid-cols-4">
                <div><dt className="text-xs st-mute">{t.icOnHand}</dt><dd className="tnum font-semibold">{qty(impact.data.currentOnHand, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icReserved}</dt><dd className="tnum font-semibold">{qty(impact.data.reserved, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icIssuedQuantity}</dt><dd className="tnum font-semibold">{qty(impact.data.issued, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icConsumed}</dt><dd className="tnum font-semibold">{qty(impact.data.consumed, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icReturned}</dt><dd className="tnum font-semibold">{qty(impact.data.returned, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icWasted}</dt><dd className="tnum font-semibold">{qty(impact.data.wasted, unit, lang)}</dd></div>
                <div><dt className="text-xs st-mute">{t.icCasesLabel}</dt><dd>{impact.data.caseNumbers.join(', ') || '—'}</dd></div>
                <div><dt className="text-xs st-mute">{t.icTasksLabel}</dt><dd className="tnum" dir="ltr">{impact.data.taskIds.join(', ') || '—'}</dd></div>
              </dl>
              <ul className="flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
                {serverTextList(t, impact.data.completenessNoteCodes, impact.data.completenessNotes)
                  .map((n, i) => <li key={i}>{n}</li>)}
              </ul>
            </div>
          ) : <Empty>{t.icNoData}</Empty>}
        </Section>
      ) : null}

      {/* Rejection is destructive and auditable: it asks for confirmation and a
          typed reason before the decision leaves the browser. */}
      {rejectOpen ? (
        <ConfirmDialog
          title={t.icReject}
          body={
            <div className="flex flex-col gap-2">
              <p className="tnum">{lot.itemSku} · {lot.lotNumber}</p>
              <Field label={t.icReason}>
                <TextInput
                  value={rejectReason}
                  onChange={(e) => setRejectReason(e.target.value)}
                  maxLength={1000}
                  autoFocus
                  aria-invalid={rejectInvalid || undefined}
                  aria-describedby="ic-reject-reason-hint"
                  className={rejectInvalid ? invalidCls : ''}
                />
              </Field>
              <p
                id="ic-reject-reason-hint"
                role={rejectInvalid ? 'alert' : undefined}
                className={`text-xs ${rejectInvalid ? 'text-[var(--err)]' : 'st-faint'}`}
              >
                {t.reasonTooShort}
              </p>
            </div>
          }
          confirmLabel={t.icReject}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() => {
            if (!rejectReady) return;
            void action('reject', { reason: rejectReason.trim() }).then((ok) => {
              if (!ok) return;
              setRejectOpen(false);
              setRejectReason('');
            });
          }}
          onCancel={() => {
            setRejectOpen(false);
            setRejectReason('');
          }}
        />
      ) : null}
    </div>
  );
}

function TracePanel({ state, title, unit }: { state: ApiState<ForwardTrace | BackwardTrace>; title: string; unit: string }) {
  const { t, lang } = useLang();
  if (state.loading) return <Skeleton lines={4} />;
  if (state.error) {
    return isForbidden(state.error) ? (
      <Section title={title} hint={t.icTraceabilityHint}>
        <Empty title={title}>{t.errForbidden}</Empty>
      </Section>
    ) : (
      <ErrorBox error={state.error} onRetry={state.refresh} />
    );
  }
  if (!state.data) return <Empty title={title}>{t.icNoData}</Empty>;
  const movements = 'movements' in state.data ? state.data.movements : state.data.receipts;
  return (
    <Section title={title} hint={t.icTraceabilityHint}>
      <div className="table-scroll" role="region" tabIndex={0} aria-label={title}>
        <table className="w-full min-w-[40rem] text-sm">
          <TableCaption>{title}</TableCaption>
          <thead><tr><th scope="col" className="p-2 text-start">{t.icMovements}</th><th scope="col" className="p-2 text-start">{t.icLocation}</th><th scope="col" className="p-2 text-end">{t.icQuantity}</th><th scope="col" className="p-2 text-start">{t.caseId}</th><th scope="col" className="p-2 text-start">{t.icSource}</th></tr></thead>
          <tbody>
            {movements.map((m) => (
              <tr key={m.movementId}>
                <td className="p-2">{m.type}<span className="block text-xs st-faint">{formatDateTime(m.createdAtUtc, lang)}</span></td>
                <td className="p-2">{m.locationName ?? '—'}</td>
                <td className="p-2 text-end tnum">{qty(m.quantity, m.unit || unit, lang)}</td>
                <td className="p-2">{m.caseNumber ?? m.caseId ?? '—'}</td>
                <td className="p-2 text-xs st-mute">{m.reservationId
                  ? tx(t.icRefReservation, { id: m.reservationId.slice(0, 8) })
                  : m.taskId ? tx(t.icRefTask, { id: m.taskId.slice(0, 8) }) : '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <ul className="mt-3 flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
        {serverTextList(t, state.data.completenessNoteCodes, state.data.completenessNotes)
          .map((n, i) => <li key={i}>{n}</li>)}
      </ul>
    </Section>
  );
}

interface CountLineView {
  lineId: string; itemId: string; itemSku: string; itemName: string;
  lotId?: string | null; lotNumber?: string | null;
  expectedQuantity?: number | null; countedQuantity?: number | null;
  variance?: number | null; unit: string; reason?: string | null;
  countedByMembershipId?: string | null; countedAtUtc?: string | null;
  adjustmentMovementId?: string | null;
}
interface CountSummary {
  countId: string; locationId: string; locationName: string;
  itemId?: string | null; itemSku?: string | null; itemName?: string | null;
  lotId?: string | null; lotNumber?: string | null; scope: string;
  blindCount: boolean; status: string; notes?: string | null;
  createdAtUtc: string; startedAtUtc?: string | null; submittedAtUtc?: string | null;
  completedAtUtc?: string | null; lineCount?: number; countedLineCount?: number;
}
interface CountDetail extends CountSummary {
  expectedHidden: boolean; calculatedAtUtc: string; lines: CountLineView[];
}

function countTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Completed') return 'ok';
  if (status === 'Review') return 'warn';
  if (status === 'Counting') return 'info';
  if (status === 'Cancelled') return 'mute';
  return 'mute';
}

function CountsTab({ orgId, itemsState, locations, canPerform, canApprove }: {
  orgId: string; itemsState: ApiState<{ items: Item[]; total: number }>;
  locations: ApiState<Location[]>; canPerform: boolean; canApprove: boolean;
}) {
  const { t, lang } = useLang();
  const counts = useApi<{ items: CountSummary[]; total: number }>(`/orgs/${orgId}/inventory-center/counts?page=1&pageSize=25`);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const detail = useApi<CountDetail>(selectedId ? `/orgs/${orgId}/inventory-center/counts/${selectedId}` : null);
  const [form, setForm] = useState({ locationId: '', itemId: '', blind: false, notes: '' });
  const [lineState, setLineState] = useState<Record<string, { qty: string; reason: string }>>({});
  const [approvalNote, setApprovalNote] = useState('');
  const [cancelReason, setCancelReason] = useState('');
  const createMutation = useMutation();
  const actionMutation = useMutation();
  const activeItems = (itemsState.data?.items ?? []).filter((i) => i.isActive);
  const locationRows = (locations.data ?? []).filter((l) => l.isActive);

  async function createCount(event: FormEvent) {
    event.preventDefault();
    if (!canPerform || createMutation.busy) return;
    let createdId: string | null = null;
    const ok = await createMutation.run(async () => {
      const created = await api<CountDetail>(`/orgs/${orgId}/inventory-center/counts`, {
        method: 'POST',
        body: JSON.stringify({
          locationId: form.locationId, itemId: form.itemId || null, lotId: null,
          blindCount: form.blind, notes: form.notes.trim() || null,
        }),
      });
      createdId = created.countId;
    }, () => counts.refresh());
    if (ok && createdId) setSelectedId(createdId);
  }

  function send(path: string, body?: unknown) {
    if (!detail.data || actionMutation.busy) return;
    void actionMutation.run(
      () => api(`/orgs/${orgId}/inventory-center/counts/${detail.data!.countId}/${path}`, {
        method: 'POST',
        body: body === undefined ? undefined : JSON.stringify(body),
      }),
      () => { detail.refresh(); counts.refresh(); },
    );
  }

  async function saveLine(line: CountLineView) {
    if (!detail.data || actionMutation.busy) return;
    const state = lineState[line.lineId];
    const raw = state?.qty ?? (line.countedQuantity != null ? String(line.countedQuantity) : '');
    if (raw.trim() === '' || !Number.isFinite(Number(raw)) || Number(raw) < 0) return;
    await actionMutation.run(
      () => api(`/orgs/${orgId}/inventory-center/counts/${detail.data!.countId}/lines/${line.lineId}/record`, {
        method: 'POST',
        body: JSON.stringify({
          countedQuantity: Number(raw),
          reason: (state?.reason ?? line.reason ?? '').trim() || null,
        }),
      }),
      () => { detail.refresh(); counts.refresh(); },
    );
  }

  function setLine(lineId: string, patch: Partial<{ qty: string; reason: string }>) {
    setLineState((prev) => ({ ...prev, [lineId]: { qty: prev[lineId]?.qty ?? '', reason: prev[lineId]?.reason ?? '', ...patch } }));
  }

  if (counts.loading) return <Skeleton lines={6} />;
  if (counts.error) return <ErrorBox error={counts.error} onRetry={counts.refresh} />;
  const current = detail.data;
  const busy = actionMutation.busy || createMutation.busy;

  return (
    <div className="flex flex-col gap-4">
      <Section title={t.icCreateCount} hint={t.icCountScopeHint}>
        {!canPerform ? <p className="text-sm st-mute">{t.icNoPermission}</p> : (
          <form className={`grid items-end gap-2 sm:grid-cols-2 lg:grid-cols-4 ${panelCls}`} onSubmit={createCount}>
            {createMutation.error ? <div className="lg:col-span-4"><ErrorBox error={createMutation.error} /></div> : null}
            <Field label={t.icLocation}>
              <Select required value={form.locationId} onChange={(e) => setForm((p) => ({ ...p, locationId: e.target.value }))}>
                <option value="">—</option>
                {locationRows.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}</option>)}
              </Select>
            </Field>
            <Field label={t.icCountScope}>
              <Select value={form.itemId} onChange={(e) => setForm((p) => ({ ...p, itemId: e.target.value }))}>
                <option value="">{t.icScopeLocation}</option>
                {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>)}
              </Select>
            </Field>
            <Field label={t.icCountNotes}><TextInput value={form.notes} onChange={(e) => setForm((p) => ({ ...p, notes: e.target.value }))} maxLength={1000} /></Field>
            <div className="flex flex-wrap items-center gap-3">
              <label className="flex min-h-[44px] items-center gap-2 text-sm"><input type="checkbox" checked={form.blind} onChange={(e) => setForm((p) => ({ ...p, blind: e.target.checked }))} />{t.icBlindCount}</label>
              <Button type="submit" disabled={busy}>{t.icCreateCount}</Button>
            </div>
          </form>
        )}
      </Section>

      <Section title={t.icCounts} hint={counts.data?.total ? t.icCountSummary : undefined}>
        {(counts.data?.items ?? []).length === 0 ? <Empty>{t.icCountEmpty}</Empty> : (
          <ul className="flex flex-col gap-1.5">
            {(counts.data?.items ?? []).map((count) => (
              <li key={count.countId}>
                <button
                  type="button"
                  aria-expanded={selectedId === count.countId}
                  aria-label={`${count.locationName} ${count.scope}`}
                  onClick={() => setSelectedId(selectedId === count.countId ? null : count.countId)}
                  className={`relative flex min-h-[44px] w-full flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border p-2.5 ps-3.5 text-start text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] ${selectedId === count.countId ? 'border-[var(--accent)] bg-[var(--surface)]' : 'border-[var(--border)] bg-[var(--surface)]'}`}
                >
                  <span
                    aria-hidden
                    className={`absolute inset-y-0 start-0 w-1 ${count.status === 'Completed' ? 'bg-[var(--ok)]' : count.status === 'Review' ? 'bg-[var(--warn)]' : count.status === 'Counting' ? 'bg-[var(--info)]' : 'bg-[var(--border-strong)]'}`}
                  />
                  <span className="min-w-0 grow shrink basis-full sm:basis-auto">
                    <span className="break-words font-semibold">{count.locationName}</span>
                    <span className="block break-words text-xs leading-snug st-faint">
                      {count.scope}{count.itemSku ? ` · ${count.itemSku}` : ''}{count.lotNumber ? ` · ${count.lotNumber}` : ''}
                      {count.blindCount ? ` · ${t.icBlindCount}` : ''}
                    </span>
                    {count.lineCount != null ? (
                      <span className="tnum mt-1 inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] font-semibold">
                        {count.countedLineCount ?? 0}/{count.lineCount}
                      </span>
                    ) : null}
                  </span>
                  <span className="flex items-center gap-2 text-xs max-sm:w-full max-sm:justify-between">
                    <span className="tnum text-[0.6875rem] st-mute">{formatDateTime(count.createdAtUtc, lang)}</span>
                    <Pill tone={countTone(count.status)}>{count.status}</Pill>
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </Section>

      {selectedId ? (
        detail.loading ? <Skeleton lines={6} /> : detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : current ? (
          <Section
            title={`${t.icCountDetail} · ${current.locationName}`}
            hint={`${current.scope}${current.itemSku ? ` · ${current.itemSku}` : ''}${current.lotNumber ? ` · ${current.lotNumber}` : ''}`}
            action={<Pill tone={countTone(current.status)}>{current.status}</Pill>}
          >
            {actionMutation.error ? <div className="mb-2"><ErrorBox error={actionMutation.error} /></div> : null}
            {current.blindCount && current.status !== 'Completed' ? (
              <p className="mb-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] p-2 text-xs st-mute">{t.icCountBlindHint}</p>
            ) : null}
            <p className="mb-3 text-xs st-mute">{t.icCountStaleHint}</p>
            {current.lines.length === 0 ? <Empty title={t.icCountDetail}>{t.icCountNoLines}</Empty> : (
              <div className="table-scroll" role="region" tabIndex={0} aria-label={t.icCountDetail}>
                <table className="w-full min-w-[42rem] text-sm">
                  <TableCaption>{t.icCountDetail}</TableCaption>
                  <thead>
                    <tr>
                      <th scope="col" className="p-2 text-start">{t.icItem}</th>
                      <th scope="col" className="p-2 text-start">{t.icLot}</th>
                      <th scope="col" className="p-2 text-end">{t.icExpectedQuantity}</th>
                      <th scope="col" className="p-2 text-start">{t.icCountedQuantity}</th>
                      <th scope="col" className="p-2 text-end">{t.icVariance}</th>
                      <th scope="col" className="p-2 text-start">{t.icCountReason}</th>
                      {current.status === 'Counting' ? <th scope="col" className="p-2 text-end">{t.icActions}</th> : null}
                    </tr>
                  </thead>
                  <tbody>
                    {current.lines.map((line) => {
                      const state = lineState[line.lineId];
                      const qtyValue = state?.qty ?? (line.countedQuantity != null ? String(line.countedQuantity) : '');
                      const reasonValue = state?.reason ?? line.reason ?? '';
                      const qtyInvalid = qtyValue.trim() !== '' && (!Number.isFinite(Number(qtyValue)) || Number(qtyValue) < 0);
                      return (
                        <tr key={line.lineId}>
                          <td className="p-2">
                            {line.itemName}
                            <span className="block text-xs st-faint tnum" dir="ltr">{line.itemSku}</span>
                          </td>
                          <td className="p-2 tnum" dir="ltr">{line.lotNumber ?? '—'}</td>
                          <td className="p-2 text-end tnum">
                            {line.expectedQuantity == null ? <span className="text-xs st-faint">{t.icCountExpectedHidden}</span> : qty(line.expectedQuantity, line.unit, lang)}
                          </td>
                          <td className="p-2">
                            {current.status === 'Counting' ? (
                              <>
                                <TextInput
                                  aria-label={t.icCountedQuantity}
                                  inputMode="decimal"
                                  value={qtyValue}
                                  onChange={(e) => setLine(line.lineId, { qty: e.target.value })}
                                  aria-invalid={qtyInvalid || undefined}
                                  className={`tnum ${qtyInvalid ? invalidCls : ''}`}
                                />
                                {qtyInvalid ? (
                                  <span role="alert" className="mt-1 block text-xs text-[var(--err)]">
                                    <span className="tnum">{t.icCountedQuantity} &lt; 0</span>
                                  </span>
                                ) : null}
                              </>
                            ) : line.countedQuantity == null ? '—' : qty(line.countedQuantity, line.unit, lang)}
                          </td>
                          <td className={`p-2 text-end tnum ${line.variance != null && line.variance < 0 ? 'text-[var(--err)]' : line.variance != null && line.variance > 0 ? 'text-[var(--warn)]' : ''}`}>
                            {line.variance == null ? '—' : qty(line.variance, line.unit, lang)}
                          </td>
                          <td className="p-2">
                            {current.status === 'Counting' ? (
                              <TextInput aria-label={t.icCountReason} value={reasonValue}
                                onChange={(e) => setLine(line.lineId, { reason: e.target.value })} maxLength={500} />
                            ) : (line.reason ?? '—')}
                          </td>
                          {current.status === 'Counting' ? (
                            <td className="p-2 text-end">
                              <SecondaryButton type="button" disabled={busy} onClick={() => void saveLine(line)}>{t.icRecordCount}</SecondaryButton>
                            </td>
                          ) : null}
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}

            <div className="mt-4 flex flex-wrap items-end gap-2">
              {current.status === 'Draft' && canPerform ? (
                <Button type="button" disabled={busy} onClick={() => send('start')}>{t.icStartCount}</Button>
              ) : null}
              {current.status === 'Counting' && canPerform ? (
                <Button type="button" disabled={busy} onClick={() => send('submit')}>{t.icSubmitCount}</Button>
              ) : null}
              {current.status === 'Review' && canApprove ? (
                <>
                  <div className="min-w-[min(100%,16rem)] flex-1"><Field label={t.icCountApproveNote}><TextInput value={approvalNote} onChange={(e) => setApprovalNote(e.target.value)} maxLength={500} /></Field></div>
                  <Button type="button" disabled={busy} onClick={() => send('approve', { note: approvalNote.trim() || null })}>{t.icApproveCount}</Button>
                </>
              ) : null}
              {current.status !== 'Completed' && current.status !== 'Cancelled' && canPerform ? (
                <>
                  <div className="min-w-[min(100%,14rem)] flex-1"><Field label={t.icCountCancelReason}><TextInput value={cancelReason} onChange={(e) => setCancelReason(e.target.value)} maxLength={500} /></Field></div>
                  <SecondaryButton type="button" disabled={busy} onClick={() => send('cancel', { reason: cancelReason.trim() })}>{t.icCancelCount}</SecondaryButton>
                </>
              ) : null}
            </div>
            {current.status === 'Completed' ? <p className="mt-3 text-xs st-mute">{t.icCountCompletedHint}</p> : null}
          </Section>
        ) : <Empty>{t.icCountEmpty}</Empty>
      ) : null}
    </div>
  );
}

function IssuesTab({ orgId, itemsState, locations, canIssue, canInspect }: {
  orgId: string; itemsState: ApiState<{ items: Item[]; total: number }>; locations: ApiState<Location[]>;
  canIssue: boolean; canInspect: boolean;
}) {
  const { t, lang } = useLang();
  const permissions = usePermissions(orgId);
  const can = permissions.can;
  const issues = useApi<{ items: Issue[]; total: number }>(`/orgs/${orgId}/inventory-center/issues?page=1&pageSize=50`);
  const caseOptions = useApi<{ items: { caseId: string; caseNumber: string }[]; total: number }>(
    permissions.ready && can('cases.read') ? `/orgs/${orgId}/cases?includeClosed=false&page=1&pageSize=100` : null,
  );
  const taskOptions = useApi<{ items: { taskId: string; title: string }[]; total: number }>(
    permissions.ready && can('tasks.read') ? `/orgs/${orgId}/tasks?page=1&pageSize=100` : null,
  );
  const reservationOptions = useApi<{ items: { reservationId: string; itemSku?: string }[]; total: number }>(
    permissions.ready && can('inventory.read') ? `/orgs/${orgId}/inventory/reservations?status=Active&page=1&pageSize=100` : null,
  );
  const activeItems = (itemsState.data?.items ?? []).filter((i) => i.isActive);
  const locationRows = (locations.data ?? []).filter((l) => l.isActive);
  const [form, setForm] = useState({
    itemId: '', locationId: '', quantity: '', unit: '', lotId: '', caseId: '', taskId: '',
    reservationId: '', reference: '', notes: '',
  });
  function set<K extends keyof typeof form>(key: K, value: (typeof form)[K]) {
    setForm((prev) => ({ ...prev, [key]: value }));
  }
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const detail = useApi<Issue>(selectedId ? `/orgs/${orgId}/inventory-center/issues/${selectedId}` : null);
  const item = activeItems.find((i) => i.itemId === form.itemId);
  const lots = useApi<{ items: Lot[]; total: number }>(form.itemId
    ? `/orgs/${orgId}/inventory-center/lots?itemId=${form.itemId}&status=Accepted&page=1&pageSize=100`
    : null);
  const mutation = useMutation();
  const issueValid = form.itemId !== '' && form.locationId !== '' && Number(form.quantity) > 0;
  const qtyInvalid = form.quantity.trim() !== '' && !(Number(form.quantity) > 0);
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.icIssueMaterial} hint={t.icManualSource}>
        {!canIssue ? <p className="text-sm st-mute">{t.icNoPermission}</p> : (
          <form
            className={`flex flex-col gap-3 ${panelCls}`}
            onSubmit={(e) => {
              e.preventDefault();
              if (mutation.busy || !issueValid) return;
              void mutation.run(() => api(`/orgs/${orgId}/inventory-center/issues`, {
                method: 'POST',
                body: JSON.stringify({
                  itemId: form.itemId, locationId: form.locationId,
                  quantity: Number(form.quantity), unit: form.unit || item?.unit || null,
                  lotId: form.lotId || null, caseId: form.caseId.trim() || null,
                  taskId: form.taskId.trim() || null, reservationId: form.reservationId.trim() || null,
                  reference: form.reference.trim() || null, notes: form.notes.trim() || null,
                  opKey: uuid(),
                }),
              }), () => {
                issues.refresh();
                setForm((prev) => ({ ...prev, quantity: '', reference: '', notes: '' }));
              });
            }}
          >
            {mutation.error ? <ErrorBox error={mutation.error} /> : null}
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              <Field label={t.icItem}>
                <Select required value={form.itemId} onChange={(e) => {
                  const next = activeItems.find((i) => i.itemId === e.target.value);
                  setForm((prev) => ({ ...prev, itemId: e.target.value, unit: next?.unit ?? '', lotId: '' }));
                }}>
                  <option value="">—</option>
                  {activeItems.map((i) => <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>)}
                </Select>
              </Field>
              <Field label={t.icLocation}>
                <Select required value={form.locationId} onChange={(e) => set('locationId', e.target.value)}>
                  <option value="">—</option>
                  {locationRows.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}{l.isQuarantine ? ` (${t.icQuarantine})` : ''}</option>)}
                </Select>
              </Field>
              <Field label={`${t.icQuantity} (${form.unit || item?.unit || t.icUnit})`}>
                <TextInput
                  required
                  inputMode="decimal"
                  value={form.quantity}
                  onChange={(e) => set('quantity', e.target.value)}
                  aria-invalid={qtyInvalid || undefined}
                  aria-describedby={qtyInvalid ? 'ic-issue-qty-err' : undefined}
                  className={`tnum ${qtyInvalid ? invalidCls : ''}`}
                />
                {qtyInvalid ? (
                  <span id="ic-issue-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                    <span className="tnum">{t.icQuantity} ≤ 0</span>
                  </span>
                ) : null}
              </Field>
              <Field label={t.icSelectLot}>
                <Select value={form.lotId} onChange={(e) => set('lotId', e.target.value)} disabled={!form.itemId || lots.loading}>
                  <option value="">{lots.loading ? '…' : '—'}</option>
                  {(lots.data?.items ?? []).map((l) => <option key={l.lotId} value={l.lotId}>{l.lotNumber} · {qty(l.available, item?.unit ?? '', lang)}</option>)}
                </Select>
                {lots.error ? <div className="mt-1.5"><ErrorBox error={lots.error} onRetry={lots.refresh} /></div> : null}
              </Field>
              {permissions.ready && can('cases.read') ? (
                <Field label={t.caseId}>
                  <Select value={form.caseId} onChange={(e) => set('caseId', e.target.value)}>
                    <option value="">—</option>
                    {(caseOptions.data?.items ?? []).map((c) => <option key={c.caseId} value={c.caseId}>{c.caseNumber}</option>)}
                  </Select>
                </Field>
              ) : null}
              {permissions.ready && can('tasks.read') ? (
                <Field label={t.task}>
                  <Select value={form.taskId} onChange={(e) => set('taskId', e.target.value)}>
                    <option value="">—</option>
                    {(taskOptions.data?.items ?? []).map((task) => <option key={task.taskId} value={task.taskId}>{task.title}</option>)}
                  </Select>
                </Field>
              ) : null}
              {permissions.ready && can('inventory.read') ? (
                <Field label={t.reservations}>
                  <Select value={form.reservationId} onChange={(e) => set('reservationId', e.target.value)}>
                    <option value="">—</option>
                    {(reservationOptions.data?.items ?? []).map((r) => <option key={r.reservationId} value={r.reservationId}>{r.itemSku ? `${r.itemSku} · ${r.reservationId.slice(0, 8)}` : r.reservationId.slice(0, 8)}</option>)}
                  </Select>
                </Field>
              ) : null}
              <Field label={t.icReference}><TextInput value={form.reference} onChange={(e) => set('reference', e.target.value)} maxLength={100} /></Field>
              <Field label={t.icNotes}><TextInput value={form.notes} onChange={(e) => set('notes', e.target.value)} maxLength={1000} /></Field>
            </div>
            <div className="flex justify-end">
              <Button type="submit" disabled={mutation.busy || !issueValid}>{mutation.busy ? '…' : t.icCreateIssue}</Button>
            </div>
          </form>
        )}
      </Section>

      <Section title={t.icIssues} hint={t.icIssuesHint}>
        {issues.loading ? <Skeleton lines={5} /> : issues.error ? <ErrorBox error={issues.error} onRetry={issues.refresh} /> : (issues.data?.items ?? []).length === 0 ? <Empty>{t.icNoIssues}</Empty> : (
          <ul className="flex flex-col gap-1.5">
            {(issues.data?.items ?? []).map((issue) => (
              <li key={issue.issueId}>
                <button
                  type="button"
                  aria-expanded={selectedId === issue.issueId}
                  aria-label={`${issue.itemSku} ${issue.itemName}`}
                  onClick={() => setSelectedId(selectedId === issue.issueId ? null : issue.issueId)}
                  className={`relative flex min-h-[44px] w-full flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-md)] border p-2.5 ps-3.5 text-start text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] ${selectedId === issue.issueId ? 'border-[var(--accent)] bg-[var(--surface)]' : 'border-[var(--border)] bg-[var(--surface)]'}`}
                >
                  <span
                    aria-hidden
                    className={`absolute inset-y-0 start-0 w-1 ${issue.status === 'Closed' ? 'bg-[var(--border-strong)]' : 'bg-[var(--info)]'}`}
                  />
                  <span className="min-w-0 grow shrink basis-full sm:basis-auto">
                    <span className="flex flex-wrap items-center gap-1.5">
                      <span className="tnum font-semibold" dir="ltr">{issue.itemSku}</span>
                      <span className="break-words">{issue.itemName}</span>
                    </span>
                    <span className="block break-words text-xs leading-snug st-faint">
                      {issue.lotNumber ?? t.icLot} · {issue.locationName} · {formatDateTime(issue.issuedAtUtc, lang)}
                      {issue.caseNumber ? ` · ${issue.caseNumber}` : ''}
                    </span>
                    <span className="mt-1 flex flex-wrap items-center gap-1.5 text-[0.6875rem]">
                      <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5">
                        {t.icIssuedQuantity}: {qty(issue.quantity, issue.unit, lang)}
                      </span>
                      <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 font-semibold">
                        {t.icRemaining}: {qty(issue.remainingQuantity, issue.unit, lang)}
                      </span>
                    </span>
                  </span>
                  <Pill tone={issue.status === 'Closed' ? 'mute' : 'info'}>{issue.status}</Pill>
                </button>
              </li>
            ))}
          </ul>
        )}
      </Section>

      {selectedId ? (
        detail.loading ? <Skeleton lines={6} /> : detail.error ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : detail.data ? (
          <IssueDetail orgId={orgId} issue={detail.data} locations={locationRows} canInspect={canInspect} onChanged={() => { detail.refresh(); issues.refresh(); }} />
        ) : <Empty>{t.icNoIssues}</Empty>
      ) : null}
    </div>
  );
}

function IssueDetail({ orgId, issue, locations, canInspect, onChanged }: {
  orgId: string; issue: Issue; locations: Location[]; canInspect: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [consumption, setConsumption] = useState({ quantity: '', reason: '' });
  const [waste, setWaste] = useState({ quantity: '', reason: '' });
  const [returnForm, setReturnForm] = useState({ quantity: '', kind: 'ReturnToStock', destinationLocationId: '', reason: '', note: '' });
  const unit = issue.unit;
  return (
    <Section title={`${t.icIssueDetail} · ${issue.itemSku}`} hint={`${issue.itemName} · ${issue.lotNumber ?? '—'}`}
      action={<Pill tone={issue.status === 'Closed' ? 'mute' : 'info'}>{issue.status}</Pill>}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="grid grid-cols-2 gap-2 min-[420px]:grid-cols-3 sm:grid-cols-5">
        <Metric label={t.icIssuedQuantity} value={qty(issue.quantity, unit, lang)} />
        <Metric label={t.icConsumed} value={qty(issue.consumedQuantity, unit, lang)} />
        <Metric label={t.icReturned} value={qty(issue.returnedQuantity, unit, lang)} />
        <Metric label={t.icWasted} value={qty(issue.wastedQuantity, unit, lang)} />
        <Metric label={t.icRemaining} value={qty(issue.remainingQuantity, unit, lang)} tone={issue.remainingQuantity > 0 ? 'warn' : 'ok'} />
      </div>

      {issue.status === 'Issued' ? (
        <div className="mt-4 grid gap-4 lg:grid-cols-3">
          <form
            className={`flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3`}
            onSubmit={(e) => {
              e.preventDefault();
              if (mutation.busy || !(Number(consumption.quantity) > 0) || consumption.reason.trim() === '') return;
              void mutation.run(() => api(`/orgs/${orgId}/inventory-center/issues/${issue.issueId}/consumption`, {
                method: 'POST',
                body: JSON.stringify({ quantity: Number(consumption.quantity), unit, reason: consumption.reason, note: null, opKey: uuid() }),
              }), () => { onChanged(); setConsumption({ quantity: '', reason: '' }); });
            }}
          >
            <p className="text-sm font-semibold">{t.icRecordConsumption}</p>
            <Field label={t.icQuantity}><TextInput required inputMode="decimal" value={consumption.quantity} onChange={(e) => setConsumption((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.icReason}><TextInput required value={consumption.reason} onChange={(e) => setConsumption((p) => ({ ...p, reason: e.target.value }))} /></Field>
            <Button type="submit" disabled={mutation.busy || !(Number(consumption.quantity) > 0) || consumption.reason.trim() === ''}>{t.icApply}</Button>
          </form>

          <form
            className={`flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3`}
            onSubmit={(e) => {
              e.preventDefault();
              if (mutation.busy || !(Number(returnForm.quantity) > 0) || !returnForm.destinationLocationId || returnForm.reason.trim() === '') return;
              void mutation.run(() => api(`/orgs/${orgId}/inventory-center/issues/${issue.issueId}/return`, {
                method: 'POST',
                body: JSON.stringify({
                  quantity: Number(returnForm.quantity), unit, kind: returnForm.kind,
                  destinationLocationId: returnForm.destinationLocationId, reason: returnForm.reason,
                  note: returnForm.note || null, opKey: uuid(),
                }),
              }), () => { onChanged(); setReturnForm((p) => ({ ...p, quantity: '', reason: '', note: '' })); });
            }}
          >
            <p className="text-sm font-semibold">{t.icReturnToStock}</p>
            <Field label={t.icQuantity}><TextInput required inputMode="decimal" value={returnForm.quantity} onChange={(e) => setReturnForm((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.icKind}>
              <Select value={returnForm.kind} onChange={(e) => setReturnForm((p) => ({ ...p, kind: e.target.value }))}>
                <option value="ReturnToStock">{t.icReturnToStock}</option>
                {canInspect ? <option value="ReturnToQuarantine">{t.icReturnToQuarantine}</option> : null}
              </Select>
            </Field>
            <Field label={t.icDestination}>
              <Select required value={returnForm.destinationLocationId} onChange={(e) => setReturnForm((p) => ({ ...p, destinationLocationId: e.target.value }))}>
                <option value="">—</option>
                {locations.map((l) => <option key={l.locationId} value={l.locationId}>{l.name}{l.isQuarantine ? ` (${t.icQuarantine})` : ''}</option>)}
              </Select>
            </Field>
            <Field label={t.icReason}><TextInput required value={returnForm.reason} onChange={(e) => setReturnForm((p) => ({ ...p, reason: e.target.value }))} /></Field>
            <Button type="submit" disabled={mutation.busy || !(Number(returnForm.quantity) > 0) || !returnForm.destinationLocationId || returnForm.reason.trim() === ''}>{t.icApply}</Button>
          </form>

          <form
            className={`flex flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3`}
            onSubmit={(e) => {
              e.preventDefault();
              if (mutation.busy || !(Number(waste.quantity) > 0) || waste.reason.trim() === '') return;
              void mutation.run(() => api(`/orgs/${orgId}/inventory-center/issues/${issue.issueId}/waste`, {
                method: 'POST',
                body: JSON.stringify({ quantity: Number(waste.quantity), unit, reason: waste.reason, note: null, opKey: uuid() }),
              }), () => { onChanged(); setWaste({ quantity: '', reason: '' }); });
            }}
          >
            <p className="text-sm font-semibold">{t.icRecordWaste}</p>
            <Field label={t.icQuantity}><TextInput required inputMode="decimal" value={waste.quantity} onChange={(e) => setWaste((p) => ({ ...p, quantity: e.target.value }))} /></Field>
            <Field label={t.icReason}><TextInput required value={waste.reason} onChange={(e) => setWaste((p) => ({ ...p, reason: e.target.value }))} /></Field>
            <Button type="submit" disabled={mutation.busy || !(Number(waste.quantity) > 0) || waste.reason.trim() === ''}>{t.icApply}</Button>
          </form>
        </div>
      ) : null}

      <Section title={t.icTransactions} hint={t.icManualSource}>
        {issue.transactions.length === 0 ? <Empty>{t.icNoData}</Empty> : (
          <ul className="flex flex-col gap-1.5 text-sm">
            {issue.transactions.map((tx) => (
              <li key={tx.transactionId} className={`${cardCls} flex flex-wrap items-center justify-between gap-2 p-2.5`}>
                <span className="flex min-w-0 flex-wrap items-center gap-2">
                  <Pill tone={tx.kind === 'Waste' ? 'warn' : tx.kind === 'Consumption' ? 'info' : 'ok'}>{tx.kind}</Pill>
                  <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-semibold">
                    {qty(tx.quantity, tx.unit, lang)}
                  </span>
                  <span className="min-w-0">
                    <span className="block break-words text-xs leading-snug st-mute">{tx.reason}{tx.destinationLocationName ? ` · ${tx.destinationLocationName}` : ''}</span>
                  </span>
                </span>
                <span className="tnum text-[0.6875rem] st-faint">{tx.source} · {formatDateTime(tx.createdAtUtc, lang)}</span>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </Section>
  );
}
