// Production workspace: board / my work / deadlines / workload over the same
// task + case contracts as Queue and Case Detail. No new domain is introduced:
// columns are the persisted task statuses (Open/InProgress/Blocked/Completed),
// buckets reuse the server due filters (overdue/today/week), and every action
// (assign, open case/task) hits the existing endpoints. Deliberately no
// drag-and-drop: moves are explicit, server-validated transitions with
// reliable error feedback instead of optimistic updates + rollback.

import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, ApiError } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime } from '../i18n/format';
import { priorityLabel } from '../components/statusLabels';
import { Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, SegmentedControl, Select, Skeleton, StatusText } from '../components/ui';
import { useApi } from '../components/useApi';

interface ProdTask {
  taskId: string;
  caseId: string;
  kind: string;
  title: string;
  status: string;
  priority: string;
  assignedMembershipId?: string | null;
  requiredSkillId?: string | null;
  parentTaskId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
  createdAtUtc: string;
  startedAtUtc?: string | null;
  completedAtUtc?: string | null;
}

// Batch78: explicit WIP-age definition — whole days since the task entered
// its current stage (StartedAtUtc for InProgress/Blocked, CreatedAtUtc
// otherwise), computed from recorded timestamps only. Never an SLA.
function stageAgeDays(task: ProdTask, nowMs: number): number {
  const from = task.status === 'InProgress' || task.status === 'Blocked'
    ? (task.startedAtUtc ?? task.createdAtUtc)
    : task.createdAtUtc;
  const parsed = Date.parse(from);
  if (!Number.isFinite(parsed)) return 0;
  return Math.max(0, Math.floor((nowMs - parsed) / 86_400_000));
}

interface CaseRef {
  caseId: string;
  caseNumber: string;
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

type Tab = 'board' | 'mine' | 'deadlines' | 'workload';
type KindFilter = '' | 'Rework';

const BOARD_COLUMNS = [
  { status: 'Open', labelKey: 'taskOpen' },
  { status: 'InProgress', labelKey: 'taskInProgress' },
  { status: 'Blocked', labelKey: 'taskBlocked' },
  { status: 'Completed', labelKey: 'taskCompleted' },
] as const;

const OPEN_STATUSES = ['Open', 'InProgress', 'Blocked'];

// Decorative column accent + card affordance only: the board still moves work
// through explicit, server-validated transitions (see file header).
const COLUMN_ACCENT: Record<string, string> = {
  Open: 'bg-[var(--info)]',
  InProgress: 'bg-[var(--accent)]',
  Blocked: 'bg-[var(--err)]',
  Completed: 'bg-[var(--ok)]',
};

function priorityTone(p?: string | null): 'err' | 'warn' | 'mute' {
  return p === 'Urgent' ? 'err' : p === 'High' ? 'warn' : 'mute';
}

export function ProductionPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const tabParam = params.get('tab');
  const tab: Tab =
    tabParam === 'mine' || tabParam === 'deadlines' || tabParam === 'workload' ? tabParam : 'board';

  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);
  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? t.assigned : t.unassigned);

  function setTab(next: Tab) {
    const p = new URLSearchParams(params);
    if (next === 'board') p.delete('tab');
    else p.set('tab', next);
    p.delete('page');
    setParams(p);
  }

  return (
    <Page title={t.production} eyebrow={t.navGroupProduction}>
      <div className="flex flex-col gap-4">
        <ForecastStrip orgId={orgId ?? ''} />
        <SegmentedControl
          label={t.production}
          value={tab}
          onChange={(v) => setTab(v as Tab)}
          options={[
            { value: 'board', label: t.board },
            { value: 'mine', label: t.myWork },
            { value: 'deadlines', label: t.deadlines },
            { value: 'workload', label: t.workload },
          ]}
        />
        {tab === 'board' ? (
          <BoardView orgId={orgId ?? ''} memberName={memberName} roster={roster.data ?? []} />
        ) : null}
        {tab === 'mine' ? <MineView orgId={orgId ?? ''} memberName={memberName} /> : null}
        {tab === 'deadlines' ? <DeadlinesView orgId={orgId ?? ''} memberName={memberName} /> : null}
        {tab === 'workload' ? (
          roster.error ? (
            <ErrorBox error={roster.error} onRetry={roster.refresh} />
          ) : (
            <WorkloadView orgId={orgId ?? ''} roster={roster.data ?? []} loading={roster.loading} />
          )
        ) : null}
      </div>
    </Page>
  );
}

function ForecastStrip({ orgId }: { orgId: string }) {
  const { t, lang } = useLang();
  const summary = useApi<ForecastSummary>(`/orgs/${orgId}/forecasting/summary`);
  const data = summary.data;
  const value = (n?: number | null) => n == null ? '—' : n.toFixed(1).replace(/\.0$/, '');
  return (
    <Section
      title={t.productionForecast}
      hint={t.productionForecastHint}
      action={<Link className="text-sm font-semibold underline" to={`/org/${orgId}/forecasting`}>
        {t.productionForecastOpen}
      </Link>}
    >
      {summary.loading && !data ? <Skeleton lines={2} /> : summary.error ? (
        <ErrorBox error={summary.error} onRetry={summary.refresh} />
      ) : !data ? <Empty>{t.productionForecastUnavailable}</Empty> : (
        <div className="flex flex-col gap-2">
          <div className="flex flex-wrap items-center gap-1.5">
            <Pill tone={data.readiness === 'READY_WITH_LIMITATIONS' ? 'warn' : 'mute'}>
              {data.readiness === 'READY_WITH_LIMITATIONS'
                ? t.forecastReadyWithLimitations : t.forecastInsufficientHistory}
            </Pill>
            {data.modelVersion ? <Pill tone="mute">{data.modelVersion}</Pill> : null}
            {data.generatedAtUtc
              ? <span className="text-xs st-mute">{t.forecastGeneratedAt}: {formatDateTime(data.generatedAtUtc, lang)}</span>
              : <span className="text-xs st-mute">{t.productionForecastNoSnapshot}</span>}
          </div>
          {data.total != null ? (
            <div className="grid grid-cols-2 gap-2 lg:grid-cols-4">
              <SummaryFact label={t.productionForecastNext7} value={value(data.total)} />
              <SummaryFact label={t.forecastRange} value={`${value(data.lower)}–${value(data.upper)}`} />
              <SummaryFact label={t.forecastDueTasks} value={formatCount(data.dueTasks, lang)} />
              <SummaryFact label={t.forecastProjectedBeyond} value={formatCount(data.projectedBeyondDue, lang)} />
            </div>
          ) : (
            <p className="text-sm st-mute">{t.productionForecastUnavailable}</p>
          )}
          <p className="text-xs st-faint">{t.forecastLimitNoSla} {t.forecastLimitNoCapacity}</p>
        </div>
      )}
    </Section>
  );
}

function SummaryFact({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
      <p className="break-words text-xs leading-snug st-faint">{label}</p>
      <p className="tnum break-words text-base font-bold leading-tight">{value}</p>
    </div>
  );
}

interface ForecastSummary {
  targetKey: string;
  readiness: string;
  horizonDays: number;
  total?: number | null;
  lower?: number | null;
  upper?: number | null;
  asOfUtc: string;
  generatedAtUtc?: string | null;
  modelVersion?: string | null;
  dueTasks: number;
  evaluatedDueTasks: number;
  overdueNow: number;
  projectedBeyondDue: number;
  delayVisible: boolean;
  limitations: string[];
}

function BoardView({ orgId, memberName, roster }: {
  orgId: string;
  memberName: (id?: string | null) => string;
  roster: RosterMember[];
}) {
  const { t } = useLang();
  const [params, setParams] = useSearchParams();
  const kind = params.get('kind') === 'Rework' ? 'Rework' : '';
  const prio = params.get('priority') ?? '';
  // Batch78: mobile stage selector is URL-persisted so the visible column
  // survives reload/share like every other board filter.
  const stageParam = params.get('stage');
  const stage = ['Open', 'InProgress', 'Blocked', 'Completed'].includes(stageParam ?? '') ? stageParam! : 'Open';
  function commit(patch: Record<string, string | null>) {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === '') next.delete(key);
      else next.set(key, value);
    }
    setParams(next);
  }
  const [assignError, setAssignError] = useState<unknown>(null);
  const [startError, setStartError] = useState<unknown>(null);
  // Single join window for all columns (not one cases query per column): the
  // 200 most urgent open cases; unknown ids fall back to a short id.
  const openCases = useApi<{ items: CaseRef[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=200`,
  );
  const caseMap = new Map((openCases.data?.items ?? []).map((c) => [c.caseId, c.caseNumber]));
  const caseNumberOf = (id: string) => caseMap.get(id) ?? id.slice(0, 8);
  // Skill catalog: the server gates assignment/start on the required skill, so
  // the board names it and reports a refused assignment by that name.
  const skills = useApi<{ skillId: string; name: string }[]>(`/orgs/${orgId}/skills`);
  const skillNameOf = (id?: string | null) =>
    (skills.data ?? []).find((s) => s.skillId === id)?.name ?? null;

  async function assign(task: ProdTask, membershipId: string, refresh: () => void) {
    setAssignError(null);
    try {
      await api(`/tasks/${task.taskId}/assign`, {
        method: 'POST',
        body: JSON.stringify({ membershipId }),
      });
      refresh();
    } catch (err) {
      const skill = skillNameOf(task.requiredSkillId);
      // A skill-gated refusal is a 422 with a generic code; the missing skill is
      // known from the task itself, so the message can name it (never raw prose).
      if (err instanceof ApiError && err.problem.status === 422 && skill) {
        setAssignError(new Error(tx(t.taskSkillRequired, {
          member: memberName(membershipId),
          skill,
        })));
      } else {
        setAssignError(err);
      }
    }
  }

  // Board-level start: assigned Open tasks only (the server requires an
  // assignee; unassigned rows keep the assign control above). Notes-requiring
  // transitions (block/complete) stay on the case workspace. A 409 refreshes
  // the column and explains itself instead of showing a false success.
  async function start(taskId: string, refresh: () => void) {
    setStartError(null);
    try {
      await api(`/tasks/${taskId}/start`, { method: 'POST' });
      refresh();
    } catch (err) {
      setStartError(err);
      refresh();
    }
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap sm:items-end">
        <div className="min-w-0 md:hidden">
          <Field label={t.status}>
            <Select value={stage} onChange={(e) => commit({ stage: e.target.value })} aria-label={t.status} className="!py-1 text-xs sm:!w-auto">
              <option value="Open">{t.taskOpen}</option>
              <option value="InProgress">{t.taskInProgress}</option>
              <option value="Blocked">{t.taskBlocked}</option>
              <option value="Completed">{t.taskCompleted}</option>
            </Select>
          </Field>
        </div>
        <div className="min-w-0">
          <Field label={t.priority}>
            <Select
              value={prio}
              onChange={(e) => commit({ priority: e.target.value || null })}
              aria-label={t.priority}
              className="!py-1 text-xs sm:!w-auto"
            >
              <option value="">{t.all}</option>
              {['Low', 'Normal', 'High', 'Urgent'].map((p) => (
                <option key={p} value={p}>{priorityLabel(t, p)}</option>
              ))}
            </Select>
          </Field>
        </div>
        <div className="col-span-2 min-w-0 sm:col-span-1">
          <Field label={t.kindRework}>
            <Select
              value={kind}
              onChange={(e) => {
                const p = new URLSearchParams(params);
                if (e.target.value) p.set('kind', 'Rework');
                else p.delete('kind');
                setParams(p);
              }}
              aria-label={t.kindRework}
              className="!py-1 text-xs sm:!w-auto"
            >
              <option value="">{t.all}</option>
              <option value="Rework">{t.kindRework}</option>
            </Select>
          </Field>
        </div>
      </div>
      {assignError ? <ErrorBox error={assignError} /> : null}
      {startError ? <ErrorBox error={startError} /> : null}
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
        {BOARD_COLUMNS.map((col) => (
          <BoardColumn
            key={col.status}
            orgId={orgId}
            status={col.status}
            title={t[col.labelKey as 'taskOpen']}
            kind={kind}
            priority={prio}
            hiddenOnMobile={stage !== col.status}
            memberName={memberName}
            roster={roster}
            caseNumberOf={caseNumberOf}
            skillNameOf={skillNameOf}
            onAssign={assign}
            onStart={start}
          />
        ))}
      </div>
    </div>
  );
}

// Batch78: blocked-by explanation on board cards. Dependencies are fetched
// lazily per blocked task (existing per-task endpoint); prerequisites show
// their actual recorded status with a case-anchored link. No edges are
// created, removed, or inferred here.
function WaitingOn({ taskId }: { taskId: string }) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const regionId = `waiting-on-${taskId}`;
  const deps = useApi<{ taskId: string; dependsOnTaskId: string; dependsOnTitle: string; dependsOnStatus: string; createdAtUtc: string }[]>(
    open ? `/tasks/${taskId}/dependencies` : null,
  );
  return (
    <div className="mt-1">
      <SecondaryButton
        onClick={() => setOpen(!open)}
        aria-expanded={open}
        aria-controls={regionId}
        className="min-h-[44px] !py-1 text-xs"
      >
        {t.waitingOn} {open ? '▴' : '▾'}
      </SecondaryButton>
      {open ? (
        <div id={regionId} role="region" aria-label={t.waitingOn}>
        {deps.loading ? (
          <Skeleton lines={1} />
        ) : deps.error ? (
          <ErrorBox error={deps.error} onRetry={deps.refresh} />
        ) : !deps.data || deps.data.length === 0 ? (
          <p className="tnum mt-1 text-xs st-faint">{t.noDependencies}</p>
        ) : (
          <ul className="tnum mt-1 flex flex-col gap-1 text-xs">
            {deps.data.map((d) => (
              <li key={d.dependsOnTaskId}>
                <span className="font-semibold"><StatusText code={d.dependsOnStatus} /></span>{' '}
                <span className="st-faint">{d.dependsOnTitle}</span>
              </li>
            ))}
          </ul>
        )}
        </div>
      ) : null}
    </div>
  );
}

function BoardColumn({ orgId, status, title, kind, priority, hiddenOnMobile, memberName, roster, caseNumberOf, skillNameOf, onAssign, onStart }: {
  orgId: string;
  status: string;
  title: string;
  kind: KindFilter;
  priority: string;
  hiddenOnMobile: boolean;
  memberName: (id?: string | null) => string;
  roster: RosterMember[];
  caseNumberOf: (id: string) => string;
  skillNameOf: (id?: string | null) => string | null;
  onAssign: (task: ProdTask, membershipId: string, refresh: () => void) => Promise<void>;
  onStart: (taskId: string, refresh: () => void) => Promise<void>;
}) {
  const { t, lang } = useLang();
  const col = useApi<{ items: ProdTask[]; total: number }>(
    `/orgs/${orgId}/tasks?status=${status}${kind ? `&kind=${kind}` : ''}${priority ? `&priority=${priority}` : ''}&sort=due&page=1&pageSize=25`,
  );
  return (
    <section
      aria-label={title}
      className={`flex min-w-0 flex-col rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-2 shadow-[var(--shadow-1)] ${hiddenOnMobile ? 'hidden md:flex' : ''}`}
    >
      <div className="flex items-center justify-between gap-2 px-1 pb-2">
        <div className="flex min-w-0 items-center gap-2">
          <span aria-hidden className={`h-2 w-2 shrink-0 rounded-full ${COLUMN_ACCENT[status] ?? 'bg-[var(--ink-3)]'}`} />
          <h2 className="truncate text-sm font-bold">{title}</h2>
        </div>
        <span className="tnum inline-flex min-w-[1.75rem] shrink-0 items-center justify-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-xs font-bold tabular-nums shadow-[var(--shadow-1)]">
          {col.data ? formatCount(col.data.total, lang) : '—'}
        </span>
      </div>
      {col.data && col.data.total > col.data.items.length ? (
        <p className="mb-2 px-1 text-xs">
          <Link
            to={`/org/${orgId}/queue?view=tasks&taskStatus=${status}`}
            className="font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
          >
            {t.viewAll} · <span className="tnum tabular-nums">{formatCount(col.data.total, lang)}</span>
          </Link>
        </p>
      ) : null}
      {col.loading ? (
        <Skeleton lines={2} />
      ) : col.error ? (
        <ErrorBox error={col.error} onRetry={col.refresh} />
      ) : !col.data || col.data.items.length === 0 ? (
        <Empty>{t.noQueueTasks}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {col.data.items.map((task) => (
            <li
              key={task.taskId}
              className="group relative rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2.5 text-sm shadow-[var(--shadow-1)] transition-[box-shadow,transform,border-color] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-safe:hover:-translate-y-0.5 hover:border-[var(--border-strong)] hover:shadow-[var(--shadow-2)]"
            >
              <Link
                to={`/org/${orgId}/cases/${task.caseId}#task-${task.taskId}`}
                className="tnum line-clamp-2 break-words font-semibold hover:text-[var(--accent-ink)]"
              >
                {task.title}
              </Link>
              <p className="tnum break-words text-xs st-faint">{caseNumberOf(task.caseId)}</p>
              <p className="mt-1 flex flex-wrap items-center gap-1">
                <Pill tone={priorityTone(task.priority)}>{priorityLabel(t, task.priority)}</Pill>
                {task.kind === 'Rework' ? <Pill tone="warn">{t.kindRework}</Pill> : null}
                {task.requiredSkillId ? (
                  <Pill tone="info">
                    {t.requiredSkill}{skillNameOf(task.requiredSkillId) ? `: ${skillNameOf(task.requiredSkillId)}` : ''}
                  </Pill>
                ) : null}
                {task.dueDate ? <span className="tnum text-xs st-faint">{formatDateOnly(task.dueDate, lang)}</span> : null}
                <span className="tnum text-xs st-faint" title={t.stageAgeHint ?? t.stageAge}>
                  {tx(t.stageAge, { days: formatCount(stageAgeDays(task, Date.now()), lang) })}
                </span>
              </p>
              {task.statusNote ? <p className="mt-1 break-words text-xs">{task.statusNote}</p> : null}
              {task.status === 'Blocked' ? <WaitingOn taskId={task.taskId} /> : null}
              <p className="tnum mt-1 break-words text-xs st-faint">{memberName(task.assignedMembershipId)}</p>
              {task.status === 'Open' && task.assignedMembershipId ? (
                <SecondaryButton
                  onClick={() => void onStart(task.taskId, col.refresh)}
                  aria-label={`${t.taskStart}: ${task.title}`}
                  className="mt-1.5 min-h-[44px] !py-1 text-xs"
                >
                  {t.taskStart}
                </SecondaryButton>
              ) : null}
              <Select
                value={task.assignedMembershipId ?? ''}
                onChange={(e) => {
                  if (e.target.value) void onAssign(task, e.target.value, col.refresh);
                }}
                aria-label={`${t.taskReassign}: ${task.title}`}
                className="mt-1.5 min-h-[44px] !py-1 text-xs sm:!w-auto"
              >
                <option value="">{t.unassigned}</option>
                {roster.map((m) => (
                  <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                ))}
              </Select>
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

function TaskRow({ orgId, task, memberName, caseNumber, overdue, skillName, showPack }: {
  orgId: string;
  task: ProdTask;
  memberName?: (id?: string | null) => string;
  caseNumber?: string | null;
  overdue?: boolean;
  skillName?: (id?: string | null) => string;
  showPack?: boolean;
}) {
  const { t, lang } = useLang();
  const who = memberName ? memberName(task.assignedMembershipId) : '';
  return (
    <li>
      <Link
        to={`/org/${orgId}/cases/${task.caseId}#task-${task.taskId}`}
        className="flex min-h-[44px] min-w-0 flex-1 flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm transition-colors hover:border-[var(--accent)] sm:flex-row sm:items-center sm:justify-between sm:gap-2"
      >
        <span className="min-w-0 flex-1">
          <span className="block break-words font-semibold sm:truncate">{caseNumber ? <span className="tnum st-faint">{caseNumber} · </span> : null}{task.title}</span>
          <span className="tnum mt-0.5 block break-words text-xs st-faint sm:truncate">
            {[who, task.dueDate ? `${t.dueDate}: ${formatDateOnly(task.dueDate, lang)}` : null, task.kind === 'Rework' ? t.kindRework : null, skillName && task.requiredSkillId ? `${t.requiredSkill}: ${skillName(task.requiredSkillId)}` : null, task.statusNote].filter(Boolean).join(' · ') || '—'}
          </span>
        </span>
        <span className="flex shrink-0 flex-wrap items-center gap-1.5">
          {overdue ? <Pill tone="err">{t.overdue}</Pill> : null}
          <Pill tone={task.status === 'Completed' ? 'ok' : task.status === 'Blocked' ? 'err' : 'mute'}>
            <StatusText code={task.status} />
          </Pill>
          <Pill tone={priorityTone(task.priority)}>{priorityLabel(t, task.priority)}</Pill>
        </span>
      </Link>
      {showPack ? (
        <Link
          to={`/org/${orgId}/cases/${task.caseId}/job-pack`}
          className="tnum mt-1 inline-block min-h-[44px] text-xs font-semibold underline underline-offset-4 hover:text-[var(--accent-ink)]"
        >
          {t.jobPack}
        </Link>
      ) : null}
    </li>
  );
}

function MineView({ orgId, memberName }: { orgId: string; memberName: (id?: string | null) => string }) {
  const { t, lang } = useLang();
  const myTasks = useApi<{ items: ProdTask[]; total: number }>(
    `/orgs/${orgId}/tasks?assignedTo=me&sort=due&page=1&pageSize=50`,
  );
  const myCases = useApi<{ items: { caseId: string; caseNumber: string; status: string; patientRef: string; priority: string; dueDate?: string | null }[]; total: number }>(
    `/orgs/${orgId}/cases?assignedTo=me&includeClosed=false&sort=due&page=1&pageSize=50`,
  );
  const active = (myTasks.data?.items ?? []).filter((x) => OPEN_STATUSES.includes(x.status));
  const finished = (myTasks.data?.items ?? []).filter((x) => !OPEN_STATUSES.includes(x.status));
  // Overdue pills reuse the G05 detector (E-510-17): the server rule is the
  // single source of truth — no client date math.
  interface DetectorItem { caseId?: string | null }
  interface DetectorGroup { kind: string; items: DetectorItem[] }
  const exceptions = useApi<DetectorGroup[]>(`/orgs/${orgId}/exceptions`);
  const overdueIds = new Set(
    (exceptions.data ?? [])
      .filter((g) => g.kind === 'overdue-cases')
      .flatMap((g) => g.items.map((i) => i.caseId))
      .filter((id): id is string => !!id),
  );
  // Case numbers come from the already-fetched my-cases list — no extra query.
  const myCaseMap = new Map((myCases.data?.items ?? []).map((c) => [c.caseId, c.caseNumber]));
  const myCaseNumberOf = (id: string) => myCaseMap.get(id) ?? null;
  // Skill names for the technician workspace (one roster-style lookup, not
  // per-row queries).
  const skills = useApi<{ skillId: string; name: string }[]>(`/orgs/${orgId}/skills`);
  const skillName = (id?: string | null) =>
    (skills.data ?? []).find((s) => s.skillId === id)?.name ?? (id ? id.slice(0, 8) : '');
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.tasks} hint={myTasks.data ? formatCount(myTasks.data.total, lang) : '—'}>
        {myTasks.loading ? (
          <Skeleton lines={3} />
        ) : myTasks.error ? (
          <ErrorBox error={myTasks.error} onRetry={myTasks.refresh} />
        ) : active.length === 0 ? (
          <Empty>{t.noQueueTasks}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {active.map((task) => <TaskRow key={task.taskId} orgId={orgId} task={task} memberName={memberName} caseNumber={myCaseNumberOf(task.caseId)} overdue={overdueIds.has(task.caseId)} skillName={skillName} showPack />)}
          </ul>
        )}
      </Section>
      <Section title={t.cases} hint={myCases.data ? formatCount(myCases.data.total, lang) : '—'}>
        {myCases.loading ? (
          <Skeleton lines={2} />
        ) : myCases.error ? (
          <ErrorBox error={myCases.error} onRetry={myCases.refresh} />
        ) : !myCases.data || myCases.data.items.length === 0 ? (
          <Empty>{t.queueEmpty}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {myCases.data.items.map((c) => (
              <li key={c.caseId}>
                <Link
                  to={`/org/${orgId}/cases/${c.caseId}`}
                  className="flex min-h-[44px] flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm transition-colors hover:border-[var(--accent)] sm:flex-row sm:items-center sm:justify-between sm:gap-2"
                >
                  <span className="tnum min-w-0 break-words font-semibold">{c.caseNumber} · {c.patientRef}</span>
                  <span className="flex shrink-0 flex-wrap items-center gap-1.5">
                    {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                    <Pill tone={c.status === 'Accepted' ? 'ok' : 'mute'}><StatusText code={c.status} /></Pill>
                  </span>
                </Link>
              </li>
            ))}
          </ul>
        )}
      </Section>
      {finished.length > 0 ? (
        <Section title={t.taskCompleted} hint={formatCount(finished.length, lang)}>
          <ul className="flex flex-col gap-2">
            {finished.map((task) => <TaskRow key={task.taskId} orgId={orgId} task={task} memberName={memberName} caseNumber={myCaseNumberOf(task.caseId)} overdue={overdueIds.has(task.caseId)} />)}
          </ul>
        </Section>
      ) : null}
    </div>
  );
}

function CaseLinkRow({ orgId, c }: {
  orgId: string;
  c: { caseId: string; caseNumber: string; status: string; patientRef: string; priority: string; dueDate?: string | null };
}) {
  const { t, lang } = useLang();
  return (
    <li>
      <Link
        to={`/org/${orgId}/cases/${c.caseId}`}
        className="flex min-h-[44px] flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm transition-colors hover:border-[var(--accent)] sm:flex-row sm:items-center sm:justify-between sm:gap-2"
      >
        <span className="min-w-0">
          <span className="tnum block break-words font-semibold">{c.caseNumber} · {c.patientRef}</span>
          <span className="tnum mt-0.5 block break-words text-xs st-faint">{c.dueDate ? `${t.dueDate}: ${formatDateOnly(c.dueDate, lang)}` : t.priority}</span>
        </span>
        <span className="flex shrink-0 flex-wrap items-center gap-1.5">
          {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
          <Pill tone={c.status === 'Accepted' ? 'ok' : 'mute'}><StatusText code={c.status} /></Pill>
        </span>
      </Link>
    </li>
  );
}

function DeadlinesView({ orgId, memberName }: { orgId: string; memberName: (id?: string | null) => string }) {
  const { t, lang } = useLang();
  type CaseBucket = { caseId: string; caseNumber: string; status: string; patientRef: string; priority: string; dueDate?: string | null };
  const overdue = useApi<{ items: CaseBucket[]; total: number }>(`/orgs/${orgId}/cases?includeClosed=false&sort=due&due=overdue&page=1&pageSize=25`);
  const today = useApi<{ items: CaseBucket[]; total: number }>(`/orgs/${orgId}/cases?includeClosed=false&sort=due&due=today&page=1&pageSize=25`);
  const week = useApi<{ items: CaseBucket[]; total: number }>(`/orgs/${orgId}/cases?includeClosed=false&sort=due&due=week&page=1&pageSize=25`);
  // Upcoming work, soonest first: the three open states, server-sorted by due
  // date, merged client-side (lexicographic DateOnly compare, nulls last).
  const openDue = useApi<{ items: ProdTask[]; total: number }>(`/orgs/${orgId}/tasks?status=Open&sort=due&page=1&pageSize=10`);
  const progDue = useApi<{ items: ProdTask[]; total: number }>(`/orgs/${orgId}/tasks?status=InProgress&sort=due&page=1&pageSize=10`);
  const blockedDue = useApi<{ items: ProdTask[]; total: number }>(`/orgs/${orgId}/tasks?status=Blocked&sort=due&page=1&pageSize=10`);
  // Case numbers for the merged upcoming list (same 200-case open window the
  // board uses for its own links; unknown ids fall back to a short id).
  const openCases = useApi<{ items: CaseRef[]; total: number }>(
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=1&pageSize=200`,
  );
  const caseMap = new Map((openCases.data?.items ?? []).map((c) => [c.caseId, c.caseNumber]));
  const caseNumberOf = (id: string) => caseMap.get(id) ?? id.slice(0, 8);
  const upcoming = [...(openDue.data?.items ?? []), ...(progDue.data?.items ?? []), ...(blockedDue.data?.items ?? [])]
    .sort((a, b) => (a.dueDate ?? '￿').localeCompare(b.dueDate ?? '￿')).slice(0, 10);
  const upcomingLoading = openDue.loading || progDue.loading || blockedDue.loading;
  const upcomingError = openDue.error ?? progDue.error ?? blockedDue.error;
  // Bottleneck metrics: every count is a server total with a stated filter,
  // each card deep-links to the matching filtered queue view.
  const unassigned = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/tasks?status=Open&assignedTo=unassigned&page=1&pageSize=1`);
  const blocked = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/tasks?status=Blocked&page=1&pageSize=1`);
  const reworkOpen = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/tasks?status=Open&kind=Rework&page=1&pageSize=1`);
  const reworkProg = useApi<{ items: never[]; total: number }>(`/orgs/${orgId}/tasks?status=InProgress&kind=Rework&page=1&pageSize=1`);
  const overdueIds = new Set((overdue.data?.items ?? []).map((c) => c.caseId));
  // Batch78: undated queue — open work with no due date. Kept separate from
  // overdue (never conflated): these are unscheduled, not late.
  const undated = useApi<{ items: ProdTask[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Open&undatedOnly=true&sort=created&page=1&pageSize=10`,
  );

  const bucket = (label: string, to: string, q: { loading: boolean; error: unknown; data?: { items: CaseBucket[]; total: number } | null; refresh: () => void }) => (
    <Section
      title={label}
      hint={q.data ? formatCount(q.data.total, lang) : '—'}
      action={
        q.data && q.data.total > q.data.items.length ? (
          <Link
            to={to}
            className="text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
          >
            {t.viewAll} · {formatCount(q.data.total, lang)}
          </Link>
        ) : undefined
      }
    >
      {q.loading ? (
        <Skeleton lines={2} />
      ) : q.error ? (
        <ErrorBox error={q.error} onRetry={q.refresh} />
      ) : !q.data || q.data.items.length === 0 ? (
        <Empty>{t.queueEmpty}</Empty>
      ) : (
        <ul className="flex flex-col gap-2">
          {q.data.items.map((c) => <CaseLinkRow key={c.caseId} orgId={orgId} c={c} />)}
        </ul>
      )}
    </Section>
  );

  return (
    <div className="flex flex-col gap-4">
      <Section title={t.bottleneck} hint={t.bottleneckHint}>
        <dl className="grid grid-cols-2 gap-2 text-sm sm:grid-cols-4">
          {[
            { count: unassigned.data?.total, label: t.unassigned, to: `/org/${orgId}/queue?view=tasks&assignedTo=unassigned&taskStatus=Open` },
            { count: blocked.data?.total, label: t.taskBlocked, to: `/org/${orgId}/queue?view=tasks&taskStatus=Blocked` },
            { count: overdue.data?.total, label: t.overdue, to: `/org/${orgId}/queue?due=overdue` },
            { count: (reworkOpen.data?.total ?? 0) + (reworkProg.data?.total ?? 0), label: t.kindRework, to: `/org/${orgId}/production?tab=board&kind=Rework` },
          ].map((m) => (
            <div key={m.to} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-center shadow-[var(--shadow-1)] transition-[box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-safe:hover:-translate-y-0.5 hover:shadow-[var(--shadow-2)]">
              <dd className="tnum text-xl font-bold tabular-nums">{m.count === undefined ? '—' : formatCount(m.count, lang)}</dd>
              <dt className="mt-0.5 break-words text-xs leading-snug st-mute">
                <Link to={m.to} className="underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
                  {m.label}
                </Link>
              </dt>
            </div>
          ))}
        </dl>
      </Section>
      {bucket(t.overdue, `/org/${orgId}/queue?due=overdue`, overdue)}
      {bucket(t.dueToday, `/org/${orgId}/queue?due=today`, today)}
      {bucket(t.dueWeek, `/org/${orgId}/queue?due=week`, week)}
      <Section
        title={t.undated}
        hint={undated.data ? formatCount(undated.data.total, lang) : '—'}
        action={
          undated.data && undated.data.total > 0 ? (
            <Link
              to={`/org/${orgId}/queue?view=tasks&taskStatus=Open&taskUndated=1`}
              className="text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
            >
              {t.viewAll} · {formatCount(undated.data.total, lang)}
            </Link>
          ) : undefined
        }
      >
        <p className="mb-2 text-xs st-mute">{t.undatedHint}</p>
        {undated.loading ? (
          <Skeleton lines={2} />
        ) : undated.error ? (
          <ErrorBox error={undated.error} onRetry={undated.refresh} />
        ) : !undated.data || undated.data.items.length === 0 ? (
          <Empty>{t.noQueueTasks}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {undated.data.items.map((task) => (
              <TaskRow key={task.taskId} orgId={orgId} task={task} memberName={memberName} caseNumber={caseNumberOf(task.caseId)} />
            ))}
          </ul>
        )}
      </Section>
      <Section title={t.upcoming} hint={formatCount(upcoming.length, lang)}>
        {upcomingLoading ? (
          <Skeleton lines={2} />
        ) : upcomingError ? (
          <ErrorBox error={upcomingError} onRetry={() => { openDue.refresh(); progDue.refresh(); blockedDue.refresh(); }} />
        ) : upcoming.length === 0 ? (
          <Empty>{t.noQueueTasks}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {upcoming.map((task) => (
              <TaskRow key={task.taskId} orgId={orgId} task={task} memberName={memberName} caseNumber={caseNumberOf(task.caseId)} overdue={overdueIds.has(task.caseId)} />
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}

function WorkloadView({ orgId, roster, loading }: {
  orgId: string;
  roster: RosterMember[];
  loading: boolean;
}) {
  const { t, lang } = useLang();
  const [assignError, setAssignError] = useState<unknown>(null);
  // Aggregation window: the first 200 tasks across all statuses, grouped
  // client-side to the open states. Counts are labeled as what they are.
  const all = useApi<{ items: ProdTask[]; total: number }>(`/orgs/${orgId}/tasks?page=1&pageSize=200`);
  const unassignedOpen = useApi<{ items: ProdTask[]; total: number }>(
    `/orgs/${orgId}/tasks?status=Open&assignedTo=unassigned&page=1&pageSize=25`,
  );
  const open = (all.data?.items ?? []).filter((x) => OPEN_STATUSES.includes(x.status));
  const byMember = new Map<string, { open: number; prog: number; blocked: number }>();
  for (const x of open) {
    if (!x.assignedMembershipId) continue;
    const e = byMember.get(x.assignedMembershipId) ?? { open: 0, prog: 0, blocked: 0 };
    if (x.status === 'Open') e.open += 1;
    else if (x.status === 'InProgress') e.prog += 1;
    else e.blocked += 1;
    byMember.set(x.assignedMembershipId, e);
  }

  async function assign(taskId: string, membershipId: string) {
    setAssignError(null);
    try {
      await api(`/tasks/${taskId}/assign`, {
        method: 'POST',
        body: JSON.stringify({ membershipId }),
      });
      all.refresh();
      unassignedOpen.refresh();
    } catch (err) {
      setAssignError(err);
    }
  }

  if (loading) return <Skeleton lines={3} />;
  if (roster.length === 0) {
    return (
      <div className="flex flex-col gap-4">
        {assignError ? <ErrorBox error={assignError} /> : null}
        <Section title={t.workload} hint={t.workloadNote}>
          {all.error ? (
            <ErrorBox error={all.error} onRetry={all.refresh} />
          ) : all.loading ? (
            <Skeleton lines={3} />
          ) : (
            <Empty>{t.noQueueTasks}</Empty>
          )}
        </Section>
      </div>
    );
  }
  return (
    <div className="flex flex-col gap-4">
      {assignError ? <ErrorBox error={assignError} /> : null}
      <Section title={t.workload} hint={t.workloadNote}>
        {all.error ? (
          <ErrorBox error={all.error} onRetry={all.refresh} />
        ) : (
          <ul className="flex flex-col gap-2">
            {roster.map((m) => {
              const e = byMember.get(m.membershipId) ?? { open: 0, prog: 0, blocked: 0 };
              const total = e.open + e.prog + e.blocked;
              return (
                <li key={m.membershipId} className="flex min-h-[44px] flex-wrap items-center justify-between gap-x-2 gap-y-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
                  <Link
                    to={`/org/${orgId}/queue?view=tasks&assignedTo=${m.membershipId}`}
                    className="min-w-0 max-w-full break-words font-semibold hover:text-[var(--accent-ink)]"
                  >
                    {m.userName}
                  </Link>
                  <span className="tnum flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-xs st-mute">
                    <span className="whitespace-nowrap">{t.taskOpen}: {formatCount(e.open, lang)}</span>
                    <span className="whitespace-nowrap">{t.taskInProgress}: {formatCount(e.prog, lang)}</span>
                    <span className="whitespace-nowrap">{t.taskBlocked}: {formatCount(e.blocked, lang)}</span>
                    <Pill tone={total > 0 ? 'info' : 'mute'}>{formatCount(total, lang)}</Pill>
                  </span>
                </li>
              );
            })}
          </ul>
        )}
      </Section>
      <Section
        title={t.unassigned}
        hint={unassignedOpen.data ? formatCount(unassignedOpen.data.total, lang) : '—'}
        action={
          unassignedOpen.data && unassignedOpen.data.total > unassignedOpen.data.items.length ? (
            <Link
              to={`/org/${orgId}/queue?view=tasks&assignedTo=unassigned&taskStatus=Open`}
              className="text-xs font-semibold underline decoration-dotted underline-offset-4 hover:text-[var(--accent-ink)]"
            >
              {t.viewAll} · {formatCount(unassignedOpen.data.total, lang)}
            </Link>
          ) : undefined
        }
      >
        {unassignedOpen.loading ? (
          <Skeleton lines={2} />
        ) : unassignedOpen.error ? (
          <ErrorBox error={unassignedOpen.error} onRetry={unassignedOpen.refresh} />
        ) : !unassignedOpen.data || unassignedOpen.data.items.length === 0 ? (
          <Empty>{t.noQueueTasks}</Empty>
        ) : (
          <ul className="flex flex-col gap-2">
            {unassignedOpen.data.items.map((task) => (
              <li key={task.taskId} className="flex min-h-[44px] flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2.5 text-sm sm:flex-row sm:items-center sm:justify-between">
                <Link
                  to={`/org/${orgId}/cases/${task.caseId}#task-${task.taskId}`}
                  className="min-w-0 break-words font-semibold hover:text-[var(--accent-ink)]"
                >
                  {task.title}
                </Link>
                <Select
                  value=""
                  onChange={(e) => {
                    if (e.target.value) void assign(task.taskId, e.target.value);
                  }}
                  aria-label={`${t.taskReassign}: ${task.title}`}
                  className="min-h-[44px] !py-1 text-xs sm:!w-auto sm:max-w-[180px]"
                >
                  <option value="">{t.unassigned}</option>
                  {roster.map((m) => (
                    <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                  ))}
                </Select>
              </li>
            ))}
          </ul>
        )}
      </Section>
    </div>
  );
}
