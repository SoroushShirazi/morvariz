// Module 05: Advanced Production Optimization workspace.
// One route with five tabs: live overview/insights, backlog, optimization &
// proposal review, what-if simulations and resources/setup administration.

import { useEffect, useRef, useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { useApi } from '../components/useApi';
import { useAuth } from '../auth/session';
import {
  ErrorBox, Page, SecondaryButton, Skeleton,
} from '../components/ui';
import { useLang } from '../i18n/lang';
import { PlanningOverviewTab } from '../components/optimization/OverviewTab';
import { PlanningBacklogTab } from '../components/optimization/BacklogTab';
import { PlanningOptimizeTab } from '../components/optimization/OptimizeTab';
import { PlanningSimulationsTab } from '../components/optimization/SimulationsTab';
import { PlanningResourcesTab } from '../components/optimization/ResourcesTab';
import type {
  CalendarView, OptimizationRunListResponse, PlanningBacklogView, PlanningOverviewView,
  PlanningResourcesView, ProductionCapacityView, ResourceUnavailabilityView,
  RoutingSummaryView, ScheduleDetailView, SimulationSummaryView,
} from '../components/optimization/optimizationTypes';

type TabKey = 'overview' | 'backlog' | 'optimize' | 'simulations' | 'resources';

const TABS: { key: TabKey; labelKey: string }[] = [
  { key: 'overview', labelKey: 'po_tab_overview' },
  { key: 'backlog', labelKey: 'po_tab_backlog' },
  { key: 'optimize', labelKey: 'po_tab_optimize' },
  { key: 'simulations', labelKey: 'po_tab_simulations' },
  { key: 'resources', labelKey: 'po_tab_resources' },
];

export function ProductionOptimizationPage() {
  const { orgId = '' } = useParams();
  const { t } = useLang();
  const [tab, setTab] = useState<TabKey>('overview');
  const [selectedRunId, setSelectedRunId] = useState<string | null>(null);
  const lastRunStatus = useRef<string | null>(null);

  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const hasPerm = (permission: string) => {
    if (effPerms.data) {
      return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === permission);
    }
    if (effPerms.error && typeof effPerms.error === 'object' && 'status' in effPerms.error
      && (effPerms.error as { status?: number }).status === 403) return false;
    return true;
  };
  const canManage = hasPerm('scheduling.manage');
  const canApprove = hasPerm('scheduling.approve');
  const canPublish = hasPerm('scheduling.publish');
  const canHold = hasPerm('tasks.update');

  const base = orgId ? `/orgs/${orgId}/production` : null;
  const overview = useApi<PlanningOverviewView>(base ? `${base}/planning/overview` : null);
  const backlog = useApi<PlanningBacklogView>(base ? `${base}/planning/backlog` : null);
  const resources = useApi<PlanningResourcesView>(base ? `${base}/planning/resources` : null);
  const capacity = useApi<ProductionCapacityView>(base ? `${base}/planning/capacity` : null);
  const runs = useApi<OptimizationRunListResponse>(base ? `${base}/optimization-runs?take=50` : null);
  const simulations = useApi<SimulationSummaryView[]>(base ? `${base}/simulations?take=50` : null);
  const calendars = useApi<CalendarView[]>(base ? `${base}/calendars` : null);
  const unavailability = useApi<ResourceUnavailabilityView[]>(base ? `${base}/unavailability` : null);
  const routings = useApi<RoutingSummaryView[]>(base ? `${base}/routings` : null);
  const schedule = useApi<ScheduleDetailView>(
    base && selectedRunId ? `${base}/schedules/proposals/${selectedRunId}` : null,
  );

  // Default selection: active published schedule, otherwise the newest run.
  useEffect(() => {
    if (selectedRunId) return;
    const activeId = overview.data?.activeScheduleRunId ?? null;
    if (activeId) {
      setSelectedRunId(activeId);
      return;
    }
    const first = runs.data?.items[0]?.runId ?? null;
    if (first) setSelectedRunId(first);
  }, [overview.data?.activeScheduleRunId, runs.data, selectedRunId]);

  // Poll background runs until the deterministic engine settles. The interval
  // keeps firing even when a poll returns the same Queued/Running status.
  useEffect(() => {
    const status = schedule.data?.run.status;
    if (!status || (status !== 'Queued' && status !== 'Running')) return;
    const timer = window.setInterval(() => schedule.refresh(), 1200);
    return () => window.clearInterval(timer);
  }, [schedule.data?.run.status, selectedRunId]); // eslint-disable-line react-hooks/exhaustive-deps

  // When a background run completes, refresh dependent read models once.
  useEffect(() => {
    const status = schedule.data?.run.status ?? null;
    if (!status) return;
    const previous = lastRunStatus.current;
    lastRunStatus.current = status;
    if (previous && previous !== status && (status === 'Proposed' || status === 'Failed' || status === 'Cancelled')) {
      runs.refresh();
      overview.refresh();
      backlog.refresh();
      resources.refresh();
    }
  }, [schedule.data?.run.status]); // eslint-disable-line react-hooks/exhaustive-deps

  function refreshAll() {
    overview.refresh();
    backlog.refresh();
    resources.refresh();
    capacity.refresh();
    runs.refresh();
    simulations.refresh();
    calendars.refresh();
    unavailability.refresh();
    routings.refresh();
    if (selectedRunId) schedule.refresh();
  }

  function refreshOperational() {
    overview.refresh();
    backlog.refresh();
    resources.refresh();
    capacity.refresh();
  }

  function selectRun(runId: string) {
    lastRunStatus.current = null;
    setSelectedRunId(runId);
    setTab('optimize');
  }

  function openTab(next: TabKey, runId?: string) {
    if (runId) {
      lastRunStatus.current = null;
      setSelectedRunId(runId);
    }
    setTab(next);
  }

  const activeRun = (overview.data?.activeScheduleRunId
    ? runs.data?.items.find((run) => run.runId === overview.data?.activeScheduleRunId)
    : null) ?? null;

  return (
    <Page
      title={t.po_title}
      eyebrow={t.po_eyebrow}
      description={t.po_desc}
      actions={(
        <div className="flex flex-wrap items-center gap-2">
          <SecondaryButton type="button" onClick={refreshAll}>
            <RefreshCw size={14} aria-hidden="true" />{t.po_refresh}
          </SecondaryButton>
          <Link to={`/org/${orgId}/scheduling`}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-sm font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
            {t.schedTitle}
          </Link>
        </div>
      )}
    >
      <div className="mb-4 min-w-0 overflow-x-auto">
        <div role="tablist" aria-label={t.po_title}
          className="inline-flex min-w-full gap-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 sm:min-w-0">
          {TABS.map((item) => {
            const selected = tab === item.key;
            const text = t[item.labelKey as keyof typeof t];
            return (
              <button key={item.key} type="button" role="tab" id={`po-tab-${item.key}`}
                aria-selected={selected} aria-controls={`po-panel-${item.key}`}
                onClick={() => setTab(item.key)}
                className={`inline-flex min-h-[44px] flex-1 items-center justify-center whitespace-nowrap rounded-[var(--r-sm)] px-3 py-2 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none ${
                  selected
                    ? 'bg-[var(--accent)] text-[var(--on-accent)] shadow-[var(--shadow-1)]'
                    : 'text-[var(--ink)] hover:bg-[var(--bg)]'
                }`}>
                {text}
              </button>
            );
          })}
        </div>
      </div>

      {!orgId ? <ErrorBox error={new Error(t.po_required)} /> : null}
      {effPerms.loading && !effPerms.data && !overview.data ? <Skeleton lines={6} /> : null}

      {orgId ? (
        <div id={`po-panel-${tab}`} role="tabpanel" aria-labelledby={`po-tab-${tab}`} className="min-w-0">
          {tab === 'overview' ? (
            <PlanningOverviewTab orgId={orgId} overview={overview} activeRun={activeRun}
              onRefresh={refreshOperational} onOpenTab={openTab} />
          ) : null}
          {tab === 'backlog' ? (
            <PlanningBacklogTab orgId={orgId} backlog={backlog} canHold={canHold} onChanged={refreshOperational} />
          ) : null}
          {tab === 'optimize' ? (
            <PlanningOptimizeTab
              orgId={orgId} runs={runs} schedule={schedule} resources={resources}
              selectedRunId={selectedRunId} activeRunId={overview.data?.activeScheduleRunId ?? null}
              canManage={canManage} canApprove={canApprove} canPublish={canPublish}
              onSelectRun={selectRun} onChanged={refreshOperational} onRunsChanged={runs.refresh}
            />
          ) : null}
          {tab === 'simulations' ? (
            <PlanningSimulationsTab
              orgId={orgId} runs={runs} backlog={backlog} resources={resources}
              simulations={simulations} canManage={canManage}
              onSimulationsChanged={simulations.refresh} onOpenBacklog={() => setTab('backlog')}
            />
          ) : null}
          {tab === 'resources' ? (
            <PlanningResourcesTab
              orgId={orgId} resources={resources} capacity={capacity} calendars={calendars}
              unavailability={unavailability} routings={routings} backlog={backlog}
              canManage={canManage} onChanged={refreshOperational}
            />
          ) : null}
        </div>
      ) : null}
    </Page>
  );
}
