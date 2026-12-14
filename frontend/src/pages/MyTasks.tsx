// My / team workflow tasks. Tasks are real workflow runtime records; every
// action calls the backend and is authorized server-side.

import { useState } from 'react';
import { useParams, useSearchParams, useNavigate, Link } from 'react-router';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { Page, Section, Pill, Button, SecondaryButton, Dialog, Empty, ErrorBox, Skeleton, Field, TextInput, Pager, parsePageSize, SegmentedControl, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatDateTime } from '../i18n/format';

interface WorkflowTask {
  taskId: string;
  workflowInstanceId: string;
  stageInstanceId: string;
  caseId: string;
  caseNumber: string | null;
  workflowDefinitionId: string;
  workflowName: string | null;
  title: string;
  description: string | null;
  stageType: string | null;
  allowReturn: boolean;
  status: string;
  priority: string;
  assignmentMode: string;
  assignedMembershipId: string | null;
  assignedMembershipName: string | null;
  assignedOrgUnitId: string | null;
  assignedOrgUnitName: string | null;
  dueAtUtc: string | null;
  isOverdue: boolean;
  startedAtUtc: string | null;
  completedAtUtc: string | null;
  outcome: string | null;
  blockReason: string | null;
  formValues: Record<string, string>;
  checklist: { key: string; label: string; required: boolean; done: boolean; doneByMembershipId: string | null; doneAtUtc: string | null }[];
  createdAtUtc: string;
}

interface WorkflowTaskPage {
  items: WorkflowTask[];
  total: number;
}

function statusLabel(status: string, t: Record<string, string>): string {
  switch (status) {
    case 'New': return t.wsNew;
    case 'InProgress': return t.wsInProgress;
    case 'Paused': return t.wsPaused;
    case 'WaitingApproval': return t.wsWaiting;
    case 'Completed': return t.wsCompleted;
    case 'Rejected': return t.wsRejected;
    case 'Cancelled': return t.wsCancelled;
    default: return status;
  }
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

const BUCKET_KEYS = ['my', 'team', 'done', 'overdue', 'pending-approval'] as const;
type Bucket = (typeof BUCKET_KEYS)[number];

function bucketLabel(bucket: Bucket, t: Record<string, string>): string {
  switch (bucket) {
    case 'my': return t.wfMyTasks;
    case 'team': return t.wfTeamTasks;
    case 'done': return t.mtDone;
    case 'overdue': return t.wfOverdue;
    case 'pending-approval': return t.wfPendingApproval;
  }
}

export function MyTasksPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams<{ orgId: string }>();
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const base = `/org/${orgId}`;
  const rawBucket = searchParams.get('bucket') ?? 'my';
  const bucket: Bucket = (BUCKET_KEYS as readonly string[]).includes(rawBucket) ? (rawBucket as Bucket) : 'my';
  const page = Math.max(1, Number(searchParams.get('page') ?? 1) || 1);
  const size = parsePageSize(searchParams.get('size'));

  const tasks = useApi<WorkflowTaskPage>(
    orgId ? `/orgs/${orgId}/workflow-tasks?bucket=${bucket}&page=${page}&pageSize=${size}` : null,
  );

  const { run: runAction, busy, error: actionError } = useMutation();
  const [openTask, setOpenTask] = useState<WorkflowTask | null>(null);
  const [reason, setReason] = useState('');
  const [reasonTouched, setReasonTouched] = useState(false);
  const reasonShort = reason.trim().length < 3;

  const task = openTask;
  const canStart = task?.status === 'New';
  const canComplete = task?.status === 'InProgress' || task?.status === 'Paused';
  const canApprove = task?.stageType === 'Approval' && task?.status === 'WaitingApproval';
  const canReject = task?.stageType === 'Approval' && task?.status === 'WaitingApproval';
  const canPause = task?.status === 'InProgress';
  const canResume = task?.status === 'Paused';

  function setBucket(next: Bucket) {
    const p = new URLSearchParams(searchParams);
    p.set('bucket', next);
    p.delete('page');
    setSearchParams(p, { preventScrollReset: true });
    navigate(`${base}/tasks?bucket=${next}`);
  }

  function setPage(next: number) {
    const p = new URLSearchParams(searchParams);
    p.set('page', String(next));
    setSearchParams(p, { preventScrollReset: true });
  }

  async function doAction(kind: 'start' | 'complete' | 'approve' | 'reject' | 'pause' | 'resume') {
    if (!task) return;
    if (kind === 'reject' && reasonShort) { setReasonTouched(true); return; }
    await runAction(async () => {
      const body: Record<string, unknown> = {};
      if (kind === 'reject') body.reason = reason.trim();
      if (kind === 'complete') body.doneChecklistKeys = [];
      await api(`/orgs/${orgId}/workflow-tasks/${task.taskId}/${kind}`, {
        method: 'POST',
        body: JSON.stringify(body),
      });
      tasks.refresh();
      setOpenTask(null);
      setReason('');
      setReasonTouched(false);
    });
  }

  function openDetail(item: WorkflowTask) {
    setOpenTask(item);
    setReason('');
    setReasonTouched(false);
  }

  const statusTone: Record<string, 'ok' | 'warn' | 'err' | 'info' | 'mute'> = {
    New: 'info', InProgress: 'info', Paused: 'mute', WaitingApproval: 'warn',
    Completed: 'ok', Rejected: 'err', Cancelled: 'mute',
  };

  const list = tasks.data?.items ?? [];
  const total = tasks.data?.total ?? 0;
  const pages = Math.max(1, Math.ceil(total / size));

  if (tasks.loading && !tasks.data) return <Skeleton lines={4} />;
  if (tasks.error && !tasks.data) return <ErrorBox error={tasks.error} onRetry={() => tasks.refresh()} />;

  return (
    <Page title={bucketLabel(bucket, t)} eyebrow={t.wfMyTasks} description={t.mtDesc}>
      {actionError ? <div className="mb-3"><ErrorBox error={actionError} onRetry={() => tasks.refresh()} /></div> : null}
      <Section title={t.wfMyTasks} hint={t.mtPickBucket}>
        <SegmentedControl
          label={t.mtPickBucket}
          value={bucket}
          onChange={(v) => setBucket(v)}
          options={BUCKET_KEYS.map((b) => ({ value: b, label: bucketLabel(b, t) }))}
        />
        {list.length === 0 ? (
          <div className="mt-3">
            <Empty
              action={bucket === 'my' || bucket === 'team' ? (
                <Link className="text-sm font-semibold underline" to={`${base}/queue`}>
                  {t.teamQueue}
                </Link>
              ) : undefined}
            >
              {t.mtEmpty}
            </Empty>
          </div>
        ) : (
          <div className="mt-3 divide-y divide-[var(--border)]">
            {list.map((item) => (
              <div key={item.taskId} className="px-3 py-3">
                <div className="flex items-center gap-2 mb-1 min-w-0">
                  <Pill tone={statusTone[item.status] ?? 'mute'}>{statusLabel(item.status, t)}</Pill>
                  {item.isOverdue ? <Pill tone="err">{t.wfOverdue}</Pill> : null}
                  {item.priority === 'Urgent' ? <Pill tone="warn">{t.wpUrgent}</Pill> : null}
                  <span className="ms-auto text-xs st-faint tnum shrink-0">{item.dueAtUtc ? formatDateTime(item.dueAtUtc, lang) : '—'}</span>
                </div>
                <div className="text-sm font-medium truncate" title={item.title}>{item.title}</div>
                <div className="text-xs st-mute truncate"><span className="tnum" dir="ltr">{item.caseNumber ?? '—'}</span> · {item.workflowName ?? '—'}</div>
                <div className="mt-2 flex flex-wrap items-center gap-2">
                  <SecondaryButton onClick={() => openDetail(item)}>{t.details}</SecondaryButton>
                </div>
              </div>
            ))}
          </div>
        )}
        <Pager
          page={page} pages={pages} size={size}
          prevLabel={t.prevPage} nextLabel={t.nextPage} sizeLabel={t.pageSize}
          onPrev={() => setPage(page - 1)} onNext={() => setPage(page + 1)}
          onSizeChange={(n) => {
            const p = new URLSearchParams(searchParams);
            p.set('size', String(n));
            p.delete('page');
            setSearchParams(p, { preventScrollReset: true });
          }}
        />
      </Section>

      {task && (
        <Dialog title={task.title} onClose={() => setOpenTask(null)} wide>
          <div className="space-y-3">
            <div className="grid grid-cols-2 gap-3 text-sm">
              <div><div className="text-xs st-faint">{t.mtCase}</div><div className="font-medium tnum" dir="ltr">{task.caseNumber ?? '—'}</div></div>
              <div><div className="text-xs st-faint">{t.mtWorkflow}</div><div className="font-medium truncate">{task.workflowName ?? '—'}</div></div>
              <div><div className="text-xs st-faint">{t.status}</div><div className="font-medium">{statusLabel(task.status, t)}</div></div>
              <div><div className="text-xs st-faint">{t.mtPriority}</div><div className="font-medium">{priorityLabel(task.priority, t)}</div></div>
              {task.assignedMembershipName ? <div><div className="text-xs st-faint">{t.mtAssignee}</div><div className="font-medium truncate">{task.assignedMembershipName}</div></div> : null}
              {task.dueAtUtc ? <div><div className="text-xs st-faint">{t.mtDue}</div><div className="font-medium tnum">{formatDateTime(task.dueAtUtc, lang)}</div></div> : null}
            </div>
            {task.description && <div className="text-sm st-mute">{task.description}</div>}
            {task.checklist.length > 0 && (
              <div className="border border-[var(--border)] rounded-[var(--r-sm)] p-3">
                <div className="text-xs font-semibold mb-2">{t.mtChecklist}</div>
                <ul className="space-y-1.5">
                  {task.checklist.map((entry) => (
                    <li key={entry.key}>
                      <label className="flex items-center gap-2 text-sm">
                        <input type="checkbox" checked={entry.done} readOnly className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
                        <span className={entry.done ? 'line-through text-[var(--ink-3)]' : ''}>{entry.label}{entry.required ? ' *' : ''}</span>
                      </label>
                    </li>
                  ))}
                </ul>
              </div>
            )}
            {(canReject) ? (
              <>
                <Field label={t.wiReason}>
                  <TextInput value={reason} onChange={(e) => { setReason(e.target.value); setReasonTouched(true); }} maxLength={1000} aria-describedby="task-reason-hint" />
                </Field>
                {reasonTouched && reasonShort ? (
                  <p id="task-reason-hint" role="alert" className="text-xs st-err">{t.mtReasonShort}</p>
                ) : null}
              </>
            ) : null}
            <div className="mt-4 flex flex-wrap items-center justify-end gap-2">
              <SecondaryButton onClick={() => setOpenTask(null)} disabled={busy}>{t.cancel}</SecondaryButton>
              {canStart && <Button onClick={() => doAction('start')} disabled={busy}>{t.mtStart}</Button>}
              {canComplete && <Button onClick={() => doAction('complete')} disabled={busy}>{t.wfComplete}</Button>}
              {canPause && <SecondaryButton onClick={() => doAction('pause')} disabled={busy}>{t.wiPause}</SecondaryButton>}
              {canResume && <SecondaryButton onClick={() => doAction('resume')} disabled={busy}>{t.wiResume}</SecondaryButton>}
              {canApprove && <Button onClick={() => doAction('approve')} disabled={busy}>{t.wfApprove}</Button>}
              {canReject && <Button onClick={() => doAction('reject')} disabled={busy || reasonShort}>{t.wfReject}</Button>}
            </div>
          </div>
        </Dialog>
      )}
    </Page>
  );
}
