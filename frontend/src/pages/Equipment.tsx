// G14-S1: equipment registry + maintenance orders (REQ-EQP-01). Machines with
// model/serial/location/status; dated maintenance with Open→Done|Cancelled
// terminal states; overdue section from the server date. Same DTOs and guards
// as the API; permission-denied surfaces through ErrorBox, never hidden buttons.

import { useState } from 'react';
import type { FormEvent } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload } from '../api/client';
import { formatDateOnly, formatDateTime } from '../i18n/format';
import { useLang, tx } from '../i18n/lang';
import { ConfirmDialog, Dialog, Empty, ErrorBox, Field, Page, Pill, ReasonDialog, SecondaryButton, Section, Select, Skeleton, StatusText, statusText, TextInput } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button } from '../components/ui/button';
import { LearnLink } from '../components/LearnLink';
import { useApi } from '../components/useApi';
import { LinkedDocs } from './Knowledge';
import { FilterViews } from '../components/FilterViews';
import { csvCell, downloadCsvFile } from '../utils/csv';

// ---- Modern equipment-surface chrome (local to this page) ----------------
const panelCls = 'rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3';
const cardCls =
  'min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow] duration-[var(--dur-std)] ease-[var(--ease-out)]';
/** Machine status maps to one rail color: green / amber / neutral. */
const machineRail = (status: string) =>
  status === 'Active' ? 'bg-[var(--ok)]' : status === 'OutOfService' ? 'bg-[var(--warn)]' : 'bg-[var(--border-strong)]';

interface Machine {
  equipmentId: string;
  name: string;
  model: string | null;
  serial: string;
  location: string | null;
  status: string;
  statusReason: string | null;
  createdAtUtc: string;
  createdByMembershipId: string;
  lastCalibrationAt?: string | null;
  calibrationDueAt?: string | null;
  calibrationNote?: string | null;
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

interface AssetOption {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
}

// Batch75 T6: link an existing org asset as an equipment document. Search is
// the Asset Library contract (permission-gated server-side); only already
// visible files can be picked, and linking itself needs equipment.manage.
function LinkAssetDialog({ orgId, onClose, onLinked, linkAsset, busy }: {
  orgId: string;
  onClose: () => void;
  onLinked: () => void;
  linkAsset: (assetId: string) => Promise<void>;
  busy: boolean;
}) {
  const { t } = useLang();
  const [q, setQ] = useState('');
  const [applied, setApplied] = useState('');
  const results = useApi<{ items: AssetOption[]; total: number }>(
    applied
      ? `/orgs/${orgId}/assets?q=${encodeURIComponent(applied)}&page=1&pageSize=10`
      : null,
  );
  return (
    <Dialog title={t.linkAsset} onClose={onClose}>
      <form
        className="mb-2 flex gap-2"
        onSubmit={(e) => { e.preventDefault(); setApplied(q.trim()); }}
      >
        <div className="min-w-0 flex-1">
          <Field label={t.assetSearch}>
            <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} aria-label={t.assetSearch} />
          </Field>
        </div>
        <div className="flex items-end gap-2">
          <Button type="submit">{t.search}</Button>
          <SecondaryButton type="button" onClick={onClose}>{t.cancel}</SecondaryButton>
        </div>
      </form>
      {!applied ? (
        <Empty>{t.assetSearch}</Empty>
      ) : results.loading ? (
        <Skeleton lines={2} />
      ) : results.error ? (
        <ErrorBox error={results.error} onRetry={results.refresh} />
      ) : !results.data || results.data.items.length === 0 ? (
        <Empty>{t.noFiles}</Empty>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {results.data.items.map((a) => (
            <li key={a.assetId} className="flex min-h-[44px] items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
              <span className="tnum block min-w-0 truncate">{a.fileName}</span>
              <SecondaryButton
                type="button"
                disabled={busy}
                onClick={() => void linkAsset(a.assetId).then(() => onLinked())}
              >
                {t.linkAsset}
              </SecondaryButton>
            </li>
          ))}
        </ul>
      )}
    </Dialog>
  );
}

// Batch75 T9: copies the current filtered registry URL (refresh/share-safe).
// Clipboard denial fails silent: the button simply never confirms.
function CopyLinkButton() {
  const { t } = useLang();
  const [copied, setCopied] = useState(false);
  async function copy() {
    try {
      await navigator.clipboard.writeText(window.location.href);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      /* private-mode clipboard: no confirmation, no error */
    }
  }
  return (
    <SecondaryButton type="button" onClick={() => void copy()} aria-live="polite">
      {copied ? t.linkCopied : t.copyLink}
    </SecondaryButton>
  );
}

interface MaintenanceOrder {
  orderId: string;
  equipmentId: string;
  equipmentName: string;
  title: string;
  notes: string | null;
  dueDate: string;
  status: string;
  closeNote: string | null;
  createdAtUtc: string;
  closedAtUtc: string | null;
  createdByMembershipId: string;
  closedByMembershipId: string | null;
}

interface EquipmentAsset {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
  version: number;
}

export function EquipmentPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const [name, setName] = useState('');
  const [model, setModel] = useState('');
  const [serial, setSerial] = useState('');
  const [location, setLocation] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [outTarget, setOutTarget] = useState<Machine | null>(null);
  const [outReason, setOutReason] = useState('');
  const [retireTarget, setRetireTarget] = useState<Machine | null>(null);
  // URL-persisted registry filters (Cases/Queue/Desk pattern): share-safe.
  const [q, setQ] = useState(() => params.get('eqq') ?? '');
  const [statusFilter, setStatusFilter] = useState(() => params.get('eqstatus') ?? '');
  const [locFilter, setLocFilter] = useState(() => params.get('eqloc') ?? '');
  const appliedQ = params.get('eqq') ?? '';
  const appliedStatus = params.get('eqstatus') ?? '';
  const appliedLoc = params.get('eqloc') ?? '';
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? id.slice(0, 8) : '—');

  function commitFilters() {
    const next = new URLSearchParams(params);
    if (q.trim()) next.set('eqq', q.trim()); else next.delete('eqq');
    if (statusFilter) next.set('eqstatus', statusFilter); else next.delete('eqstatus');
    if (locFilter.trim()) next.set('eqloc', locFilter.trim()); else next.delete('eqloc');
    next.delete('eqpage');
    setParams(next);
  }

  function clearFilters() {
    setQ('');
    setStatusFilter('');
    setLocFilter('');
    const next = new URLSearchParams(params);
    next.delete('eqq');
    next.delete('eqstatus');
    next.delete('eqloc');
    setParams(next);
  }

  const hasActiveFilters = appliedQ !== '' || appliedStatus !== '' || appliedLoc !== '';

  const list = useApi<Machine[]>(
    `/orgs/${orgId}/equipment` +
    (appliedQ ? `?q=${encodeURIComponent(appliedQ)}` : '') +
    (appliedStatus ? `${appliedQ ? '&' : '?'}status=${encodeURIComponent(appliedStatus)}` : '') +
    (appliedLoc ? `${appliedQ || appliedStatus ? '&' : '?'}location=${encodeURIComponent(appliedLoc)}` : ''),
  );
  const overdue = useApi<MaintenanceOrder[]>(`/orgs/${orgId}/maintenance/overdue`);
  // Org-wide maintenance queue (bounded at 200 server-side; truncation disclosed).
  const [queueStatus, setQueueStatus] = useState(() => params.get('qstatus') ?? '');
  const [queueFrom, setQueueFrom] = useState(() => params.get('qfrom') ?? '');
  const [queueTo, setQueueTo] = useState(() => params.get('qto') ?? '');
  const appliedQStatus = params.get('qstatus') ?? '';
  const appliedQFrom = params.get('qfrom') ?? '';
  const appliedQTo = params.get('qto') ?? '';
  const queue = useApi<MaintenanceOrder[]>(
    `/orgs/${orgId}/maintenance` +
    (appliedQStatus || appliedQFrom || appliedQTo
      ? '?' + [
        appliedQStatus ? `status=${encodeURIComponent(appliedQStatus)}` : '',
        appliedQFrom ? `dueFrom=${encodeURIComponent(appliedQFrom)}` : '',
        appliedQTo ? `dueTo=${encodeURIComponent(appliedQTo)}` : '',
      ].filter(Boolean).join('&')
      : ''),
  );

  function commitQueue() {
    const next = new URLSearchParams(params);
    if (queueStatus) next.set('qstatus', queueStatus); else next.delete('qstatus');
    if (queueFrom) next.set('qfrom', queueFrom); else next.delete('qfrom');
    if (queueTo) next.set('qto', queueTo); else next.delete('qto');
    setParams(next);
  }

  async function register(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api(`/orgs/${orgId}/equipment`, {
        method: 'POST',
        body: JSON.stringify({ name, model: model || null, serial, location: location || null }),
      });
      setName('');
      setModel('');
      setSerial('');
      setLocation('');
      list.refresh();
      overdue.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function transition(path: string, body?: unknown) {
    setBusy(true);
    setError(null);
    try {
      await api(path, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) });
      list.refresh();
      overdue.refresh();
      queue.refresh();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  const [exportError, setExportError] = useState<unknown>(null);

  async function exportRegistry() {
    const rows = list.data ?? [];
    if (rows.length === 0) return;
    setExportError(null);
    try {
      const header = [t.equipmentName, t.equipmentModel, t.equipmentSerial, t.location, t.status, t.reason];
      const body = rows.map((m) => [csvCell(m.name), csvCell(m.model), csvCell(m.serial), csvCell(m.location), csvCell(m.status), csvCell(m.statusReason)]);
      downloadCsvFile('equipment-registry.csv', header, body);
    } catch (err) {
      setExportError(err);
    }
  }

  return (
    <Page title={t.equipment} eyebrow={t.navGroupProduction} description={<span className="tnum">{tx(t.totalCount, { count: list.data?.length ?? '—' })}</span>} actions={<LearnLink orgId={orgId ?? ''} journey="equipment" />}>
      <div className="flex flex-col gap-4">
        <Section title={t.overdueMaintenance} hint={t.overdueMaintenanceHint}>
          {overdue.loading ? (
            <Skeleton lines={2} />
          ) : overdue.error ? (
            <ErrorBox error={overdue.error} onRetry={overdue.refresh} />
          ) : !overdue.data || overdue.data.length === 0 ? (
            <Empty>{t.noMaintenance}</Empty>
          ) : (
            <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
              {overdue.data.map((o) => (
                <li
                  key={o.orderId}
                  className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-xs shadow-[var(--shadow-1)]"
                >
                  <span aria-hidden className="absolute inset-y-0 start-0 w-1 bg-[var(--err)]" />
                  <div className="flex items-start justify-between gap-2 ps-1.5">
                    <span className="min-w-0">
                      <span className="block truncate font-semibold">{o.title}</span>
                      <span className="tnum block truncate st-mute">{o.equipmentName}</span>
                      <span className="mt-1 block text-[0.6875rem] st-faint">{t.dueDate}</span>
                    </span>
                    <span className="tnum inline-flex shrink-0 items-center rounded-[var(--r-pill)] border border-[var(--err)] bg-[var(--surface)] px-2 py-0.5 text-[0.6875rem] font-semibold text-[var(--err)]">
                      {formatDateOnly(o.dueDate, lang)}
                    </span>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.registerEquipment} hint={t.registerEquipmentHint}>
          {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
          <form onSubmit={register} className={`flex max-w-3xl flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-end ${panelCls}`}>
            <div className="min-w-0 flex-1">
              <Field label={t.equipmentName}>
                <TextInput value={name} onChange={(e) => setName(e.target.value)} required maxLength={200} />
              </Field>
            </div>
            <div className="w-full sm:w-36">
              <Field label={t.equipmentModel}>
                <TextInput value={model} onChange={(e) => setModel(e.target.value)} maxLength={100} />
              </Field>
            </div>
            <div className="w-full sm:w-36">
              <Field label={t.equipmentSerial}>
                <TextInput value={serial} onChange={(e) => setSerial(e.target.value)} required maxLength={100} className="tnum" />
              </Field>
            </div>
            <div className="w-full sm:w-36">
              <Field label={t.equipmentLocation}>
                <TextInput value={location} onChange={(e) => setLocation(e.target.value)} maxLength={200} />
              </Field>
            </div>
            <Button type="submit" disabled={busy}>{t.registerEquipment}</Button>
          </form>
        </Section>

        <Section
          title={t.equipment}
          hint={`${list.data?.length ?? '—'}`}
          action={<CopyLinkButton />}
        >
          <form
            className={`mb-3 grid max-w-3xl gap-2.5 sm:grid-cols-3 ${panelCls}`}
            onSubmit={(e) => { e.preventDefault(); commitFilters(); }}
          >
            <Field label={t.search}>
              <TextInput value={q} onChange={(e) => setQ(e.target.value)} maxLength={100} aria-label={t.search} />
            </Field>
            <Field label={t.status}>
              <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)} aria-label={t.status}>
                <option value="">{t.allStatuses}</option>
                <option value="Active"><StatusText code="Active" /></option>
                <option value="OutOfService"><StatusText code="OutOfService" /></option>
                <option value="Retired"><StatusText code="Retired" /></option>
              </Select>
            </Field>
            <Field label={t.location}>
              <TextInput value={locFilter} onChange={(e) => setLocFilter(e.target.value)} maxLength={200} aria-label={t.location} />
            </Field>
            <div className="flex items-end gap-2 sm:col-span-3">
              <Button type="submit">{t.apply}</Button>
              <SecondaryButton type="button" disabled={!hasActiveFilters && q === '' && statusFilter === '' && locFilter === ''} onClick={clearFilters}>
                {t.resetFilters}
              </SecondaryButton>
              <SecondaryButton type="button" disabled={list.loading || !list.data || list.data.length === 0} onClick={() => void exportRegistry()}>
                {t.exportCsv}
              </SecondaryButton>
            </div>
          </form>
          <div className="mb-3">
            <FilterViews
              scope="equipment"
              current={() => ({ eqq: q.trim(), eqstatus: statusFilter, eqloc: locFilter.trim() })}
              onApply={(p) => {
                setQ(p.eqq ?? '');
                setStatusFilter(p.eqstatus ?? '');
                setLocFilter(p.eqloc ?? '');
                const next = new URLSearchParams(params);
                if ((p.eqq ?? '').trim()) next.set('eqq', (p.eqq ?? '').trim()); else next.delete('eqq');
                if (p.eqstatus) next.set('eqstatus', p.eqstatus); else next.delete('eqstatus');
                if ((p.eqloc ?? '').trim()) next.set('eqloc', (p.eqloc ?? '').trim()); else next.delete('eqloc');
                setParams(next);
              }}
            />
          </div>
          <div className="mb-3 flex flex-wrap gap-1.5" aria-label={t.equipment}>
            {(['Active', 'OutOfService', 'Retired'] as const).map((s) => {
              const n = (list.data ?? []).filter((m) => m.status === s).length;
              return (
                <button
                  key={s}
                  type="button"
                  aria-pressed={appliedStatus === s}
                  onClick={() => {
                    setStatusFilter(s);
                    const next = new URLSearchParams(params);
                    next.set('eqstatus', s);
                    setParams(next);
                  }}
                  aria-label={`${statusText(t as unknown as Record<string, unknown>, s)}: ${list.data ? n : '—'}`}
                  className={`inline-flex min-h-[44px] items-center rounded-[var(--r-pill)] border px-1 transition-colors duration-[var(--dur-std)] ${appliedStatus === s ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-transparent hover:bg-[var(--surface-tint)]'}`}
                >
                  <Pill tone={s === 'Active' ? 'ok' : s === 'Retired' ? 'mute' : 'warn'}>
                    <StatusText code={s} />: {list.data ? n : '—'}
                  </Pill>
                </button>
              );
            })}
            <Pill tone={(overdue.data?.length ?? 0) > 0 ? 'err' : 'mute'}>
              {t.overdueMaintenance}: {overdue.data ? overdue.data.length : '—'}
            </Pill>
          </div>
          {exportError ? <div className="mb-2"><ErrorBox error={exportError} /></div> : null}
          {list.loading ? (
            <Skeleton lines={3} />
          ) : list.error ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : !list.data || list.data.length === 0 ? (
            <Empty>{t.noEquipment}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {list.data.map((m) => (
                <li key={m.equipmentId} className={`relative overflow-hidden ${cardCls} p-3 text-sm`}>
                  <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${machineRail(m.status)}`} />
                  <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                    <button
                      type="button"
                      onClick={() => setSelectedId(selectedId === m.equipmentId ? null : m.equipmentId)}
                      aria-expanded={selectedId === m.equipmentId}
                      className="min-w-0 flex-1 text-start"
                    >
                      <span className="flex flex-wrap items-center gap-1.5">
                        <span className="block truncate font-semibold">{m.name}</span>
                        <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem] font-semibold" dir="ltr">
                          {m.serial}
                        </span>
                      </span>
                      <span className="tnum mt-1 flex flex-wrap items-center gap-1.5 text-[0.6875rem] st-faint">
                        {m.model ? <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5">{m.model}</span> : null}
                        {m.location ? (
                          <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5">{m.location}</span>
                        ) : null}
                      </span>
                    </button>
                    <span className="flex shrink-0 items-center gap-1.5">
                      <Pill tone={m.status === 'Active' ? 'ok' : m.status === 'Retired' ? 'mute' : 'warn'}>
                        <StatusText code={m.status} />
                      </Pill>
                    </span>
                  </div>
                  {m.statusReason ? (
                    <p className="mt-1 truncate text-xs st-faint ps-1.5">{t.reason}: {m.statusReason}</p>
                  ) : null}
                  <p className="tnum mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-[0.6875rem] st-faint ps-1.5">
                    <span>{t.registeredBy}: {memberName(m.createdByMembershipId)}</span>
                    <Link
                      to={`/org/${orgId}/audit?resourceKind=equipment&resourceId=${m.equipmentId}`}
                      className="font-semibold underline-offset-4 hover:text-[var(--accent-ink)] hover:underline"
                    >
                      {t.audit}
                    </Link>
                  </p>
                  {m.status !== 'Retired' ? (
                    <div className="mt-2 flex flex-wrap gap-1.5 border-t border-[var(--border)] pt-2">
                      {m.status === 'Active' ? (
                        <Button variant="outline" size="sm" disabled={busy} onClick={() => { setOutTarget(m); setOutReason(''); }}>
                          {t.outOfService}
                        </Button>
                      ) : (
                        <Button variant="outline" size="sm" disabled={busy} onClick={() => void transition(`/equipment/${m.equipmentId}/return-to-service`)}>
                          {t.returnToService}
                        </Button>
                      )}
                      <Button
                        variant="ghost"
                        size="sm"
                        className="text-[var(--err)] hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
                        disabled={busy}
                        onClick={() => setRetireTarget(m)}
                      >
                        {t.retire}
                      </Button>
                    </div>
                  ) : null}
                  {selectedId === m.equipmentId ? (
                    <>
                      <MachineCalibration machine={m} onChanged={list.refresh} />
                      <MachineMaintenance
                      orgId={orgId ?? ''}
                      equipmentId={m.equipmentId}
                      memberName={memberName}
                      onChanged={() => { overdue.refresh(); queue.refresh(); }}
                    />
                    </>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.maintenanceQueue} hint={`${queue.data?.length ?? '—'}`}>
          <form
            className={`mb-3 grid max-w-3xl gap-2.5 sm:grid-cols-4 ${panelCls}`}
            onSubmit={(e) => { e.preventDefault(); commitQueue(); }}
          >
            <Field label={t.status}>
              <Select value={queueStatus} onChange={(e) => setQueueStatus(e.target.value)} aria-label={t.status}>
                <option value="">{t.allStatuses}</option>
                <option value="Open"><StatusText code="Open" /></option>
                <option value="Done"><StatusText code="Done" /></option>
                <option value="Cancelled"><StatusText code="Cancelled" /></option>
              </Select>
            </Field>
            <Field label={t.fromDate}>
              <DateInput  value={queueFrom} onChange={(e) => setQueueFrom(e.target.value)} dir="ltr" className="tnum" aria-label={t.fromDate} />
            </Field>
            <Field label={t.toDate}>
              <DateInput  value={queueTo} onChange={(e) => setQueueTo(e.target.value)} dir="ltr" className="tnum" aria-label={t.toDate} />
            </Field>
            <div className="flex items-end gap-2">
              <Button type="submit">{t.apply}</Button>
            </div>
          </form>
          {queue.loading ? (
            <Skeleton lines={3} />
          ) : queue.error ? (
            <ErrorBox error={queue.error} onRetry={queue.refresh} />
          ) : !queue.data || queue.data.length === 0 ? (
            <Empty>{t.noMaintenance}</Empty>
          ) : (
            <>
              <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                {queue.data.map((o) => (
                  <li key={o.orderId} className={`relative overflow-hidden ${cardCls} p-3 text-xs`}>
                    <span
                      aria-hidden
                      className={`absolute inset-y-0 start-0 w-1 ${o.status === 'Done' ? 'bg-[var(--ok)]' : o.status === 'Open' ? 'bg-[var(--warn)]' : 'bg-[var(--border-strong)]'}`}
                    />
                    <div className="flex flex-wrap items-start justify-between gap-2 ps-1.5">
                      <span className="min-w-0">
                        <span className="block truncate font-semibold">{o.title}</span>
                        <span className="tnum block truncate st-mute">{o.equipmentName}</span>
                        <span className="tnum mt-1 block truncate text-[0.6875rem] st-faint">
                          {t.createdBy}: {memberName(o.createdByMembershipId)}
                        </span>
                      </span>
                      <span className="flex shrink-0 flex-col items-end gap-1">
                        <Pill tone={o.status === 'Open' ? 'warn' : o.status === 'Done' ? 'ok' : 'mute'}>
                          <StatusText code={o.status} />
                        </Pill>
                        <span className="tnum inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-1.5 py-0.5 text-[0.6875rem]">
                          {formatDateOnly(o.dueDate, lang)}
                        </span>
                      </span>
                    </div>
                  </li>
                ))}
              </ul>
              {queue.data.length >= 200 ? (
                <p className="tnum mt-2 text-xs st-mute" role="status">{t.queueTruncated}</p>
              ) : null}
            </>
          )}
        </Section>

        <ScheduleSection orgId={orgId ?? ''} />
      </div>

      {outTarget ? (
        <ReasonDialog
          title={t.outOfService}
          reasonLabel={t.reason}
          tooShortLabel={t.reasonTooShort}
          reason={outReason}
          onReasonChange={setOutReason}
          confirmLabel={t.outOfService}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const target = outTarget;
            const text = outReason.trim();
            setOutTarget(null);
            void transition(`/equipment/${target.equipmentId}/out-of-service`, { reason: text });
          }}
          onCancel={() => setOutTarget(null)}
        />
      ) : null}
      {retireTarget ? (
        <ConfirmDialog
          title={t.retire}
          body={<span className="tnum">{retireTarget.name} · {retireTarget.serial}</span>}
          confirmLabel={t.retire}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => {
            const target = retireTarget;
            setRetireTarget(null);
            void transition(`/equipment/${target.equipmentId}/retire`, { reason: null });
          }}
          onCancel={() => setRetireTarget(null)}
        />
      ) : null}
    </Page>
  );
}

// Batch75 T4: upcoming maintenance grouped by calendar week. Purely stored
// DueDates (server-filtered window); the ISO week ranges are grouping labels,
// never invented recurrence.
function ScheduleSection({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const today = new Date();
  const iso = (d: Date) => d.toISOString().slice(0, 10);
  const from = iso(today);
  const toDate = new Date(today.getTime() + 30 * 86400000);
  const to = iso(toDate);
  const upcoming = useApi<MaintenanceOrder[]>(
    `/orgs/${orgId}/maintenance?status=Open&dueFrom=${from}&dueTo=${to}`,
  );

  const weeks = new Map<string, { label: string; orders: MaintenanceOrder[] }>();
  for (const o of upcoming.data ?? []) {
    const d = new Date(`${o.dueDate}T00:00:00Z`);
    if (Number.isNaN(d.getTime())) continue;
    const monday = new Date(d);
    monday.setUTCDate(d.getUTCDate() - ((d.getUTCDay() + 6) % 7));
    const sunday = new Date(monday.getTime() + 6 * 86400000);
    const key = `${iso(monday)} – ${iso(sunday)}`;
    const entry = weeks.get(key) ?? {
      label: `${formatDateOnly(iso(monday), lang)} – ${formatDateOnly(iso(sunday), lang)}`,
      orders: [],
    };
    entry.orders.push(o);
    weeks.set(key, entry);
  }

  return (
    <Section title={t.scheduleTitle} hint={`${upcoming.data?.length ?? '—'}`}>
      {upcoming.loading ? (
        <Skeleton lines={2} />
      ) : upcoming.error ? (
        <ErrorBox error={upcoming.error} onRetry={upcoming.refresh} />
      ) : weeks.size === 0 ? (
        <Empty>{t.noUpcoming}</Empty>
      ) : (
        <div className="flex flex-col gap-3">
          {[...weeks.entries()].map(([week, group]) => (
            <div key={week} className="overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
              <p className="tnum flex items-center justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-[0.6875rem] font-semibold st-mute">
                <span>{group.label}</span>
                <span className="inline-flex items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-2 py-0.5 text-[0.6875rem] font-semibold text-[var(--accent-ink)]">
                  {group.orders.length}
                </span>
              </p>
              <ul className="flex flex-col divide-y divide-[var(--border)]">
                {group.orders.map((o) => (
                  <li key={o.orderId} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
                    <span className="min-w-0">
                      <span className="block truncate font-semibold">{o.title}</span>
                      <span className="tnum block truncate st-faint">{o.equipmentName}</span>
                    </span>
                    <span className="tnum inline-flex shrink-0 items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 text-[0.6875rem] font-semibold">
                      {formatDateOnly(o.dueDate, lang)}
                    </span>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </Section>
  );
}

/** Batch84: recorded calibration only — dates + evidence reference, never
 *  enforcement or metrology claims. Unknown due date renders as unknown. */
function MachineCalibration({ machine, onChanged }: {
  machine: Machine;
  onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const [due, setDue] = useState('');
  const [note, setNote] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState(false);

  async function record(event: React.FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api(`/equipment/${machine.equipmentId}/calibration`, {
        method: 'POST',
        body: JSON.stringify({
          calibratedAt: new Date().toISOString(),
          dueAt: due || null,
          note: note.trim() || null,
        }),
      });
      setDue('');
      setNote('');
      setDone(true);
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="mt-2 border-t border-[var(--border)] pt-2">
      <div className="flex flex-wrap items-center gap-1.5 text-xs">
        <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 st-mute">
          {t.calibration}:
          <span className="tnum font-semibold">{machine.lastCalibrationAt ? formatDateTime(machine.lastCalibrationAt, lang) : t.calibrationUnknown}</span>
        </span>
        <span className="inline-flex items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] px-2 py-0.5 st-mute">
          {t.calibrationDue}:
          <span className="tnum font-semibold">{machine.calibrationDueAt ? formatDateOnly(machine.calibrationDueAt, lang) : t.calibrationUnknown}</span>
        </span>
        {machine.calibrationNote ? <span className="truncate st-faint">{machine.calibrationNote}</span> : null}
      </div>
      <form onSubmit={record} className={`mt-1.5 flex flex-col gap-1.5 sm:flex-row ${panelCls}`}>
        <DateInput  value={due} onChange={(e) => setDue(e.target.value)} aria-label={t.calibrationDue} dir="ltr" className="tnum flex-1 text-xs" />
        <TextInput value={note} onChange={(e) => setNote(e.target.value)} placeholder={t.calibrationNotePh} maxLength={500} aria-label={t.calibrationNotePh} className="flex-[2] text-xs" />
        <Button variant="secondary" size="sm" type="submit" disabled={busy}>{t.recordCalibration}</Button>
      </form>
      {done ? <p className="mt-1 text-xs st-mute">{t.calibrationRecorded}</p> : null}
      {error ? <div className="mt-1"><ErrorBox error={error} /></div> : null}
      <LinkedDocs targetKind="Equipment" targetId={machine.equipmentId} />
    </div>
  );
}

function MachineMaintenance({ orgId, equipmentId, memberName, onChanged }: {
  orgId: string;
  equipmentId: string;
  memberName: (id?: string | null) => string;
  onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const list = useApi<MaintenanceOrder[]>(`/equipment/${equipmentId}/maintenance`);
  const docs = useApi<EquipmentAsset[]>(`/equipment/${equipmentId}/assets`);
  const [title, setTitle] = useState('');
  const [notes, setNotes] = useState('');
  const [dueDate, setDueDate] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [closing, setClosing] = useState<{ id: string; kind: 'complete' | 'cancel' } | null>(null);
  const [note, setNote] = useState('');
  const [linkOpen, setLinkOpen] = useState(false);
  const [unlinkTarget, setUnlinkTarget] = useState<EquipmentAsset | null>(null);

  async function schedule(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api(`/equipment/${equipmentId}/maintenance`, {
        method: 'POST',
        body: JSON.stringify({ title, notes: notes || null, dueDate }),
      });
      setTitle('');
      setNotes('');
      setDueDate('');
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function close() {
    if (!closing || busy) return;
    const target = closing;
    setClosing(null);
    setBusy(true);
    setError(null);
    try {
      await api(`/maintenance/${target.id}/${target.kind}`, {
        method: 'POST',
        body: JSON.stringify({ note: note.trim() }),
      });
      setNote('');
      list.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function downloadAsset(assetId: string, fileName: string) {
    setBusy(true);
    setError(null);
    try {
      const blob = await apiDownload(`/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = fileName;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      setTimeout(() => URL.revokeObjectURL(url), 5000);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function previewAsset(assetId: string) {
    setBusy(true);
    setError(null);
    try {
      const blob = await apiDownload(`/files/${assetId}/content`);
      const url = URL.createObjectURL(blob);
      window.open(url, '_blank', 'noopener');
      setTimeout(() => URL.revokeObjectURL(url), 60000);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function linkAsset(assetId: string) {
    setBusy(true);
    setError(null);
    try {
      await api(`/equipment/${equipmentId}/assets`, {
        method: 'POST',
        body: JSON.stringify({ assetId }),
      });
      docs.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  async function unlinkAsset(assetId: string) {
    setBusy(true);
    setError(null);
    try {
      await api(`/equipment/${equipmentId}/assets/${assetId}`, { method: 'DELETE' });
      setUnlinkTarget(null);
      docs.refresh();
      onChanged();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="mt-3 border-t border-[var(--border)] pt-2.5">
      <p className="mb-2 text-[0.8125rem] font-semibold">{t.maintenance}</p>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      <form onSubmit={schedule} className={`mb-2.5 flex max-w-3xl flex-col gap-2 sm:flex-row sm:flex-wrap sm:items-end ${panelCls}`}>
        <div className="min-w-0 flex-1">
          <Field label={t.maintenanceTitle}>
            <TextInput value={title} onChange={(e) => setTitle(e.target.value)} required maxLength={200} />
          </Field>
        </div>
        <div className="w-full sm:w-40">
          <Field label={t.dueDate}>
            <DateInput  value={dueDate} onChange={(e) => setDueDate(e.target.value)} required dir="ltr" className="tnum" />
          </Field>
        </div>
        <div className="min-w-0 flex-1">
          <Field label={t.note}>
            <TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} />
          </Field>
        </div>
        <Button type="submit" disabled={busy}>{t.scheduleMaintenance}</Button>
      </form>
      {list.loading ? (
        <Skeleton lines={2} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={list.refresh} />
      ) : !list.data || list.data.length === 0 ? (
        <Empty>{t.noMaintenance}</Empty>
      ) : (
        <ul className="flex flex-col gap-1.5">
          {list.data.map((o) => (
            <li key={o.orderId} className="relative flex min-h-[44px] flex-wrap items-center justify-between gap-2 overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 ps-3 text-xs">
              <span
                aria-hidden
                className={`absolute inset-y-0 start-0 w-1 ${o.status === 'Done' ? 'bg-[var(--ok)]' : o.status === 'Open' ? 'bg-[var(--warn)]' : 'bg-[var(--border-strong)]'}`}
              />
              <span className="min-w-0">
                <span className="tnum block truncate font-semibold">{o.title} · {formatDateOnly(o.dueDate, lang)}</span>
                <span className="mt-0.5 flex flex-wrap items-center gap-1.5">
                  <Pill tone={o.status === 'Open' ? 'warn' : o.status === 'Done' ? 'ok' : 'mute'}>
                    <StatusText code={o.status} />
                  </Pill>
                </span>
                <span className="mt-0.5 block truncate text-xs st-faint">
                  {[o.notes, o.closeNote].filter(Boolean).join(' · ')}
                </span>
                <span className="tnum mt-0.5 block truncate text-xs st-faint">
                  {t.createdBy}: {memberName(o.createdByMembershipId)}
                  {o.closedByMembershipId && o.closedByMembershipId !== o.createdByMembershipId
                    ? ` · ${memberName(o.closedByMembershipId)}` : ''}
                  {o.closedAtUtc ? ` · ${formatDateTime(o.closedAtUtc, lang)}` : ''}
                </span>
              </span>
              {o.status === 'Open' ? (
                <span className="flex items-center gap-1.5">
                  <Button variant="outline" size="sm" disabled={busy} onClick={() => { setNote(''); setClosing({ id: o.orderId, kind: 'complete' }); }}>
                    {t.markDone}
                  </Button>
                  <Button variant="ghost" size="sm" disabled={busy} onClick={() => { setNote(''); setClosing({ id: o.orderId, kind: 'cancel' }); }}>
                    {t.cancel}
                  </Button>
                </span>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      {closing ? (
        <ReasonDialog
          title={closing.kind === 'complete' ? t.markDone : t.cancel}
          reasonLabel={t.note}
          tooShortLabel={t.reasonTooShort}
          reason={note}
          onReasonChange={setNote}
          confirmLabel={closing.kind === 'complete' ? t.markDone : t.cancel}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => void close()}
          onCancel={() => setClosing(null)}
        />
      ) : null}
      <div className="mt-3 border-t border-[var(--border)] pt-2.5">
        <div className="mb-2 flex items-center justify-between gap-2">
          <p className="text-[0.8125rem] font-semibold">{t.documents}</p>
          <SecondaryButton type="button" disabled={busy} onClick={() => setLinkOpen(true)}>
            {t.linkAsset}
          </SecondaryButton>
        </div>
        {docs.loading ? (
          <Skeleton lines={1} />
        ) : docs.error ? (
          <ErrorBox error={docs.error} onRetry={docs.refresh} />
        ) : !docs.data || docs.data.length === 0 ? (
          <Empty>{t.noFiles}</Empty>
        ) : (
          <ul className="flex flex-col gap-1.5">
            {docs.data.map((a) => (
              <li key={a.assetId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
                <span className="flex min-w-0 items-center gap-1.5">
                  <span className="tnum inline-flex shrink-0 items-center rounded-[var(--r-pill)] bg-[var(--accent-soft)] px-1.5 py-0.5 text-[0.6875rem] font-semibold text-[var(--accent-ink)]">
                    v{a.version}
                  </span>
                  <span className="tnum block min-w-0 truncate font-semibold">{a.fileName}</span>
                </span>
                <span className="flex shrink-0 items-center gap-1">
                  {(a.contentType.startsWith('image/') || a.contentType === 'application/pdf') ? (
                    <Button variant="outline" size="sm" disabled={busy} onClick={() => void previewAsset(a.assetId)}>
                      {t.preview}
                    </Button>
                  ) : null}
                  <Button variant="outline" size="sm" disabled={busy} onClick={() => void downloadAsset(a.assetId, a.fileName)}>
                    {t.download}
                  </Button>
                  <Button
                    variant="ghost"
                    size="sm"
                    className="text-[var(--err)] hover:bg-[var(--err-soft)] hover:text-[var(--err)]"
                    disabled={busy}
                    onClick={() => setUnlinkTarget(a)}
                  >
                    {t.unlink}
                  </Button>
                </span>
              </li>
            ))}
          </ul>
        )}
      </div>
      {linkOpen ? (
        <LinkAssetDialog orgId={orgId} onClose={() => setLinkOpen(false)} onLinked={() => { docs.refresh(); }} linkAsset={linkAsset} busy={busy} />
      ) : null}
      {unlinkTarget ? (
        <ConfirmDialog
          title={t.unlink}
          body={<span className="tnum">{unlinkTarget.fileName}</span>}
          confirmLabel={t.unlink}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => void unlinkAsset(unlinkTarget.assetId)}
          onCancel={() => setUnlinkTarget(null)}
        />
      ) : null}
    </div>
  );
}
