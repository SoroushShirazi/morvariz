// Procurement: suppliers, purchase requests with approval, purchase orders with
// lines, and receipt matching (match-only: stock moves exclusively through the
// inventory receipt path, so double-counting is impossible). Every mutation
// refreshes its own list; consequential steps confirm first.

import { Fragment, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { ChevronDown, CircleAlert, Minus, Plus } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router';
import { ApiError, api } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import {
  Button,
  ConfirmDialog,
  Dialog,
  Empty,
  ErrorBox,
  Field,
  Page,
  Pager,
  Pill,
  ReasonDialog,
  SecondaryButton,
  Section,
  Select,
  Skeleton,
  StatusText,
  TableCaption,
  TextInput,
  parsePageSize,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { usePermissions } from '../auth/usePermissions';

/** A 403 from a procurement endpoint is a permission denial (missing
 *  procurement.* scope), never a generic fetch failure. Callers render the
 *  denied copy inside an Empty instead of an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

interface Supplier {
  supplierId: string;
  name: string;
  contactName?: string | null;
  email?: string | null;
  phone?: string | null;
  address?: string | null;
  isActive: boolean;
  code?: string | null;
  category?: string | null;
  approvalStatus?: string | null;
}

interface PurchaseRequest {
  requestId: string;
  itemId: string;
  itemSku: string;
  itemName: string;
  quantity: number;
  reason?: string | null;
  status: string;
  reviewNote?: string | null;
}

interface OrderLine {
  lineId: string;
  itemId: string;
  itemSku: string;
  itemName: string;
  quantityOrdered: number;
  quantityReceived: number;
  unitPrice?: number | null;
  currency?: string | null;
}

interface PurchaseOrder {
  orderId: string;
  orderNumber: string;
  supplierId: string;
  supplierName: string;
  requestId?: string | null;
  status: string;
  notes?: string | null;
  cancelReason?: string | null;
  lines: OrderLine[];
}

interface StockItem {
  itemId: string;
  sku: string;
  name: string;
  unit: string;
}

interface ReceiptMovement {
  movementId: string;
  quantity: number;
  reference?: string | null;
  createdAtUtc: string;
}

type View = 'suppliers' | 'requests' | 'orders' | 'supply';

export function ProcurementPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const view: View =
    params.get('view') === 'requests' ? 'requests'
      : params.get('view') === 'orders' ? 'orders'
        : params.get('view') === 'supply' ? 'supply' : 'suppliers';

  return (
    <Page title={t.procurement} eyebrow={t.navGroupProduction} description={t.procurementHint}>
      <div className="flex flex-col gap-4">
        <div className="flex flex-wrap gap-1.5" role="tablist" aria-label={t.procurement}>
          {(['suppliers', 'requests', 'orders', 'supply'] as const).map((v) => (
            <button
              key={v}
              type="button"
              role="tab"
              aria-selected={view === v}
              onClick={() => setParams(v === 'suppliers' ? {} : { view: v })}
              className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] border px-4 text-sm font-semibold ${
                view === v
                  ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                  : 'border-[var(--border)] text-[var(--ink-2)] hover:border-[var(--accent)]'
              }`}
            >
              {v === 'suppliers' ? t.suppliers : v === 'requests' ? t.purchaseRequests : v === 'orders' ? t.purchaseOrders : t.su_availability}
            </button>
          ))}
        </div>
        {view === 'suppliers' ? <SuppliersTab orgId={orgId ?? ''} /> : null}
        {view === 'requests' ? <RequestsTab orgId={orgId ?? ''} /> : null}
        {view === 'orders' ? <OrdersTab orgId={orgId ?? ''} /> : null}
        {view === 'supply' ? <SupplyTab orgId={orgId ?? ''} /> : null}
      </div>
    </Page>
  );
}

function SuppliersTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [params, setParams] = useSearchParams();
  const [q, setQ] = useState(() => params.get('supQ') ?? '');
  const appliedQ = params.get('supQ') ?? '';
  // Server-paged supplier directory: page/size live in the URL so a filtered
  // view is share-safe, and the total comes from the server — never "first 50".
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const size = parsePageSize(params.get('size'));
  const [name, setName] = useState('');
  const [contact, setContact] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [address, setAddress] = useState('');
  const [deactivate, setDeactivate] = useState<Supplier | null>(null);
  const [editor, setEditor] = useState<Supplier | null>(null);
  const [editName, setEditName] = useState('');
  const [editContact, setEditContact] = useState('');
  const [editEmail, setEditEmail] = useState('');
  const [editPhone, setEditPhone] = useState('');
  const [editAddress, setEditAddress] = useState('');
  const [openId, setOpenId] = useState<string | null>(null);
  const list = useApi<{ items: Supplier[]; total: number }>(
    `/orgs/${orgId}/suppliers?q=${encodeURIComponent(appliedQ)}&includeInactive=true&page=${page}&pageSize=${size}`,
  );
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));

  function commitPage(nextPage: number) {
    const next = new URLSearchParams(params);
    if (nextPage > 1) next.set('page', String(nextPage));
    else next.delete('page');
    setParams(next);
  }

  function commitSize(nextSize: number) {
    const next = new URLSearchParams(params);
    if (nextSize !== 25) next.set('size', String(nextSize));
    else next.delete('size');
    next.delete('page');
    setParams(next);
  }

  function openEditor(s: Supplier) {
    setEditor(s);
    setEditName(s.name);
    setEditContact(s.contactName ?? '');
    setEditEmail(s.email ?? '');
    setEditPhone(s.phone ?? '');
    setEditAddress(s.address ?? '');
  }

  async function saveEdit() {
    if (!editor || mutation.busy || !editName.trim()) return;
    await mutation.run(
      () =>
        api(`/suppliers/${editor.supplierId}`, {
          method: 'PUT',
          body: JSON.stringify({
            name: editName.trim(),
            contactName: editContact.trim() || null,
            email: editEmail.trim() || null,
            phone: editPhone.trim() || null,
            address: editAddress.trim() || null,
          }),
        }),
      list.refresh,
    ).then((ok) => {
      if (ok) setEditor(null);
    });
  }

  async function create(event: FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/suppliers`, {
          method: 'POST',
          body: JSON.stringify({
            name: name.trim(), contactName: contact.trim() || null,
            email: email.trim() || null, phone: phone.trim() || null,
            address: address.trim() || null,
          }),
        }).then(() => {
          setName(''); setContact(''); setEmail(''); setPhone(''); setAddress('');
        }),
      list.refresh,
    );
  }

  return (
    <div className="flex flex-col gap-4">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.newSupplier} hint={t.suppliers}>
        <form onSubmit={create} className="grid max-w-2xl gap-2.5 sm:grid-cols-2">
          <Field label={t.supplierName}>
            <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} />
          </Field>
          <Field label={t.contactName}>
            <TextInput value={contact} onChange={(e) => setContact(e.target.value)} maxLength={200} />
          </Field>
          <Field label={t.email}>
            <TextInput type="email" value={email} onChange={(e) => setEmail(e.target.value)} maxLength={200} dir="ltr" />
          </Field>
          <Field label={t.phone}>
            <TextInput value={phone} onChange={(e) => setPhone(e.target.value)} maxLength={50} dir="ltr" className="tnum" />
          </Field>
          <div className="sm:col-span-2">
            <Field label={t.address}>
              <TextInput value={address} onChange={(e) => setAddress(e.target.value)} maxLength={500} />
            </Field>
          </div>
          <div>
            <Button type="submit" disabled={mutation.busy}>{t.create}</Button>
          </div>
        </form>
      </Section>
      <Section title={t.suppliers} hint={list.data ? formatCount(list.data.total, lang) : '—'}>
        <form
          className="mb-3 flex max-w-lg flex-wrap items-end gap-2"
          onSubmit={(e) => {
            e.preventDefault();
            const next = new URLSearchParams(params);
            if (q.trim()) next.set('supQ', q.trim()); else next.delete('supQ');
            // A narrower filter invalidates the current offset.
            next.delete('page');
            setParams(next);
          }}
        >
          <div className="min-w-0 flex-1">
            <Field label={t.search}>
              <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={200} aria-label={t.search} />
            </Field>
          </div>
          <Button type="submit">{t.search}</Button>
          {appliedQ ? (
            <SecondaryButton
              type="button"
              onClick={() => {
                setQ('');
                const next = new URLSearchParams(params);
                next.delete('supQ');
                next.delete('page');
                setParams(next);
              }}
            >
              {t.resetFilters}
            </SecondaryButton>
          ) : null}
        </form>
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          isForbidden(list.error) ? (
            <Empty title={t.suppliers}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          )
        ) : !list.data || list.data.items.length === 0 ? (
          <Empty title={t.suppliers}>{t.noSuppliers}</Empty>
        ) : (
          <ul className="grid gap-2.5 sm:grid-cols-2 xl:grid-cols-3">
            {list.data.items.map((s) => {
              const open = openId === s.supplierId;
              const approval = s.approvalStatus;
              const approvalTone = approval === 'Approved' ? 'ok' : approval === 'Blocked' ? 'err' : 'mute';
              return (
                <li
                  key={s.supplierId}
                  className={`min-w-0 rounded-[var(--r-lg)] border bg-[var(--surface)] p-3.5 text-sm shadow-[var(--shadow-1)] transition-colors ${
                    open ? 'border-[var(--accent)]' : 'border-[var(--border)] hover:border-[var(--border-strong)]'
                  }`}
                >
                  <div className="flex items-start gap-2.5">
                    <span className="grid size-9 shrink-0 place-items-center rounded-full bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">
                      {initialsOf(s.name) || '—'}
                    </span>
                    <button
                      type="button"
                      onClick={() => setOpenId(open ? null : s.supplierId)}
                      aria-expanded={open}
                      className="flex min-h-[44px] min-w-0 flex-1 items-center text-start"
                    >
                      <span className="block truncate font-semibold">{s.name}</span>
                      <span className="block truncate text-xs st-faint">
                        {[s.contactName, s.email, s.phone].filter(Boolean).join(' · ') || '—'}
                      </span>
                    </button>
                    <ChevronDown
                      aria-hidden
                      className={`mt-1 size-4 shrink-0 st-faint transition-transform ${open ? 'rotate-180' : ''}`}
                    />
                  </div>

                  <div className="mt-2 flex flex-wrap items-center gap-1.5">
                    <Pill tone={s.isActive ? 'ok' : 'mute'}>{s.isActive ? t.connected : t.retired}</Pill>
                    {s.code ? <MetaChip>{s.code}</MetaChip> : null}
                    {s.category ? <MetaChip tone="info">{s.category}</MetaChip> : null}
                    {approval ? <MetaChip tone={approvalTone}><StatusText code={approval} /></MetaChip> : null}
                  </div>

                  <div className="mt-2.5 flex flex-wrap items-center justify-end gap-1.5 border-t border-[var(--border)] pt-2">
                    <button
                      type="button"
                      disabled={mutation.busy}
                      onClick={() => openEditor(s)}
                      className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 text-xs font-semibold transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] disabled:opacity-50 dark:hover:text-[var(--accent)]"
                    >
                      {t.edit}
                    </button>
                    {s.isActive ? (
                      <button
                        type="button"
                        disabled={mutation.busy}
                        onClick={() => setDeactivate(s)}
                        className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] px-2.5 text-xs font-semibold st-mute transition-colors hover:text-[var(--err)] disabled:opacity-50"
                      >
                        {t.deactivate}
                      </button>
                    ) : null}
                  </div>

                  {open ? <SupplierIntel supplierId={s.supplierId} /> : null}
                </li>
              );
            })}
          </ul>
        )}
        {list.data && (list.data.total > 0 || page > 1) ? (
          <Pager
            page={page}
            pages={pages}
            size={size}
            prevLabel={t.prevPage}
            nextLabel={t.nextPage}
            sizeLabel={t.pageSize}
            onPrev={() => commitPage(page - 1)}
            onNext={() => commitPage(page + 1)}
            onSizeChange={commitSize}
          />
        ) : null}
      </Section>
      {editor ? (
        <Dialog title={t.edit} onClose={() => setEditor(null)}>
          <div className="grid gap-2.5 sm:grid-cols-2">
            <Field label={t.supplierName}>
              <TextInput value={editName} onChange={(e) => setEditName(e.target.value)} maxLength={200} />
            </Field>
            <Field label={t.contactName}>
              <TextInput value={editContact} onChange={(e) => setEditContact(e.target.value)} maxLength={200} />
            </Field>
            <Field label={t.email}>
              <TextInput type="email" value={editEmail} onChange={(e) => setEditEmail(e.target.value)} maxLength={200} dir="ltr" />
            </Field>
            <Field label={t.phone}>
              <TextInput value={editPhone} onChange={(e) => setEditPhone(e.target.value)} maxLength={50} dir="ltr" className="tnum" />
            </Field>
            <div className="sm:col-span-2">
              <Field label={t.address}>
                <TextInput value={editAddress} onChange={(e) => setEditAddress(e.target.value)} maxLength={500} />
              </Field>
            </div>
          </div>
          <div className="mt-4 flex flex-wrap justify-end gap-2">
            <SecondaryButton type="button" disabled={mutation.busy} onClick={() => setEditor(null)}>
              {t.cancel}
            </SecondaryButton>
            <Button type="button" disabled={mutation.busy || !editName.trim()} onClick={saveEdit}>
              {t.save}
            </Button>
          </div>
        </Dialog>
      ) : null}
      {deactivate ? (
        <ConfirmDialog
          title={t.deactivate}
          body={<span>{deactivate.name}</span>}
          confirmLabel={t.deactivate}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() =>
            void mutation.run(
              () => api(`/suppliers/${deactivate.supplierId}/deactivate`, { method: 'POST' }),
              list.refresh,
            ).then((ok) => {
              if (ok) setDeactivate(null);
            })
          }
          onCancel={() => setDeactivate(null)}
        />
      ) : null}
    </div>
  );
}

function initialsOf(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('');
}

function MetaChip({ children, tone = 'mute' }: { children: ReactNode; tone?: 'mute' | 'ok' | 'warn' | 'err' | 'info' }) {
  const cls = tone === 'ok'
    ? 'border-[var(--ok)] bg-[var(--ok-soft)] text-[var(--ok)]'
    : tone === 'warn'
      ? 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--warn)]'
      : tone === 'err'
        ? 'border-[var(--err)] bg-[var(--err-soft)] text-[var(--err)]'
        : tone === 'info'
          ? 'border-[var(--info)] bg-[var(--info-soft)] text-[var(--info)]'
          : 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)]';
  return (
    <span className={`inline-flex max-w-full items-center gap-1 rounded-[var(--r-pill)] border px-2 py-0.5 text-[0.7rem] font-semibold ${cls}`}>
      {children}
    </span>
  );
}

/** Inline quantity editor: stepper buttons plus a numeric field whose invalid
 * state is visible (border + ring + message) before submit, never after. */
function QuantityEditor({ label, value, onChange, invalid }: {
  label: string;
  value: string;
  onChange: (next: string) => void;
  invalid: boolean;
}) {
  const { t } = useLang();
  const step = (delta: number) => {
    const current = Number(value);
    const base = Number.isFinite(current) ? current : 0;
    onChange(String(Math.max(0, base + delta)));
  };
  return (
    <div>
      <span className="mb-1.5 block text-[0.8125rem] font-semibold">{label}</span>
      <div className={`flex items-stretch overflow-hidden rounded-[var(--r-sm)] border bg-[var(--surface)] shadow-[var(--shadow-1)] ${
        invalid ? 'border-[var(--err)] ring-2 ring-[var(--err-soft)]' : 'border-[var(--border-strong)]'
      }`}>
        <button
          type="button"
          onClick={() => step(-1)}
          disabled={!Number(value)}
          aria-label={`${label} -1`}
          className="grid w-9 shrink-0 place-items-center border-e border-[var(--border)] st-mute transition-colors hover:bg-[var(--surface-tint)] disabled:opacity-40"
        >
          <Minus aria-hidden className="size-3.5" />
        </button>
        <input
          value={value}
          onChange={(e) => onChange(e.target.value)}
          inputMode="decimal"
          dir="ltr"
          placeholder="0"
          aria-label={label}
          aria-invalid={invalid}
          className="tnum min-h-[44px] min-w-0 flex-1 bg-transparent px-2 text-center text-sm font-semibold text-[var(--ink)] outline-none"
        />
        <button
          type="button"
          onClick={() => step(1)}
          aria-label={`${label} +1`}
          className="grid w-9 shrink-0 place-items-center border-s border-[var(--border)] st-mute transition-colors hover:bg-[var(--surface-tint)]"
        >
          <Plus aria-hidden className="size-3.5" />
        </button>
      </div>
      {invalid ? (
        <p className="mt-1 flex items-center gap-1 text-xs font-semibold text-[var(--err)]" role="alert">
          <CircleAlert aria-hidden className="size-3.5 shrink-0" />
          {t.errValidation}
        </p>
      ) : null}
    </div>
  );
}

interface IntelRecentOrder {
  orderId: string;
  orderNumber: string;
  status: string;
  createdAtUtc: string;
}

interface SupplierIntelData {
  supplierId: string;
  supplierName: string;
  asOfUtc: string;
  orders: { total: number; draft: number; sent: number; partiallyReceived: number; received: number; closed: number; cancelled: number };
  quantityOrdered: number;
  quantityReceived: number;
  spend: { currency: string; orderedValue: number; receivedValue: number }[];
  receiptCount: number;
  discrepancyCount: number;
  recentOrders: IntelRecentOrder[];
  warnings: { key: string; count: number }[];
  truncated: boolean;
}

// G30: expandable supplier insight — counted order/receipt facts, no scores.
function SupplierIntel({ supplierId }: { supplierId: string }) {
  const { t, lang } = useLang();
  const intel = useApi<SupplierIntelData>(`/suppliers/${supplierId}/intel`);

  const warningLabel = (key: string) =>
    key === 'receipt-discrepancies' ? t.intelWarnDiscrepancy
      : key === 'closed-short' ? t.intelWarnShort : key;

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      {intel.loading ? (
        <Skeleton lines={2} />
      ) : intel.error ? (
        <ErrorBox error={intel.error} onRetry={intel.refresh} />
      ) : !intel.data ? (
        <Empty title={t.supplierIntel}>{t.empty}</Empty>
      ) : (
        <>
          <p className="text-sm font-semibold">{t.supplierIntel}</p>
          <p className="mt-0.5 text-xs st-faint">{t.intelHint}</p>
          <div className="mb-2 mt-2 flex flex-wrap gap-1.5">
            <Pill tone="info">
              <span className="tnum">{t.intelOrders}: {formatCount(intel.data.orders.total, lang)}</span>
            </Pill>
            <Pill tone={intel.data.quantityReceived < intel.data.quantityOrdered ? 'warn' : 'ok'}>
              <span className="tnum">{t.intelFill}: {formatCount(intel.data.quantityReceived, lang)}/{formatCount(intel.data.quantityOrdered, lang)}</span>
            </Pill>
            {intel.data.spend.map((m) => (
              <Pill key={m.currency} tone="craft">
                <span className="tnum">{t.intelSpend}: <span dir="ltr">{formatCount(m.receivedValue, lang)}/{formatCount(m.orderedValue, lang)} {m.currency}</span></span>
              </Pill>
            ))}
            <Pill tone={intel.data.discrepancyCount > 0 ? 'warn' : 'mute'}>
              <span className="tnum">{t.intelReceipts}: {formatCount(intel.data.receiptCount, lang)} ({formatCount(intel.data.discrepancyCount, lang)})</span>
            </Pill>
            {intel.data.warnings.map((w) => (
              <Pill key={w.key} tone="warn">
                <span className="tnum">{warningLabel(w.key)}: {formatCount(w.count, lang)}</span>
              </Pill>
            ))}
          </div>
          {intel.data.recentOrders.length > 0 ? (
            <>
              <p className="mb-1 text-xs font-semibold">{t.intelRecent}</p>
              <ul className="flex flex-col gap-1">
                {intel.data.recentOrders.map((o) => (
                  <li key={o.orderId} className="tnum flex items-center justify-between gap-2 rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1.5 text-xs">
                    <span className="truncate font-medium">{o.orderNumber}</span>
                    <StatusText code={o.status} />
                  </li>
                ))}
              </ul>
            </>
          ) : null}
          {intel.data.truncated ? <p className="mt-1 text-xs st-faint">… (50+)</p> : null}
          <SupplierGovernance supplierId={supplierId} />
          <SupplierProducts supplierId={supplierId} />
          <SupplierPerformance supplierId={supplierId} />
          <SupplierReconciliation supplierId={supplierId} />
        </>
      )}
    </div>
  );
}

function SupplierGovernance({ supplierId }: { supplierId: string }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [code, setCode] = useState('');
  const [category, setCategory] = useState('');
  const [decision, setDecision] = useState('Approved');
  const [evidence, setEvidence] = useState('');

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <p className="mb-1 text-xs font-semibold">{t.su_approval}</p>
      <form
        className="grid gap-1.5 sm:grid-cols-2"
        onSubmit={(e) => {
          e.preventDefault();
          void mutation.run(() =>
            api(`/suppliers/${supplierId}/identity`, {
              method: 'POST',
              body: JSON.stringify({ code: code.trim() || null, category: category || null }),
            }).then(() => {
              setCode('');
              setCategory('');
            }));
        }}
      >
        <Field label={t.su_code}>
          <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={32} dir="ltr" className="tnum" />
        </Field>
        <Field label={t.su_category}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)} aria-label={t.su_category}>
            <option value="">—</option>
            {['Manufacturer', 'Distributor', 'Reseller', 'Service', 'Logistics'].map((c) => (
              <option key={c} value={c}>{c}</option>
            ))}
          </Select>
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={mutation.busy}>{t.su_saveIdentity}</Button>
        </div>
      </form>
      <form
        className="mt-1.5 grid gap-1.5 sm:grid-cols-3"
        onSubmit={(e) => {
          e.preventDefault();
          void mutation.run(() =>
            api(`/suppliers/${supplierId}/approval`, {
              method: 'POST',
              body: JSON.stringify({ decision, evidence: evidence.trim() || null, scope: null }),
            }).then(() => setEvidence('')));
        }}
      >
        <Field label={t.su_approval}>
          <Select value={decision} onChange={(e) => setDecision(e.target.value)} aria-label={t.su_approval}>
            {['Unreviewed', 'Approved', 'Blocked'].map((d) => (
              <option key={d} value={d}>{d}</option>
            ))}
          </Select>
        </Field>
        <div className="sm:col-span-2">
          <Field label={t.su_evidence}>
            <TextInput value={evidence} onChange={(e) => setEvidence(e.target.value)} maxLength={1000} />
          </Field>
        </div>
        <div className="sm:col-span-3">
          <SecondaryButton type="submit" disabled={mutation.busy}>{t.su_decide}</SecondaryButton>
        </div>
      </form>
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
    </div>
  );
}

function SupplierProducts({ supplierId }: { supplierId: string }) {
  const { t } = useLang();
  const list = useApi<{ supplierProductId: string; supplierCode: string; itemSku?: string | null; isActive: boolean }[]>(`/suppliers/${supplierId}/products`);
  const mutation = useMutation();
  const [code, setCode] = useState('');
  const [itemId, setItemId] = useState('');

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <p className="mb-1 text-xs font-semibold">{t.su_products}</p>
      {list.loading ? <Skeleton lines={1} /> : list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : !list.data || list.data.length === 0 ? <Empty title={t.su_products}>{t.su_noProducts}</Empty> : (
        <ul className="mb-1.5 flex flex-col gap-1">
          {list.data.map((p) => (
            <li key={p.supplierProductId} className="tnum rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1 text-xs">
              <span className="font-semibold">{p.supplierCode}</span>{p.itemSku ? ` → ${p.itemSku}` : ''}
            </li>
          ))}
        </ul>
      )}
      <form
        className="grid gap-1.5 sm:grid-cols-[1fr_1fr_auto] sm:items-end"
        onSubmit={(e) => {
          e.preventDefault();
          void mutation.run(() =>
            api(`/suppliers/${supplierId}/products`, {
              method: 'POST',
              body: JSON.stringify({ supplierCode: code.trim(), itemId: itemId.trim() || null, manufacturerId: null, description: null, orderingUnit: null }),
            }).then(() => {
              setCode('');
              setItemId('');
            }), list.refresh);
        }}
      >
        <Field label={t.su_supplierCode}>
          <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={100} dir="ltr" className="tnum" />
        </Field>
        <Field label={t.ex_itemId}>
          <TextInput value={itemId} onChange={(e) => setItemId(e.target.value)} maxLength={64} dir="ltr" className="tnum" />
        </Field>
        <div><SecondaryButton type="submit" disabled={mutation.busy || !code.trim()}>{t.su_mapProduct}</SecondaryButton></div>
      </form>
    </div>
  );
}

function SupplierPerformance({ supplierId }: { supplierId: string }) {
  const { t } = useLang();
  const perf = useApi<{ key: string; label: string; value: string; unit: string; basis: string }[]>(`/suppliers/${supplierId}/performance`);
  if (perf.loading) return <div className="mt-2 border-t border-[var(--border)] pt-2"><Skeleton lines={2} /></div>;
  if (perf.error) return <div className="mt-2 border-t border-[var(--border)] pt-2"><ErrorBox error={perf.error} onRetry={perf.refresh} /></div>;
  if (!perf.data || perf.data.length === 0) return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <Empty title={t.su_performance}>{t.empty}</Empty>
    </div>
  );
  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <p className="mb-1 text-xs font-semibold">{t.su_performance}</p>
      <ul className="flex flex-col gap-1">
        {perf.data.map((m) => (
          <li key={m.key} className="tnum rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1 text-xs">
            <span className="font-medium">{m.label}</span>: {m.value} {m.unit}
            <span className="block st-faint">{m.basis}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

function SupplierReconciliation({ supplierId }: { supplierId: string }) {
  const { t } = useLang();
  const rec = useApi<{ orderId: string; orderNumber: string; ordered: number; received: number; unitPrice?: number | null; currency?: string | null }[]>(`/suppliers/${supplierId}/reconciliation`);
  if (rec.loading) return <div className="mt-2 border-t border-[var(--border)] pt-2"><Skeleton lines={2} /></div>;
  if (rec.error) return <div className="mt-2 border-t border-[var(--border)] pt-2"><ErrorBox error={rec.error} onRetry={rec.refresh} /></div>;
  if (!rec.data || rec.data.length === 0) return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <Empty title={t.su_reconciliation}>{t.empty}</Empty>
    </div>
  );
  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <p className="mb-1 text-xs font-semibold">{t.su_reconciliation}</p>
      <ul className="flex flex-col gap-1">
        {rec.data.slice(0, 10).map((r, i) => (
          <li key={`${r.orderId}-${i}`} className="tnum rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1 text-xs">
            {r.orderNumber}: {r.received}/{r.ordered}{r.unitPrice != null ? ` · ${r.unitPrice} ${r.currency ?? ''}` : ''}
          </li>
        ))}
      </ul>
    </div>
  );
}

function SupplyTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const permissions = usePermissions(orgId);
  const can = permissions.can;
  const avail = useApi<{ itemId: string; sku: string; onHand: number; reserved: number; availableNet: number; openRequestQty: number; outstandingOrderQty: number; batchCount: number; expiringBatches: number; note: string }[]>(`/orgs/${orgId}/material-availability`);
  const risk = useApi<{ key: string; label: string; basis: string; count: number }[]>(`/orgs/${orgId}/supply-risk`);
  const mutation = useMutation();
  const [orderId, setOrderId] = useState('');
  const [lineId, setLineId] = useState('');
  const [locationId, setLocationId] = useState('');
  const [qty, setQty] = useState('');
  const [lot, setLot] = useState('');
  const qtyInvalid = qty.trim() !== '' && !(Number(qty) > 0);
  const orders = useApi<{ items: PurchaseOrder[]; total: number }>(
    permissions.ready && can('procurement.request') ? `/orgs/${orgId}/purchase-orders?page=1&pageSize=200` : null,
  );
  const locations = useApi<{ locationId: string; name: string; isActive: boolean }[]>(
    permissions.ready && can('inventory.read') ? `/orgs/${orgId}/inventory/locations?isActive=true` : null,
  );
  const selectedOrder = (orders.data?.items ?? []).find((o) => o.orderId === orderId);

  return (
    <div className="flex flex-col gap-4">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.su_availability} hint={t.su_availabilityHint}>
        {avail.loading ? <Skeleton lines={3} /> : avail.error ? <ErrorBox error={avail.error} onRetry={avail.refresh} /> : !avail.data || avail.data.length === 0 ? <Empty title={t.su_availability}>{t.empty}</Empty> : (
          <ul className="flex flex-col gap-1">
            {avail.data.map((a) => (
              <li key={a.itemId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                <span className="font-semibold">{a.sku}</span>: net {a.availableNet} (on-hand {a.onHand} · reserved {a.reserved} · open-req {a.openRequestQty} · outstanding {a.outstandingOrderQty} · batches {a.batchCount})
              </li>
            ))}
          </ul>
        )}
        {avail.data ? <p className="tnum mt-1 text-xs st-faint">{avail.data[0]?.note ?? ''}</p> : null}
      </Section>
      <Section title={t.su_risk} hint={t.su_riskHint}>
        {risk.loading ? <Skeleton lines={2} /> : risk.error ? <ErrorBox error={risk.error} onRetry={risk.refresh} /> : !risk.data || risk.data.length === 0 ? <Empty title={t.su_risk}>{t.su_noRisk}</Empty> : (
          <ul className="flex flex-col gap-1">
            {risk.data.map((r) => (
              <li key={r.key} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                <span className="font-medium">{r.label}</span>: {r.count}
                <span className="block st-faint">{r.basis}</span>
              </li>
            ))}
          </ul>
        )}
      </Section>
      <Section title={t.su_receiveTitle} hint={t.su_receiveHint}>
        <form
          className="grid gap-1.5 md:grid-cols-3"
          onSubmit={(e) => {
            e.preventDefault();
            void mutation.run(() =>
              api(`/orgs/${orgId}/receiving/receive-and-match`, {
                method: 'POST',
                body: JSON.stringify({
                  // Never post a nil GUID: an empty field must block the receipt,
                  // not fabricate an order/line/location.
                  orderId: orderId.trim(),
                  lineId: lineId.trim(),
                  locationId: locationId.trim(),
                  receivedQty: Number(qty) || 0,
                  lot: lot.trim() || null,
                  expiryDate: null,
                  discrepancyKind: null,
                  discrepancyObserved: null,
                  opKey: null,
                }),
              }).then(() => {
                setOrderId('');
                setLineId('');
                setLocationId('');
                setQty('');
                setLot('');
              }));
          }}
        >
          <Field label={t.ex_orders}>
            <Select value={orderId} onChange={(e) => { setOrderId(e.target.value); setLineId(''); }} disabled={!permissions.ready || orders.loading}>
              <option value="">—</option>
              {(orders.data?.items ?? []).filter((o) => o.status === 'Sent' || o.status === 'PartiallyReceived').map((o) => (
                <option key={o.orderId} value={o.orderId}>{o.orderNumber} · {o.supplierName}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.su_line}>
            <Select value={lineId} onChange={(e) => setLineId(e.target.value)} disabled={!selectedOrder}>
              <option value="">—</option>
              {(selectedOrder?.lines ?? []).map((l) => (
                <option key={l.lineId} value={l.lineId}>{l.itemSku} · {l.itemName} ({l.quantityReceived}/{l.quantityOrdered})</option>
              ))}
            </Select>
          </Field>
          <Field label={t.ex_locationId}>
            <Select value={locationId} onChange={(e) => setLocationId(e.target.value)} disabled={!permissions.ready || locations.loading}>
              <option value="">—</option>
              {(locations.data ?? []).filter((l) => l.isActive).map((l) => (
                <option key={l.locationId} value={l.locationId}>{l.name}</option>
              ))}
            </Select>
          </Field>
          <QuantityEditor label={t.ex_quantity} value={qty} onChange={setQty} invalid={qtyInvalid} />
          <Field label={t.lot}>
            <TextInput value={lot} onChange={(e) => setLot(e.target.value)} maxLength={50} dir="ltr" className="tnum" />
          </Field>
          <div className="flex items-end"><Button type="submit" disabled={mutation.busy || !(Number(qty) > 0) || !orderId.trim() || !lineId.trim() || !locationId.trim()}>{t.su_receiveAndMatch}</Button></div>
        </form>
      </Section>
    </div>
  );
}

function RequestsTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [params, setParams] = useSearchParams();
  const [reqStatus, setReqStatus] = useState(() => params.get('reqStatus') ?? '');
  const appliedReqStatus = params.get('reqStatus') ?? '';
  // Requests are server-paged too (the endpoint returns a total); without the
  // pager the section showed "total: 120" above only the first 50 rows.
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const size = parsePageSize(params.get('size'));
  const [itemId, setItemId] = useState('');
  const [qty, setQty] = useState('');
  const [reason, setReason] = useState('');
  const [reviewFor, setReviewFor] = useState<{ kind: 'approve' | 'reject' | 'cancel'; request: PurchaseRequest } | null>(null);
  const [reviewNote, setReviewNote] = useState('');
  const items = useApi<{ items: StockItem[]; total: number }>(
    `/orgs/${orgId}/inventory/items?page=1&pageSize=200`,
  );
  const list = useApi<{ items: PurchaseRequest[]; total: number }>(
    `/orgs/${orgId}/purchase-requests?${appliedReqStatus ? `status=${encodeURIComponent(appliedReqStatus)}&` : ''}page=${page}&pageSize=${size}`,
  );
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));

  function commitPage(nextPage: number) {
    const next = new URLSearchParams(params);
    if (!next.get('view')) next.set('view', 'requests');
    if (nextPage > 1) next.set('page', String(nextPage));
    else next.delete('page');
    setParams(next);
  }

  function commitSize(nextSize: number) {
    const next = new URLSearchParams(params);
    if (!next.get('view')) next.set('view', 'requests');
    if (nextSize !== 25) next.set('size', String(nextSize));
    else next.delete('size');
    next.delete('page');
    setParams(next);
  }
  // Fulfillment trace: approved requests show the purchase order created from
  // them (same-org join, client-side; the order form already records requestId).
  const orders = useApi<{ items: PurchaseOrder[]; total: number }>(
    `/orgs/${orgId}/purchase-orders?page=1&pageSize=200`,
  );
  const orderForRequest = (requestId: string) =>
    (orders.data?.items ?? []).find((o) => o.requestId === requestId) ?? null;

  async function create(event: FormEvent) {
    event.preventDefault();
    const qtyNum = Number(qty);
    if (!itemId || qty.trim() === '' || !Number.isFinite(qtyNum) || qtyNum <= 0) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/purchase-requests`, {
          method: 'POST',
          body: JSON.stringify({ itemId, quantity: qtyNum, reason: reason.trim() || null }),
        }).then(() => {
          setItemId(''); setQty(''); setReason('');
        }),
      // Newest-first register: a create from a later page must land on page 1,
      // otherwise the row it just created stays invisible.
      () => {
        if (page > 1) commitPage(1);
        else list.refresh();
      },
    );
  }

  function runReview(path: string, body?: unknown) {
    const id = reviewFor!.request.requestId;
    return mutation
      .run(() => api(`/purchase-requests/${id}${path}`, { method: 'POST', body: body ? JSON.stringify(body) : undefined }), list.refresh)
      .then((ok) => {
        if (!ok) return;
        setReviewFor(null);
        setReviewNote('');
      });
  }

  return (
    <div className="flex flex-col gap-4">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.newRequest} hint={t.purchaseRequests}>
        <form onSubmit={create} className="grid max-w-2xl gap-2.5 sm:grid-cols-2">
          <Field label={t.catalogItem}>
            <Select value={itemId} onChange={(e) => setItemId(e.target.value)} required aria-label={t.catalogItem}>
              <option value="">{t.selectItem ?? '—'}</option>
              {(items.data?.items ?? []).map((i) => (
                <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>
              ))}
            </Select>
          </Field>
          <QuantityEditor
            label={t.quantity}
            value={qty}
            onChange={setQty}
            invalid={qty.trim() !== '' && !(Number(qty) > 0)}
          />
          <div className="sm:col-span-2">
            <Field label={t.reason}>
              <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} />
            </Field>
          </div>
          <div>
            <Button type="submit" disabled={mutation.busy || !itemId || qty.trim() === '' || !(Number(qty) > 0)}>{t.create}</Button>
          </div>
        </form>
      </Section>
      <Section title={t.purchaseRequests} hint={list.data ? formatCount(list.data.total, lang) : '—'}>
        <form
          className="mb-3 grid max-w-lg gap-2 sm:grid-cols-[1fr_auto]"
          onSubmit={(e) => {
            e.preventDefault();
            const next = new URLSearchParams(params);
            if (!next.get('view')) next.set('view', 'requests');
            if (reqStatus) next.set('reqStatus', reqStatus); else next.delete('reqStatus');
            // A changed filter restarts the register at its first page.
            next.delete('page');
            setParams(next);
          }}
        >
          <Field label={t.status}>
            <Select value={reqStatus} onChange={(e) => setReqStatus(e.target.value)} aria-label={t.status}>
              <option value="">{t.allStatuses}</option>
              {['Draft', 'Submitted', 'Approved', 'Rejected', 'Cancelled'].map((s) => (
                <option key={s} value={s}><StatusText code={s} /></option>
              ))}
            </Select>
          </Field>
          <div className="flex items-end gap-2">
            <Button type="submit">{t.apply}</Button>
            {appliedReqStatus ? (
              <SecondaryButton
                type="button"
                onClick={() => {
                  setReqStatus('');
                  const next = new URLSearchParams(params);
                  next.delete('reqStatus');
                  next.delete('page');
                  setParams(next);
                }}
              >
                {t.resetFilters}
              </SecondaryButton>
            ) : null}
          </div>
        </form>
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          isForbidden(list.error) ? (
            <Empty title={t.purchaseRequests}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          )
        ) : !list.data || list.data.items.length === 0 ? (
          <Empty title={t.purchaseRequests}>{t.noRequests}</Empty>
        ) : (
          <div className="table-scroll max-h-[34rem] overflow-y-auto" role="region" tabIndex={0} aria-label={t.purchaseRequests}>
            <table className="w-full min-w-[44rem] text-sm">
              <TableCaption>{t.purchaseRequests}</TableCaption>
              <thead className="sticky top-0 z-10 bg-[var(--surface-tint)] shadow-[0_1px_0_var(--border)]">
                <tr className="text-start">
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.catalogItem}</th>
                  <th scope="col" className="px-3 py-2.5 text-end font-semibold">{t.quantity}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.status}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.purchaseOrders}</th>
                  <th scope="col" className="px-3 py-2.5"><span className="sr-only">{t.quickActions}</span></th>
                </tr>
              </thead>
              <tbody>
                {list.data.items.map((r) => {
                  const order = orderForRequest(r.requestId);
                  return (
                    <tr key={r.requestId} className="border-b border-[var(--border)] transition-colors last:border-0 hover:bg-[var(--surface-tint)]">
                      <td className="min-w-[14rem] px-3 py-2.5">
                        <span className="tnum block truncate font-semibold">{r.itemSku}</span>
                        <span className="block truncate text-xs st-faint">{r.itemName}</span>
                        {r.reason ? <span className="block truncate text-xs st-faint">{r.reason}</span> : null}
                      </td>
                      <td className="tnum px-3 py-2.5 text-end font-semibold">{formatCount(r.quantity, lang)}</td>
                      <td className="px-3 py-2.5">
                        <Pill tone={r.status === 'Approved' ? 'ok' : r.status === 'Rejected' || r.status === 'Cancelled' ? 'mute' : r.status === 'Submitted' ? 'info' : 'craft'}>
                          <StatusText code={r.status} />
                        </Pill>
                        {r.reviewNote ? <span className="mt-1 block max-w-[14rem] truncate text-xs st-faint">{r.reviewNote}</span> : null}
                      </td>
                      <td className="tnum px-3 py-2.5 text-xs">
                        {order ? (
                          <Link to={`/org/${orgId}/procurement?view=orders`} className="font-semibold underline-offset-4 hover:underline">
                            {order.orderNumber}
                          </Link>
                        ) : (
                          <span className="st-faint">—</span>
                        )}
                      </td>
                      <td className="px-3 py-2.5">
                        <div className="flex flex-wrap items-center justify-end gap-1.5">
                          {r.status === 'Draft' ? (
                            <button
                              type="button"
                              disabled={mutation.busy}
                              onClick={() => void mutation.run(() => api(`/purchase-requests/${r.requestId}/submit`, { method: 'POST' }), list.refresh)}
                              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-2 text-xs font-semibold transition-colors hover:border-[var(--accent)] disabled:opacity-50"
                            >
                              {t.submitRequest}
                            </button>
                          ) : null}
                          {r.status === 'Submitted' ? (
                            <>
                              <button
                                type="button"
                                disabled={mutation.busy}
                                onClick={() => { setReviewNote(''); setReviewFor({ kind: 'approve', request: r }); }}
                                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] px-2 text-xs font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent)] hover:text-[var(--on-accent)] disabled:opacity-50 dark:text-[var(--accent)] dark:hover:text-[var(--on-accent)]"
                              >
                                {t.approveRequest}
                              </button>
                              <button
                                type="button"
                                disabled={mutation.busy}
                                onClick={() => { setReviewNote(''); setReviewFor({ kind: 'reject', request: r }); }}
                                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute transition-colors hover:text-[var(--err)] disabled:opacity-50"
                              >
                                {t.rejectRequest}
                              </button>
                            </>
                          ) : null}
                          {r.status === 'Draft' || r.status === 'Submitted' ? (
                            <button
                              type="button"
                              disabled={mutation.busy}
                              onClick={() => { setReviewNote(''); setReviewFor({ kind: 'cancel', request: r }); }}
                              className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute transition-colors hover:text-[var(--ink)] disabled:opacity-50"
                            >
                              {t.cancel}
                            </button>
                          ) : null}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
        {list.data && (list.data.total > 0 || page > 1) ? (
          <Pager
            page={page}
            pages={pages}
            size={size}
            prevLabel={t.prevPage}
            nextLabel={t.nextPage}
            sizeLabel={t.pageSize}
            onPrev={() => commitPage(page - 1)}
            onNext={() => commitPage(page + 1)}
            onSizeChange={commitSize}
          />
        ) : null}
      </Section>
      {reviewFor?.kind === 'approve' ? (
        <ConfirmDialog
          title={t.approveRequest}
          body={<span className="tnum">{reviewFor.request.itemSku} · {reviewFor.request.quantity}</span>}
          confirmLabel={t.approveRequest}
          cancelLabel={t.cancel}
          danger={false}
          busy={mutation.busy}
          onConfirm={() => void runReview('/approve', { note: reviewNote.trim() || null })}
          onCancel={() => setReviewFor(null)}
        />
      ) : null}
      {reviewFor?.kind === 'reject' ? (
        <ReasonDialog
          title={t.rejectRequest}
          reasonLabel={t.reviewNote}
          tooShortLabel={t.reasonTooShort}
          reason={reviewNote}
          onReasonChange={setReviewNote}
          confirmLabel={t.rejectRequest}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() => void runReview('/reject', { note: reviewNote.trim() })}
          onCancel={() => setReviewFor(null)}
        />
      ) : null}
      {reviewFor?.kind === 'cancel' ? (
        <ConfirmDialog
          title={t.cancel}
          body={<span className="tnum">{reviewFor.request.itemSku} · {reviewFor.request.quantity}</span>}
          confirmLabel={t.cancel}
          cancelLabel={t.close}
          busy={mutation.busy}
          onConfirm={() => void runReview('/cancel')}
          onCancel={() => setReviewFor(null)}
        />
      ) : null}
    </div>
  );
}

function OrdersTab({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const mutation = useMutation();
  const [params, setParams] = useSearchParams();
  const [ordStatus, setOrdStatus] = useState(() => params.get('ordStatus') ?? '');
  const appliedOrdStatus = params.get('ordStatus') ?? '';
  const [ordItem, setOrdItem] = useState(() => params.get('ordItem') ?? '');
  const appliedOrdItem = params.get('ordItem') ?? '';
  // Orders are server-paged (the endpoint returns a real total); the URL keeps
  // the page/size so a filtered register survives reloads and back/forward.
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const size = parsePageSize(params.get('size'));
  const [supplierId, setSupplierId] = useState('');
  const [requestId, setRequestId] = useState('');
  const [notes, setNotes] = useState('');
  const [openOrder, setOpenOrder] = useState<string | null>(null);
  const [lineItem, setLineItem] = useState('');
  const [lineQty, setLineQty] = useState('');
  const [linePrice, setLinePrice] = useState('');
  const [lineCurrency, setLineCurrency] = useState('USD');
  const [matchFor, setMatchFor] = useState<{ line: OrderLine; orderId: string } | null>(null);
  const [matchMovement, setMatchMovement] = useState('');
  const [matchNote, setMatchNote] = useState('');
  const [cancelFor, setCancelFor] = useState<PurchaseOrder | null>(null);
  const [cancelReason, setCancelReason] = useState('');
  const lineQtyInvalid = lineQty.trim() !== '' && !(Number(lineQty) > 0);
  const linePriceInvalid = linePrice.trim() !== ''
    && (!Number.isFinite(Number(linePrice)) || Number(linePrice) < 0);

  const suppliers = useApi<{ items: Supplier[]; total: number }>(
    `/orgs/${orgId}/suppliers?includeInactive=false&page=1&pageSize=200`,
  );
  const approvedRequests = useApi<{ items: PurchaseRequest[]; total: number }>(
    `/orgs/${orgId}/purchase-requests?status=Approved&page=1&pageSize=100`,
  );
  const items = useApi<{ items: StockItem[]; total: number }>(
    `/orgs/${orgId}/inventory/items?page=1&pageSize=200`,
  );
  const list = useApi<{ items: PurchaseOrder[]; total: number }>(
    `/orgs/${orgId}/purchase-orders?${appliedOrdStatus ? `status=${encodeURIComponent(appliedOrdStatus)}&` : ''}${appliedOrdItem ? `itemId=${encodeURIComponent(appliedOrdItem)}&` : ''}page=${page}&pageSize=${size}`,
  );
  const pages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));

  function commitPage(nextPage: number) {
    const next = new URLSearchParams(params);
    if (nextPage > 1) next.set('page', String(nextPage));
    else next.delete('page');
    setParams(next);
  }

  function commitSize(nextSize: number) {
    const next = new URLSearchParams(params);
    if (nextSize !== 25) next.set('size', String(nextSize));
    else next.delete('size');
    next.delete('page');
    setParams(next);
  }
  const candidates = useApi<{ items: ReceiptMovement[]; total: number }>(
    matchFor
      ? `/orgs/${orgId}/inventory/movements?itemId=${matchFor.line.itemId}&type=Receipt&page=1&pageSize=20`
      : null,
  );

  async function create(event: FormEvent) {
    event.preventDefault();
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/purchase-orders`, {
          method: 'POST',
          body: JSON.stringify({
            supplierId, requestId: requestId || null, notes: notes.trim() || null,
          }),
        }).then(() => {
          setSupplierId(''); setRequestId(''); setNotes('');
        }),
      // Newest-first register: a create from a later page must land on page 1,
      // otherwise the order it just created stays invisible.
      () => {
        if (page > 1) commitPage(1);
        else list.refresh();
      },
    );
  }

  return (
    <div className="flex flex-col gap-4">
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <Section title={t.newOrder} hint={t.purchaseOrders}>
        <form onSubmit={create} className="grid max-w-2xl gap-2.5 sm:grid-cols-2">
          <Field label={t.suppliers}>
            <Select value={supplierId} onChange={(e) => setSupplierId(e.target.value)}>
              <option value="">{t.selectItem ?? '—'}</option>
              {(suppliers.data?.items ?? []).map((s) => (
                <option key={s.supplierId} value={s.supplierId}>{s.name}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.orderFromRequest}>
            <Select value={requestId} onChange={(e) => setRequestId(e.target.value)}>
              <option value="">—</option>
              {(approvedRequests.data?.items ?? []).map((r) => (
                <option key={r.requestId} value={r.requestId}>{r.itemSku} · {r.quantity}</option>
              ))}
            </Select>
          </Field>
          <div className="sm:col-span-2">
            <Field label={t.notes}>
              <TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={1000} />
            </Field>
          </div>
          <div>
            <Button type="submit" disabled={mutation.busy || !supplierId}>{t.create}</Button>
          </div>
        </form>
      </Section>
      <Section title={t.purchaseOrders} hint={list.data ? formatCount(list.data.total, lang) : '—'}>
        <form
          className="mb-3 grid max-w-2xl gap-2 sm:grid-cols-[1fr_1fr_auto]"
          onSubmit={(e) => {
            e.preventDefault();
            const next = new URLSearchParams(params);
            if (!next.get('view')) next.set('view', 'orders');
            if (ordStatus) next.set('ordStatus', ordStatus); else next.delete('ordStatus');
            if (ordItem) next.set('ordItem', ordItem); else next.delete('ordItem');
            // A changed filter restarts the register at its first page.
            next.delete('page');
            setParams(next);
          }}
        >
          <Field label={t.status}>
            <Select value={ordStatus} onChange={(e) => setOrdStatus(e.target.value)} aria-label={t.status}>
              <option value="">{t.allStatuses}</option>
              {['Draft', 'Sent', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'].map((s) => (
                <option key={s} value={s}><StatusText code={s} /></option>
              ))}
            </Select>
          </Field>
          <Field label={t.itemName}>
            <Select value={ordItem} onChange={(e) => setOrdItem(e.target.value)} aria-label={t.itemName}>
              <option value="">{t.all}</option>
              {(items.data?.items ?? []).map((i) => (
                <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>
              ))}
            </Select>
          </Field>
          <div className="flex items-end gap-2">
            <Button type="submit">{t.apply}</Button>
            {appliedOrdStatus || appliedOrdItem ? (
              <SecondaryButton
                type="button"
                onClick={() => {
                  setOrdStatus(''); setOrdItem('');
                  const next = new URLSearchParams(params);
                  next.delete('ordStatus'); next.delete('ordItem'); next.delete('page');
                  setParams(next);
                }}
              >
                {t.resetFilters}
              </SecondaryButton>
            ) : null}
          </div>
        </form>
        {list.loading ? (
          <Skeleton lines={3} />
        ) : list.error ? (
          isForbidden(list.error) ? (
            <Empty title={t.purchaseOrders}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          )
        ) : !list.data || list.data.items.length === 0 ? (
          <Empty title={t.purchaseOrders}>{t.noOrders}</Empty>
        ) : (
          <div className="table-scroll max-h-[36rem] overflow-y-auto" role="region" tabIndex={0} aria-label={t.purchaseOrders}>
            <table className="w-full min-w-[46rem] text-sm">
              <TableCaption>{t.purchaseOrders}</TableCaption>
              <thead className="sticky top-0 z-10 bg-[var(--surface-tint)] shadow-[0_1px_0_var(--border)]">
                <tr>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.purchaseOrders}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.status}</th>
                  <th scope="col" className="px-3 py-2.5 text-start font-semibold">{t.receivedQty}</th>
                  <th scope="col" className="px-3 py-2.5"><span className="sr-only">{t.quickActions}</span></th>
                </tr>
              </thead>
              <tbody>
                {list.data.items.map((o) => {
                  const open = openOrder === o.orderId;
                  const ordered = o.lines.reduce((sum, l) => sum + l.quantityOrdered, 0);
                  const received = o.lines.reduce((sum, l) => sum + l.quantityReceived, 0);
                  const pct = ordered > 0 ? Math.min(100, Math.round((received / ordered) * 100)) : 0;
                  return (
                    <Fragment key={o.orderId}>
                      <tr className={`border-b border-[var(--border)] transition-colors hover:bg-[var(--surface-tint)] ${open ? 'bg-[var(--surface-tint)]' : ''}`}>
                        <td className="min-w-[15rem] px-3 py-2.5">
                          <button
                            type="button"
                            onClick={() => setOpenOrder(open ? null : o.orderId)}
                            className="tnum flex min-h-[44px] items-center gap-1.5 text-start font-semibold underline-offset-4 hover:underline"
                            aria-expanded={open}
                          >
                            <ChevronDown aria-hidden className={`size-3.5 shrink-0 st-faint transition-transform ${open ? 'rotate-180' : ''}`} />
                            {o.orderNumber}
                          </button>
                          <span className="block truncate text-xs st-faint">{o.supplierName}</span>
                        </td>
                        <td className="px-3 py-2.5">
                          <Pill tone={o.status === 'Received' || o.status === 'Closed' ? 'ok' : o.status === 'Cancelled' ? 'mute' : o.status === 'Sent' || o.status === 'PartiallyReceived' ? 'info' : 'craft'}>
                            <StatusText code={o.status} />
                          </Pill>
                        </td>
                        <td className="px-3 py-2.5">
                          <div className="min-w-[7rem]">
                            <div className="h-1.5 overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-2)]">
                              <span
                                aria-hidden
                                className="block h-full rounded-[var(--r-pill)] bg-[var(--accent)] transition-[width]"
                                style={{ width: `${pct}%` }}
                              />
                            </div>
                            <span className="tnum mt-1 block text-xs st-faint">
                              {formatCount(received, lang)} / {formatCount(ordered, lang)}
                            </span>
                          </div>
                        </td>
                        <td className="px-3 py-2.5">
                          <div className="flex flex-wrap items-center justify-end gap-1.5">
                            {o.status === 'Draft' ? (
                              <button
                                type="button"
                                disabled={mutation.busy}
                                onClick={() => void mutation.run(() => api(`/purchase-orders/${o.orderId}/send`, { method: 'POST' }), list.refresh)}
                                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-2 text-xs font-semibold transition-colors hover:border-[var(--accent)] disabled:opacity-50"
                              >
                                {t.sendOrder}
                              </button>
                            ) : null}
                            {o.status === 'Sent' || o.status === 'PartiallyReceived' || o.status === 'Received' ? (
                              <button
                                type="button"
                                disabled={mutation.busy}
                                onClick={() => void mutation.run(() => api(`/purchase-orders/${o.orderId}/close`, { method: 'POST' }), list.refresh)}
                                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-2 text-xs font-semibold transition-colors hover:border-[var(--accent)] disabled:opacity-50"
                              >
                                {t.closeOrder}
                              </button>
                            ) : null}
                            {o.status === 'Draft' || o.status === 'Sent' ? (
                              <button
                                type="button"
                                disabled={mutation.busy}
                                onClick={() => { setCancelReason(''); setCancelFor(o); }}
                                className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] px-2 text-xs font-semibold st-mute transition-colors hover:text-[var(--err)] disabled:opacity-50"
                              >
                                {t.cancel}
                              </button>
                            ) : null}
                          </div>
                        </td>
                      </tr>
                      {open ? (
                        <tr className="border-b border-[var(--border)]">
                          <td colSpan={4} className="bg-[var(--surface-tint)] px-3 py-3">
                            <div className="flex flex-col gap-2">
                              {o.notes ? <p className="text-xs st-mute">{o.notes}</p> : null}
                              {o.cancelReason ? <p className="text-xs st-mute">{t.reason}: {o.cancelReason}</p> : null}
                              <ul className="flex flex-col gap-1.5">
                                {o.lines.map((l) => {
                                  const linePct = l.quantityOrdered > 0
                                    ? Math.min(100, Math.round((l.quantityReceived / l.quantityOrdered) * 100))
                                    : 0;
                                  return (
                                    <li key={l.lineId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2 text-xs">
                                      <span className="tnum min-w-0 flex-1">
                                        <span className="block truncate font-medium">{l.itemSku} · {l.itemName}</span>
                                        <span className="mt-1 flex items-center gap-2">
                                          <span className="h-1 w-20 overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-2)]">
                                            <span aria-hidden className="block h-full rounded-[var(--r-pill)] bg-[var(--accent)]" style={{ width: `${linePct}%` }} />
                                          </span>
                                          <span className="st-faint">
                                            {t.quantity}: {formatCount(l.quantityOrdered, lang)}
                                            {l.unitPrice != null ? ` · ${formatCount(l.unitPrice, lang)} ${l.currency ?? ''}` : ''}
                                            {' · '}{t.receivedQty}: {formatCount(l.quantityReceived, lang)}
                                            {' · '}{t.remainingQty}: {formatCount(l.quantityOrdered - l.quantityReceived, lang)}
                                          </span>
                                        </span>
                                      </span>
                                      {o.status === 'Sent' || o.status === 'PartiallyReceived' ? (
                                        <button
                                          type="button"
                                          disabled={mutation.busy}
                                          onClick={() => { setMatchMovement(''); setMatchNote(''); setMatchFor({ line: l, orderId: o.orderId }); }}
                                          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] px-2 text-xs font-semibold transition-colors hover:border-[var(--accent)] disabled:opacity-50"
                                        >
                                          {t.matchReceipt}
                                        </button>
                                      ) : null}
                                    </li>
                                  );
                                })}
                              </ul>
                              {o.status === 'Draft' ? (
                                <form
                                  onSubmit={(e) => {
                                    e.preventDefault();
                                    if (lineQty.trim() === '' || lineQtyInvalid || linePriceInvalid) return;
                                    void mutation.run(
                                      () =>
                                        api(`/purchase-orders/${o.orderId}/lines`, {
                                          method: 'POST',
                                          body: JSON.stringify({
                                            itemId: lineItem,
                                            quantity: Number(lineQty),
                                            unitPrice: linePrice === '' ? null : Number(linePrice),
                                            currency: linePrice === '' ? null : lineCurrency.trim().toUpperCase() || 'USD',
                                          }),
                                        }).then(() => {
                                          setLineItem(''); setLineQty(''); setLinePrice('');
                                          list.refresh();
                                        }),
                                      list.refresh,
                                    );
                                  }}
                                  className="grid gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 sm:grid-cols-2"
                                >
                                  <Field label={t.catalogItem}>
                                    <Select value={lineItem} onChange={(e) => setLineItem(e.target.value)}>
                                      <option value="">{t.selectItem ?? '—'}</option>
                                      {(items.data?.items ?? []).map((i) => (
                                        <option key={i.itemId} value={i.itemId}>{i.sku} · {i.name}</option>
                                      ))}
                                    </Select>
                                  </Field>
                                  <QuantityEditor
                                    label={t.quantity}
                                    value={lineQty}
                                    onChange={setLineQty}
                                    invalid={lineQtyInvalid}
                                  />
                                  <Field label={t.unitPrice}>
                                    <TextInput
                                      value={linePrice}
                                      onChange={(e) => setLinePrice(e.target.value)}
                                      inputMode="decimal"
                                      className={`tnum ${linePriceInvalid ? 'border-[var(--err)] ring-2 ring-[var(--err-soft)]' : ''}`}
                                      aria-invalid={linePriceInvalid}
                                    />
                                    {linePriceInvalid ? (
                                      <p className="mt-1 flex items-center gap-1 text-xs font-semibold text-[var(--err)]" role="alert">
                                        <CircleAlert aria-hidden className="size-3.5 shrink-0" />
                                        {t.errValidation}
                                      </p>
                                    ) : null}
                                  </Field>
                                  <Field label={t.currency}>
                                    <TextInput value={lineCurrency} onChange={(e) => setLineCurrency(e.target.value.toUpperCase())} maxLength={3} dir="ltr" className="tnum" />
                                  </Field>
                                  <div>
                                    <Button type="submit" disabled={mutation.busy || !lineItem || lineQty.trim() === '' || lineQtyInvalid || linePriceInvalid}>
                                      {t.addLine}
                                    </Button>
                                  </div>
                                </form>
                              ) : null}
                            </div>
                          </td>
                        </tr>
                      ) : null}
                    </Fragment>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
        {list.data && (list.data.total > 0 || page > 1) ? (
          <Pager
            page={page}
            pages={pages}
            size={size}
            prevLabel={t.prevPage}
            nextLabel={t.nextPage}
            sizeLabel={t.pageSize}
            onPrev={() => commitPage(page - 1)}
            onNext={() => commitPage(page + 1)}
            onSizeChange={commitSize}
          />
        ) : null}
      </Section>

      {cancelFor ? (
        cancelFor.status === 'Sent' ? (
          <ReasonDialog
            title={t.cancel}
            reasonLabel={t.reason}
            tooShortLabel={t.reasonTooShort}
            reason={cancelReason}
            onReasonChange={setCancelReason}
            confirmLabel={t.cancel}
            cancelLabel={t.close}
            busy={mutation.busy}
            onConfirm={() =>
              void mutation.run(
                () => api(`/purchase-orders/${cancelFor.orderId}/cancel`, { method: 'POST', body: JSON.stringify({ reason: cancelReason.trim() }) }),
                list.refresh,
              ).then((ok) => {
                if (ok) setCancelFor(null);
              })
            }
            onCancel={() => setCancelFor(null)}
          />
        ) : (
          <ConfirmDialog
            title={t.cancel}
            body={<span className="tnum">{cancelFor.orderNumber}</span>}
            confirmLabel={t.cancel}
            cancelLabel={t.close}
            busy={mutation.busy}
            onConfirm={() =>
              void mutation.run(
                () => api(`/purchase-orders/${cancelFor.orderId}/cancel`, { method: 'POST', body: JSON.stringify({ reason: null }) }),
                list.refresh,
              ).then((ok) => {
                if (ok) setCancelFor(null);
              })
            }
            onCancel={() => setCancelFor(null)}
          />
        )
      ) : null}

      {matchFor ? (
        <Dialog title={t.matchReceipt} onClose={() => setMatchFor(null)}>
          <p className="tnum text-xs st-faint">
            {matchFor.line.itemSku} · {t.remainingQty}: <span dir="ltr">{formatCount(matchFor.line.quantityOrdered - matchFor.line.quantityReceived, lang)}</span>
          </p>
          <div className="mt-2 flex flex-col gap-2.5">
            <Field label={t.matchReceipt}>
              <Select value={matchMovement} onChange={(e) => setMatchMovement(e.target.value)}>
                <option value="">{t.selectItem ?? '—'}</option>
                {(candidates.data?.items ?? []).map((m) => (
                  <option key={m.movementId} value={m.movementId}>
                    {formatCount(m.quantity, lang)} · {m.reference ?? m.movementId.slice(0, 8)} · {formatDateTime(m.createdAtUtc, lang)}
                  </option>
                ))}
              </Select>
              {candidates.data && candidates.data.items.length === 0 ? (
                <p className="mt-1 text-xs st-faint">{t.noMatchCandidates}</p>
              ) : null}
            </Field>
            <Field label={t.damageNote}>
              <TextInput value={matchNote} onChange={(e) => setMatchNote(e.target.value)} maxLength={500} />
            </Field>
            {candidates.error ? <ErrorBox error={candidates.error} onRetry={candidates.refresh} /> : null}
          </div>
          <p className="mt-2 text-xs st-faint">{t.procurementHint}</p>
          <div className="mt-4 flex flex-wrap justify-end gap-2">
            <SecondaryButton onClick={() => setMatchFor(null)} disabled={mutation.busy}>
              {t.cancel}
            </SecondaryButton>
            <Button
              disabled={mutation.busy || !matchMovement}
              onClick={() =>
                void mutation.run(
                  () =>
                    api(`/purchase-orders/${matchFor.orderId}/match-receipt`, {
                      method: 'POST',
                      body: JSON.stringify({ lineId: matchFor.line.lineId, movementId: matchMovement, note: matchNote.trim() || null }),
                    }),
                  list.refresh,
                ).then((ok) => {
                  if (ok) setMatchFor(null);
                })
              }
            >
              {t.matchReceipt}
            </Button>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
