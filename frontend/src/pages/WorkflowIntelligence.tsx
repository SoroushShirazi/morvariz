// MP23: Workflow Intelligence Center. Every value comes from the deterministic
// overview/instances API; the UI never computes an operational metric or
// invents a threshold. Charts are simple, labeled bars with an accessible table
// equivalent; the workflow map preserves business direction in RTL.

import { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api } from '../api/client';
import { formatCount, formatDateTime } from '../i18n/format';
import { dateLocaleOf, tx, useLang, type Lang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';
import {
  Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section,
  Select, Skeleton, StatusText, TextArea, TextInput, type PillTone,
} from '../components/ui';
import { useApi } from '../components/useApi';

interface WorkflowStage {
  key: string; labelKey: string; terminal: boolean; entersAtField?: string | null;
  currentCount: number; activeCount: number; medianAgeHours?: number | null;
  ageSample: number; ageEligible: number; ageLimitationKey?: string | null;
}
interface WorkflowTransition {
  from: string; to: string; triggerKey: string; observedCount: number;
  evidenceKey: string; limitationKey?: string | null;
}
interface WorkflowDefinition {
  key: string; nameKey: string; descriptionKey: string; source: string; version: string;
  stages: WorkflowStage[]; transitions: WorkflowTransition[];
  currentInstances: number; activeInstances: number;
}
interface WorkflowMetrics {
  totalInstances: number; activeInstances: number; createdInWindow: number;
  completedInWindow: number; cancelledInWindow: number; blocked: number;
  reworkActive: number; inspections: number; failedInspections: number;
  activeHolds: number; dependencyEdges: number; blockedDependencyEdges: number;
  activeHandoffs: number; incomingHandoffs: number;
  medianOpenAgeHours?: number | null; openAgeSample: number;
  medianInProgressAgeHours?: number | null; inProgressAgeSample: number;
  medianLifetimeHours?: number | null; lifetimeSample: number;
  medianActiveSpanHours?: number | null; activeSpanSample: number;
  medianCaseCycleHours?: number | null; caseCycleSample: number;
}
interface WorkflowEvidence {
  kind: string; id: string; label: string; detail?: string | null;
  route?: string | null; atUtc?: string | null; status?: string | null;
}
interface WorkflowInsight {
  key: string; code: string; workflow: string; stage?: string | null;
  severity: string; reliability: string; sampleSize: number; denominator: number;
  primaryValue?: number | null; unit: string; baselineValue?: number | null;
  recommendationKey: string;
  evidence: WorkflowEvidence[]; limitationKeys: string[];
  reviewStatus?: string | null; reviewNote?: string | null; reviewedAtUtc?: string | null;
}
interface WorkflowCoverage {
  key: string; eligible: number; measured: number; state: string; explanationKey: string;
}
interface WorkloadRow {
  membershipId?: string | null; memberName?: string | null; activeTasks: number;
  openTasks: number; inProgressTasks: number; blockedTasks: number; activeRework: number;
  medianActiveAgeHours?: number | null; ageSample: number;
}
interface WorkcellRow {
  workcellId?: string | null; name: string; equipmentCount: number; activeTasks: number;
  activeOperations: number; completedOperationsInWindow: number;
  medianOperationHours?: number | null; operationSample: number;
}
interface ReworkRow {
  taskId: string; caseId: string; caseNumber?: string | null; title: string;
  status: string; createdAtUtc: string; completedAtUtc?: string | null;
  sourceInspectionId?: string | null; sourceReason?: string | null; route?: string | null;
}
interface DependencyRow {
  taskId: string; taskTitle: string; taskStatus: string; dependsOnTaskId: string;
  dependsOnTitle: string; dependsOnStatus: string; blocking: boolean;
  caseNumber?: string | null; route?: string | null;
}
interface HandoffRow {
  handoffId: string; caseId: string; caseNumber?: string | null; status: string;
  taskId?: string | null; createdAtUtc: string; ageHours: number; route?: string | null;
}
interface WorkflowPermissions {
  canReadCases: boolean; canReadQuality: boolean; canReadEquipment: boolean;
  canReviewInsights: boolean;
}
interface WorkflowOverview {
  workflow: string; generatedAtUtc: string; windowStartUtc: string; windowDays: number;
  dataCap: number; workflows: WorkflowDefinition[]; selected: WorkflowDefinition;
  metrics: WorkflowMetrics; insights: WorkflowInsight[]; workcells: WorkcellRow[];
  workload: WorkloadRow[];
  rework: ReworkRow[]; dependencies: DependencyRow[]; handoffs: HandoffRow[];
  coverage: WorkflowCoverage[]; limitationKeys: string[]; permissions: WorkflowPermissions;
}
interface WorkflowInstance {
  workflow: string; id: string; recordId: string; caseId?: string | null;
  caseNumber?: string | null; title: string; status: string; kind?: string | null;
  priority?: string | null; assignedMembershipId?: string | null; assignedTo?: string | null;
  workcellName?: string | null; createdAtUtc: string; stageEnteredAtUtc?: string | null;
  ageHours?: number | null; ageStateKey?: string | null; completedAtUtc?: string | null;
  lifetimeHours?: number | null; openDependencies: number; blockingDependencies: number;
  blocker?: string | null; isRework: boolean; route?: string | null;
}
interface WorkflowInstancePage {
  workflow: string; items: WorkflowInstance[]; total: number; page: number; pageSize: number;
  generatedAtUtc: string; limitationKeys: string[];
}

const TABS = ['overview', 'instances', 'dependencies', 'workload', 'rework', 'workcells', 'coverage'] as const;
type Tab = (typeof TABS)[number];

function labelOf(t: Dict, key: string): string {
  const dict = t as Record<string, string>;
  return dict[key] ?? key;
}

function stageLabel(t: Dict, stage: string): string {
  switch (stage) {
    case 'open': return t.wfStageOpen;
    case 'inProgress': return t.wfStageInProgress;
    case 'blocked': return t.wfStageBlocked;
    case 'completed': return t.wfStageCompleted;
    case 'cancelled': return t.wfStageCancelled;
    case 'draft': return t.wfStageDraft;
    case 'submitted': return t.wfStageSubmitted;
    case 'accepted': return t.wfStageAccepted;
    case 'rejected': return t.wfStageRejected;
    default: return stage;
  }
}

function flowFromLabel(t: Dict, from: string): string {
  if (from === 'active') return t.wfFromActive;
  if (from === 'openOrBlocked') return t.wfFromOpenOrBlocked;
  return stageLabel(t, from);
}

function triggerLabel(t: Dict, key: string): string {
  switch (key) {
    case 'wfTriggerStart': return t.wfTriggerStart;
    case 'wfTriggerBlock': return t.wfTriggerBlock;
    case 'wfTriggerResume': return t.wfTriggerResume;
    case 'wfTriggerComplete': return t.wfTriggerComplete;
    case 'wfTriggerCancel': return t.wfTriggerCancel;
    case 'wfTriggerSubmit': return t.wfTriggerSubmit;
    case 'wfTriggerAccept': return t.wfTriggerAccept;
    case 'wfTriggerReject': return t.wfTriggerReject;
    case 'wfTriggerRevise': return t.wfTriggerRevise;
    default: return key;
  }
}

function insightTitle(t: Dict, code: string): string {
  switch (code) {
    case 'queue-age-open': return t.wfInsightQueueAgeOpen;
    case 'queue-age-inprogress': return t.wfInsightQueueAgeInProgress;
    case 'blocked-work': return t.wfInsightBlockedWork;
    case 'dependency-blocker': return t.wfInsightDependencyBlocker;
    case 'rework-recorded': return t.wfInsightRework;
    case 'handoff-unclaimed': return t.wfInsightHandoff;
    case 'quality-failures': return t.wfInsightQuality;
    case 'submitted-aging': return t.wfInsightSubmittedAging;
    default: return code;
  }
}

function limitationLabel(t: Dict, key: string): string {
  switch (key) {
    case 'wfLimitReadOnly': return t.wfLimitReadOnly;
    case 'wfLimitNoSla': return t.wfLimitNoSla;
    case 'wfLimitNoRootCause': return t.wfLimitNoRootCause;
    case 'wfLimitBoundedHistory': return t.wfLimitBoundedHistory;
    case 'wfLimitTaskEventsAggregate': return t.wfLimitTaskEventsAggregate;
    case 'wfLimitBlockedAge': return t.wfLimitBlockedAge;
    case 'wfLimitWorkcellAttribution': return t.wfLimitWorkcellAttribution;
    case 'wfLimitHandoffCompletion': return t.wfLimitHandoffCompletion;
    case 'wfLimitFirstStart': return t.wfLimitFirstStart;
    case 'wfLimitTransitionSource': return t.wfLimitTransitionSource;
    case 'wfLimitRevisionSource': return t.wfLimitRevisionSource;
    case 'wfLimitSubmittedTimestamp': return t.wfLimitSubmittedTimestamp;
    case 'wfLimitDecisionTimestamp': return t.wfLimitDecisionTimestamp;
    case 'wfLimitCaseHistory': return t.wfLimitCaseHistory;
    case 'wfLimitCancelledTime': return t.wfLimitCancelledTime;
    case 'wfLimitStatusNote': return t.wfLimitStatusNote;
    case 'wfLimitDependencyCurrent': return t.wfLimitDependencyCurrent;
    case 'wfLimitReworkDenominator': return t.wfLimitReworkDenominator;
    case 'wfLimitQualityCause': return t.wfLimitQualityCause;
    case 'wfLimitReworkLink': return t.wfLimitReworkLink;
    case 'wfLimitCompletedBaseline': return t.wfLimitCompletedBaseline;
    case 'wfLimitOpenAgeBasis': return t.wfLimitOpenAgeBasis;
    default: return key;
  }
}

function recommendationLabel(t: Dict, key: string): string {
  switch (key) {
    case 'wfRecommendQueueAge': return t.wfRecommendQueueAge;
    case 'wfRecommendBlocked': return t.wfRecommendBlocked;
    case 'wfRecommendDependency': return t.wfRecommendDependency;
    case 'wfRecommendRework': return t.wfRecommendRework;
    case 'wfRecommendHandoff': return t.wfRecommendHandoff;
    case 'wfRecommendQuality': return t.wfRecommendQuality;
    case 'wfRecommendSubmitted': return t.wfRecommendSubmitted;
    default: return key;
  }
}

function coverageStateLabel(t: Dict, state: string): string {
  switch (state) {
    case 'measured': return t.wfCoverageMeasuredState;
    case 'partial': return t.wfCoveragePartial;
    case 'not-instrumented': return t.wfCoverageNotInstrumented;
    default: return state;
  }
}

function coverageExplanation(t: Dict, key: string): string {
  switch (key) {
    case 'wfCoverageCreatedAt': return t.wfCoverageCreatedAt;
    case 'wfCoverageFirstStart': return t.wfCoverageFirstStart;
    case 'wfCoverageBlockedAge': return t.wfCoverageBlockedAge;
    case 'wfCoverageCompletedAt': return t.wfCoverageCompletedAt;
    case 'wfCoverageOperationTimes': return t.wfCoverageOperationTimes;
    case 'wfCoverageWorkcellAttribution': return t.wfCoverageWorkcellAttribution;
    case 'wfCoverageSubmittedAt': return t.wfCoverageSubmittedAt;
    case 'wfCoverageDecidedAt': return t.wfCoverageDecidedAt;
    case 'wfCoverageCaseCycle': return t.wfCoverageCaseCycle;
    default: return key;
  }
}

function coverageKeyLabel(t: Dict, key: string): string {
  switch (key) {
    case 'task-open-age': return t.wfCoverageTaskOpenAge;
    case 'task-inprogress-age': return t.wfCoverageTaskInProgressAge;
    case 'task-blocked-age': return t.wfCoverageTaskBlockedAge;
    case 'task-lifetime': return t.wfCoverageTaskLifetime;
    case 'task-active-span': return t.wfCoverageTaskActiveSpan;
    case 'operation-duration': return t.wfCoverageOperationDuration;
    case 'workcell-attribution': return t.wfCoverageWorkcell;
    case 'case-submitted-age': return t.wfCoverageCaseSubmittedAge;
    case 'case-decision-time': return t.wfCoverageCaseDecision;
    case 'case-cycle': return t.wfCoverageCaseCycleKey;
    default: return key;
  }
}

function severityLabel(t: Dict, severity: string): string {
  return severity === 'attention' ? t.wfAttention : t.wfInfo;
}

function reliabilityLabel(t: Dict, reliability: string): string {
  return reliability === 'measured' ? t.wfMeasured : t.wfLimited;
}

function numberText(lang: Lang, value: number, digits = 1): string {
  return new Intl.NumberFormat(dateLocaleOf(lang), {
    maximumFractionDigits: digits,
  }).format(value);
}

function metricText(t: Dict, lang: Lang, value?: number | null, unit?: string): string {
  if (value === null || value === undefined) return t.wfUnavailable;
  switch (unit) {
    case 'hours': return `${numberText(lang, value)} ${t.wfHoursUnit}`;
    case 'percent': return `${numberText(lang, value)}%`;
    case 'tasks': return `${numberText(lang, value, 0)} ${value === 1 ? t.wfTaskUnit : t.wfTasksUnit}`;
    case 'edges': return `${numberText(lang, value, 0)} ${value === 1 ? t.wfEdgeUnit : t.wfEdgesUnit}`;
    default: return numberText(lang, value);
  }
}

function ageText(t: Dict, lang: Lang, value?: number | null): string {
  return value === null || value === undefined
    ? t.wfAgeUnavailable
    : `${numberText(lang, value)} ${t.wfHoursUnit}`;
}

function stageStatus(stage: string): string {
  switch (stage) {
    case 'inProgress': return 'InProgress';
    case 'open': return 'Open';
    case 'blocked': return 'Blocked';
    case 'completed': return 'Completed';
    case 'cancelled': return 'Cancelled';
    case 'draft': return 'Draft';
    case 'submitted': return 'Submitted';
    case 'accepted': return 'Accepted';
    case 'rejected': return 'Rejected';
    default: return stage;
  }
}

function kindLabel(t: Dict, kind?: string | null): string {
  if (kind === 'Rework') return t.wfKindRework;
  if (kind === 'Standard') return t.wfKindStandard;
  return kind ?? '';
}

export function WorkflowIntelligencePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const workflow = params.get('workflow') === 'case' ? 'case' : 'production';
  const days = Math.max(1, Number(params.get('days') ?? '30') || 30);
  const tab = TABS.includes((params.get('tab') ?? '') as Tab)
    ? (params.get('tab') as Tab) : 'overview';
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1);
  const status = params.get('status') ?? '';
  const kind = params.get('kind') ?? '';
  const workcell = params.get('workcell') ?? '';
  const q = params.get('q') ?? '';
  const insightKey = params.get('insight') ?? '';
  const [search, setSearch] = useState(q);
  useEffect(() => { setSearch(q); }, [q]);
  const [reviewNote, setReviewNote] = useState('');
  const [reviewBusy, setReviewBusy] = useState(false);
  const [reviewError, setReviewError] = useState<unknown>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const overview = useApi<WorkflowOverview>(orgId
    ? `/orgs/${orgId}/workflow-intelligence/overview?workflow=${workflow}&days=${days}`
    : null);
  const instances = useApi<WorkflowInstancePage>(orgId && tab === 'instances'
    ? `/orgs/${orgId}/workflow-intelligence/instances?workflow=${workflow}`
      + `&status=${encodeURIComponent(status)}&kind=${encodeURIComponent(kind)}`
      + `&workcell=${encodeURIComponent(workcell)}&q=${encodeURIComponent(q)}`
      + `&page=${page}&pageSize=25&days=${days}`
    : null);

  function commit(patch: Record<string, string | null>) {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === '') next.delete(key); else next.set(key, value);
    }
    setParams(next, { replace: true });
  }

  const data = overview.data;
  const selected = data?.insights.find((i) => i.key === insightKey) ?? data?.insights[0];

  useEffect(() => {
    setReviewNote(selected?.reviewNote ?? '');
    setReviewError(null);
  }, [selected?.key, selected?.reviewStatus, selected?.reviewNote]);

  const maxStage = useMemo(
    () => Math.max(1, ...(data?.selected.stages.map((s) => s.currentCount) ?? [1])),
    [data?.selected.stages],
  );

  async function saveReview(statusValue: string) {
    if (!orgId || !selected || reviewBusy) return;
    setReviewBusy(true);
    setReviewError(null);
    setNotice(null);
    try {
      await api(`/orgs/${orgId}/workflow-intelligence/insights/review`, {
        method: 'POST',
        body: JSON.stringify({
          workflow,
          days,
          insightKey: selected.key,
          status: statusValue,
          note: reviewNote.trim() || null,
        }),
      });
      setNotice(t.wfReviewSaved);
      overview.refresh();
    } catch (err) {
      setReviewError(err);
    } finally {
      setReviewBusy(false);
    }
  }

  if (overview.loading && !data) return <Skeleton lines={10} />;
  if (overview.error) return (
    <Page title={t.wfTitle} eyebrow={t.wfEyebrow} description={t.wfIntro}>
      <ErrorBox error={overview.error} onRetry={overview.refresh} />
    </Page>
  );
  if (!data) return <Empty>{t.wfNoData}</Empty>;

  const m = data.metrics;
  const qualityValue = data.permissions.canReadQuality
    ? `${formatCount(m.inspections, lang)} · ${formatCount(m.failedInspections, lang)} ${t.wfFailures}`
    : t.wfUnavailable;
  const qualityNote = data.permissions.canReadQuality ? t.wfInspectionsUnit : t.wfNoQualityPermission;
  const stageOf = (key: string) => data.selected.stages.find((stage) => stage.key === key);
  const summary = workflow === 'production'
    ? [
        [t.wfActiveTasks, formatCount(m.activeInstances, lang), t.wfTasksUnit],
        [t.wfBlockedTasks, formatCount(m.blocked, lang), t.wfTasksUnit],
        [t.wfReworkActive, formatCount(m.reworkActive, lang), t.wfTasksUnit],
        [t.wfDependencyBlockers, formatCount(m.blockedDependencyEdges, lang), t.wfEdgesUnit],
        [t.wfActiveHandoffs, formatCount(m.activeHandoffs, lang), t.wfTasksUnit],
        [t.wfInsightCount, formatCount(data.insights.length, lang), t.wfInsightsUnit],
      ] as const
    : [
        [t.wfActiveCases, formatCount(m.activeInstances, lang), t.wfCasesUnit],
        [t.wfStageDraft, formatCount(stageOf('draft')?.currentCount ?? 0, lang), t.wfCasesUnit],
        [t.wfStageSubmitted, formatCount(stageOf('submitted')?.currentCount ?? 0, lang), t.wfCasesUnit],
        [t.wfStageAccepted, formatCount(stageOf('accepted')?.currentCount ?? 0, lang), t.wfCasesUnit],
        [t.wfCompletedWindow, formatCount(m.completedInWindow, lang), t.wfCasesUnit],
        [t.wfInsightCount, formatCount(data.insights.length, lang), t.wfInsightsUnit],
      ] as const;
  const flowItems = workflow === 'production'
    ? [
        [t.wfMedianOpen, ageText(t, lang, m.medianOpenAgeHours), tx(t.wfSampleOf, { sample: formatCount(m.openAgeSample, lang), eligible: formatCount(m.openAgeSample, lang) })],
        [t.wfMedianProgress, ageText(t, lang, m.medianInProgressAgeHours), tx(t.wfSampleOf, { sample: formatCount(m.inProgressAgeSample, lang), eligible: formatCount(m.inProgressAgeSample, lang) })],
        [t.wfMedianLifetime, ageText(t, lang, m.medianLifetimeHours), tx(t.wfSampleOf, { sample: formatCount(m.lifetimeSample, lang), eligible: formatCount(m.lifetimeSample, lang) })],
        [t.wfMedianActiveSpan, ageText(t, lang, m.medianActiveSpanHours), tx(t.wfSampleOf, { sample: formatCount(m.activeSpanSample, lang), eligible: formatCount(m.activeSpanSample, lang) })],
        [t.wfCompletedWindow, formatCount(m.completedInWindow, lang), t.wfTasksUnit],
        [t.wfInspections, qualityValue, qualityNote],
      ]
    : [
        [t.wfStageDraft, ageText(t, lang, stageOf('draft')?.medianAgeHours), tx(t.wfSampleOf, { sample: formatCount(stageOf('draft')?.ageSample ?? 0, lang), eligible: formatCount(stageOf('draft')?.ageEligible ?? 0, lang) })],
        [t.wfStageSubmitted, ageText(t, lang, stageOf('submitted')?.medianAgeHours), tx(t.wfSampleOf, { sample: formatCount(stageOf('submitted')?.ageSample ?? 0, lang), eligible: formatCount(stageOf('submitted')?.ageEligible ?? 0, lang) })],
        [t.wfStageAccepted, ageText(t, lang, stageOf('accepted')?.medianAgeHours), tx(t.wfSampleOf, { sample: formatCount(stageOf('accepted')?.ageSample ?? 0, lang), eligible: formatCount(stageOf('accepted')?.ageEligible ?? 0, lang) })],
        [t.wfCaseCycle, ageText(t, lang, m.medianCaseCycleHours), tx(t.wfSampleOf, { sample: formatCount(m.caseCycleSample, lang), eligible: formatCount(m.caseCycleSample, lang) })],
        [t.wfCompletedWindow, formatCount(m.completedInWindow, lang), t.wfCasesUnit],
        [t.wfInspections, qualityValue, qualityNote],
      ];

  return (
    <Page
      title={t.wfTitle}
      eyebrow={t.wfEyebrow}
      description={t.wfIntro}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <Link
            to={`/org/${orgId}/copilot`}
            className="inline-flex min-h-[44px] items-center rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-semibold hover:border-[var(--accent)]"
          >
            {t.wfAskCopilot}
          </Link>
          <SecondaryButton type="button" onClick={() => overview.refresh()}>{t.wfRefresh}</SecondaryButton>
        </div>
      }
    >
      <div className="flex flex-col gap-3">
        <div className="flex flex-wrap items-center gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 shadow-[var(--shadow-1)]">
          <label className="inline-flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1">
            <span className="shrink-0 text-xs font-semibold st-mute">{t.wfWorkflow}</span>
            <Select value={workflow} onChange={(e) => commit({
              workflow: e.target.value, tab: null, insight: null,
              status: null, page: null, kind: null, workcell: null, q: null,
            })} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !border-0 !bg-transparent !px-1 !py-0 !shadow-none text-sm font-semibold">
              <option value="production">{t.wfProduction}</option>
              <option value="case">{t.wfCase}</option>
            </Select>
          </label>
          <label className="inline-flex items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1">
            <span className="shrink-0 text-xs font-semibold st-mute">{t.wfPeriod}</span>
            <Select value={String(days)} onChange={(e) => commit({
              days: e.target.value, page: null, insight: null,
            })} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !w-auto !border-0 !bg-transparent !px-1 !py-0 !shadow-none text-sm font-semibold">
              <option value="7">{t.wfDays7}</option>
              <option value="30">{t.wfDays30}</option>
              <option value="90">{t.wfDays90}</option>
            </Select>
          </label>
          <div className="min-w-0 basis-full text-xs st-faint sm:flex-1 sm:basis-auto">
            <p>{t.wfDataAsOf}: {formatDateTime(data.generatedAtUtc, lang)}</p>
            <p>{t.wfWindow}: {formatDateTime(data.windowStartUtc, lang)} → {t.wfNow}</p>
            <p>{tx(t.wfDataCap, { cap: formatCount(data.dataCap, lang) })}</p>
          </div>
        </div>

        <dl className="grid grid-cols-2 gap-2 sm:grid-cols-3 xl:grid-cols-6">
          {summary.map(([label, value, unit], i) => {
            const tone: PillTone = i === 1 || i === 2 || i === 3 ? 'warn' : i === 0 ? 'info' : 'mute';
            return (
              <div key={label} className="relative overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 shadow-[var(--shadow-1)] ps-4">
                <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[tone]}`} />
                <dt className="text-[11px] font-semibold st-mute">{label}</dt>
                <dd className="tnum mt-0.5 text-xl font-bold">{value}</dd>
                <dd className="text-[10px] st-faint">{unit}</dd>
              </div>
            );
          })}
        </dl>

        <Section
          title={t.wfMap}
          hint={workflow === 'production' ? t.wfProduction : t.wfCase}
        >
          <div dir="ltr" style={{ direction: 'ltr' }} className="grid gap-2 sm:grid-cols-2 xl:grid-cols-3">
            {data.selected.stages.length === 0 ? <Empty>{t.wfNoData}</Empty> : null}
            {data.selected.stages.map((stage) => (
              <button
                key={stage.key}
                type="button"
                data-stage={stage.key}
                dir="auto"
                onClick={() => commit({
                  tab: 'instances', status: stageStatus(stage.key), page: null, insight: null,
                })}
                className="group min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-start shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:bg-[var(--surface-tint)]"
              >
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <p className="min-w-0 truncate text-xs font-bold" dir="auto">{stageLabel(t, stage.key)}</p>
                  <p className="tnum text-2xl font-bold leading-none">{formatCount(stage.currentCount, lang)}</p>
                </div>
                <div className="mt-2 h-2 overflow-hidden rounded-full bg-[var(--surface-2)]" aria-hidden>
                  <div
                    className="h-full rounded-full bg-[var(--accent)] transition-[width] duration-300 ease-[var(--ease-out)] group-hover:bg-[var(--accent-ink)]"
                    style={{ width: `${Math.max(3, (stage.currentCount / maxStage) * 100)}%` }}
                  />
                </div>
                <div className="mt-1.5 flex flex-wrap items-center justify-between gap-x-2 gap-y-0.5 text-[10px] st-faint">
                  <span>{t.wfActive}: <span className="tnum font-semibold">{formatCount(stage.activeCount, lang)}</span></span>
                  <span>{t.wfMedianAge}: <span className="tnum font-semibold">{ageText(t, lang, stage.medianAgeHours)}</span></span>
                </div>
                <p className="mt-0.5 text-[9px] st-faint">
                  {tx(t.wfSampleOf, {
                    sample: formatCount(stage.ageSample, lang),
                    eligible: formatCount(stage.ageEligible, lang),
                  })}
                </p>
              </button>
            ))}
          </div>
            <div tabIndex={0} className="mt-3 max-h-[68vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)]">
            <table className="w-full min-w-[620px] text-xs" aria-label={t.wfTransitions}>
              <thead>
                <tr className={tableHeadRow}>
                  <th className={tableHeadCell}>{t.wfFrom}</th>
                  <th className={tableHeadCell}>{t.wfTo}</th>
                  <th className={tableHeadCell}>{t.wfTrigger}</th>
                  <th className={tableHeadCell}>{t.wfObserved}</th>
                  <th className={tableHeadCell}>{t.wfLimitations}</th>
                </tr>
              </thead>
              <tbody>
                {data.selected.transitions.map((tr) => (
                  <tr key={`${tr.from}-${tr.to}-${tr.triggerKey}`} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                    <td className="py-1.5 pe-2">{flowFromLabel(t, tr.from)}</td>
                    <td className="py-1.5 pe-2">{stageLabel(t, tr.to)}</td>
                    <td className="py-1.5 pe-2">{triggerLabel(t, tr.triggerKey)}</td>
                    <td className="tnum py-1.5 pe-2 font-semibold">{formatCount(tr.observedCount, lang)}</td>
                    <td className="py-1.5 pe-2 text-[10px] st-faint">
                      {tr.limitationKey ? limitationLabel(t, tr.limitationKey) : '—'}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>

        <SegmentedTabs
          ariaLabel={t.wfTitle}
          value={tab}
          onChange={(next) => commit({ tab: next, page: next === 'instances' ? '1' : null, insight: null })}
          items={TABS.map((item) => ({
            id: item,
            label: item === 'overview' ? t.wfTabOverview
              : item === 'instances' ? t.wfTabInstances
                : item === 'dependencies' ? t.wfTabDependencies
                  : item === 'workload' ? t.wfTabWorkload
                    : item === 'rework' ? t.wfTabRework
                      : item === 'workcells' ? t.wfTabWorkcells
                        : t.wfTabCoverage,
          }))}
        />

        {tab === 'overview' ? (
          <div className="flex flex-col gap-3">
            <Section title={t.wfFlowMeasures} hint={t.wfFlowMeasuresHint}>
              <dl className="grid grid-cols-2 gap-2 sm:grid-cols-3 xl:grid-cols-6">
                {flowItems.map(([label, value, note]) => (
                  <div key={label} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 ps-3.5">
                    <span aria-hidden className="absolute inset-y-0 start-0 w-[3px] bg-[var(--info)]" />
                    <dt className="text-[10px] font-semibold st-mute">{label}</dt>
                    <dd className="tnum mt-0.5 text-sm font-bold">{value}</dd>
                    <dd className="text-[9px] st-faint">{note}</dd>
                  </div>
                ))}
              </dl>
              <p className="mt-2 text-[10px] st-faint">
                {data.permissions.canReadQuality
                  ? `${t.wfHolds}: ${formatCount(m.activeHolds, lang)}`
                  : `${t.wfHolds}: ${t.wfUnavailable}`}
                {workflow === 'production'
                  ? ` · ${t.wfIncomingHandoffs}: ${formatCount(m.incomingHandoffs, lang)}`
                  : ''}
              </p>
            </Section>
            <div className="grid min-w-0 gap-3 xl:grid-cols-[minmax(0,1fr)_340px]">
            <Section title={t.wfInsights} hint={`${data.insights.length}`}>
              {data.insights.length === 0 ? <Empty>{t.wfNoInsights}</Empty> : (
                <ul className="flex flex-col gap-2">
                  {data.insights.map((insight) => (
                    <li key={insight.key}>
                      <button
                        type="button"
                        onClick={() => commit({ insight: insight.key })}
                        aria-pressed={selected?.key === insight.key}
                        className={`relative w-full overflow-hidden rounded-[var(--r-md)] border p-3 ps-4 text-start shadow-[var(--shadow-1)] transition-colors ${
                          selected?.key === insight.key
                            ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                            : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                        }`}
                      >
                        <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${statAccent[insight.severity === 'attention' ? 'warn' : 'info']}`} />
                        <div className="flex flex-wrap items-center justify-between gap-1.5">
                          <span className="text-sm font-bold">{insightTitle(t, insight.code)}</span>
                          <span className="flex gap-1">
                            <Pill tone={insight.severity === 'attention' ? 'warn' : 'info'}>
                              {severityLabel(t, insight.severity)}
                            </Pill>
                            <Pill tone={insight.reliability === 'measured' ? 'ok' : 'info'}>
                              {reliabilityLabel(t, insight.reliability)}
                            </Pill>
                          </span>
                        </div>
                        <p className="tnum mt-1 text-lg font-bold">
                          {metricText(t, lang, insight.primaryValue, insight.unit)}
                        </p>
                        <p className="text-[10px] st-faint">
                          {tx(t.wfSampleOf, {
                            sample: formatCount(insight.sampleSize, lang),
                            eligible: formatCount(insight.denominator, lang),
                          })}
                          {insight.baselineValue !== null && insight.baselineValue !== undefined
                            ? ` · ${t.wfBaseline}: ${metricText(t, lang, insight.baselineValue, insight.unit)}`
                            : ''}
                        </p>
                        {insight.reviewStatus ? (
                          <p className="mt-1 text-[10px] font-semibold st-mute">
                            {t.wfReviewStatus}: {labelOf(t, `wfReview${insight.reviewStatus}`)}
                          </p>
                        ) : null}
                      </button>
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-2 text-[10px] st-faint">{t.wfInsightNote}</p>
            </Section>

            <aside className="flex min-w-0 flex-col gap-3">
              {selected ? (
                <Section title={t.wfInsightDetail} hint={t.wfInsightDetailHint}>
                  <h3 className="text-sm font-bold">{insightTitle(t, selected.code)}</h3>
                  <div className="mt-1 flex flex-wrap gap-1">
                    <Pill tone={selected.severity === 'attention' ? 'warn' : 'info'}>
                      {severityLabel(t, selected.severity)}
                    </Pill>
                    <Pill tone={selected.reliability === 'measured' ? 'ok' : 'info'}>
                      {reliabilityLabel(t, selected.reliability)}
                    </Pill>
                  </div>
                  <dl className="mt-2 grid grid-cols-2 gap-1.5 text-xs">
                    <div>
                      <dt className="st-faint">{t.wfValue}</dt>
                      <dd className="font-semibold">{metricText(t, lang, selected.primaryValue, selected.unit)}</dd>
                    </div>
                    <div>
                      <dt className="st-faint">{t.wfBaseline}</dt>
                      <dd className="font-semibold">{metricText(t, lang, selected.baselineValue, selected.unit)}</dd>
                    </div>
                    <div>
                      <dt className="st-faint">{t.wfSample}</dt>
                      <dd className="font-semibold">{formatCount(selected.sampleSize, lang)}</dd>
                    </div>
                    <div>
                      <dt className="st-faint">{t.wfDenominator}</dt>
                      <dd className="font-semibold">{formatCount(selected.denominator, lang)}</dd>
                    </div>
                  </dl>
                  <h4 className="mt-3 text-xs font-bold">{t.wfEvidence}</h4>
                  {selected.evidence.length === 0 ? (
                    <p className="text-xs st-faint">{t.wfNoEvidence}</p>
                  ) : (
                    <ul className="mt-1 flex flex-col gap-1.5">
                      {selected.evidence.map((e) => (
                        <li key={`${e.kind}-${e.id}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1.5 text-xs">
                          <div className="flex flex-wrap items-center justify-between gap-1">
                            <span className="font-semibold" dir="auto">{e.label}</span>
                            {e.status ? <Pill tone="info"><StatusText code={e.status} /></Pill> : null}
                          </div>
                          {e.detail ? <p className="mt-0.5 break-words st-mute" dir="auto">{e.detail}</p> : null}
                          {e.route?.startsWith(`/org/${orgId}`) ? (
                            <Link to={e.route} className="mt-1 inline-block text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">
                              {t.wfOpenSource}
                            </Link>
                          ) : null}
                        </li>
                      ))}
                    </ul>
                  )}
                  <h4 className="mt-3 text-xs font-bold">{t.wfLimitations}</h4>
                  <ul className="mt-1 list-disc space-y-1 ps-4 text-[10px] st-mute">
                    {selected.limitationKeys.map((key) => (
                      <li key={key}>{limitationLabel(t, key)}</li>
                    ))}
                  </ul>
                  <h4 className="mt-3 text-xs font-bold">{t.wfSuggestedInvestigation}</h4>
                  <p className="mt-1 text-[11px] st-mute" dir="auto">
                    {recommendationLabel(t, selected.recommendationKey)}
                  </p>
                  <div className="mt-3 border-t border-[var(--border)] pt-2">
                    <h4 className="text-xs font-bold">{t.wfReview}</h4>
                    {selected.reviewStatus ? (
                      <p className="mt-1 text-[11px] st-mute">
                        {labelOf(t, `wfReview${selected.reviewStatus}`)}
                        {selected.reviewedAtUtc ? ` · ${formatDateTime(selected.reviewedAtUtc, lang)}` : ''}
                      </p>
                    ) : null}
                    {data.permissions.canReviewInsights ? (
                      <div className="mt-1 flex flex-col gap-1.5">
                        <Field label={t.wfReviewNote}>
                          <TextArea
                            value={reviewNote}
                            onChange={(e) => setReviewNote(e.target.value)}
                            maxLength={1000}
                            rows={2}
                            dir="auto"
                          />
                        </Field>
                        {reviewError ? <ErrorBox error={reviewError} /> : null}
                        {notice ? <p role="status" className="text-[11px] text-[var(--ok)]">{notice}</p> : null}
                        <div className="flex flex-wrap gap-1.5">
                          <SecondaryButton type="button" disabled={reviewBusy} onClick={() => void saveReview('Reviewed')}>{t.wfReviewed}</SecondaryButton>
                          <SecondaryButton type="button" disabled={reviewBusy} onClick={() => void saveReview('Investigating')}>{t.wfInvestigating}</SecondaryButton>
                          <SecondaryButton type="button" disabled={reviewBusy} onClick={() => void saveReview('Dismissed')}>{t.wfDismissed}</SecondaryButton>
                        </div>
                      </div>
                    ) : null}
                  </div>
                </Section>
              ) : <Empty>{t.wfPickInsight}</Empty>}
            </aside>
          </div>
          </div>
        ) : null}

        {tab === 'instances' ? (
          <Section title={t.wfTabInstances} hint={instances.data ? formatCount(instances.data.total, lang) : undefined}>
            <form
              className="mb-3 flex flex-wrap items-end gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5"
              onSubmit={(e) => { e.preventDefault(); commit({ q: search.trim() || null, page: '1' }); }}
            >
              <Field label={t.wfSearch}>
                <TextInput value={search} onChange={(e) => setSearch(e.target.value)} maxLength={120} />
              </Field>
              <Field label={t.wfFilterStatus}>
                <Select value={status} onChange={(e) => commit({ status: e.target.value, page: '1' })}>
                  <option value="">{t.wfAll}</option>
                  {data.selected.stages.map((stage) => (
                    <option key={stage.key} value={stageStatus(stage.key)}>
                      {stageLabel(t, stage.key)}
                    </option>
                  ))}
                </Select>
              </Field>
              {workflow === 'production' ? (
                <>
                  <Field label={t.wfFilterKind}>
                    <Select value={kind} onChange={(e) => commit({ kind: e.target.value, page: '1' })}>
                      <option value="">{t.wfAll}</option>
                      <option value="Standard">{t.wfKindStandard}</option>
                      <option value="Rework">{t.wfKindRework}</option>
                    </Select>
                  </Field>
                  <Field label={t.wfWorkcell}>
                    <TextInput value={workcell} onChange={(e) => commit({ workcell: e.target.value || null, page: '1' })} maxLength={80} />
                  </Field>
                </>
              ) : null}
              <Button type="submit">{t.wfApply}</Button>
              <SecondaryButton type="button" onClick={() => instances.refresh()}>{t.wfRefresh}</SecondaryButton>
            </form>

            {instances.loading && !instances.data ? <Skeleton lines={5} /> : instances.error ? (
              <ErrorBox error={instances.error} onRetry={instances.refresh} />
            ) : !instances.data || instances.data.items.length === 0 ? (
              <Empty>{t.wfNoInstances}</Empty>
            ) : (
              <div className="mt-2 max-h-[68vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)]">
                <table className="w-full min-w-[860px] text-xs" aria-label={t.wfTabInstances}>
                  <thead>
                    <tr className={tableHeadRow}>
                      <th className={tableHeadCell}>{t.wfTask}</th>
                      <th className={tableHeadCell}>{t.wfStatus}</th>
                      <th className={tableHeadCell}>{t.wfKind}</th>
                      <th className={tableHeadCell}>{t.wfAssignee}</th>
                      <th className={tableHeadCell}>{t.wfWorkcell}</th>
                      <th className={tableHeadCell}>{t.wfAge}</th>
                      <th className={tableHeadCell}>{t.wfDependencies}</th>
                      <th className={tableHeadCell}>{t.wfBlocker}</th>
                      <th className={tableHeadCell}>{t.wfOpen}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {instances.data.items.map((row) => (
                      <tr key={row.id} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                        <td className="py-1.5 pe-2">
                          <p className="font-semibold" dir="auto">{row.title}</p>
                          <p className="tnum text-[10px] st-faint">{row.caseNumber ?? row.id.slice(0, 8)}</p>
                        </td>
                        <td className="py-1.5 pe-2"><StatusText code={row.status} /></td>
                        <td className="py-1.5 pe-2">{kindLabel(t, row.kind)}</td>
                        <td className="py-1.5 pe-2" dir="auto">{row.assignedTo ?? t.wfUnassigned}</td>
                        <td className="py-1.5 pe-2" dir="auto">{row.workcellName ?? '—'}</td>
                        <td className="tnum py-1.5 pe-2">
                          {row.ageHours !== null && row.ageHours !== undefined
                            ? ageText(t, lang, row.ageHours)
                            : row.lifetimeHours !== null && row.lifetimeHours !== undefined
                              ? ageText(t, lang, row.lifetimeHours)
                              : t.wfAgeUnavailable}
                        </td>
                        <td className="tnum py-1.5 pe-2">
                          {formatCount(row.openDependencies, lang)}
                          {row.blockingDependencies > 0
                            ? ` · ${formatCount(row.blockingDependencies, lang)} ${t.wfBlocking}`
                            : ''}
                        </td>
                        <td className="py-1.5 pe-2" dir="auto">{row.blocker ?? '—'}</td>
                        <td className="py-1.5 pe-2">
                          {row.route?.startsWith(`/org/${orgId}`) ? (
                            <Link to={row.route} className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">
                              {t.wfOpen}
                            </Link>
                          ) : '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {instances.data && instances.data.total > instances.data.pageSize ? (
              <div className="mt-2 flex items-center justify-between text-xs">
                <SecondaryButton type="button" disabled={page <= 1} onClick={() => commit({ page: String(page - 1) })}>{t.wfPrev}</SecondaryButton>
                <span className="tnum st-faint">{page} / {Math.ceil(instances.data.total / instances.data.pageSize)}</span>
                <SecondaryButton type="button" disabled={page >= Math.ceil(instances.data.total / instances.data.pageSize)} onClick={() => commit({ page: String(page + 1) })}>{t.wfNext}</SecondaryButton>
              </div>
            ) : null}
          </Section>
        ) : null}

        {tab === 'dependencies' ? (
          <Section title={t.wfTabDependencies} hint={formatCount(data.dependencies.length, lang)}>
            {data.dependencies.length === 0 ? <Empty>{t.wfNoDependencies}</Empty> : (
              <div className={tableWrap}>
                <table className="w-full min-w-[700px] text-xs" aria-label={t.wfTabDependencies}>
                  <thead>
                    <tr className={tableHeadRow}>
                      <th className={tableHeadCell}>{t.wfDependencyTask}</th>
                      <th className={tableHeadCell}>{t.wfDependsOn}</th>
                      <th className={tableHeadCell}>{t.wfStatus}</th>
                      <th className={tableHeadCell}>{t.wfBlocking}</th>
                      <th className={tableHeadCell}>{t.wfOpen}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.dependencies.map((d) => (
                      <tr key={`${d.taskId}-${d.dependsOnTaskId}`} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                        <td className="py-1.5 pe-2" dir="auto">{d.taskTitle}</td>
                        <td className="py-1.5 pe-2" dir="auto">{d.dependsOnTitle}</td>
                        <td className="py-1.5 pe-2"><StatusText code={d.dependsOnStatus} /></td>
                        <td className="py-1.5 pe-2">
                          <Pill tone={d.blocking ? 'warn' : 'ok'}>
                            {d.blocking ? t.wfBlocking : t.wfNotBlocking}
                          </Pill>
                        </td>
                        <td className="py-1.5 pe-2">
                          {d.route?.startsWith(`/org/${orgId}`) ? (
                            <Link to={d.route} className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">{t.wfOpen}</Link>
                          ) : '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <p className="mt-2 text-[10px] st-faint">{limitationLabel(t, 'wfLimitDependencyCurrent')}</p>
          </Section>
        ) : null}

        {tab === 'workload' ? (
          <Section title={t.wfTabWorkload}
            hint={workflow === 'production' ? formatCount(data.workload.length, lang) : undefined}>
            {workflow !== 'production' ? <Empty>{t.wfWorkloadUnavailable}</Empty>
              : data.workload.length === 0 ? <Empty>{t.wfNoWorkload}</Empty> : (
              <div className={tableWrap}>
                <table className="w-full min-w-[760px] text-xs" aria-label={t.wfTabWorkload}>
                  <thead>
                    <tr className={tableHeadRow}>
                      <th className={tableHeadCell}>{t.wfAssignee}</th>
                      <th className={tableHeadCell}>{t.wfActiveTasks}</th>
                      <th className={tableHeadCell}>{t.wfStageOpen}</th>
                      <th className={tableHeadCell}>{t.wfStageInProgress}</th>
                      <th className={tableHeadCell}>{t.wfStageBlocked}</th>
                      <th className={tableHeadCell}>{t.wfKindRework}</th>
                      <th className={tableHeadCell}>{t.wfMedianAge}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.workload.map((w) => (
                      <tr key={w.membershipId ?? 'unassigned'} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                        <td className="py-1.5 pe-2 font-semibold" dir="auto">
                          {w.memberName ?? t.wfUnassigned}
                        </td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.activeTasks, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.openTasks, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.inProgressTasks, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.blockedTasks, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.activeRework, lang)}</td>
                        <td className="tnum py-1.5 pe-2">
                          {ageText(t, lang, w.medianActiveAgeHours)}
                          <span className="ms-1 text-[10px] st-faint">
                            {tx(t.wfSampleOf, {
                              sample: formatCount(w.ageSample, lang),
                              eligible: formatCount(w.activeTasks, lang),
                            })}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <p className="mt-2 text-[10px] st-faint">{t.wfWorkloadNote}</p>
          </Section>
        ) : null}

        {tab === 'rework' ? (
          <div className="grid min-w-0 gap-3 xl:grid-cols-2">
            <Section title={t.wfReworkTitle} hint={formatCount(data.rework.length, lang)}>
              {data.rework.length === 0 ? <Empty>{t.wfNoRework}</Empty> : (
                <ul className="flex flex-col gap-1.5">
                  {data.rework.map((r) => (
                    <li key={r.taskId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                      <div className="flex flex-wrap items-center justify-between gap-1">
                        <span className="font-semibold" dir="auto">{r.title}</span>
                        <StatusText code={r.status} />
                      </div>
                      <p className="tnum text-[10px] st-faint">{r.caseNumber ?? r.caseId.slice(0, 8)} · {formatDateTime(r.createdAtUtc, lang)}</p>
                      {r.sourceReason ? <p className="mt-0.5 break-words st-mute" dir="auto">{t.wfReworkSource}: {r.sourceReason}</p> : null}
                      {r.route?.startsWith(`/org/${orgId}`) ? (
                        <Link to={r.route} className="mt-1 inline-block text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">{t.wfOpen}</Link>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
            </Section>
            <Section title={t.wfHandoffsTitle} hint={formatCount(data.handoffs.length, lang)}>
              {data.handoffs.length === 0 ? <Empty>{t.wfNoHandoffs}</Empty> : (
                <ul className="flex flex-col gap-1.5">
                  {data.handoffs.map((h) => (
                    <li key={h.handoffId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                      <div className="flex flex-wrap items-center justify-between gap-1">
                        <span className="font-semibold">{h.caseNumber ?? h.caseId.slice(0, 8)}</span>
                        <Pill tone={h.status === 'Active' ? 'warn' : 'info'}><StatusText code={h.status} /></Pill>
                      </div>
                      <p className="tnum text-[10px] st-faint">
                        {t.wfAge}: {ageText(t, lang, h.ageHours)} · {h.taskId ? t.wfHandoffLinked : t.wfHandoffIncoming}
                      </p>
                      {h.route?.startsWith(`/org/${orgId}`) ? (
                        <Link to={h.route} className="mt-1 inline-block text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">{t.wfOpen}</Link>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-2 text-[10px] st-faint">{limitationLabel(t, 'wfLimitHandoffCompletion')}</p>
            </Section>
          </div>
        ) : null}

        {tab === 'workcells' ? (
          <Section title={t.wfTabWorkcells} hint={formatCount(data.workcells.length, lang)}>
            {!data.permissions.canReadEquipment ? <Empty>{t.wfNoEquipmentPermission}</Empty>
              : data.workcells.length === 0 ? <Empty>{t.wfNoWorkcells}</Empty> : (
              <div className={tableWrap}>
                <table className="w-full min-w-[620px] text-xs" aria-label={t.wfTabWorkcells}>
                  <thead>
                    <tr className={tableHeadRow}>
                      <th className={tableHeadCell}>{t.wfWorkcell}</th>
                      <th className={tableHeadCell}>{t.wfEquipment}</th>
                      <th className={tableHeadCell}>{t.wfActiveTasks}</th>
                      <th className={tableHeadCell}>{t.wfActiveOps}</th>
                      <th className={tableHeadCell}>{t.wfCompletedOps}</th>
                      <th className={tableHeadCell}>{t.wfMedianOp}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.workcells.map((w) => (
                      <tr key={w.workcellId ?? w.name} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                        <td className="py-1.5 pe-2 font-semibold" dir="auto">{w.name}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.equipmentCount, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.activeTasks, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.activeOperations, lang)}</td>
                        <td className="tnum py-1.5 pe-2">{formatCount(w.completedOperationsInWindow, lang)}</td>
                        <td className="tnum py-1.5 pe-2">
                          {ageText(t, lang, w.medianOperationHours)}
                          <span className="ms-1 text-[10px] st-faint">
                            {tx(t.wfSampleOf, { sample: formatCount(w.operationSample, lang), eligible: formatCount(w.operationSample, lang) })}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
            <p className="mt-2 text-[10px] st-faint">{limitationLabel(t, 'wfLimitWorkcellAttribution')}</p>
          </Section>
        ) : null}

        {tab === 'coverage' ? (
          <Section title={t.wfTabCoverage} hint={formatCount(data.coverage.length, lang)}>
            <div className={tableWrap}>
              <table className="w-full min-w-[700px] text-xs" aria-label={t.wfTabCoverage}>
                <thead>
                  <tr className={tableHeadRow}>
                    <th className={tableHeadCell}>{t.wfCoverageKey}</th>
                    <th className={tableHeadCell}>{t.wfCoverageEligible}</th>
                    <th className={tableHeadCell}>{t.wfCoverageMeasured}</th>
                    <th className={tableHeadCell}>{t.wfCoverageState}</th>
                    <th className={tableHeadCell}>{t.wfCoverageExplanation}</th>
                  </tr>
                </thead>
                <tbody>
                  {data.coverage.map((c) => (
                    <tr key={c.key} className="border-b border-[var(--border)] last:border-0 transition-colors hover:bg-[var(--surface-tint)]">
                      <td className="py-1.5 pe-2 font-semibold">{coverageKeyLabel(t, c.key)}</td>
                      <td className="tnum py-1.5 pe-2">{formatCount(c.eligible, lang)}</td>
                      <td className="tnum py-1.5 pe-2">{formatCount(c.measured, lang)}</td>
                      <td className="py-1.5 pe-2">
                        <Pill tone={c.state === 'measured' ? 'ok' : c.state === 'partial' ? 'warn' : 'mute'}>
                          {coverageStateLabel(t, c.state)}
                        </Pill>
                      </td>
                      <td className="py-1.5 pe-2 text-[10px] st-mute" dir="auto">{coverageExplanation(t, c.explanationKey)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <h4 className="mt-3 text-xs font-bold">{t.wfLimitationsTitle}</h4>
            <ul className="mt-1 list-disc space-y-1 ps-4 text-[10px] st-mute">
              {data.limitationKeys.map((key) => <li key={key}>{limitationLabel(t, key)}</li>)}
            </ul>
          </Section>
        ) : null}
      </div>
    </Page>
  );
}

/* ---------------------------------------------------------------------------
 * Analytics-surface presentation helpers (local to this page).
 * ------------------------------------------------------------------------- */

const tableWrap = 'max-h-[68vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)]';
const tableHeadRow = 'text-[11px] font-semibold uppercase tracking-wide st-mute';
const tableHeadCell = 'sticky top-0 z-[1] whitespace-nowrap bg-[var(--surface-tint)] px-2 py-2 text-start';

const statAccent: Record<PillTone, string> = {
  ok: 'bg-[var(--ok)]',
  warn: 'bg-[var(--warn)]',
  err: 'bg-[var(--err)]',
  info: 'bg-[var(--info)]',
  craft: 'bg-[var(--craft)]',
  mute: 'bg-[var(--accent)]',
};

/** Pill segmented control with a sliding active indicator (RTL-safe). */
function SegmentedTabs<T extends string>({ ariaLabel, value, items, onChange }: {
  ariaLabel: string;
  value: T;
  items: { id: T; label: string }[];
  onChange: (next: T) => void;
}) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activeRef = useRef<HTMLButtonElement | null>(null);
  const [box, setBox] = useState({ start: 0, size: 0 });

  // Measured after every render so label/font-width changes keep the pill
  // aligned; state is guarded so re-measuring cannot loop.
  useLayoutEffect(() => {
    const measure = () => {
      const el = activeRef.current;
      if (!el) return;
      const start = el.offsetLeft;
      const size = el.offsetWidth;
      setBox((prev) => (prev.start === start && prev.size === size ? prev : { start, size }));
    };
    measure();
    window.addEventListener('resize', measure);
    return () => window.removeEventListener('resize', measure);
  });

  return (
    <div
      ref={trackRef}
      role="tablist"
      aria-label={ariaLabel}
      className="relative flex gap-1 overflow-x-auto rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
      onKeyDown={(e) => {
        const index = items.findIndex((x) => x.id === value);
        if (index < 0) return;
        const rtl = document.dir === 'rtl';
        let next = -1;
        if (e.key === 'ArrowRight') next = (index + (rtl ? -1 : 1) + items.length) % items.length;
        else if (e.key === 'ArrowLeft') next = (index + (rtl ? 1 : -1) + items.length) % items.length;
        else if (e.key === 'Home') next = 0;
        else if (e.key === 'End') next = items.length - 1;
        if (next < 0) return;
        e.preventDefault();
        onChange(items[next].id);
        requestAnimationFrame(() => {
          trackRef.current?.querySelectorAll<HTMLButtonElement>('[role="tab"]')[next]?.focus();
        });
      }}
    >
      {box.size > 0 ? (
        <span
          aria-hidden
          className="pointer-events-none absolute top-1 bottom-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[left,width] duration-200 ease-[var(--ease-out)]"
          style={{ left: box.start, width: box.size }}
        />
      ) : null}
      {items.map((item) => {
        const active = item.id === value;
        return (
          <button
            key={item.id}
            ref={active ? activeRef : undefined}
            type="button"
            role="tab"
            aria-selected={active}
            tabIndex={active ? 0 : -1}
            onClick={() => onChange(item.id)}
            className={`relative z-10 min-h-[44px] shrink-0 whitespace-nowrap rounded-[var(--r-pill)] px-3.5 text-sm font-semibold transition-colors ${
              active ? 'text-[var(--accent-ink)] dark:text-[var(--accent)]' : 'st-mute hover:text-[var(--ink)]'
            }`}
          >
            {item.label}
          </button>
        );
      })}
    </div>
  );
}
