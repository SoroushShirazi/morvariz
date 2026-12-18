// Module 04: presentational building blocks for the Case 360 workspace.
// Pure renderers over server read models; they never fetch or mutate data.

import type { ReactNode } from 'react';
import {
  AlertTriangle, CheckCircle2, Clock, Download, FileText, Lock,
} from 'lucide-react';
import {
  Empty, ErrorBox, Pill, SecondaryButton, StatusText,
} from '../ui';
import { useLang } from '../../i18n/lang';
import {
  formatCount, formatDateOnly, formatDateTime, formatMoney,
} from '../../i18n/format';
import { statusLabel } from '../workforce/workforceUi';
import {
  actionLabel, actionStyleClass, actorSideLabel, attentionReason, attentionTone,
  categoryLabel, dueStateTone, dueStateLabel, eventCategoryLabel, eventTypeLabel,
  formatByteSize, humanizeCode, milestoneCodeLabel, milestoneStateLabel, priorityLabel,
  priorityTone, shipmentMethodLabel, specialStatusLabel, stageLabel, statusTone,
  taskKindLabel, visibilityLabel,
  type Case360Mode, type CaseAttentionItem, type CaseWorkspaceAction,
  type CaseWorkspaceApprovalSummary, type CaseWorkspaceDeliverySummary,
  type CaseWorkspaceFinancialSummary, type CaseWorkspaceMilestone,
  type CaseWorkspaceOverview, type CaseWorkspaceProductionSummary,
  type CaseWorkspaceQualitySummary, type CaseWorkspaceTimelineItem,
  type Tone,
} from './model';

export type RenderHrefLink = (
  href: string,
  className: string,
  children: ReactNode,
  key: string,
) => ReactNode;

/** Statuses outside the shared status dictionary fall back to the shared
 * localized StatusText component (never a raw key). */
export function CodeText({ code }: { code: string }) {
  const { t } = useLang();
  const special = specialStatusLabel(t, code);
  return <>{special ?? <StatusText code={code} />}</>;
}

function StatCard({ label, value }: { label: string; value: ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
      <dt className="break-words text-[0.68rem] font-semibold st-mute">{label}</dt>
      <dd className="tnum mt-0.5 break-words text-lg font-bold text-[var(--ink)]">{value}</dd>
    </div>
  );
}

export function InfoRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
      <dt className="text-[0.68rem] font-semibold st-mute">{label}</dt>
      <dd className="mt-0.5 break-words text-sm font-semibold text-[var(--ink)]" dir="auto">{children}</dd>
    </div>
  );
}

export function SectionStateNotice({
  kind, onRetry,
}: {
  kind: 'forbidden' | 'unavailable';
  onRetry?: () => void;
}) {
  const { t } = useLang();
  if (kind === 'forbidden') {
    return (
      <div
        role="status"
        className="flex min-w-0 items-start gap-2.5 rounded-[var(--r-md)] border border-[var(--border-strong)] bg-[var(--surface-tint)] p-3.5 text-sm"
      >
        <Lock aria-hidden className="mt-0.5 h-4 w-4 shrink-0 st-mute" />
        <p className="min-w-0 break-words st-mute">{t.wsSectionForbidden}</p>
      </div>
    );
  }
  return (
    <div
      role="alert"
      className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3.5 text-sm"
    >
      <div className="flex min-w-0 items-start gap-2.5">
        <AlertTriangle aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--warn)]" />
        <p className="min-w-0 break-words font-semibold text-[var(--ink)]">{t.wsSectionUnavailable}</p>
      </div>
      {onRetry ? (
        <SecondaryButton type="button" onClick={onRetry} className="self-start">
          {t.retry}
        </SecondaryButton>
      ) : null}
    </div>
  );
}

export function AttentionBody({
  items, mode, renderLink,
}: {
  items: CaseAttentionItem[];
  mode: Case360Mode;
  renderLink?: RenderHrefLink;
}) {
  const { t } = useLang();
  if (items.length === 0) {
    return (
      <p className="flex items-start gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm st-mute" role="status">
        <CheckCircle2 aria-hidden className="mt-0.5 h-4 w-4 shrink-0 text-[var(--ok)]" />
        <span className="min-w-0 break-words">{t.wsAttentionEmpty}</span>
      </p>
    );
  }
  const linkClass =
    'inline-flex min-h-[44px] shrink-0 items-center gap-1 rounded-[var(--r-pill)] px-2.5 text-xs font-semibold text-[var(--accent-ink)] underline-offset-4 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]';
  return (
    <ol className="flex min-w-0 flex-col gap-2">
      {items.map((item) => {
        const reason = attentionReason(t, item, mode);
        const href = item.href ?? '';
        const link = href
          ? renderLink
            ? renderLink(href, linkClass, t.wsAttentionView, `link-${item.code}-${item.relatedId ?? ''}`)
            : (
              <a key={`link-${item.code}`} href={href} className={linkClass}>
                {t.wsAttentionView}
              </a>
            )
          : null;
        return (
          <li
            key={`${item.code}-${item.relatedId ?? ''}-${item.section}`}
            className="flex min-w-0 flex-wrap items-start justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
          >
            <div className="flex min-w-0 flex-1 basis-[min(100%,16rem)] flex-col gap-1">
              <div className="flex flex-wrap items-center gap-1.5">
                <Pill tone={attentionTone(item.priority)}>{priorityLabel(t, item.priority)}</Pill>
                <span className="text-[0.68rem] font-semibold st-mute">{categoryLabel(t, item.category)}</span>
              </div>
              <p className="min-w-0 break-words text-sm font-semibold leading-6 text-[var(--ink)]" dir="auto">
                {reason}
              </p>
            </div>
            {link}
          </li>
        );
      })}
    </ol>
  );
}

export function ActionsBar({
  actions, renderLink,
}: {
  actions: CaseWorkspaceAction[];
  renderLink?: RenderHrefLink;
}) {
  const { t } = useLang();
  if (actions.length === 0) return <p className="text-sm st-mute">{t.wsSectionEmpty}</p>;
  return (
    <ul className="flex min-w-0 flex-wrap items-center gap-2">
      {actions.map((action) => {
        const className = actionStyleClass(action.style);
        const label = actionLabel(t, action.key);
        const content = (
          <>
            <span className="min-w-0 break-words">{label}</span>
          </>
        );
        return (
          <li key={action.key} className="min-w-0 max-w-full">
            {renderLink
              ? renderLink(action.href, className, content, action.key)
              : (
                <a href={action.href} className={className}>
                  {content}
                </a>
              )}
          </li>
        );
      })}
    </ul>
  );
}

const MILESTONE_TONES: Record<string, Tone | undefined> = {
  Completed: 'ok',
  Current: 'info',
  Upcoming: 'mute',
  Blocked: 'err',
  Unknown: 'warn',
  NotApplicable: 'mute',
};

export function MilestonesList({ milestones }: { milestones?: CaseWorkspaceMilestone[] | null }) {
  const { t, lang } = useLang();
  if (!milestones || milestones.length === 0) return null;
  return (
    <div className="min-w-0">
      <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsMilestones}</h3>
      <ol className="flex min-w-0 flex-wrap gap-2">
        {[...milestones].sort((a, b) => a.sequence - b.sequence).map((m) => (
          <li
            key={`${m.code}-${m.sequence}`}
            className="flex min-w-0 max-w-full flex-wrap items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs"
          >
            <Pill tone={MILESTONE_TONES[m.state] ?? 'mute'}>
              <span className="break-words">{milestoneCodeLabel(t, m.code)}</span>
            </Pill>
            <span className="break-words st-mute">{milestoneStateLabel(t, m.state)}</span>
            {m.completedAtUtc ? (
              <span className="tnum st-faint">{formatDateTime(m.completedAtUtc, lang)}</span>
            ) : null}
          </li>
        ))}
      </ol>
    </div>
  );
}

function SummaryStrip({
  overview,
}: {
  overview: CaseWorkspaceOverview;
}) {
  const { t, lang } = useLang();
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
        <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
          <dt className="text-[0.68rem] font-semibold st-mute">{t.wsStage}</dt>
          <dd className="mt-0.5 break-words text-sm font-bold text-[var(--ink)]" dir="auto">
            {stageLabel(t, overview.stage)}
          </dd>
        </div>
        <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
          <dt className="text-[0.68rem] font-semibold st-mute">{t.wsDueState}</dt>
          <dd className="mt-0.5">
            <Pill tone={dueStateTone(overview.dueState)}>{dueStateLabel(t, overview.dueState)}</Pill>
          </dd>
        </div>
        <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
          <dt className="text-[0.68rem] font-semibold st-mute">{t.wsAttentionCount}</dt>
          <dd className="tnum mt-0.5 text-sm font-bold text-[var(--ink)]">
            {formatCount(overview.attentionCount, lang)}
          </dd>
        </div>
        <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2">
          <dt className="text-[0.68rem] font-semibold st-mute">{t.wsMilestones}</dt>
          <dd className="mt-0.5 break-words text-sm font-bold text-[var(--ink)]" dir="auto">
            {overview.customerStatus
              ? stageLabel(t, overview.customerStatus)
              : overview.milestones && overview.milestones.length > 0
                ? milestoneCodeLabel(t, overview.milestones.find((m) => m.state === 'Current')?.code ?? overview.milestones[0].code)
                : t.wsNoValue}
          </dd>
        </div>
      </dl>
      <MilestonesList milestones={overview.milestones} />
    </div>
  );
}

export function OverviewStrip({
  overview, mode,
}: {
  overview: CaseWorkspaceOverview;
  mode: Case360Mode;
}) {
  const { t } = useLang();
  return (
    <div className="min-w-0">
      {mode === 'portal' && overview.customerActionRequired ? (
        <p className="mb-2 flex items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] px-3 py-2 text-xs font-semibold text-[var(--ink)]" role="status">
          <Clock aria-hidden className="h-3.5 w-3.5 shrink-0" />
          <span className="break-words">{t.wsCustomerActionRequired}</span>
        </p>
      ) : null}
      <SummaryStrip overview={overview} />
    </div>
  );
}

export function ProductionBody({ data }: { data: CaseWorkspaceProductionSummary }) {
  const { t, lang } = useLang();
  const wfAssignments = data.workforceAssignments ?? [];
  const empty = data.tasks.length === 0 && data.recentOperations.length === 0
    && data.scheduleAllocations.length === 0 && wfAssignments.length === 0;
  if (empty) return <Empty>{t.wsProdEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
        <StatCard label={t.wsProdTotal} value={formatCount(data.totalTasks, lang)} />
        <StatCard label={t.wsProdOpen} value={formatCount(data.open, lang)} />
        <StatCard label={t.wsProdInProgress} value={formatCount(data.inProgress, lang)} />
        <StatCard label={t.wsProdBlocked} value={formatCount(data.blocked, lang)} />
        <StatCard label={t.wsProdCompleted} value={formatCount(data.completed, lang)} />
        <StatCard label={t.wsProdRework} value={formatCount(data.reworkActive, lang)} />
        <StatCard label={t.wsProdOverdue} value={formatCount(data.overdueOpen, lang)} />
      </dl>

      <div className="min-w-0">
        <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsProdTasks}</h3>
        {data.tasks.length === 0 ? (
          <p className="text-sm st-mute">{t.wsSectionEmpty}</p>
        ) : (
          <ul className="flex min-w-0 flex-col gap-2">
            {data.tasks.map((task) => (
              <li key={task.taskId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(task.status)}><CodeText code={task.status} /></Pill>
                  <Pill tone="mute">{taskKindLabel(t, task.kind)}</Pill>
                  <Pill tone={priorityTone(task.priority)}>{priorityLabel(t, task.priority)}</Pill>
                  {task.isOverdue ? <Pill tone="err">{t.wsTaskOverdue}</Pill> : null}
                </div>
                <p className="mt-1.5 break-words text-sm font-bold text-[var(--ink)]" dir="auto">{task.title}</p>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {task.assignedName ? (
                    <span className="break-words">{t.wsTaskAssignee.replace('{name}', task.assignedName)}</span>
                  ) : null}
                  {task.dueDate ? (
                    <span className="tnum">{t.wsTaskDue.replace('{date}', formatDateOnly(task.dueDate, lang))}</span>
                  ) : null}
                </div>
                {task.statusNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">{task.statusNote}</p>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </div>

      {data.recentOperations.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsProdOperations}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.recentOperations.map((op) => (
              <li key={op.operationId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(op.status)}><CodeText code={op.status} /></Pill>
                  <span className="break-words text-xs font-semibold st-mute" dir="auto">{op.type}</span>
                </div>
                <p className="mt-1 break-words text-xs" dir="auto">{op.taskTitle}</p>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {op.operatorName ? <span className="break-words">{op.operatorName}</span> : null}
                  {op.startedAtUtc ? <span className="tnum">{formatDateTime(op.startedAtUtc, lang)}</span> : null}
                  {op.completedAtUtc ? <span className="tnum">{formatDateTime(op.completedAtUtc, lang)}</span> : null}
                </div>
                {op.outcome ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">
                    {t.wsOperationOutcome.replace('{value}', op.outcome)}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {data.scheduleAllocations.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsProdAllocations}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.scheduleAllocations.map((a) => (
              <li key={a.allocationId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <span className="break-words font-semibold" dir="auto">{a.workcellName}</span>
                  {a.locked ? <Pill tone="warn">{t.wsAllocLocked}</Pill> : null}
                  {a.isManual ? <Pill tone="mute">{t.wsAllocManual}</Pill> : null}
                </div>
                <p className="mt-1 break-words text-xs st-mute" dir="auto">{a.taskTitle}</p>
                <p className="tnum mt-1 break-words text-xs st-mute">
                  {t.wsAllocationWindow
                    .replace('{start}', formatDateTime(a.startUtc, lang))
                    .replace('{end}', formatDateTime(a.endUtc, lang))
                    .replace('{minutes}', formatCount(a.minutes, lang))}
                </p>
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {wfAssignments.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wf_ws_title}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {wfAssignments.map((w) => (
              <li key={w.taskId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <span className="break-words font-semibold" dir="auto">
                    {w.technicianName || t.wf_ws_unassigned}
                  </span>
                  {w.jobTitle ? (
                    <span className="break-words text-xs st-mute" dir="auto">{w.jobTitle}</span>
                  ) : null}
                  <Pill tone={statusTone(w.assignmentStatus)}>
                    {statusLabel(t as unknown as Record<string, unknown>, w.assignmentStatus)}
                  </Pill>
                </div>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {w.operationName ? <span className="break-words" dir="auto">{w.operationName}</span> : null}
                  {w.workcellName ? <span className="break-words" dir="auto">{w.workcellName}</span> : null}
                  {w.plannedStartUtc && w.plannedEndUtc ? (
                    <span className="tnum break-words">
                      {t.wf_ws_window}: {formatDateTime(w.plannedStartUtc, lang)} – {formatDateTime(w.plannedEndUtc, lang)}
                    </span>
                  ) : null}
                </div>
                {w.qualificationSummary ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">{w.qualificationSummary}</p>
                ) : null}
                {w.verifiedSkills && w.verifiedSkills.length > 0 ? (
                  <div className="mt-1.5 flex min-w-0 flex-wrap items-center gap-1.5">
                    <span className="text-[0.68rem] font-bold st-mute">{t.wf_ws_skills}:</span>
                    {w.verifiedSkills.map((skill) => (
                      <Pill key={skill} tone="ok">{skill}</Pill>
                    ))}
                  </div>
                ) : (
                  <p className="mt-1 text-xs st-mute">{t.wf_ws_noSkills}</p>
                )}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}

export function QualityBody({ data }: { data: CaseWorkspaceQualitySummary }) {
  const { t, lang } = useLang();
  const empty = data.inspections.length === 0 && data.releases.length === 0
    && data.nonconformances.length === 0 && data.activeHolds.length === 0;
  if (empty) return <Empty>{t.wsQualityEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
        <StatCard label={t.wsQualityInspections} value={formatCount(data.totalInspections, lang)} />
        <StatCard label={t.wsQualityPassed} value={formatCount(data.passed, lang)} />
        <StatCard label={t.wsQualityFailed} value={formatCount(data.failed, lang)} />
        <StatCard label={t.wsQualityPendingReview} value={formatCount(data.pendingReview, lang)} />
        <StatCard label={t.wsQualityApproved} value={formatCount(data.approved, lang)} />
        <StatCard label={t.wsQualityRejected} value={formatCount(data.rejected, lang)} />
        <StatCard label={t.wsQualityOpenNcr} value={formatCount(data.openNonconformances, lang)} />
        <StatCard label={t.wsQualityHolds} value={formatCount(data.activeHolds.length, lang)} />
      </dl>

      {data.inspections.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsQualityInspections}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.inspections.map((i) => (
              <li key={i.inspectionId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(i.verdict)}><CodeText code={i.verdict} /></Pill>
                  <Pill tone={statusTone(i.reviewStatus)}><CodeText code={i.reviewStatus} /></Pill>
                  {i.taskTitle ? <span className="break-words text-xs st-mute" dir="auto">{i.taskTitle}</span> : null}
                </div>
                {i.reason ? (
                  <p className="mt-1.5 break-words text-sm font-semibold" dir="auto">{i.reason}</p>
                ) : null}
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {i.inspectorName ? <span>{t.wsQualityInspector}: {i.inspectorName}</span> : null}
                  <span className="tnum">{formatDateTime(i.createdAtUtc, lang)}</span>
                </div>
                {i.reviewedByName || i.reviewedAtUtc ? (
                  <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                    {i.reviewedByName ? (
                      <span>{t.wsQualityReviewedBy.replace('{name}', i.reviewedByName)}</span>
                    ) : null}
                    {i.reviewedAtUtc ? <span className="tnum">{formatDateTime(i.reviewedAtUtc, lang)}</span> : null}
                  </div>
                ) : null}
                {i.reviewNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">
                    {t.wsQualityReviewNote}: {i.reviewNote}
                  </p>
                ) : null}
                {i.observations.length > 0 ? (
                  <div className="mt-2 min-w-0">
                    <h4 className="mb-1 text-[0.68rem] font-bold st-mute">{t.wsQualityObservations}</h4>
                    <ul className="flex min-w-0 flex-col gap-1 text-xs">
                      {i.observations.map((o) => (
                        <li key={o.observationId} className="min-w-0 break-words" dir="auto">
                          <span className="font-semibold">{o.item}</span>: {o.observedValue}
                          {o.unit ? ` ${o.unit}` : ''}
                          {o.result ? ` — ${o.result}` : ''}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {data.releases.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsQualityReleases}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.releases.map((r) => (
              <li key={r.releaseId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(r.status)}><CodeText code={r.status} /></Pill>
                  <span className="tnum text-xs st-mute">{formatDateTime(r.requestedAtUtc, lang)}</span>
                </div>
                {r.requestedByName ? (
                  <p className="mt-1 break-words text-xs st-mute">
                    {t.wsQualityRequestedBy.replace('{name}', r.requestedByName)}
                  </p>
                ) : null}
                {r.requestNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">{t.wsQualityRequestNote}: {r.requestNote}</p>
                ) : null}
                {r.decidedAtUtc ? (
                  <p className="mt-1 break-words text-xs st-mute">
                    {r.decidedByName ? `${r.decidedByName} — ` : ''}
                    {t.wsQualityDecidedAt.replace('{date}', formatDateTime(r.decidedAtUtc, lang))}
                  </p>
                ) : null}
                {r.decisionNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">{r.decisionNote}</p>
                ) : null}
                {r.restrictionReason ? (
                  <p className="mt-1 break-words text-xs" dir="auto">
                    {t.wsQualityRestriction}: {r.restrictionReason}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {data.nonconformances.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsQualityNcr}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.nonconformances.map((n) => (
              <li key={n.ncrId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(n.status)}><CodeText code={n.status} /></Pill>
                  <span className="break-words text-xs st-mute" dir="auto">{n.category}</span>
                </div>
                <p className="mt-1.5 break-words font-bold" dir="auto">{n.title}</p>
                <p className="mt-1 break-words text-xs st-mute" dir="auto">{n.description}</p>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {n.ownerName ? <span>{t.wsQualityOwner}: {n.ownerName}</span> : null}
                  <span className="tnum">{formatDateTime(n.createdAtUtc, lang)}</span>
                </div>
                {n.resolutionNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">
                    {t.wsQualityResolution}: {n.resolutionNote}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}

      {data.activeHolds.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsQualityHolds}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.activeHolds.map((h) => (
              <li key={h.holdId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm">
                <p className="break-words font-semibold" dir="auto">{h.reason}</p>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs text-[var(--ink)]">
                  <span>{t.wsQualityScope}: {humanizeCode(h.scopeKind)}</span>
                  <span className="tnum">{formatDateTime(h.createdAtUtc, lang)}</span>
                </div>
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}

export function ApprovalsBody({
  data, mode,
}: {
  data: CaseWorkspaceApprovalSummary;
  mode: Case360Mode;
}) {
  const { t, lang } = useLang();
  const empty = data.approvals.length === 0 && data.revisionRequests.length === 0;
  if (empty) return <Empty>{t.wsApprovalsEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3">
        <StatCard label={t.wsApprovalsApproved} value={formatCount(data.approvedCount, lang)} />
        <StatCard label={t.wsApprovalsRejected} value={formatCount(data.rejectedCount, lang)} />
        <StatCard label={t.wsApprovalsPendingRevisions} value={formatCount(data.pendingRevisionCount, lang)} />
      </dl>

      {data.approvals.length > 0 ? (
        <ul className="flex min-w-0 flex-col gap-2">
          {data.approvals.map((a) => (
            <li key={a.approvalId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
              <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                <Pill tone={statusTone(a.decision)}><CodeText code={a.decision} /></Pill>
                <Pill tone="mute">{t.wsFileVersionShort.replace('{n}', String(a.assetVersion))}</Pill>
                {a.isPinned ? <Pill tone="craft">{t.wsApprovalsPinned}</Pill> : null}
                {a.portalVisible ? <Pill tone="info">{t.wsApprovalsVisible}</Pill> : null}
              </div>
              <p className="mt-1.5 break-all text-sm font-bold" dir="ltr">
                {a.fileName ?? t.wsNoValue}
              </p>
              <p className="mt-1 break-words text-xs" dir="auto">
                {t.wsApprovalsReason}: {a.reason}
              </p>
              <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                {mode === 'staff' && a.createdByName ? (
                  <span>{t.wsApprovalsDecisionBy.replace('{name}', a.createdByName)}</span>
                ) : null}
                <span className="tnum">{formatDateTime(a.createdAtUtc, lang)}</span>
              </div>
            </li>
          ))}
        </ul>
      ) : null}

      {data.revisionRequests.length > 0 ? (
        <div className="min-w-0">
          <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsApprovalsRequests}</h3>
          <ul className="flex min-w-0 flex-col gap-2">
            {data.revisionRequests.map((r) => (
              <li key={r.requestId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(r.status)}><CodeText code={r.status} /></Pill>
                  {r.tooth ? (
                    <span className="tnum rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-xs font-semibold" dir="ltr">
                      {t.wsApprovalsTooth}: {r.tooth}
                    </span>
                  ) : null}
                </div>
                <p className="mt-1.5 break-all text-xs font-semibold" dir="ltr">{r.fileName ?? r.assetId}</p>
                <p className="mt-1 break-words text-sm" dir="auto">{t.wsApprovalsRequest}: {r.body}</p>
                <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                  {mode === 'staff' && r.createdByName ? (
                    <span>{t.wsApprovalsRequestedBy.replace('{name}', r.createdByName)}</span>
                  ) : null}
                  <span className="tnum">{formatDateTime(r.createdAtUtc, lang)}</span>
                </div>
                {r.resolutionNote ? (
                  <p className="mt-1 break-words text-xs st-mute" dir="auto">
                    {t.wsApprovalsResolution}: {r.resolutionNote}
                  </p>
                ) : null}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
    </div>
  );
}

export function DeliveryBody({ data }: { data: CaseWorkspaceDeliverySummary }) {
  const { t, lang } = useLang();
  if (data.shipments.length === 0) return <Empty>{t.wsDeliveryEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-3">
      <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-3">
        <StatCard
          label={t.wsDeliveryLatest}
          value={data.latestStatus ? <CodeText code={data.latestStatus} /> : t.wsNoValue}
        />
        <StatCard label={t.wsDeliveryTotal} value={formatCount(data.totalShipments, lang)} />
      </dl>
      <ul className="flex min-w-0 flex-col gap-2">
        {data.shipments.map((s) => (
          <li key={s.shipmentId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
            <div className="flex min-w-0 flex-wrap items-center gap-1.5">
              <Pill tone={statusTone(s.status)}><CodeText code={s.status} /></Pill>
              <span className="tnum break-all text-xs font-bold" dir="ltr">{s.shipmentNumber}</span>
            </div>
            {s.method ? (
              <p className="mt-1 break-words text-xs st-mute">{t.wsDeliveryMethod}: {shipmentMethodLabel(t, s.method)}</p>
            ) : null}
            <dl className="mt-2 grid min-w-0 gap-2 sm:grid-cols-2">
              {s.trackingRef ? <InfoRow label={t.wsDeliveryTracking}>{s.trackingRef}</InfoRow> : null}
              {s.receiverName ? <InfoRow label={t.wsDeliveryReceiver}>{s.receiverName}</InfoRow> : null}
              {s.addressSnapshot ? <InfoRow label={t.wsDeliveryAddress}>{s.addressSnapshot}</InfoRow> : null}
              {s.proofNote ? <InfoRow label={t.wsDeliveryProof}>{s.proofNote}</InfoRow> : null}
              {s.failureReason ? <InfoRow label={t.wsDeliveryFailure}>{s.failureReason}</InfoRow> : null}
              {s.returnReason ? <InfoRow label={t.wsDeliveryReturn}>{s.returnReason}</InfoRow> : null}
              {s.handedOverAtUtc ? (
                <InfoRow label={t.wsDeliveryHandedOver}>{formatDateTime(s.handedOverAtUtc, lang)}</InfoRow>
              ) : null}
              {s.deliveredAtUtc ? (
                <InfoRow label={t.wsDeliveryDelivered}>{formatDateTime(s.deliveredAtUtc, lang)}</InfoRow>
              ) : null}
            </dl>
          </li>
        ))}
      </ul>
    </div>
  );
}

export function FinancialBody({ data }: { data: CaseWorkspaceFinancialSummary }) {
  const { t, lang } = useLang();
  if (data.invoices.length === 0) return <Empty>{t.wsFinanceEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-4">
      <div className="flex min-w-0 flex-wrap items-center gap-2">
        <Pill tone={data.overdueInvoiceCount > 0 ? 'err' : 'ok'}>
          {t.wsFinanceOverdue}: {formatCount(data.overdueInvoiceCount, lang)}
        </Pill>
      </div>
      {data.totals.length > 0 ? (
        <ul className="flex min-w-0 flex-col gap-2">
          {data.totals.map((total) => (
            <li key={total.currency} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <p className="text-xs font-bold" dir="ltr">{total.currency}</p>
              <dl className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
                <InfoRow label={t.wsFinanceInvoiced}>{formatMoney(total.invoiced, total.currency, lang)}</InfoRow>
                <InfoRow label={t.wsFinancePaid}>{formatMoney(total.paid, total.currency, lang)}</InfoRow>
                <InfoRow label={t.wsFinanceOutstanding}>{formatMoney(total.outstanding, total.currency, lang)}</InfoRow>
              </dl>
            </li>
          ))}
        </ul>
      ) : null}
      <ul className="flex min-w-0 flex-col gap-2">
        {data.invoices.map((inv) => (
          <li key={inv.invoiceId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
            <div className="flex min-w-0 flex-wrap items-center gap-1.5">
              <Pill tone={statusTone(inv.status)}><CodeText code={inv.status} /></Pill>
              <span className="tnum break-all text-xs font-bold" dir="ltr">{inv.invoiceNumber}</span>
            </div>
            <dl className="mt-2 grid min-w-0 gap-2 sm:grid-cols-3">
              <InfoRow label={t.wsFinanceSubtotal}>{formatMoney(inv.subtotal, inv.currency, lang)}</InfoRow>
              <InfoRow label={t.wsFinanceDiscount}>{formatMoney(inv.discountAmount, inv.currency, lang)}</InfoRow>
              <InfoRow label={t.wsFinanceTotal}>{formatMoney(inv.total, inv.currency, lang)}</InfoRow>
              <InfoRow label={t.wsFinancePaidAmount}>{formatMoney(inv.paidAmount, inv.currency, lang)}</InfoRow>
              <InfoRow label={t.wsFinanceBalance}>{formatMoney(inv.balance, inv.currency, lang)}</InfoRow>
              {inv.issuedAtUtc ? (
                <InfoRow label={t.wsFinanceIssuedAt}>{formatDateTime(inv.issuedAtUtc, lang)}</InfoRow>
              ) : null}
              {inv.dueDate ? (
                <InfoRow label={t.wsFinanceDueDate}>{formatDateOnly(inv.dueDate, lang)}</InfoRow>
              ) : null}
            </dl>
            {inv.payments.length > 0 ? (
              <div className="mt-2 min-w-0">
                <h3 className="mb-1 text-[0.68rem] font-bold st-mute">{t.wsFinancePayments}</h3>
                <ul className="flex min-w-0 flex-col gap-1">
                  {inv.payments.map((p) => (
                    <li key={p.paymentId} className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
                      <span className="tnum font-bold">{formatMoney(p.amount, p.currency, lang)}</span>
                      {p.method ? <span className="break-words st-mute">{t.wsFinancePaymentMethod}: {p.method}</span> : null}
                      {p.reference ? <span className="break-all st-mute">{t.wsFinancePaymentRef}: {p.reference}</span> : null}
                      <span className="tnum st-faint">{formatDateTime(p.createdAtUtc, lang)}</span>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
          </li>
        ))}
      </ul>
    </div>
  );
}

export function FilesList({
  files, mode, onDownload, downloadingId,
}: {
  files: CaseWorkspaceFileSummaryLike[];
  mode: Case360Mode;
  onDownload?: (file: CaseWorkspaceFileSummaryLike) => void;
  downloadingId?: string | null;
}) {
  const { t, lang } = useLang();
  if (files.length === 0) return <Empty>{t.wsFilesEmpty}</Empty>;
  return (
    <ul className="flex min-w-0 flex-col gap-2">
      {files.map((f) => (
        <li key={f.assetId} className="flex min-w-0 flex-wrap items-start justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <div className="flex min-w-0 flex-1 basis-[min(100%,16rem)] items-start gap-2">
            <FileText aria-hidden className="mt-0.5 h-4 w-4 shrink-0 st-mute" />
            <div className="min-w-0">
              <p className="break-all text-sm font-bold text-[var(--ink)]" dir="ltr">{f.fileName}</p>
              <div className="mt-1 flex flex-wrap items-center gap-1.5">
                <Pill tone="mute">{t.wsFileVersionShort.replace('{n}', String(f.version))}</Pill>
                {f.isLatestVersion
                  ? <Pill tone="ok">{t.wsFileLatest}</Pill>
                  : <Pill tone="mute">{t.wsFileSuperseded}</Pill>}
                {mode === 'staff' && f.portalVisible
                  ? <Pill tone="info">{t.wsFileClinicVisible}</Pill>
                  : null}
                {mode === 'staff' && f.portalVisible === false
                  ? <Pill tone="mute">{t.wsFileInternalOnly}</Pill>
                  : null}
              </div>
              <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                <span className="tnum">{formatByteSize(f.sizeBytes)}</span>
                <span className="tnum">{formatDateTime(f.createdAtUtc, lang)}</span>
                {mode === 'staff' && f.uploadedByName ? (
                  <span className="break-words">{t.wsFileUploadedBy.replace('{name}', f.uploadedByName)}</span>
                ) : null}
              </div>
            </div>
          </div>
          {onDownload ? (
            <button
              type="button"
              onClick={() => onDownload(f)}
              disabled={downloadingId === f.assetId}
              className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs font-semibold text-[var(--ink)] transition-colors hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] disabled:opacity-60"
            >
              <Download aria-hidden className="h-3.5 w-3.5" />
              <span>{t.download}</span>
            </button>
          ) : null}
        </li>
      ))}
    </ul>
  );
}

export interface CaseWorkspaceFileSummaryLike {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  version: number;
  createdAtUtc: string;
  uploadedByMembershipId?: string | null;
  uploadedByName?: string | null;
  role?: string | null;
  portalVisible?: boolean | null;
  supersedesAssetId?: string | null;
  isLatestVersion: boolean;
}

export function TimelineList({
  items, mode, onLoadMore, hasMore, loadingMore, loadError, onRetry,
}: {
  items: CaseWorkspaceTimelineItem[];
  mode: Case360Mode;
  onLoadMore?: () => void;
  hasMore?: boolean;
  loadingMore?: boolean;
  loadError?: unknown;
  onRetry?: () => void;
}) {
  const { t, lang } = useLang();
  if (items.length === 0 && !hasMore) return <Empty>{t.wsTimelineEmpty}</Empty>;
  return (
    <div className="flex min-w-0 flex-col gap-3">
      {items.length === 0 ? (
        <p className="text-sm st-mute">{t.wsTimelineEmpty}</p>
      ) : (
        <ol className="flex min-w-0 flex-col gap-2">
          {items.map((item) => (
            <li key={item.id} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
              <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                <Pill tone="info">
                  <span className="break-words">{eventCategoryLabel(t, item)}</span>
                </Pill>
                <span className="break-words text-sm font-bold text-[var(--ink)]">
                  {eventTypeLabel(t, lang, item.eventType)}
                </span>
                {item.versionLabel ? (
                  <span className="tnum rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.68rem] font-semibold" dir="ltr">
                    {item.versionLabel}
                  </span>
                ) : null}
                {mode === 'staff' ? (
                  <Pill tone={item.visibility === 'INTERNAL' ? 'warn' : 'ok'}>
                    {visibilityLabel(t, item.visibility)}
                  </Pill>
                ) : null}
              </div>
              <div className="mt-1 flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1 text-xs st-mute">
                <span className="tnum">{formatDateTime(item.occurredAtUtc, lang)}</span>
                <span className="break-words">
                  {mode === 'staff' && item.actorName
                    ? item.actorName
                    : actorSideLabel(t, item.actorSide)}
                </span>
              </div>
              {item.detail ? (
                <p className="mt-1.5 break-words text-sm leading-6 text-[var(--ink)]" dir="auto">
                  {item.detail}
                </p>
              ) : null}
            </li>
          ))}
        </ol>
      )}
      {loadError ? <ErrorBox error={loadError} onRetry={onRetry} /> : null}
      {hasMore && onLoadMore ? (
        <SecondaryButton
          type="button"
          onClick={onLoadMore}
          disabled={!!loadingMore}
          className="self-start"
        >
          {loadingMore ? t.wsLoadingMore : t.wsLoadMore}
        </SecondaryButton>
      ) : null}
    </div>
  );
}

export function SectionErrorOrEmpty({ state, onRetry }: { state: 'forbidden' | 'unavailable'; onRetry?: () => void }) {
  return <SectionStateNotice kind={state} onRetry={onRetry} />;
}
