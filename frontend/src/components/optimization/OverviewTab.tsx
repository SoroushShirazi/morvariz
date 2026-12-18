// Module 05: planning overview tab (active schedule, KPI tiles, bottleneck
// insights, capacity bars, at-risk cases and recent production changes).

import { Activity, AlertTriangle, CalendarClock, ChevronRight, Gauge, RefreshCw } from 'lucide-react';
import { Button, Empty, ErrorBox, Pill, Section, Skeleton } from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime } from '../../i18n/format';
import type { ApiState } from './optimizationTypes';
import type { OptimizationRunView } from './optimizationTypes';
import type { PlanningOverviewView } from './optimizationTypes';
import {
  DurationText, MetricTile, RunStatusPill, SeverityPill, UtilBar, label,
} from './optimizationBits';
import { insightTitleKey } from './optimizationUi';

interface Props {
  orgId: string;
  overview: ApiState<PlanningOverviewView>;
  activeRun: OptimizationRunView | null;
  onRefresh: () => void;
  onOpenTab: (tab: 'overview' | 'backlog' | 'optimize' | 'simulations' | 'resources', runId?: string) => void;
}

export function PlanningOverviewTab({ orgId, overview, activeRun, onRefresh, onOpenTab }: Props) {
  const { t, lang } = useLang();
  const data = overview.data;
  const dict = t as unknown as Record<string, unknown>;

  if (overview.loading && !data) {
    return <Section title={t.po_tab_overview}><Skeleton lines={8} /></Section>;
  }
  if (!data) {
    return (
      <Section title={t.po_tab_overview}>
        <ErrorBox error={overview.error} onRetry={overview.refresh} />
      </Section>
    );
  }

  const insightTitle = (code: string) =>
    label(dict, insightTitleKey(code), code);

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] sm:p-5">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="min-w-0 flex-1 basis-[min(100%,18rem)]">
            <div className="mb-1 flex flex-wrap items-center gap-2">
              <CalendarClock size={16} aria-hidden="true" />
              <h2 className="font-display text-base font-bold">{t.po_activeSchedule}</h2>
              {activeRun ? <RunStatusPill status={activeRun.status} /> : null}
            </div>
            {activeRun ? (
              <>
                <p className="text-xs leading-5 st-mute">
                  {t.po_publishedAt}: {formatDateTime(activeRun.publishedAtUtc ?? activeRun.completedAtUtc ?? activeRun.createdAtUtc, lang)}
                  {' · '}{t.po_policy}: {label(dict, `po_policy_${activeRun.priorityPolicy}`, activeRun.priorityPolicy)}
                  {' · '}{t.po_algorithm}: {activeRun.algorithmName} {activeRun.algorithmVersion}
                </p>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Pill tone="ok">{t.po_activeScheduled}: {data.activeScheduledTasks}</Pill>
                  <Pill tone={data.activeUnscheduledTasks > 0 ? 'warn' : 'mute'}>
                    {t.po_activeUnscheduled}: {data.activeUnscheduledTasks}
                  </Pill>
                  <Pill tone={data.activeLateTasks > 0 ? 'err' : 'mute'}>
                    {t.po_activeLate}: {data.activeLateTasks}
                  </Pill>
                </div>
              </>
            ) : (
              <p className="text-sm st-mute">{t.po_noActiveSchedule}</p>
            )}
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {activeRun ? (
              <Button type="button" onClick={() => onOpenTab('optimize', activeRun.runId)}>
                {t.po_viewProposal}<ChevronRight size={15} aria-hidden="true" />
              </Button>
            ) : (
              <Button type="button" onClick={() => onOpenTab('optimize')}>
                {t.po_generateProposal}<ChevronRight size={15} aria-hidden="true" />
              </Button>
            )}
            <Button type="button" onClick={() => onOpenTab('simulations')}>{t.po_tab_simulations}</Button>
            <Button type="button" onClick={() => onOpenTab('resources')}>{t.po_openResources}</Button>
          </div>
        </div>
      </section>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6">
        <MetricTile label={t.po_openTasks} value={formatCount(data.openTasks, lang)} />
        <MetricTile label={t.po_inProgressTasks} value={formatCount(data.inProgressTasks, lang)} />
        <MetricTile label={t.po_blockedTasks} value={formatCount(data.blockedTasks, lang)} />
        <MetricTile label={t.po_overdueTasks} value={formatCount(data.overdueOpenTasks, lang)} />
        <MetricTile label={t.po_pendingProposals} value={formatCount(data.pendingProposalCount, lang)} />
        <MetricTile label={t.po_activeScheduled} value={formatCount(data.activeScheduledTasks, lang)}
          hint={formatCount(data.activeUnscheduledTasks, lang) + ' ' + t.po_unscheduled} />
      </div>

      <div className="grid min-w-0 gap-4 xl:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)]">
        <Section title={t.po_insights} hint={t.po_insightsHint}
          action={<Pill tone={data.insights.length > 0 ? 'warn' : 'ok'}>{formatCount(data.insights.length, lang)}</Pill>}>
          {data.insights.length === 0 ? (
            <Empty>{t.po_noInsights}</Empty>
          ) : (
            <ul className="flex flex-col gap-2.5">
              {data.insights.map((insight, index) => (
                <li key={`${insight.code}-${insight.resourceId ?? index}`}
                  className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <SeverityPill severity={insight.severity} />
                    <strong className="min-w-0 text-sm">{insightTitle(insight.code)}</strong>
                    {insight.resourceName ? <span className="text-xs st-mute">{insight.resourceName}</span> : null}
                  </div>
                  <p className="mt-1.5 text-xs leading-5">{insight.condition}</p>
                  {insight.evidence.length > 0 ? (
                    <dl className="mt-2 flex flex-wrap gap-1.5">
                      {insight.evidence.slice(0, 6).map((ev) => (
                        <div key={ev.label} className="rounded border border-[var(--border)] px-2 py-1 text-[0.6875rem]">
                          <dt className="inline st-mute">{ev.label}: </dt>
                          <dd className="inline font-semibold tnum">{ev.value}</dd>
                        </div>
                      ))}
                    </dl>
                  ) : null}
                  {insight.affectedCases.length > 0 ? (
                    <p className="mt-2 text-[0.6875rem] st-mute">
                      {t.po_affectedCases}: {insight.affectedCases.slice(0, 5).join(', ')}
                    </p>
                  ) : null}
                  <p className="mt-1.5 text-xs leading-5 st-mute">{insight.operationalImpact}</p>
                  {insight.suggestedAction ? (
                    <p className="mt-1 text-xs leading-5">
                      <span className="font-semibold">{t.po_suggestedAction}: </span>{insight.suggestedAction}
                    </p>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
        </Section>

        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.po_capacity} hint={t.po_capacityHint}
            action={<Gauge size={16} aria-hidden="true" />}>
            {data.capacity.length === 0 ? <Empty>{t.po_workcells}: {t.po_none}</Empty> : (
              <ul className="flex flex-col gap-3">
                {data.capacity.map((cell) => (
                  <li key={cell.workcellId} className="min-w-0">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
                      <span className="min-w-0 truncate font-medium">{cell.workcellName}</span>
                      <Pill tone={cell.overloadedMinutes > 0 ? 'err' : (cell.plannedUtilizationPercent ?? 0) >= 85 ? 'warn' : 'ok'}>
                        {cell.capacity} {t.po_slots}
                      </Pill>
                    </div>
                    <div className="mt-1.5"><UtilBar percent={cell.plannedUtilizationPercent} name={cell.workcellName} /></div>
                    <div className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-[0.6875rem] st-mute tnum">
                      <span>{t.po_available}: <DurationText minutes={cell.availableMinutes} /></span>
                      <span>{t.po_planned}: <DurationText minutes={cell.plannedMinutes} /></span>
                      <span>{t.po_remaining}: <DurationText minutes={cell.remainingMinutes} /></span>
                      {cell.overloadedMinutes > 0 ? (
                        <span className="text-[var(--err)]">{t.po_overloaded}: <DurationText minutes={cell.overloadedMinutes} /></span>
                      ) : null}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.po_atRiskCases}>
            {data.atRiskCases.length === 0 ? <Empty>{t.po_noAtRisk}</Empty> : (
              <ul className="flex flex-col gap-2">
                {data.atRiskCases.map((item) => (
                  <li key={item.caseId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <strong className="text-sm">{item.caseNumber}</strong>
                      <span className="text-xs st-mute">{t.po_dueDate}: {item.dueDate ? formatDateOnly(item.dueDate, lang) : t.po_none}</span>
                    </div>
                    <div className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-xs st-mute">
                      <span>{t.po_openTaskCount}: <b className="tnum">{item.openTasks}</b></span>
                      <span>{t.po_overdueOpen}: <b className="tnum">{item.overdueOpenTasks}</b></span>
                      <span>{t.po_lateScheduled}: <b className="tnum">{item.scheduledLateTasks}</b></span>
                    </div>
                    <div className="mt-1.5 flex flex-wrap gap-1">
                      {item.reasonCodes.map((code) => (
                        <Pill key={code} tone="warn">{code.replaceAll('-', ' ')}</Pill>
                      ))}
                    </div>
                    {item.latestPlannedEndUtc ? (
                      <p className="mt-1 text-[0.6875rem] st-faint">
                        {t.po_latestEnd}: {formatDateTime(item.latestPlannedEndUtc, lang)}
                      </p>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </div>
      </div>

      <div className="grid min-w-0 gap-4 xl:grid-cols-2">
        <Section title={t.po_recentChanges} action={(
          <Button type="button" onClick={onRefresh}><RefreshCw size={14} aria-hidden="true" />{t.po_refresh}</Button>
        )}>
          {data.recentChanges.length === 0 ? <Empty>{t.po_noRecent}</Empty> : (
            <ol className="flex flex-col gap-2">
              {data.recentChanges.map((change, index) => (
                <li key={`${change.occurredAtUtc}-${index}`} className="min-w-0 border-s-2 border-[var(--border)] ps-3">
                  <div className="flex flex-wrap items-center gap-2 text-xs">
                    <Activity size={13} aria-hidden="true" />
                    <strong>{change.caseNumber}</strong>
                    <span className="st-mute">{formatDateTime(change.occurredAtUtc, lang)}</span>
                  </div>
                  <p className="mt-0.5 text-xs">{change.action}{change.detail ? ` — ${change.detail}` : ''}</p>
                </li>
              ))}
            </ol>
          )}
        </Section>

        <Section title={t.po_blockedTasks}
          action={<Button type="button" onClick={() => onOpenTab('backlog')}>{t.po_openBacklog}<ChevronRight size={14} aria-hidden="true" /></Button>}>
          {data.blockedTaskPreviews.length === 0 ? (
            <Empty>{t.po_blockedTasks}: {t.po_none}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {data.blockedTaskPreviews.map((task) => (
                <li key={task.taskId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <strong className="min-w-0 text-sm">{task.title}</strong>
                    <Pill tone="err">
                      {task.blockedCode ? label(dict, `po_blocked_${task.blockedCode.replaceAll('-', '_')}`, task.blockedCode) : t.po_blocked}
                    </Pill>
                  </div>
                  <p className="mt-1 text-xs st-mute">
                    {task.caseNumber}{task.dueDate ? ` · ${t.po_dueDate}: ${formatDateOnly(task.dueDate, lang)}` : ''}
                  </p>
                  {task.statusNote ? <p className="mt-1 text-xs">{task.statusNote}</p> : null}
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      <div className="flex flex-wrap items-center gap-2">
        <Button type="button" onClick={() => onOpenTab('backlog')}>
          <AlertTriangle size={14} aria-hidden="true" />{t.po_openBacklog}
        </Button>
        <Button type="button" onClick={() => onOpenTab('resources')}>{t.po_openResources}</Button>
        <span className="text-[0.6875rem] st-faint">
          {orgId} · {formatDateTime(data.generatedAtUtc, lang)}
        </span>
      </div>
    </div>
  );
}
