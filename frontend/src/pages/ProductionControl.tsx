// Phase 29: Production Control Tower — read-only operational command view over
// real production tasks, accepted cases and active quality holds. Metrics are
// computed by the server (ct-metrics-v1); this page never writes.

import { useEffect, useRef, useState } from 'react';
import { Download, X } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { apiDownload, ApiError } from '../api/client';
import { useAuth } from '../auth/session';
import { Button } from '@/components/ui/button';
import { Empty, ErrorBox, Field, Page, Pill, Section, Select, Skeleton, TextInput, Pager } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatCount, formatDateOnly, formatDateTime } from '../i18n/format';
import { useLang, type Lang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';

interface Metric {
  key: string; label: string; value: number; unit: string; basis: string;
  window: string; availability: string; limitation?: string | null; drilldown: string;
}
interface FlowRow { status: string; count: number; overdue: number; unassigned: number; oldestAgeDays: number; total: number }
interface QueueRow { key: string; membershipId?: string | null; total: number; overdue: number; blocked: number; oldestAgeDays: number }
interface WorkItemRow {
  taskId: string; caseId: string; caseNumber: string; caseStatus: string; taskTitle: string;
  kind: string; status: string; priority: string; assignedMembershipId?: string | null;
  dueDate?: string | null; createdAtUtc: string; startedAtUtc?: string | null;
  ageDays: number; statusNote?: string | null; branchId?: string | null; reasons: string[];
}
interface BlockerRow {
  holdId: string; scopeKind: string; scopeId: string; caseId?: string | null;
  caseNumber?: string | null; reason: string; createdAtUtc: string; ageDays: number;
}
interface BranchRow {
  branchId?: string | null; name: string; open: number; waiting: number; active: number;
  blocked: number; overdue: number; dueSoon: number; completedInPeriod: number; accessible: boolean;
}
interface RecentRow { kind: string; caseId?: string | null; caseNumber?: string | null; title?: string | null; atUtc: string }
interface TrendPoint { date: string; completedTasks: number; acceptedCases: number }
interface DataQuality {
  missingDueDateCases: number; missingBranchCases: number; unassignedOpenTasks: number;
  missingDueDateOpenTasks: number; codes: string[];
}
interface Overview {
  scope: { orgId: string; branchId?: string | null; businessDate: string };
  dueSoonDays: number; periodDays: number; metrics: Metric[]; flow: FlowRow[]; queues: QueueRow[];
  attention: WorkItemRow[]; blockers: BlockerRow[]; branches: BranchRow[]; recent: RecentRow[];
  trend: TrendPoint[]; trendNote: string;
  dataQuality: DataQuality; generatedAtUtc: string; dataSource: string; refreshMode: string;
  definitionVersion: string; timeZone: string;
}
interface WorkPage { items: WorkItemRow[]; total: number; page: number; pageSize: number; state: string; generatedAtUtc: string }
interface CaseRow {
  caseId: string; caseNumber: string; status: string; priority: string; dueDate?: string | null;
  branchId?: string | null; branchName?: string | null; openTaskCount: number; totalTaskCount: number; ageDays: number;
}
interface CasePage { items: CaseRow[]; total: number; page: number; pageSize: number; state: string; generatedAtUtc: string }
interface Member { membershipId: string; userName: string; status: string }
interface BranchRef { branchId: string; name: string; isActive: boolean }

const CARD_KEYS = [
  'work.open', 'work.waiting', 'work.active', 'work.blocked',
  'work.overdue', 'work.due-soon', 'work.completed', 'cases.active',
];

function tr(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function metricKey(key: string): string {
  return key.replaceAll('.', '_').replaceAll('-', '_');
}

function metricLabel(t: Dict, metric: Metric): string {
  const k = `ctM_${metricKey(metric.key)}`;
  const v = tr(t, k);
  return v === k ? metric.label : v;
}

function metricDefinition(t: Dict, metric: Metric): string {
  const k = `ctD_${metricKey(metric.key)}`;
  const v = tr(t, k);
  return v === k ? metric.basis : v;
}

function stateLabel(t: Dict, state: string): string {
  // The work-items API accepts "open" (Open + InProgress + Blocked) but the
  // Control Tower dictionary has no ctState_open key; reuse the exact card label.
  if (state === 'open') return t.ctOpenWork;
  const k = `ctState_${state}`;
  const v = tr(t, k);
  return v === k ? state : v;
}

/** Flow rows carry ProductionTaskStatus names; the work-items endpoint only
 * accepts its own states. Cancelled has no matching queue, so no drill. */
function flowDrillState(status: string): string | null {
  const map: Record<string, string> = {
    Open: 'open',
    InProgress: 'active',
    Blocked: 'blocked',
    Completed: 'completed',
  };
  return map[status] ?? null;
}

function cardDrill(metric: Metric): string {
  // The work.open metric counts Open + InProgress + Blocked but the server
  // advertises "waiting" (Open only). Drill to the state that matches the count.
  return metric.key === 'work.open' ? 'open' : metric.drilldown;
}

function statusLabel(t: Dict, status: string): string {
  const k = `ctS_${status}`;
  const v = tr(t, k);
  return v === k ? status : v;
}

function reasonLabel(t: Dict, reason: string): string {
  const k = `ctReason_${reason}`;
  const v = tr(t, k);
  return v === k ? reason : v;
}

function qualityLabel(t: Dict, code: string): string {
  const k = `ctQ_${code.replaceAll('.', '_').replaceAll('-', '_')}`;
  const v = tr(t, k);
  return v === k ? code : v;
}

function dueText(t: Dict, lang: Lang, value?: string | null): string {
  return value ? formatDateOnly(value, lang) : t.ctNoDue;
}

export function ProductionControlPage() {
  const { orgId } = useParams();
  const { t, lang } = useLang();
  const [branchId, setBranchId] = useState('');
  const [periodDays, setPeriodDays] = useState(30);
  const [dueSoonDays, setDueSoonDays] = useState(3);
  const [drill, setDrill] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [size, setSize] = useState(25);
  const [exporting, setExporting] = useState(false);
  const [actionError, setActionError] = useState<unknown>(null);
  const [tick, setTick] = useState(() => Date.now());

  useEffect(() => {
    const timer = window.setInterval(() => setTick(Date.now()), 60_000);
    return () => window.clearInterval(timer);
  }, []);

  // Hand-rolled drawer (not the shared Dialog): close on Escape so keyboard
  // users get the same contract as every Confirm/Reason dialog. Focus moves
  // into the drawer on open (close button) and returns to the invoking
  // control on close so keyboard users are never dropped at the root.
  const drawerPanelRef = useRef<HTMLElement>(null);
  const drawerCloseRef = useRef<HTMLButtonElement>(null);
  const drawerReturnFocus = useRef<Element | null>(null);
  useEffect(() => {
    if (!drill) return;
    drawerReturnFocus.current = document.activeElement;
    const frame = window.requestAnimationFrame(() => drawerCloseRef.current?.focus());
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setDrill(null);
    };
    document.addEventListener('keydown', onKey);
    return () => {
      window.cancelAnimationFrame(frame);
      document.removeEventListener('keydown', onKey);
      const target = drawerReturnFocus.current;
      if (target instanceof HTMLElement && document.contains(target)) target.focus();
    };
  }, [drill]);

  const branchOptions = useApi<BranchRef[]>(`/orgs/${orgId}/branches`);
  const members = useApi<Member[]>(`/orgs/${orgId}/members`);
  // Export requires production.export on the server; the UI disables the
  // action with a reason instead of offering a button that always 403s. Until
  // the permission read lands (or on a roster 403) optimistic true matches the
  // shell's behavior and the server stays authoritative.
  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const scopeDenied = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const hasPerm = (perm: string) => {
    if (effPerms.data) return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
    if (scopeDenied) return false;
    return true;
  };
  const canExport = hasPerm('production.export');

  const params = new URLSearchParams();
  if (branchId) params.set('branchId', branchId);
  params.set('days', String(periodDays));
  params.set('dueSoonDays', String(dueSoonDays));
  const scopeQuery = params.toString();

  const overview = useApi<Overview>(`/orgs/${orgId}/production-control/overview?${scopeQuery}`);
  const isCaseDrill = drill === 'cases' || drill === 'casesOverdue';
  const isBlockerDrill = drill === 'blockers';
  const work = useApi<WorkPage>(drill && !isCaseDrill && !isBlockerDrill
    ? `/orgs/${orgId}/production-control/work-items?state=${drill}&search=${encodeURIComponent(search)}&page=${page}&pageSize=${size}&${scopeQuery}`
    : null);
  const cases = useApi<CasePage>(isCaseDrill
    ? `/orgs/${orgId}/production-control/cases?state=${drill === 'casesOverdue' ? 'overdue' : 'active'}&search=${encodeURIComponent(search)}&page=${page}&pageSize=${size}&${scopeQuery}`
    : null);

  const data = overview.data;
  const nameById = new Map((members.data ?? []).map((m) => [m.membershipId, m.userName]));
  const cardMetrics = (data?.metrics ?? []).filter((m) => CARD_KEYS.includes(m.key));
  const fixedBranch = data?.scope.branchId ?? null;
  const activeBranchName = fixedBranch
    ? (branchOptions.data ?? []).find((b) => b.branchId === fixedBranch)?.name ?? fixedBranch
    : t.ctAllBranches;

  function openDrill(next: string) {
    setDrill(next); setPage(1); setSearch('');
  }

  function selectBranch(value: string) {
    setBranchId(value); setDrill(null); setPage(1); setSearch('');
  }

  async function exportView() {
    if (!drill || isBlockerDrill || !canExport) return;
    setExporting(true); setActionError(null);
    try {
      const grain = isCaseDrill ? 'case' : 'work';
      const state = isCaseDrill
        ? (drill === 'casesOverdue' ? 'overdue' : 'active')
        : drill;
      const blob = await apiDownload(
        `/orgs/${orgId}/production-control/export?grain=${grain}&state=${state}`
        + `&search=${encodeURIComponent(search)}&${scopeQuery}`);
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `production-control-${grain}-${state}.csv`;
      document.body.appendChild(anchor);
      anchor.click();
      anchor.remove();
      URL.revokeObjectURL(url);
    } catch (cause) { setActionError(cause); } finally { setExporting(false); }
  }

  if (overview.loading && !data) {
    return <Page title={t.ctTitle} eyebrow={t.ctEyebrow}><Skeleton lines={10} /></Page>;
  }
  if (!data) {
    return <Page title={t.ctTitle} eyebrow={t.ctEyebrow}><ErrorBox error={overview.error} onRetry={overview.refresh} /></Page>;
  }

  const drillTitle = drill ? stateLabel(t, drill) : '';
  const drillTotal = isCaseDrill ? (cases.data?.total ?? 0) : (work.data?.total ?? 0);
  const drillPages = Math.max(1, Math.ceil(drillTotal / size));
  const stale = tick - Date.parse(data.generatedAtUtc) > 5 * 60 * 1000;
  const trendMax = Math.max(1, ...data.trend.map((p) => p.completedTasks));

  return (
    <Page
      title={t.ctTitle}
      eyebrow={t.ctEyebrow}
      description={t.ctHint}
      actions={
        <div className="flex min-w-0 flex-wrap items-center gap-2 text-xs">
          <Pill tone="info">{activeBranchName}</Pill>
          <Pill tone="info"><span title={data.refreshMode}>{t.ctLive}</span></Pill>
          <span className="tnum min-w-0 break-words st-mute" dir="ltr">{data.dataSource} · {data.definitionVersion}</span>
          {stale ? <Pill tone="warn">{t.ctStale}</Pill> : null}
          <span className="tnum st-mute">{t.ctUpdated}: {formatDateTime(data.generatedAtUtc, lang)}</span>
          <Link to={`/org/${orgId}/production-planning`}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
            {t.po_openWorkspace}
          </Link>
          <Button type="button" variant="secondary" size="sm" onClick={() => overview.refresh()} className="min-h-[44px]">
            {t.ctRefresh}
          </Button>
        </div>
      }
    >
      <div className="mb-3 grid grid-cols-2 gap-2.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:flex sm:flex-wrap sm:items-end sm:gap-3">
        {fixedBranch ? null : (
          <div className="col-span-2 min-w-0 sm:col-span-1 sm:w-auto">
            <Field label={t.ctBranch}>
              <Select value={branchId} onChange={(e) => selectBranch(e.target.value)} className="sm:w-auto">
                <option value="">{t.ctAllBranches}</option>
                {(branchOptions.data ?? []).filter((b) => b.isActive).map((b) => (
                  <option key={b.branchId} value={b.branchId}>{b.name}</option>
                ))}
              </Select>
            </Field>
          </div>
        )}
        <div className="min-w-0 sm:w-auto">
          <Field label={t.ctPeriod}>
            <Select value={periodDays} onChange={(e) => { setPeriodDays(Number(e.target.value)); setPage(1); }} className="sm:w-auto">
              <option value={7}>{t.ctDays7}</option>
              <option value={30}>{t.ctDays30}</option>
              <option value={90}>{t.ctDays90}</option>
            </Select>
          </Field>
        </div>
        <div className="min-w-0 sm:w-auto">
          <Field label={t.ctDueSoon}>
            <Select value={dueSoonDays} onChange={(e) => { setDueSoonDays(Number(e.target.value)); setPage(1); }} className="sm:w-auto">
              <option value={3}>{t.ctDays3}</option>
              <option value={7}>{t.ctDays7}</option>
              <option value={14}>{t.ctDays14}</option>
            </Select>
          </Field>
        </div>
        <div className="col-span-2 min-w-0 text-xs st-mute sm:col-span-1 sm:ms-auto">
          <p className="break-words">{t.ctSourceLive}</p>
          <p className="break-words">{t.ctDefinitionVersion}: {data.definitionVersion} · {data.timeZone}</p>
        </div>
      </div>

      {actionError ? <div className="mb-3"><ErrorBox error={actionError} /></div> : null}
      {overview.error ? <div className="mb-3"><ErrorBox error={overview.error} onRetry={overview.refresh} /></div> : null}

      <div className="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-4">
        {cardMetrics.map((metric) => {
          const target = cardDrill(metric);
          return (
          <button key={metric.key} type="button" onClick={() => openDrill(target)}
            aria-pressed={drill === target}
            className={`flex min-h-[44px] w-full min-w-0 flex-col rounded-[var(--r-md)] border bg-[var(--surface)] p-3 text-start shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform,background-color] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-safe:hover:-translate-y-0.5 hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] ${
              drill === target
                ? 'border-[var(--accent)] bg-[var(--accent-soft)] ring-1 ring-[var(--accent)]'
                : 'border-[var(--border)]'
            }`}>
            <span className="flex w-full items-start justify-between gap-2">
              <span className="min-w-0 break-words text-xs leading-snug st-mute">{metricLabel(t, metric)}</span>
              <span className="tnum shrink-0 text-2xl font-semibold leading-none tabular-nums">{formatCount(metric.value, lang)}</span>
            </span>
            <span className="mt-1 line-clamp-2 block break-words text-xs st-faint">{metricDefinition(t, metric)}</span>
            <span className="mt-1 block break-words text-xs st-faint">
              {metric.unit === 'tasks' ? t.ctUnitTasks
                : metric.unit === 'cases' ? t.ctUnitCases
                  : t.ctUnitHolds} · {t.ctAsOf} {formatDateOnly(data.scope.businessDate, lang)}
            </span>
          </button>
          );
        })}
      </div>

      {data.dataQuality.codes.length > 0 ? (
        <p className="mt-2 text-xs text-[var(--warn)]">{t.ctPartial}</p>
      ) : null}

      <div className="mt-4 grid gap-4 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <Section title={t.ctFlow} hint={t.ctFlowHint}>
          <ul className="flex flex-col gap-2">
            {data.flow.map((row) => {
              const drillState = flowDrillState(row.status);
              return (
                <li key={row.status}>
                  <button type="button" disabled={!drillState}
                    onClick={drillState ? () => openDrill(drillState) : undefined}
                    aria-pressed={drillState ? drill === drillState : undefined}
                    className={`min-h-[44px] w-full rounded-[var(--r-sm)] px-1 py-1 text-start ${drillState ? '' : 'cursor-default'}`}>
                    <span className="flex flex-wrap items-center justify-between gap-2 text-sm">
                      <span className="font-medium">{statusLabel(t, row.status)}</span>
                      <span className="tnum tabular-nums">{formatCount(row.count, lang)}</span>
                    </span>
                    <span className="mt-1 block h-2 w-full overflow-hidden rounded bg-[var(--surface-tint)]">
                      <span className="block h-full rounded bg-[var(--accent)]"
                        style={{ width: `${totalOpenAll(row.total) === 0 ? 0 : Math.round((row.count / totalOpenAll(row.total)) * 100)}%` }} />
                    </span>
                    <span className="tnum mt-1 block text-xs st-faint">
                      {t.ctM_work_overdue}: {formatCount(row.overdue, lang)} · {t.ctM_work_unassigned}: {formatCount(row.unassigned, lang)} · {t.ctAge}: {formatCount(row.oldestAgeDays, lang)}
                    </span>
                  </button>
                </li>
              );
            })}
          </ul>
          <p className="mt-2 text-[0.7rem] st-faint">{t.ctFlowNoStages}</p>
        </Section>

        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.ctQueues} hint={t.ctQueuesHint}>
            {data.queues.length === 0 ? <Empty>{t.ctNoItems}</Empty> : (
              <ul className="flex flex-col gap-1.5 text-sm">
                {data.queues.map((q) => (
                  <li key={q.membershipId ?? 'unassigned'}
                    className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--border)] pb-1">
                    <span className="min-w-0 break-words">
                      {q.membershipId ? nameById.get(q.membershipId) ?? q.membershipId.slice(0, 8) : t.ctQueueUnassigned}
                    </span>
                    <span className="tnum min-w-0 break-words text-xs st-mute tabular-nums">
                      {formatCount(q.total, lang)} · {t.ctM_work_overdue}: {formatCount(q.overdue, lang)} · {t.ctM_work_blocked}: {formatCount(q.blocked, lang)} · {t.ctAge}: {formatCount(q.oldestAgeDays, lang)}
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.ctDataQuality} hint={t.ctDataQualityHint}>
            {data.dataQuality.codes.length === 0 ? <Empty>{t.ctNoItems}</Empty> : (
              <ul className="flex flex-col gap-1 text-sm">
                {data.dataQuality.codes.map((code) => (
                  <li key={code} className="flex items-center justify-between gap-2">
                    <span className="min-w-0 break-words">{qualityLabel(t, code)}</span>
                    <span className="tnum shrink-0 tabular-nums">{formatCount(qualityCount(data.dataQuality, code), lang)}</span>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </div>
      </div>

      <div className="mt-4">
        <Section title={t.ctTrend} hint={t.ctTrendHint}>
          {data.trend.length === 0 ? <Empty>{t.ctNoItems}</Empty> : (
            <>
              <div tabIndex={0} role="region" aria-label={t.ctTrend} className="overflow-x-auto pb-1">
                <div role="img" aria-label={`${t.ctTrend}: ${t.ctTrendCompleted}`}
                  className="flex h-20 min-w-full items-end gap-[2px]">
                  {data.trend.map((point) => (
                    <div key={point.date} className="min-w-[3px] flex-1 rounded-t bg-[var(--accent)]"
                      style={{ height: `${Math.max(point.completedTasks > 0 ? 6 : 1, Math.round((point.completedTasks / trendMax) * 100))}%` }}
                      title={`${formatDateOnly(point.date, lang)}: ${t.ctTrendCompleted} ${formatCount(point.completedTasks, lang)} · ${t.ctTrendAccepted} ${formatCount(point.acceptedCases, lang)}`} />
                  ))}
                </div>
              </div>
              <div className="tnum mt-1 flex flex-wrap justify-between gap-x-2 gap-y-0.5 text-xs st-faint">
                <span>{data.trend[0] ? formatDateOnly(data.trend[0].date, lang) : ''}</span>
                <span>{t.ctTrendCompleted}: {formatCount(data.trend.reduce((sum, p) => sum + p.completedTasks, 0), lang)}</span>
                <span>{data.trend[data.trend.length - 1] ? formatDateOnly(data.trend[data.trend.length - 1].date, lang) : ''}</span>
              </div>
              <details className="mt-2 text-xs">
                <summary className="min-h-[44px] cursor-pointer py-2 st-mute">{t.ctTrendTable}</summary>
                <div tabIndex={0} className="table-scroll">
                <table className="mt-1 w-full min-w-[24rem]">
                  <thead>
                    <tr className="text-xs st-mute">
                      <th scope="col" className="py-1 text-start">{t.ctDue}</th>
                      <th scope="col" className="py-1 text-end">{t.ctTrendCompleted}</th>
                      <th scope="col" className="py-1 text-end">{t.ctTrendAccepted}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.trend.map((point) => (
                      <tr key={point.date} className="border-t border-[var(--border)]">
                        <td className="py-0.5">{formatDateOnly(point.date, lang)}</td>
                        <td className="tnum py-0.5 text-end tabular-nums">{formatCount(point.completedTasks, lang)}</td>
                        <td className="tnum py-0.5 text-end tabular-nums">{formatCount(point.acceptedCases, lang)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                </div>
              </details>
            </>
          )}
        </Section>
      </div>

      <div className="mt-4 grid gap-4 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <Section title={t.ctAttention} hint={t.ctAttentionHint}>
          {data.attention.length === 0 ? <Empty>{t.ctNoAttention}</Empty> : (
            <ul className="flex flex-col gap-2">
              {data.attention.map((item) => (
                <li key={item.taskId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <Link to={`/org/${orgId}/cases/${item.caseId}`} className="inline-flex min-h-[44px] items-center text-sm font-medium underline">
                      {item.caseNumber}
                    </Link>
                    <div className="flex flex-wrap gap-1">
                      {item.reasons.map((r) => (
                        <Pill key={r} tone={r === 'overdue' || r === 'blocked' ? 'warn' : 'mute'}>
                          {reasonLabel(t, r)}
                        </Pill>
                      ))}
                    </div>
                  </div>
                  <p className="mt-1 break-words text-xs st-mute">{item.taskTitle}</p>
                  <p className="tnum mt-1 break-words text-xs st-faint">
                    {t.ctDue}: {dueText(t, lang, item.dueDate)} · {t.ctStatus}: {statusLabel(t, item.status)}
                    {' · '}{t.ctAssignee}: {item.assignedMembershipId
                      ? nameById.get(item.assignedMembershipId) ?? item.assignedMembershipId.slice(0, 8)
                      : t.ctUnassigned}
                  </p>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.ctBlockers} hint={t.ctBlockersHint}>
          {data.blockers.length === 0 ? <Empty>{t.ctNoBlockers}</Empty> : (
            <ul className="flex flex-col gap-1.5 text-sm">
              {data.blockers.map((b) => (
                <li key={b.holdId} className="border-b border-[var(--border)] pb-1">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    {b.caseId ? (
                      <Link to={`/org/${orgId}/cases/${b.caseId}`} className="inline-flex min-h-[44px] items-center underline">{b.caseNumber}</Link>
                    ) : <span className="st-mute">{b.scopeKind}</span>}
                    <span className="tnum text-xs st-mute tabular-nums" title={t.ctHoldAge}>{formatCount(b.ageDays, lang)}</span>
                  </div>
                  <p className="mt-0.5 break-words text-xs st-mute">{b.reason}</p>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      <div className="mt-4 grid gap-4 xl:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <Section title={t.ctBranches} hint={t.ctBranchesHint}>
          <div tabIndex={0} className="table-scroll">
            <table className="w-full min-w-[36rem] text-sm">
              <thead>
                <tr className="text-start text-xs st-mute">
                  <th scope="col" className="py-1 text-start">{t.ctBranch}</th>
                  <th scope="col" className="py-1 text-end">{t.ctM_work_open}</th>
                  <th scope="col" className="py-1 text-end">{t.ctM_work_waiting}</th>
                  <th scope="col" className="py-1 text-end">{t.ctM_work_blocked}</th>
                  <th scope="col" className="py-1 text-end">{t.ctM_work_overdue}</th>
                  <th scope="col" className="py-1 text-end">{t.ctM_work_completed}</th>
                </tr>
              </thead>
              <tbody>
                {data.branches.map((b) => (
                  <tr key={b.branchId ?? 'none'} className="border-t border-[var(--border)]">
                    <td className="py-1">
                      {b.branchId && !fixedBranch ? (
                        <button type="button" className="min-h-[44px] underline" onClick={() => selectBranch(b.branchId!)}>
                          {b.branchId ? b.name : t.ctUnassignedBranch}
                        </button>
                      ) : (b.branchId ? b.name : t.ctUnassignedBranch)}
                    </td>
                    <td className="tnum py-1 text-end tabular-nums">{formatCount(b.open, lang)}</td>
                    <td className="tnum py-1 text-end tabular-nums">{formatCount(b.waiting, lang)}</td>
                    <td className="tnum py-1 text-end tabular-nums">{formatCount(b.blocked, lang)}</td>
                    <td className="tnum py-1 text-end tabular-nums">{formatCount(b.overdue, lang)}</td>
                    <td className="tnum py-1 text-end tabular-nums">{formatCount(b.completedInPeriod, lang)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>

        <Section title={t.ctRecent} hint={t.ctRecentHint}>
          {data.recent.length === 0 ? <Empty>{t.ctNoRecent}</Empty> : (
            <ul className="flex flex-col gap-1.5 text-sm">
              {data.recent.map((r, i) => (
                <li key={`${r.kind}-${r.caseNumber}-${i}`} className="flex flex-col gap-0.5 border-b border-[var(--border)] pb-1 sm:flex-row sm:items-start sm:justify-between sm:gap-2">
                  <div className="min-w-0">
                    <p className="break-words sm:truncate">{r.title ?? (r.kind === 'case.accepted' ? `+ ${r.caseNumber}` : r.kind)}</p>
                    {r.caseId ? (
                      <Link to={`/org/${orgId}/cases/${r.caseId}`} className="text-xs underline st-mute">
                        {r.caseNumber}
                      </Link>
                    ) : null}
                  </div>
                  <span className="tnum shrink-0 text-xs st-faint sm:whitespace-nowrap sm:text-[0.7rem]">{formatDateTime(r.atUtc, lang)}</span>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      {drill ? (
        <div className="fixed inset-0 z-40 bg-[color-mix(in_srgb,black_42%,transparent)]" role="presentation" onClick={() => setDrill(null)}>
          <aside
            ref={drawerPanelRef}
            className="absolute inset-y-0 end-0 flex w-full max-w-2xl flex-col overflow-hidden rounded-s-[var(--r-lg)] border-s border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-2)]"
            role="dialog" aria-modal="true" aria-label={drillTitle}
            onClick={(e) => e.stopPropagation()}
          >
            <header className="sticky top-0 z-20 flex flex-wrap items-start justify-between gap-2 border-b border-[var(--border)] bg-[var(--surface)] p-3">
              <div className="min-w-0">
                <p className="eyebrow">{t.ctOpenWork}</p>
                <h2 className="truncate text-lg font-semibold">{drillTitle}</h2>
                <p className="text-xs st-mute">
                  <span className="tnum tabular-nums">{formatCount(drillTotal, lang)}</span> · {t.ctDefinitionVersion} {data.definitionVersion}
                </p>
              </div>
              <div className="flex min-w-0 max-w-full flex-wrap items-center justify-end gap-1.5">
                {!isBlockerDrill ? (
                  <>
                    <Button type="button" variant="secondary" size="sm" disabled={exporting || !canExport}
                      title={!canExport ? t.ctNoAccess : undefined}
                      aria-describedby={!canExport ? 'ct-export-denied' : undefined}
                      className="min-h-[44px]"
                      onClick={() => void exportView()}>
                      <Download aria-hidden className="h-4 w-4" />
                      {exporting ? t.ctExporting : t.ctExport}
                    </Button>
                    {!canExport ? (
                      <span id="ct-export-denied" className="min-w-0 max-w-full text-xs st-mute sm:max-w-[12rem]">{t.ctNoAccess}</span>
                    ) : null}
                  </>
                ) : null}
                <button ref={drawerCloseRef} type="button" onClick={() => setDrill(null)}
                  aria-label={t.ctClose} title={t.ctClose}
                  className="inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] text-[var(--ink-2)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                  <X aria-hidden className="h-5 w-5" />
                </button>
              </div>
            </header>

            {isBlockerDrill ? (
              <div className="min-h-0 flex-1 overflow-y-auto p-3">
                {data.blockers.length === 0 ? <Empty>{t.ctNoBlockers}</Empty> : (
                  <div tabIndex={0} className="table-scroll">
                  <table className="w-full min-w-[28rem] text-sm">
                    <thead>
                      <tr className="text-start text-xs st-mute">
                        <th scope="col" className="py-1 text-start">{t.ctCase}</th>
                        <th scope="col" className="py-1 text-start">{t.ctHoldReason}</th>
                        <th scope="col" className="py-1 text-end">{t.ctHoldAge}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {data.blockers.map((b) => (
                        <tr key={b.holdId} className="border-t border-[var(--border)]">
                          <td className="py-1">
                            {b.caseId ? <Link className="inline-flex min-h-[44px] items-center underline" to={`/org/${orgId}/cases/${b.caseId}`}>{b.caseNumber}</Link> : '—'}
                          </td>
                          <td className="py-1">{b.reason}</td>
                          <td className="tnum py-1 text-end tabular-nums">{formatCount(b.ageDays, lang)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                  </div>
                )}
              </div>
            ) : (
              <>
                <div className="border-b border-[var(--border)] bg-[var(--surface)] p-3">
                  <TextInput value={search} placeholder={t.ctSearchPh} aria-label={t.ctSearch}
                    onChange={(e) => { setSearch(e.target.value); setPage(1); }} />
                </div>
                <div className="min-h-0 flex-1 overflow-y-auto p-3">
                  {isCaseDrill ? (
                    (cases.loading && !cases.data) ? <Skeleton lines={5} />
                      : cases.error ? <ErrorBox error={cases.error} onRetry={cases.refresh} />
                      : !cases.data || cases.data.items.length === 0 ? (
                      <Empty>{t.ctNoItems}</Empty>
                    ) : (
                      <div tabIndex={0} className="table-scroll">
                      <table className="w-full min-w-[34rem] text-sm">
                        <thead>
                          <tr className="text-start text-xs st-mute">
                            <th scope="col" className="py-1 text-start">{t.ctCase}</th>
                            <th scope="col" className="py-1 text-start">{t.ctStatus}</th>
                            <th scope="col" className="py-1 text-start">{t.ctDue}</th>
                            <th scope="col" className="py-1 text-end">{t.ctTask}</th>
                            <th scope="col" className="py-1 text-end">{t.ctAge}</th>
                          </tr>
                        </thead>
                        <tbody>
                          {cases.data.items.map((row) => (
                            <tr key={row.caseId} className="border-t border-[var(--border)]">
                              <td className="py-1">
                                <Link className="inline-flex min-h-[44px] items-center underline" to={`/org/${orgId}/cases/${row.caseId}`}>{row.caseNumber}</Link>
                              </td>
                              <td className="py-1">{statusLabel(t, row.status)}</td>
                              <td className="py-1">{dueText(t, lang, row.dueDate)}</td>
                              <td className="tnum py-1 text-end tabular-nums">{formatCount(row.openTaskCount, lang)}/{formatCount(row.totalTaskCount, lang)}</td>
                              <td className="tnum py-1 text-end tabular-nums">{formatCount(row.ageDays, lang)}</td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                      </div>
                    )
                  ) : (work.loading && !work.data) ? <Skeleton lines={5} /> : work.error ? (
                    <ErrorBox error={work.error} onRetry={work.refresh} />
                  ) : !work.data || work.data.items.length === 0 ? (
                    <Empty>{t.ctNoItems}</Empty>
                  ) : (
                    <div tabIndex={0} className="table-scroll">
                    <table className="w-full min-w-[38rem] text-sm">
                      <thead>
                        <tr className="text-start text-xs st-mute">
                          <th scope="col" className="py-1 text-start">{t.ctCase}</th>
                          <th scope="col" className="py-1 text-start">{t.ctTask}</th>
                          <th scope="col" className="py-1 text-start">{t.ctStatus}</th>
                          <th scope="col" className="py-1 text-start">{t.ctAssignee}</th>
                          <th scope="col" className="py-1 text-start">{t.ctDue}</th>
                          <th scope="col" className="py-1 text-end">{t.ctAge}</th>
                        </tr>
                      </thead>
                      <tbody>
                        {work.data.items.map((row) => (
                          <tr key={row.taskId} className="border-t border-[var(--border)]">
                            <td className="py-1">
                              <Link className="inline-flex min-h-[44px] items-center underline" to={`/org/${orgId}/cases/${row.caseId}`}>{row.caseNumber}</Link>
                            </td>
                            <td className="max-w-[14rem] truncate py-1" title={row.taskTitle}>{row.taskTitle}</td>
                            <td className="py-1">{statusLabel(t, row.status)}</td>
                            <td className="py-1">
                              {row.assignedMembershipId
                                ? nameById.get(row.assignedMembershipId) ?? row.assignedMembershipId.slice(0, 8)
                                : t.ctUnassigned}
                            </td>
                            <td className="py-1">{dueText(t, lang, row.dueDate)}</td>
                            <td className="tnum py-1 text-end tabular-nums">{formatCount(row.ageDays, lang)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                    </div>
                  )}
                </div>
                <footer className="sticky bottom-0 z-20 border-t border-[var(--border)] bg-[var(--surface)]/95 p-2 backdrop-blur">
                  <Pager page={page} pages={drillPages} size={size}
                    prevLabel={t.ctPrev} nextLabel={t.ctNext} sizeLabel={t.ctRows}
                    onPrev={() => setPage((p) => Math.max(1, p - 1))}
                    onNext={() => setPage((p) => Math.min(drillPages, p + 1))}
                    onSizeChange={(next) => { setSize(next); setPage(1); }} />
                </footer>
              </>
            )}
          </aside>
        </div>
      ) : null}
    </Page>
  );
}

function totalOpenAll(total: number): number {
  return total;
}

function qualityCount(dq: DataQuality, code: string): number {
  return code === 'cases.missing-due-date' ? dq.missingDueDateCases
    : code === 'cases.missing-branch' ? dq.missingBranchCases
      : code === 'tasks.unassigned' ? dq.unassignedOpenTasks
        : code === 'tasks.missing-due-date' ? dq.missingDueDateOpenTasks
          : 0;
}
