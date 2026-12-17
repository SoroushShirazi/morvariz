// CAD/CAM production visualization workspace. Real backend composition only:
// production tasks + recorded operations, design handoffs, case assets,
// equipment/workcell registry, inventory movements and quality evidence.
// Task and operation write actions call the same endpoints the case page uses;
// no live machine telemetry is shown or implied.

import { lazy, Suspense, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { useLang, tx, type Lang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import type { Dict } from '../i18n/strings';
import { formatCount, formatDateOnly, formatDateTime } from '../i18n/format';
import { priorityLabel } from '../components/statusLabels';
import {
  Button, Dialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select,
  Skeleton, StatusText, TextInput,
} from '../components/ui';
import { Box } from 'lucide-react';
import { useApi } from '../components/useApi';
import { api } from '../api/client';
import { useAuth } from '../auth/session';

const CadCamPreview = lazy(() =>
  import('../studio/CadCamPreview').then((m) => ({ default: m.CadCamPreview })),
);

interface Overview {
  total: number; open: number; inProgress: number; blocked: number;
  completed: number; cancelled: number; reworkActive: number;
}

interface DesignReference {
  handoffId: string; assetId: string; fileName: string | null; contentType: string | null;
  assetVersion: number; sourceRevisionNumber: number | null; status: string;
  createdAtUtc: string; isStale: boolean; latestCaseAssetVersion: number;
}

interface OperationSummary {
  total: number; pending: number; inProgress: number; done: number; skipped: number;
  currentType: string | null; lastActivityAtUtc: string | null;
}

interface QualitySummary {
  inspections: number; latestVerdict: string | null; latestAtUtc: string | null;
  failures: number; activeHolds: number;
}

interface MaterialSummary {
  movements: number; lastItemName: string | null; lastLot: string | null; lastAtUtc: string | null;
}

interface Blocker {
  code: string; severity: string; detail: string | null;
  recordKind: string | null; recordId: string | null; href: string;
}

interface JobSummary {
  taskId: string; caseId: string;
  caseNumber: string | null; caseStatus: string | null; casePriority: string | null;
  title: string; kind: string; status: string; taskPriority: string;
  assignedMembershipId: string | null; assignedTo: string | null; dueDate: string | null;
  createdAtUtc: string; startedAtUtc: string | null; completedAtUtc: string | null;
  statusNote: string | null; lineCount: number; restorationSummary: string | null;
  teeth: string | null; designReference: DesignReference | null;
  operations: OperationSummary;
  equipmentId: string | null; equipmentName: string | null; equipmentStatus: string | null;
  workcellId: string | null; workcellName: string | null;
  quality: QualitySummary | null; materials: MaterialSummary | null;
  blockers: Blocker[]; lastActivityAtUtc: string; writesBlocked: boolean;
}

interface PageResult {
  overview: Overview; items: JobSummary[]; total: number; page: number; pageSize: number;
  generatedAtUtc: string; unavailable: string[];
}

interface CaseLine {
  caseLineId: string; tooth: string; shade: string; material: string | null;
  quantity: number; itemName: string | null; unitRole: string | null;
}

interface OperationRow {
  operationId: string; type: string; status: string;
  equipmentId: string | null; equipmentName: string | null;
  operatorMembershipId: string | null; operatorName: string | null;
  startedAtUtc: string | null; completedAtUtc: string | null;
  outcome: string | null; movementId: string | null; createdAtUtc: string;
}

interface AssetRow {
  assetId: string; fileName: string; contentType: string; sizeBytes: number;
  sha256: string; version: number; role: string | null;
  uploadedByMembershipId: string; uploadedBy: string | null;
  createdAtUtc: string; isManufacturingSource: boolean;
}

interface InspectionRow {
  inspectionId: string; verdict: string; taskId: string | null; reason: string | null;
  inspectorMembershipId: string; inspectorName: string | null; createdAtUtc: string;
}

interface HoldRow {
  holdId: string; scopeKind: string; scopeId: string; reason: string; createdAtUtc: string;
}

interface MaterialRow {
  movementId: string; itemId: string; sku: string; itemName: string; unit: string;
  quantity: number; type: string; lot: string | null; expiryDate: string | null;
  taskId: string | null; createdAtUtc: string;
}

interface TimelineRow {
  kind: string; action: string; actorMembershipId: string | null;
  actorName: string | null; detail: string | null; atUtc: string;
}

interface JobDetail {
  summary: JobSummary; patientRef: string | null; clinicName: string | null;
  lines: CaseLine[]; operations: OperationRow[]; handoffs: DesignReference[];
  assets: AssetRow[]; inspections: InspectionRow[]; holds: HoldRow[];
  materials: MaterialRow[]; timeline: TimelineRow[]; unavailable: string[];
}

type Tone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';

function jobTone(status: string): Tone {
  switch (status) {
    case 'Completed': return 'ok';
    case 'InProgress': return 'info';
    case 'Blocked': return 'err';
    case 'Cancelled': return 'mute';
    default: return 'warn';
  }
}

function operationTone(status: string): Tone {
  switch (status) {
    case 'Done': return 'ok';
    case 'InProgress': return 'info';
    case 'Skipped': return 'mute';
    default: return 'warn';
  }
}

function verdictTone(verdict: string): Tone {
  return verdict === 'Fail' ? 'err' : 'ok';
}

function OperationStatus({ status }: { status: string }) {
  const { t } = useLang();
  const label = status === 'Pending' ? t.pvPending : status === 'Skipped' ? t.pvSkipped : <StatusText code={status} />;
  return <Pill tone={operationTone(status)}>{label}</Pill>;
}

function blockerLabel(t: Dict, code: string): string {
  switch (code) {
    case 'task.blocked': return t.pvBlockerTaskBlocked;
    case 'organization.suspended': return t.pvBlockerOrgSuspended;
    case 'quality.hold-active': return t.pvBlockerHoldActive;
    case 'quality.failed-without-rework': return t.pvBlockerFailedNoRework;
    case 'handoff.missing': return t.pvBlockerHandoffMissing;
    case 'handoff.newer-version': return t.pvBlockerDesignStale;
    case 'equipment.out-of-service': return t.pvBlockerEquipmentDown;
    case 'assets.missing': return t.pvBlockerAssetsMissing;
    default: return code;
  }
}

function timelineAction(t: Dict, lang: Lang, action: string): string {
  switch (action) {
    case 'task.created': return t.evCreated;
    case 'task.started': return t.taskStart;
    case 'task.completed': return t.taskCompleted;
    case 'handoff.created': return t.evHandoffCreated;
    case 'hold.created': return t.pvBlockerHoldActive;
    case 'case.created': return t.evCreated;
    case 'case.submitted': return t.evSubmitted;
    case 'case.accepted': return t.evAccepted;
    case 'case.rejected': return t.evRejected;
    case 'case.cancelled': return t.evCancelled;
    case 'case.completed': return t.evCompleted;
    case 'case.handoff-created': return t.evHandoffCreated;
    case 'case.handoff-superseded': return t.evHandoffSuperseded;
    case 'case.handoff-cancelled': return t.evHandoffCancelled;
    case 'case.task-created': return t.pvEvTaskCreated;
    case 'case.task-started': return t.pvEvTaskStarted;
    case 'case.task-completed': return t.pvEvTaskCompleted;
    case 'case.asset-uploaded': return t.pvEvAssetUploaded;
    case 'case.asset-versioned': return t.pvEvAssetVersioned;
    case 'case.asset-attached': return t.pvEvAssetAttached;
    case 'case.qc-failed': return t.pvEvQcFailed;
    case 'case.qc-passed': return t.pvEvQcPassed;
    case 'case.rework-created': return t.pvEvReworkCreated;
    case 'case.task-blocked': return t.pvEvTaskBlocked;
    case 'case.task-cancelled': return t.pvEvTaskCancelled;
    case 'case.design-approved': return t.pvEvDesignApproved;
    case 'case.measurement-recorded': return t.pvEvMeasurementRecorded;
    case 'case.operation-recorded': return t.pvEvOperationRecorded;
    case 'case.operation-started': return t.pvEvOperationStarted;
    case 'case.operation-completed': return t.pvEvOperationCompleted;
    case 'case.operation-skipped': return t.pvEvOperationSkipped;
    case 'Pass': return t.pvPass;
    case 'Fail': return t.pvFail;
    case 'Consume': return t.stConsume;
    case 'Reserve': return t.stReserve;
    case 'Release': return t.stRelease;
    case 'Waste': return t.stWaste;
    case 'Receipt': return t.stReceipt;
    case 'Adjust': return t.stAdjust;
    case 'Opening': return t.stOpening;
    default: return auditActionLabel(action, lang);
  }
}

function jobRank(status: string): number {
  if (status === 'InProgress') return 0;
  if (status === 'Blocked') return 1;
  if (status === 'Open') return 2;
  if (status === 'Completed') return 3;
  return 4;
}

export function CadCamPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const [searchInput, setSearchInput] = useState(params.get('q') ?? '');

  const q = params.get('q') ?? '';
  const status = params.get('status') ?? '';
  const kind = params.get('kind') ?? '';
  const priority = params.get('priority') ?? '';
  const sort = ['status', 'due', 'created', 'priority', 'title'].includes(params.get('sort') ?? '')
    ? params.get('sort')!
    : 'status';
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1);
  const jobParam = params.get('job');

  const apiQuery = new URLSearchParams();
  if (q) apiQuery.set('q', q);
  if (status) apiQuery.set('status', status);
  if (kind) apiQuery.set('kind', kind);
  if (priority) apiQuery.set('priority', priority);
  apiQuery.set('sort', sort);
  apiQuery.set('page', String(page));
  apiQuery.set('pageSize', '20');

  const jobs = useApi<PageResult>(orgId ? `/orgs/${orgId}/production/visualization?${apiQuery.toString()}` : null);
  const items = sort === 'status'
    ? [...(jobs.data?.items ?? [])].sort((a, b) => jobRank(a.status) - jobRank(b.status))
    : [...(jobs.data?.items ?? [])];
  const defaultJob = items.find((j) => j.status !== 'Completed' && j.status !== 'Cancelled') ?? items[0];
  const activeId = jobParam ?? defaultJob?.taskId ?? null;
  const workcellLoad = (() => {
    const byId = new Map<string, { id: string; name: string; jobs: number; equipment: Set<string> }>();
    for (const job of items) {
      if (!job.workcellId || !job.workcellName) continue;
      const row = byId.get(job.workcellId) ?? {
        id: job.workcellId, name: job.workcellName, jobs: 0, equipment: new Set<string>(),
      };
      row.jobs += 1;
      if (job.equipmentName) row.equipment.add(job.equipmentName);
      byId.set(job.workcellId, row);
    }
    return [...byId.values()]
      .map((w) => ({ ...w, equipment: [...w.equipment] }))
      .sort((a, b) => b.jobs - a.jobs || a.name.localeCompare(b.name));
  })();
  const detail = useApi<JobDetail>(
    orgId && activeId ? `/orgs/${orgId}/production/visualization/jobs/${activeId}` : null,
  );

  function commit(patch: Record<string, string | null>, resetPage = true) {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === '') next.delete(key);
      else next.set(key, value);
    }
    if (resetPage && !('page' in patch)) next.delete('page');
    setParams(next);
  }

  function applySearch() {
    commit({ q: searchInput.trim() || null, job: null });
  }

  function selectJob(taskId: string) {
    commit({ job: taskId }, false);
    if (window.matchMedia('(max-width: 1179px)').matches) {
      const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      window.setTimeout(() => {
        document.getElementById('job-detail')?.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
      }, 40);
    }
  }

  function clearFilters() {
    setSearchInput('');
    commit({ q: null, status: null, kind: null, priority: null, sort: null, page: null, job: null });
  }

  const total = jobs.data?.total ?? 0;
  const pageSize = jobs.data?.pageSize ?? 20;
  const pages = Math.max(1, Math.ceil(total / pageSize));
  const from = total === 0 ? 0 : (page - 1) * pageSize + 1;
  const to = Math.min(page * pageSize, total);
  const activeFilters = Boolean(q || status || kind || priority);

  return (
    <Page
      title={t.pvTitle}
      eyebrow={t.navGroupProduction}
      description={t.pvDescription}
      actions={
        <>
          <SecondaryButton type="button" onClick={() => jobs.refresh()} disabled={jobs.loading}>
            {t.pvRefresh}
          </SecondaryButton>
          <Link
            to={`/org/${orgId}/production`}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-semibold hover:border-[var(--accent)]"
          >
            {t.pvOpenBoard}
          </Link>
        </>
      }
    >
      <div className="flex flex-col gap-4">
        <section aria-label={t.pvOverview} className="overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)]">
          <div className="grid grid-cols-2 divide-x divide-[var(--border)] sm:grid-cols-3 xl:grid-cols-6 rtl:divide-x-reverse">
            <Kpi label={t.pvTotalJobs} value={jobs.data?.overview.total} tone="mute" pressed={!status && !kind} onClick={() => commit({ status: null, kind: null, job: null })} />
            <Kpi label={t.pvOpenJobs} value={jobs.data?.overview.open} tone="warn" pressed={status === 'Open' && !kind} onClick={() => commit({ status: 'Open', kind: null, job: null })} />
            <Kpi label={t.pvInProgressJobs} value={jobs.data?.overview.inProgress} tone="info" pressed={status === 'InProgress' && !kind} onClick={() => commit({ status: 'InProgress', kind: null, job: null })} />
            <Kpi label={t.pvBlockedJobs} value={jobs.data?.overview.blocked} tone="err" pressed={status === 'Blocked' && !kind} onClick={() => commit({ status: 'Blocked', kind: null, job: null })} />
            <Kpi label={t.pvCompletedJobs} value={jobs.data?.overview.completed} tone="ok" pressed={status === 'Completed' && !kind} onClick={() => commit({ status: 'Completed', kind: null, job: null })} />
            <Kpi label={t.pvReworkJobs} value={jobs.data?.overview.reworkActive} tone="craft" pressed={kind === 'Rework'} onClick={() => commit({ status: null, kind: 'Rework', job: null })} />
          </div>
          <p className="border-t border-[var(--border)] px-3 py-2 text-[11px] st-faint">
            {t.pvHonesty}
          </p>
        </section>

        {workcellLoad.length > 0 ? (
          <section aria-label={t.pvWorkcellLoad} className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3">
            <div className="mb-2 flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="text-sm font-bold">{t.pvWorkcellLoad}</h2>
              <span className="text-[11px] st-faint">{t.pvVisibleJobs}</span>
            </div>
            <div className="flex gap-2 overflow-x-auto pb-1">
              {workcellLoad.map((w) => (
                <div key={w.id} className="min-w-[185px] max-w-[240px] rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                  <p className="truncate text-xs font-bold">{w.name}</p>
                  <p className="tnum mt-0.5 text-[11px] st-mute">{tx(t.pvWorkcellJobs, { count: formatCount(w.jobs, lang) })}</p>
                  <p className="mt-1 truncate text-[10px] st-faint" title={w.equipment.join(' · ')}>
                    {w.equipment.length > 0 ? w.equipment.join(' · ') : t.pvNoEquipment}
                  </p>
                </div>
              ))}
            </div>
          </section>
        ) : null}

        <div className="grid min-w-0 gap-4 min-[1180px]:grid-cols-[minmax(0,1.08fr)_minmax(0,0.92fr)]">
          <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 sm:p-4" aria-label={t.pvJobs}>
            <div className="mb-3 flex flex-col gap-2">
              <form
                className="flex flex-col gap-2 sm:flex-row sm:items-end"
                onSubmit={(e) => { e.preventDefault(); applySearch(); }}
              >
                <div className="min-w-0 flex-1">
                  <Field label={t.search}>
                    <TextInput
                      value={searchInput}
                      onChange={(e) => setSearchInput(e.target.value)}
                      placeholder={t.pvSearchPlaceholder}
                      maxLength={120}
                      aria-label={t.pvSearchPlaceholder}
                    />
                  </Field>
                </div>
                <SecondaryButton type="submit" className="shrink-0">{t.search}</SecondaryButton>
              </form>
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-5">
                <Field label={t.status}>
                  <Select value={status} onChange={(e) => commit({ status: e.target.value || null, job: null })} aria-label={t.status}>
                    <option value="">{t.pvAllStatuses}</option>
                    <option value="Open">{t.taskOpen}</option>
                    <option value="InProgress">{t.taskInProgress}</option>
                    <option value="Blocked">{t.taskBlocked}</option>
                    <option value="Completed">{t.taskCompleted}</option>
                    <option value="Cancelled">{t.stCancelled}</option>
                  </Select>
                </Field>
                <Field label={t.kindRework}>
                  <Select value={kind} onChange={(e) => commit({ kind: e.target.value || null, job: null })} aria-label={t.kindRework}>
                    <option value="">{t.pvAllKinds}</option>
                    <option value="Standard">{t.pvStandard}</option>
                    <option value="Rework">{t.kindRework}</option>
                  </Select>
                </Field>
                <Field label={t.priority}>
                  <Select value={priority} onChange={(e) => commit({ priority: e.target.value || null, job: null })} aria-label={t.priority}>
                    <option value="">{t.pvAllPriorities}</option>
                    {['Low', 'Normal', 'High', 'Urgent'].map((p) => <option key={p} value={p}>{priorityLabel(t, p)}</option>)}
                  </Select>
                </Field>
                <Field label={t.pvSort}>
                  <Select value={sort} onChange={(e) => commit({ sort: e.target.value, job: null })} aria-label={t.pvSort}>
                    <option value="status">{t.pvSortStatus}</option>
                    <option value="due">{t.pvSortDue}</option>
                    <option value="created">{t.pvSortCreated}</option>
                    <option value="priority">{t.pvSortPriority}</option>
                    <option value="title">{t.pvSortTitle}</option>
                  </Select>
                </Field>
                <div className="flex items-end">
                  <SecondaryButton type="button" onClick={clearFilters} disabled={!activeFilters} className="w-full">
                    {t.pvClearFilters}
                  </SecondaryButton>
                </div>
              </div>
            </div>

            {jobs.loading && !jobs.data ? (
              <Skeleton lines={8} />
            ) : jobs.error ? (
              <ErrorBox error={jobs.error} onRetry={jobs.refresh} />
            ) : items.length === 0 ? (
              <Empty>{t.pvNoJobs}</Empty>
            ) : (
              <ul className="flex flex-col gap-1.5">
                {items.map((job) => (
                  <li key={job.taskId}>
                    <button
                      type="button"
                      onClick={() => selectJob(job.taskId)}
                      aria-pressed={activeId === job.taskId}
                      className={`group relative w-full min-w-0 overflow-hidden rounded-[var(--r-md)] border bg-[var(--surface)] p-2.5 text-start transition-colors hover:border-[var(--accent)] ${
                        activeId === job.taskId
                          ? 'border-[var(--accent)] shadow-[0_0_0_1px_var(--accent)_inset]'
                          : 'border-[var(--border)]'
                      }`}
                    >
                      <span aria-hidden className={`absolute inset-y-0 start-0 w-[3px] ${
                        job.status === 'Completed' ? 'bg-[var(--ok)]'
                          : job.status === 'Blocked' ? 'bg-[var(--err)]'
                            : job.status === 'InProgress' ? 'bg-[var(--info)]'
                              : job.status === 'Cancelled' ? 'bg-[var(--border-strong)]'
                                : 'bg-[var(--warn)]'
                      }`} />
                      <div className="flex items-start justify-between gap-2 ps-1.5">
                        <div className="min-w-0">
                          <p className="tnum flex flex-wrap items-center gap-1.5 text-[11px] st-faint">
                            <span className="font-mono font-semibold text-[var(--ink-2)]" dir="ltr" title={job.caseId}>{job.caseNumber ?? job.caseId.slice(0, 8)}</span>
                            {job.casePriority === 'Rush' ? <Pill tone="err">{t.rush}</Pill> : null}
                            {job.kind === 'Rework' ? <Pill tone="warn">{t.kindRework}</Pill> : null}
                          </p>
                          <p className="truncate text-sm font-bold">{job.title}</p>
                          <p className="tnum truncate text-xs st-mute">
                            {job.restorationSummary ?? t.pvNoRestoration}
                            {job.teeth ? ` · ${t.pvTeeth}: ${job.teeth}` : ''}
                          </p>
                        </div>
                        <div className="flex shrink-0 flex-col items-end gap-1">
                          <Pill tone={jobTone(job.status)}><StatusText code={job.status} /></Pill>
                          {job.blockers.length > 0 ? (
                            <Pill tone={job.blockers.some((b) => b.severity === 'blocking') ? 'err' : 'warn'}>
                              {formatCount(job.blockers.length, lang)}
                            </Pill>
                          ) : null}
                        </div>
                      </div>
                      <div className="tnum mt-1.5 flex flex-wrap items-center gap-x-3 gap-y-1 ps-1.5 text-[11px] st-faint">
                        <span>{tx(t.pvProgress, { done: formatCount(job.operations.done, lang), total: formatCount(job.operations.total, lang) })}</span>
                        {job.operations.currentType ? <span className="font-semibold text-[var(--ink-2)]">{job.operations.currentType}</span> : null}
                        {job.designReference ? (
                          <span>v{job.designReference.assetVersion}{job.designReference.sourceRevisionNumber != null ? ` · r${job.designReference.sourceRevisionNumber}` : ''}</span>
                        ) : <span>{t.pvNoDesignSourceShort}</span>}
                        {job.equipmentName ? <span>{job.equipmentName}</span> : null}
                        {job.workcellName ? <span>{job.workcellName}</span> : null}
                        {job.dueDate ? <span>{t.pvDue}: {formatDateOnly(job.dueDate, lang)}</span> : null}
                        {job.assignedTo ? <span>{job.assignedTo}</span> : <span>{t.pvUnassigned}</span>}
                      </div>
                    </button>
                  </li>
                ))}
              </ul>
            )}

            <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] pt-2">
              <p className="tnum text-[11px] st-faint">{tx(t.pvShowing, { from: formatCount(from, lang), to: formatCount(to, lang), total: formatCount(total, lang) })}</p>
              <div className="flex items-center gap-1.5">
                <SecondaryButton
                  type="button"
                  disabled={page <= 1 || jobs.loading}
                  onClick={() => commit({ page: String(page - 1) }, false)}
                  className="!min-h-[44px] !py-1.5 text-xs"
                >
                  {t.pvPrevious}
                </SecondaryButton>
                <span className="tnum text-xs st-mute">{page} / {pages}</span>
                <SecondaryButton
                  type="button"
                  disabled={page >= pages || jobs.loading}
                  onClick={() => commit({ page: String(page + 1) }, false)}
                  className="!min-h-[44px] !py-1.5 text-xs"
                >
                  {t.pvNext}
                </SecondaryButton>
              </div>
            </div>
            {jobs.data && jobs.data.unavailable.length > 0 ? (
              <p className="mt-2 text-[11px] st-faint">
                {tx(t.pvUnavailable, { sections: jobs.data.unavailable.join(', ') })}
              </p>
            ) : null}
          </section>

          <aside id="job-detail" className="min-w-0">
            {!activeId ? (
              <div className="flex flex-col items-center gap-2 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] p-6 text-center shadow-[var(--shadow-1)]">
                <span className="grid h-10 w-10 place-items-center rounded-[var(--r-pill)] bg-[var(--surface-tint)] text-[var(--ink-3)]">
                  <Box aria-hidden className="h-4 w-4" />
                </span>
                <p className="text-sm font-semibold">{t.pvSelectJob}</p>
                <p className="max-w-xs text-xs st-mute">{t.pvSelectJobHint}</p>
                <Link
                  to={`/org/${orgId}/production`}
                  className="mt-1 inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-3 text-xs font-semibold transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]"
                >
                  {t.pvOpenBoard}
                </Link>
              </div>
            ) : detail.loading && !detail.data ? (
              <Skeleton lines={12} />
            ) : detail.error ? (
              <ErrorBox error={detail.error} onRetry={detail.refresh} />
            ) : detail.data ? (
              <JobDetailPanel detail={detail.data} orgId={orgId ?? ''} lang={lang} onChanged={() => { detail.refresh(); jobs.refresh(); }} />
            ) : null}
          </aside>
        </div>

        <p className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">
          {t.pvReadOnly}
        </p>
      </div>
    </Page>
  );
}

function Kpi({ label, value, tone, pressed, onClick }: {
  label: string; value: number | undefined; tone: Tone; pressed: boolean; onClick: () => void;
}) {
  const { lang } = useLang();
  const toneClass = tone === 'err' ? 'text-[var(--err)]'
    : tone === 'warn' ? 'text-[var(--warn)]'
      : tone === 'ok' ? 'text-[var(--ok)]'
        : tone === 'info' ? 'text-[var(--info)]'
          : tone === 'craft' ? 'text-[var(--craft)]'
            : 'text-[var(--ink)]';
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={pressed}
      className="flex min-h-[74px] flex-col justify-between px-3 py-2.5 text-start transition-colors hover:bg-[var(--surface-tint)]"
    >
      <span className="text-[11px] st-mute">{label}</span>
      <span className={`tnum text-xl font-bold ${toneClass}`}>{value === undefined ? '—' : formatCount(value, lang)}</span>
    </button>
  );
}

function JobDetailPanel({ detail, orgId, lang, onChanged }: { detail: JobDetail; orgId: string; lang: Lang; onChanged: () => void }) {
  const { t } = useLang();
  const job = detail.summary;
  const [previewAsset, setPreviewAsset] = useState<AssetRow | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [actionError, setActionError] = useState<unknown>(null);
  const [opOpen, setOpOpen] = useState(false);
  const [opType, setOpType] = useState('Mill');
  const [reasonFor, setReasonFor] = useState<{ action: 'complete' | 'block' | 'skip'; operationId?: string } | null>(null);
  const [reason, setReason] = useState('');
  const { memberships } = useAuth();
  const myMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const design = job.designReference;

  async function run(key: string, request: () => Promise<unknown>) {
    setBusy(key);
    setActionError(null);
    try {
      await request();
      onChanged();
    } catch (cause) {
      setActionError(cause);
    } finally {
      setBusy(null);
    }
  }

  function taskAction(action: string, body?: unknown) {
    return run(`task:${action}`, () => api(`/tasks/${job.taskId}/${action}`, {
      method: 'POST',
      body: JSON.stringify(body ?? {}),
    }));
  }

  function operationAction(operationId: string, action: string, body?: unknown) {
    return run(`op:${operationId}:${action}`, () => api(
      `/cases/${job.caseId}/tasks/${job.taskId}/operations/${operationId}/${action}`,
      { method: 'POST', body: JSON.stringify(body ?? {}) },
    ));
  }

  function confirmReason() {
    if (!reasonFor || reason.trim().length < 3) return;
    const pending = reasonFor;
    const value = reason.trim();
    setReasonFor(null);
    setReason('');
    if (pending.action === 'complete') void taskAction('complete', { reason: value });
    else if (pending.action === 'block') void taskAction('block', { reason: value });
    else if (pending.operationId) void operationAction(pending.operationId, 'skip', { reason: value });
  }

  const canStart = job.status === 'Open' || job.status === 'Assigned';
  const canComplete = job.status === 'InProgress';
  const canBlock = job.status === 'Open' || job.status === 'Assigned' || job.status === 'InProgress';
  const canUnblock = job.status === 'Blocked' || job.status === 'Paused';
  const caseHref = `/org/${orgId}/cases/${job.caseId}`;
  const studioHref = `/org/${orgId}/studio?caseId=${job.caseId}${design ? `&assetId=${design.assetId}` : ''}`;
  const done = job.operations.done + job.operations.skipped;

  return (
    <div className="flex flex-col gap-3">
      <section className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div className="min-w-0">
            <p className="tnum flex flex-wrap items-center gap-1.5 text-[11px] st-faint">
              <span className="font-mono font-semibold text-[var(--ink-2)]" dir="ltr" title={job.caseId}>{job.caseNumber ?? job.caseId.slice(0, 8)}</span>
              {job.caseStatus ? <Pill tone="mute"><StatusText code={job.caseStatus} /></Pill> : null}
              {job.casePriority === 'Rush' ? <Pill tone="err">{t.rush}</Pill> : null}
              {job.kind === 'Rework' ? <Pill tone="warn">{t.kindRework}</Pill> : null}
            </p>
            <h2 className="mt-1 truncate font-display text-lg font-bold">{job.title}</h2>
            <p className="tnum mt-0.5 text-xs st-mute">
              {detail.clinicName ?? t.pvNotAvailable}
              {detail.patientRef ? ` · ${detail.patientRef}` : ''}
            </p>
          </div>
          <div className="flex flex-col items-end gap-1">
            <Pill tone={jobTone(job.status)}><StatusText code={job.status} /></Pill>
            {job.dueDate ? <span className="tnum text-[11px] st-faint">{t.pvDue}: {formatDateOnly(job.dueDate, lang)}</span> : null}
            <span className="tnum text-[11px] st-faint">{job.assignedTo ?? t.pvUnassigned}</span>
          </div>
        </div>
        <div className="mt-3 flex flex-wrap gap-1.5 border-t border-[var(--border)] pt-2.5">
          <Link to={caseHref} className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
            {t.pvOpenCase}
          </Link>
          <Link
            to={`/org/${orgId}/copilot?jobId=${job.taskId}`}
            className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4"
          >
            {t.copAskCopilot}
          </Link>
          <Link to={studioHref} className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
            {t.pvOpenStudio}
          </Link>
          {job.equipmentId ? (
            <Link to={`/org/${orgId}/equipment`} className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
              {t.pvEquipment}
            </Link>
          ) : null}
        </div>
        {/* Write actions live here: this workspace is the CAD/CAM station, not a
            report. Every button calls the same task/operation endpoints the case
            page uses, then refreshes the job and the list. */}
        {!job.writesBlocked ? (
          <div className="mt-2 flex flex-wrap items-center gap-1.5 border-t border-[var(--border)] pt-2.5">
            {!job.assignedMembershipId && myMembershipId ? (
              <Button type="button" disabled={busy !== null} onClick={() => void run('assign', () => api(`/tasks/${job.taskId}/assign`, { method: 'POST', body: JSON.stringify({ membershipId: myMembershipId }) }))}>
                {t.cadAssignMe}
              </Button>
            ) : null}
            {canStart ? (
              <Button type="button" disabled={busy !== null} onClick={() => void taskAction('start')}>{t.cadStart}</Button>
            ) : null}
            {canComplete ? (
              <Button type="button" disabled={busy !== null} onClick={() => setReasonFor({ action: 'complete' })}>{t.cadComplete}</Button>
            ) : null}
            {canBlock ? (
              <SecondaryButton type="button" disabled={busy !== null} onClick={() => setReasonFor({ action: 'block' })}>{t.cadBlock}</SecondaryButton>
            ) : null}
            {canUnblock ? (
              <SecondaryButton type="button" disabled={busy !== null} onClick={() => void taskAction('unblock')}>{t.cadUnblock}</SecondaryButton>
            ) : null}
            <SecondaryButton type="button" disabled={busy !== null} onClick={() => setOpOpen(true)}>{t.cadAddOp}</SecondaryButton>
          </div>
        ) : null}
        {actionError ? <div className="mt-2"><ErrorBox error={actionError} /></div> : null}
      </section>

      <Section title={t.pvTraceability} hint={t.pvTraceabilityHint}>
        <div className="grid gap-2 sm:grid-cols-2">
          <TraceCell label={t.pvCase} value={job.caseNumber ?? job.caseId.slice(0, 8)} mono />
          <TraceCell label={t.pvRestoration} value={job.restorationSummary ?? t.pvNoRestoration} />
          <TraceCell label={t.pvDesignSource} value={design ? `${design.fileName ?? design.assetId.slice(0, 8)} · v${design.assetVersion}` : t.pvNoDesignSource} />
          <TraceCell label={t.pvWorkcell} value={job.workcellName ?? t.pvNotAvailable} />
          <TraceCell label={t.pvEquipment} value={job.equipmentName ?? t.pvNoEquipment} />
          <TraceCell label={t.pvCurrentOperation} value={job.operations.currentType ?? t.pvNoCurrentOperation} />
        </div>
        {design ? (
          <div className={`mt-2 rounded-[var(--r-sm)] border px-2.5 py-2 text-xs ${
            design.isStale ? 'border-[var(--warn)] bg-[var(--warn-soft)]' : 'border-[var(--border)] bg-[var(--surface-tint)]'
          }`}>
            <p className="font-semibold">{t.pvPinnedTo.replace('{version}', formatCount(design.assetVersion, lang))}</p>
            <p className="tnum mt-0.5 st-mute">
              {design.sourceRevisionNumber != null ? `${t.pvSourceRevision}: r${design.sourceRevisionNumber} · ` : ''}
              {formatDateTime(design.createdAtUtc, lang)}
            </p>
            {design.isStale ? <p className="mt-1 font-semibold text-[var(--warn)]">{t.pvDesignStale}</p> : null}
          </div>
        ) : null}
      </Section>

      <Section title={t.pvOperations} hint={tx(t.pvProgress, { done: formatCount(done, lang), total: formatCount(job.operations.total, lang) })}>
        {detail.operations.length === 0 ? (
          <Empty>{t.pvNoOperations}</Empty>
        ) : (
          <ol className="flex snap-x gap-2 overflow-x-auto pb-1.5">
            {detail.operations.map((op, index) => (
              <li
                key={op.operationId}
                className={`min-w-[195px] max-w-[240px] snap-start rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 ${
                  op.status === 'InProgress' ? 'border-[var(--info)]' : ''
                }`}
              >
                <div className="flex items-center justify-between gap-1">
                  <span className="tnum text-[10px] st-faint" dir="ltr">#{formatCount(index + 1, lang)}</span>
                  <OperationStatus status={op.status} />
                </div>
                <p className="mt-1 truncate text-sm font-bold">{op.type}</p>
                <p className="tnum truncate text-[11px] st-mute">{op.equipmentName ?? t.pvNoEquipment}</p>
                <p className="tnum truncate text-[11px] st-faint">{op.operatorName ?? t.pvUnassigned}</p>
                <p className="tnum mt-1 text-[10px] st-faint">
                  {op.startedAtUtc ? formatDateTime(op.startedAtUtc, lang) : t.pvNotStarted}
                  {op.completedAtUtc ? ` → ${formatDateTime(op.completedAtUtc, lang)}` : ''}
                </p>
                {op.outcome ? <p className="mt-1 break-words text-[11px]">{op.outcome}</p> : null}
                {!job.writesBlocked && (op.status === 'Pending' || op.status === 'InProgress') ? (
                  <div className="mt-2 flex flex-wrap gap-1">
                    {op.status === 'Pending' ? (
                      <button type="button" disabled={busy !== null} onClick={() => void operationAction(op.operationId, 'start')}
                        className="min-h-[44px] rounded-[var(--r-sm)] px-2 text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4 disabled:opacity-50">
                        {t.cadOpStart}
                      </button>
                    ) : (
                      <button type="button" disabled={busy !== null} onClick={() => void operationAction(op.operationId, 'complete')}
                        className="min-h-[44px] rounded-[var(--r-sm)] px-2 text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4 disabled:opacity-50">
                        {t.cadOpComplete}
                      </button>
                    )}
                    <button type="button" disabled={busy !== null} onClick={() => { setReason(''); setReasonFor({ action: 'skip', operationId: op.operationId }); }}
                      className="min-h-[44px] rounded-[var(--r-sm)] px-2 text-[11px] font-semibold st-mute underline decoration-dotted underline-offset-4 disabled:opacity-50">
                      {t.cadOpSkip}
                    </button>
                  </div>
                ) : null}
              </li>
            ))}
          </ol>
        )}
      </Section>

      <div className="grid min-w-0 gap-3 2xl:grid-cols-2">
        <Section title={t.pvQuality} hint={job.quality ? `${t.pvInspections}: ${formatCount(job.quality.inspections, lang)} · ${t.pvHolds}: ${formatCount(job.quality.activeHolds, lang)}` : t.pvNotAvailable}>
          {!job.quality ? (
            <Empty>{t.pvUnavailableSection}</Empty>
          ) : (
            <>
              {detail.inspections.length === 0 ? (
                <p className="text-xs st-mute">{t.pvNoInspections}</p>
              ) : (
                <ul className="flex flex-col gap-1.5">
                  {detail.inspections.slice(0, 8).map((i) => (
                    <li key={i.inspectionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                      <div className="flex flex-wrap items-center justify-between gap-1">
                        <Pill tone={verdictTone(i.verdict)}>{i.verdict === 'Pass' ? t.pvPass : t.pvFail}</Pill>
                        <span className="tnum text-[11px] st-faint">{formatDateTime(i.createdAtUtc, lang)}</span>
                      </div>
                      <p className="mt-1">{i.reason ?? t.pvNoReason}</p>
                      <p className="tnum text-[11px] st-faint">{i.inspectorName ?? t.pvNotAvailable}</p>
                    </li>
                  ))}
                </ul>
              )}
              {detail.holds.length > 0 ? (
                <div className="mt-2">
                  <h4 className="mb-1 text-xs font-semibold">{t.pvHolds}</h4>
                  <ul className="flex flex-col gap-1">
                    {detail.holds.map((h) => (
                      <li key={h.holdId} className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 py-1.5 text-xs text-[var(--err)]">
                        <p className="font-semibold">{blockerLabel(t, 'quality.hold-active')}</p>
                        <p>{h.reason}</p>
                      </li>
                    ))}
                  </ul>
                </div>
              ) : <p className="mt-2 text-xs st-mute">{t.pvNoHolds}</p>}
            </>
          )}
        </Section>

        <Section title={t.pvMaterials} hint={job.materials ? `${t.pvMovements}: ${formatCount(job.materials.movements, lang)}` : t.pvNotAvailable}>
          {!job.materials ? (
            <Empty>{t.pvUnavailableSection}</Empty>
          ) : detail.materials.length === 0 ? (
            <p className="text-xs st-mute">{t.pvNoMaterials}</p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[420px] text-xs">
                <thead>
                  <tr className="border-b border-[var(--border)] text-start st-faint">
                    <th className="py-1 text-start font-semibold">{t.pvMaterial}</th>
                    <th className="py-1 text-start font-semibold">{t.pvLot}</th>
                    <th className="py-1 text-start font-semibold">{t.pvQuantity}</th>
                    <th className="py-1 text-start font-semibold">{t.pvExpiry}</th>
                  </tr>
                </thead>
                <tbody>
                  {detail.materials.slice(0, 12).map((m) => (
                    <tr key={m.movementId} className="border-b border-[var(--border)] last:border-0">
                      <td className="py-1.5">
                        <span className="block font-semibold">{m.itemName}</span>
                        <span className="tnum block text-[10px] st-faint">{m.sku} · <StatusText code={m.type} /></span>
                      </td>
                      <td className="tnum py-1.5">{m.lot ?? '—'}</td>
                      <td className="tnum py-1.5"><span dir="ltr">{formatCount(m.quantity, lang)} {m.unit}</span></td>
                      <td className="tnum py-1.5">{m.expiryDate ? formatDateOnly(m.expiryDate, lang) : '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Section>
      </div>

      <Section title={t.pvAssets} hint={formatCount(detail.assets.length, lang)}>
        {detail.assets.length === 0 ? (
          <Empty>{t.pvNoAssets}</Empty>
        ) : (
          <ul className="flex flex-col gap-1.5">
            {detail.assets.map((a) => (
              <li key={a.assetId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="flex flex-wrap items-center gap-1.5">
                      <span className="truncate font-semibold">{a.fileName}</span>
                      {a.isManufacturingSource ? <Pill tone="ok">{t.pvManufacturingSource}</Pill> : <Pill tone="mute">{t.pvDesignAsset}</Pill>}
                    </p>
                    <p className="tnum mt-0.5 st-faint">
                      <span dir="ltr">v{a.version} · {a.contentType} · {(a.sizeBytes / 1024).toFixed(0)} KB</span> · {formatDateTime(a.createdAtUtc, lang)}
                    </p>
                    <p className="tnum mt-0.5 truncate st-faint" title={a.sha256}>SHA-256: {a.sha256.slice(0, 16)}…</p>
                    <p className="mt-0.5 st-faint">{t.pvUploadedBy}: {a.uploadedBy ?? t.pvNotAvailable}</p>
                    {a.role ? <p className="mt-0.5 st-faint">{a.role}</p> : null}
                  </div>
                  <div className="flex flex-wrap gap-1.5">
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                      onClick={() => setPreviewAsset(previewAsset?.assetId === a.assetId ? null : a)}
                    >
                      {previewAsset?.assetId === a.assetId ? t.pvHidePreview : t.pvPreview}
                    </SecondaryButton>
                    <Link
                      to={`/org/${orgId}/studio?caseId=${job.caseId}&assetId=${a.assetId}`}
                      className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4"
                    >
                      {t.pvOpenStudio}
                    </Link>
                  </div>
                </div>
                {previewAsset?.assetId === a.assetId ? (
                  <div className="mt-2">
                    <Suspense fallback={<Skeleton lines={4} />}>
                      <CadCamPreview assetId={a.assetId} fileName={a.fileName} />
                    </Suspense>
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Section>

      <Section title={t.pvBlockers} hint={formatCount(detail.summary.blockers.length, lang)}>
        {detail.summary.blockers.length === 0 ? (
          <p className="text-xs st-mute">{t.pvNoBlockers}</p>
        ) : (
          <ul className="flex flex-col gap-1.5">
            {detail.summary.blockers.map((b, index) => (
              <li key={`${b.code}-${index}`} className="flex flex-wrap items-start gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                <Pill tone={b.severity === 'blocking' ? 'err' : 'warn'}>
                  {b.severity === 'blocking' ? t.pvSeverityBlocking : t.pvSeverityAttention}
                </Pill>
                <span className="min-w-0 flex-1">
                  <span className="font-semibold">{blockerLabel(t, b.code)}</span>
                  {b.detail ? <span className="block break-words st-mute">{b.detail}</span> : null}
                </span>
                {b.href ? (
                  <a href={b.href} className="inline-flex min-h-[44px] items-center font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
                    {t.openRecord}
                  </a>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Section>

      <Section title={t.pvTimeline} hint={formatCount(detail.timeline.length, lang)}>
        {detail.timeline.length === 0 ? (
          <p className="text-xs st-mute">{t.pvNoTimeline}</p>
        ) : (
          <ol className="relative ms-2 border-s border-[var(--border)]">
            {detail.timeline.slice(0, 40).map((e, index) => (
              <li key={`${e.kind}-${e.atUtc}-${index}`} className="relative pb-2.5 ps-3 last:pb-0">
                <span aria-hidden className={`absolute -start-[4.5px] top-1.5 h-2 w-2 rounded-full ${
                  e.kind === 'inspection' ? 'bg-[var(--ok)]'
                    : e.kind === 'hold' ? 'bg-[var(--err)]'
                      : e.kind === 'material' ? 'bg-[var(--craft)]'
                        : 'bg-[var(--accent)]'
                }`} />
                <p className="text-xs font-semibold">{timelineAction(t, lang, e.action)}</p>
                {e.detail ? <p className="break-words text-[11px] st-mute">{e.detail}</p> : null}
                <p className="tnum text-[10px] st-faint">
                  {e.actorName ?? t.pvNotAvailable} · {formatDateTime(e.atUtc, lang)}
                </p>
              </li>
            ))}
          </ol>
        )}
      </Section>

      {detail.unavailable.length > 0 ? (
        <p className="text-[11px] st-faint">{tx(t.pvUnavailable, { sections: detail.unavailable.join(', ') })}</p>
      ) : null}

      {opOpen ? (
        <Dialog title={t.cadAddOp} onClose={() => setOpOpen(false)}>
          <div className="flex flex-col gap-3">
            <Field label={t.cadOpType}>
              <TextInput value={opType} onChange={(e) => setOpType(e.target.value)} maxLength={64} autoFocus />
            </Field>
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setOpOpen(false)}>{t.cancel}</SecondaryButton>
              <Button
                type="button"
                disabled={busy !== null || opType.trim().length === 0}
                onClick={() => {
                  const type = opType.trim();
                  setOpOpen(false);
                  void run('op:create', () => api(`/cases/${job.caseId}/tasks/${job.taskId}/operations`, {
                    method: 'POST',
                    body: JSON.stringify({ type, equipmentId: job.equipmentId ?? null }),
                  }));
                }}
              >
                {t.cadAddOp}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {reasonFor ? (
        <Dialog title={reasonFor.action === 'complete' ? t.cadComplete : reasonFor.action === 'block' ? t.cadBlock : t.cadOpSkip} onClose={() => setReasonFor(null)}>
          <div className="flex flex-col gap-3">
            <Field label={t.reason}>
              <TextInput value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} autoFocus />
            </Field>
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setReasonFor(null)}>{t.cancel}</SecondaryButton>
              <Button type="button" disabled={busy !== null || reason.trim().length < 3} onClick={confirmReason}>
                {reasonFor.action === 'complete' ? t.cadComplete : reasonFor.action === 'block' ? t.cadBlock : t.cadOpSkip}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}

function TraceCell({ label, value, mono = false }: { label: string; value: string; mono?: boolean }) {
  return (
    <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2">
      <p className="text-[10px] st-faint">{label}</p>
      <p className={`mt-0.5 truncate text-xs font-semibold ${mono ? 'font-mono' : ''}`} title={value}>{value}</p>
    </div>
  );
}
