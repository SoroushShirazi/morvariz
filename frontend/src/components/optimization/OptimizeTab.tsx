// Module 05: optimization runs, background execution polling surface,
// deterministic result explanation, schedule board, proposal review lifecycle
// and validated manual move/reassign actions.

import { useEffect, useMemo, useState } from 'react';
import {
  CalendarClock, CheckCircle2, ChevronRight, Clock, GitBranch, Lock, Move, Play,
  RefreshCw, Send, UserRound, XCircle,
} from 'lucide-react';
import { api } from '../../api/client';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { DateTimeInput } from '../DateTimeInput';
import { useLang, localeOf } from '../../i18n/lang';
import { formatDateTime, formatTime } from '../../i18n/format';
import type {
  ApiState, OptimizationAllocationView, OptimizationRunListResponse, OptimizationRunView,
  PlanningResourcesView, ScheduleDetailView,
} from './optimizationTypes';
import {
  DurationText, FieldError, InlineNotice, MetricTile, OperationError, RunStatusPill, UtilBar, label,
} from './optimizationBits';
import {
  DEFAULT_WEIGHTS, OPTIMIZATION_POLICIES, allocationBarPercent, buildBoardRange,
  buildMovePayload, buildReassignPayload, buildRunRequest, formatMinutes,
  groupAllocationsByWorkcell, isRunInFlight,
  toLocalDateTimeInput, unscheduledReasonKey, validateRunForm,
} from './optimizationUi';

interface Props {
  orgId: string;
  runs: ApiState<OptimizationRunListResponse>;
  schedule: ApiState<ScheduleDetailView>;
  resources: ApiState<PlanningResourcesView>;
  selectedRunId: string | null;
  activeRunId: string | null;
  canManage: boolean;
  canApprove: boolean;
  canPublish: boolean;
  onSelectRun: (runId: string) => void;
  onChanged: () => void;
  onRunsChanged: () => void;
}

export function PlanningOptimizeTab({
  orgId, runs, schedule, resources, selectedRunId, activeRunId,
  canManage, canApprove, canPublish, onSelectRun, onChanged, onRunsChanged,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, string>;
  const [horizonDays, setHorizonDays] = useState(7);
  const [defaultDuration, setDefaultDuration] = useState(60);
  const [policy, setPolicy] = useState('DueDateFirst');
  const [weights, setWeights] = useState({ ...DEFAULT_WEIGHTS });
  const [horizonStart, setHorizonStart] = useState('');
  const [idempotencyKey, setIdempotencyKey] = useState(() => newClientKey());
  const [busy, setBusy] = useState(false);
  const [formError, setFormError] = useState<unknown>(null);
  const [formTouched, setFormTouched] = useState(false);
  const [notice, setNotice] = useState('');
  const [actionError, setActionError] = useState<unknown>(null);
  const [actionBusy, setActionBusy] = useState<string | null>(null);
  const [decisionNote, setDecisionNote] = useState('');
  const [decisionTouched, setDecisionTouched] = useState(false);

  const [moveTarget, setMoveTarget] = useState<OptimizationAllocationView | null>(null);
  const [moveWorkcell, setMoveWorkcell] = useState('');
  const [moveStart, setMoveStart] = useState('');
  const [moveTech, setMoveTech] = useState('');
  const [moveClearTech, setMoveClearTech] = useState(false);
  const [moveEquip, setMoveEquip] = useState('');
  const [moveClearEquip, setMoveClearEquip] = useState(false);
  const [moveLock, setMoveLock] = useState(false);
  const [moveReason, setMoveReason] = useState('');
  const [moveBusy, setMoveBusy] = useState(false);
  const [moveError, setMoveError] = useState<unknown>(null);
  const [moveTouched, setMoveTouched] = useState(false);

  const [reassignTarget, setReassignTarget] = useState<OptimizationAllocationView | null>(null);
  const [reassignTech, setReassignTech] = useState('');
  const [reassignClear, setReassignClear] = useState(false);
  const [reassignReason, setReassignReason] = useState('');
  const [reassignBusy, setReassignBusy] = useState(false);
  const [reassignError, setReassignError] = useState<unknown>(null);
  const [reassignTouched, setReassignTouched] = useState(false);

  const detail = schedule.data;
  const run = detail?.run ?? null;
  const result = detail?.result ?? null;
  const allocations = result?.allocations ?? [];
  const groups = useMemo(() => groupAllocationsByWorkcell(allocations), [allocations]);
  const range = useMemo(() => buildBoardRange(allocations), [allocations]);
  const executionByTask = useMemo(
    () => new Map((detail?.executionStates ?? []).map((s) => [s.taskId, s])),
    [detail],
  );

  useEffect(() => {
    setDecisionNote('');
    setDecisionTouched(false);
    setActionError(null);
  }, [selectedRunId, run?.status]);

  const formValid = validateRunForm({
    horizonDays, defaultDurationMinutes: defaultDuration, priorityPolicy: policy,
    weights, horizonStartLocal: horizonStart,
  });

  function newClientKey(): string {
    if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
    return `opt-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
  }

  async function requestRun() {
    setFormTouched(true);
    setFormError(null);
    setNotice('');
    if (!formValid) return;
    setBusy(true);
    try {
      const payload = buildRunRequest({
        horizonDays, defaultDurationMinutes: defaultDuration, priorityPolicy: policy,
        weights, horizonStartLocal: horizonStart,
      }, idempotencyKey);
      const created = await api<OptimizationRunView>(`/orgs/${orgId}/production/optimization-runs`, {
        method: 'POST', body: JSON.stringify(payload),
      });
      setNotice(t.po_runQueuedHint);
      setIdempotencyKey(newClientKey());
      onSelectRun(created.runId);
      onRunsChanged();
    } catch (cause) {
      setFormError(cause);
    } finally {
      setBusy(false);
    }
  }

  async function runAction(action: 'submit' | 'approve' | 'reject' | 'publish' | 'cancel') {
    if (!run) return;
    setActionError(null);
    setNotice('');
    if (action === 'reject') {
      setDecisionTouched(true);
      if (decisionNote.trim().length === 0) return;
    }
    setActionBusy(action);
    try {
      const rv = encodeURIComponent(run.rowVersion);
      if (action === 'submit') {
        await api(`/orgs/${orgId}/production/optimization-runs/${run.runId}/submit?expectedRowVersion=${rv}`, { method: 'POST' });
        setNotice(t.po_reviewSuccess);
      } else if (action === 'publish') {
        await api(`/orgs/${orgId}/production/optimization-runs/${run.runId}/publish?expectedRowVersion=${rv}`, { method: 'POST' });
        setNotice(t.po_publishSuccess);
      } else if (action === 'cancel') {
        await api(`/orgs/${orgId}/production/optimization-runs/${run.runId}/cancel`, { method: 'POST' });
        setNotice(t.po_cancelSuccess);
      } else {
        const note = decisionNote.trim();
        await api(`/orgs/${orgId}/production/optimization-runs/${run.runId}/${action}`, {
          method: 'POST',
          body: JSON.stringify({ note: note.length > 0 ? note : null, expectedRowVersion: run.rowVersion }),
        });
        setNotice(t.po_reviewSuccess);
        setDecisionNote('');
        setDecisionTouched(false);
      }
      schedule.refresh();
      onRunsChanged();
      onChanged();
    } catch (cause) {
      setActionError(cause);
    } finally {
      setActionBusy(null);
    }
  }

  function openMove(allocation: OptimizationAllocationView) {
    setMoveTarget(allocation);
    setMoveWorkcell(allocation.workcellId);
    setMoveStart(toLocalDateTimeInput(allocation.startUtc));
    setMoveTech(allocation.technicianMembershipId ?? '');
    setMoveClearTech(false);
    setMoveEquip(allocation.equipmentId ?? '');
    setMoveClearEquip(false);
    setMoveLock(allocation.locked);
    setMoveReason('');
    setMoveError(null);
    setMoveTouched(false);
  }

  async function submitMove() {
    if (!moveTarget || !run) return;
    setMoveTouched(true);
    setMoveError(null);
    const reason = moveReason.trim();
    if (reason.length < 3 || reason.length > 500) return;
    const payload = buildMovePayload({
      workcellId: moveWorkcell, startLocal: moveStart, technicianId: moveTech,
      clearTechnician: moveClearTech, equipmentId: moveEquip, clearEquipment: moveClearEquip,
      lock: moveLock, reason, expectedRowVersion: run.rowVersion,
    });
    if (!payload) return;
    setMoveBusy(true);
    try {
      await api(`/orgs/${orgId}/production/schedules/proposals/${run.runId}/allocations/${moveTarget.taskId}/move`, {
        method: 'POST', body: JSON.stringify(payload),
      });
      setMoveTarget(null);
      setNotice(t.po_moveSuccess);
      schedule.refresh();
      onRunsChanged();
      onChanged();
    } catch (cause) {
      setMoveError(cause);
    } finally {
      setMoveBusy(false);
    }
  }

  function openReassign(allocation: OptimizationAllocationView) {
    setReassignTarget(allocation);
    setReassignTech(allocation.technicianMembershipId ?? '');
    setReassignClear(false);
    setReassignReason('');
    setReassignError(null);
    setReassignTouched(false);
  }

  async function submitReassign() {
    if (!reassignTarget || !run) return;
    setReassignTouched(true);
    setReassignError(null);
    const reason = reassignReason.trim();
    if (reason.length < 3 || reason.length > 500) return;
    if (!reassignClear && !reassignTech) return;
    const payload = buildReassignPayload({
      technicianId: reassignTech, clearTechnician: reassignClear, reason, expectedRowVersion: run.rowVersion,
    });
    setReassignBusy(true);
    try {
      await api(`/orgs/${orgId}/production/schedules/proposals/${run.runId}/allocations/${reassignTarget.taskId}/reassign`, {
        method: 'POST', body: JSON.stringify(payload),
      });
      setReassignTarget(null);
      setNotice(t.po_reassignSuccess);
      schedule.refresh();
      onRunsChanged();
      onChanged();
    } catch (cause) {
      setReassignError(cause);
    } finally {
      setReassignBusy(false);
    }
  }

  const resourceWorkcells = resources.data?.workcells ?? [];
  const resourceTechs = resources.data?.technicians ?? [];
  const resourceEquipment = resources.data?.equipment ?? [];
  const weightFields: { key: keyof typeof weights; labelKey: string }[] = [
    { key: 'lateness', labelKey: 'po_weightLateness' },
    { key: 'maxLateness', labelKey: 'po_weightMaxLateness' },
    { key: 'completionTime', labelKey: 'po_weightCompletion' },
    { key: 'workloadBalance', labelKey: 'po_weightWorkload' },
    { key: 'disruption', labelKey: 'po_weightDisruption' },
  ];

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <div className="grid min-w-0 gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
        <Section title={t.po_optimizeTitle} hint={t.po_optimizeHint}>
          <div className="flex flex-col gap-3">
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label={t.po_horizonDays}>
                <TextInput type="number" min={1} max={31} value={Number.isFinite(horizonDays) ? horizonDays : ''}
                  aria-invalid={formTouched && !(horizonDays >= 1 && horizonDays <= 31 && Number.isInteger(horizonDays))}
                  onChange={(e) => setHorizonDays(e.target.value === '' ? NaN : Number(e.target.value))} />
              </Field>
              <Field label={t.po_defaultDuration}>
                <TextInput type="number" min={5} max={1440} value={Number.isFinite(defaultDuration) ? defaultDuration : ''}
                  aria-invalid={formTouched && !(defaultDuration >= 5 && defaultDuration <= 1440 && Number.isInteger(defaultDuration))}
                  onChange={(e) => setDefaultDuration(e.target.value === '' ? NaN : Number(e.target.value))} />
              </Field>
              <Field label={t.po_priorityPolicy}>
                <Select value={policy} onChange={(e) => setPolicy(e.target.value)}>
                  {OPTIMIZATION_POLICIES.map((item) => (
                    <option key={item} value={item}>{label(dict, `po_policy_${item}`, item)}</option>
                  ))}
                </Select>
              </Field>
            </div>
            <Field label={t.po_horizonStartOpt}>
              <DateTimeInput value={horizonStart} onChange={(e) => setHorizonStart(e.target.value)} />
            </Field>
            <div>
              <div className="mb-1.5 text-[0.8125rem] font-semibold">{t.po_weights}</div>
              <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
                {weightFields.map((field) => (
                  <Field key={field.key} label={t[field.labelKey as keyof typeof t]}>
                    <TextInput type="number" min={0} max={10} step={1}
                      value={Number.isFinite(weights[field.key]) ? weights[field.key] : ''}
                      aria-invalid={formTouched && !(weights[field.key] >= 0 && weights[field.key] <= 10)}
                      onChange={(e) => setWeights({
                        ...weights,
                        [field.key]: e.target.value === '' ? NaN : Number(e.target.value),
                      })} />
                  </Field>
                ))}
              </div>
            </div>
            {formTouched && !formValid ? <FieldError>{t.po_errRunForm}</FieldError> : null}
            {formError ? <ErrorBox error={formError} /> : null}
            {notice ? <InlineNotice>{notice}</InlineNotice> : null}
            <Button type="button" onClick={() => void requestRun()} disabled={busy || !formValid}>
              <Play size={15} aria-hidden="true" />{busy ? t.po_requesting : t.po_requestOptimization}
            </Button>
            <p className="text-xs leading-5 st-mute">{t.po_heuristicNote} {t.po_staleNote}</p>
          </div>
        </Section>

        <Section title={t.po_runHistory}
          action={<Pill tone="info">{runs.data?.total ?? 0}</Pill>}>
          {runs.loading && !runs.data ? <Skeleton lines={4} /> : runs.error && !runs.data ? (
            <ErrorBox error={runs.error} onRetry={runs.refresh} />
          ) : (runs.data?.items.length ?? 0) === 0 ? (
            <Empty>{t.po_noRuns}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {runs.data!.items.map((item) => (
                <li key={item.runId}>
                  <button type="button" onClick={() => onSelectRun(item.runId)}
                    aria-pressed={selectedRunId === item.runId}
                    className={`flex min-h-[44px] w-full min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border p-2.5 text-start transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                      selectedRunId === item.runId
                        ? 'border-[var(--accent)] bg-[var(--bg)]'
                        : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--accent)]'
                    }`}>
                    <span className="min-w-0">
                      <span className="flex flex-wrap items-center gap-1.5 text-sm font-semibold">
                        {item.runId.slice(0, 8)}
                        <RunStatusPill status={item.status} />
                        {activeRunId === item.runId ? <Pill tone="ok">{t.po_active}</Pill> : null}
                      </span>
                      <span className="mt-0.5 block text-xs st-mute">
                        {formatDateTime(item.createdAtUtc, lang)}
                        {' · '}{label(dict, `po_policy_${item.priorityPolicy}`, item.priorityPolicy)}
                        {' · '}{t.po_scheduled}: {item.scheduledCount ?? 0}
                        {' · '}{t.po_unscheduled}: {item.unscheduledCount ?? 0}
                      </span>
                    </span>
                    <ChevronRight size={16} aria-hidden="true" className="shrink-0 st-faint rtl:rotate-180" />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      {!selectedRunId ? (
        <Section title={t.po_runDetail}>
          <Empty>{t.po_noRunSelected} {t.po_noRunSelectedHint}</Empty>
        </Section>
      ) : schedule.loading && !detail ? (
        <Section title={t.po_runDetail}><Skeleton lines={8} /></Section>
      ) : !detail ? (
        <Section title={t.po_runDetail}><ErrorBox error={schedule.error} onRetry={schedule.refresh} /></Section>
      ) : run ? (
        <div className="flex min-w-0 flex-col gap-4">
          <Section
            title={t.po_runDetail}
            action={(
              <div className="flex flex-wrap items-center gap-2">
                <RunStatusPill status={run.status} />
                {detail.isActiveSchedule ? <Pill tone="ok">{t.po_active}</Pill> : null}
                <SecondaryButton type="button" onClick={schedule.refresh}><RefreshCw size={14} aria-hidden="true" />{t.po_refresh}</SecondaryButton>
              </div>
            )}
          >
            <div className="flex flex-col gap-3">
              <div className="flex flex-wrap gap-x-4 gap-y-1 text-xs st-mute">
                <span>{t.po_algorithm}: <b className="font-medium text-[var(--ink)]">{run.algorithmName} {run.algorithmVersion}</b></span>
                <span>{t.po_policy}: <b className="font-medium text-[var(--ink)]">{label(dict, `po_policy_${run.priorityPolicy}`, run.priorityPolicy)}</b></span>
                <span>{t.po_horizonDays}: <b className="font-medium text-[var(--ink)]">{run.horizonDays}</b></span>
                <span>{t.po_createdAt}: {formatDateTime(run.createdAtUtc, lang)}</span>
                {run.completedAtUtc ? <span>{t.po_duration}: {run.durationMs ?? 0} ms</span> : null}
              </div>
              <p className="text-[0.6875rem] break-all st-faint">
                {t.po_proposalPlan}: {run.proposalPlanId ?? t.po_none} · {t.po_proposalVersion}: {run.proposalVersionId ?? t.po_none}
              </p>
              {isRunInFlight(run) ? (
                <InlineNotice>
                  <span className="flex flex-wrap items-center gap-2">
                    <Clock size={14} aria-hidden="true" />{t.po_runQueuedHint}
                    {canManage ? (
                      <SecondaryButton type="button" onClick={() => void runAction('cancel')} disabled={actionBusy !== null}>
                        {t.po_cancelRun}
                      </SecondaryButton>
                    ) : null}
                  </span>
                </InlineNotice>
              ) : null}
              {run.errorCode || run.errorMessage ? (
                <div role="alert" className="rounded-[var(--r-sm)] border border-[var(--err)] p-2.5 text-sm">
                  <strong>{t.po_errorTitle}:</strong> {run.errorCode} — {run.errorMessage}
                </div>
              ) : null}

              {actionError ? <OperationError error={actionError} publish /> : null}
              {notice ? <InlineNotice>{notice}</InlineNotice> : null}

              {(run.status === 'Proposed' && canManage)
                || (run.status === 'UnderReview' && canApprove)
                || (run.status === 'Approved' && canPublish) ? (
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                  <div className="mb-2 flex flex-wrap items-center gap-2 text-sm font-semibold">
                    <GitBranch size={15} aria-hidden="true" />{t.po_proposalActions}
                  </div>
                  {run.status === 'Proposed' && canManage ? (
                    <div className="flex flex-wrap items-center gap-2">
                      <Button type="button" onClick={() => void runAction('submit')} disabled={actionBusy !== null}>
                        <Send size={14} aria-hidden="true" />{actionBusy === 'submit' ? t.po_applying : t.po_submitProposal}
                      </Button>
                      <span className="text-xs st-mute">{t.po_staleNote}</span>
                    </div>
                  ) : null}
                  {run.status === 'UnderReview' && canApprove ? (
                    <div className="flex flex-col gap-2">
                      <Field label={t.po_decisionNote}>
                        <TextArea value={decisionNote} maxLength={1000}
                          onChange={(e) => setDecisionNote(e.target.value)}
                          placeholder={t.po_decisionNoteHint} />
                      </Field>
                      <p className="text-xs st-mute">{t.po_decisionNoteHint}</p>
                      {decisionTouched && decisionNote.trim().length === 0 ? (
                        <FieldError>{t.po_errReason}</FieldError>
                      ) : null}
                      <div className="flex flex-wrap gap-2">
                        <Button type="button" onClick={() => void runAction('approve')} disabled={actionBusy !== null}>
                          <CheckCircle2 size={14} aria-hidden="true" />
                          {actionBusy === 'approve' ? t.po_applying : t.po_approveProposal}
                        </Button>
                        <SecondaryButton type="button" onClick={() => void runAction('reject')} disabled={actionBusy !== null}>
                          <XCircle size={14} aria-hidden="true" />
                          {actionBusy === 'reject' ? t.po_applying : t.po_rejectProposal}
                        </SecondaryButton>
                      </div>
                    </div>
                  ) : null}
                  {run.status === 'Approved' && canPublish ? (
                    <div className="flex flex-wrap items-center gap-2">
                      <Button type="button" onClick={() => void runAction('publish')} disabled={actionBusy !== null}>
                        <CheckCircle2 size={14} aria-hidden="true" />
                        {actionBusy === 'publish' ? t.po_applying : t.po_publishProposal}
                      </Button>
                      <span className="text-xs st-mute">{t.po_publishHint}</span>
                    </div>
                  ) : null}
                </div>
              ) : null}
            </div>
          </Section>

          {result ? (
            <>
              <Section title={t.po_metrics} hint={result.metrics.optimalityNote}>
                <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
                  <MetricTile label={t.po_objectiveCost} value={result.metrics.weightedObjectiveCost} />
                  <MetricTile label={t.po_lateCount} value={result.metrics.lateCount} />
                  <MetricTile label={t.po_totalLateness} value={<DurationText minutes={result.metrics.totalLatenessMinutes} />} />
                  <MetricTile label={t.po_maxLateness} value={<DurationText minutes={result.metrics.maxLatenessMinutes} />} />
                  <MetricTile label={t.po_makespan} value={<DurationText minutes={result.metrics.makespanMinutes} />} />
                  <MetricTile label={t.po_occupied} value={<DurationText minutes={result.metrics.totalOccupiedMinutes} />} />
                  <MetricTile label={t.po_workloadSpread} value={<DurationText minutes={result.metrics.workloadSpreadMinutes} />} />
                  <MetricTile label={t.po_disruptions} value={result.metrics.disruptionCount} />
                </div>
                <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
                  <Pill tone={result.status === 'Feasible' ? 'ok' : result.status === 'Infeasible' ? 'err' : 'warn'}>{result.status}</Pill>
                  <span className="st-mute">{t.po_heuristicNote}</span>
                </div>
              </Section>

              <Section title={t.po_allocations} hint={t.po_boardHint}
                action={<Pill tone="info">{allocations.length}</Pill>}>
                {allocations.length === 0 ? <Empty>{t.po_noAllocations}</Empty> : (
                  <>
                    {range ? (
                      <div className="hidden min-w-0 overflow-x-auto md:block" aria-hidden="true">
                        <div className="min-w-[620px]">
                          <div className="flex">
                            <div className="w-36 shrink-0" />
                            <div className="grid flex-1" style={{ gridTemplateColumns: `repeat(${range.days.length}, minmax(0, 1fr))` }}>
                              {range.days.map((day) => (
                                <div key={day} className="border-s border-[var(--border)] px-1 pb-1 text-[0.6875rem] st-mute">
                                  {new Intl.DateTimeFormat(localeOf(lang), { month: 'short', day: 'numeric', timeZone: 'UTC' })
                                    .format(new Date(`${day}T00:00:00Z`))}
                                </div>
                              ))}
                            </div>
                          </div>
                          <div className="flex flex-col gap-1.5">
                            {groups.map((group) => (
                              <div key={group.workcellId} className="flex items-stretch">
                                <div className="flex w-36 shrink-0 items-center pe-2 text-xs font-medium">
                                  <span className="truncate" title={group.workcellName}>{group.workcellName}</span>
                                </div>
                                <div className="relative h-11 flex-1 overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)]">
                                  <div className="pointer-events-none absolute inset-0 grid"
                                    style={{ gridTemplateColumns: `repeat(${range.days.length}, minmax(0, 1fr))` }}>
                                    {range.days.map((day) => (
                                      <div key={day} className="border-s border-[var(--border)]" />
                                    ))}
                                  </div>
                                  {group.items.map((allocation) => {
                                    const pos = allocationBarPercent(allocation, range);
                                    const tone = allocation.latenessMinutes > 0
                                      ? 'bg-[var(--warn)]'
                                      : allocation.locked ? 'bg-[var(--ok)]' : 'bg-[var(--accent)]';
                                    return (
                                      <div key={allocation.taskId}
                                        title={`${allocation.taskTitle} · ${formatDateTime(allocation.startUtc, lang)}`}
                                        className={`absolute top-1.5 h-8 rounded-[4px] opacity-85 ${tone}`}
                                        style={{ left: `${pos.leftPct}%`, width: `${pos.widthPct}%` }} />
                                    );
                                  })}
                                </div>
                              </div>
                            ))}
                          </div>
                        </div>
                      </div>
                    ) : null}

                    <ul className="mt-3 flex flex-col gap-2.5">
                      {allocations.map((allocation) => {
                        const state = executionByTask.get(allocation.taskId);
                        return (
                          <li key={allocation.taskId}
                            className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                            <div className="flex flex-wrap items-start justify-between gap-2">
                              <div className="min-w-0">
                                <div className="flex flex-wrap items-center gap-1.5">
                                  <strong className="text-sm">{allocation.taskTitle}</strong>
                                  <Pill tone="mute">{allocation.caseNumber}</Pill>
                                  {allocation.operationName ? <Pill tone="info">{allocation.operationName}</Pill> : null}
                                  {allocation.latenessMinutes > 0 ? (
                                    <Pill tone="err">{t.po_lateCount} +{allocation.latenessMinutes} {t.po_minUnit}</Pill>
                                  ) : null}
                                  {allocation.locked ? <Pill tone="ok"><Lock size={11} aria-hidden="true" />{t.po_locked}</Pill> : null}
                                  {allocation.isManual ? <Pill tone="warn">{t.po_manual}</Pill> : null}
                                </div>
                                <p className="mt-1 text-xs st-mute">
                                  {t.po_workcell}: {allocation.workcellName}
                                  {allocation.technicianName ? ` · ${t.po_newTechnician}: ${allocation.technicianName}` : ''}
                                  {allocation.equipmentName ? ` · ${t.po_equipment}: ${allocation.equipmentName}` : ''}
                                </p>
                                <p className="mt-0.5 text-xs tnum">
                                  <CalendarClock size={12} aria-hidden="true" className="me-1 inline" />
                                  {formatDateTime(allocation.startUtc, lang)} – {formatTime(allocation.endUtc, lang)}
                                  {' · '}<DurationText minutes={allocation.minutes} />
                                </p>
                                {allocation.manualReason ? (
                                  <p className="mt-1 text-xs st-mute">{t.po_manualReasonLabel}: {allocation.manualReason}</p>
                                ) : null}
                              </div>
                              {run.status === 'Proposed' && canManage ? (
                                <div className="flex flex-wrap gap-2">
                                  <SecondaryButton type="button" onClick={() => openMove(allocation)}>
                                    <Move size={14} aria-hidden="true" />{t.po_move}
                                  </SecondaryButton>
                                  <SecondaryButton type="button" onClick={() => openReassign(allocation)}>
                                    <UserRound size={14} aria-hidden="true" />{t.po_reassign}
                                  </SecondaryButton>
                                </div>
                              ) : null}
                            </div>
                            {state ? (
                              <div className="mt-2 flex flex-wrap items-center gap-2 rounded border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5 text-xs">
                                <span className="font-semibold">{t.po_execution}:</span>
                                <Pill tone={state.taskStatus === 'Completed' ? 'ok' : state.taskStatus === 'Blocked' ? 'err' : 'info'}>
                                  {label(dict, `po_taskStatus_${state.taskStatus}`, state.taskStatus)}
                                </Pill>
                                {state.isOverdue ? <Pill tone="err">{t.po_overdue}</Pill> : null}
                                {state.actualAssignedName ? <span>{t.po_actualAssignee}: {state.actualAssignedName}</span> : null}
                                {state.actualStartedAtUtc ? <span>{t.po_actualStarted}: {formatDateTime(state.actualStartedAtUtc, lang)}</span> : null}
                                {state.taskStatusNote ? <span className="st-mute">{state.taskStatusNote}</span> : null}
                              </div>
                            ) : null}
                            <details className="mt-2 text-xs">
                              <summary className="flex min-h-[44px] cursor-pointer items-center py-1 font-medium">{t.po_explanation}</summary>
                              <p className="mt-1 leading-5 st-mute" dir="auto">{allocation.explanation}</p>
                            </details>
                          </li>
                        );
                      })}
                    </ul>
                  </>
                )}
              </Section>

              <Section title={t.po_unscheduledTitle}
                action={<Pill tone={result.unscheduled.length > 0 ? 'warn' : 'ok'}>{result.unscheduled.length}</Pill>}>
                {result.unscheduled.length === 0 ? <Empty>{t.po_noUnscheduled}</Empty> : (
                  <ul className="flex flex-col gap-2">
                    {result.unscheduled.map((item) => (
                      <li key={item.taskId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <strong className="text-sm">{item.taskTitle}</strong>
                          <Pill tone="warn">{label(dict, unscheduledReasonKey(item.code), item.code)}</Pill>
                          <span className="text-xs st-mute">{item.caseNumber}</span>
                        </div>
                        <p className="mt-1 text-xs leading-5" dir="auto">{item.detail}</p>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>

              {result.capacity.length > 0 ? (
                <Section title={t.po_capacity} hint={t.po_capacityHint}>
                  <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                    {result.capacity.map((cell) => (
                      <div key={cell.workcellId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                        <div className="flex items-center justify-between gap-2 text-sm">
                          <strong className="min-w-0 truncate">{cell.workcellName}</strong>
                          <span className="text-xs st-mute">{cell.capacity} {t.po_slots}</span>
                        </div>
                        <div className="mt-2"><UtilBar percent={cell.plannedUtilizationPercent} name={cell.workcellName} /></div>
                        <div className="mt-1 text-xs st-mute tnum">
                          {t.po_planned}: {formatMinutes(cell.plannedMinutes, t.po_minUnit)}
                          {' · '}{t.po_remaining}: {formatMinutes(cell.remainingMinutes, t.po_minUnit)}
                        </div>
                      </div>
                    ))}
                  </div>
                </Section>
              ) : null}
            </>
          ) : null}

          <Section title={t.po_priorVersions}>
            {detail.priorVersions.length === 0 ? <Empty>{t.po_noPriorVersions}</Empty> : (
              <ul className="flex flex-col gap-2">
                {detail.priorVersions.map((prior) => (
                  <li key={prior.runId}>
                    <button type="button" onClick={() => onSelectRun(prior.runId)}
                      className="flex min-h-[44px] w-full flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-start text-sm hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                      <span className="flex flex-wrap items-center gap-2">
                        <span className="font-medium">{prior.runId.slice(0, 8)}</span>
                        <RunStatusPill status={prior.status} />
                        <span className="text-xs st-mute">{prior.publishedAtUtc ? formatDateTime(prior.publishedAtUtc, lang) : formatDateTime(prior.createdAtUtc, lang)}</span>
                      </span>
                      <ChevronRight size={16} aria-hidden="true" className="st-faint rtl:rotate-180" />
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </div>
      ) : null}

      {moveTarget && run ? (
        <Dialog title={t.po_moveTitle} onClose={() => setMoveTarget(null)}>
          <div className="flex flex-col gap-3">
            <p className="text-sm font-medium">{moveTarget.taskTitle} · {moveTarget.caseNumber}</p>
            <Field label={t.po_newWorkcell}>
              <Select value={moveWorkcell} onChange={(e) => setMoveWorkcell(e.target.value)}>
                {!resourceWorkcells.some((w) => w.workcellId === moveWorkcell) ? (
                  <option value={moveWorkcell}>{moveTarget.workcellName}</option>
                ) : null}
                {resourceWorkcells.map((cell) => (
                  <option key={cell.workcellId} value={cell.workcellId}>{cell.name}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.po_newStart}>
              <DateTimeInput value={moveStart} onChange={(e) => setMoveStart(e.target.value)} />
            </Field>
            <Field label={t.po_newTechnician}>
              <Select value={moveTech} disabled={moveClearTech}
                onChange={(e) => setMoveTech(e.target.value)}>
                <option value="">{t.po_none}</option>
                {!resourceTechs.some((tech) => tech.membershipId === moveTech) && moveTech ? (
                  <option value={moveTech}>{moveTarget.technicianName ?? moveTech.slice(0, 8)}</option>
                ) : null}
                {resourceTechs.map((tech) => (
                  <option key={tech.membershipId} value={tech.membershipId}>{tech.displayName}</option>
                ))}
              </Select>
            </Field>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={moveClearTech} onChange={(e) => setMoveClearTech(e.target.checked)} />
              {t.po_clearTechnician}
            </label>
            <Field label={t.po_newEquipment}>
              <Select value={moveEquip} disabled={moveClearEquip}
                onChange={(e) => setMoveEquip(e.target.value)}>
                <option value="">{t.po_none}</option>
                {!resourceEquipment.some((eq) => eq.equipmentId === moveEquip) && moveEquip ? (
                  <option value={moveEquip}>{moveTarget.equipmentName ?? moveEquip.slice(0, 8)}</option>
                ) : null}
                {resourceEquipment.map((eq) => (
                  <option key={eq.equipmentId} value={eq.equipmentId}>{eq.name}</option>
                ))}
              </Select>
            </Field>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={moveClearEquip} onChange={(e) => setMoveClearEquip(e.target.checked)} />
              {t.po_clearEquipment}
            </label>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={moveLock} onChange={(e) => setMoveLock(e.target.checked)} />
              {t.po_lockAllocation}
            </label>
            <Field label={t.po_reason}>
              <TextArea value={moveReason} maxLength={500} autoFocus
                aria-invalid={moveTouched && (moveReason.trim().length < 3 || moveReason.trim().length > 500)}
                onChange={(e) => setMoveReason(e.target.value)}
                placeholder={t.po_reasonHint} />
            </Field>
            {moveTouched && (moveReason.trim().length < 3 || moveReason.trim().length > 500)
              ? <FieldError>{t.po_errReason}</FieldError> : null}
            {moveError ? <OperationError error={moveError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setMoveTarget(null)} disabled={moveBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void submitMove()}
                disabled={moveBusy || !moveStart || !moveWorkcell || moveReason.trim().length < 3}>
                {moveBusy ? t.po_applying : t.po_apply}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {reassignTarget && run ? (
        <Dialog title={t.po_reassignTitle} onClose={() => setReassignTarget(null)}>
          <div className="flex flex-col gap-3">
            <p className="text-sm font-medium">{reassignTarget.taskTitle} · {reassignTarget.caseNumber}</p>
            <Field label={t.po_newTechnician}>
              <Select value={reassignTech} disabled={reassignClear}
                onChange={(e) => setReassignTech(e.target.value)}>
                <option value="">{t.po_none}</option>
                {!resourceTechs.some((tech) => tech.membershipId === reassignTech) && reassignTech ? (
                  <option value={reassignTech}>{reassignTarget.technicianName ?? reassignTech.slice(0, 8)}</option>
                ) : null}
                {resourceTechs.map((tech) => (
                  <option key={tech.membershipId} value={tech.membershipId}>{tech.displayName}</option>
                ))}
              </Select>
            </Field>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={reassignClear} onChange={(e) => setReassignClear(e.target.checked)} />
              {t.po_clearTechnician}
            </label>
            <Field label={t.po_reason}>
              <TextArea value={reassignReason} maxLength={500} autoFocus
                aria-invalid={reassignTouched && (reassignReason.trim().length < 3 || reassignReason.trim().length > 500)}
                onChange={(e) => setReassignReason(e.target.value)}
                placeholder={t.po_reasonHint} />
            </Field>
            {reassignTouched && (reassignReason.trim().length < 3 || reassignReason.trim().length > 500)
              ? <FieldError>{t.po_errReason}</FieldError> : null}
            {reassignError ? <OperationError error={reassignError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setReassignTarget(null)} disabled={reassignBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void submitReassign()}
                disabled={reassignBusy || reassignReason.trim().length < 3 || (!reassignClear && !reassignTech)}>
                {reassignBusy ? t.po_applying : t.po_apply}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
