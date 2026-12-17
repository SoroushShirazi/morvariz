// Work queue: open cases sliced by assignee and due-date window, straight from the server.
// Every filter is a backend query parameter (cases.read); counts come from the same response,
// never from the rendered rows. Rows link to the real case detail screen.

import { useEffect, useState } from 'react';
import type { ChangeEvent, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { CalendarDays, ChevronDown, Download, Inbox, MoreHorizontal, RotateCcw, Search, SlidersHorizontal, X } from 'lucide-react';
import { useLang } from '../i18n/lang';
import { formatDateOnly } from '../i18n/format';
import { BackArrow, Button, ConfirmDialog, Dialog, ErrorBox, Field, FwdArrow, PAGE_SIZES, Page, Pill, SecondaryButton, Section, SegmentedControl, Select, StatusText, parsePageSize } from '../components/ui';
import { Avatar } from '../components/ui/avatar';
import { Button as ConsoleButton } from '@/components/ui/button';
import { LearnLink } from '../components/LearnLink';
import { useApi } from '../components/useApi';
import { ColumnManager, QuickInspector } from '../components/dataWorkspaceUI';
import {
  WORKSPACE_LAYOUT_VERSION,
  readWorkspaceLayout,
  resetWorkspaceLayout,
  resolveColumns,
  writeWorkspaceLayout,
  type WorkspaceColumnDef,
} from '../components/dataWorkspace';
import { api } from '../api/client';
import { csvCell, downloadCsvFile } from '../utils/csv';
import { prefsUserSuffix } from '../theme/prefs';

interface QueueItem {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicName: string;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  assignedMembershipId?: string | null;
  lineCount: number;
}

type AssigneeFilter = string;
type DueFilter = '' | 'overdue' | 'today' | 'week';
type TaskStatusFilter = '' | 'Open' | 'InProgress' | 'Blocked' | 'Completed';
type TaskPriorityFilter = '' | 'Low' | 'Normal' | 'High' | 'Urgent';
type TaskSortFilter = '' | 'due' | 'priority' | 'created';

interface QueueTask {
  taskId: string;
  caseId: string;
  kind: string;
  title: string;
  status: string;
  priority: string;
  assignedMembershipId?: string | null;
  requiredSkillId?: string | null;
  dueDate?: string | null;
  statusNote?: string | null;
}

// M38: saved task-queue view (private per membership; shape mirrors the filters below).
interface TaskView {
  viewId: string;
  name: string;
  assignedTo: string;
  status: string;
  overdueOnly: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

type BulkAction = 'start' | 'block' | 'unblock' | 'complete' | 'cancel' | 'assign';

interface BulkResult {
  succeeded: { taskId: string; status: string }[];
  failed: { taskId: string; code: string; message: string }[];
}

// --- Modern console presentation helpers (local to this page) ---------------

/** Due date as a compact chip; tone comes from server-derived flags only —
 * never from client date math. */
function DueChip({ date, danger, label }: { date: string; danger?: boolean; label: string }) {
  const { lang } = useLang();
  return (
    <span
      className={`tnum inline-flex min-h-[1.5rem] items-center gap-1 rounded-[var(--r-pill)] border px-2 text-[0.6875rem] font-semibold ${
        danger
          ? 'border-[var(--err-soft)] bg-[var(--err-soft)] text-[var(--err)]'
          : 'border-[var(--border)] bg-[var(--bg)] text-[var(--ink-2)]'
      }`}
    >
      <CalendarDays aria-hidden className="size-3" />
      <span className="sr-only">{label}: </span>
      {formatDateOnly(date, lang)}
    </span>
  );
}

/** Pill-shaped filter select used by the console toolbar. The visible label is
 * the option text; aria-label keeps the control named. */
function PillSelect({ label, value, onChange, active, children }: {
  label: string;
  value: string;
  onChange: (event: ChangeEvent<HTMLSelectElement>) => void;
  active?: boolean;
  children: ReactNode;
}) {
  return (
    <span className="relative inline-flex min-w-0 max-w-full items-center">
      <select
        value={value}
        onChange={onChange}
        aria-label={label}
        className={`min-h-[44px] max-w-full cursor-pointer appearance-none truncate rounded-[var(--r-pill)] border ps-3 pe-7 text-xs font-semibold transition-colors focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] xl:min-h-0 xl:h-9 ${
          active
            ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
            : 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]'
        }`}
      >
        {children}
      </select>
      <ChevronDown aria-hidden className="pointer-events-none absolute end-2 size-3.5 opacity-70" />
    </span>
  );
}

/** Toggle pill (boolean filters) sharing the pill-select silhouette. */
function pillToggleClass(active: boolean): string {
  return `inline-flex min-h-[44px] max-w-full items-center gap-1.5 rounded-[var(--r-pill)] border px-3 py-1.5 text-start text-xs font-semibold leading-snug transition-colors focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] sm:py-0 xl:min-h-0 xl:h-9 ${
    active
      ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
      : 'border-[var(--border)] bg-[var(--surface-tint)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]'
  }`;
}

/** Local modern pager (call-site look; the shared Pager stays untouched). */
function QueuePager({ page, pages, size, prevLabel, nextLabel, sizeLabel, onPrev, onNext, onSize, extra }: {
  page: number;
  pages: number;
  size: number;
  prevLabel: string;
  nextLabel: string;
  sizeLabel: string;
  onPrev: () => void;
  onNext: () => void;
  onSize: (next: number) => void;
  extra?: ReactNode;
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-2 py-2 shadow-[var(--shadow-1)] sm:py-1.5">
      <ConsoleButton
        variant="secondary"
        size="sm"
        disabled={page <= 1}
        onClick={onPrev}
        aria-label={prevLabel}
        title={prevLabel}
        className="order-1 rounded-full !min-h-[44px] !min-w-[44px] !px-0 sm:order-none"
      >
        <BackArrow />
      </ConsoleButton>
      <div className="tnum order-2 flex min-w-0 flex-1 flex-wrap items-center justify-center gap-2 text-xs st-mute sm:order-none">
        <span className="rounded-full bg-[var(--surface-tint)] px-2.5 py-1 font-semibold text-[var(--ink)]">
          {page} / {pages}
        </span>
        <label className="flex items-center gap-1">
          <span className="sr-only">{sizeLabel}</span>
          <Select
            value={String(size)}
            onChange={(e) => onSize(Number(e.target.value))}
            aria-label={sizeLabel}
            className="!min-h-[44px] !w-auto !rounded-full !border-[var(--border)] !bg-[var(--bg)] !px-2.5 !py-1 text-xs xl:!min-h-[32px]"
          >
            {PAGE_SIZES.map((s) => (
              <option key={s} value={s}>{s}</option>
            ))}
          </Select>
        </label>
      </div>
      {extra ? (
        <div className="order-4 flex w-full justify-center sm:order-none sm:w-auto">{extra}</div>
      ) : null}
      <ConsoleButton
        variant="secondary"
        size="sm"
        disabled={page >= pages}
        onClick={onNext}
        aria-label={nextLabel}
        title={nextLabel}
        className="order-3 rounded-full !min-h-[44px] !min-w-[44px] !px-0 sm:order-none"
      >
        <FwdArrow />
      </ConsoleButton>
    </div>
  );
}

function QueueSkeleton({ label }: { label: string }) {
  return (
    <div className="flex flex-col gap-2" role="status" aria-live="polite" aria-label={label}>
      {[0, 1, 2, 3].map((i) => (
        <div
          key={i}
          className="flex items-center gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-3 shadow-[var(--shadow-1)]"
          style={{ opacity: 1 - i * 0.12 }}
        >
          <span className="h-9 w-9 shrink-0 animate-pulse rounded-full bg-[var(--bg-deep)]" />
          <span className="flex min-w-0 flex-1 flex-col gap-1.5">
            <span className="h-3 w-2/5 animate-pulse rounded-full bg-[var(--bg-deep)]" />
            <span className="h-2.5 w-3/5 animate-pulse rounded-full bg-[var(--bg-deep)]" />
          </span>
          <span className="h-6 w-16 animate-pulse rounded-full bg-[var(--bg-deep)]" />
        </div>
      ))}
    </div>
  );
}

function QueueEmpty({ title, hint, action }: { title: string; hint: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center gap-2 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface)] px-4 py-12 text-center">
      <span className="grid h-12 w-12 place-items-center rounded-full bg-[var(--surface-tint)] text-[var(--ink-2)]">
        <Inbox aria-hidden className="size-5" />
      </span>
      <p className="font-display text-sm font-bold">{title}</p>
      <p className="max-w-sm text-xs st-mute">{hint}</p>
      {action}
    </div>
  );
}

export function QueuePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const page = Math.max(1, Number(params.get('page') ?? 1) || 1);
  const [pageSize, setPageSize] = useState(() => parsePageSize(params.get('size')));
  const [view, setView] = useState<'cases' | 'tasks'>(() =>
    params.get('view') === 'tasks' ? 'tasks' : 'cases');

  const [assignee, setAssignee] = useState<AssigneeFilter>(() =>
    params.get('assignedTo') ?? '');
  const [due, setDue] = useState<DueFilter>(() => {
    const v = params.get('due');
    return v === 'overdue' || v === 'today' || v === 'week' ? v : '';
  });
  const [status, setStatus] = useState(() => params.get('status') ?? '');
  const [taskStatus, setTaskStatus] = useState<TaskStatusFilter>(() => {
    const v = params.get('taskStatus');
    return v === 'Open' || v === 'InProgress' || v === 'Blocked' || v === 'Completed' ? v : '';
  });
  const [taskOverdue, setTaskOverdue] = useState<'' | '1'>(() =>
    params.get('taskOverdue') === '1' ? '1' : '');
  // Batch78: undated-only queue (server undatedOnly predicate). Saved views
  // predate it, so applying a view resets it exactly like priority/sort.
  const [taskUndated, setTaskUndated] = useState<'' | '1'>(() =>
    params.get('taskUndated') === '1' ? '1' : '');
  const [taskPriority, setTaskPriority] = useState<TaskPriorityFilter>(() => {
    const v = params.get('taskPriority');
    return v === 'Low' || v === 'Normal' || v === 'High' || v === 'Urgent' ? v : '';
  });
  const [taskSort, setTaskSort] = useState<TaskSortFilter>(() => {
    const v = params.get('taskSort');
    return v === 'due' || v === 'priority' || v === 'created' ? v : '';
  });

  // Console search. Both tabs search the whole server-side queue: cases use the
  // existing `q` parameter, tasks use the tasks endpoint's own `q` filter (draft
  // + debounce, the URL stays the source of truth) — never the loaded page only.
  const [q, setQ] = useState(() => params.get('q') ?? '');
  const [qDraft, setQDraft] = useState(() => params.get('q') ?? '');
  const [taskQ, setTaskQ] = useState(() => (params.get('taskQ') ?? '').slice(0, 100));
  const [taskQDraft, setTaskQDraft] = useState(() => (params.get('taskQ') ?? '').slice(0, 100));

  // Back/forward sync: filter state initializes from the URL once, but
  // popstate/shared-link navigation swaps the URL without remounting. Mirror
  // the URL back into state so the controls never disagree with the address
  // bar (or with the query that actually ran). Typing never touches the URL —
  // only commits/navigation do — so in-progress drafts are never clobbered.
  useEffect(() => {
    setView(params.get('view') === 'tasks' ? 'tasks' : 'cases');
    setAssignee(params.get('assignedTo') ?? '');
    const d = params.get('due');
    setDue(d === 'overdue' || d === 'today' || d === 'week' ? d : '');
    setStatus(params.get('status') ?? '');
    const ts = params.get('taskStatus');
    setTaskStatus(ts === 'Open' || ts === 'InProgress' || ts === 'Blocked' || ts === 'Completed' ? ts : '');
    setTaskOverdue(params.get('taskOverdue') === '1' ? '1' : '');
    setTaskUndated(params.get('taskUndated') === '1' ? '1' : '');
    const tp = params.get('taskPriority');
    setTaskPriority(tp === 'Low' || tp === 'Normal' || tp === 'High' || tp === 'Urgent' ? tp : '');
    const tso = params.get('taskSort');
    setTaskSort(tso === 'due' || tso === 'priority' || tso === 'created' ? tso : '');
    setPageSize(parsePageSize(params.get('size')));
    setQ(params.get('q') ?? '');
    setQDraft(params.get('q') ?? '');
    setTaskQ((params.get('taskQ') ?? '').slice(0, 100));
    setTaskQDraft((params.get('taskQ') ?? '').slice(0, 100));
  }, [params]);

  // Debounced server search for the cases tab: 420ms after the last keystroke.
  useEffect(() => {
    if (view !== 'cases' || qDraft === q) return;
    const id = window.setTimeout(() => commitSearch(qDraft), 420);
    return () => window.clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [qDraft, q, view]);

  // Same debounce for the tasks tab; the query runs against every page.
  useEffect(() => {
    if (view !== 'tasks' || taskQDraft.trim() === taskQ) return;
    const id = window.setTimeout(() => commitTaskSearch(taskQDraft), 420);
    return () => window.clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [taskQDraft, taskQ, view]);

  // M38: saved views (server-persisted, private per member) + bulk selection.
  const views = useApi<TaskView[]>(`/orgs/${orgId}/task-views`);
  const [activeViewId, setActiveViewId] = useState('');
  const [saveOpen, setSaveOpen] = useState(false);
  const [viewName, setViewName] = useState('');
  const [viewBusy, setViewBusy] = useState(false);
  const [viewError, setViewError] = useState<unknown>(null);
  const [exportingTasks, setExportingTasks] = useState(false);
  const [exportTasksError, setExportTasksError] = useState<unknown>(null);

  // MP07 default task view: per-account local preference storing a viewId.
  // Applied once when views load and the URL carries no task filter keys —
  // an explicit/shared URL always wins. Deleting the default view clears it.
  function defaultViewKey(): string | null {
    const sub = prefsUserSuffix();
    return sub ? `dl.taskview:default:${sub}` : null;
  }
  const [defaultViewId, setDefaultViewId] = useState<string>(() => {
    try {
      const k = defaultViewKey();
      return k ? localStorage.getItem(k) ?? '' : '';
    } catch {
      return '';
    }
  });
  useEffect(() => {
    if (!views.data || views.data.length === 0) return;
    const params = new URLSearchParams(window.location.search);
    const pristine = ['assignedTo', 'taskStatus', 'taskOverdue', 'taskUndated', 'taskPriority', 'taskSort']
      .every((k) => !params.get(k));
    if (!pristine) return;
    const key = defaultViewKey();
    let id = '';
    try {
      id = key ? localStorage.getItem(key) ?? '' : '';
    } catch {
      id = '';
    }
    if (id && views.data.some((v) => v.viewId === id)) {
      const found = views.data.find((v) => v.viewId === id)!;
      setActiveViewId(id);
      applyView(found);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [views.data]);

  // Batch78: bounded task export — preserves the active task filters,
  // hard-capped at 200 rows (disclosed via hint); same guarded CSV builder
  // as every other export. MP07: localized headers, display names instead of
  // internal IDs (no membership/case GUIDs leave the workspace).
  async function exportTasks() {
    setExportingTasks(true);
    setExportTasksError(null);
    try {
      const data = await api<{ items: QueueTask[] }>(`${taskQuery.replace(`page=${page}&pageSize=${pageSize}`, 'page=1&pageSize=200')}`);
      downloadCsvFile('tasks.csv',
        [t.taskTitle, t.status, t.priority, t.assignee, t.dueDate],
        data.items.map((x) => [x.title, x.status, x.priority ?? '', memberName(x.assignedMembershipId), x.dueDate ?? '']),
      );
    } catch (err) {
      setExportTasksError(err);
    } finally {
      setExportingTasks(false);
    }
  }
  const [deleteTarget, setDeleteTarget] = useState<TaskView | null>(null);
  const [selected, setSelected] = useState<string[]>([]);
  const [bulkAction, setBulkAction] = useState<BulkAction>('start');
  const [bulkMember, setBulkMember] = useState('');
  const [bulkNote, setBulkNote] = useState('');
  const [bulkBusy, setBulkBusy] = useState(false);
  const [bulkError, setBulkError] = useState<unknown>(null);
  const [bulkResult, setBulkResult] = useState<BulkResult | null>(null);
  // Destructive bulk guard: cancelling ends work items, so it always passes
  // through an explicit confirmation first (other actions apply directly).
  const [bulkConfirm, setBulkConfirm] = useState(false);
  const roster = useApi<RosterMember[]>(`/orgs/${orgId}/members`);

  // MP07 tasks workspace: stable column registry (ids never localized),
  // user-scoped persistence, quick inspection preserving query context.
  const TASK_COLUMNS: WorkspaceColumnDef[] = [
    { id: 'identity', labelKey: 'taskTitle', mandatory: true },
    { id: 'meta', labelKey: 'assignee', defaultVisible: true },
    { id: 'status', labelKey: 'status', defaultVisible: true },
  ];
  const [taskColsTick, setTaskColsTick] = useState(0);
  void taskColsTick;
  const taskCols = resolveColumns(TASK_COLUMNS, readWorkspaceLayout('queue-tasks', TASK_COLUMNS));
  const [taskColsOpen, setTaskColsOpen] = useState(false);
  const [inspectTaskId, setInspectTaskId] = useState<string | null>(null);

  // MP07 queue cases-tab export: same filtered server query, paged through
  // with a disclosed cap (mirrors the tasks export + finance ledger pattern).
  // Localized headers, display names only (no internal IDs leave the browser).
  const [exportingCases, setExportingCases] = useState(false);
  const [exportCasesError, setExportCasesError] = useState<unknown>(null);
  async function exportQueueCases() {
    setExportingCases(true);
    setExportCasesError(null);
    try {
      const base = `/orgs/${orgId}/cases?includeClosed=false&sort=due` +
        (q ? `&q=${encodeURIComponent(q)}` : '') +
        (assignee ? `&assignedTo=${assignee}` : '') +
        (due ? `&due=${due}` : '') +
        (status ? `&status=${status}` : '');
      const header = [t.caseNumber, t.patientRef, t.status, t.priority, t.clinic, t.assignee, t.dueDate];
      const rows: (string | number)[][] = [];
      const SIZE = 200;
      const PAGES = 5;
      let truncated = false;
      for (let p = 1; p <= PAGES; p++) {
        const res = await api<{ items: QueueItem[]; total: number }>(`${base}&page=${p}&pageSize=${SIZE}`);
        for (const r of res.items) {
          rows.push([
            csvCell(r.caseNumber), csvCell(r.patientRef), csvCell(r.status), csvCell(r.priority ?? ''),
            csvCell(r.clinicName), csvCell(memberName(r.assignedMembershipId)), csvCell(r.dueDate ?? ''),
          ]);
        }
        if (res.items.length < SIZE) break;
        if (p === PAGES) truncated = true;
      }
      if (truncated) rows.push([t.exportCappedNote]);
      downloadCsvFile('queue-cases.csv', header, rows);
    } catch (e) {
      setExportCasesError(e);
    } finally {
      setExportingCases(false);
    }
  }

  const query =
    `/orgs/${orgId}/cases?includeClosed=false&sort=due&page=${page}&pageSize=${pageSize}` +
    (q ? `&q=${encodeURIComponent(q)}` : '') +
    (assignee ? `&assignedTo=${assignee}` : '') +
    (due ? `&due=${due}` : '') +
    (status ? `&status=${status}` : '');
  const queue = useApi<{ items: QueueItem[]; total: number }>(query);
  // Overdue pills reuse the G05 detector output (E-510-17), mirroring the Cases
  // list: the server rule is the single source of truth — no client date math.
  interface DetectorItem { caseId?: string | null }
  interface DetectorGroup { kind: string; items: DetectorItem[] }
  const exceptions = useApi<DetectorGroup[]>(`/orgs/${orgId}/exceptions`);
  const overdueIds = new Set(
    (exceptions.data ?? [])
      .filter((g) => g.kind === 'overdue-cases')
      .flatMap((g) => g.items.map((i) => i.caseId))
      .filter((id): id is string => !!id),
  );
  const taskQuery =
    `/orgs/${orgId}/tasks?page=${page}&pageSize=${pageSize}` +
    (assignee ? `&assignedTo=${assignee}` : '') +
    (taskStatus ? `&status=${taskStatus}` : '') +
    (taskOverdue ? '&overdueOnly=true' : '') +
    (taskUndated ? '&undatedOnly=true' : '') +
    (taskPriority ? `&priority=${taskPriority}` : '') +
    (taskSort ? `&sort=${taskSort}` : '') +
    (taskQ ? `&q=${encodeURIComponent(taskQ)}` : '');
  const taskQueue = useApi<{ items: QueueTask[]; total: number }>(taskQuery);
  const queuePages = Math.max(1, Math.ceil((queue.data?.total ?? 0) / pageSize));
  const taskPages = Math.max(1, Math.ceil((taskQueue.data?.total ?? 0) / pageSize));

  const setFilter = (patch: { assignee?: AssigneeFilter; due?: DueFilter; status?: string }) => {
    const next = {
      assignee: patch.assignee !== undefined ? patch.assignee : assignee,
      due: patch.due !== undefined ? patch.due : due,
      status: patch.status !== undefined ? patch.status : status,
    };
    if (patch.assignee !== undefined) setAssignee(patch.assignee);
    if (patch.due !== undefined) setDue(patch.due);
    if (patch.status !== undefined) setStatus(patch.status);
    writeParams({ ...next, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view, size: pageSize });
  };

  /** Write full filter state to the URL so deep links survive refresh/share (UX-04).
   * Both tabs' filters are always persisted: switching cases<->tasks never
   * discards the other view's context, each tab simply reads its own keys. */
  function writeParams(state: {
    assignee: AssigneeFilter;
    due: DueFilter;
    status: string;
    taskStatus: TaskStatusFilter;
    taskOverdue: '' | '1';
    taskUndated: '' | '1';
    taskPriority: TaskPriorityFilter;
    taskSort: TaskSortFilter;
    view: 'cases' | 'tasks';
    page?: number;
    size?: number;
    q?: string;
    taskQ?: string;
  }) {
    const next = new URLSearchParams();
    if (state.view === 'tasks') next.set('view', 'tasks');
    const nextQ = state.q ?? q;
    if (nextQ) next.set('q', nextQ);
    const nextTaskQ = state.taskQ ?? taskQ;
    if (nextTaskQ) next.set('taskQ', nextTaskQ);
    if (state.assignee) next.set('assignedTo', state.assignee);
    if (state.due) next.set('due', state.due);
    if (state.status) next.set('status', state.status);
    if (state.taskStatus) next.set('taskStatus', state.taskStatus);
    if (state.taskOverdue) next.set('taskOverdue', '1');
    if (state.taskUndated) next.set('taskUndated', '1');
    if (state.taskPriority) next.set('taskPriority', state.taskPriority);
    if (state.taskSort) next.set('taskSort', state.taskSort);
    const nextPage = state.page ?? 1;
    if (nextPage > 1) next.set('page', String(nextPage));
    const nextSize = state.size ?? 25;
    if (nextSize !== 25) next.set('size', String(nextSize));
    setParams(next);
  }

  function gotoPage(nextPage: number) {
    writeParams({ assignee, due, status, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view, page: nextPage, size: pageSize });
  }

  function gotoSize(next: number) {
    setPageSize(next);
    writeParams({ assignee, due, status, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view, size: next });
  }

  /** Commit the cases search to the URL (server `q`). Trims/limits to the
   * server's 100-char validation bound so a long paste cannot 400. */
  function commitSearch(nextQ: string) {
    const clean = nextQ.slice(0, 100);
    setQ(clean);
    setQDraft(clean);
    writeParams({ assignee, due, status, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view, size: pageSize, q: clean });
  }

  /** Commit the tasks search (server `q`, same 100-char bound): the filter is
   * applied before paging, so a match on any page is found. */
  function commitTaskSearch(nextQ: string) {
    const clean = nextQ.trim().slice(0, 100);
    setTaskQ(clean);
    setTaskQDraft(clean);
    writeParams({ assignee, due, status, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view, size: pageSize, taskQ: clean });
  }

  /** One "clear" affordance for the whole console: every URL-backed filter and
   * both server searches reset together. */
  function resetQueueFilters() {
    setAssignee('');
    setDue('');
    setStatus('');
    setQ('');
    setQDraft('');
    setTaskStatus('');
    setTaskOverdue('');
    setTaskUndated('');
    setTaskPriority('');
    setTaskSort('');
    setTaskQ('');
    setTaskQDraft('');
    setActiveViewId('');
    writeParams({ assignee: '', due: '', status: '', taskStatus: '', taskOverdue: '', taskUndated: '', taskPriority: '', taskSort: '', view, size: pageSize, q: '', taskQ: '' });
  }

  const hasFilters = view === 'cases'
    ? Boolean(assignee || due || status || q.trim())
    : Boolean(assignee || taskStatus || taskOverdue || taskUndated || taskPriority || taskSort || taskQ.trim());

  // Selection never survives a new server query: ids from another filter/page
  // would silently act on the wrong rows.
  useEffect(() => {
    setSelected([]);
    setBulkResult(null);
  }, [taskQuery]);

  function applyFilters(a: AssigneeFilter, s: TaskStatusFilter, o: '' | '1') {
    setAssignee(a);
    setTaskStatus(s);
    setTaskOverdue(o);
    // Saved views predate priority/sort/undated and text search: applying one
    // resets them so the stored filter set is exactly what runs.
    setTaskPriority('');
    setTaskSort('');
    setTaskUndated('');
    setQ('');
    setQDraft('');
    writeParams({ assignee: a, due, status, taskStatus: s, taskOverdue: o, taskUndated: '', taskPriority: '', taskSort: '', view, size: pageSize, q: '' });
  }

  function applyView(v: TaskView) {
    setActiveViewId(v.viewId);
    // Saved views store the raw assignedTo value (me/unassigned/'' or a
    // membership id from workload deep links); preserve it verbatim so
    // applying a view runs exactly the stored filter set.
    const a: AssigneeFilter = v.assignedTo ?? '';
    const s: TaskStatusFilter =
      v.status === 'Open' || v.status === 'InProgress' || v.status === 'Blocked' || v.status === 'Completed'
        ? v.status : '';
    applyFilters(a, s, v.overdueOnly ? '1' : '');
  }

  async function saveView() {
    const name = viewName.trim();
    if (!name || viewBusy) return;
    setViewBusy(true);
    setViewError(null);
    try {
      await api(`/orgs/${orgId}/task-views`, {
        method: 'POST',
        body: JSON.stringify({
          name, assignedTo: assignee, status: taskStatus, overdueOnly: taskOverdue === '1',
        }),
      });
      setSaveOpen(false);
      setViewName('');
      views.refresh();
    } catch (err) {
      setViewError(err);
    } finally {
      setViewBusy(false);
    }
  }

  async function deleteView(v: TaskView) {
    setViewBusy(true);
    setViewError(null);
    try {
      await api(`/orgs/${orgId}/task-views/${v.viewId}`, { method: 'DELETE' });
      if (activeViewId === v.viewId) setActiveViewId('');
      if (defaultViewId === v.viewId) {
        const key = defaultViewKey();
        try {
          if (key) localStorage.removeItem(key);
        } catch {
          /* ignore */
        }
        setDefaultViewId('');
      }
      setDeleteTarget(null);
      views.refresh();
    } catch (err) {
      setViewError(err);
    } finally {
      setViewBusy(false);
    }
  }

  function toggleSelect(taskId: string) {
    setSelected((prev) => (prev.includes(taskId) ? prev.filter((id) => id !== taskId) : [...prev, taskId]));
  }

  // Eligibility preview mirrors the server's own transition guards, including
  // the ones that made the old preview wrong: completion never applies to a
  // Blocked task (resume first), start needs an Open task with an assignee, and
  // assignee/state rules are per action. Ineligible rows are excluded from the
  // request instead of being sent to fail, and each one gets a stated reason.
  function ineligibleReason(task: QueueTask): string | null {
    switch (bulkAction) {
      case 'start':
        if (task.status !== 'Open') return t.bulkReasonState;
        return task.assignedMembershipId ? null : t.bulkReasonUnassigned;
      case 'block':
        return task.status === 'Open' || task.status === 'InProgress' ? null : t.bulkReasonState;
      case 'unblock':
        return task.status === 'Blocked' ? null : t.bulkReasonState;
      case 'complete':
        if (task.status === 'Blocked') return t.bulkReasonBlocked;
        return task.status === 'Open' || task.status === 'InProgress' ? null : t.bulkReasonState;
      case 'cancel':
        return task.status === 'Open' || task.status === 'Blocked' ? null : t.bulkReasonState;
      case 'assign':
        // The skill gate is per assignee and enforced server-side; any loaded
        // row may be reassigned.
        return null;
    }
  }

  const bulkKnown = new Map((taskQueue.data?.items ?? []).map((row) => [row.taskId, row]));
  const bulkIneligible = selected
    .map((id) => {
      const row = bulkKnown.get(id);
      if (!row) return { id, title: id.slice(0, 8), reason: t.bulkReasonState };
      const reason = ineligibleReason(row);
      return reason ? { id, title: row.title, reason } : null;
    })
    .filter((x): x is { id: string; title: string; reason: string } => x !== null);
  const bulkEligibleIds = selected.filter((id) => !bulkIneligible.some((x) => x.id === id));
  const bulkEligible = bulkEligibleIds.length;

  async function applyBulk() {
    if (bulkEligibleIds.length === 0 || bulkBusy) return;
    setBulkBusy(true);
    setBulkError(null);
    setBulkResult(null);
    try {
      const result = await api<BulkResult>('/tasks/bulk', {
        method: 'POST',
        body: JSON.stringify({
          taskIds: bulkEligibleIds,
          action: bulkAction,
          membershipId: bulkAction === 'assign' ? bulkMember || null : null,
          note: bulkAction === 'block' || bulkAction === 'complete' ? bulkNote : null,
        }),
      });
      setBulkResult(result);
      setSelected([]);
      setBulkNote('');
      taskQueue.refresh();
    } catch (err) {
      setBulkError(err);
    } finally {
      setBulkBusy(false);
    }
  }

  const priorityLabel = (p?: string | null) =>
    p === 'Low' ? t.prioLow : p === 'High' ? t.prioHigh : p === 'Urgent' ? t.prioUrgent : t.prioNormal;
  const priorityTone = (p?: string | null): 'err' | 'warn' | 'mute' =>
    p === 'Urgent' ? 'err' : p === 'High' ? 'warn' : 'mute';
  // Phase 37: rows name the responsible technician (roster-gated; without
  // users.read the server 403s and rows fall back to Assigned/Unassigned —
  // the server still enforces every action).
  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? (id ? t.assigned : t.unassigned);
  const memberOf = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName ?? null;

  // Per-row outcome reasons: the server returns a stable problem code per row;
  // render localized copy and the task title, never the raw code or its English
  // detail. 'validation' covers guard refusals (required skill, checklist, …).
  function bulkFailureReason(code: string): string {
    switch (code) {
      case 'conflict': return t.bulkFailConflict;
      case 'validation': return t.bulkFailValidation;
      case 'forbidden': return t.errForbidden;
      case 'not-found': return t.errNotFound;
      case 'unexpected': return t.errUnexpected;
      default: return t.errUnknown;
    }
  }

  // Tasks tab: the server already applied the search filter over the whole
  // queue, so every loaded row is a match.
  const taskItems = taskQueue.data?.items ?? [];
  const visibleTasks = taskItems;
  const taskSearching = taskQ.trim().length > 0;

  // Accent rails are presentation only. Overdue comes from the server detector;
  // blocked/completed are explicit server statuses.
  const caseAccent = (c: QueueItem) =>
    overdueIds.has(c.caseId)
      ? 'bg-[var(--err)]'
      : c.priority === 'Rush'
        ? 'bg-[var(--warn)]'
        : c.status === 'Accepted'
          ? 'bg-[var(--ok)]'
          : 'bg-[var(--accent)]';
  const taskAccent = (task: QueueTask) =>
    overdueIds.has(task.caseId) || task.status === 'Blocked'
      ? 'bg-[var(--err)]'
      : task.status === 'Completed'
        ? 'bg-[var(--ok)]'
        : task.status === 'InProgress'
          ? 'bg-[var(--info)]'
          : 'bg-[var(--accent)]';

  const searchValue = view === 'cases' ? qDraft : taskQDraft;
  const setSearchValue = (next: string) => {
    if (view === 'cases') setQDraft(next);
    else setTaskQDraft(next);
  };
  const clearSearch = () => {
    if (view === 'cases') {
      setQDraft('');
      commitSearch('');
    } else {
      setTaskQDraft('');
      commitTaskSearch('');
    }
  };

  return (
    <Page
      title={t.queue}
      eyebrow={t.navGroupCases}
      description={t.queueHint}
      actions={<LearnLink orgId={orgId ?? ''} journey="production" />}
    >
      <div className="flex flex-col gap-4">
        {/* Operations toolbar: view switcher, search and pill filters in one
            compact surface; the filter row follows the active tab. */}
        <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
          <div className="flex flex-wrap items-center gap-2">
            <SegmentedControl
              label={t.queue}
              value={view}
              onChange={(v) => {
                setView(v);
                writeParams({ assignee, due, status, taskStatus, taskOverdue, taskUndated, taskPriority, taskSort, view: v, size: pageSize });
              }}
              options={[
                { value: 'cases', label: t.queueCasesTab },
                { value: 'tasks', label: t.queueTasksTab },
              ]}
            />
            <form
              role="search"
              className="relative min-w-0 basis-full sm:min-w-[12rem] sm:flex-1"
              onSubmit={(e) => {
                e.preventDefault();
                if (view === 'cases') commitSearch(qDraft);
                else commitTaskSearch(taskQDraft);
              }}
            >
              <Search aria-hidden className="pointer-events-none absolute start-3 top-1/2 size-4 -translate-y-1/2 st-faint" />
              <input
                value={searchValue}
                onChange={(e) => setSearchValue(e.target.value)}
                placeholder={`${t.search}…`}
                aria-label={t.search}
                maxLength={100}
                className="h-11 w-full rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--bg)] ps-9 pe-11 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] placeholder:text-[var(--ink-3)] focus:border-[var(--accent)] focus:outline-none focus:ring-2 focus:ring-[var(--accent-soft)] xl:h-10 sm:pe-9"
              />
              {searchValue ? (
                <button
                  type="button"
                  onClick={clearSearch}
                  aria-label={t.clearFilters}
                  className="absolute end-0.5 top-1/2 grid h-10 w-10 -translate-y-1/2 place-items-center rounded-full st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] sm:end-1 xl:h-8 xl:w-8"
                >
                  <X aria-hidden className="size-4" />
                </button>
              ) : null}
            </form>
            {hasFilters ? (
              <ConsoleButton variant="ghost" size="sm" onClick={resetQueueFilters} className="rounded-full">
                <RotateCcw aria-hidden />
                {t.clearFilters}
              </ConsoleButton>
            ) : null}
          </div>

          <div className="mt-2.5 flex flex-wrap items-center gap-2">
            {view === 'cases' ? (
              <>
                <PillSelect
                  label={t.assignee}
                  value={assignee}
                  active={!!assignee}
                  onChange={(e) => setFilter({ assignee: e.target.value as AssigneeFilter })}
                >
                  <option value="">{t.assignee}: {t.anyone}</option>
                  <option value="me">{t.assignedToMe}</option>
                  <option value="unassigned">{t.unassigned}</option>
                  {assignee && assignee !== 'me' && assignee !== 'unassigned' ? (
                    <option value={assignee}>{memberName(assignee)}</option>
                  ) : null}
                </PillSelect>
                <PillSelect
                  label={t.dueDate}
                  value={due}
                  active={!!due}
                  onChange={(e) => setFilter({ due: e.target.value as DueFilter })}
                >
                  <option value="">{t.dueDate}: {t.anyTime}</option>
                  <option value="overdue">{t.overdue}</option>
                  <option value="today">{t.dueToday}</option>
                  <option value="week">{t.dueWeek}</option>
                </PillSelect>
                <PillSelect
                  label={t.status}
                  value={status}
                  active={!!status}
                  onChange={(e) => setFilter({ status: e.target.value })}
                >
                  <option value="">{t.status}: {t.allStatuses}</option>
                  {['Draft', 'Submitted', 'Accepted'].map((s) => (
                    <option key={s} value={s}><StatusText code={s} /></option>
                  ))}
                </PillSelect>
                <span className="tnum ms-auto shrink-0 whitespace-nowrap rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs font-semibold text-[var(--ink-2)]">
                  {queue.data?.total ?? '—'}
                </span>
              </>
            ) : (
              <>
                <PillSelect
                  label={t.assignee}
                  value={assignee}
                  active={!!assignee}
                  onChange={(e) => {
                    const next = e.target.value as AssigneeFilter;
                    setAssignee(next);
                    writeParams({ assignee: next, due, status, taskStatus, taskPriority, taskSort, taskOverdue, taskUndated, view, size: pageSize });
                  }}
                >
                  <option value="">{t.assignee}: {t.anyone}</option>
                  <option value="me">{t.assignedToMe}</option>
                  <option value="unassigned">{t.unassigned}</option>
                  {assignee && assignee !== 'me' && assignee !== 'unassigned' ? (
                    <option value={assignee}>{memberName(assignee)}</option>
                  ) : null}
                </PillSelect>
                <PillSelect
                  label={t.status}
                  value={taskStatus}
                  active={!!taskStatus}
                  onChange={(e) => {
                    const next = e.target.value as TaskStatusFilter;
                    setTaskStatus(next);
                    writeParams({ assignee, due, status, taskStatus: next, taskPriority, taskSort, taskOverdue, taskUndated, view, size: pageSize });
                  }}
                >
                  <option value="">{t.status}: {t.allStatuses}</option>
                  <option value="Open">{t.taskOpen}</option>
                  <option value="InProgress">{t.taskInProgress}</option>
                  <option value="Blocked">{t.taskBlocked}</option>
                  <option value="Completed">{t.taskCompleted}</option>
                </PillSelect>
                <button
                  type="button"
                  aria-pressed={taskOverdue === '1'}
                  onClick={() => {
                    const next = (taskOverdue === '1' ? '' : '1') as '' | '1';
                    setTaskOverdue(next);
                    writeParams({ assignee, due, status, taskStatus, taskPriority, taskSort, taskOverdue: next, taskUndated, view, size: pageSize });
                  }}
                  className={pillToggleClass(taskOverdue === '1')}
                >
                  {t.overdue}
                </button>
                <button
                  type="button"
                  aria-pressed={taskUndated === '1'}
                  onClick={() => {
                    const next = (taskUndated === '1' ? '' : '1') as '' | '1';
                    setTaskUndated(next);
                    writeParams({ assignee, due, status, taskStatus, taskPriority, taskSort, taskOverdue, taskUndated: next, view, size: pageSize });
                  }}
                  className={pillToggleClass(taskUndated === '1')}
                >
                  {t.undated}
                </button>
                <PillSelect
                  label={t.priority}
                  value={taskPriority}
                  active={!!taskPriority}
                  onChange={(e) => {
                    const next = e.target.value as TaskPriorityFilter;
                    setTaskPriority(next);
                    writeParams({ assignee, due, status, taskStatus, taskPriority: next, taskSort, taskOverdue, taskUndated, view, size: pageSize });
                  }}
                >
                  <option value="">{t.priority}: {t.all}</option>
                  <option value="Urgent">{t.prioUrgent}</option>
                  <option value="High">{t.prioHigh}</option>
                  <option value="Normal">{t.prioNormal}</option>
                  <option value="Low">{t.prioLow}</option>
                </PillSelect>
                <PillSelect
                  label={t.sortBy}
                  value={taskSort}
                  active={!!taskSort}
                  onChange={(e) => {
                    const next = e.target.value as TaskSortFilter;
                    setTaskSort(next);
                    writeParams({ assignee, due, status, taskStatus, taskPriority, taskSort: next, taskOverdue, taskUndated, view, size: pageSize });
                  }}
                >
                  <option value="">{t.sortBy}: {t.newest}</option>
                  <option value="priority">{t.sortPriority}</option>
                  <option value="due">{t.sortDue}</option>
                  <option value="created">{t.sortCreated}</option>
                </PillSelect>
                <span className="tnum ms-auto shrink-0 whitespace-nowrap rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2.5 py-1 text-xs font-semibold text-[var(--ink-2)]">
                  {taskQueue.data?.total ?? '—'}
                </span>
              </>
            )}
          </div>
        </div>

        {view === 'cases' ? (
        <div className="flex flex-col gap-4">

        {queue.loading && !queue.data ? (
          <QueueSkeleton label={t.loading} />
        ) : queue.error && !queue.data ? (
          <ErrorBox error={queue.error} onRetry={queue.refresh} />
        ) : !queue.data || queue.data.items.length === 0 ? (
          <>
            {queue.error ? <div className="mb-2"><ErrorBox error={queue.error} onRetry={queue.refresh} /></div> : null}
            <QueueEmpty
              title={hasFilters ? t.noResults : t.empty}
              hint={t.queueEmpty}
              action={hasFilters ? (
                <ConsoleButton variant="secondary" size="sm" className="mt-1 rounded-full" onClick={resetQueueFilters}>
                  <RotateCcw aria-hidden />
                  {t.clearFilters}
                </ConsoleButton>
              ) : null}
            />
          </>
        ) : (
          <>
            {queue.error ? <div className="mb-2"><ErrorBox error={queue.error} onRetry={queue.refresh} /></div> : null}
            {queue.loading ? <p role="status" className="text-xs st-mute">{t.loading}</p> : null}
            <ul className="flex flex-col gap-2" aria-busy={queue.loading}>
              {queue.data.items.map((c) => (
                <li key={c.caseId}>
                  <Link
                    to={`/org/${orgId}/cases/${c.caseId}`}
                    className="group relative flex min-h-[64px] min-w-0 flex-col gap-2 overflow-hidden rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-2.5 text-sm shadow-[var(--shadow-1)] transition-[border-color,box-shadow] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)] sm:flex-row sm:items-center sm:gap-3"
                  >
                    <span aria-hidden className={`absolute inset-y-0 start-0 w-[3px] ${caseAccent(c)}`} />
                    <span className="flex min-w-0 items-start gap-3 sm:items-center">
                      <Avatar name={memberOf(c.assignedMembershipId)} size="md" />
                      <span className="flex min-w-0 flex-1 flex-col gap-1">
                        <span className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
                          <span className="tnum break-words font-semibold" title={`${c.caseNumber} · ${c.patientRef}`}>
                            {c.caseNumber}
                          </span>
                          <span className="break-words text-xs st-faint">{c.patientRef}</span>
                          {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                        </span>
                        <span className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-xs st-faint">
                          <span className="break-words">{c.clinicName}</span>
                          <span aria-hidden>·</span>
                          <span className="tnum">{c.lineCount} {t.caseLines}</span>
                          <span aria-hidden>·</span>
                          <span className="break-words">{memberName(c.assignedMembershipId)}</span>
                        </span>
                      </span>
                    </span>
                    <span className="flex flex-wrap items-center gap-1.5 sm:shrink-0 sm:flex-col sm:items-end sm:gap-1.5">
                      <span className="flex flex-wrap items-center gap-1.5">
                        {overdueIds.has(c.caseId) ? <Pill tone="err">{t.overdue}</Pill> : null}
                        <Pill tone={c.status === 'Accepted' ? 'ok' : 'mute'}><StatusText code={c.status} /></Pill>
                      </span>
                      <span className="flex items-center gap-1.5">
                        {c.dueDate ? (
                          <DueChip date={c.dueDate} danger={overdueIds.has(c.caseId)} label={t.dueDate} />
                        ) : null}
                        <FwdArrow className="text-xs st-faint" />
                      </span>
                    </span>
                  </Link>
                </li>
              ))}
            </ul>
            {exportCasesError ? <div className="mt-2"><ErrorBox error={exportCasesError} /></div> : null}
            <QueuePager
              page={page}
              pages={queuePages}
              size={pageSize}
              prevLabel={t.prevPage}
              nextLabel={t.nextPage}
              sizeLabel={t.pageSize}
              onPrev={() => gotoPage(page - 1)}
              onNext={() => gotoPage(page + 1)}
              onSize={gotoSize}
              extra={
                <ConsoleButton
                  variant="secondary"
                  size="sm"
                  className="rounded-full"
                  disabled={exportingCases || !queue.data || queue.data.items.length === 0}
                  onClick={() => void exportQueueCases()}
                  title={t.exportCappedNote}
                >
                  <Download aria-hidden />
                  {exportingCases ? t.loading : t.exportCsv}
                </ConsoleButton>
              }
            />
          </>
        )}
        </div>
      ) : null}

      {view === 'tasks' ? (
      <div className="flex flex-col gap-4">
        <Section title={t.savedViews} hint={`${views.data?.length ?? '—'}`}>
          {views.loading ? (
            <div className="h-9 animate-pulse rounded-[var(--r-sm)] bg-[var(--bg-deep)]" role="status" aria-label={t.loading} />
          ) : views.error ? (
            <ErrorBox error={views.error} onRetry={views.refresh} />
          ) : (
            <div className="flex flex-col gap-2.5">
              <div className="flex flex-wrap items-center gap-2">
                <label className="min-w-0 basis-full sm:flex-1 sm:basis-auto">
                  <span className="sr-only">{t.savedViews}</span>
                  <Select
                    value={activeViewId}
                    onChange={(e) => {
                      const v = views.data?.find((row) => row.viewId === e.target.value);
                      if (v) applyView(v);
                      else setActiveViewId('');
                    }}
                  >
                    <option value="">{t.noSavedViews}</option>
                    {(views.data ?? []).map((v) => (
                      <option key={v.viewId} value={v.viewId}>{v.name}</option>
                    ))}
                  </Select>
                </label>
                <SecondaryButton type="button" onClick={() => { setViewName(''); setViewError(null); setSaveOpen(true); }}>
                  {t.saveCurrentView}
                </SecondaryButton>
                {activeViewId ? (
                  <>
                    <SecondaryButton
                      type="button"
                      disabled={viewBusy}
                      onClick={() => {
                        const v = views.data?.find((row) => row.viewId === activeViewId);
                        if (v) setDeleteTarget(v);
                      }}
                    >
                      {t.deleteView}
                    </SecondaryButton>
                    <SecondaryButton
                      type="button"
                      aria-pressed={defaultViewId === activeViewId}
                      onClick={() => {
                        const next = defaultViewId === activeViewId ? '' : activeViewId;
                        const key = defaultViewKey();
                        try {
                          if (key) {
                            if (next) localStorage.setItem(key, next);
                            else localStorage.removeItem(key);
                          }
                        } catch {
                          /* private mode: default simply doesn't persist */
                        }
                        setDefaultViewId(next);
                      }}
                    >
                      {defaultViewId === activeViewId ? t.wsIsDefault : t.wsSetDefault}
                    </SecondaryButton>
                  </>
                ) : null}
              </div>
              {viewError ? <ErrorBox error={viewError} /> : null}
            </div>
          )}
        </Section>

        {taskQueue.loading && !taskQueue.data ? (
          <QueueSkeleton label={t.loading} />
        ) : taskQueue.error && !taskQueue.data ? (
          <ErrorBox error={taskQueue.error} onRetry={taskQueue.refresh} />
        ) : !taskQueue.data || taskQueue.data.items.length === 0 ? (
          <>
            {taskQueue.error ? <div className="mb-2"><ErrorBox error={taskQueue.error} onRetry={taskQueue.refresh} /></div> : null}
            <QueueEmpty
              title={hasFilters ? t.noResults : t.empty}
              hint={t.noQueueTasks}
              action={hasFilters ? (
                <ConsoleButton variant="secondary" size="sm" className="mt-1 rounded-full" onClick={resetQueueFilters}>
                  <RotateCcw aria-hidden />
                  {t.clearFilters}
                </ConsoleButton>
              ) : null}
            />
          </>
        ) : (
          <>
            {taskQueue.error ? <div className="mb-2"><ErrorBox error={taskQueue.error} onRetry={taskQueue.refresh} /></div> : null}
            {taskQueue.loading ? <p role="status" className="text-xs st-mute">{t.loading}</p> : null}
            <div className="flex flex-wrap items-center gap-x-3 gap-y-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
              <label className="flex min-h-[44px] cursor-pointer items-center gap-2 text-xs">
                <input
                  type="checkbox"
                  className="h-4 w-4 rounded accent-[var(--accent)]"
                  checked={visibleTasks.length > 0 && visibleTasks.every((row) => selected.includes(row.taskId))}
                  onChange={(e) => {
                    setSelected(e.target.checked ? visibleTasks.map((row) => row.taskId) : []);
                  }}
                />
                <span className="st-mute">{t.selectAllPage}</span>
              </label>
              <span className="tnum rounded-full bg-[var(--surface)] px-2.5 py-1 text-xs font-semibold st-mute" role="status">
                {selected.length} · {t.selectedCount}
              </span>
              {taskSearching ? (
                <span className="text-xs st-faint">{t.searchWholeQueue}</span>
              ) : null}
              <ConsoleButton
                variant="ghost"
                size="sm"
                className="ms-auto rounded-full"
                aria-expanded={taskColsOpen}
                onClick={() => setTaskColsOpen((v) => !v)}
              >
                <SlidersHorizontal aria-hidden />
                {t.wsCustomize}
              </ConsoleButton>
            </div>
            {taskColsOpen ? (
              <div className="mt-2">
                <ColumnManager
                  columns={TASK_COLUMNS}
                  visibleIds={taskCols.map((c) => c.id)}
                  onChange={(ids) => {
                    writeWorkspaceLayout('queue-tasks', { v: WORKSPACE_LAYOUT_VERSION, columns: ids });
                    setTaskColsTick((n) => n + 1);
                  }}
                  onReset={() => {
                    resetWorkspaceLayout('queue-tasks');
                    setTaskColsTick((n) => n + 1);
                  }}
                />
              </div>
            ) : null}
            {(() => {
              const row = inspectTaskId ? taskQueue.data?.items.find((x) => x.taskId === inspectTaskId) ?? null : null;
              if (!row) return null;
              return (
                <QuickInspector
                  title={row.title}
                  onClose={() => setInspectTaskId(null)}
                  detailHref={`/org/${orgId}/cases/${row.caseId}#task-${row.taskId}`}
                >
                  <p className="flex flex-wrap items-center gap-1.5">
                    <Pill tone={row.status === 'Completed' ? 'ok' : row.status === 'Blocked' ? 'err' : 'mute'}>
                      <StatusText code={row.status} />
                    </Pill>
                    {overdueIds.has(row.caseId) ? <Pill tone="err">{t.overdue}</Pill> : null}
                    <Pill tone={priorityTone(row.priority)}>{priorityLabel(row.priority)}</Pill>
                  </p>
                  <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-sm">
                    <dt className="st-mute">{t.assignee}</dt>
                    <dd className="truncate">{memberName(row.assignedMembershipId)}</dd>
                    {row.dueDate ? (<><dt className="st-mute">{t.dueDate}</dt><dd className="tnum" dir="ltr">{formatDateOnly(row.dueDate, lang)}</dd></>) : null}
                    {row.statusNote ? (<><dt className="st-mute">{t.note}</dt><dd className="truncate">{row.statusNote}</dd></>) : null}
                  </dl>
                  <Link
                    to={`/org/${orgId}/cases/${row.caseId}`}
                    className="text-sm font-semibold underline underline-offset-4"
                  >
                    {t.cases} <FwdArrow />
                  </Link>
                </QuickInspector>
              );
            })()}
            {visibleTasks.length === 0 ? (
              <QueueEmpty
                title={t.noResults}
                hint={t.noQueueTasks}
                action={(
                  <ConsoleButton variant="secondary" size="sm" className="mt-1 rounded-full" onClick={resetQueueFilters}>
                    <RotateCcw aria-hidden />
                    {t.clearFilters}
                  </ConsoleButton>
                )}
              />
            ) : (
            <ul className="flex flex-col gap-2" aria-busy={taskQueue.loading}>
              {visibleTasks.map((task) => {
                const showMeta = taskCols.some((c) => c.id === 'meta');
                const showStatus = taskCols.some((c) => c.id === 'status');
                const isSelected = selected.includes(task.taskId);
                return (
                  <li key={task.taskId}>
                    <div
                      className={`group relative flex items-stretch overflow-hidden rounded-[var(--r-md)] border bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow] ${
                        isSelected
                          ? 'border-[var(--accent)] shadow-[var(--shadow-2)]'
                          : 'border-[var(--border)] hover:border-[var(--accent)]'
                      }`}
                    >
                      <span aria-hidden className={`absolute inset-y-0 start-0 w-[3px] ${taskAccent(task)}`} />
                      <label className="flex min-h-[56px] min-w-[44px] shrink-0 cursor-pointer items-center justify-center ps-1.5">
                        <span className="sr-only">{task.title}</span>
                        <input
                          type="checkbox"
                          className="h-4 w-4 rounded accent-[var(--accent)]"
                          checked={isSelected}
                          onChange={() => toggleSelect(task.taskId)}
                        />
                      </label>
                      <Link
                        to={`/org/${orgId}/cases/${task.caseId}#task-${task.taskId}`}
                        className="flex min-w-0 flex-1 flex-col gap-1.5 py-2.5 pe-1 text-sm sm:flex-row sm:items-center sm:gap-3"
                      >
                        <span className="flex min-w-0 flex-1 items-start gap-2.5 sm:items-center sm:gap-3">
                          {showMeta ? <Avatar name={memberOf(task.assignedMembershipId)} size="md" /> : null}
                          <span className="flex min-w-0 flex-1 flex-col gap-1">
                            <span className="block break-words font-semibold sm:truncate" title={task.title}>{task.title}</span>
                            {showMeta ? (
                              <span className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-xs st-faint">
                                <span className="break-words">{memberName(task.assignedMembershipId)}</span>
                                {task.kind === 'Rework' ? <Pill tone="craft">{t.kindRework}</Pill> : null}
                                {task.dueDate ? (
                                  <DueChip date={task.dueDate} danger={overdueIds.has(task.caseId)} label={t.dueDate} />
                                ) : null}
                                {task.statusNote ? (
                                  <span className="min-w-0 break-words" title={task.statusNote}>{task.statusNote}</span>
                                ) : null}
                              </span>
                            ) : null}
                          </span>
                        </span>
                        {showStatus ? (
                          <span className="flex flex-wrap items-center gap-1.5 sm:shrink-0 sm:justify-end">
                            <Pill tone={task.status === 'Completed' ? 'ok' : task.status === 'Blocked' ? 'err' : 'mute'}>
                              <StatusText code={task.status} />
                            </Pill>
                            {overdueIds.has(task.caseId) ? <Pill tone="err">{t.overdue}</Pill> : null}
                            <Pill tone={priorityTone(task.priority)}>
                              {priorityLabel(task.priority)}
                            </Pill>
                          </span>
                        ) : null}
                      </Link>
                      <ConsoleButton
                        variant="ghost"
                        size="sm"
                        className="my-1 me-1 shrink-0 self-center rounded-full !px-2"
                        aria-label={`${t.wsInspect}: ${task.title}`}
                        onClick={() => setInspectTaskId(task.taskId)}
                      >
                        <MoreHorizontal aria-hidden />
                      </ConsoleButton>
                    </div>
                  </li>
                );
              })}
            </ul>
            )}
            {selected.length > 0 ? (
              <div className="sticky bottom-3 z-20">
                <div
                  role="region"
                  aria-label={t.bulkAction}
                  className="rounded-[var(--r-lg)] border border-[var(--accent)] bg-[var(--surface-elevated)] p-3 shadow-[var(--shadow-2)]"
                >
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="tnum inline-flex h-7 min-w-7 items-center justify-center rounded-full bg-[var(--accent)] px-2 text-xs font-bold text-[var(--on-accent)]">
                      {selected.length}
                    </span>
                    <span className="text-xs font-semibold">{t.selectedCount}</span>
                    <span className="tnum text-xs st-faint" role="status">
                      {bulkEligible} / {selected.length} {t.bulkEligible}
                    </span>
                    <ConsoleButton
                      variant="ghost"
                      size="sm"
                      className="ms-auto rounded-full"
                      onClick={() => { setSelected([]); setBulkResult(null); }}
                    >
                      <X aria-hidden />
                      {t.cancel}
                    </ConsoleButton>
                  </div>
                  <div className="mt-2 grid gap-2 sm:grid-cols-3">
                    <label className="block min-w-0">
                      <span className="mb-1 block text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.bulkAction}</span>
                      <Select
                        value={bulkAction}
                        onChange={(e) => setBulkAction(e.target.value as BulkAction)}
                        className="!min-h-[44px] !text-xs"
                      >
                        <option value="start">{t.taskInProgress}</option>
                        <option value="block">{t.taskBlocked}</option>
                        <option value="unblock">{t.taskOpen}</option>
                        <option value="complete">{t.taskCompleted}</option>
                        <option value="cancel">{t.taskCancelled}</option>
                        <option value="assign">{t.assignee}</option>
                      </Select>
                    </label>
                    {bulkAction === 'assign' ? (
                      <label className="block min-w-0">
                        <span className="mb-1 block text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.bulkAssignee}</span>
                        <Select
                          value={bulkMember}
                          onChange={(e) => setBulkMember(e.target.value)}
                          className="!min-h-[44px] !text-xs"
                        >
                          <option value="">{t.unassigned}</option>
                          {(roster.data ?? []).map((m) => (
                            <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>
                          ))}
                        </Select>
                      </label>
                    ) : null}
                    {bulkAction === 'block' || bulkAction === 'complete' ? (
                      <label className="block min-w-0 sm:col-span-2">
                        <span className="mb-1 block text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.note}</span>
                        <input
                          className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs"
                          value={bulkNote}
                          maxLength={2000}
                          required
                          aria-describedby="bulk-note-gate"
                          onChange={(e) => setBulkNote(e.target.value)}
                        />
                        {/* Server rejects block/complete without a reason/note:
                            explain the gate instead of firing N doomed calls. */}
                        <span id="bulk-note-gate" className="mt-0.5 block text-[0.65rem] st-faint" role="status">
                          {bulkNote.trim() ? '' : t.errCheckFields}
                        </span>
                      </label>
                    ) : null}
                  </div>
                  {bulkIneligible.length > 0 ? (
                    <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-2">
                      <p className="text-xs font-semibold st-warn">{t.bulkNotEligible}:</p>
                      <ul className="mt-1 flex flex-col gap-0.5 text-xs st-mute">
                        {bulkIneligible.slice(0, 5).map((row) => (
                          <li key={row.id} className="break-words" title={`${row.title} — ${row.reason}`}>
                            {row.title} — {row.reason}
                          </li>
                        ))}
                        {bulkIneligible.length > 5 ? (
                          <li className="tnum">+{bulkIneligible.length - 5}</li>
                        ) : null}
                      </ul>
                    </div>
                  ) : null}
                  <div className="mt-2 flex flex-wrap items-center gap-2">
                    <ConsoleButton
                      size="sm"
                      className="rounded-full"
                      disabled={bulkBusy || bulkEligible === 0 || (bulkAction === 'assign' && !bulkMember) || ((bulkAction === 'block' || bulkAction === 'complete') && !bulkNote.trim())}
                      onClick={() => {
                        if (bulkAction === 'cancel') setBulkConfirm(true);
                        else void applyBulk();
                      }}
                    >
                      {t.apply}
                    </ConsoleButton>
                    {bulkError ? <div className="min-w-0 flex-1"><ErrorBox error={bulkError} /></div> : null}
                  </div>
                </div>
                {bulkConfirm ? (
                  <ConfirmDialog
                    title={t.taskCancelled}
                    body={`${bulkEligible} · ${t.selectedCount}`}
                    confirmLabel={t.apply}
                    cancelLabel={t.cancel}
                    busy={bulkBusy}
                    onConfirm={() => { setBulkConfirm(false); void applyBulk(); }}
                    onCancel={() => setBulkConfirm(false)}
                  />
                ) : null}
              </div>
            ) : null}
            {bulkResult && selected.length === 0 ? (
              <div className="text-xs st-mute" role="status">
                <p className="tnum">{bulkResult.succeeded.length} {t.bulkSucceeded}</p>
                {bulkResult.failed.length > 0 ? (
                  <>
                    <p className="tnum mt-0.5">{bulkResult.failed.length} {t.bulkFailed}:</p>
                    <ul className="mt-1 flex flex-col gap-0.5">
                      {bulkResult.failed.map((f) => (
                        <li key={f.taskId} className="break-words" title={`${taskItems.find((x) => x.taskId === f.taskId)?.title ?? f.taskId} — ${bulkFailureReason(f.code)}`}>
                          {taskItems.find((x) => x.taskId === f.taskId)?.title ?? f.taskId} — {bulkFailureReason(f.code)}
                        </li>
                      ))}
                    </ul>
                  </>
                ) : null}
              </div>
            ) : null}
            <QueuePager
              page={page}
              pages={taskPages}
              size={pageSize}
              prevLabel={t.prevPage}
              nextLabel={t.nextPage}
              sizeLabel={t.pageSize}
              onPrev={() => gotoPage(page - 1)}
              onNext={() => gotoPage(page + 1)}
              onSize={gotoSize}
              extra={
                <ConsoleButton
                  variant="secondary"
                  size="sm"
                  className="rounded-full"
                  disabled={exportingTasks || !taskQueue.data || taskQueue.data.items.length === 0}
                  onClick={exportTasks}
                  title={t.exportCappedHint}
                >
                  <Download aria-hidden />
                  {exportingTasks ? t.loading : t.exportCsv}
                </ConsoleButton>
              }
            />
            {exportTasksError ? <div className="mt-2"><ErrorBox error={exportTasksError} onRetry={() => void exportTasks()} /></div> : null}
          </>
        )}
        {saveOpen ? (
          <Dialog title={t.saveCurrentView} onClose={() => setSaveOpen(false)}>
            <Field label={t.viewName}>
              <input
                className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-sm"
                value={viewName}
                maxLength={80}
                onChange={(e) => setViewName(e.target.value)}
              />
            </Field>
            {viewError ? (
              <div className="mt-2.5"><ErrorBox error={viewError} /></div>
            ) : null}
            <div className="mt-4 flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" disabled={viewBusy} onClick={() => setSaveOpen(false)}>
                {t.cancel}
              </SecondaryButton>
              <Button type="button" disabled={viewBusy || !viewName.trim()} onClick={saveView}>
                {t.save}
              </Button>
            </div>
          </Dialog>
        ) : null}
        {deleteTarget ? (
          <ConfirmDialog
            title={t.deleteView}
            body={`${t.confirmDeleteView} — ${deleteTarget.name}`}
            confirmLabel={t.deleteView}
            cancelLabel={t.cancel}
            busy={viewBusy}
            onConfirm={() => deleteView(deleteTarget)}
            onCancel={() => setDeleteTarget(null)}
          />
        ) : null}
      </div>
      ) : null}
      </div>
    </Page>
  );
}
