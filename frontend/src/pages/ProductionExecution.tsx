// Phase 34: Unified Production Execution workbench. Every readiness fact is
// fetched from the orchestration API, which in turn reads the owning domains.
// Missing Traveler/material-requirement sources are shown as Unknown, never as
// green readiness.

import { useEffect, useRef, useState } from 'react';
import type { RefObject } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { Button } from '@/components/ui/button';
import {
  Empty,
  ErrorBox,
  Page,
  Pager,
  Pill,
  Section,
  Skeleton,
  StatusText,
  useMutation,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { auditActionLabel } from '../i18n/eventLabels';
import { formatCount, formatDateTime } from '../i18n/format';
import { tx, useLang } from '../i18n/lang';
import { serverTextList } from '../i18n/serverText';
import type { Dict } from '../i18n/strings';

/** Server data-limitation notes are stable English sentences; show them in
 *  the active locale and keep unknown future notes visible as-is. */
type Tab = 'overview' | 'my' | 'all' | 'blockers';
type Stage = 'Preparation' | 'Execution';
const TABS: Tab[] = ['overview', 'my', 'all', 'blockers'];

interface ApiState<T> { data: T | null; error: unknown; loading: boolean; refresh: () => void }

interface Dimension {
  key: string; status: string; summary: string; sourceDomain: string;
  sourceReference?: string | null; requiredAction?: string | null; details: string[];
}
interface Readiness {
  taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  taskStatus: string; branchId?: string | null; stage: string; decision: string;
  evaluatedAtUtc: string; dimensions: Dimension[]; blockers: string[];
  warnings: string[]; missingData: string[];
}
interface QueueRow {
  taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  taskStatus: string; priority: string; dueDate?: string | null;
  assignedMembershipId?: string | null; branchId?: string | null;
  decision: string; blockerCount: number; warningCount: number;
  primaryBlocker?: string | null; primaryWarning?: string | null;
  plannedStartUtc?: string | null; plannedEndUtc?: string | null;
  workcellName?: string | null; evaluatedAtUtc: string;
}
interface QueueResult {
  items: QueueRow[]; total: number; page: number; pageSize: number;
  evaluatedAtUtc: string; dataNotes: string[]; dataNoteCodes?: string[] | null;
}
interface ScheduleSummary {
  allocationId: string; planId: string; planName: string; planStatus: string;
  versionId: string; versionNumber: number; versionStatus: string;
  workcellId: string; workcellName: string; startUtc: string; endUtc: string;
  minutes: number; locked: boolean; isManual: boolean; durationSource: string;
}
interface OperationView {
  operationId: string; type: string; status: string; equipmentId?: string | null;
  operatorMembershipId?: string | null; startedAtUtc?: string | null;
  completedAtUtc?: string | null; outcome?: string | null; movementId?: string | null;
  createdAtUtc: string;
}
interface ChecklistView { itemId: string; text: string; isDone: boolean; position: number; doneAtUtc?: string | null }
interface DependencyView { taskId: string; title?: string | null; status?: string | null; isComplete: boolean }
interface HoldView { holdId: string; scopeKind: string; reason: string; status: string; createdAtUtc: string }
interface MaterialRequirement {
  requirementId: string; itemId: string; sku: string; itemName: string;
  requiredQuantity: number; unit: string; lotPolicy: string; status: string;
  coverageCode: string; stockAvailable: number; reservedForTask: number;
  issuedForTask: number; coverage: number; eligibleLotCount: number;
  earliestEligibleExpiry?: string | null; reservationIds: string[]; issueIds: string[];
  blockingReason?: string | null; createdAtUtc: string;
}
interface TimelineEntry {
  eventType: string; sourceDomain: string; sourceReference: string; summary: string;
  actorMembershipId?: string | null; occurredAtUtc: string;
}
interface Workspace {
  taskId: string; caseId: string; caseNumber: string; caseStatus: string;
  taskTitle: string; taskStatus: string; taskPriority: string;
  assignedMembershipId?: string | null; requiredSkillId?: string | null;
  dueDate?: string | null; branchId?: string | null; readiness: Readiness;
  schedule?: ScheduleSummary | null; operations: OperationView[];
  checklist: ChecklistView[]; dependencies: DependencyView[]; qualityHolds: HoldView[];
  materials: MaterialRequirement[];
  timeline: TimelineEntry[]; dataNotes: string[]; dataNoteCodes?: string[] | null;
}
interface Overview {
  evaluatedTasks: number; ready: number; readyWithWarnings: number; blocked: number;
  unknown: number; inProgress: number; blockingDimensions: number; exceptionCount: number;
  calculatedAtUtc: string; dataNotes: string[]; dataNoteCodes?: string[] | null;
}
interface ExceptionRow {
  taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  dimension: string; status: string; summary: string; sourceDomain: string;
  sourceReference?: string | null; requiredAction?: string | null; evaluatedAtUtc: string;
}

function decisionTone(decision: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (decision === 'Ready') return 'ok';
  if (decision === 'ReadyWithWarnings') return 'warn';
  if (decision === 'Blocked') return 'err';
  return 'info';
}
function dimensionTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Pass') return 'ok';
  if (status === 'Warning') return 'warn';
  if (status === 'Blocked') return 'err';
  if (status === 'Unknown') return 'info';
  return 'mute';
}
function decisionLabel(t: Dict, decision: string): string {
  if (decision === 'Ready') return t.exDecisionReady;
  if (decision === 'ReadyWithWarnings') return t.exDecisionWarnings;
  if (decision === 'Blocked') return t.exDecisionBlocked;
  return t.exDecisionUnknown;
}
function statusLabel(t: Dict, status: string): string {
  if (status === 'Pass') return t.exStatusPass;
  if (status === 'Warning') return t.exStatusWarning;
  if (status === 'Blocked') return t.exStatusBlocked;
  if (status === 'Unknown') return t.exStatusUnknown;
  return t.exStatusNA;
}
function materialTone(code: string): 'ok' | 'err' | 'warn' | 'mute' {
  if (code === 'Covered') return 'ok';
  if (code === 'Shortage' || code === 'NoEligibleLot' || code === 'UnitMismatch'
    || code === 'MissingItem' || code === 'ItemInactive') return 'err';
  return 'warn';
}
function materialLabel(t: Dict, code: string): string {
  if (code === 'Covered') return t.exCovered;
  if (code === 'Shortage') return t.exShortage;
  if (code === 'NoEligibleLot') return t.exNoEligibleLot;
  if (code === 'UnitMismatch') return t.exUnitMismatch;
  if (code === 'MissingItem') return t.exItemMissing;
  if (code === 'ItemInactive') return t.exItemInactive;
  return code;
}
function dimensionLabel(t: Dict, key: string): string {
  const map: Record<string, string> = {
    production: t.exDimProduction, dependencies: t.exDimDependencies,
    schedule: t.exDimSchedule, traveler: t.exDimTraveler, materials: t.exDimMaterials,
    equipment: t.exDimEquipment, operator: t.exDimOperator,
    qualification: t.exDimQualification, workcell: t.exDimWorkcell,
    quality: t.exDimQuality, 'data-integrity': t.exDimData,
  };
  return map[key] ?? key;
}
/** Timeline event codes recorded by the execution service. Reuses the existing
 * production-visualization labels; case-history actions (`case.completed`,
 * `case.task-created`, …) resolve through the shared audit label map so the
 * timeline never shows raw machine codes. */
const EVENT_LABEL_KEYS: Record<string, string> = {
  TaskCreated: 'pvEvTaskCreated',
  TaskStarted: 'pvEvTaskStarted',
  TaskCompleted: 'pvEvTaskCompleted',
  OperationCreated: 'pvEvOperationRecorded',
  OperationStarted: 'pvEvOperationStarted',
  OperationCompleted: 'pvEvOperationCompleted',
  OperationSkipped: 'pvEvOperationSkipped',
  InspectionPassed: 'pvEvQcPassed',
  InspectionPass: 'pvEvQcPassed',
  InspectionFailed: 'pvEvQcFailed',
  InspectionFail: 'pvEvQcFailed',
  ReworkCreated: 'pvEvReworkCreated',
  TaskBlocked: 'pvEvTaskBlocked',
  TaskCancelled: 'pvEvTaskCancelled',
  DesignApproved: 'pvEvDesignApproved',
  MeasurementRecorded: 'pvEvMeasurementRecorded',
};
function EventTypeText({ code }: { code: string }) {
  const { t, lang } = useLang();
  const key = EVENT_LABEL_KEYS[code];
  const dict = t as unknown as Record<string, string>;
  if (key) return <>{dict[key] ?? code}</>;
  return <>{auditActionLabel(code, lang)}</>;
}
function Metric({ label, value, tone }: { label: string; value: number; tone?: 'ok' | 'warn' | 'err' | 'info' }) {
  const color = tone === 'err' ? 'text-[var(--err)]'
    : tone === 'warn' ? 'text-[var(--warn)]'
      : tone === 'ok' ? 'text-[var(--ok)]'
        : tone === 'info' ? 'text-[var(--info)]' : '';
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
      <span className="block text-xs font-medium st-mute">{label}</span>
      <span className={`tnum mt-1 block font-display text-2xl font-bold tabular-nums ${color}`}>{value}</span>
    </div>
  );
}

export function ProductionExecutionPage() {
  const { orgId } = useParams();
  const id = orgId ?? '';
  const { t } = useLang();
  const [params, setParams] = useSearchParams();
  const tabParam = params.get('tab');
  const tab: Tab = TABS.includes(tabParam as Tab) ? (tabParam as Tab) : 'overview';
  const [stage, setStage] = useState<Stage>('Preparation');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [selectionTick, setSelectionTick] = useState(0);
  const [queuePage, setQueuePage] = useState(1);
  const [queueSize, setQueueSize] = useState(25);
  // Selecting a queue/exception row on a narrow screen used to be invisible:
  // the workspace renders below the list. Move the viewport to the workspace
  // and put keyboard focus on its task heading once the data is on screen.
  const workspaceRef = useRef<HTMLDivElement>(null);
  const workspaceHeadingRef = useRef<HTMLHeadingElement>(null);
  const pendingFocusRef = useRef(false);
  const overview = useApi<Overview>(`/orgs/${id}/execution-center/overview`);
  const queue = useApi<QueueResult>(tab === 'my' || tab === 'all'
    ? `/orgs/${id}/execution-center/queue?scope=${tab}&page=${queuePage}&pageSize=${queueSize}` : null);
  const exceptions = useApi<ExceptionRow[]>(`/orgs/${id}/execution-center/exceptions?limit=50`);
  const workspace = useApi<Workspace>(selectedId
    ? `/orgs/${id}/execution-center/workspace/tasks/${selectedId}?stage=${stage}` : null);
  const revalidate = useMutation();

  useEffect(() => {
    if (!selectedId || !pendingFocusRef.current) return;
    const frame = window.requestAnimationFrame(() => {
      if (!pendingFocusRef.current) return;
      const heading = workspaceHeadingRef.current;
      if (!heading) return; // workspace still loading: retry when data lands
      pendingFocusRef.current = false;
      const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      workspaceRef.current?.scrollIntoView({ block: 'start', behavior: reduceMotion ? 'auto' : 'smooth' });
      heading.focus({ preventScroll: true });
    });
    return () => window.cancelAnimationFrame(frame);
  }, [selectedId, selectionTick, workspace.data]);

  function setTab(next: Tab) {
    const p = new URLSearchParams(params);
    p.set('tab', next);
    setParams(p);
    setQueuePage(1);
    setQueueSize(25);
    setSelectedId(null);
    pendingFocusRef.current = false;
  }
  function openTask(taskId: string) {
    pendingFocusRef.current = true;
    setSelectedId(taskId);
    setSelectionTick((n) => n + 1);
  }
  function refreshReadiness() {
    if (!selectedId) return;
    void revalidate.run(() => api(`/orgs/${id}/execution-center/readiness/tasks/${selectedId}/revalidate?stage=${stage}`, { method: 'POST' }), () => workspace.refresh());
  }

  return (
    <Page title={t.exTitle} eyebrow={t.exEyebrow} description={t.exDescription}
      actions={<Link className="text-sm font-semibold text-[var(--accent-ink)] underline max-[1279px]:inline-flex max-[1279px]:min-h-[44px] max-[1279px]:items-center" to={`/org/${id}/control-tower`}>{t.exControlTower}</Link>}
    >
      <div className="flex flex-col gap-4">
        <div role="tablist" aria-label={t.exTitle} className="inline-flex max-w-full flex-wrap gap-1 self-start rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 shadow-[var(--shadow-1)]"
          onKeyDown={(event) => {
            const current = TABS.indexOf(tab);
            if (event.key !== 'ArrowRight' && event.key !== 'ArrowLeft' && event.key !== 'Home' && event.key !== 'End') return;
            event.preventDefault();
            const delta = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
            const next = event.key === 'Home' ? 0 : event.key === 'End' ? TABS.length - 1 : (current + delta + TABS.length) % TABS.length;
            setTab(TABS[next]);
          }}>
          {TABS.map((key) => {
            const labels: Record<Tab, string> = { overview: t.exTabOverview, my: t.exTabMy, all: t.exTabAll, blockers: t.exTabBlockers };
            return (
              <button key={key} type="button" role="tab" aria-selected={tab === key}
                tabIndex={tab === key ? 0 : -1}
                onClick={() => setTab(key)}
                className={`min-h-[44px] rounded-[var(--r-pill)] px-3.5 text-sm font-semibold transition-colors ${tab === key ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)]' : 'st-mute hover:bg-[var(--surface)]/60 hover:text-[var(--ink)]'}`}>
                {labels[key]}
              </button>
            );
          })}
        </div>

        {tab === 'overview' ? <OverviewTab overview={overview} exceptions={exceptions} onOpen={openTask} /> : null}
        {tab === 'my' || tab === 'all' ? <QueueTab queue={queue} title={tab === 'my' ? t.exTabMy : t.exTabAll} onOpen={openTask} page={queuePage} onPage={setQueuePage} size={queueSize} onSize={setQueueSize} /> : null}
        {tab === 'blockers' ? <BlockersTab exceptions={exceptions} onOpen={openTask} /> : null}

        {selectedId ? (
          <div ref={workspaceRef} className="scroll-mt-20">
          <Section title={t.exReadiness} hint={t.exQueueHint}
            action={<div className="flex flex-wrap gap-2">
              <Button type="button" variant={stage === 'Preparation' ? 'default' : 'secondary'} size="sm" className="min-h-[44px]"
                aria-pressed={stage === 'Preparation'} onClick={() => setStage('Preparation')}>{t.exStagePreparation}</Button>
              <Button type="button" variant={stage === 'Execution' ? 'default' : 'secondary'} size="sm" className="min-h-[44px]"
                aria-pressed={stage === 'Execution'} onClick={() => setStage('Execution')}>{t.exStageExecution}</Button>
              <Button type="button" variant="secondary" size="sm" className="min-h-[44px]" disabled={revalidate.busy} onClick={refreshReadiness}>{t.exRefresh}</Button>
            </div>}>
            {revalidate.error ? <div className="mb-2"><ErrorBox error={revalidate.error} /></div> : null}
            {workspace.loading ? <Skeleton lines={10} /> : workspace.error ? <ErrorBox error={workspace.error} onRetry={workspace.refresh} /> : workspace.data ? (
              <WorkspaceView workspace={workspace.data} orgId={id} stage={stage} headingRef={workspaceHeadingRef} />
            ) : <Empty>{t.exNoWork}</Empty>}
          </Section>
          </div>
        ) : null}
      </div>
    </Page>
  );
}

function OverviewTab({ overview, exceptions, onOpen }: {
  overview: ApiState<Overview>; exceptions: ApiState<ExceptionRow[]>;
  onOpen: (taskId: string) => void;
}) {
  const { t, lang } = useLang();
  if (overview.loading) return <Skeleton lines={8} />;
  if (overview.error) return <ErrorBox error={overview.error} onRetry={overview.refresh} />;
  const o = overview.data;
  if (!o) return <Empty>{t.exNoWork}</Empty>;
  return (
    <div className="flex flex-col gap-4">
      <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-6">
        <Metric label={t.exEvaluatedTasks} value={o.evaluatedTasks} />
        <Metric label={t.exReady} value={o.ready} tone="ok" />
        <Metric label={t.exReadyWarnings} value={o.readyWithWarnings} tone="warn" />
        <Metric label={t.exBlocked} value={o.blocked} tone="err" />
        <Metric label={t.exUnknown} value={o.unknown} tone="info" />
        <Metric label={t.exInProgress} value={o.inProgress} />
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.exExceptionCount} hint={t.exExceptionHint}>
          {(exceptions.data ?? []).length === 0 ? <Empty>{t.exNoExceptions}</Empty> : (
            <ul className="flex flex-col gap-1">
              {(exceptions.data ?? []).slice(0, 8).map((row, i) => (
                <li key={`${row.taskId}-${row.dimension}-${i}`}>
                  <button type="button" onClick={() => onOpen(row.taskId)}
                    className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-start text-sm hover:border-[var(--accent)]">
                    <span className="flex min-w-0 flex-wrap items-center justify-between gap-2">
                      <span className="min-w-0 break-words font-semibold">{row.caseNumber} · {row.taskTitle}</span>
                      <Pill tone={row.status === 'Blocked' ? 'err' : 'info'}>{dimensionLabel(t, row.dimension)}</Pill>
                    </span>
                    <span className="mt-1 block break-words text-xs st-mute">{row.summary}</span>
                    <span className="mt-1 block text-xs st-faint">{row.sourceDomain}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title={t.exDataNotes} hint={formatDateTime(o.calculatedAtUtc, lang)}>
          <ul className="flex list-disc flex-col gap-2 ps-5 text-xs st-mute">
            {serverTextList(t, o.dataNoteCodes, o.dataNotes).map((note, i) => <li key={i}>{note}</li>)}
          </ul>
        </Section>
      </div>
    </div>
  );
}

function QueueTab({ queue, title, onOpen, page, onPage, size, onSize }: {
  queue: ApiState<QueueResult> | null; title: string; onOpen: (taskId: string) => void;
  page: number; onPage: (next: number) => void; size: number; onSize: (next: number) => void;
}) {
  const { t } = useLang();
  if (!queue || queue.loading) return <Skeleton lines={8} />;
  if (queue.error) return <ErrorBox error={queue.error} onRetry={queue.refresh} />;
  const data = queue.data;
  if (!data) return <Empty>{t.exNoWork}</Empty>;
  const pages = Math.max(1, Math.ceil(data.total / data.pageSize));
  return (
    <Section title={title} hint={t.exQueueHint}>
      {data.items.length === 0 ? <Empty>{t.exNoWork}</Empty> : (
        <ul className="flex flex-col gap-1">
          {data.items.map((row) => (
            <li key={row.taskId}>
              <button type="button" onClick={() => onOpen(row.taskId)}
                className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-start text-sm hover:border-[var(--accent)]">
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 break-words">
                    <span className="font-semibold">{row.caseNumber} · {row.taskTitle}</span>
                    <span className="block text-xs st-faint">
                      <StatusText code={row.taskStatus} />{row.dueDate ? ` · ${row.dueDate}` : ''}{row.workcellName ? ` · ${row.workcellName}` : ''}
                    </span>
                  </span>
                  <span className="flex flex-wrap items-center gap-2 text-xs">
                    {row.blockerCount > 0 ? <Pill tone="err">{row.blockerCount} {t.exBlockedCount}</Pill> : null}
                    {row.warningCount > 0 ? <Pill tone="warn">{row.warningCount} {t.exWarningCount}</Pill> : null}
                    <Pill tone={decisionTone(row.decision)}>{decisionLabel(t, row.decision)}</Pill>
                  </span>
                </span>
                {row.primaryBlocker ? <span className="mt-1 block text-xs st-err">{t.exPrimaryBlocker}: {row.primaryBlocker}</span> : null}
                {!row.primaryBlocker && row.primaryWarning ? <span className="mt-1 block text-xs st-mute">{t.exPrimaryWarning}: {row.primaryWarning}</span> : null}
              </button>
            </li>
          ))}
        </ul>
      )}
      {data.total > data.pageSize ? (
        <Pager page={page} pages={pages} size={size}
          prevLabel={t.prevPage} nextLabel={t.nextPage} sizeLabel={t.pageSize}
          onPrev={() => onPage(Math.max(1, page - 1))}
          onNext={() => onPage(Math.min(pages, page + 1))}
          onSizeChange={(next) => { onSize(next); onPage(1); }} />
      ) : null}
    </Section>
  );
}

function BlockersTab({ exceptions, onOpen }: {
  exceptions: ApiState<ExceptionRow[]>; onOpen: (taskId: string) => void;
}) {
  const { t } = useLang();
  if (exceptions.loading) return <Skeleton lines={8} />;
  if (exceptions.error) return <ErrorBox error={exceptions.error} onRetry={exceptions.refresh} />;
  return (
    <Section title={t.exTabBlockers} hint={t.exQueueHint}>
      {(exceptions.data ?? []).length === 0 ? <Empty>{t.exNoExceptions}</Empty> : (
        <ul className="flex flex-col gap-1">
          {(exceptions.data ?? []).map((row, i) => (
            <li key={`${row.taskId}-${row.dimension}-${i}`}>
              <button type="button" onClick={() => onOpen(row.taskId)}
                className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-start text-sm hover:border-[var(--accent)]">
                <span className="flex flex-wrap items-center justify-between gap-2">
                  <span className="min-w-0 break-words font-semibold">{row.caseNumber} · {row.taskTitle}</span>
                  <Pill tone={row.status === 'Blocked' ? 'err' : 'info'}>{dimensionLabel(t, row.dimension)}</Pill>
                </span>
                <span className="mt-1 block break-words text-xs st-mute">{row.summary}</span>
                <span className="mt-1 flex flex-wrap justify-between gap-2 text-xs st-faint">
                  <span className="min-w-0 break-words">{row.sourceDomain}{row.sourceReference ? ` · ${row.sourceReference}` : ''}</span>
                  <span className="min-w-0 break-words">{row.requiredAction ?? ''}</span>
                </span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function WorkspaceView({ workspace, orgId, stage, headingRef }: {
  workspace: Workspace; orgId: string; stage: Stage;
  headingRef: RefObject<HTMLHeadingElement | null>;
}) {
  const { t, lang } = useLang();
  const readiness = workspace.readiness;
  const actualMovements = workspace.timeline.filter((e) => e.eventType === 'ActualMaterialMovement');
  const timeline = [...workspace.timeline].reverse();
  // Progress is a count of evaluated dimensions only — never a fabricated
  // completion figure. Unknown and blocked dimensions stay visible in the bar.
  const dimensions = readiness.dimensions;
  const totalDimensions = dimensions.length || 1;
  const passCount = dimensions.filter((d) => d.status === 'Pass').length;
  const warnCount = dimensions.filter((d) => d.status === 'Warning').length;
  const blockedCount = dimensions.filter((d) => d.status === 'Blocked').length;
  const unknownCount = dimensions.length - passCount - warnCount - blockedCount;
  const progressLabel = tx(t.pvProgress, { done: passCount, total: dimensions.length });
  const progressParts = [
    { key: 'pass', label: t.exStatusPass, count: passCount, color: 'bg-[var(--ok)]' },
    { key: 'warn', label: t.exStatusWarning, count: warnCount, color: 'bg-[var(--warn)]' },
    { key: 'blocked', label: t.exStatusBlocked, count: blockedCount, color: 'bg-[var(--err)]' },
    { key: 'unknown', label: t.exStatusUnknown, count: unknownCount, color: 'bg-[var(--info)]' },
  ];
  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="text-xs st-faint">{workspace.caseNumber} · <StatusText code={workspace.caseStatus} /></p>
          <h3 ref={headingRef} tabIndex={-1} className="font-display text-lg font-bold focus:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2">
            {workspace.taskTitle}
          </h3>
          <p className="text-xs st-mute">
            {t.exTask}: <StatusText code={workspace.taskStatus} /> · <StatusText code={workspace.taskPriority} />
            {workspace.dueDate ? ` · ${workspace.dueDate}` : ''}
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={decisionTone(readiness.decision)}>{decisionLabel(t, readiness.decision)}</Pill>
          <Link className="text-sm font-semibold text-[var(--accent-ink)] underline max-[1279px]:inline-flex max-[1279px]:min-h-[44px] max-[1279px]:items-center" to={`/org/${orgId}/cases/${workspace.caseId}`}>{t.exOpenCase}</Link>
        </div>
      </div>

      <p className="text-xs st-mute">{stage === 'Execution' ? t.exStageHint : formatDateTime(readiness.evaluatedAtUtc, lang)}</p>

      <div className="grid gap-3 lg:grid-cols-2">
        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="text-sm font-semibold">{t.exReadiness}</p>
            <span className="tnum text-xs st-mute">{progressLabel}</span>
          </div>
          <div className="mt-2 flex h-2.5 w-full overflow-hidden rounded-[var(--r-pill)] bg-[var(--surface-tint)]"
            role="img" aria-label={`${t.exReadiness}: ${progressLabel}`}>
            {progressParts.map((part) => (
              <span key={part.key} aria-hidden className={`h-full ${part.color}`}
                style={{ width: `${(part.count / totalDimensions) * 100}%` }} />
            ))}
          </div>
          <dl className="mt-2 flex flex-wrap gap-x-4 gap-y-1 text-xs">
            {progressParts.map((part) => (
              <div key={part.key} className="flex items-center gap-1.5">
                <span aria-hidden className={`h-1.5 w-1.5 rounded-full ${part.color}`} />
                <dt className="st-mute">{part.label}</dt>
                <dd className="tnum font-semibold tabular-nums">{part.count}</dd>
              </div>
            ))}
          </dl>
        </div>

        <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="text-sm font-semibold">{t.opsBlockers}</p>
            <span className={`tnum inline-flex min-w-[1.75rem] items-center justify-center rounded-[var(--r-pill)] border px-2 py-0.5 text-xs font-bold tabular-nums ${
              readiness.blockers.length > 0
                ? 'border-[var(--err)] bg-[var(--err-soft)] text-[var(--err)]'
                : 'border-[var(--border)] bg-[var(--surface-tint)] st-mute'
            }`}>
              {readiness.blockers.length}
            </span>
          </div>
          {readiness.blockers.length === 0 ? (
            <p className="mt-1.5 text-sm st-mute">{t.pvNoBlockers}</p>
          ) : (
            <ul className="mt-1.5 flex flex-col gap-1 text-sm">
              {readiness.blockers.map((blocker, i) => (
                <li key={`${blocker}-${i}`} className="flex items-start gap-1.5">
                  <span aria-hidden className="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full bg-[var(--err)]" />
                  <span className="min-w-0">{blocker}</span>
                </li>
              ))}
            </ul>
          )}
          {readiness.warnings.length > 0 ? (
            <p className="mt-2 text-xs st-mute">
              {t.exWarningCount}: <span className="tnum tabular-nums">{readiness.warnings.length}</span>
            </p>
          ) : null}
        </div>
      </div>

      <div className="grid gap-2 md:grid-cols-2">
        {readiness.dimensions.map((d) => (
          <div key={d.key} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-sm font-semibold">{dimensionLabel(t, d.key)}</span>
              <Pill tone={dimensionTone(d.status)}>{statusLabel(t, d.status)}</Pill>
            </div>
            <p className="mt-1 text-sm">{d.summary}</p>
            <p className="mt-1 text-xs st-faint">{t.exSource}: {d.sourceDomain}{d.sourceReference ? ` · ${d.sourceReference}` : ''}</p>
            {d.requiredAction ? <p className="mt-1 text-xs st-mute">{t.exRequiredAction}: {d.requiredAction}</p> : null}
            {d.details.length > 0 ? <ul className="mt-1 list-disc ps-4 text-xs st-mute">{d.details.map((x, i) => <li key={i}>{x}</li>)}</ul> : null}
          </div>
        ))}
      </div>

      <Section title={t.exMaterialRequirements} hint={t.exMaterialSource}>
        {workspace.materials.length === 0 ? <p className="text-sm st-mute">{t.exNoRequirements}</p> : (
          <div className="table-scroll" role="region" tabIndex={0} aria-label={t.exMaterialRequirements}>
            <table className="w-full min-w-[46rem] text-sm">
              <thead>
                <tr className="text-xs st-mute">
                  <th scope="col" className="p-2 text-start">{t.exItem}</th>
                  <th scope="col" className="p-2 text-end tabular-nums">{t.exRequiredQty}</th>
                  <th scope="col" className="p-2 text-start">{t.exLotPolicy}</th>
                  <th scope="col" className="p-2 text-end tabular-nums">{t.exAvailable}</th>
                  <th scope="col" className="p-2 text-end tabular-nums">{t.exReserved}</th>
                  <th scope="col" className="p-2 text-end tabular-nums">{t.exIssued}</th>
                  <th scope="col" className="p-2 text-end tabular-nums">{t.exEligibleLots}</th>
                  <th scope="col" className="p-2 text-start">{t.exMaterialStatus}</th>
                </tr>
              </thead>
              <tbody>
                {workspace.materials.map((m) => (
                  <tr key={m.requirementId} className="border-t border-[var(--border)] align-top">
                    <td className="p-2">
                      <span className="block font-semibold">{m.sku}</span>
                      <span className="block text-xs st-mute">{m.itemName}</span>
                      <span className="block text-xs st-faint" dir="ltr">{m.requirementId}</span>
                    </td>
                    <td className="tnum p-2 text-end tabular-nums">{formatCount(m.requiredQuantity, lang)} {m.unit}</td>
                    <td className="p-2 text-xs">{m.lotPolicy}</td>
                    <td className="tnum p-2 text-end tabular-nums">{formatCount(m.stockAvailable, lang)}</td>
                    <td className="tnum p-2 text-end tabular-nums">{formatCount(m.reservedForTask, lang)}</td>
                    <td className="tnum p-2 text-end tabular-nums">{formatCount(m.issuedForTask, lang)}</td>
                    <td className="tnum p-2 text-end tabular-nums">{formatCount(m.eligibleLotCount, lang)}{m.earliestEligibleExpiry ? <span className="block text-xs st-faint">{m.earliestEligibleExpiry}</span> : null}</td>
                    <td className="p-2">
                      <Pill tone={materialTone(m.coverageCode)}>{materialLabel(t, m.coverageCode)}</Pill>
                      {m.blockingReason ? <span className="mt-1 block text-xs st-err">{m.blockingReason}</span> : null}
                      <span className="mt-1 block text-xs st-faint">
                        {t.exReservationRefs}: {m.reservationIds.length} · {t.exIssueRefs}: {m.issueIds.length}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Section>

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.exSchedule} hint={t.exScheduleHint}>
          {!workspace.schedule ? <p className="text-sm st-mute">{t.exNoSchedule}</p> : (
            <dl className="grid gap-2 text-sm sm:grid-cols-2">
              <div><dt className="text-xs st-mute">{t.exPlanned}</dt><dd><time dateTime={workspace.schedule.startUtc}>{formatDateTime(workspace.schedule.startUtc, lang)}</time> — <time dateTime={workspace.schedule.endUtc}>{formatDateTime(workspace.schedule.endUtc, lang)}</time></dd></div>
              <div><dt className="text-xs st-mute">{t.exWorkcell}</dt><dd>{workspace.schedule.workcellName}</dd></div>
              <div><dt className="text-xs st-mute">{t.ecPlan}</dt><dd>{workspace.schedule.planName} v{workspace.schedule.versionNumber}</dd></div>
              <div><dt className="text-xs st-mute">{t.durationMinute}</dt><dd className="tnum">{workspace.schedule.minutes}</dd></div>
            </dl>
          )}
        </Section>
        <Section title={t.exQuality} hint={t.exQualityHint}>
          {workspace.qualityHolds.length === 0 ? <p className="text-sm st-mute">{t.exNoQualityHolds}</p> : (
            <ul className="flex flex-col gap-1 text-sm">
              {workspace.qualityHolds.map((h) => (
                <li key={h.holdId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                  <Pill tone="err">{h.scopeKind}</Pill> <span className="ms-2">{h.reason}</span>
                  <span className="block text-xs st-faint"><time dateTime={h.createdAtUtc}>{formatDateTime(h.createdAtUtc, lang)}</time> · <StatusText code={h.status} /></span>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      <Section title={t.exOperations} hint={t.exOperationsHint}>
        {workspace.operations.length === 0 ? <p className="text-sm st-mute">{t.exNoOperations}</p> : (
          <div tabIndex={0} role="region" aria-label={t.exOperations} className="table-scroll">
            <table className="w-full min-w-[34rem] text-sm">
              <thead><tr className="text-xs st-mute"><th scope="col" className="p-2 text-start">{t.docColType}</th><th scope="col" className="p-2 text-start">{t.status}</th><th scope="col" className="p-2 text-start">{t.exDimEquipment}</th><th scope="col" className="p-2 text-start">{t.exDimOperator}</th><th scope="col" className="p-2 text-start">{t.docRunsStarted}</th><th scope="col" className="p-2 text-start">{t.docRunsCompleted}</th><th scope="col" className="p-2 text-start">{t.movements}</th></tr></thead>
              <tbody>
                {workspace.operations.map((o) => (
                  <tr key={o.operationId} className="border-t border-[var(--border)]">
                    <td className="p-2"><StatusText code={o.type} /></td>
                    <td className="p-2">{o.status === 'Skipped' ? t.pvSkipped : <StatusText code={o.status} />}</td>
                    <td className="p-2 tnum text-xs" dir="ltr">{o.equipmentId ?? '—'}</td>
                    <td className="p-2 tnum text-xs" dir="ltr">{o.operatorMembershipId ?? '—'}</td>
                    <td className="p-2 text-xs">{o.startedAtUtc ? <time dateTime={o.startedAtUtc}>{formatDateTime(o.startedAtUtc, lang)}</time> : '—'}</td>
                    <td className="p-2 text-xs">{o.completedAtUtc ? <time dateTime={o.completedAtUtc}>{formatDateTime(o.completedAtUtc, lang)}</time> : '—'}</td>
                    <td className="p-2 tnum text-xs" dir="ltr">{o.movementId ?? '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Section>

      <div className="grid gap-4 lg:grid-cols-2">
        <Section title={t.exChecklist} hint={t.exChecklistHint}>
          {workspace.checklist.length === 0 ? <p className="text-sm st-mute">{t.exNoChecklist}</p> : (
            <ul className="flex flex-col gap-1 text-sm">{workspace.checklist.map((c) => <li key={c.itemId} className="flex items-start justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2"><span className="min-w-0 break-words">{c.text}</span><span className="shrink-0"><Pill tone={c.isDone ? 'ok' : 'warn'}>{c.isDone ? <StatusText code="Done" /> : <StatusText code="Open" />}</Pill></span></li>)}</ul>
          )}
        </Section>
        <Section title={t.exDependencies} hint={t.exDependenciesHint}>
          {workspace.dependencies.length === 0 ? <p className="text-sm st-mute">{t.exNoDependencies}</p> : (
            <ul className="flex flex-col gap-1 text-sm">{workspace.dependencies.map((d) => <li key={d.taskId} className="flex items-start justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2"><span className="min-w-0 break-words">{d.title ?? d.taskId}</span><span className="shrink-0"><Pill tone={d.isComplete ? 'ok' : 'err'}>{d.status ? <StatusText code={d.status} /> : t.exUnknown}</Pill></span></li>)}</ul>
          )}
        </Section>
      </div>

      <Section title={t.exActualMaterials} hint={t.exDataCompleteness}>
        {actualMovements.length === 0 ? <p className="text-sm st-mute">{t.exNoActualMaterials}</p> : (
          <ul className="flex flex-col gap-1 text-sm">
            {actualMovements.map((e, i) => <li key={i} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2"><span className="font-semibold"><EventTypeText code={e.eventType} /></span> · {e.summary}<span className="block text-xs st-faint">{e.sourceDomain} · {e.sourceReference} · <time dateTime={e.occurredAtUtc}>{formatDateTime(e.occurredAtUtc, lang)}</time></span></li>)}
          </ul>
        )}
      </Section>

      <Section title={t.exTimeline} hint={t.exTimelineHint}>
        {timeline.length === 0 ? <p className="text-sm st-mute">{t.exNoTimeline}</p> : (
          <ol className="flex flex-col gap-2" aria-label={t.exTimeline}>
            {timeline.map((e, i) => (
              <li key={`${e.sourceReference}-${i}`} className="border-s-2 border-[var(--border-strong)] ps-3 text-sm">
                <div className="flex flex-wrap items-center justify-between gap-2"><span className="font-semibold"><EventTypeText code={e.eventType} /></span><time dateTime={e.occurredAtUtc} className="text-xs st-faint">{formatDateTime(e.occurredAtUtc, lang)}</time></div>
                {/* A case-history event with no recorded detail falls back to its
                    own action code as the summary — do not repeat the heading. */}
                {e.summary && e.summary !== e.eventType ? <p>{e.summary}</p> : null}
                <p className="text-xs st-faint">{e.sourceDomain} · {e.sourceReference}</p>
              </li>
            ))}
          </ol>
        )}
      </Section>

      <Section title={t.exDataNotes} hint={t.exDataNotesHint}>
        <ul className="flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
          {serverTextList(t, workspace.dataNoteCodes, workspace.dataNotes).map((n, i) => <li key={i}>{n}</li>)}
          {readiness.missingData.map((n, i) => <li key={`missing-${i}`}>{n}</li>)}
        </ul>
      </Section>
    </div>
  );
}


