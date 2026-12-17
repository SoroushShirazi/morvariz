// Inventory: real stock overview, items, locations, receipts, adjustments, transfers,
// reservations against cases/tasks, consumption/waste/release, movement history.
// Every figure comes from the billing-grade ledger endpoints; balances are server-derived.

import { Fragment, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { downloadCsvFile } from '../utils/csv';
import {
  BackArrow,
  ConfirmDialog,
  Dialog,
  Empty,
  ErrorBox,
  Field,
  FwdArrow,
  Page,
  Pill,
  SearchSelect,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  TextInput,
  useMutation,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button } from '../components/ui/button';
import { LearnLink } from '../components/LearnLink';
import { useApi } from '../components/useApi';
import { LinkedDocs } from './Knowledge';

const UNITS = ['g', 'kg', 'ml', 'l', 'pc', 'pack', 'm'];

// ---- Modern stock-surface primitives (local to this page) ----------------
// Grouped form chrome: every action block sits on one inset panel so receive /
// adjust / transfer / consume read as one control surface, not loose fields.
const formPanel = 'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3';
const tileCls =
  'min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-start shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)]';

/** Unit is metadata, not a number: a compact chip keeps columns scannable. */
function UnitChip({ unit, className = '' }: { unit: string; className?: string }) {
  return (
    <span
      className={`tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] font-semibold st-mute ${className}`}
    >
      {unit || '—'}
    </span>
  );
}

/** Severity for a stock position: out of stock beats below-reorder. */
function stockTone(available: number, belowReorder: boolean): 'ok' | 'warn' | 'err' {
  if (available <= 0) return 'err';
  if (belowReorder) return 'warn';
  return 'ok';
}
const railTone = { ok: 'bg-[var(--ok)]', warn: 'bg-[var(--warn)]', err: 'bg-[var(--err)]' } as const;
const rowTone = { ok: '', warn: 'bg-[var(--warn-soft)]', err: 'bg-[var(--err-soft)]' } as const;
const qtyTone = { ok: '', warn: 'text-[var(--warn)]', err: 'text-[var(--err)]' } as const;

interface StockItem {
  itemId: string;
  sku: string;
  name: string;
  description?: string | null;
  category: string;
  unit: string;
  supplier?: string | null;
  manufacturer?: string | null;
  manufacturerProductCode?: string | null;
  reorderThreshold?: number | null;
  isActive: boolean;
  createdAtUtc: string;
}

interface StockLocation {
  locationId: string;
  name: string;
  isActive: boolean;
}

interface Balance {
  itemId: string;
  sku: string;
  itemName: string;
  unit: string;
  locationId: string;
  locationName: string;
  onHand: number;
  reserved: number;
  available: number;
  belowReorder: boolean;
}

interface Movement {
  movementId: string;
  itemId: string;
  itemSku: string;
  locationId?: string | null;
  locationName?: string | null;
  type: string;
  quantity: number;
  unit: string;
  caseId?: string | null;
  caseNumber?: string | null;
  taskId?: string | null;
  reservationId?: string | null;
  lot?: string | null;
  expiryDate?: string | null;
  unitCost?: number | null;
  currency?: string | null;
  reason?: string | null;
  reference?: string | null;
  createdAtUtc: string;
}

interface Reservation {
  reservationId: string;
  itemId: string;
  itemSku: string;
  locationId: string;
  locationName: string;
  quantity: number;
  remainingQty: number;
  caseId?: string | null;
  caseNumber?: string | null;
  taskId?: string | null;
  status: string;
  note?: string | null;
  lot?: string | null;
  expiryDate?: string | null;
  createdAtUtc: string;
}

interface CaseRow {
  caseId: string;
  caseNumber: string;
  status: string;
}

interface TaskRow {
  taskId: string;
  title: string;
  status: string;
}

// Every action form below reads the same lookups. The server clamps item pages
// at 200 rows (InventoryEndpoints: pageSize > 200 falls back to 50), so the
// pickers filter the page they already hold and state the cap when the org has
// more items than that page: item #201 must never look "missing" without a word.
function ListCapNote({ loaded, total }: { loaded: number; total: number }) {
  const { t } = useLang();
  if (total <= loaded) return null;
  return <span className="mt-1 block text-[0.6875rem] st-faint">{t.queueTruncated}</span>;
}

/** Item picker shared by every ledger action: type to filter instead of
 *  scrolling the capped page; the unit stays visible as row metadata. */
function StockItemPicker({ label, value, onChange, items, disabled }: {
  label: string;
  value: string;
  onChange: (next: string) => void;
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
  disabled?: boolean;
}) {
  const { t } = useLang();
  const loaded = items.data?.items ?? [];
  return (
    <div>
      <SearchSelect
        label={label}
        value={value}
        onChange={onChange}
        placeholder={t.selectItem}
        emptyLabel={items.loading ? t.loading : t.noResults}
        disabled={disabled}
        options={loaded.map((i) => ({ value: i.itemId, label: `${i.sku} · ${i.name}`, hint: i.unit }))}
      />
      <ListCapNote loaded={loaded.length} total={items.data?.total ?? 0} />
    </div>
  );
}

function uuid(): string {
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random()}`;
}

interface DemandLine {
  itemId: string;
  sku: string;
  name: string;
  unit: string;
  consumedInWindow: number;
  dailyRate: number;
  projectedNeed: number;
  onHand: number;
  incoming: number;
  coverage: number;
  shortfall: boolean;
}

interface DemandOutlook {
  asOfUtc: string;
  windowDays: number;
  leadTimeDays: number;
  lines: DemandLine[];
  itemCount: number;
  truncated: boolean;
  incomingCapped: boolean;
}

// G19: honest-statistics demand outlook. Trailing average use × stated lead
// time vs live on-hand + open PO inflow; shortfall is a rule flag, never a
// prediction, and the assumption is labeled on the section itself.
function DemandOutlookSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const [windowDays, setWindowDays] = useState('30');
  const [leadTimeDays, setLeadTimeDays] = useState('7');
  const [applied, setApplied] = useState({ windowDays: 30, leadTimeDays: 7 });
  const outlook = useApi<DemandOutlook>(
    `/orgs/${orgId}/inventory/demand?windowDays=${applied.windowDays}&leadTimeDays=${applied.leadTimeDays}`,
  );

  function apply(event: FormEvent) {
    event.preventDefault();
    const w = Math.max(1, Math.min(90, Number(windowDays) || 30));
    const l = Math.max(1, Math.min(90, Number(leadTimeDays) || 7));
    setWindowDays(String(w));
    setLeadTimeDays(String(l));
    setApplied({ windowDays: w, leadTimeDays: l });
  }

  return (
    <Section title={t.demandOutlook} hint={t.demandHint}>
      <form onSubmit={apply} className={`mb-3 grid max-w-xl gap-2 sm:grid-cols-3 ${formPanel}`}>
        <Field label={t.windowDays}>
          <TextInput type="number" min={1} max={90} value={windowDays} onChange={(e) => setWindowDays(e.target.value)} />
        </Field>
        <Field label={t.leadTimeDays}>
          <TextInput type="number" min={1} max={90} value={leadTimeDays} onChange={(e) => setLeadTimeDays(e.target.value)} />
        </Field>
        <div className="flex items-end">
          <Button type="submit">{t.apply}</Button>
        </div>
      </form>
      {outlook.loading ? (
        <Skeleton lines={3} />
      ) : outlook.error ? (
        <ErrorBox error={outlook.error} onRetry={outlook.refresh} />
      ) : !outlook.data || outlook.data.lines.length === 0 ? (
        <Empty>{t.demandEmpty}</Empty>
      ) : (
        <>
          <p className="tnum mb-2 text-xs st-faint">
            {tx(t.demandMeta, {
              window: outlook.data.windowDays,
              lead: outlook.data.leadTimeDays,
              count: outlook.data.itemCount,
              truncated: outlook.data.truncated ? ' (50+)' : '',
              capped: outlook.data.incomingCapped ? ` · ${t.inflowCapped}` : '',
            })}
          </p>
          <ul className="flex flex-col gap-1.5">
            {outlook.data.lines.map((l) => (
              <li
                key={l.itemId}
                className={`relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] px-3 py-2 text-sm shadow-[var(--shadow-1)] ${l.shortfall ? 'bg-[var(--warn-soft)]' : 'bg-[var(--surface)]'}`}
              >
                {l.shortfall ? <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--warn)]" /> : null}
                <div className="flex flex-wrap items-center justify-between gap-2 ps-1.5">
                  <span className="min-w-0">
                    <span className="tnum block truncate font-semibold" dir="ltr">{l.sku}</span>
                    <span className="mt-1 flex flex-wrap items-center gap-1.5 text-xs st-faint">
                      <span className="tnum">{l.onHand} + {l.incoming} − {l.projectedNeed} = {l.coverage}</span>
                      <UnitChip unit={l.unit} />
                    </span>
                  </span>
                  {l.shortfall ? <Pill tone="warn">{t.shortfall}</Pill> : null}
                </div>
              </li>
            ))}
          </ul>
        </>
      )}
    </Section>
  );
}

export function InventoryPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const mutation = useMutation();
  const [params, setParams] = useSearchParams();
  // URL-persisted filters + per-section pagination (Desk/Cases pattern):
  // text inputs edit drafts until Apply; selects/checkboxes commit at once;
  // each of the three server-paginated lists keeps its own page.
  const [query, setQuery] = useState(() => params.get('q') ?? '');
  const [category, setCategory] = useState(() => params.get('category') ?? '');
  const [showInactive, setShowInactive] = useState(() => params.get('includeInactive') === '1');
  const [sort, setSort] = useState(() => params.get('sort') ?? '');
  const appliedSort = params.get('sort') ?? '';
  const appliedMoveType = params.get('moveType') ?? '';
  const appliedMoveItem = params.get('moveItem') ?? '';
  const [resStatus, setResStatus] = useState(() => params.get('resStatus') ?? '');
  const [traceRes, setTraceRes] = useState<string | null>(null);
  const [exportingMoves, setExportingMoves] = useState(false);

  // Batch77: bounded movement export — preserves the active type filter,
  // hard-capped at 200 rows (disclosed via hint); uses the shared guarded
  // CSV builder so formula-injection protection matches every other export.
  async function exportMovements() {
    setExportingMoves(true);
    try {
      const data = await api<{ items: Movement[]; total: number }>(
        `/orgs/${orgId}/inventory/movements?${appliedMoveItem ? `itemId=${encodeURIComponent(appliedMoveItem)}&` : ''}${appliedMoveType ? `type=${encodeURIComponent(appliedMoveType)}&` : ''}page=1&pageSize=200`,
      );
      downloadCsvFile(`movements-${appliedMoveItem || 'all'}-${appliedMoveType || 'all'}.csv`,
        ['type', 'quantity', 'unit', 'sku', 'location', 'case', 'lot', 'reason', 'reference', 'at'],
        data.items.map((m) => [m.type, m.quantity, m.unit, m.itemSku, m.locationName ?? '',
          m.caseNumber ?? '', m.lot ?? '', m.reason ?? '', m.reference ?? '', m.createdAtUtc]),
      );
    } finally {
      setExportingMoves(false);
    }
  }
  const itemsPage = Math.max(1, Number(params.get('ipage') ?? 1) || 1);
  const movesPage = Math.max(1, Number(params.get('mpage') ?? 1) || 1);
  const resPage = Math.max(1, Number(params.get('rpage') ?? 1) || 1);

  // Clone the current params so one section's commit never drops another's.
  function commit(patch: Record<string, string | null>) {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === '') next.delete(key);
      else next.set(key, value);
    }
    setParams(next);
  }

  const items = useApi<{ items: StockItem[]; total: number }>(
    `/orgs/${orgId}/inventory/items?q=${encodeURIComponent(params.get('q') ?? '')}&category=${encodeURIComponent(params.get('category') ?? '')}&includeInactive=${params.get('includeInactive') === '1'}${appliedSort ? `&sort=${encodeURIComponent(appliedSort)}` : ''}&page=${itemsPage}&pageSize=25`,
  );
  const balances = useApi<Balance[]>(`/orgs/${orgId}/inventory/balances`);
  const locations = useApi<StockLocation[]>(`/orgs/${orgId}/inventory/locations`);
  const movements = useApi<{ items: Movement[]; total: number }>(
    `/orgs/${orgId}/inventory/movements?${appliedMoveItem ? `itemId=${encodeURIComponent(appliedMoveItem)}&` : ''}${appliedMoveType ? `type=${encodeURIComponent(appliedMoveType)}&` : ''}page=${movesPage}&pageSize=25`,
  );
  const reservations = useApi<{ items: Reservation[]; total: number }>(
    `/orgs/${orgId}/inventory/reservations?status=${resStatus}&page=${resPage}&pageSize=25`,
  );
  // Shared lookups for all action forms: refreshed together so dropdowns never go stale
  // after creates elsewhere on the page (caught by Journey I).
  const activeItems = useApi<{ items: StockItem[]; total: number }>(
    `/orgs/${orgId}/inventory/items?includeInactive=false&page=1&pageSize=200`,
  );
  const activeLocations = useApi<StockLocation[]>(`/orgs/${orgId}/inventory/locations?isActive=true`);

  function refreshAll() {
    items.refresh();
    balances.refresh();
    locations.refresh();
    movements.refresh();
    reservations.refresh();
    activeItems.refresh();
    activeLocations.refresh();
  }

  return (
    <Page title={t.inventory} eyebrow={t.navGroupProduction} actions={<LearnLink orgId={orgId ?? ''} journey="inventory" />}>
      <div className="flex flex-col gap-4">
        {mutation.error ? <ErrorBox error={mutation.error} /> : null}
        {/* One lookup feeds every item picker; if it fails the pickers are
            empty, so say why once here instead of leaving them silently blank. */}
        {activeItems.error ? <ErrorBox error={activeItems.error} onRetry={activeItems.refresh} /> : null}

        <CommandCenterStrip orgId={orgId ?? ''} balanceCount={balances.data?.length ?? 0} />

        <Section title={t.balances} hint={t.definition}>
          {balances.loading ? (
            <Skeleton lines={3} />
          ) : balances.error ? (
            <ErrorBox error={balances.error} onRetry={balances.refresh} />
          ) : !balances.data || balances.data.length === 0 ? (
            <Empty>{t.noRecords}</Empty>
          ) : (
            <>
            {/* Mobile: stacked position cards (same figures, no horizontal scroll). */}
            <ul className="flex flex-col gap-2 md:hidden">
              {balances.data.map((b) => {
                const tone = stockTone(b.available, b.belowReorder);
                return (
                  <li
                    key={`${b.itemId}:${b.locationId}`}
                    className={`relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)] ${tone === 'ok' ? '' : rowTone[tone]}`}
                  >
                    <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${railTone[tone]}`} />
                    <div className="flex items-start justify-between gap-2 ps-1.5">
                      <span className="min-w-0">
                        <span className="tnum block truncate font-semibold" dir="ltr">{b.sku}</span>
                        <span className="block truncate text-xs st-mute">{b.itemName}</span>
                      </span>
                      <span className="flex shrink-0 items-center gap-1.5">
                        <UnitChip unit={b.unit} />
                        {b.belowReorder && b.available > 0 ? <Pill tone="warn">{t.belowReorder}</Pill> : null}
                      </span>
                    </div>
                    <div className="ps-1.5">
                      <span className="mt-1 block truncate text-xs st-faint">{b.locationName}</span>
                      <div className="mt-2 grid grid-cols-3 gap-2">
                        <div>
                          <span className="block text-[0.6875rem] st-faint">{t.onHand}</span>
                          <span className="tnum text-sm font-semibold">{b.onHand}</span>
                        </div>
                        <div>
                          <span className="block text-[0.6875rem] st-faint">{t.reserved}</span>
                          <span className="tnum text-sm">{b.reserved}</span>
                        </div>
                        <div>
                          <span className="block text-[0.6875rem] st-faint">{t.available}</span>
                          <span className={`tnum text-sm font-semibold ${qtyTone[tone]}`}>{b.available}</span>
                        </div>
                      </div>
                    </div>
                  </li>
                );
              })}
            </ul>
            {/* Desktop: dense position table, sticky header, toned stock states. */}
            <div tabIndex={0} className="table-scroll hidden md:block">
              <table className="w-full text-sm">
                <thead>
                  <tr>
                    <th className="px-3 py-2.5 text-start">{t.sku}</th>
                    <th className="px-3 py-2.5 text-start">{t.locations}</th>
                    <th className="px-3 py-2.5 text-start">{t.unit}</th>
                    <th className="px-3 py-2.5 text-end">{t.onHand}</th>
                    <th className="px-3 py-2.5 text-end">{t.reserved}</th>
                    <th className="px-3 py-2.5 text-end">{t.available}</th>
                    <th className="px-3 py-2.5 text-start">{t.status}</th>
                  </tr>
                </thead>
                <tbody>
                  {balances.data.map((b) => {
                    const tone = stockTone(b.available, b.belowReorder);
                    return (
                      <tr key={`${b.itemId}:${b.locationId}`} className={rowTone[tone]}>
                        <td className="px-3 py-2.5">
                          <span className="flex items-center gap-2">
                            <span aria-hidden className={`h-6 w-1 shrink-0 rounded-[var(--r-pill)] ${railTone[tone]}`} />
                            <span className="min-w-0">
                              <span className="tnum block font-semibold" dir="ltr">{b.sku}</span>
                              <span className="block truncate text-xs st-faint">{b.itemName}</span>
                            </span>
                          </span>
                        </td>
                        <td className="px-3 py-2.5">
                          <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-xs st-mute">
                            {b.locationName}
                          </span>
                        </td>
                        <td className="px-3 py-2.5"><UnitChip unit={b.unit} /></td>
                        <td className="tnum px-3 py-2.5 text-end">{b.onHand}</td>
                        <td className="tnum px-3 py-2.5 text-end st-mute">{b.reserved}</td>
                        <td className={`tnum px-3 py-2.5 text-end font-semibold ${qtyTone[tone]}`}>{b.available}</td>
                        <td className="px-3 py-2.5">
                          {b.available > 0 ? (
                            b.belowReorder ? <Pill tone="warn">{t.belowReorder}</Pill> : <Pill tone="ok">{t.available}</Pill>
                          ) : (
                            <Pill tone="err"><span className="tnum">0</span></Pill>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            </>
          )}
        </Section>

        <DemandOutlookSection orgId={orgId ?? ''} />

        <ItemSection
          items={items}
          balances={balances.data ?? []}
          query={query}
          setQuery={setQuery}
          category={category}
          setCategory={setCategory}
          showInactive={showInactive}
          setShowInactive={setShowInactive}
          sort={sort}
          setSort={setSort}
          page={itemsPage}
          onChanged={refreshAll}
          onApply={() => commit({ q: query.trim(), category: category.trim(), sort: sort || null, ipage: null })}
          onToggleInactive={(next) => {
            setShowInactive(next);
            commit({ includeInactive: next ? '1' : null, ipage: null });
          }}
          onPage={(next) => commit({ ipage: next > 1 ? String(next) : null })}
          onSort={(next) => {
            setSort(next);
            commit({ sort: next || null, ipage: null });
          }}
        />

        <LocationSection locations={locations} onChanged={refreshAll} />

        <StockActionSection
          items={activeItems}
          locations={activeLocations}
          onChanged={refreshAll}
        />

        <ReservationSection
          reservations={reservations}
          resStatus={resStatus}
          setResStatus={(next) => {
            setResStatus(next);
            commit({ resStatus: next || null, rpage: null });
          }}
          page={resPage}
          onPage={(next) => commit({ rpage: next > 1 ? String(next) : null })}
          items={activeItems}
          locations={activeLocations}
          onChanged={refreshAll}
        />

        <DirectConsumeSection
          orgId={orgId ?? ''}
          items={activeItems}
          locations={activeLocations}
          onChanged={refreshAll}
        />

        <Section title={t.movements} hint={t.movementsHint}>
          <div className={`mb-3 grid gap-2 sm:grid-cols-2 ${formPanel}`}>
            <Field label={t.itemName}>
              <Select
                value={appliedMoveItem}
                onChange={(e) => {
                  commit({ moveItem: e.target.value || null, mpage: null });
                }}
                aria-label={t.itemName}
              >
                <option value="">{t.all}</option>
                {(activeItems.data?.items ?? []).map((i) => (
                  <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.status}>
              <Select
                value={appliedMoveType}
                onChange={(e) => {
                  commit({ moveType: e.target.value || null, mpage: null });
                }}
              >
                <option value="">{t.all}</option>
                {['Opening', 'Receipt', 'Reserve', 'Release', 'Consume', 'Waste', 'Adjust', 'TransferOut', 'TransferIn'].map(
                  (s) => (
                    <option key={s} value={s}><StatusText code={s} /></option>
                  ),
                )}
              </Select>
            </Field>
            <div className="flex items-end sm:col-span-2">
              <SecondaryButton
                type="button"
                disabled={exportingMoves}
                onClick={exportMovements}
                title={t.exportCappedHint}
              >
                {t.exportCsv}
              </SecondaryButton>
            </div>
          </div>
          {movements.loading ? (
            <Skeleton lines={3} />
          ) : movements.error ? (
            <ErrorBox error={movements.error} onRetry={movements.refresh} />
          ) : !movements.data || movements.data.items.length === 0 ? (
            <Empty>{t.noMovements}</Empty>
          ) : (
            <>
              <ul className="flex flex-col gap-1.5">
                {movements.data.items.map((m) => (
                  <li
                    key={m.movementId}
                    className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 shadow-[var(--shadow-1)]"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                      <span className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 font-semibold text-[var(--accent-ink)]">
                          <StatusText code={m.type} />
                        </span>
                        <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 font-semibold">
                          {m.quantity} <UnitChip unit={m.unit} />
                        </span>
                        <Link
                          to={`/org/${orgId}/catalog/${m.itemId}`}
                          className="tnum font-semibold underline-offset-4 hover:underline"
                          dir="ltr"
                        >
                          {m.itemSku}
                        </Link>
                        {m.locationName ? (
                          <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 st-mute">
                            {m.locationName}
                          </span>
                        ) : null}
                      </span>
                      <span className="flex flex-wrap items-center gap-1.5 text-[0.6875rem] st-faint">
                        {m.caseNumber && m.caseId ? (
                          <Link to={`/org/${orgId}/cases/${m.caseId}${m.taskId ? `#task-${m.taskId}` : ''}`} className="font-semibold underline-offset-4 hover:underline">
                            {m.caseNumber}
                          </Link>
                        ) : m.caseNumber ? (
                          <span>{m.caseNumber}</span>
                        ) : null}
                        {m.taskId && !m.caseId ? <span className="tnum" dir="ltr">task {m.taskId.slice(0, 8)}</span> : null}
                        {m.lot ? (
                          <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5" dir="ltr">
                            {t.lot}: {m.lot}
                          </span>
                        ) : null}
                        {m.expiryDate ? (
                          <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5" dir="ltr">
                            {t.expiryDate}: {m.expiryDate}
                          </span>
                        ) : null}
                      </span>
                    </div>
                    {m.reservationId || m.reference || m.reason ? (
                      <div className="mt-1.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-[0.6875rem] st-faint">
                        {m.reservationId ? (
                          <button
                            type="button"
                            onClick={() => setTraceRes(m.reservationId!)}
                            className="inline-flex min-h-[32px] items-center font-semibold underline underline-offset-4 hover:text-[var(--accent-ink)]"
                          >
                            {t.reservationTrace}: {m.reservationId.slice(0, 8)}
                          </button>
                        ) : null}
                        {m.reference ? <span className="tnum">{m.reference}</span> : null}
                        {m.reason ? <span className="truncate">{m.reason}</span> : null}
                      </div>
                    ) : null}
                  </li>
                ))}
              </ul>
              <ListPager page={movesPage} total={movements.data.total} pageSize={25} onPage={(next) => commit({ mpage: next > 1 ? String(next) : null })} />
            </>
          )}
        </Section>

        <LotTraceSection orgId={orgId ?? ''} items={activeItems} />

        {traceRes ? (
          <ReservationTraceDialog orgId={orgId ?? ''} reservationId={traceRes} onClose={() => setTraceRes(null)} />
        ) : null}
      </div>
    </Page>
  );
}

// Batch77: reservation→movement trace. Uses the new server-side
// `reservationId` movement filter so every row shown provably belongs to
// this reservation; the backend remains the balance authority.
function ReservationTraceDialog({ orgId, reservationId, onClose }: {
  orgId: string;
  reservationId: string;
  onClose: () => void;
}) {
  const { t } = useLang();
  const res = useApi<Reservation>(`/orgs/${orgId}/inventory/reservations/${reservationId}`);
  const moves = useApi<{ items: Movement[]; total: number }>(
    `/orgs/${orgId}/inventory/movements?reservationId=${encodeURIComponent(reservationId)}&page=1&pageSize=50`,
  );
  return (
    <Dialog title={t.reservationTrace} onClose={onClose}>
      {res.loading ? (
        <Skeleton lines={2} />
      ) : res.error ? (
        <ErrorBox error={res.error} onRetry={res.refresh} />
      ) : res.data ? (
        <p className="tnum mb-3 text-sm">
          <Link to={`/org/${orgId}/catalog/${res.data.itemId}`} className="font-semibold underline-offset-4 hover:underline" dir="ltr">{res.data.itemSku}</Link>
          {' · '}{res.data.remainingQty}/{res.data.quantity} · <StatusText code={res.data.status} />
          {res.data.caseNumber && res.data.caseId ? (
            <> · <Link to={`/org/${orgId}/cases/${res.data.caseId}`} className="underline-offset-4 hover:underline">{res.data.caseNumber}</Link></>
          ) : null}
        </p>
      ) : null}
      {moves.loading ? (
        <Skeleton lines={3} />
      ) : moves.error ? (
        <ErrorBox error={moves.error} onRetry={moves.refresh} />
      ) : !moves.data || moves.data.items.length === 0 ? (
        <Empty>{t.noMovements}</Empty>
      ) : (
        <ul className="flex max-h-[50vh] flex-col gap-1.5 overflow-y-auto">
          {moves.data.items.map((m) => (
            <li key={m.movementId} className="tnum rounded-[var(--r-md)] border border-[var(--border)] px-3 py-2 text-xs">
              <span className="font-semibold"><StatusText code={m.type} /></span> {m.quantity} {m.unit}
              {m.locationName ? ` · ${m.locationName}` : ''}
              {m.reason ? ` · ${m.reason}` : ''}
              {m.reference ? ` · ${m.reference}` : ''}
            </li>
          ))}
        </ul>
      )}
      <div className="mt-3 flex justify-end">
        <SecondaryButton onClick={onClose}>{t.close}</SecondaryButton>
      </div>
    </Dialog>
  );
}

// One pager for the three server-paginated inventory lists (items, movements,
// reservations): same min-44px touch targets and total-based `page / pages`
// readout as the Cases/Desk pattern (the server returns the count, so the
// next button disables exactly at the last page instead of guessing).
function ListPager({ page, total, pageSize, onPage }: {
  page: number;
  total: number;
  pageSize: number;
  onPage: (next: number) => void;
}) {
  const { t } = useLang();
  const pages = Math.max(1, Math.ceil(total / pageSize));
  return (
    <div className="mt-3 flex items-center justify-between gap-2 border-t border-[var(--border)] pt-2.5">
      <Button
        variant="outline"
        size="icon"
        disabled={page <= 1}
        onClick={() => onPage(page - 1)}
        aria-label={t.prevPage}
        title={t.prevPage}
      >
        <BackArrow />
      </Button>
      <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-1 text-xs">
        <span className="tnum font-semibold">{page} / {pages}</span>
      </span>
      <Button
        variant="outline"
        size="icon"
        disabled={page * pageSize >= total}
        onClick={() => onPage(page + 1)}
        aria-label={t.nextPage}
        title={t.nextPage}
      >
        <FwdArrow />
      </Button>
    </div>
  );
}

function LotTraceSection({ orgId, items }: {
  orgId: string;
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
}) {
  const { t } = useLang();
  const [itemId, setItemId] = useState('');
  const [lot, setLot] = useState('');
  const [submitted, setSubmitted] = useState<{ itemId: string; lot: string } | null>(null);
  const trace = useApi<{
    itemId: string;
    itemSku: string;
    lot: string;
    receipts: { movementId: string; type: string; quantity: number; unit: string; caseId?: string | null; caseNumber?: string | null; createdAtUtc: string }[];
    consumptions: { movementId: string; type: string; quantity: number; unit: string; caseId?: string | null; caseNumber?: string | null; createdAtUtc: string }[];
  }>(
    submitted
      ? `/orgs/${orgId}/inventory/lots/usage?itemId=${submitted.itemId}&lot=${encodeURIComponent(submitted.lot)}`
      : null,
  );

  function submit(event: FormEvent) {
    event.preventDefault();
    if (!itemId || !lot.trim()) return;
    setSubmitted({ itemId, lot: lot.trim() });
  }

  return (
    <Section title={t.lotTrace} hint={t.lotTraceHint}>
      <form onSubmit={submit} className={`mb-3 grid max-w-2xl gap-2 sm:grid-cols-3 ${formPanel}`}>
        <StockItemPicker
          label={t.stockItems}
          value={itemId}
          onChange={setItemId}
          items={items}
        />
        <Field label={t.lot}>
          <TextInput value={lot} onChange={(e) => setLot(e.target.value)} maxLength={50} dir="ltr" className="tnum" />
        </Field>
        <div className="flex items-end">
          <Button type="submit" disabled={!itemId || !lot.trim()}>{t.search}</Button>
        </div>
      </form>
      {!submitted ? null : trace.loading ? (
        <Skeleton lines={2} />
      ) : trace.error ? (
        <ErrorBox error={trace.error} onRetry={trace.refresh} />
      ) : !trace.data || (trace.data.receipts.length === 0 && trace.data.consumptions.length === 0) ? (
        <Empty>{t.noTraceResults}</Empty>
      ) : (
        <div className="grid gap-3 md:grid-cols-2">
          <div className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
            <p className="flex items-center justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-[0.8125rem] font-semibold">
              {t.traceReceipts}
              <span className="tnum inline-flex items-center rounded-[var(--r-pill)] bg-[var(--ok-soft)] px-2 py-0.5 text-xs font-semibold text-[var(--ok)]">
                {trace.data.receipts.length}
              </span>
            </p>
            <ul className="flex flex-col divide-y divide-[var(--border)]">
              {trace.data.receipts.map((m) => (
                <li key={m.movementId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
                  <span className="tnum font-semibold">{m.quantity} <UnitChip unit={m.unit} /></span>
                  <span className="tnum text-[0.6875rem] st-faint">{m.createdAtUtc}</span>
                </li>
              ))}
            </ul>
          </div>
          <div className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
            <p className="flex items-center justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-[0.8125rem] font-semibold">
              {t.traceConsumptions}
              <span className="tnum inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-xs font-semibold text-[var(--accent-ink)]">
                {trace.data.consumptions.length}
              </span>
            </p>
            <ul className="flex flex-col divide-y divide-[var(--border)]">
              {trace.data.consumptions.map((m) => (
                <li key={m.movementId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
                  <span className="tnum font-semibold">{m.quantity} <UnitChip unit={m.unit} /></span>
                  {m.caseNumber ? (
                    <span className="tnum text-[0.6875rem] st-faint">{m.caseNumber}</span>
                  ) : (
                    <span className="text-[0.6875rem] st-faint">—</span>
                  )}
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
    </Section>
  );
}

// Batch77: materials command center strip. Every figure is an exact server
// total (pageSize=1 fetches, counts only) — no invented metrics, no sums
// presented as totals. Links jump to the authoritative section or page.
function CommandCenterStrip({ orgId, balanceCount }: { orgId: string; balanceCount: number }) {
  const { t } = useLang();
  const openReqs = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/purchase-requests?status=Submitted&page=1&pageSize=1`,
  );
  const openOrders = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/purchase-orders?status=Sent&page=1&pageSize=1`,
  );
  const partialOrders = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/purchase-orders?status=PartiallyReceived&page=1&pageSize=1`,
  );
  const activeRes = useApi<{ items: unknown[]; total: number }>(
    `/orgs/${orgId}/inventory/reservations?status=Active&page=1&pageSize=1`,
  );
  const cards = [
    { label: t.stockRecords, value: balanceCount, to: null as string | null, exact: true },
    { label: t.openRequests, value: openReqs.data?.total, to: `/org/${orgId}/procurement?view=requests&reqStatus=Submitted`, exact: true },
    { label: t.ordersAwaitingReceipt, value: (openOrders.data?.total ?? 0) + (partialOrders.data?.total ?? 0), to: `/org/${orgId}/procurement?view=orders`, exact: true },
    { label: t.activeReservations, value: activeRes.data?.total, to: null, exact: true },
  ];
  return (
    <Section title={t.commandCenter} hint={t.commandCenterHint}>
      <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
        {cards.map((c, i) => (
          <li
            key={c.label}
            className={`${tileCls} relative overflow-hidden hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]`}
          >
            <span
              aria-hidden
              className={`absolute inset-x-0 top-0 h-0.5 ${i === 0 ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`}
            />
            <span className="block text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint">{c.label}</span>
            <span className="tnum mt-1 block font-display text-3xl leading-none font-bold" dir="ltr">
              {c.value ?? '—'}
            </span>
            {c.to ? (
              <Link
                to={c.to}
                className="mt-2 inline-flex min-h-[32px] items-center gap-1 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline"
              >
                {t.viewDetails} <FwdArrow />
              </Link>
            ) : (
              <span aria-hidden className="mt-2 block h-[32px]" />
            )}
          </li>
        ))}
      </ul>
    </Section>
  );
}

// Batch77: per-item operational context. Balances come from the already-loaded
// authoritative balances list; movements/reservations/procurement are fetched
// server-side filtered by itemId (orders use the new itemId filter).
function ItemDetailPanel({ orgId, item, balances }: {
  orgId: string;
  item: StockItem;
  balances: Balance[];
}) {
  const { t } = useLang();
  const moves = useApi<{ items: Movement[]; total: number }>(
    `/orgs/${orgId}/inventory/movements?itemId=${item.itemId}&page=1&pageSize=5`,
  );
  const res = useApi<{ items: Reservation[]; total: number }>(
    `/orgs/${orgId}/inventory/reservations?itemId=${item.itemId}&page=1&pageSize=5`,
  );
  const reqs = useApi<{ items: { requestId: string; status: string; quantity: number }[]; total: number }>(
    `/orgs/${orgId}/purchase-requests?itemId=${item.itemId}&page=1&pageSize=5`,
  );
  const orders = useApi<{ items: { orderId: string; orderNumber: string; status: string }[]; total: number }>(
    `/orgs/${orgId}/purchase-orders?itemId=${item.itemId}&page=1&pageSize=5`,
  );
  return (
    <div className="mt-2 grid gap-2 border-t border-[var(--border)] pt-2 md:grid-cols-2">
      <div>
        <p className="mb-1 text-xs font-semibold st-mute">{t.stockByLocation}</p>
        {balances.length === 0 ? (
          <p className="text-xs st-faint">{t.noRecords}</p>
        ) : (
          <ul className="flex flex-col gap-1 text-xs">
            {balances.map((b) => (
              <li key={b.locationId} className="tnum flex justify-between gap-2">
                <span>{b.locationName}</span>
                <span>{b.onHand} {b.unit} · {t.reserved}: {b.reserved} {b.unit} · {t.available}: {b.available} {b.unit}</span>
              </li>
            ))}
          </ul>
        )}
      </div>
      <div>
        <p className="mb-1 text-xs font-semibold st-mute">{t.recentActivity}</p>
        {moves.loading || res.loading ? (
          <Skeleton lines={2} />
        ) : (
          <ul className="flex flex-col gap-1 text-xs">
            <li className="tnum">
              <Link to={`/org/${orgId}/inventory?moveItem=${item.itemId}`} className="font-semibold underline-offset-4 hover:underline">
                {t.movements}: {moves.data?.total ?? '—'}
              </Link>
            </li>
            <li className="tnum">{t.reservations}: {res.data?.total ?? '—'}</li>
            <li className="tnum">{t.purchaseRequests}: {reqs.data?.total ?? '—'}</li>
            <li className="tnum">
              {t.purchaseOrders}: {orders.data?.total ?? '—'}
              {orders.data && orders.data.items.length > 0 ? (
                <> ({orders.data.items.map((o) => o.orderNumber).join(', ')})</>
              ) : null}
            </li>
          </ul>
        )}
      </div>
      <div className="md:col-span-2">
        <LinkedDocs targetKind="InventoryItem" targetId={item.itemId} />
      </div>
    </div>
  );
}

function ItemSection(props: {
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
  balances: Balance[];
  query: string;
  setQuery: (v: string) => void;
  category: string;
  setCategory: (v: string) => void;
  showInactive: boolean;
  setShowInactive: (v: boolean) => void;
  sort: string;
  setSort: (v: string) => void;
  page: number;
  onChanged: () => void;
  onApply: () => void;
  onToggleInactive: (next: boolean) => void;
  onSort: (next: string) => void;
  onPage: (next: number) => void;
}) {
  const { t } = useLang();
  const { orgId } = useParams();
  const mutation = useMutation();
  const { items, onChanged } = props;
  const [sku, setSku] = useState('');
  const [name, setName] = useState('');
  const [itemCategory, setItemCategory] = useState('Ceramic');
  const [unit, setUnit] = useState('g');
  const [supplier, setSupplier] = useState('');
  const [manufacturer, setManufacturer] = useState('');
  const [manufacturerCode, setManufacturerCode] = useState('');
  const [threshold, setThreshold] = useState('');
  const [editing, setEditing] = useState<StockItem | null>(null);
  const [expandedId, setExpandedId] = useState<string | null>(null);
  const [deactivateTarget, setDeactivateTarget] = useState<StockItem | null>(null);
  const [reactivateTarget, setReactivateTarget] = useState<StockItem | null>(null);

  async function create(event: FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/inventory/items`, {
          method: 'POST',
          body: JSON.stringify({
            sku: sku.trim(),
            name: name.trim(),
            description: null,
            category: itemCategory.trim() || 'General',
            unit,
            supplier: supplier.trim() || null,
            reorderThreshold: threshold === '' ? null : Number(threshold),
            manufacturer: manufacturer.trim() || null,
            manufacturerProductCode: manufacturerCode.trim() || null,
          }),
        }).then(() => {
          setSku('');
          setName('');
          setSupplier('');
          setManufacturer('');
          setManufacturerCode('');
          setThreshold('');
        }),
      onChanged,
    );
  }

  async function saveEdit(event: FormEvent) {
    event.preventDefault();
    if (!editing) return;
    await mutation.run(
      () =>
        api(`/inventory/items/${editing.itemId}`, {
          method: 'PUT',
          body: JSON.stringify({
            name: editing.name,
            description: editing.description ?? null,
            category: editing.category,
            supplier: editing.supplier ?? null,
            reorderThreshold: editing.reorderThreshold,
            manufacturer: editing.manufacturer ?? null,
            manufacturerProductCode: editing.manufacturerProductCode ?? null,
          }),
        }).then((ok) => {
          if (ok) setEditing(null);
        }),
      onChanged,
    );
  }

  function renderActions(item: StockItem) {
    const open = expandedId === item.itemId;
    return (
      <span className="flex flex-wrap items-center justify-end gap-1">
        <Button
          variant="ghost"
          size="sm"
          disabled={mutation.busy}
          onClick={() => setExpandedId(open ? null : item.itemId)}
          aria-expanded={open}
        >
          {open ? t.hideDetails : t.viewDetails}
        </Button>
        <Button variant="outline" size="sm" disabled={mutation.busy} onClick={() => setEditing(item)}>
          {t.edit}
        </Button>
        {item.isActive ? (
          <Button
            variant="ghost"
            size="sm"
            className="text-[var(--err)] hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
            disabled={mutation.busy}
            onClick={() => setDeactivateTarget(item)}
          >
            {t.deactivate}
          </Button>
        ) : (
          <Button variant="ghost" size="sm" disabled={mutation.busy} onClick={() => setReactivateTarget(item)}>
            {t.reactivate}
          </Button>
        )}
      </span>
    );
  }

  return (
    <Section title={t.stockItems} hint={items.data ? `${items.data.total}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form onSubmit={create} className={`mb-3 grid gap-2 md:grid-cols-3 ${formPanel}`}>
        <p className="text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint md:col-span-3">{t.newStockItem}</p>
        <Field label={t.sku}>
          <TextInput value={sku} onChange={(e) => setSku(e.target.value)} maxLength={32} dir="ltr" required />
        </Field>
        <Field label={t.itemName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.unit}>
          <Select value={unit} onChange={(e) => setUnit(e.target.value)}>
            {UNITS.map((u) => (
              <option key={u} value={u}>{u}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.category}>
          <TextInput value={itemCategory} onChange={(e) => setItemCategory(e.target.value)} maxLength={100} />
        </Field>
        <Field label={t.supplierName}>
          <TextInput value={supplier} onChange={(e) => setSupplier(e.target.value)} maxLength={200} />
        </Field>
        <Field label={t.manufacturer}>
          <TextInput value={manufacturer} onChange={(e) => setManufacturer(e.target.value)} maxLength={100} />
        </Field>
        <Field label={t.manufacturerProductCode}>
          <TextInput value={manufacturerCode} onChange={(e) => setManufacturerCode(e.target.value)} maxLength={50} dir="ltr" />
        </Field>
        <Field label={t.reorderLevel}>
          <TextInput type="number" min="0" step="0.01" value={threshold} onChange={(e) => setThreshold(e.target.value)} />
        </Field>
        <div className="flex items-end">
          <Button type="submit" disabled={mutation.busy}>{t.newStockItem}</Button>
        </div>
      </form>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          props.onApply();
        }}
        className={`mb-3 grid gap-2 sm:grid-cols-3 ${formPanel}`}
      >
        <p className="text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint sm:col-span-3">{t.filters}</p>
        <Field label={t.search}>
          <TextInput value={props.query} onChange={(e) => props.setQuery(e.target.value)} />
        </Field>
        <Field label={t.category}>
          <TextInput value={props.category} onChange={(e) => props.setCategory(e.target.value)} />
        </Field>
        <Field label={t.sortBy}>
          <Select value={props.sort} onChange={(e) => props.onSort(e.target.value)} aria-label={t.sortBy}>
            <option value="">{t.newest}</option>
            <option value="sku">{t.sku}</option>
            <option value="name">{t.itemName}</option>
          </Select>
        </Field>
        <div className="flex items-end gap-2">
          <label className="flex min-h-[44px] flex-1 items-center gap-2 text-sm">
            <input
              type="checkbox"
              checked={props.showInactive}
              onChange={(e) => props.onToggleInactive(e.target.checked)}
              className="h-5 w-5"
            />
            {t.showInactive}
          </label>
          <Button type="submit">{t.search}</Button>
        </div>
      </form>
      {editing ? (
        <form onSubmit={saveEdit} className={`mb-3 grid gap-2 md:grid-cols-3 ${formPanel}`}>
          <p className="text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint md:col-span-3">{t.edit}</p>
          <Field label={t.itemName}>
            <TextInput value={editing.name} onChange={(e) => setEditing({ ...editing, name: e.target.value })} maxLength={200} />
          </Field>
          <Field label={t.category}>
            <TextInput value={editing.category} onChange={(e) => setEditing({ ...editing, category: e.target.value })} maxLength={100} />
          </Field>
          <Field label={t.manufacturer}>
            <TextInput value={editing.manufacturer ?? ''} onChange={(e) => setEditing({ ...editing, manufacturer: e.target.value })} maxLength={100} />
          </Field>
          <Field label={t.manufacturerProductCode}>
            <TextInput value={editing.manufacturerProductCode ?? ''} onChange={(e) => setEditing({ ...editing, manufacturerProductCode: e.target.value })} maxLength={50} dir="ltr" />
          </Field>
          <Field label={t.reorderLevel}>
            <TextInput
              type="number"
              min="0"
              step="0.01"
              value={editing.reorderThreshold ?? ''}
              onChange={(e) =>
                setEditing({ ...editing, reorderThreshold: e.target.value === '' ? null : Number(e.target.value) })
              }
            />
          </Field>
          <div className="flex items-end gap-2">
            <Button type="submit" disabled={mutation.busy}>{t.save}</Button>
            <SecondaryButton onClick={() => setEditing(null)}>{t.cancel}</SecondaryButton>
          </div>
        </form>
      ) : null}
      {items.loading ? (
        <Skeleton lines={3} />
      ) : items.error ? (
        <ErrorBox error={items.error} onRetry={items.refresh} />
      ) : !items.data || items.data.items.length === 0 ? (
        <Empty>{t.noStockItems}</Empty>
      ) : (
        <>
          {/* Mobile: item cards with unit + status chips. */}
          <ul className="flex flex-col gap-2 md:hidden">
            {items.data.items.map((item) => (
              <li
                key={item.itemId}
                className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)]"
              >
                <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${item.isActive ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
                <div className="ps-1.5">
                  <div className="flex items-start justify-between gap-2">
                    <span className="min-w-0">
                      <span className="tnum block truncate font-semibold" dir="ltr">{item.sku}</span>
                      <span className="block truncate st-mute">{item.name}</span>
                    </span>
                    <span className="flex shrink-0 items-center gap-1.5">
                      <UnitChip unit={item.unit} />
                      <Pill tone={item.isActive ? 'ok' : 'mute'}>{item.isActive ? t.connected : t.retired}</Pill>
                    </span>
                  </div>
                  <p className="mt-1.5 flex flex-wrap gap-x-2 gap-y-1 text-xs st-faint">
                    <span>{item.category === 'General' ? t.general : item.category}</span>
                    {item.manufacturer?.trim() ? <span>{item.manufacturer}</span> : null}
                    {item.manufacturerProductCode?.trim() ? <span className="tnum" dir="ltr">{item.manufacturerProductCode}</span> : null}
                    {item.reorderThreshold != null ? <span className="tnum">{t.reorderLevel}: {item.reorderThreshold}</span> : null}
                  </p>
                  <div className="mt-2 flex justify-end border-t border-[var(--border)] pt-2">{renderActions(item)}</div>
                </div>
                {expandedId === item.itemId ? (
                  <ItemDetailPanel
                    orgId={orgId ?? ''}
                    item={item}
                    balances={props.balances.filter((b) => b.itemId === item.itemId)}
                  />
                ) : null}
              </li>
            ))}
          </ul>
          {/* Desktop: catalog table with a sticky header and inline actions. */}
          <div tabIndex={0} className="table-scroll hidden md:block">
            <table className="w-full text-sm">
              <thead>
                <tr>
                  <th className="px-3 py-2.5 text-start">{t.stockItems}</th>
                  <th className="px-3 py-2.5 text-start">{t.unit}</th>
                  <th className="px-3 py-2.5 text-start">{t.category}</th>
                  <th className="px-3 py-2.5 text-end">{t.reorderLevel}</th>
                  <th className="px-3 py-2.5 text-start">{t.status}</th>
                  <th className="px-3 py-2.5 text-end">{t.icActions}</th>
                </tr>
              </thead>
              <tbody>
                {items.data.items.map((item) => (
                  <Fragment key={item.itemId}>
                    <tr>
                      <td className="px-3 py-2.5">
                        <span className="flex items-center gap-2">
                          <span aria-hidden className={`h-8 w-1 shrink-0 rounded-[var(--r-pill)] ${item.isActive ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]'}`} />
                          <span className="min-w-0">
                            <span className="tnum block font-semibold" dir="ltr">{item.sku}</span>
                            <span className="block truncate text-xs st-faint">{item.name}</span>
                            {item.manufacturer?.trim() || item.manufacturerProductCode?.trim() ? (
                              <span className="tnum block truncate text-xs st-faint">
                                {[item.manufacturer, item.manufacturerProductCode].filter(Boolean).join(' · ')}
                              </span>
                            ) : null}
                          </span>
                        </span>
                      </td>
                      <td className="px-3 py-2.5"><UnitChip unit={item.unit} /></td>
                      <td className="px-3 py-2.5 text-xs">{item.category === 'General' ? t.general : item.category}</td>
                      <td className="tnum px-3 py-2.5 text-end">{item.reorderThreshold ?? '—'}</td>
                      <td className="px-3 py-2.5">
                        <Pill tone={item.isActive ? 'ok' : 'mute'}>{item.isActive ? t.connected : t.retired}</Pill>
                      </td>
                      <td className="px-3 py-2.5">{renderActions(item)}</td>
                    </tr>
                    {expandedId === item.itemId ? (
                      <tr>
                        <td colSpan={6} className="bg-[var(--surface-tint)] px-3 pb-3">
                          <ItemDetailPanel
                            orgId={orgId ?? ''}
                            item={item}
                            balances={props.balances.filter((b) => b.itemId === item.itemId)}
                          />
                        </td>
                      </tr>
                    ) : null}
                  </Fragment>
                ))}
              </tbody>
            </table>
          </div>
          <ListPager page={props.page} total={items.data.total} pageSize={25} onPage={props.onPage} />
        </>
      )}
      {deactivateTarget ? (
        <ConfirmDialog
          title={t.deactivate}
          body={<span className="tnum">{deactivateTarget.sku} · {deactivateTarget.name}</span>}
          confirmLabel={t.deactivate}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() =>
            void mutation.run(
              () => api(`/inventory/items/${deactivateTarget.itemId}/deactivate`, { method: 'POST' }),
              onChanged,
            ).then((ok) => {
              if (ok) setDeactivateTarget(null);
            })
          }
          onCancel={() => setDeactivateTarget(null)}
        />
      ) : null}
      {reactivateTarget ? (
        <ConfirmDialog
          title={t.reactivate}
          body={<span className="tnum">{reactivateTarget.sku} · {reactivateTarget.name}</span>}
          confirmLabel={t.reactivate}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() =>
            void mutation.run(
              () => api(`/inventory/items/${reactivateTarget.itemId}/reactivate`, { method: 'POST' }),
              onChanged,
            ).then((ok) => {
              if (ok) setReactivateTarget(null);
            })
          }
          onCancel={() => setReactivateTarget(null)}
        />
      ) : null}
    </Section>
  );
}

function LocationSection(props: {
  locations: ReturnType<typeof useApi<StockLocation[]>>;
  onChanged: () => void;
}) {
  const { t } = useLang();
  const { orgId } = useParams();
  const mutation = useMutation();
  const [name, setName] = useState('');

  return (
    <Section title={t.locations} hint={t.locationsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form
        className={`mb-3 flex max-w-lg items-end gap-2 ${formPanel}`}
        onSubmit={(e) => {
          e.preventDefault();
          if (!name.trim() || mutation.busy) return;
          void mutation.run(
            () =>
              api(`/orgs/${orgId}/inventory/locations`, {
                method: 'POST',
                body: JSON.stringify({ name: name.trim() }),
              }).then((ok) => {
                if (ok) setName('');
              }),
            props.onChanged,
          );
        }}
      >
        <div className="min-w-0 flex-1">
          <Field label={t.newLocation}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={100} />
          </Field>
        </div>
        <Button type="submit" disabled={mutation.busy || !name.trim()}>{t.create}</Button>
      </form>
      {props.locations.loading ? (
        <Skeleton lines={2} />
      ) : props.locations.error ? (
        <ErrorBox error={props.locations.error} onRetry={props.locations.refresh} />
      ) : !props.locations.data || props.locations.data.length === 0 ? (
        <Empty>{t.noLocations}</Empty>
      ) : (
        <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {props.locations.data.map((location) => (
            <li
              key={location.locationId}
              className="flex items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)]"
            >
              <span className="flex min-w-0 items-center gap-2.5">
                <span
                  aria-hidden
                  className="flex h-9 w-9 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-sm font-bold text-[var(--accent-ink)]"
                >
                  {location.name.slice(0, 1).toUpperCase()}
                </span>
                <span className="min-w-0">
                  <span className="block truncate font-medium">{location.name}</span>
                  <span className="tnum block text-[0.6875rem] st-faint" dir="ltr">{location.locationId.slice(0, 8)}</span>
                </span>
              </span>
              <Pill tone={location.isActive ? 'ok' : 'mute'}>{location.isActive ? t.connected : t.retired}</Pill>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

/** Current unit of an action's selected item, kept next to its own block. */
function SelectedUnit({ unit }: { unit?: string }) {
  const { t } = useLang();
  if (!unit) return null;
  return (
    <div className="mb-2 flex flex-wrap items-center justify-end gap-2">
      <span className="flex items-center gap-1.5 text-xs st-faint">
        {t.unit} <UnitChip unit={unit} />
      </span>
    </div>
  );
}

// One draft per ledger action: a quantity typed for a receipt is never posted
// by Adjust or Transfer, and every button submits exactly the item, location
// and quantity rendered in its own block.
interface ReceiptDraft {
  itemId: string;
  locationId: string;
  qty: string;
  lot: string;
  expiry: string;
  cost: string;
  currency: string;
  reference: string;
}
interface OpeningDraft {
  itemId: string;
  locationId: string;
  qty: string;
}
interface AdjustDraft {
  itemId: string;
  locationId: string;
  qty: string;
  reason: string;
}
interface TransferDraft {
  itemId: string;
  fromLocationId: string;
  toLocationId: string;
  qty: string;
  lot: string;
}
type LedgerAction = 'receive' | 'opening' | 'adjust' | 'transfer';

const EMPTY_RECEIPT: ReceiptDraft = {
  itemId: '', locationId: '', qty: '', lot: '', expiry: '', cost: '', currency: 'USD', reference: '',
};
const EMPTY_OPENING: OpeningDraft = { itemId: '', locationId: '', qty: '' };
const EMPTY_ADJUST: AdjustDraft = { itemId: '', locationId: '', qty: '', reason: '' };
const EMPTY_TRANSFER: TransferDraft = { itemId: '', fromLocationId: '', toLocationId: '', qty: '', lot: '' };

function StockActionSection(props: {
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
  locations: ReturnType<typeof useApi<StockLocation[]>>;
  onChanged: () => void;
}) {
  const { t } = useLang();
  const { orgId } = useParams();
  const { items, locations } = props;
  const receiveMutation = useMutation();
  const openingMutation = useMutation();
  const adjustMutation = useMutation();
  const transferMutation = useMutation();
  const [receipt, setReceipt] = useState<ReceiptDraft>(EMPTY_RECEIPT);
  const [opening, setOpening] = useState<OpeningDraft>(EMPTY_OPENING);
  const [adjust, setAdjust] = useState<AdjustDraft>(EMPTY_ADJUST);
  const [transfer, setTransfer] = useState<TransferDraft>(EMPTY_TRANSFER);

  // Retry-safe idempotency: one key per attempt is held until the server
  // answers. Retrying the same payload replays that key (a dropped response is
  // deduped server-side); editing the payload mints a fresh key for a new intent.
  const pendingKeys = useRef<Partial<Record<LedgerAction, { signature: string; opKey: string }>>>({});

  async function submit(
    action: LedgerAction,
    mutation: ReturnType<typeof useMutation>,
    path: string,
    payload: Record<string, unknown>,
    reset: () => void,
  ) {
    if (mutation.busy) return;
    const signature = JSON.stringify(payload);
    const pending = pendingKeys.current[action];
    const opKey = pending && pending.signature === signature ? pending.opKey : uuid();
    pendingKeys.current[action] = { signature, opKey };
    const ok = await mutation.run(
      () => api(path, { method: 'POST', body: JSON.stringify({ ...payload, opKey }) }),
      props.onChanged,
    );
    if (ok) {
      delete pendingKeys.current[action];
      reset();
    }
  }

  const unitOf = (id: string) => items.data?.items.find((i) => i.itemId === id)?.unit;
  const nameOf = (id: string) => locations.data?.find((l) => l.locationId === id)?.name;

  // Field-level validation state (no dialog round-trip for obvious mistakes).
  const receiptQtyInvalid = receipt.qty.trim() !== '' && !(Number(receipt.qty) > 0);
  const openingQtyInvalid = opening.qty.trim() !== '' && !(Number(opening.qty) > 0);
  // Adjustments are signed corrections: the API accepts any non-zero value.
  const adjustQtyInvalid = adjust.qty.trim() !== '' && (!Number.isFinite(Number(adjust.qty)) || Number(adjust.qty) === 0);
  const adjustReasonInvalid = adjust.reason.trim() !== '' && adjust.reason.trim().length < 3;
  const transferQtyInvalid = transfer.qty.trim() !== '' && !(Number(transfer.qty) > 0);

  const receiptReady = receipt.itemId !== '' && receipt.locationId !== '' && Number(receipt.qty) > 0;
  const openingReady = opening.itemId !== '' && opening.locationId !== '' && Number(opening.qty) > 0;
  const adjustReady =
    adjust.itemId !== '' && adjust.locationId !== '' && Number.isFinite(Number(adjust.qty))
    && Number(adjust.qty) !== 0 && adjust.reason.trim().length >= 3;
  const transferReady =
    transfer.itemId !== '' &&
    transfer.fromLocationId !== '' &&
    transfer.toLocationId !== '' &&
    Number(transfer.qty) > 0 &&
    transfer.fromLocationId !== transfer.toLocationId;

  function submitReceipt() {
    void submit('receive', receiveMutation, `/orgs/${orgId}/inventory/receipts`, {
      itemId: receipt.itemId,
      locationId: receipt.locationId,
      quantity: Number(receipt.qty),
      unit: null,
      lot: receipt.lot.trim() || null,
      expiryDate: receipt.expiry || null,
      unitCost: receipt.cost === '' ? null : Number(receipt.cost),
      currency: receipt.cost === '' ? null : receipt.currency.trim().toUpperCase() || 'USD',
      reference: receipt.reference.trim() || null,
    }, () => setReceipt((prev) => ({ ...prev, qty: '', lot: '', expiry: '', cost: '', reference: '' })));
  }

  function submitOpening() {
    void submit('opening', openingMutation, `/orgs/${orgId}/inventory/opening`, {
      itemId: opening.itemId,
      locationId: opening.locationId,
      quantity: Number(opening.qty),
    }, () => setOpening((prev) => ({ ...prev, qty: '' })));
  }

  function submitAdjust() {
    void submit('adjust', adjustMutation, `/orgs/${orgId}/inventory/adjustments`, {
      itemId: adjust.itemId,
      locationId: adjust.locationId,
      quantity: Number(adjust.qty),
      reason: adjust.reason.trim(),
    }, () => setAdjust((prev) => ({ ...prev, qty: '', reason: '' })));
  }

  function submitTransfer() {
    void submit('transfer', transferMutation, `/orgs/${orgId}/inventory/transfers`, {
      itemId: transfer.itemId,
      fromLocationId: transfer.fromLocationId,
      toLocationId: transfer.toLocationId,
      quantity: Number(transfer.qty),
      lot: transfer.lot.trim() || null,
    }, () => setTransfer((prev) => ({ ...prev, qty: '', toLocationId: '', lot: '' })));
  }

  return (
    <>
      <Section title={t.receiveStock} hint={t.receiveStockHint}>
        {receiveMutation.error ? <div className="mb-2"><ErrorBox error={receiveMutation.error} /></div> : null}
        <SelectedUnit unit={unitOf(receipt.itemId)} />
        <div className={`grid gap-2 md:grid-cols-3 ${formPanel}`}>
          <StockItemPicker
            label={t.stockItems}
            value={receipt.itemId}
            onChange={(next) => setReceipt((prev) => ({ ...prev, itemId: next }))}
            items={items}
          />
          <Field label={t.locations}>
            <Select
              value={receipt.locationId}
              onChange={(e) => setReceipt((prev) => ({ ...prev, locationId: e.target.value }))}
              aria-label={t.locations}
            >
              <option value="">{t.selectLocation}</option>
              {(locations.data ?? []).map((l) => (
                <option key={l.locationId} value={l.locationId}>{l.name}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.quantity}>
            <TextInput
              type="number"
              min="0.01"
              step="0.01"
              value={receipt.qty}
              onChange={(e) => setReceipt((prev) => ({ ...prev, qty: e.target.value }))}
              placeholder="0.00"
              inputMode="decimal"
              aria-invalid={receiptQtyInvalid || undefined}
              aria-describedby={receiptQtyInvalid ? 'receive-qty-err' : undefined}
              className={`tnum ${receiptQtyInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}`}
            />
            {receiptQtyInvalid ? (
              <span id="receive-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                <span className="tnum">{t.quantity} ≤ 0</span>
              </span>
            ) : null}
          </Field>
          <Field label={t.lot}>
            <TextInput
              value={receipt.lot}
              onChange={(e) => setReceipt((prev) => ({ ...prev, lot: e.target.value }))}
              maxLength={50}
            />
          </Field>
          <Field label={t.expiryDate}>
            <DateInput
              
              value={receipt.expiry}
              onChange={(e) => setReceipt((prev) => ({ ...prev, expiry: e.target.value }))}
              dir="ltr"
              className="tnum"
            />
          </Field>
          <Field label={t.unitCost}>
            <TextInput
              type="number"
              min="0"
              step="0.01"
              value={receipt.cost}
              onChange={(e) => setReceipt((prev) => ({ ...prev, cost: e.target.value }))}
              placeholder="0.00"
            />
          </Field>
          <Field label={t.currency}>
            <TextInput
              value={receipt.currency}
              onChange={(e) => setReceipt((prev) => ({ ...prev, currency: e.target.value.toUpperCase() }))}
              maxLength={3}
              dir="ltr"
            />
          </Field>
          <Field label={t.paymentReference}>
            <TextInput
              value={receipt.reference}
              onChange={(e) => setReceipt((prev) => ({ ...prev, reference: e.target.value }))}
              maxLength={100}
            />
          </Field>
        </div>
        <div className="mt-2 flex flex-wrap gap-2 border-t border-[var(--border)] pt-2">
          <Button disabled={receiveMutation.busy || !receiptReady} onClick={submitReceipt}>
            {t.receiveStock}
          </Button>
        </div>
      </Section>

      <Section title={t.openingBalance}>
        {openingMutation.error ? <div className="mb-2"><ErrorBox error={openingMutation.error} /></div> : null}
        <SelectedUnit unit={unitOf(opening.itemId)} />
        <div className={`grid gap-2 md:grid-cols-3 ${formPanel}`}>
          <StockItemPicker
            label={t.stockItems}
            value={opening.itemId}
            onChange={(next) => setOpening((prev) => ({ ...prev, itemId: next }))}
            items={items}
          />
          <Field label={t.locations}>
            <Select
              value={opening.locationId}
              onChange={(e) => setOpening((prev) => ({ ...prev, locationId: e.target.value }))}
              aria-label={t.locations}
            >
              <option value="">{t.selectLocation}</option>
              {(locations.data ?? []).map((l) => (
                <option key={l.locationId} value={l.locationId}>{l.name}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.quantity}>
            <TextInput
              type="number"
              min="0.01"
              step="0.01"
              value={opening.qty}
              onChange={(e) => setOpening((prev) => ({ ...prev, qty: e.target.value }))}
              placeholder="0.00"
              inputMode="decimal"
              aria-invalid={openingQtyInvalid || undefined}
              aria-describedby={openingQtyInvalid ? 'opening-qty-err' : undefined}
              className={`tnum ${openingQtyInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}`}
            />
            {openingQtyInvalid ? (
              <span id="opening-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                <span className="tnum">{t.quantity} ≤ 0</span>
              </span>
            ) : null}
          </Field>
        </div>
        <div className="mt-2 flex flex-wrap gap-2 border-t border-[var(--border)] pt-2">
          <Button disabled={openingMutation.busy || !openingReady} onClick={submitOpening}>
            {t.openingBalance}
          </Button>
        </div>
      </Section>

      <Section title={t.adjustStock} hint={t.adjustStockHint}>
        {adjustMutation.error ? <div className="mb-2"><ErrorBox error={adjustMutation.error} /></div> : null}
        <SelectedUnit unit={unitOf(adjust.itemId)} />
        <div className={`grid gap-2 sm:grid-cols-2 lg:grid-cols-3 ${formPanel}`}>
          <StockItemPicker
            label={t.stockItems}
            value={adjust.itemId}
            onChange={(next) => setAdjust((prev) => ({ ...prev, itemId: next }))}
            items={items}
          />
          <Field label={t.locations}>
            <Select
              value={adjust.locationId}
              onChange={(e) => setAdjust((prev) => ({ ...prev, locationId: e.target.value }))}
              aria-label={t.locations}
            >
              <option value="">{t.selectLocation}</option>
              {(locations.data ?? []).map((l) => (
                <option key={l.locationId} value={l.locationId}>{l.name}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.quantity}>
            <TextInput
              type="number"
              step="0.01"
              value={adjust.qty}
              onChange={(e) => setAdjust((prev) => ({ ...prev, qty: e.target.value }))}
              placeholder="0.00"
              inputMode="decimal"
              aria-invalid={adjustQtyInvalid || undefined}
              aria-describedby={adjustQtyInvalid ? 'adjust-qty-err' : undefined}
              className={`tnum ${adjustQtyInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}`}
            />
            {adjustQtyInvalid ? (
              <span id="adjust-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                <span className="tnum">{t.quantity} ≠ 0</span>
              </span>
            ) : null}
          </Field>
          <div className="sm:col-span-2 lg:col-span-3">
            <Field label={t.reason}>
              <TextInput
                value={adjust.reason}
                onChange={(e) => setAdjust((prev) => ({ ...prev, reason: e.target.value }))}
                maxLength={1000}
                placeholder={t.reason}
                aria-invalid={adjustReasonInvalid || undefined}
                aria-describedby={adjustReasonInvalid ? 'adjust-reason-err' : undefined}
                className={adjustReasonInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}
              />
              {adjustReasonInvalid ? (
                <span id="adjust-reason-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                  {t.reasonTooShort}
                </span>
              ) : null}
            </Field>
          </div>
        </div>
        <div className="mt-2 flex flex-wrap gap-2 border-t border-[var(--border)] pt-2">
          <Button disabled={adjustMutation.busy || !adjustReady} onClick={submitAdjust}>
            {t.adjustStock}
          </Button>
        </div>

        {/* Transfer keeps its own item, source, destination and quantity: the
            Adjust fields above are never reused as a transfer source. */}
        <div className={`mt-4 ${formPanel}`} role="group" aria-labelledby="transfer-stock-heading">
          <p id="transfer-stock-heading" className="text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint">{t.transferStock}</p>
          {transferMutation.error ? <div className="mt-2"><ErrorBox error={transferMutation.error} /></div> : null}
          <SelectedUnit unit={unitOf(transfer.itemId)} />
          <div className="mt-2 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
            <StockItemPicker
              label={t.stockItems}
              value={transfer.itemId}
              onChange={(next) => setTransfer((prev) => ({ ...prev, itemId: next }))}
              items={items}
            />
            <Field label={t.wfFrom}>
              <Select
                value={transfer.fromLocationId}
                onChange={(e) => setTransfer((prev) => ({ ...prev, fromLocationId: e.target.value }))}
                aria-label={t.wfFrom}
              >
                <option value="">{t.selectLocation}</option>
                {(locations.data ?? []).map((l) => (
                  <option key={l.locationId} value={l.locationId}>{l.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.wfTo}>
              <Select
                value={transfer.toLocationId}
                onChange={(e) => setTransfer((prev) => ({ ...prev, toLocationId: e.target.value }))}
                aria-label={t.wfTo}
              >
                <option value="">{t.selectLocation}</option>
                {(locations.data ?? []).map((l) => (
                  <option key={l.locationId} value={l.locationId}>{l.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.quantity}>
              <TextInput
                type="number"
                min="0.01"
                step="0.01"
                value={transfer.qty}
                onChange={(e) => setTransfer((prev) => ({ ...prev, qty: e.target.value }))}
                placeholder="0.00"
                inputMode="decimal"
                aria-invalid={transferQtyInvalid || undefined}
                aria-describedby={transferQtyInvalid ? 'transfer-qty-err' : undefined}
                className={`tnum ${transferQtyInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}`}
              />
              {transferQtyInvalid ? (
                <span id="transfer-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
                  <span className="tnum">{t.quantity} ≤ 0</span>
                </span>
              ) : null}
            </Field>
            <Field label={t.lot}>
              <TextInput
                value={transfer.lot}
                onChange={(e) => setTransfer((prev) => ({ ...prev, lot: e.target.value }))}
                maxLength={50}
                className="tnum"
              />
            </Field>
            <p className="tnum flex min-w-0 flex-wrap items-center gap-1.5 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-2.5 py-2 text-xs sm:col-span-2 lg:col-span-4">
              <span className="font-semibold st-faint">{t.stockByLocation}</span>
              <span className="truncate font-semibold">{nameOf(transfer.fromLocationId) ?? '—'}</span>
              <span aria-hidden className="st-faint">→</span>
              <span className="truncate font-semibold">{nameOf(transfer.toLocationId) ?? '—'}</span>
            </p>
          </div>
          <div className="mt-2 flex flex-wrap gap-2 border-t border-[var(--border)] pt-2">
            <Button disabled={transferMutation.busy || !transferReady} onClick={submitTransfer}>
              {t.transferStock}
            </Button>
          </div>
        </div>
      </Section>
    </>
  );
}

function DirectConsumeSection({ orgId, items, locations, onChanged }: {
  orgId: string;
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
  locations: ReturnType<typeof useApi<StockLocation[]>>;
  onChanged: () => void;
}) {
  // Direct consume/waste without a reservation (breakage, ad-hoc use): the
  // backend routes exist but had no UI. Linked to an open task (required by
  // the server), idempotency-keyed per confirmation so a double-click or a
  // retry after a dropped response can never post twice.
  const { t } = useLang();
  const mutation = useMutation();
  const tasks = useApi<{ items: { taskId: string; title: string; status?: string }[]; total: number }>(
    `/orgs/${orgId}/tasks?page=1&pageSize=200`,
  );
  const activeTasks = (tasks.data?.items ?? []).filter(
    (task) => !task.status || ['Open', 'InProgress', 'Blocked'].includes(task.status),
  );
  const [itemId, setItemId] = useState('');
  const [locationId, setLocationId] = useState('');
  const [taskId, setTaskId] = useState('');
  const [lotId, setLotId] = useState('');
  const [qty, setQty] = useState('');
  const [reason, setReason] = useState('');
  const lots = useApi<{ items: { lotId: string; lotNumber: string }[]; total: number }>(
    itemId ? `/orgs/${orgId}/inventory-center/lots?itemId=${itemId}&status=Accepted&page=1&pageSize=100` : null,
  );

  const ready = itemId !== '' && locationId !== '' && taskId !== '' && Number(qty) > 0;
  const qtyInvalid = qty.trim() !== '' && !(Number(qty) > 0);
  const selectedUnit = items.data?.items.find((i) => i.itemId === itemId)?.unit;

  async function post(waste: boolean) {
    if (mutation.busy || !ready) return;
    const payload = {
      itemId,
      locationId,
      quantity: Number(qty),
      taskId,
      lotId: lotId || null,
      reason: reason.trim() || null,
      opKey: uuid(),
    };
    await mutation.run(
      () =>
        api(`/inventory/reservations/${waste ? 'waste-direct' : 'consume-direct'}`, {
          method: 'POST',
          body: JSON.stringify(payload),
        }).then(() => {
          setQty('');
          setReason('');
        }),
      onChanged,
    );
  }

  return (
    <Section title={t.directConsume} hint={t.directConsumeHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className={`grid gap-2.5 sm:grid-cols-2 lg:grid-cols-3 ${formPanel}`}>
        <StockItemPicker
          label={t.stockItems}
          value={itemId}
          onChange={(next) => { setItemId(next); setLotId(''); }}
          items={items}
          disabled={(items.data?.items.length ?? 0) === 0}
        />
        <Field label={t.locations}>
          <Select value={locationId} onChange={(e) => setLocationId(e.target.value)} aria-label={t.locations} disabled={(locations.data ?? []).length === 0}>
            <option value="">{t.selectLocation}</option>
            {(locations.data ?? []).map((l) => (
              <option key={l.locationId} value={l.locationId}>{l.name}</option>
            ))}
          </Select>
        </Field>
        <div>
          <SearchSelect
            label={t.task}
            value={taskId}
            onChange={setTaskId}
            placeholder={t.selectTask}
            emptyLabel={t.noResults}
            disabled={tasks.loading || activeTasks.length === 0}
            options={activeTasks.map((x) => ({ value: x.taskId, label: x.title }))}
          />
          <ListCapNote loaded={tasks.data?.items.length ?? 0} total={tasks.data?.total ?? 0} />
          {tasks.error ? (
            <div className="mt-1.5"><ErrorBox error={tasks.error} onRetry={tasks.refresh} /></div>
          ) : null}
        </div>
        {itemId ? (
          <div>
            <Field label={t.lot}>
              <Select value={lotId} onChange={(e) => setLotId(e.target.value)} aria-label={t.lot} disabled={lots.loading}>
                <option value="">—</option>
                {(lots.data?.items ?? []).map((lot) => (
                  <option key={lot.lotId} value={lot.lotId}>{lot.lotNumber}</option>
                ))}
              </Select>
            </Field>
            {lots.error ? <div className="mt-1"><ErrorBox error={lots.error} onRetry={lots.refresh} /></div> : null}
          </div>
        ) : null}
        <Field label={t.quantity}>
          <TextInput
            type="number"
            min="0"
            step="any"
            value={qty}
            onChange={(e) => setQty(e.target.value)}
            className={`tnum ${qtyInvalid ? 'border-[var(--err)] focus:border-[var(--err)] focus:ring-[var(--err-soft)]' : ''}`}
            dir="ltr"
            aria-invalid={qtyInvalid || undefined}
            aria-describedby={qtyInvalid ? 'direct-consume-qty-err' : 'direct-consume-unit'}
          />
          {qtyInvalid ? (
            <span id="direct-consume-qty-err" role="alert" className="mt-1 block text-xs text-[var(--err)]">
              <span className="tnum">{t.quantity} ≤ 0</span>
            </span>
          ) : null}
        </Field>
        <div className="sm:col-span-2">
          <Field label={t.reason}>
            <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} placeholder={t.wasteReasonHint} />
          </Field>
        </div>
      </div>
      {selectedUnit ? (
        <p id="direct-consume-unit" className="mt-1 flex items-center gap-1.5 text-xs st-faint">
          {t.unit} <UnitChip unit={selectedUnit} />
        </p>
      ) : null}
      <div className="mt-2.5 flex flex-wrap gap-2 border-t border-[var(--border)] pt-2.5">
        <Button type="button" disabled={mutation.busy || !ready} onClick={() => void post(false)}>
          {t.consume}
        </Button>
        <SecondaryButton type="button" disabled={mutation.busy || !ready} onClick={() => void post(true)}>
          {t.waste}
        </SecondaryButton>
      </div>
    </Section>
  );
}

function ReservationSection(props: {
  reservations: ReturnType<typeof useApi<{ items: Reservation[]; total: number }>>;
  resStatus: string;
  setResStatus: (v: string) => void;
  page: number;
  onPage: (next: number) => void;
  items: ReturnType<typeof useApi<{ items: StockItem[]; total: number }>>;
  locations: ReturnType<typeof useApi<StockLocation[]>>;
  onChanged: () => void;
}) {
  const { t } = useLang();
  const { orgId } = useParams();
  const mutation = useMutation();
  const { items, locations } = props;
  const [itemId, setItemId] = useState('');
  const [locationId, setLocationId] = useState('');
  const [qty, setQty] = useState('');
  const [lot, setLot] = useState('');
  const [expiry, setExpiry] = useState('');
  const [caseId, setCaseId] = useState('');
  const [taskId, setTaskId] = useState('');
  const [consumeQty, setConsumeQty] = useState<Record<string, string>>({});
  const [wasteReason, setWasteReason] = useState<Record<string, string>>({});
  const [releaseNote, setReleaseNote] = useState<Record<string, string>>({});
  const [openConsume, setOpenConsume] = useState<string | null>(null);

  const cases = useApi<{ items: CaseRow[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=100`,
  );
  const tasks = useApi<{ items: TaskRow[]; total: number }>(
    caseId ? `/cases/${caseId}/tasks?page=1&pageSize=100` : null,
  );

  async function reserve(event: FormEvent) {
    event.preventDefault();
    if (mutation.busy || !itemId || !locationId || !(Number(qty) > 0)) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/inventory/reservations`, {
          method: 'POST',
          body: JSON.stringify({
            itemId,
            locationId,
            quantity: Number(qty),
            caseId: caseId || null,
            taskId: taskId || null,
            opKey: uuid(),
            note: null,
            lot: lot.trim() || null,
            expiryDate: expiry || null,
          }),
        }).then(() => {
          setQty('');
          setTaskId('');
          setLot('');
          setExpiry('');
        }),
      props.onChanged,
    );
  }

  return (
    <Section title={t.reservations} hint={props.reservations.data ? `${props.reservations.data.total}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form onSubmit={reserve} className={`mb-3 grid gap-2 md:grid-cols-3 ${formPanel}`}>
        <p className="text-[0.6875rem] font-semibold uppercase tracking-[0.08em] st-faint md:col-span-3">{t.newReservation}</p>
        <StockItemPicker
          label={t.stockItems}
          value={itemId}
          onChange={setItemId}
          items={items}
        />
        <Field label={t.locations}>
          <Select value={locationId} onChange={(e) => setLocationId(e.target.value)} required aria-label={t.locations}>
            <option value="">{t.selectLocation}</option>
            {(locations.data ?? []).map((l) => (
              <option key={l.locationId} value={l.locationId}>{l.name}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.quantity}>
          <TextInput type="number" min="0.01" step="0.01" value={qty} onChange={(e) => setQty(e.target.value)} required />
        </Field>
        <Field label={t.lot}>
          <TextInput value={lot} onChange={(e) => setLot(e.target.value)} maxLength={50} dir="ltr" className="tnum" />
        </Field>
        <Field label={t.expiryDate}>
          <DateInput  value={expiry} onChange={(e) => setExpiry(e.target.value)} dir="ltr" className="tnum" />
        </Field>
        <Field label={t.cases}>
          <Select
            value={caseId}
            onChange={(e) => {
              setCaseId(e.target.value);
              setTaskId('');
            }}
            aria-label={t.cases}
          >
            <option value="">{t.anyCase}</option>
            {(cases.data?.items ?? []).map((c) => (
              <option key={c.caseId} value={c.caseId}>{c.caseNumber} · <StatusText code={c.status} /></option>
            ))}
          </Select>
        </Field>
        <Field label={t.tasks}>
          <Select value={taskId} onChange={(e) => setTaskId(e.target.value)} aria-label={t.tasks} disabled={!caseId}>
            <option value="">{t.anyTask}</option>
            {(tasks.data?.items ?? []).filter((task) => task.status !== 'Completed' && task.status !== 'Cancelled').map((task) => (
              <option key={task.taskId} value={task.taskId}>{task.title} · <StatusText code={task.status} /></option>
            ))}
          </Select>
        </Field>
        <div className="flex items-end">
          <Button type="submit" disabled={mutation.busy || !itemId || !locationId || !(Number(qty) > 0)}>{t.newReservation}</Button>
        </div>
      </form>
      <div className="mb-3 max-w-xs">
        <Field label={t.status}>
          <Select value={props.resStatus} onChange={(e) => props.setResStatus(e.target.value)}>
            <option value="">{t.allStatuses}</option>
            {['Active', 'Consumed', 'Released'].map((s) => (
              <option key={s} value={s}><StatusText code={s} /></option>
            ))}
          </Select>
        </Field>
      </div>
      {props.reservations.loading ? (
        <Skeleton lines={2} />
      ) : props.reservations.error ? (
        <ErrorBox error={props.reservations.error} onRetry={props.reservations.refresh} />
      ) : !props.reservations.data || props.reservations.data.items.length === 0 ? (
        <Empty>{t.noReservations}</Empty>
      ) : (
        <>
          <ul className="flex flex-col gap-2">
            {props.reservations.data.items.map((r) => (
            <li key={r.reservationId} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-sm shadow-[var(--shadow-1)]">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${r.status === 'Active' ? 'bg-[var(--accent)]' : r.status === 'Consumed' ? 'bg-[var(--ok)]' : 'bg-[var(--border-strong)]'}`}
              />
              <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                <span className="min-w-0 flex-1">
                  <span className="flex flex-wrap items-center gap-1.5">
                    <Link to={`/org/${orgId}/catalog/${r.itemId}`} className="tnum font-semibold underline-offset-4 hover:underline" dir="ltr">{r.itemSku}</Link>
                    <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-xs font-semibold">
                      {r.remainingQty}/{r.quantity}
                      <UnitChip unit={props.items.data?.items.find((i) => i.itemId === r.itemId)?.unit ?? ''} />
                    </span>
                  </span>
                  <span className="mt-1 flex flex-wrap items-center gap-1.5 text-xs st-faint">
                    <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5">
                      {r.locationName}
                    </span>
                    {r.caseNumber && r.caseId ? (
                      <Link to={`/org/${orgId}/cases/${r.caseId}`} className="font-semibold underline-offset-4 hover:underline">{r.caseNumber}</Link>
                    ) : r.caseNumber ? (
                      <span>{r.caseNumber}</span>
                    ) : null}
                    {r.lot ? (
                      <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5" dir="ltr">
                        {t.lot}: {r.lot}
                      </span>
                    ) : null}
                    {r.expiryDate ? (
                      <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5" dir="ltr">
                        {t.expiryDate}: {r.expiryDate}
                      </span>
                    ) : null}
                  </span>
                  <span className="mt-1.5 flex items-center gap-2">
                    <span aria-hidden className="h-1.5 min-w-0 flex-1 overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg)]">
                      <span
                        className={`block h-full rounded-[var(--r-pill)] ${r.status === 'Consumed' ? 'bg-[var(--ok)]' : 'bg-[var(--accent)]'}`}
                        style={{ width: `${r.quantity > 0 ? Math.max(0, Math.min(100, (r.remainingQty / r.quantity) * 100)) : 0}%` }}
                      />
                    </span>
                    <span className="tnum text-[0.6875rem] font-semibold st-faint">
                      {r.quantity > 0 ? Math.round(Math.max(0, Math.min(100, (r.remainingQty / r.quantity) * 100))) : 0}%
                    </span>
                  </span>
                </span>
                <Pill tone={r.status === 'Active' ? 'info' : r.status === 'Consumed' ? 'ok' : 'mute'}><StatusText code={r.status} /></Pill>
              </div>
              {r.status === 'Active' ? (
                <div className="mt-2">
                  {openConsume === r.reservationId ? (
                    <div className="grid gap-2 md:grid-cols-3">
                      <Field label={t.quantity}>
                        <TextInput
                          type="number"
                          min="0.01"
                          step="0.01"
                          value={consumeQty[r.reservationId] ?? ''}
                          onChange={(e) => setConsumeQty({ ...consumeQty, [r.reservationId]: e.target.value })}
                          aria-label={t.quantity}
                        />
                      </Field>
                      <Field label={t.reason}>
                        <TextInput
                          value={wasteReason[r.reservationId] ?? ''}
                          onChange={(e) => setWasteReason({ ...wasteReason, [r.reservationId]: e.target.value })}
                          maxLength={1000}
                          placeholder={t.wasteReasonHint}
                          aria-label={t.reason}
                        />
                      </Field>
                      <div className="flex flex-wrap items-end gap-1.5">
                        <Button
                          disabled={mutation.busy || !(Number(consumeQty[r.reservationId]) > 0)}
                          onClick={() =>
                            void mutation.run(
                              () =>
                                api(`/inventory/reservations/${r.reservationId}/consume`, {
                                  method: 'POST',
                                  body: JSON.stringify({
                                    quantity: Number(consumeQty[r.reservationId]),
                                    reason: null,
                                    opKey: uuid(),
                                  }),
                                }).then(() => {
                                  setOpenConsume(null);
                                  setConsumeQty({ ...consumeQty, [r.reservationId]: '' });
                                }),
                              props.onChanged,
                            )
                          }
                        >
                          {t.consume}
                        </Button>
                        <Button
                          disabled={
                            mutation.busy ||
                            !(Number(consumeQty[r.reservationId]) > 0) ||
                            (wasteReason[r.reservationId] ?? '').trim().length < 3
                          }
                          onClick={() =>
                            void mutation.run(
                              () =>
                                api(`/inventory/reservations/${r.reservationId}/waste`, {
                                  method: 'POST',
                                  body: JSON.stringify({
                                    quantity: Number(consumeQty[r.reservationId]),
                                    reason: (wasteReason[r.reservationId] ?? '').trim(),
                                    opKey: uuid(),
                                  }),
                                }).then(() => {
                                  setOpenConsume(null);
                                  setConsumeQty({ ...consumeQty, [r.reservationId]: '' });
                                  setWasteReason({ ...wasteReason, [r.reservationId]: '' });
                                }),
                              props.onChanged,
                            )
                          }
                        >
                          {t.waste}
                        </Button>
                        <SecondaryButton onClick={() => setOpenConsume(null)}>{t.cancel}</SecondaryButton>
                      </div>
                    </div>
                  ) : (
                    <div className="flex flex-wrap items-center gap-1.5">
                      <SecondaryButton disabled={mutation.busy} onClick={() => setOpenConsume(r.reservationId)}>
                        {t.consume} / {t.waste}
                      </SecondaryButton>
                      <Field label={t.reason}>
                        <TextInput
                          value={releaseNote[r.reservationId] ?? ''}
                          onChange={(e) => setReleaseNote({ ...releaseNote, [r.reservationId]: e.target.value })}
                          maxLength={1000}
                          aria-label={t.reason}
                        />
                      </Field>
                      <SecondaryButton
                        disabled={mutation.busy}
                        onClick={() =>
                          void mutation.run(
                            () =>
                              api(`/inventory/reservations/${r.reservationId}/release`, {
                                method: 'POST',
                                body: JSON.stringify({ reason: (releaseNote[r.reservationId] ?? '').trim() || null }),
                              }),
                            props.onChanged,
                          )
                        }
                      >
                        {t.releaseReservation}
                      </SecondaryButton>
                    </div>
                  )}
                </div>
              ) : null}
            </li>
          ))}
        </ul>
        <ListPager page={props.page} total={props.reservations.data.total} pageSize={25} onPage={props.onPage} />
        </>
      )}
    </Section>
  );
}

// Re-exported for the case workspace material history.
export function CaseMaterialsSection({ caseId }: { caseId: string }) {
  const { t } = useLang();
  const { orgId } = useParams();
  const list = useApi<{ items: Movement[]; total: number }>(
    `/orgs/${orgId}/inventory/movements?caseId=${caseId}&page=1&pageSize=50`,
  );
  return (
    <Section title={t.caseMaterials} hint={list.data ? `${list.data.total}` : undefined}>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.items.length === 0 ? (
        <Empty>{t.noMovements}</Empty>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {list.data.items.map((m) => (
            <li key={m.movementId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-xs shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="flex flex-wrap items-center gap-1.5">
                  <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 font-semibold text-[var(--accent-ink)]">
                    <StatusText code={m.type} />
                  </span>
                  <span className="tnum inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 font-semibold">
                    {m.quantity} <UnitChip unit={m.unit} />
                  </span>
                  <Link to={`/org/${orgId}/inventory`} className="tnum font-semibold underline-offset-4 hover:underline" dir="ltr">
                    {m.itemSku}
                  </Link>
                </span>
                <span className="flex flex-wrap items-center gap-1.5 text-[0.6875rem] st-faint">
                  {m.locationName ? (
                    <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5">
                      {m.locationName}
                    </span>
                  ) : null}
                  {m.reason ? <span className="truncate">{m.reason}</span> : null}
                </span>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
