// Batch88: enterprise center — branches, workcells, warehouse locations
// with lot-preserving transfers, branch-scoped procurement, branch-aware
// finance (currency-separated, never converted), network directory, and
// a recorded-evidence overview. No automatic access: branch assignment is
// explicit and validated server-side; tenant boundary stays OrgId.

import { useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { Activity, Building, Cpu, Layers, MapPin, Network, Warehouse } from 'lucide-react';
import { ApiError, api } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import {
  ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, ReasonDialog, SecondaryButton, Section, Select,
  Skeleton, TableCaption, TextInput, useMutation,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';
import { serverText } from '../i18n/serverText';

/** A 403 from an enterprise endpoint is a permission denial, never a generic
 *  fetch failure. Callers render the denied copy inside an Empty instead of
 *  an ErrorBox. */
function isForbidden(error: unknown): boolean {
  return error instanceof ApiError && error.problem.status === 403;
}

interface Branch {
  branchId: string; name: string; code?: string | null; contactName?: string | null;
  phone?: string | null; address?: string | null; isActive: boolean;
}

interface Workcell {
  workcellId: string; branchId?: string | null; branchName?: string | null; name: string;
  code?: string | null; category?: string | null; isActive: boolean; equipmentCount: number;
}

interface ExtLocation {
  locationId: string; name: string; isActive: boolean; code?: string | null; branchId?: string | null;
}

interface BranchWorkload {
  branchId: string; name: string; code?: string | null; isActive: boolean;
  activeCases: number; openTasks: number; unassignedTasks: number; blockedTasks: number;
  locations: number; equipmentLinked: number;
}

interface PendingTransfer {
  transferId: string; caseId: string; fromBranchId?: string | null; fromBranchName?: string | null;
  toBranchId?: string | null; toBranchName?: string | null; status: string; reason: string;
  actorMembershipId: string; decidedByMembershipId?: string | null; decidedAtUtc?: string | null;
  decisionReason?: string | null; createdAtUtc: string;
}

interface BranchCapacityRow {
  branchId: string; branchName: string; code?: string | null;
  activeCases: number; workcellCount: number; scheduledAllocations: number;
  noCapacity: boolean; from: string; to: string;
}

interface BranchCapacitySummary {
  branches: BranchCapacityRow[];
  asOfUtc: string;
  note: string;
  noteCode?: string | null;
}

interface BranchFinanceRow {
  branchId: string; branchName: string; code?: string | null; isActive: boolean;
  currency: string; invoiced: number; paid: number; outstanding: number; invoiceCount: number;
}

interface BranchFinanceSummary {
  branches: BranchFinanceRow[];
  orgTotals: { currency: string; invoiced: number; paid: number; outstanding: number }[];
  truncated: boolean;
  asOfUtc: string;
  note: string;
  noteCode?: string | null;
}

interface Overview {
  branches: BranchWorkload[];
  tasks?: { total: number; unassigned: number; blocked: number; rework: number; completed: number } | null;
  workcells: { workcellId: string; name: string; branchName?: string | null; equipmentCount: number; operationsLast30d: number; note: string }[];
  locations: { locationId: string; name: string; code?: string | null; branchName?: string | null; movementRows: number; note: string }[];
  quality?: { recentInspections: number; failed: number; openNonconformances: number; activeHolds: number } | null;
  shipments?: { inTransit: number; recentNumbers: string[] } | null;
  procurement?: { openRequests: number; openOrders: number; suppliers: number } | null;
  equipment?: { active: number; outOfService: number; retired: number; overdueMaintenance: number } | null;
  finance: { branchId?: string | null; branchName: string; currency: string; invoiced: number; paid: number; outstanding: number; invoiceCount: number }[];
  financeNote: string;
  financeNoteCode?: string | null;
  suppliers: { name: string; orderCount: number }[];
  clinics: { name: string; dentistCount: number; activeCaseCount: number }[];
  manufacturers: { name: string; productCount: number }[];
  branchesNetwork: { name: string; memberCount: number }[];
  unavailable: { section: string; requiredPermission: string }[];
  generatedAtUtc: string;
  capsNote: string;
  capsNoteCode?: string | null;
}

/** Compact active/inactive chip shared by branch, workcell and location cards. */
function ActiveChip({ active, label }: { active: boolean; label: string }) {
  const ink = active ? 'var(--ok)' : 'var(--ink-3)';
  return (
    <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.68rem] font-semibold"
      style={{ color: ink }}>
      <span aria-hidden className="size-1.5 rounded-full" style={{ backgroundColor: ink }} />
      {label}
    </span>
  );
}

const TH = 'px-2 py-2 text-start text-[0.62rem] font-bold uppercase tracking-[0.06em] st-faint whitespace-nowrap';
const TD = 'px-2 py-2 align-middle';

/** Shared surface for the small entity cards used by branches, workcells and
 * warehouse locations. */
const CARD = 'rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]';

/** Compact read-only directory table used by the network tab. `label` names the
 *  table for assistive tech (caption + scroll-region label). */
function DirectoryTable({ columns, rows, label }: { columns: string[]; rows: { key: string; cells: ReactNode[] }[]; label: string }) {
  return (
    <div className="mb-3 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={label}>
      <table className="tnum w-full border-collapse text-xs">
        <TableCaption>{label}</TableCaption>
        <thead className="bg-[var(--surface-tint)]">
          <tr>
            {columns.map((c, i) => (
              <th key={`${c}-${i}`} scope="col" className={`${TH} ${i > 0 ? 'text-end' : ''}`}>{c}</th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-[var(--border)]">
          {rows.map((r) => (
            <tr key={r.key} className="hover:bg-[var(--surface-tint)]">
              {r.cells.map((cell, i) => (
                <td key={i} className={`${TD} ${i > 0 ? 'text-end' : ''}`}>{cell}</td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function GroupHeading({ icon, label, count }: { icon: ReactNode; label: string; count: number }) {
  return (
    <h3 className="mb-1.5 flex items-center gap-1.5 text-sm font-semibold">
      <span className="st-faint">{icon}</span>
      {label}
      <span className="tnum rounded-full bg-[var(--surface-2)] px-1.5 py-0.5 text-[0.62rem] font-semibold st-mute">{count}</span>
    </h3>
  );
}

export function EnterpriseCenterPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const { memberships } = useAuth();
  const membership = memberships.find((m) => m.orgId === orgId);
  const branchScoped = Boolean(membership?.branchId);
  const [tab, setTab] = useState<'overview' | 'branches' | 'workcells' | 'transfers' | 'capacity' | 'inventory' | 'procurement' | 'finance' | 'network'>('overview');
  return (
    <Page title={t.enterprise} eyebrow={t.enterpriseEyebrow} description={t.enterpriseHint}>
      <div className="mb-3 flex flex-wrap items-center gap-2">
        {branchScoped ? (
          <Pill tone="warn">{t.br43_scopeTitle}: {t.br43_scopeHint}</Pill>
        ) : (
          <Pill tone="mute">{t.br43_orgWide}</Pill>
        )}
      </div>
      <div aria-label={t.enterprise} role="tablist" className="mb-3 flex flex-wrap gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
        {(['overview', 'branches', 'workcells', 'transfers', 'capacity', 'inventory', 'procurement', 'finance', 'network'] as const).map((k) => (
          <button
            key={k}
            type="button"
            role="tab"
            aria-selected={tab === k}
            onClick={() => setTab(k)}
            className={`min-h-[44px] rounded-[var(--r-sm)] px-3 text-sm font-semibold transition-[background-color,color,box-shadow] duration-[var(--dur-std)] ${
              tab === k
                ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                : 'st-mute hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]'
            }`}
          >
            {t[`ex_${k}` as keyof typeof t] as string | undefined ?? (t[`br43_${k}` as keyof typeof t] as string)}
          </button>
        ))}
      </div>
      {tab === 'overview' ? <OverviewSection orgId={orgId ?? ''} /> : null}
      {tab === 'branches' ? <BranchSection orgId={orgId ?? ''} /> : null}
      {tab === 'workcells' ? <WorkcellSection orgId={orgId ?? ''} /> : null}
      {tab === 'transfers' ? <TransferSection orgId={orgId ?? ''} /> : null}
      {tab === 'capacity' ? <CapacitySection orgId={orgId ?? ''} /> : null}
      {tab === 'inventory' ? <InventorySection orgId={orgId ?? ''} /> : null}
      {tab === 'procurement' ? <ProcurementSection orgId={orgId ?? ''} /> : null}
      {tab === 'finance' ? <FinanceSection orgId={orgId ?? ''} /> : null}
      {tab === 'network' ? <NetworkSection orgId={orgId ?? ''} /> : null}
    </Page>
  );
}

function OverviewSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const data = useApi<Overview>(`/orgs/${orgId}/enterprise/overview`);
  const generatedHint = data.data ? formatDateTime(data.data.generatedAtUtc, lang) : undefined;
  return (
    <Section title={t.ex_overview} hint={generatedHint}>
      {data.loading && !data.data ? <Skeleton lines={4} /> : data.error && !data.data ? (
        isForbidden(data.error) ? (
          <Empty title={t.ex_overview}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={data.error} onRetry={data.refresh} />
        )
      ) : data.data ? (
        <>
          {data.data.unavailable.length > 0 ? (
            <ul className="mb-2 flex flex-col gap-1">
              {data.data.unavailable.map((u, i) => (
                <li key={i} className="tnum rounded-[var(--r-sm)] border border-dashed border-[var(--border)] px-2 py-1 text-xs st-faint">
                  {u.section}: {t.ex_requires} {u.requiredPermission}
                </li>
              ))}
            </ul>
          ) : null}
          <h3 className="mb-2 text-sm font-semibold">{t.ex_branches} ({data.data.branches.length})</h3>
          {data.data.branches.length === 0 ? <Empty title={t.ex_branches}>{t.ex_noBranches}</Empty> : (
            <ul className="mb-3 grid gap-2 md:grid-cols-2 xl:grid-cols-3">
              {data.data.branches.map((b) => (
                <li key={b.branchId} className={CARD}>
                  <div className="flex items-start justify-between gap-2 border-b border-[var(--border)] p-3">
                    <div className="flex min-w-0 items-center gap-2.5">
                      <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                        <Building className="size-4" aria-hidden />
                      </span>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold">{b.name}</p>
                        {b.code ? <p className="truncate font-mono text-[0.65rem] st-faint" dir="ltr">{b.code}</p> : null}
                      </div>
                    </div>
                    <ActiveChip active={b.isActive} label={b.isActive ? t.ex_active : t.ex_inactive} />
                  </div>
                  <dl className="tnum grid grid-cols-3 gap-px overflow-hidden bg-[var(--border)] text-center">
                    {[
                      [t.ex_cases, b.activeCases],
                      [t.ex_openTasks, b.openTasks],
                      [t.ex_blocked, b.blockedTasks],
                      [t.ex_unassigned, b.unassignedTasks],
                      [t.ex_locations, b.locations],
                      [t.ex_equipment, b.equipmentLinked],
                    ].map(([label, value]) => (
                      <div key={label} className="bg-[var(--surface)] px-1 py-1.5">
                        <dt className="truncate text-[0.6rem] st-faint">{label}</dt>
                        <dd className="text-sm font-bold leading-tight">{value}</dd>
                      </div>
                    ))}
                  </dl>
                </li>
              ))}
            </ul>
          )}
          {data.data.tasks ? (
            <p className="tnum mb-2 flex flex-wrap items-center gap-x-2 gap-y-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs st-mute">
              <Activity className="size-3.5 shrink-0" aria-hidden />
              {t.ex_tasks}: <strong>{data.data.tasks.total}</strong> · {t.ex_unassigned}: <strong>{data.data.tasks.unassigned}</strong> · {t.ex_blocked}: <strong>{data.data.tasks.blocked}</strong> · {t.ex_rework}: <strong>{data.data.tasks.rework}</strong> · {t.ex_completed}: <strong>{data.data.tasks.completed}</strong>
            </p>
          ) : null}
          {data.data.quality ? (
            <p className="tnum mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs st-mute">
              {t.ex_inspections}: <strong>{data.data.quality.recentInspections}</strong> · {t.ex_failed}: <strong>{data.data.quality.failed}</strong> · {t.ex_openNcrs}: <strong>{data.data.quality.openNonconformances}</strong> · {t.ex_holds}: <strong>{data.data.quality.activeHolds}</strong>
            </p>
          ) : null}
          {data.data.shipments ? (
            <p className="tnum mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs st-mute">{t.ex_inTransit}: <strong>{data.data.shipments.inTransit}</strong>{data.data.shipments.recentNumbers.length > 0 ? ` (${data.data.shipments.recentNumbers.slice(0, 5).join(', ')})` : ''}</p>
          ) : null}
          {data.data.procurement ? (
            <p className="tnum mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs st-mute">{t.ex_openRequests}: <strong>{data.data.procurement.openRequests}</strong> · {t.ex_openOrders}: <strong>{data.data.procurement.openOrders}</strong> · {t.ex_suppliers}: <strong>{data.data.procurement.suppliers}</strong></p>
          ) : null}
          {data.data.equipment ? (
            <p className="tnum mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs st-mute">{t.ex_equipment}: <strong>{data.data.equipment.active}</strong> {t.ex_active} · <strong>{data.data.equipment.outOfService}</strong> {t.ex_outOfService} · <strong>{data.data.equipment.retired}</strong> {t.ex_retired} · {t.ex_overdue}: <strong>{data.data.equipment.overdueMaintenance}</strong></p>
          ) : null}
          <h3 className="mb-1.5 text-sm font-semibold">{t.ex_finance}</h3>
          {data.data.finance.length === 0 ? <Empty title={t.ex_finance}>{t.ex_noFinance}</Empty> : (
            <div className="mb-2 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={t.ex_finance}>
              <table className="tnum w-full border-collapse text-xs">
                <TableCaption>{t.ex_finance}</TableCaption>
                <thead className="bg-[var(--surface-tint)]">
                  <tr>
                    <th scope="col" className={TH}>{t.ex_branches}</th>
                    <th scope="col" className={TH}>{t.currency}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_invoiced}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_paid}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_outstanding}</th>
                    <th scope="col" className={`${TH} text-end`}>#</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border)]">
                  {data.data.finance.map((f, i) => (
                    <tr key={i} className="hover:bg-[var(--surface-tint)]">
                      <td className={`${TD} font-semibold`}>{f.branchId ? f.branchName : serverText(t, 'enterprise.label.unassigned', f.branchName)}</td>
                      <td className={`${TD} font-mono text-[0.68rem]`}>{f.currency}</td>
                      <td className={`${TD} text-end`}>{f.invoiced}</td>
                      <td className={`${TD} text-end`}>{f.paid}</td>
                      <td className={`${TD} text-end font-semibold`}>{f.outstanding}</td>
                      <td className={`${TD} text-end st-faint`}>{f.invoiceCount}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="tnum text-xs st-faint">{serverText(t, data.data.financeNoteCode, data.data.financeNote)}</p>
          <p className="tnum mt-1 text-xs st-faint">{serverText(t, data.data.capsNoteCode, data.data.capsNote)}</p>
        </>
      ) : null}
    </Section>
  );
}

function BranchSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<Branch[]>(`/orgs/${orgId}/branches`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [confirmDeactivate, setConfirmDeactivate] = useState<Branch | null>(null);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    const payload = name.trim();
    const payloadCode = code.trim() || null;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/branches`, {
          method: 'POST',
          body: JSON.stringify(payloadCode ? { name: payload, code: payloadCode } : { name: payload }),
        }).then(() => {
          setName('');
          setCode('');
        }),
      list.refresh,
    );
  }

  async function setActive(branch: Branch, enable: boolean) {
    setConfirmDeactivate(null);
    await mutation.run(
      () => api(`/orgs/${orgId}/branches/${branch.branchId}/${enable ? 'reactivate' : 'deactivate'}`, { method: 'PATCH' }),
      list.refresh,
    );
  }

  return (
    <Section title={t.ex_branches} hint={list.data ? `${list.data.length}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? (
        isForbidden(list.error) ? (
          <Empty title={t.ex_branches}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : !list.data || list.data.length === 0 ? <Empty title={t.ex_branches}>{t.ex_noBranches}</Empty> : (
        <ul className="mb-3 grid gap-2 md:grid-cols-2 xl:grid-cols-3">
          {list.data.map((b) => (
            <li key={b.branchId} className={CARD}>
              <div className="flex items-start justify-between gap-2 p-3">
                <div className="flex min-w-0 items-center gap-2.5">
                  <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    <Building className="size-4" aria-hidden />
                  </span>
                  <div className="min-w-0">
                    <p className="tnum truncate text-sm font-semibold">{b.name}</p>
                    {b.code ? <p className="tnum truncate font-mono text-[0.65rem] st-faint" dir="ltr">{b.code}</p> : null}
                  </div>
                </div>
                <ActiveChip active={b.isActive} label={b.isActive ? t.ex_active : t.ex_inactive} />
              </div>
              <div className="border-t border-[var(--border)] px-3 py-2">
                <p className="tnum flex items-center gap-1.5 truncate text-xs st-mute">
                  <MapPin className="size-3.5 shrink-0 st-faint" aria-hidden />
                  {[b.contactName, b.phone].filter(Boolean).join(' · ') || '—'}
                </p>
                {b.address ? <p className="mt-0.5 line-clamp-1 text-[0.68rem] st-faint">{b.address}</p> : null}
                <div className="mt-2 flex justify-end">
                  {b.isActive ? (
                    <SecondaryButton type="button" onClick={() => setConfirmDeactivate(b)}>{t.ex_deactivate}</SecondaryButton>
                  ) : (
                    <SecondaryButton type="button" onClick={() => void setActive(b, true)}>{t.ex_reactivate}</SecondaryButton>
                  )}
                </div>
              </div>
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={create} className="grid gap-2 md:grid-cols-3">
        <Field label={t.ex_branchName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.ex_branchCode}>
          <TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={32} dir="ltr" placeholder="HQ-1" />
        </Field>
        <div className="flex items-end"><SecondaryButton type="submit" disabled={!name.trim()}>{t.ex_addBranch}</SecondaryButton></div>
      </form>
      <p className="tnum mt-1 text-xs st-faint">{t.ex_branchCodeHint}</p>
      {confirmDeactivate ? (
        <ConfirmDialog
          title={t.ex_deactivate}
          body={confirmDeactivate.name}
          confirmLabel={t.ex_deactivate}
          cancelLabel={t.cancel}
          busy={mutation.busy}
          onConfirm={() => void setActive(confirmDeactivate, false)}
          onCancel={() => setConfirmDeactivate(null)}
        />
      ) : null}
    </Section>
  );
}

function WorkcellSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<Workcell[]>(`/orgs/${orgId}/enterprise/workcells`);
  const branches = useApi<Branch[]>(`/orgs/${orgId}/branches`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [branchId, setBranchId] = useState('');
  const [equipmentId, setEquipmentId] = useState('');
  const [selected, setSelected] = useState<Workcell | null>(null);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    await mutation.run(
      () =>
        api<{ workcellId: string }>(`/orgs/${orgId}/enterprise/workcells`, {
          method: 'POST',
          body: JSON.stringify({ name: name.trim(), code: null, category: null, branchId: branchId || null }),
        }).then((created) => {
          setName(''); setBranchId('');
          setSelected({ workcellId: created.workcellId, branchId: null, branchName: null, name: name.trim(), code: null, category: null, isActive: true, equipmentCount: 0 });
        }),
      list.refresh,
    );
  }

  async function link(event: FormEvent) {
    event.preventDefault();
    if (!selected || !equipmentId.trim()) return;
    await mutation.run(
      () =>
        api(`/enterprise/workcells/${selected.workcellId}/equipment`, {
          method: 'POST',
          body: JSON.stringify({ equipmentId: equipmentId.trim() }),
        }).then(() => setEquipmentId('')),
      list.refresh,
    );
  }

  return (
    <Section title={t.ex_workcells} hint={list.data ? `${list.data.length}` : undefined}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? (
        isForbidden(list.error) ? (
          <Empty title={t.ex_workcells}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : !list.data || list.data.length === 0 ? <Empty title={t.ex_workcells}>{t.ex_noWorkcells}</Empty> : (
        <ul className="mb-3 grid gap-2 md:grid-cols-2 xl:grid-cols-3">
          {list.data.map((w) => (
            <li key={w.workcellId} className={CARD}>
              <button type="button" onClick={() => setSelected(selected?.workcellId === w.workcellId ? null : w)} aria-expanded={selected?.workcellId === w.workcellId}
                className="flex min-h-[44px] w-full flex-col gap-2 p-3 text-start">
                <span className="flex w-full items-start justify-between gap-2">
                  <span className="flex min-w-0 items-center gap-2.5">
                    <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface-2)] st-mute">
                      <Cpu className="size-4" aria-hidden />
                    </span>
                    <span className="min-w-0">
                      <span className="tnum block truncate text-sm font-semibold">{w.name}</span>
                      <span className="tnum block truncate text-[0.65rem] st-faint">{w.branchName ?? t.ex_unassigned}</span>
                    </span>
                  </span>
                  {!w.isActive ? <ActiveChip active={false} label={t.ex_inactive} /> : null}
                </span>
                <span className="flex flex-wrap items-center gap-1.5 text-[0.65rem] st-mute">
                  <span className="tnum rounded-full bg-[var(--surface-2)] px-2 py-0.5">{t.ex_equipment}: <strong>{w.equipmentCount}</strong></span>
                  {w.category ? <span className="tnum rounded-full bg-[var(--surface-2)] px-2 py-0.5">{w.category}</span> : null}
                  {w.code ? <span className="tnum rounded-full bg-[var(--surface-2)] px-2 py-0.5 font-mono" dir="ltr">{w.code}</span> : null}
                </span>
              </button>
              {selected?.workcellId === w.workcellId ? (
                <form onSubmit={link} className="flex flex-col gap-1.5 border-t border-[var(--border)] bg-[var(--surface-tint)] p-2.5 sm:flex-row">
                  <TextInput value={equipmentId} onChange={(e) => setEquipmentId(e.target.value)} placeholder={t.ex_equipmentIdPh} dir="ltr" aria-label={t.ex_equipmentIdPh} className="tnum flex-1 text-xs" />
                  <SecondaryButton type="submit" disabled={!equipmentId.trim()}>{t.ex_linkEquipment}</SecondaryButton>
                </form>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      <form onSubmit={create} className="grid gap-2 md:grid-cols-3">
        <Field label={t.ex_workcellName}>
          <TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
        </Field>
        <Field label={t.ex_branch}>
          <Select value={branchId} onChange={(e) => setBranchId(e.target.value)} aria-label={t.ex_branch}>
            <option value="">{t.ex_unassigned}</option>
            {(branches.data ?? []).map((b) => (
              <option key={b.branchId} value={b.branchId}>{b.name}</option>
            ))}
          </Select>
        </Field>
        <div className="flex items-end"><SecondaryButton type="submit" disabled={!name.trim()}>{t.ex_addWorkcell}</SecondaryButton></div>
      </form>
      <p className="tnum mt-1 text-xs st-faint">{t.ex_workcellHint}</p>
    </Section>
  );
}

function InventorySection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const list = useApi<ExtLocation[]>(`/orgs/${orgId}/inventory/locations`);
  const branches = useApi<Branch[]>(`/orgs/${orgId}/branches`);
  const mutation = useMutation();
  const [name, setName] = useState('');
  const [code, setCode] = useState('');
  const [branchId, setBranchId] = useState('');
  const [itemId, setItemId] = useState('');
  const [fromId, setFromId] = useState('');
  const [toId, setToId] = useState('');
  const [qty, setQty] = useState('');
  const [lot, setLot] = useState('');

  const branchName = (id?: string | null) => (branches.data ?? []).find((b) => b.branchId === id)?.name ?? (id ? id.slice(0, 8) : t.ex_unassigned);

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!name.trim()) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/inventory/locations/full`, {
          method: 'POST',
          body: JSON.stringify({ name: name.trim(), code: code.trim() || null, branchId: branchId || null }),
        }).then(() => { setName(''); setCode(''); setBranchId(''); }),
      list.refresh,
    );
  }

  async function transfer(event: FormEvent) {
    event.preventDefault();
    if (!itemId.trim() || !fromId.trim() || !toId.trim() || !qty.trim()) return;
    const qtyNum = Number(qty);
    if (!Number.isFinite(qtyNum) || qtyNum <= 0) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/inventory/transfers`, {
          method: 'POST',
          body: JSON.stringify({
            itemId: itemId.trim(), fromLocationId: fromId.trim(), toLocationId: toId.trim(),
            quantity: qtyNum, opKey: null, lot: lot.trim() || null,
          }),
        }).then(() => { setItemId(''); setFromId(''); setToId(''); setQty(''); setLot(''); }),
      list.refresh,
    );
  }

  return (
    <Section title={t.ex_warehouses} hint={t.ex_warehousesHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={2} /> : list.error && !list.data ? (
        isForbidden(list.error) ? (
          <Empty title={t.ex_warehouses}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : (list.data ?? []).length === 0 ? <Empty title={t.ex_warehouses}>{t.empty}</Empty> : (
        <ul className="mb-3 grid gap-2 md:grid-cols-2 xl:grid-cols-3">
          {(list.data ?? []).map((l) => (
            <li key={l.locationId} className={`${CARD} flex items-center gap-2.5 p-3`}>
              <span className="inline-flex size-8 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface-2)] st-mute">
                <Warehouse className="size-4" aria-hidden />
              </span>
              <span className="tnum min-w-0 flex-1">
                <span className="block truncate text-sm font-semibold">{l.name}</span>
                <span className="flex min-w-0 items-center gap-1.5 text-[0.65rem] st-faint">
                  {l.code ? <span className="shrink-0 rounded bg-[var(--surface-2)] px-1 font-mono" dir="ltr">{l.code}</span> : null}
                  <span className="truncate">{branchName(l.branchId)}</span>
                </span>
              </span>
              {!l.isActive ? <ActiveChip active={false} label={t.ex_inactive} /> : null}
            </li>
          ))}
        </ul>
      )}
      <div className="grid gap-3 md:grid-cols-2">
        <form onSubmit={create} className="grid gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <p className="flex items-center gap-1.5 text-sm font-semibold">
            <Warehouse className="size-4 st-faint" aria-hidden />
            {t.ex_newLocation}
          </p>
          <Field label={t.ex_locationName}><TextInput value={name} onChange={(e) => setName(e.target.value)} maxLength={100} required /></Field>
          <Field label={t.ex_locationCode}><TextInput value={code} onChange={(e) => setCode(e.target.value)} maxLength={32} dir="ltr" className="tnum" /></Field>
          <Field label={t.ex_branch}>
            <Select value={branchId} onChange={(e) => setBranchId(e.target.value)} aria-label={t.ex_branch}>
              <option value="">{t.ex_unassigned}</option>
              {(branches.data ?? []).map((b) => (
                <option key={b.branchId} value={b.branchId}>{b.name}</option>
              ))}
            </Select>
          </Field>
          <div><SecondaryButton type="submit" disabled={!name.trim()}>{t.ex_addLocation}</SecondaryButton></div>
        </form>
        <form onSubmit={transfer} className="grid gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <p className="flex items-center gap-1.5 text-sm font-semibold">
            <Layers className="size-4 st-faint" aria-hidden />
            {t.ex_transferTitle}
          </p>
          <Field label={t.ex_itemId}><TextInput value={itemId} onChange={(e) => setItemId(e.target.value)} dir="ltr" className="tnum" maxLength={64} required /></Field>
          <Field label={t.ex_fromLocation}><TextInput value={fromId} onChange={(e) => setFromId(e.target.value)} dir="ltr" className="tnum" maxLength={64} required /></Field>
          <Field label={t.ex_toLocation}><TextInput value={toId} onChange={(e) => setToId(e.target.value)} dir="ltr" className="tnum" maxLength={64} required /></Field>
          <Field label={t.ex_quantity}><TextInput value={qty} onChange={(e) => setQty(e.target.value)} inputMode="decimal" dir="ltr" className="tnum" required /></Field>
          <Field label={t.lot}><TextInput value={lot} onChange={(e) => setLot(e.target.value)} maxLength={50} dir="ltr" className="tnum" /></Field>
          <div><SecondaryButton type="submit" disabled={!itemId.trim() || !fromId.trim() || !toId.trim() || !qty.trim()}>{t.ex_transfer}</SecondaryButton></div>
          <p className="text-xs st-faint">{t.ex_transferHint}</p>
        </form>
      </div>
    </Section>
  );
}

function ProcurementSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const branches = useApi<Branch[]>(`/orgs/${orgId}/branches`);
  const mutation = useMutation();
  const [itemId, setItemId] = useState('');
  const [qty, setQty] = useState('');
  const [branchId, setBranchId] = useState('');
  const [locationId, setLocationId] = useState('');

  async function create(event: FormEvent) {
    event.preventDefault();
    if (!itemId.trim() || !qty.trim()) return;
    const qtyNum = Number(qty);
    if (!Number.isFinite(qtyNum) || qtyNum <= 0) return;
    await mutation.run(
      () =>
        api(`/orgs/${orgId}/purchase-requests`, {
          method: 'POST',
          body: JSON.stringify({
            itemId: itemId.trim(), quantity: qtyNum, reason: null,
            branchId: branchId || null, locationId: locationId || null,
          }),
        }).then(() => { setItemId(''); setQty(''); setBranchId(''); setLocationId(''); }),
    );
  }

  return (
    <Section title={t.ex_procurement} hint={t.ex_procurementHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form onSubmit={create} className="grid gap-2 md:grid-cols-5">
        <Field label={t.ex_itemId}>
          <TextInput value={itemId} onChange={(e) => setItemId(e.target.value)} dir="ltr" className="tnum" maxLength={64} required />
        </Field>
        <Field label={t.ex_quantity}>
          <TextInput value={qty} onChange={(e) => setQty(e.target.value)} inputMode="decimal" dir="ltr" className="tnum" required />
        </Field>
        <Field label={t.ex_branch}>
          <Select value={branchId} onChange={(e) => setBranchId(e.target.value)} aria-label={t.ex_branch}>
            <option value="">{t.ex_central}</option>
            {(branches.data ?? []).map((b) => (
              <option key={b.branchId} value={b.branchId}>{b.name}</option>
            ))}
          </Select>
        </Field>
        <Field label={t.ex_locationId}>
          <TextInput value={locationId} onChange={(e) => setLocationId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <div className="flex items-end"><SecondaryButton type="submit" disabled={!itemId.trim() || !qty.trim()}>{t.ex_createRequest}</SecondaryButton></div>
      </form>
    </Section>
  );
}

// Feature 43: pending transfer inbox — the receiving branch (or an org-wide
// member) accepts, moving the case only on acceptance; declines keep it put.
function TransferSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const list = useApi<PendingTransfer[]>(`/orgs/${orgId}/enterprise/branch-transfers/pending`);
  const accept = useMutation();
  const decline = useMutation();
  const [declineId, setDeclineId] = useState<string | null>(null);
  const [declineReason, setDeclineReason] = useState('');

  return (
    <Section title={t.br43_pendingTransfers} hint={t.br43_pendingHint}>
      {accept.error ? <div className="mb-2"><ErrorBox error={accept.error} /></div> : null}
      {decline.error ? <div className="mb-2"><ErrorBox error={decline.error} /></div> : null}
      {list.loading && !list.data ? <Skeleton lines={3} /> : list.error && !list.data ? (
        isForbidden(list.error) ? (
          <Empty title={t.br43_pendingTransfers}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={list.error} onRetry={list.refresh} />
        )
      ) : !list.data || list.data.length === 0 ? <Empty title={t.br43_pendingTransfers}>{t.br43_noPendingTransfers}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {list.data.map((x) => (
            <li key={x.transferId} className={`${CARD} overflow-hidden`}>
              <div className="p-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className="tnum flex min-w-0 items-center gap-1.5 text-sm font-semibold">
                    <span className="shrink-0 rounded-full bg-[var(--surface-2)] px-2 py-0.5 text-[0.62rem] font-bold uppercase tracking-[0.06em] st-mute">{t.br43_case}</span>
                    <Link to={`/org/${orgId}/cases/${x.caseId}`} className="truncate font-mono text-[0.72rem] underline-offset-4 hover:underline" dir="ltr">{x.caseId.slice(0, 8)}</Link>
                  </p>
                  <Pill tone="warn">{t.br43_pending}</Pill>
                </div>
                <p className="tnum mt-2 flex flex-wrap items-center gap-1.5 text-xs">
                  <span className="rounded-full border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 font-semibold">{x.fromBranchName ?? '—'}</span>
                  <span aria-hidden className="st-faint rtl:rotate-180">→</span>
                  <span className="rounded-full border border-[var(--accent)] bg-[var(--accent-soft)] px-2 py-0.5 font-semibold text-[var(--accent-ink)] dark:text-[var(--accent)]">{x.toBranchName ?? '—'}</span>
                </p>
                <p className="mt-1.5 line-clamp-2 text-xs st-mute">{x.reason}</p>
                <p className="tnum mt-1 text-[0.65rem] st-faint" dir="ltr">{t.br43_requestedAt}: {formatDateTime(x.createdAtUtc, lang)}</p>
              </div>
              <div className="flex flex-wrap gap-1.5 border-t border-[var(--border)] bg-[var(--surface-tint)] p-2">
                <SecondaryButton type="button" disabled={accept.busy} onClick={() => void accept.run(() => api(`/branch-transfers/${x.transferId}/accept`, { method: 'POST' }), list.refresh)}>{t.br43_accept}</SecondaryButton>
                <SecondaryButton type="button" disabled={decline.busy} onClick={() => { setDeclineId(x.transferId); setDeclineReason(''); }}>{t.br43_decline}</SecondaryButton>
              </div>
            </li>
          ))}
        </ul>
      )}
      {declineId ? (
        <ReasonDialog
          title={t.br43_decline}
          reasonLabel={t.br43_declineReason}
          tooShortLabel={t.reasonTooShort}
          reason={declineReason}
          onReasonChange={setDeclineReason}
          confirmLabel={t.br43_decline}
          cancelLabel={t.cancel}
          busy={decline.busy}
          onConfirm={() => void decline.run(
            () => api(`/branch-transfers/${declineId}/decline`, {
              method: 'POST', body: JSON.stringify({ reason: declineReason.trim() }),
            }),
            () => { setDeclineId(null); list.refresh(); },
          )}
          onCancel={() => setDeclineId(null)}
        />
      ) : null}
    </Section>
  );
}

// Feature 43: cross-branch capacity — real rows only (active cases, active
// workcells, scheduled allocations inside the window). No targets/rankings.
function CapacitySection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const query = new URLSearchParams();
  if (from) query.set('from', from);
  if (to) query.set('to', to);
  const data = useApi<BranchCapacitySummary>(`/orgs/${orgId}/enterprise/branch-capacity${query.toString() ? `?${query.toString()}` : ''}`);
  const rows = data.data?.branches ?? [];
  const maxCases = Math.max(1, ...rows.map((b) => b.activeCases));
  return (
    <Section title={t.br43_capacity} hint={t.br43_capacityHint}>
      <div className="mb-3 flex max-w-lg flex-wrap items-end gap-2">
        <div className="w-40">
          <Field label={t.br43_from}><DateInput  value={from} onChange={(e) => setFrom(e.target.value)} className="tnum" /></Field>
        </div>
        <div className="w-40">
          <Field label={t.br43_to}><DateInput  value={to} onChange={(e) => setTo(e.target.value)} className="tnum" /></Field>
        </div>
        <SecondaryButton type="button" onClick={data.refresh}>{t.br43_apply}</SecondaryButton>
      </div>
      {data.loading && !data.data ? <Skeleton lines={3} /> : data.error && !data.data ? (
        isForbidden(data.error) ? (
          <Empty title={t.br43_capacity}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={data.error} onRetry={data.refresh} />
        )
      ) : !data.data || data.data.branches.length === 0 ? <Empty title={t.br43_capacity}>{t.ex_noBranches}</Empty> : (
        <>
          <div className="mb-2 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={t.br43_capacity}>
            <table className="tnum w-full border-collapse text-xs">
              <TableCaption>{t.br43_capacity}</TableCaption>
              <thead className="bg-[var(--surface-tint)]">
                <tr>
                  <th scope="col" className={TH}>{t.ex_branches}</th>
                  <th scope="col" className={`${TH} text-end`}>{t.br43_activeCases}</th>
                  <th scope="col" className={`${TH} text-end`}>{t.br43_workcells}</th>
                  <th scope="col" className={`${TH} text-end`}>{t.br43_scheduledAllocations}</th>
                  <th scope="col" className={TH}>{t.br43_from} → {t.br43_to}</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border)]">
                {data.data.branches.map((b) => (
                  <tr key={b.branchId} className="hover:bg-[var(--surface-tint)]">
                    <td className={TD}>
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="font-semibold">{b.branchName}</span>
                        {b.code ? <span className="rounded bg-[var(--surface-2)] px-1 font-mono text-[0.62rem] st-faint" dir="ltr">{b.code}</span> : null}
                        {b.noCapacity ? <Pill tone="warn">{t.br43_noCapacity}</Pill> : null}
                      </span>
                    </td>
                    <td className={`${TD} text-end`}>
                      <span className="inline-flex items-center justify-end gap-2">
                        <span className="hidden h-1.5 w-16 overflow-hidden rounded-full bg-[var(--surface-2)] sm:inline-block">
                          <span className="block h-full rounded-full bg-[var(--accent)]" style={{ width: `${Math.round((b.activeCases / maxCases) * 100)}%` }} />
                        </span>
                        <span className="font-semibold">{b.activeCases}</span>
                      </span>
                    </td>
                    <td className={`${TD} text-end`}>{b.workcellCount}</td>
                    <td className={`${TD} text-end`}>{b.scheduledAllocations}</td>
                    <td className={`${TD} font-mono text-[0.65rem] st-mute`} dir="ltr">{b.from} → {b.to}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="tnum text-xs st-faint">{serverText(t, data.data.noteCode, data.data.note)} · {t.br43_asOf} {formatDateTime(data.data.asOfUtc, lang)}</p>
        </>
      )}
    </Section>
  );
}

function FinanceSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const overview = useApi<Overview>(`/orgs/${orgId}/enterprise/overview`);
  const consolidated = useApi<BranchFinanceSummary>(`/orgs/${orgId}/enterprise/branch-finance`);
  return (
    <Section title={t.ex_finance} hint={t.ex_financeHint}>
      {overview.loading && !overview.data ? <Skeleton lines={3} /> : overview.error && !overview.data ? (
        isForbidden(overview.error) ? (
          <Empty title={t.ex_finance}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={overview.error} onRetry={overview.refresh} />
        )
      ) : overview.data ? (
        <>
          {overview.data.finance.length === 0 ? <Empty title={t.ex_finance}>{t.ex_noFinance}</Empty> : (
            <div className="mb-2 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={t.ex_finance}>
              <table className="tnum w-full border-collapse text-xs">
                <TableCaption>{t.ex_finance}</TableCaption>
                <thead className="bg-[var(--surface-tint)]">
                  <tr>
                    <th scope="col" className={TH}>{t.ex_branches}</th>
                    <th scope="col" className={TH}>{t.currency}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_invoiced}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_paid}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.ex_outstanding}</th>
                    <th scope="col" className={`${TH} text-end`}>#</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border)]">
                  {overview.data.finance.map((f, i) => (
                    <tr key={i} className="hover:bg-[var(--surface-tint)]">
                      <td className={`${TD} font-semibold`}>{f.branchId ? f.branchName : serverText(t, 'enterprise.label.unassigned', f.branchName)}</td>
                      <td className={`${TD} font-mono text-[0.68rem]`}>{f.currency}</td>
                      <td className={`${TD} text-end`}>{f.invoiced}</td>
                      <td className={`${TD} text-end`}>{f.paid}</td>
                      <td className={`${TD} text-end font-semibold`}>{f.outstanding}</td>
                      <td className={`${TD} text-end st-faint`}>{f.invoiceCount}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="tnum text-xs st-faint">{serverText(t, overview.data.financeNoteCode, overview.data.financeNote)}</p>
        </>
      ) : null}
      <div className="mt-4 border-t border-[var(--border)] pt-3">
        <h3 className="mb-2 text-sm font-semibold">{t.br43_consolidated}</h3>
        {consolidated.loading && !consolidated.data ? <Skeleton lines={2} /> : consolidated.error && !consolidated.data ? (
          isForbidden(consolidated.error) ? (
            <Empty title={t.br43_consolidated}>{t.errForbidden}</Empty>
          ) : (
            <ErrorBox error={consolidated.error} onRetry={consolidated.refresh} />
          )
        ) : !consolidated.data || consolidated.data.branches.length === 0 ? <Empty title={t.br43_consolidated}>{t.ex_noFinance}</Empty> : (
          <>
            <div className="mb-2 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)]" role="region" tabIndex={0} aria-label={t.br43_consolidated}>
              <table className="tnum w-full border-collapse text-xs">
                <TableCaption>{t.br43_consolidated}</TableCaption>
                <thead className="bg-[var(--surface-tint)]">
                  <tr>
                    <th scope="col" className={TH}>{t.ex_branches}</th>
                    <th scope="col" className={TH}>{t.currency}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.br43_invoiced}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.br43_paid}</th>
                    <th scope="col" className={`${TH} text-end`}>{t.br43_outstanding}</th>
                    <th scope="col" className={`${TH} text-end`}>#</th>
                    <th scope="col" className={`${TH} text-end`}>{t.status}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border)]">
                  {consolidated.data.branches.map((b, i) => (
                    <tr key={i} className="hover:bg-[var(--surface-tint)]">
                      <td className={TD}>
                        <span className="flex flex-wrap items-center gap-1.5">
                          <span className="font-semibold">{b.branchName}</span>
                          {b.code ? <span className="rounded bg-[var(--surface-2)] px-1 font-mono text-[0.62rem] st-faint" dir="ltr">{b.code}</span> : null}
                        </span>
                      </td>
                      <td className={`${TD} font-mono text-[0.68rem]`}>{b.currency}</td>
                      <td className={`${TD} text-end`}>{b.invoiced}</td>
                      <td className={`${TD} text-end`}>{b.paid}</td>
                      <td className={`${TD} text-end font-semibold`}>{b.outstanding}</td>
                      <td className={`${TD} text-end st-faint`}>{b.invoiceCount}</td>
                      <td className={`${TD} text-end`}>
                        <span className="inline-flex justify-end">
                          <ActiveChip active={b.isActive} label={b.isActive ? t.ex_active : t.ex_inactive} />
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="grid gap-2 sm:grid-cols-3">
              {consolidated.data.orgTotals.map((x) => (
                <div key={x.currency} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                  <p className="text-[0.62rem] font-bold uppercase tracking-[0.06em] st-faint">{t.br43_orgTotal} · <span className="font-mono" dir="ltr">{x.currency}</span></p>
                  <p className="tnum mt-1 text-xl font-bold leading-none">{x.outstanding}</p>
                  <p className="tnum mt-1 text-[0.65rem] st-faint">{t.br43_invoiced} {x.invoiced} · {t.br43_paid} {x.paid}</p>
                </div>
              ))}
            </div>
            {consolidated.data.truncated ? <p className="mt-1 text-xs st-faint">{t.br43_truncated}</p> : null}
            <p className="tnum mt-1 text-xs st-faint">{serverText(t, consolidated.data.noteCode, consolidated.data.note)} · {t.br43_asOf} {formatDateTime(consolidated.data.asOfUtc, lang)}</p>
          </>
        )}
      </div>
    </Section>
  );
}

function NetworkSection({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const overview = useApi<Overview>(`/orgs/${orgId}/enterprise/overview`);

  return (
    <Section title={t.ex_network} hint={t.ex_networkHint}>
      {overview.loading && !overview.data ? <Skeleton lines={3} /> : overview.error && !overview.data ? (
        isForbidden(overview.error) ? (
          <Empty title={t.ex_network}>{t.errForbidden}</Empty>
        ) : (
          <ErrorBox error={overview.error} onRetry={overview.refresh} />
        )
      ) : overview.data ? (
        <>
          <GroupHeading icon={<Building className="size-3.5" aria-hidden />} label={t.ex_branches} count={overview.data.branchesNetwork.length} />
          {overview.data.branchesNetwork.length === 0 ? <Empty title={t.ex_branches}>{t.empty}</Empty> : (
            <DirectoryTable
              label={t.ex_branches}
              columns={[t.ex_branches, t.ex_members]}
              rows={overview.data.branchesNetwork.map((b, i) => ({
                key: `${b.name}-${i}`,
                cells: [<span className="font-semibold">{b.name}</span>, b.memberCount],
              }))}
            />
          )}
          <GroupHeading icon={<Activity className="size-3.5" aria-hidden />} label={t.ex_suppliersNet} count={overview.data.suppliers.length} />
          {overview.data.suppliers.length === 0 ? <Empty title={t.ex_suppliersNet}>{t.empty}</Empty> : (
            <DirectoryTable
              label={t.ex_suppliersNet}
              columns={[t.ex_suppliersNet, t.ex_orders]}
              rows={overview.data.suppliers.map((s, i) => ({ key: `${s.name}-${i}`, cells: [<span className="font-semibold">{s.name}</span>, s.orderCount] }))}
            />
          )}
          <GroupHeading icon={<MapPin className="size-3.5" aria-hidden />} label={t.ex_clinicsNet} count={overview.data.clinics.length} />
          {overview.data.clinics.length === 0 ? <Empty title={t.ex_clinicsNet}>{t.empty}</Empty> : (
            <DirectoryTable
              label={t.ex_clinicsNet}
              columns={[t.ex_clinicsNet, t.ex_dentists, t.ex_activeCases]}
              rows={overview.data.clinics.map((c, i) => ({ key: `${c.name}-${i}`, cells: [<span className="font-semibold">{c.name}</span>, c.dentistCount, c.activeCaseCount] }))}
            />
          )}
          <GroupHeading icon={<Network className="size-3.5" aria-hidden />} label={t.ex_manufacturersNet} count={overview.data.manufacturers.length} />
          {overview.data.manufacturers.length === 0 ? <Empty title={t.ex_manufacturersNet}>{t.empty}</Empty> : (
            <DirectoryTable
              label={t.ex_manufacturersNet}
              columns={[t.ex_manufacturersNet]}
              rows={overview.data.manufacturers.map((m, i) => ({ key: `${m.name}-${i}`, cells: [<span className="font-semibold">{m.name}</span>] }))}
            />
          )}
        </>
      ) : null}
    </Section>
  );
}
