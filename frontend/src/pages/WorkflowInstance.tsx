// Workflow instance execution detail: active stage, tasks, actions, and
// append-only transition history. Every transition is authorized server-side.

import { useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { api } from '../api/client';
import { useLang, tx, type Lang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import { Page, Section, Pill, Button, SecondaryButton, Dialog, Empty, ErrorBox, Skeleton, Field, TextInput, Select, StatusText, ReasonDialog, useMutation, Timeline } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatCount, formatDateTime } from '../i18n/format';

interface WorkflowInstanceView {
  workflowInstanceId: string;
  workflowDefinitionId: string;
  workflowName: string;
  workflowVersionId: string;
  versionNumber: number;
  caseId: string;
  caseNumber: string;
  status: string;
  startedAtUtc: string;
  completedAtUtc: string | null;
  activeStageNames: string[];
  currentStageName: string | null;
  openTaskCount: number;
}

interface WorkflowStageInstanceView {
  stageInstanceId: string;
  stageId: string;
  stageKey: string;
  stageName: string;
  stageType: string;
  status: string;
  attempt: number;
  activatedAtUtc: string | null;
  dueAtUtc: string | null;
  completedAtUtc: string | null;
  outcome: string | null;
  notes: string | null;
  task: WorkflowTaskView | null;
}

interface WorkflowTaskView {
  taskId: string;
  title: string;
  status: string;
  priority: string;
  assignedMembershipName: string | null;
  assignedOrgUnitName: string | null;
  dueAtUtc: string | null;
  isOverdue: boolean;
}

interface WorkflowHistoryView {
  historyId: string;
  fromStageName: string | null;
  toStageName: string | null;
  action: string;
  outcome: string | null;
  actorName: string | null;
  note: string | null;
  createdAtUtc: string;
}

interface WorkflowInstanceDetail {
  instance: WorkflowInstanceView;
  stageInstances: WorkflowStageInstanceView[];
  tasks: WorkflowTaskView[];
  history: WorkflowHistoryView[];
  allowedActions: string[];
}

function statusLabel(status: string, t: Record<string, string>): string {
  switch (status) {
    case 'New': return t.wsNew;
    case 'InProgress': return t.wsInProgress;
    case 'Running': return t.autoStRunning;
    case 'Active': return t.stActive;
    case 'Paused': return t.wsPaused;
    case 'WaitingApproval': return t.wsWaiting;
    case 'Completed':
    case 'completed': return t.wsCompleted;
    case 'Rejected': return t.wsRejected;
    case 'Cancelled':
    case 'cancelled': return t.wsCancelled;
    default: return status;
  }
}

function outcomeLabel(outcome: string, t: Record<string, string>): string {
  if (outcome === 'approved') return t.approved;
  if (outcome === 'rejected') return t.rejected;
  return statusLabel(outcome, t);
}

function priorityLabel(priority: string, t: Record<string, string>): string {
  switch (priority) {
    case 'Low': return t.wpLow;
    case 'Normal': return t.wpNormal;
    case 'High': return t.wpHigh;
    case 'Urgent': return t.wpUrgent;
    default: return priority;
  }
}

function actionLabel(action: string, t: Record<string, string>, lang: Lang): string {
  switch (action) {
    case 'started': return t.wiActStarted;
    case 'stage.transition': return t.wiActTransition;
    case 'task.started': return t.wiActTaskStarted;
    case 'task.paused': return t.wiActTaskPaused;
    case 'task.resumed': return t.wiActTaskResumed;
    case 'task.completed': return t.wiActTaskCompleted;
    case 'completed': return t.wiActCompleted;
    case 'cancelled': return t.wiActCancelled;
    case 'paused': return t.wiPause;
    case 'resumed': return t.wiResume;
    default: return auditActionLabel(action, lang);
  }
}

type TaskAction = 'start' | 'complete' | 'approve' | 'reject' | 'pause' | 'resume';

export function WorkflowInstancePage() {
  const { t, lang } = useLang();
  const { orgId, instanceId } = useParams<{ orgId: string; instanceId: string }>();
  const base = `/org/${orgId}`;

  const detail = useApi<WorkflowInstanceDetail>(orgId && instanceId ? `/orgs/${orgId}/workflow-instances/${instanceId}` : null);
  const { run: runAction, busy, error: actionError } = useMutation();

  const [openTaskId, setOpenTaskId] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [returnStageId, setReturnStageId] = useState('');
  const [reasonTouched, setReasonTouched] = useState(false);
  const [cancelOpen, setCancelOpen] = useState(false);
  const [cancelReason, setCancelReason] = useState('');

  const instance = detail.data?.instance;
  const stageInstances = detail.data?.stageInstances ?? [];
  const history = detail.data?.history ?? [];
  const allowed = detail.data?.allowedActions ?? [];
  const can = (action: string) => allowed.includes(action);

  const openTaskEntry = stageInstances.map((si) => si.task ? { si, task: si.task } : null).find((e) => e?.task.taskId === openTaskId);
  const openTask = openTaskEntry?.task ?? null;
  const openStage = openTaskEntry?.si ?? null;
  const completedStages = stageInstances.filter((s) => s.status === 'Completed');
  const reasonShort = reason.trim().length < 3;

  async function doAction(taskId: string, kind: TaskAction | 'return') {
    const body: Record<string, unknown> = {};
    if (kind === 'reject' || kind === 'return') {
      if (reason.trim().length < 3) { setReasonTouched(true); return; }
      body.reason = reason.trim();
    }
    if (kind === 'return') {
      if (!returnStageId) return;
      body.toStageId = returnStageId;
    }
    await runAction(async () => {
      await api(`/orgs/${orgId}/workflow-tasks/${taskId}/${kind}`, { method: 'POST', body: JSON.stringify(body) });
      detail.refresh();
      setOpenTaskId(null);
      setReason('');
      setReasonTouched(false);
      setReturnStageId('');
    });
  }

  async function doInstanceAction(kind: 'pause' | 'resume') {
    await runAction(async () => {
      await api(`/orgs/${orgId}/workflow-instances/${instance?.workflowInstanceId}/${kind}`, { method: 'POST', body: '{}' });
      detail.refresh();
    });
  }

  async function doCancel() {
    if (cancelReason.trim().length < 3 || !instance) return;
    await runAction(async () => {
      await api(`/orgs/${orgId}/workflow-instances/${instance.workflowInstanceId}/cancel?reason=${encodeURIComponent(cancelReason.trim())}`, { method: 'POST' });
      detail.refresh();
      setCancelOpen(false);
      setCancelReason('');
    });
  }

  function openDetail(taskId: string) {
    setOpenTaskId(taskId);
    setReason('');
    setReasonTouched(false);
    setReturnStageId('');
  }

  if (detail.loading && !detail.data) return <Skeleton lines={4} />;
  if (detail.error && !detail.data) return <ErrorBox error={detail.error} onRetry={() => detail.refresh()} />;
  if (!instance) return <Empty>{t.wiNoInstance}</Empty>;

  return (
    <Page title={instance.workflowName} eyebrow={t.wfeTitle}
      description={`${instance.caseNumber} · ${t.wfVersion} ${formatCount(instance.versionNumber, lang)}`}>
      {actionError ? <div className="mb-3"><ErrorBox error={actionError} onRetry={() => detail.refresh()} /></div> : null}
      <Section title={t.wiStatusTitle} hint={t.wiStatusHint}>
        <div className="flex flex-wrap items-center justify-between gap-2 mb-3">
          <div className="flex items-center gap-2">
            <Pill tone={instance.status === 'Running' ? 'ok' : instance.status === 'Paused' ? 'mute' : 'info'}>{statusLabel(instance.status, t)}</Pill>
            <span className="text-xs st-mute tnum">{tx(t.wiOpenTasks, { count: formatCount(instance.openTaskCount, lang) })}</span>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {instance.currentStageName && <span className="text-sm font-medium">{tx(t.wiCurrentStage, { name: instance.currentStageName })}</span>}
            {can('pause') ? <SecondaryButton onClick={() => doInstanceAction('pause')} disabled={busy}>{t.wiPause}</SecondaryButton> : null}
            {can('resume') ? <SecondaryButton onClick={() => doInstanceAction('resume')} disabled={busy}>{t.wiResume}</SecondaryButton> : null}
            {can('cancel') ? <SecondaryButton onClick={() => setCancelOpen(true)} disabled={busy}>{t.wiCancelInstance}</SecondaryButton> : null}
          </div>
        </div>
        {instance.activeStageNames.length > 0 && (
          <div className="flex flex-wrap gap-1 mb-3">
            {instance.activeStageNames.map((name) => (
              <Pill key={name} tone="info">{name}</Pill>
            ))}
          </div>
        )}
        {history.length === 0 ? <Empty>{t.wiNoHistory}</Empty> : (
          <Timeline items={history.map((h) => ({
            key: h.historyId,
            title: actionLabel(h.action, t, lang),
            meta: `${h.toStageName ?? '—'}${h.outcome ? ` · ${outcomeLabel(h.outcome, t)}` : ''}${h.note ? ` · ${h.note}` : ''}`,
            tone: h.outcome === 'rejected' ? 'err' : h.outcome === 'approved' ? 'ok' : 'mute',
          }))} />
        )}
      </Section>

      <Section title={t.wiStagesTitle} hint={t.wiStagesHint}>
        {stageInstances.length === 0 ? <Empty>{t.wiNoStages}</Empty> : (
          <div className="divide-y divide-[var(--border)]">
            {stageInstances.map((si) => {
              const task = si.task;
              return (
                <div key={si.stageInstanceId} className="px-3 py-3">
                  <div className="flex items-center justify-between gap-2 mb-1">
                    <div className="flex items-center gap-2 min-w-0">
                      <Pill tone={si.status === 'WaitingApproval' ? 'warn' : si.status === 'Completed' ? 'ok' : 'info'}>{statusLabel(si.status, t)}</Pill>
                      <span className="font-medium truncate">{si.stageName}</span>
                    </div>
                    <span className="text-xs st-faint tnum shrink-0">{si.dueAtUtc ? formatDateTime(si.dueAtUtc, lang) : '—'}</span>
                  </div>
                  {task ? (
                    <div className="mt-2 flex flex-wrap items-center gap-2">
                      <span className="text-xs st-mute">{statusLabel(task.status, t)} · {priorityLabel(task.priority, t)}</span>
                      {task.assignedMembershipName && <span className="text-xs st-mute truncate">{task.assignedMembershipName}</span>}
                      <div className="ms-auto flex flex-wrap items-center gap-2">
                        {can('start') && task.status === 'New' && <Button onClick={() => doAction(task.taskId, 'start')} disabled={busy}>{t.mtStart}</Button>}
                        {can('complete') && task.status === 'InProgress' && si.stageType !== 'Approval' && <Button onClick={() => doAction(task.taskId, 'complete')} disabled={busy}>{t.wfComplete}</Button>}
                        {can('task-pause') && task.status === 'InProgress' && <SecondaryButton onClick={() => doAction(task.taskId, 'pause')} disabled={busy}>{t.wiPause}</SecondaryButton>}
                        {can('task-resume') && task.status === 'Paused' && <SecondaryButton onClick={() => doAction(task.taskId, 'resume')} disabled={busy}>{t.wiResume}</SecondaryButton>}
                        {si.stageType === 'Approval' && can('approve') && <Button onClick={() => doAction(task.taskId, 'approve')} disabled={busy}>{t.wfApprove}</Button>}
                        <SecondaryButton onClick={() => openDetail(task.taskId)}>{t.details}</SecondaryButton>
                      </div>
                    </div>
                  ) : null}
                </div>
              );
            })}
          </div>
        )}
      </Section>

      {openTask && openStage ? (
        <Dialog title={openTask.title} onClose={() => setOpenTaskId(null)}>
          <form onSubmit={(e: FormEvent) => { e.preventDefault(); }} className="space-y-3">
            <div className="grid grid-cols-2 gap-3 text-sm">
              <div><div className="text-xs st-faint">{t.mtCase}</div><div className="font-medium tnum" dir="ltr">{instance.caseNumber}</div></div>
              <div><div className="text-xs st-faint">{t.wfVersion}</div><div className="font-medium tnum">{instance.versionNumber}</div></div>
              <div><div className="text-xs st-faint">{t.status}</div><div className="font-medium"><StatusText code={openTask.status} /></div></div>
              <div><div className="text-xs st-faint">{t.mtPriority}</div><div className="font-medium">{priorityLabel(openTask.priority, t)}</div></div>
              {openTask.assignedMembershipName ? <div className="col-span-2"><div className="text-xs st-faint">{t.mtAssignee}</div><div className="font-medium">{openTask.assignedMembershipName}</div></div> : null}
            </div>
            <Field label={t.wiReason}>
              <TextInput value={reason} onChange={(e) => { setReason(e.target.value); setReasonTouched(true); }} maxLength={1000} aria-describedby="wi-reason-hint" />
            </Field>
            {reasonTouched && reason.trim().length < 3 ? (
              <p id="wi-reason-hint" role="alert" className="text-xs st-err">{t.mtReasonShort}</p>
            ) : null}
            {openStage.stageType !== 'Approval' && can('complete') && openTask.status === 'InProgress' ? (
              <div className="flex flex-wrap items-center justify-end gap-2">
                <Button onClick={() => doAction(openTask.taskId, 'complete')} disabled={busy}>{t.wfComplete}</Button>
              </div>
            ) : null}
            {openStage.stageType === 'Approval' && openTask.status === 'WaitingApproval' ? (
              <div className="flex flex-wrap items-center justify-end gap-2">
                {can('approve') ? <Button onClick={() => doAction(openTask.taskId, 'approve')} disabled={busy}>{t.wfApprove}</Button> : null}
                {can('reject') ? <SecondaryButton onClick={() => doAction(openTask.taskId, 'reject')} disabled={busy || reasonShort}>{t.wfReject}</SecondaryButton> : null}
              </div>
            ) : null}
            {openStage && can('return') && completedStages.length > 0 && openTask.status !== 'Completed' ? (
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-3 space-y-2">
                <Field label={t.wiReturnStage}>
                  <Select value={returnStageId} onChange={(e) => setReturnStageId(e.target.value)}>
                    <option value="">{t.mtTargetStage}</option>
                    {completedStages.filter((s) => s.stageInstanceId !== openStage.stageInstanceId).map((s) => (
                      <option key={s.stageInstanceId} value={s.stageId}>{s.stageName}</option>
                    ))}
                  </Select>
                </Field>
                <div className="flex items-center justify-end">
                  <SecondaryButton onClick={() => doAction(openTask.taskId, 'return')} disabled={busy || !returnStageId || reasonShort}>{t.wfReturn}</SecondaryButton>
                </div>
              </div>
            ) : null}
            <div className="flex items-center justify-end gap-2">
              <SecondaryButton onClick={() => setOpenTaskId(null)} type="button">{t.cancel}</SecondaryButton>
            </div>
          </form>
        </Dialog>
      ) : null}

      {cancelOpen ? (
        <ReasonDialog
          title={t.wiCancelInstance}
          reasonLabel={t.wiReason}
          tooShortLabel={t.mtReasonShort}
          reason={cancelReason}
          onReasonChange={setCancelReason}
          confirmLabel={t.confirm}
          cancelLabel={t.cancel}
          busy={busy}
          onConfirm={() => void doCancel()}
          onCancel={() => { setCancelOpen(false); setCancelReason(''); }}
        />
      ) : null}

      <div className="mt-5 flex items-center">
        <Link
          to={`${base}/workflows/${instance.workflowDefinitionId}`}
          className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
        >
          {t.navBack}
        </Link>
      </div>
    </Page>
  );
}
