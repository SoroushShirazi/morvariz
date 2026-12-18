// Cases: work queue (rush-first) + intake. Search, status/priority filters, sorting via
// the real Cases API; duplicate-suspicion warnings surface inline, never block creation.

import { useEffect, useRef, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { motion, useReducedMotion } from 'motion/react';
import { ArrowUpRight, CalendarDays, Check, Plus, Trash2 } from 'lucide-react';
// List-surface icons (kept on their own line so the intake/wizard imports above
// stay untouched).
import { Bookmark, ChevronDown, Columns3, Download, Inbox, Layers, Search, SlidersHorizontal, X } from 'lucide-react';
import { ApiError, api } from '../api/client';
import { useAuth } from '../auth/session';
import { useLang, tx } from '../i18n/lang';
import { formatCount, formatDateOnly } from '../i18n/format';
import { Button, ErrorBox, Field, FwdArrow, Page, Pager, Pill, Section, Select, StatusText, TextInput, parsePageSize } from '../components/ui';
import { DateInput } from '../components/DateInput';
import { Button as UiButton } from '@/components/ui/button';
import { Calendar } from '@/components/ui/calendar';
import { cn } from '@/lib/utils';
import { LearnLink } from '../components/LearnLink';
import { useApi } from '../components/useApi';
import { prefsUserSuffix } from '../theme/prefs';
import { ColumnManager, QuickInspector } from '../components/dataWorkspaceUI';
import {
  WORKSPACE_LAYOUT_VERSION,
  readWorkspaceLayout,
  resetWorkspaceLayout,
  resolveColumns,
  writeWorkspaceLayout,
  type WorkspaceColumnDef,
} from '../components/dataWorkspace';
import { downloadCsvFile } from '../utils/csv';
import { isValidFdiTooth } from '../utils/tooth';

export interface CaseSummary {
  caseId: string;
  caseNumber: string;
  status: string;
  clinicId: string;
  clinicName: string;
  dentistName?: string | null;
  patientRef: string;
  priority: string;
  dueDate?: string | null;
  assignedMembershipId?: string | null;
  createdAtUtc: string;
  lineCount: number;
  revisionCount: number;
}

interface RosterMember {
  membershipId: string;
  userName: string;
}

interface ClinicOption {
  clinicId: string;
  name: string;
}

interface CatalogOption {
  itemId: string;
  code: string;
  name: string;
}

interface DraftLine {
  itemId: string;
  tooth: string;
  shade: string;
  material: string;
  quantity: number;
}

/** One compact line-item field: visible label, soft surface, and a focus ring
 *  on the whole island so the target includes the label, not just the input. */
function LineIsland({ label, className, children }: { label: string; className?: string; children: ReactNode }) {
  return (
    <label
      className={cn(
        'flex min-w-0 flex-col gap-0.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2.5 py-1.5 shadow-[var(--shadow-1)] transition-colors',
        'focus-within:border-[var(--accent)] focus-within:ring-2 focus-within:ring-[var(--accent)]',
        className,
      )}
    >
      <span className="truncate text-[0.625rem] font-bold uppercase tracking-wide st-faint">{label}</span>
      {children}
    </label>
  );
}

/** Inputs inside an island drop their own chrome — the island is the field. */
const islandInput =
  'w-full min-w-0 bg-transparent py-0.5 text-sm text-[var(--ink)] outline-none placeholder:text-[var(--ink-3)]';

/** Review summary card: one concern per card with a quiet jump-back action. */
function ReviewCard({
  title,
  editLabel,
  onEdit,
  className,
  children,
}: {
  title: string;
  editLabel: string;
  onEdit: () => void;
  className?: string;
  children: ReactNode;
}) {
  return (
    <section className={cn('flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3', className)}>
      <header className="flex items-start justify-between gap-2">
        <h4 dir="auto" className="min-w-0 text-[0.625rem] font-bold uppercase tracking-wide st-faint">{title}</h4>
        <UiButton variant="ghost" size="sm" onClick={onEdit} className="-my-1 shrink-0 px-2 text-xs">
          {editLabel}
        </UiButton>
      </header>
      {children}
    </section>
  );
}

function isoDate(date: Date): string {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function parseIsoDate(value: string): Date | undefined {
  const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!m) return undefined;
  return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]));
}

/** Step-change motion: opacity + a short rise, fully disabled for reduced motion. */
function stepMotionProps(reduce: boolean) {
  return {
    initial: reduce ? false : { opacity: 0, y: 8 },
    animate: { opacity: 1, y: 0 },
    transition: reduce
      ? { duration: 0 }
      : { duration: 0.22, ease: [0.2, 0.7, 0.3, 1] as [number, number, number, number] },
  };
}

/** Due date: the native input stays the value of record (the same YYYY-MM-DD
 *  string the API receives); the calendar is only a second way to pick it. */
function DueDatePicker({ label, value, min, error, onChange }: { label: string; value: string; min?: string; error?: string; onChange: (value: string) => void }) {
  const { t } = useLang();
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!open) return;
    const onKey = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      setOpen(false);
      triggerRef.current?.focus();
    };
    const onPointer = (event: PointerEvent) => {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
    };
  }, [open]);

  const close = () => {
    setOpen(false);
    triggerRef.current?.focus();
  };
  const pick = (date: Date | undefined) => {
    if (!date) return;
    onChange(isoDate(date));
    close();
  };

  return (
    <div ref={rootRef} className="relative flex min-w-0 items-end gap-2">
      <div className="min-w-0 flex-1">
        <Field label={label}>
          <DateInput
            
            value={value}
            min={min}
            onChange={(e) => onChange(e.target.value)}
            aria-invalid={error ? true : undefined}
          />
          {error ? <p role="alert" className="form-feedback mt-1 text-xs st-err">{error}</p> : null}
        </Field>
      </div>
      <button
        ref={triggerRef}
        type="button"
        aria-label={label}
        title={label}
        aria-haspopup="dialog"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
        className={cn(
          'inline-flex min-h-[44px] min-w-[44px] shrink-0 items-center justify-center rounded-[var(--r-sm)] border bg-[var(--surface)] shadow-[var(--shadow-1)] transition-colors',
          'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]',
          open
            ? 'border-[var(--accent)] text-[var(--accent-ink)]'
            : 'border-[var(--border-strong)] text-[var(--ink-2)] hover:border-[var(--accent)] hover:text-[var(--ink)]',
        )}
      >
        <CalendarDays className="h-[1.15rem] w-[1.15rem]" aria-hidden />
      </button>
      {open ? (
        <div
          role="dialog"
          aria-label={label}
          className="absolute end-0 top-[calc(100%+6px)] z-[var(--z-popover)] w-[min(21rem,calc(100vw-2rem))] max-sm:fixed max-sm:inset-x-3 max-sm:top-1/2 max-sm:w-auto max-sm:-translate-y-1/2"
        >
          <Calendar
            mode="single"
            selected={parseIsoDate(value)}
            onSelect={pick}
            footer={
              <div className="flex items-center justify-between gap-2">
                <UiButton variant="ghost" size="sm" onClick={() => pick(new Date())}>{t.dueToday}</UiButton>
                <UiButton variant="ghost" size="sm" onClick={close}>{t.close}</UiButton>
              </div>
            }
          />
        </div>
      ) : null}
    </div>
  );
}

/** Device-local saved case views. Same storage contract as the shared
 *  FilterViews component (`dl.views:<account>:cases[:default]`) so previously
 *  saved views keep working after this page grows its own compact menu. */
type CaseViewParams = Record<string, string>;
interface CaseView { name: string; params: CaseViewParams }

const CASE_VIEW_SCOPE_KEYS = ['q', 'status', 'priority', 'clinicId', 'assignedTo', 'due', 'sort', 'includeClosed', 'page', 'size'];
const CASE_VIEW_LIMIT = 20;
const CASE_VIEW_NAME_LIMIT = 60;

function caseViewStorageKey(isDefault = false): string {
  const sub = prefsUserSuffix();
  const base = sub ? `dl.views:${sub}:cases` : 'dl.views:cases';
  return isDefault ? `${base}:default` : base;
}

function readCaseViews(): CaseView[] {
  try {
    const raw = localStorage.getItem(caseViewStorageKey());
    if (!raw) return [];
    const parsed: unknown = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return parsed
      .filter((v): v is CaseView =>
        typeof v === 'object' && v !== null &&
        typeof (v as CaseView).name === 'string' &&
        typeof (v as CaseView).params === 'object' &&
        (v as CaseView).params !== null)
      .slice(0, CASE_VIEW_LIMIT);
  } catch {
    return [];
  }
}

function writeCaseViews(views: CaseView[]): void {
  try {
    localStorage.setItem(caseViewStorageKey(), JSON.stringify(views.slice(0, CASE_VIEW_LIMIT)));
  } catch {
    /* private-mode quota: views simply don't persist */
  }
}

function readCaseViewDefault(): string {
  try {
    return localStorage.getItem(caseViewStorageKey(true)) ?? '';
  } catch {
    return '';
  }
}

function writeCaseViewDefault(name: string): void {
  try {
    if (name) localStorage.setItem(caseViewStorageKey(true), name);
    else localStorage.removeItem(caseViewStorageKey(true));
  } catch {
    /* ignore */
  }
}

/** Intake quantity rule mirrors the API validator (`InclusiveBetween(1, 32)`):
 *  whole pieces only. The server stays authoritative; this stops an invalid
 *  value at the line step instead of letting it round-trip to a 422/400. */
function isValidQuantity(value: number): boolean {
  return Number.isInteger(value) && value >= 1 && value <= 32;
}

/** In-progress wizard draft. sessionStorage is deliberate: a tab session is
 *  the lifetime of a draft, so nothing is restored from an older browser
 *  session. Keyed per account + org so two labs in one tab never share a draft. */
interface IntakeDraft {
  v: number;
  clinicId: string;
  patientRef: string;
  prio: string;
  dueDate: string;
  notes: string;
  lines: DraftLine[];
  step: number;
  savedAt: number;
}

function intakeDraftKey(orgId: string | undefined): string {
  const sub = prefsUserSuffix();
  return `dl.casesDraft:${sub}:${orgId ?? ''}`;
}

function readIntakeDraft(orgId: string | undefined): IntakeDraft | null {
  try {
    const raw = sessionStorage.getItem(intakeDraftKey(orgId));
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<IntakeDraft> | null;
    if (!parsed || typeof parsed !== 'object' || parsed.v !== 1) return null;
    const lines = Array.isArray(parsed.lines)
      ? parsed.lines
          .filter((l): l is DraftLine => !!l && typeof l === 'object')
          .slice(0, 64)
          .map((l) => ({
            itemId: typeof l.itemId === 'string' ? l.itemId : '',
            tooth: typeof l.tooth === 'string' ? l.tooth : '',
            shade: typeof l.shade === 'string' ? l.shade : '',
            material: typeof l.material === 'string' ? l.material : '',
            quantity: Number.isFinite(Number(l.quantity)) ? Number(l.quantity) : 1,
          }))
      : [];
    const step = Number(parsed.step);
    return {
      v: 1,
      clinicId: typeof parsed.clinicId === 'string' ? parsed.clinicId : '',
      patientRef: typeof parsed.patientRef === 'string' ? parsed.patientRef : '',
      prio: parsed.prio === 'Rush' ? 'Rush' : 'Normal',
      dueDate: typeof parsed.dueDate === 'string' ? parsed.dueDate : '',
      notes: typeof parsed.notes === 'string' ? parsed.notes : '',
      lines: lines.length > 0 ? lines : [{ itemId: '', tooth: '', shade: '', material: '', quantity: 1 }],
      step: Number.isInteger(step) && step >= 0 && step <= 3 ? step : 0,
      savedAt: typeof parsed.savedAt === 'number' ? parsed.savedAt : 0,
    };
  } catch {
    return null;
  }
}

function writeIntakeDraft(orgId: string | undefined, draft: Omit<IntakeDraft, 'v' | 'savedAt'>): void {
  try {
    sessionStorage.setItem(intakeDraftKey(orgId), JSON.stringify({ ...draft, v: 1, savedAt: Date.now() }));
  } catch {
    /* private mode: the draft simply isn't kept */
  }
}

function clearIntakeDraft(orgId: string | undefined): void {
  try {
    sessionStorage.removeItem(intakeDraftKey(orgId));
  } catch {
    /* ignore */
  }
}

/** Server-side validation failures resolved to the wizard's own fields, so a
 *  rejected submit lands on the step and control that needs fixing. */
interface ServerFieldError {
  step: number;
  line: number | null;
  field: string;
  message: string;
}

/** Server case statuses → pill tones (colour is never the only signal: the
 *  localized status text always sits inside the pill). */
function caseStatusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Accepted' || status === 'Completed') return 'ok';
  if (status === 'Submitted') return 'info';
  if (status === 'Rejected') return 'err';
  if (status === 'Cancelled') return 'mute';
  if (status === 'Draft') return 'mute';
  return 'mute';
}

export function CasesPage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  // URL-persisted list filters (Queue/Desk pattern): shareable, refresh-safe.
  const [q, setQ] = useState(() => params.get('q') ?? '');
  const [status, setStatus] = useState(() => params.get('status') ?? '');
  const [priority, setPriority] = useState(() => params.get('priority') ?? '');
  const [clinicFilter, setClinicFilter] = useState(() => params.get('clinicId') ?? '');
  const [assignee, setAssignee] = useState(() => params.get('assignedTo') ?? '');
  const [due, setDue] = useState(() => params.get('due') ?? '');
  const [sort, setSort] = useState(() => params.get('sort') ?? 'due');
  const [showClosed, setShowClosed] = useState(() => {
    const v = params.get('includeClosed');
    return v === '1' || v === 'true';
  });
  const [error, setError] = useState<unknown>(null);
  const [serverFieldErrors, setServerFieldErrors] = useState<ServerFieldError[]>([]);
  const [busy, setBusy] = useState(false);
  const [warnings, setWarnings] = useState<{ caseNumber: string }[]>([]);
  // Intake confirmation: the wizard clears itself on success, so without this
  // the new case can vanish into a later page (default sort is due date) and
  // the user retypes it — minting a duplicate. The success line names the new
  // number and links straight to the record.
  const [createdCase, setCreatedCase] = useState<{ caseId: string; caseNumber: string } | null>(null);
  const createErrorRef = useRef<HTMLDivElement | null>(null);
  // A rejected create (duplicate number, validation, offline) must not fail
  // silently: the problem-details box announces via role=alert and focus lands
  // on it so the fix path is immediate.
  useEffect(() => {
    if (error && !busy) createErrorRef.current?.focus({ preventScroll: true });
  }, [error, busy]);
  const rawPage = params.get('page');
  const page = rawPage !== null && /^[1-9]\d*$/.test(rawPage) ? Number(rawPage) : 1;
  const [size, setSize] = useState(() => parsePageSize(params.get('size')));

  const CLOSED_STATUSES = ['Rejected', 'Cancelled', 'Completed'];

  function commitFilters(nextPage = 1, overrides?: { q?: string; status?: string; priority?: string; clinicId?: string; assignedTo?: string; due?: string; sort?: string; includeClosed?: boolean; size?: number }) {
    const nextStatus = overrides?.status !== undefined ? overrides.status : status;
    const v = {
      q: overrides?.q !== undefined ? overrides.q : q,
      status: nextStatus,
      priority: overrides?.priority !== undefined ? overrides.priority : priority,
      clinicId: overrides?.clinicId !== undefined ? overrides.clinicId : clinicFilter,
      assignedTo: overrides?.assignedTo !== undefined ? overrides.assignedTo : assignee,
      due: overrides?.due !== undefined ? overrides.due : due,
      sort: overrides?.sort !== undefined ? overrides.sort : sort,
      // The server excludes closed cases unless includeClosed is set; picking a
      // closed-status pill must therefore imply it instead of returning empty.
      includeClosed: CLOSED_STATUSES.includes(nextStatus)
        ? true
        : overrides?.includeClosed !== undefined ? overrides.includeClosed : showClosed,
      size: overrides?.size !== undefined ? overrides.size : size,
    };
    const next = new URLSearchParams();
    if (v.q.trim()) next.set('q', v.q.trim());
    if (v.status) next.set('status', v.status);
    if (v.priority) next.set('priority', v.priority);
    if (v.clinicId) next.set('clinicId', v.clinicId);
    if (v.assignedTo) next.set('assignedTo', v.assignedTo);
    if (v.due) next.set('due', v.due);
    if (v.sort && v.sort !== 'due') next.set('sort', v.sort);
    if (v.includeClosed) next.set('includeClosed', '1');
    if (v.size !== 25) next.set('size', String(v.size));
    if (nextPage > 1) next.set('page', String(nextPage));
    setParams(next);
  }

  function applySize(next: number) {
    setSize(next);
    commitFilters(1, { size: next });
  }

  function applySelect(patch: { status?: string; priority?: string; clinicId?: string; assignedTo?: string; due?: string; sort?: string }) {
    if (patch.status !== undefined) {
      setStatus(patch.status);
      if (CLOSED_STATUSES.includes(patch.status)) setShowClosed(true);
    }
    if (patch.priority !== undefined) setPriority(patch.priority);
    if (patch.clinicId !== undefined) setClinicFilter(patch.clinicId);
    if (patch.assignedTo !== undefined) setAssignee(patch.assignedTo);
    if (patch.due !== undefined) setDue(patch.due);
    if (patch.sort !== undefined) setSort(patch.sort);
    commitFilters(1, patch);
  }

  function resetFilters() {
    setQ('');
    setStatus('');
    setPriority('');
    setClinicFilter('');
    setAssignee('');
    setDue('');
    setSort('due');
    setShowClosed(false);
    setSize(25);
    setParams(new URLSearchParams());
  }

  const hasActiveFilters = q.trim() !== '' || status !== '' || priority !== '' || clinicFilter !== '' || assignee !== '' || due !== '' || sort !== 'due' || showClosed;

  // Back/forward + deep links rewrite the URL without touching local state.
  // Resync controls from the URL so the visible filters always match the
  // running query (which reads params directly). Typing never triggers this:
  // keystrokes don't change params until commit.
  useEffect(() => {
    setQ(params.get('q') ?? '');
    setStatus(params.get('status') ?? '');
    setPriority(params.get('priority') ?? '');
    setClinicFilter(params.get('clinicId') ?? '');
    setAssignee(params.get('assignedTo') ?? '');
    setDue(params.get('due') ?? '');
    setSort(params.get('sort') ?? 'due');
    setShowClosed(params.get('includeClosed') === '1');
    setSize(parsePageSize(params.get('size')));
    setSelectedIds(new Set<string>());
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [params]);

  // Paging URL fidelity: the list renders defaults for `size=7&page=abc`, so
  // the shared URL must not keep claiming something else. Rewrite invalid
  // values once on mount (replace, so Back is not polluted).
  useEffect(() => {
    const raw = new URLSearchParams(window.location.search);
    let dirty = false;
    const rawSize = raw.get('size');
    if (rawSize !== null) {
      const clean = parsePageSize(rawSize);
      if (String(clean) !== rawSize) {
        dirty = true;
        if (clean === 25) raw.delete('size');
        else raw.set('size', String(clean));
      }
    }
    const rawPageParam = raw.get('page');
    if (rawPageParam !== null && !/^[1-9]\d*$/.test(rawPageParam)) {
      raw.delete('page');
      dirty = true;
    }
    if (dirty) setParams(raw, { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Restore a draft saved by this tab before the wizard mounts (refresh/Back
  // mid-wizard). sessionStorage scope means a draft never outlives its session.
  const [initialDraft] = useState(() => readIntakeDraft(orgId));
  const [clinicId, setClinicId] = useState(initialDraft?.clinicId ?? '');
  const [patientRef, setPatientRef] = useState(initialDraft?.patientRef ?? '');
  const [prio, setPrio] = useState(initialDraft?.prio ?? 'Normal');
  const [dueDate, setDueDate] = useState(initialDraft?.dueDate ?? '');
  const [notes, setNotes] = useState(initialDraft?.notes ?? '');
  const [lines, setLines] = useState<DraftLine[]>(initialDraft?.lines ?? [{ itemId: '', tooth: '', shade: '', material: '', quantity: 1 }]);
  // G07: intake wizard — one concern per step, same draft, same endpoint.
  // Free navigation (no data loss); the review step gates submit on gaps.
  // Server still validates on submit.
  const [step, setStep] = useState(initialDraft?.step ?? 0);
  const stepTitles = [t.intakeStepClinic, t.intakeStepLines, t.intakeStepSchedule, t.intakeStepReview];
  // What each step covers, assembled from existing field labels (no new copy).
  const stepDescriptions = [
    `${t.clinic} · ${t.patientRef}`,
    `${t.catalogItem} · ${t.tooth} · ${t.shade} · ${t.quantity}`,
    `${t.priority} · ${t.dueDate} · ${t.note}`,
    `${t.caseLines} · ${t.priority} · ${t.dueDate} · ${t.note}`,
  ];
  const reduceMotion = useReducedMotion();

  // Local calendar day, only for the due-date rule and the "due today" chip
  // tone — overdue itself stays the server detector's call.
  const todayIso = (() => {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
  })();
  // Server rule mirrored at the step (the API stays authoritative): a due date
  // before today is refused before the round-trip, with the reason on the field.
  const dueDatePast = dueDate !== '' && dueDate < todayIso;

  // G07: pre-submit gap summary from the local draft (server still
  // validates). One entry per kind — a summary, not per-row nagging.
  // Mirrors rowErrors exactly (FDI + 1-32) so submit never enables then 422s.
  const gaps: string[] = [];
  if (!clinicId) gaps.push(tx(t.intakeGapMissing, { item: t.clinic }));
  if (!patientRef.trim()) gaps.push(tx(t.intakeGapMissing, { item: t.patientRef }));
  else if (patientRef.trim().length > 100) gaps.push(t.intakePatientRefTooLong);
  if (lines.length === 0) gaps.push(tx(t.intakeGapMissing, { item: t.caseLines }));
  if (lines.some((l) => !l.itemId)) gaps.push(tx(t.intakeGapMissing, { item: t.catalogItem }));
  if (lines.some((l) => !isFdiTooth(l.tooth.trim()))) gaps.push(tx(t.intakeGapMissing, { item: t.tooth }));
  if (lines.some((l) => !l.shade.trim())) gaps.push(tx(t.intakeGapMissing, { item: t.shade }));
  if (lines.some((l) => !isValidQuantity(Number(l.quantity)))) gaps.push(t.intakeQuantityRange);
  if (dueDatePast) gaps.push(t.intakeDueDatePast);
  // Server caps lines at 64 and rejects the 65th with a 422: surface the cap
  // before the round-trip. Identical lines are almost always a slip (quantity
  // covers the legitimate repeat), so they gate review with both fixes named.
  if (lines.length > 64) gaps.push(t.intakeTooManyLines);
  {
    const dup = duplicateLineNumbers(lines);
    if (dup.length > 0) gaps.push(tx(t.intakeDuplicateLine, { lines: dup.join(', ') }));
  }

  // Draft persistence: every edit keeps the tab's copy current; an untouched
  // wizard stores nothing, and successful creation or "Start over" clears it.
  const skipDraftWriteRef = useRef(false);
  const hasDraftContent =
    clinicId !== '' || patientRef.trim() !== '' || dueDate !== '' || notes.trim() !== '' ||
    step > 0 ||
    lines.some((l) => l.itemId || l.tooth.trim() || l.shade.trim() || l.material.trim() || l.quantity !== 1);
  useEffect(() => {
    if (skipDraftWriteRef.current) {
      // The state reset that follows a successful create re-renders once; that
      // pass must not restore the draft we just cleared.
      skipDraftWriteRef.current = false;
      return;
    }
    if (!hasDraftContent) {
      clearIntakeDraft(orgId);
      return;
    }
    writeIntakeDraft(orgId, { clinicId, patientRef, prio, dueDate, notes, lines, step });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [clinicId, patientRef, prio, dueDate, notes, lines, step]);

  function startOver() {
    setClinicId('');
    setPatientRef('');
    setPrio('Normal');
    setDueDate('');
    setNotes('');
    setLines([{ itemId: '', tooth: '', shade: '', material: '', quantity: 1 }]);
    setStep(0);
    setAttemptedNext(false);
    setError(null);
    setServerFieldErrors([]);
    clearIntakeDraft(orgId);
  }

  const list = useApi<{ items: CaseSummary[]; total: number }>(
    `/orgs/${orgId}/cases?q=${encodeURIComponent(params.get('q') ?? '')}${params.get('status') ? `&status=${params.get('status')}` : ''}${params.get('priority') ? `&priority=${params.get('priority')}` : ''}${params.get('clinicId') ? `&clinicId=${params.get('clinicId')}` : ''}${params.get('assignedTo') ? `&assignedTo=${params.get('assignedTo')}` : ''}${params.get('due') ? `&due=${params.get('due')}` : ''}&includeClosed=${params.get('includeClosed') === '1'}&sort=${params.get('sort') ?? 'due'}&page=${page}&pageSize=${size}`,
  );
  const listPages = Math.max(1, Math.ceil((list.data?.total ?? 0) / size));
  // A shrinking result set (filter change, a case closed by someone else, a
  // smaller page size) must not strand the list on a page past the last one:
  // that would render the "no cases yet" empty state while the counter still
  // reads a non-zero total. Clamp the URL-backed page to the real range.
  useEffect(() => {
    if (list.data === null || page <= listPages) return;
    commitFilters(listPages);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [list.data, listPages, page]);
  const clinics = useApi<{ items: ClinicOption[]; total: number }>(
    `/orgs/${orgId}/clinics?includeInactive=false&page=1&pageSize=200`,
  );
  // Role-appropriate creation + assignee names. The invitations of Phase 05:
  // without users.read the roster read 403s — then the wizard hides (server
  // still enforces) and assignees fall back to Assigned/Unassigned labels.
  const { memberships } = useAuth();
  const activeMembershipId = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const effPerms = useApi<{ membershipId: string; isOwner: boolean; permissions: { permission: string }[] }>(
    activeMembershipId ? `/memberships/${activeMembershipId}/effective-permissions` : null,
  );
  const scopeDenied = effPerms.error instanceof ApiError && effPerms.error.problem.status === 403;
  const permsReady = !!effPerms.data || !!effPerms.error;
  const hasPerm = (perm: string) => {
    if (effPerms.data) return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
    if (scopeDenied) return false;
    return false;
  };
  const canCreate = permsReady && hasPerm('cases.create');
  const roster = useApi<RosterMember[]>(hasPerm('users.read') ? `/orgs/${orgId}/members` : null);
  const memberName = (id?: string | null) =>
    roster.data?.find((m) => m.membershipId === id)?.userName
    ?? (id ? t.assigned : t.unassigned);
  const catalog = useApi<{ items: CatalogOption[]; total: number }>(
    `/orgs/${orgId}/catalog/items?includeInactive=false&page=1&pageSize=200`,
  );
  // Overdue pills reuse the G05 detector output (E-510-17): the server rule is
  // the single source of truth — no client date math, no second rule.
  interface DetectorItem { caseId?: string | null }
  interface DetectorGroup { kind: string; items: DetectorItem[] }
  const exceptions = useApi<DetectorGroup[]>(`/orgs/${orgId}/exceptions`);
  const overdueIds = new Set(
    (exceptions.data ?? [])
      .filter((g) => g.kind === 'overdue-cases')
      .flatMap((g) => g.items.map((i) => i.caseId))
      .filter((id): id is string => !!id),
  );

  // MP07 cases workspace: stable column registry (ids never localized), user-scoped
  // persistence, quick inspection preserving query context, and a server-paged
  // filtered CSV export (same query, disclosed cap, approved fields only).
  const CASE_COLUMNS: WorkspaceColumnDef[] = [
    { id: 'identity', labelKey: 'caseNumber', mandatory: true },
    { id: 'clinic', labelKey: 'clinic', defaultVisible: true },
    { id: 'schedule', labelKey: 'dueDate', defaultVisible: true },
    // Assignee is a first-class list field (it has its own filter): keeping it
    // inside the due-date cell made hiding that column silently hide this one.
    { id: 'assignee', labelKey: 'assignee', defaultVisible: true },
    { id: 'status', labelKey: 'status', defaultVisible: true },
  ];
  const [colsTick, setColsTick] = useState(0);
  void colsTick;
  const storedCaseLayout = readWorkspaceLayout('cases', CASE_COLUMNS);
  // Layouts saved before `assignee` was a column don't list it: append it for
  // this render (the next column change persists it) without bumping the
  // workspace version, which would revive every column a user had hidden.
  const effectiveCaseLayout = storedCaseLayout && !storedCaseLayout.columns.includes('assignee')
    ? { ...storedCaseLayout, columns: [...storedCaseLayout.columns, 'assignee'] }
    : storedCaseLayout;
  const caseCols = resolveColumns(CASE_COLUMNS, effectiveCaseLayout);
  const [colsOpen, setColsOpen] = useState(false);
  const [inspectId, setInspectId] = useState<string | null>(null);
  const [exportBusy, setExportBusy] = useState(false);
  const [exportError, setExportError] = useState<unknown>(null);
  // Modern toolbar state: the extra filters live behind a disclosure, the
  // import/export actions stay quiet, and row selection is page-local.
  const [moreOpen, setMoreOpen] = useState(false);
  const [selectedIds, setSelectedIds] = useState<ReadonlySet<string>>(() => new Set<string>());
  const [viewsOpen, setViewsOpen] = useState(false);
  const [views, setViews] = useState<CaseView[]>(() => readCaseViews());
  const [viewName, setViewName] = useState('');
  const [activeView, setActiveView] = useState('');
  const [defaultView, setDefaultView] = useState(() => readCaseViewDefault());
  // The saved-views menu is fixed-positioned after measuring the trigger, so it
  // can flip/clamp at 390px instead of hanging off the screen.
  const [viewsRect, setViewsRect] = useState<{ top: number; left: number; width: number; maxHeight: number } | null>(null);
  const viewsMenuRef = useRef<HTMLDivElement>(null);
  const selectAllRef = useRef<HTMLInputElement>(null);

  function caseFilterQuery(pageNum: number, pageSize: number): string {
    return `/orgs/${orgId}/cases?q=${encodeURIComponent(params.get('q') ?? '')}` +
      `${params.get('status') ? `&status=${params.get('status')}` : ''}` +
      `${params.get('priority') ? `&priority=${params.get('priority')}` : ''}` +
      `${params.get('clinicId') ? `&clinicId=${params.get('clinicId')}` : ''}` +
      `${params.get('assignedTo') ? `&assignedTo=${params.get('assignedTo')}` : ''}` +
      `${params.get('due') ? `&due=${params.get('due')}` : ''}` +
      `&includeClosed=${params.get('includeClosed') === '1'}` +
      `&sort=${params.get('sort') ?? 'due'}&page=${pageNum}&pageSize=${pageSize}`;
  }

  async function exportCasesCsv() {
    setExportBusy(true);
    setExportError(null);
    try {
      const header = [t.caseNumber, t.patientRef, t.status, t.priority, t.clinic, t.assignee, t.dueDate];
      const rows: (string | number)[][] = [];
      const SIZE = 200;
      const PAGES = 5;
      let truncated = false;
      for (let p = 1; p <= PAGES; p++) {
        const res = await api<{ items: CaseSummary[]; total: number }>(caseFilterQuery(p, SIZE));
        for (const r of res.items) {
          // Raw values only: downloadCsvFile applies the shared csvCell
          // escaping exactly once (pre-wrapping double-escapes quotes).
          rows.push([
            r.caseNumber, r.patientRef, r.status, r.priority,
            r.clinicName, memberName(r.assignedMembershipId), r.dueDate ?? '',
          ]);
        }
        if (res.items.length < SIZE) break;
        if (p === PAGES) truncated = true;
      }
      if (truncated) rows.push([t.exportCappedNote]);
      downloadCsvFile('cases.csv', header, rows);
    } catch (e) {
      setExportError(e);
    } finally {
      setExportBusy(false);
    }
  }

  // Saved views: compact menu instead of a form row. Storage contract and
  // URL semantics are identical to the shared FilterViews component.
  function currentViewParams(): CaseViewParams {
    return {
      q: q.trim(), status, priority, clinicId: clinicFilter,
      assignedTo: assignee, due, sort, includeClosed: showClosed ? '1' : '',
      size: String(size),
    };
  }

  function applyView(p: CaseViewParams) {
    setQ(p.q ?? '');
    setStatus(p.status ?? '');
    setPriority(p.priority ?? '');
    setClinicFilter(p.clinicId ?? '');
    setAssignee(p.assignedTo ?? '');
    setDue(p.due ?? '');
    setSort(p.sort || 'due');
    setShowClosed(p.includeClosed === '1');
    const nextSize = parsePageSize(p.size ?? null);
    setSize(nextSize);
    const next = new URLSearchParams();
    if ((p.q ?? '').trim()) next.set('q', (p.q ?? '').trim());
    if (p.status) next.set('status', p.status);
    if (p.priority) next.set('priority', p.priority);
    if (p.clinicId) next.set('clinicId', p.clinicId);
    if (p.assignedTo) next.set('assignedTo', p.assignedTo);
    if (p.due) next.set('due', p.due);
    if (p.sort && p.sort !== 'due') next.set('sort', p.sort);
    if (p.includeClosed === '1') next.set('includeClosed', '1');
    if (nextSize !== 25) next.set('size', String(nextSize));
    setParams(next);
  }

  function saveView() {
    const clean = viewName.trim().slice(0, CASE_VIEW_NAME_LIMIT);
    if (!clean) return;
    const next = [...readCaseViews().filter((v) => v.name !== clean), { name: clean, params: currentViewParams() }];
    writeCaseViews(next);
    setViews(next);
    setActiveView(clean);
    setViewName('');
  }

  function removeView() {
    if (!activeView) return;
    const next = readCaseViews().filter((v) => v.name !== activeView);
    writeCaseViews(next);
    if (defaultView === activeView) {
      writeCaseViewDefault('');
      setDefaultView('');
    }
    setViews(next);
    setActiveView('');
  }

  function toggleDefaultView() {
    if (!activeView) return;
    const next = defaultView === activeView ? '' : activeView;
    writeCaseViewDefault(next);
    setDefaultView(next);
  }

  // Default view: applied once on mount only when the URL carries no filter
  // keys for this scope, so an explicit shared/bookmarked URL always wins.
  useEffect(() => {
    const url = new URLSearchParams(window.location.search);
    if (!CASE_VIEW_SCOPE_KEYS.every((k) => !url.get(k))) return;
    const name = readCaseViewDefault();
    if (!name) return;
    const found = readCaseViews().find((v) => v.name === name);
    if (!found) return;
    setActiveView(name);
    applyView(found.params);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // A saved view is a claim about the current query: as soon as the filters
  // drift (status pill, select, search, page size), the chip must stop
  // claiming the view instead of showing a name the list no longer matches.
  useEffect(() => {
    if (!activeView) return;
    const saved = views.find((v) => v.name === activeView);
    if (!saved) {
      setActiveView('');
      return;
    }
    const current = currentViewParams();
    const same = [...new Set([...Object.keys(current), ...Object.keys(saved.params)])]
      .every((key) => (current[key] ?? '') === (saved.params[key] ?? ''));
    if (!same) setActiveView('');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [activeView, views, q, status, priority, clinicFilter, assignee, due, sort, showClosed, size]);

  // Anchor the saved-views menu inside the viewport: measure the trigger, then
  // prefer its inline-end edge, flip to the inline-start edge when that would
  // clip, and clamp as a last resort. Height is capped with internal scroll so
  // the Save row stays reachable on a short screen.
  function positionViewsMenu() {
    const trigger = viewsMenuRef.current;
    if (!trigger) return;
    const rect = trigger.getBoundingClientRect();
    const margin = 8;
    const width = Math.min(288, window.innerWidth - margin * 2);
    const isRtl = getComputedStyle(document.documentElement).direction === 'rtl';
    const endAligned = isRtl ? rect.left : rect.right - width;
    const startAligned = isRtl ? rect.right - width : rect.left;
    const fits = (left: number) => left >= margin && left + width <= window.innerWidth - margin;
    const left = fits(endAligned)
      ? endAligned
      : fits(startAligned)
        ? startAligned
        : Math.min(Math.max(endAligned, margin), window.innerWidth - margin - width);
    const spaceBelow = window.innerHeight - rect.bottom - margin * 2;
    const spaceAbove = rect.top - margin * 2;
    const openAbove = spaceBelow < 220 && spaceAbove > spaceBelow;
    const maxHeight = Math.max(160, Math.min(window.innerHeight - margin * 2, openAbove ? spaceAbove : spaceBelow));
    const top = openAbove
      ? Math.max(margin, rect.top - margin - maxHeight)
      : Math.min(rect.bottom + margin, window.innerHeight - margin - 160);
    setViewsRect({ top, left, width, maxHeight });
  }

  useEffect(() => {
    if (!viewsOpen) {
      setViewsRect(null);
      return;
    }
    positionViewsMenu();
    const update = () => positionViewsMenu();
    window.addEventListener('resize', update);
    window.addEventListener('scroll', update, true);
    return () => {
      window.removeEventListener('resize', update);
      window.removeEventListener('scroll', update, true);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [viewsOpen]);

  useEffect(() => {
    if (!viewsOpen) return;
    const onPointer = (event: PointerEvent) => {
      if (viewsMenuRef.current && !viewsMenuRef.current.contains(event.target as Node)) setViewsOpen(false);
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setViewsOpen(false);
    };
    document.addEventListener('pointerdown', onPointer);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onPointer);
      document.removeEventListener('keydown', onKey);
    };
  }, [viewsOpen]);

  // Bulk selection is page-local: page and filter changes start a fresh set.
  const pageItems = list.data?.items ?? [];
  const allPageSelected = pageItems.length > 0 && pageItems.every((c) => selectedIds.has(c.caseId));
  // Select-all reflects a partial page selection (aria-checked mixed through
  // the native indeterminate flag), so the header never looks "off" while
  // rows are checked.
  useEffect(() => {
    const el = selectAllRef.current;
    if (el) el.indeterminate = selectedIds.size > 0 && !allPageSelected;
  }, [selectedIds, allPageSelected]);
  // A background refresh (e.g. after intake) may drop selected rows; prune so
  // the floating count never claims rows that are no longer on screen.
  useEffect(() => {
    setSelectedIds((prev) => {
      if (prev.size === 0) return prev;
      const visible = new Set(pageItems.map((c) => c.caseId));
      const next = new Set<string>();
      prev.forEach((id) => { if (visible.has(id)) next.add(id); });
      return next.size === prev.size ? prev : next;
    });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [list.data]);
  function toggleRowSelection(caseId: string) {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(caseId)) next.delete(caseId);
      else next.add(caseId);
      return next;
    });
  }
  function togglePageSelection() {
    setSelectedIds((prev) => {
      const next = new Set(prev);
      if (pageItems.every((c) => next.has(c.caseId))) pageItems.forEach((c) => next.delete(c.caseId));
      else pageItems.forEach((c) => next.add(c.caseId));
      return next;
    });
  }

  // Local CSV of exactly the selected visible rows (same approved fields as the
  // filtered server export, no extra round-trip).
  function exportSelectedCsv() {
    const chosen = pageItems.filter((c) => selectedIds.has(c.caseId));
    if (chosen.length === 0) return;
    const header = [t.caseNumber, t.patientRef, t.status, t.priority, t.clinic, t.assignee, t.dueDate];
    const rows = chosen.map((c) => [
      c.caseNumber, c.patientRef, c.status, c.priority,
      c.clinicName, memberName(c.assignedMembershipId), c.dueDate ?? '',
    ]);
    downloadCsvFile('cases-selection.csv', header, rows);
  }

  const advancedFilterCount = [clinicFilter, assignee, due, priority].filter(Boolean).length + (sort !== 'due' ? 1 : 0);
  function dueMeta(c: CaseSummary): { tone: 'err' | 'warn' | 'info'; label: string } | null {
    if (!c.dueDate) return null;
    if (overdueIds.has(c.caseId)) return { tone: 'err', label: t.overdue };
    if (c.dueDate === todayIso) return { tone: 'warn', label: t.dueToday };
    return null;
  }
  function dueCell(c: CaseSummary) {
    const meta = dueMeta(c);
    if (meta) return <Pill tone={meta.tone}>{meta.label}</Pill>;
    if (!c.dueDate) return <span className="text-xs st-faint">—</span>;
    return <span className="tnum text-xs">{formatDateOnly(c.dueDate, lang, { dateStyle: 'medium' })}</span>;
  }

  const showClinicColumn = caseCols.some((col) => col.id === 'clinic');
  const showScheduleColumn = caseCols.some((col) => col.id === 'schedule');
  const showAssigneeColumn = caseCols.some((col) => col.id === 'assignee');
  const showStatusColumn = caseCols.some((col) => col.id === 'status');
  const mobileTextOrder = caseCols
    .map((col) => col.id)
    .filter((id) => id === 'clinic' || id === 'assignee');
  // Desktop column order is exactly the saved workspace order (the column
  // manager promises "which fields show and in what order").
  const orderedColumnIds = caseCols.map((col) => col.id);
  const columnLabels: Record<string, string> = {
    identity: t.caseNumber,
    clinic: t.clinic,
    schedule: t.dueDate,
    assignee: t.assignee,
    status: t.status,
  };
  // Sticky, blurred header inside the table's own scroll region so the column
  // labels stay readable without depending on the app-bar height.
  const thClass = 'sticky top-0 z-[1] border-b border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2.5 text-start text-xs font-semibold st-mute';

  function setLine(index: number, patch: Partial<DraftLine>) {
    setServerFieldErrors([]);
    setLines((prev) => prev.map((l, i) => (i === index ? { ...l, ...patch } : l)));
  }

/** FDI two-digit tooth notation: permanent quadrants 1–4 × teeth 1–8, plus
 *  primary quadrants 5–8 × teeth 1–5. Client-side mirror only — the server
 *  stays authoritative; this gates Continue early with a localized reason. */
function isFdiTooth(raw: string): boolean {
  if (!/^[1-8][0-9]$/.test(raw)) return false;
  const quadrant = Number(raw[0]);
  const tooth = Number(raw[1]);
  if (quadrant >= 1 && quadrant <= 4) return tooth >= 1 && tooth <= 8;
  return tooth >= 1 && tooth <= 5;
}

/** 1-based numbers of exactly-identical draft lines (same item + tooth +
 *  shade + material + quantity). Blank rows are skipped so merely adding a
 *  second line never flags. The server accepts identical lines, so this is a
 *  review-gate warning, never a silent accept — the message names the rows
 *  and both fixes (remove one, change the tooth). */
function duplicateLineNumbers(lines: DraftLine[]): number[] {
  const seen = new Map<string, number>();
  const dup = new Set<number>();
  lines.forEach((l, i) => {
    if (!l.itemId && !l.tooth.trim()) return;
    const key = `${l.itemId}¦${l.tooth.trim().toLowerCase()}¦${l.shade.trim().toLowerCase()}¦${l.material.trim().toLowerCase()}¦${Number(l.quantity)}`;
    const first = seen.get(key);
    if (first === undefined) seen.set(key, i);
    else { dup.add(first + 1); dup.add(i + 1); }
  });
  return [...dup].sort((a, b) => a - b);
}

  function rowErrors(l: DraftLine): string[] {
    const problems: string[] = [];
    if (!l.itemId) problems.push(t.selectItem);
    // FDI two-digit notation: permanent 11–18 / 21–28 / 31–38 / 41–48 and
    // primary 51–55 / 61–65 / 71–75 / 81–85. Anything else is a wrong path
    // with the same localized, actionable message — never a silent accept.
    if (!isFdiTooth(l.tooth.trim())) problems.push(t.pfInvalidTooth);
    if (!l.shade.trim()) problems.push(t.pfMissingShade);
    // Same rule as the API (`InclusiveBetween(1, 32)`): whole pieces only.
    if (!isValidQuantity(Number(l.quantity))) problems.push(t.intakeQuantityRange);
    return problems;
  }

  // Wizard UX: free step-button navigation (no data loss), but Continue
  // validates the current step inline; the review step gates submit on gaps.
  // Step heading is the focus target on step change so keyboard/SR users land
  // on the new step instead of the stale button.
  const [attemptedNext, setAttemptedNext] = useState(false);
  const stepHeadingRef = useRef<HTMLHeadingElement>(null);
  const firstStepRender = useRef(true);
  function focusStepHeading() {
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    stepHeadingRef.current?.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
    stepHeadingRef.current?.focus({ preventScroll: true });
  }
  useEffect(() => {
    if (firstStepRender.current) { firstStepRender.current = false; return; }
    focusStepHeading();
  }, [step]);
  function goStep(next: number) {
    setAttemptedNext(false);
    setStep(next);
  }
  // Per-step reasons (all reused dictionary strings — no new keys): step 0
  // names the missing clinic/patient fields; step 1 rolls every row problem
  // up to one entry per row so Continue explains *why* it stopped.
  const step0Issues: string[] = [];
  if (clinicId === '') step0Issues.push(tx(t.intakeGapMissing, { item: t.clinic }));
  if (patientRef.trim() === '') step0Issues.push(tx(t.intakeGapMissing, { item: t.patientRef }));
  else if (patientRef.trim().length > 100) step0Issues.push(t.intakePatientRefTooLong);
  const step1Issues: string[] = [];
  if (lines.length === 0) step1Issues.push(tx(t.intakeGapMissing, { item: t.caseLines }));
  lines.forEach((l, i) => {
    const problems = rowErrors(l);
    if (problems.length > 0) step1Issues.push(`${t.caseLines} ${i + 1}: ${problems.join(' · ')}`);
  });
  if (lines.length > 64) step1Issues.push(t.intakeTooManyLines);
  {
    const dup = duplicateLineNumbers(lines);
    if (dup.length > 0) step1Issues.push(tx(t.intakeDuplicateLine, { lines: dup.join(', ') }));
  }
  const step0Valid = step0Issues.length === 0;
  const step1Valid = step1Issues.length === 0;
  // Step 2 collects priority/date/note; the only blocking rule is the same
  // "not in the past" rule the server enforces.
  const step2Issues: string[] = [];
  if (dueDatePast) step2Issues.push(t.intakeDueDatePast);
  const step2Valid = step2Issues.length === 0;
  // Rail states: steps 2/3 collect optional/summary data, so review validity is
  // "no gaps left" — the same rule the submit button uses.
  const stepValid = [step0Valid, step1Valid, step2Valid, gaps.length === 0];
  const canContinue = step === 0 ? step0Valid : step === 1 ? step1Valid : step === 2 ? step2Valid : true;
  const continueIssues = step === 0 ? step0Issues : step === 1 ? step1Issues : step === 2 ? step2Issues : [];
  function handleContinue() {
    if (!canContinue) {
      setAttemptedNext(true);
      focusStepHeading();
      return;
    }
    setAttemptedNext(false);
    setStep(step + 1);
  }
  const wizardClinicName = clinics.data?.items.find((c) => c.clinicId === clinicId)?.name ?? '';
  const wizardCatalogName = (itemId: string) =>
    catalog.data?.items.find((c) => c.itemId === itemId)?.name ?? '';
  // Review-step jump targets (reused strings only): clinic/patient gaps go
  // back to step 0, every line gap goes back to step 1.
  const reviewGaps: { label: string; step: number }[] = [];
  if (!clinicId) reviewGaps.push({ label: tx(t.intakeGapMissing, { item: t.clinic }), step: 0 });
  if (!patientRef.trim()) reviewGaps.push({ label: tx(t.intakeGapMissing, { item: t.patientRef }), step: 0 });
  else if (patientRef.trim().length > 100) reviewGaps.push({ label: t.intakePatientRefTooLong, step: 0 });
  if (lines.length === 0) reviewGaps.push({ label: tx(t.intakeGapMissing, { item: t.caseLines }), step: 1 });
  if (lines.some((l) => !l.itemId)) reviewGaps.push({ label: tx(t.intakeGapMissing, { item: t.catalogItem }), step: 1 });
  if (lines.some((l) => !isFdiTooth(l.tooth.trim()))) reviewGaps.push({ label: t.pfInvalidTooth, step: 1 });
  if (lines.some((l) => !l.shade.trim())) reviewGaps.push({ label: tx(t.intakeGapMissing, { item: t.shade }), step: 1 });
  if (lines.some((l) => !isValidQuantity(Number(l.quantity)))) reviewGaps.push({ label: t.intakeQuantityRange, step: 1 });
  if (dueDatePast) reviewGaps.push({ label: t.intakeDueDatePast, step: 2 });
  if (lines.length > 64) reviewGaps.push({ label: t.intakeTooManyLines, step: 1 });
  {
    const dup = duplicateLineNumbers(lines);
    if (dup.length > 0) reviewGaps.push({ label: tx(t.intakeDuplicateLine, { lines: dup.join(', ') }), step: 1 });
  }

  /** ProblemFactory `errors` map (technical property names) → wizard fields.
   *  A rejected submit can then land on the step and control that needs fixing
   *  instead of leaving "check the highlighted fields" with nothing highlighted.
   *  Wording stays the client's localized rule names. */
  function mapServerFieldErrors(err: unknown): ServerFieldError[] {
    if (!(err instanceof ApiError) || !err.problem.errors) return [];
    const out: ServerFieldError[] = [];
    const lineFields: Record<string, { field: string; message: string }> = {
      quantity: { field: 'quantity', message: t.intakeQuantityRange },
      tooth: { field: 'tooth', message: t.pfInvalidTooth },
      shade: { field: 'shade', message: t.pfMissingShade },
      catalogitemid: { field: 'item', message: tx(t.intakeGapMissing, { item: t.catalogItem }) },
    };
    for (const key of Object.keys(err.problem.errors)) {
      const lineKey = /^Lines\[(\d+)\]\.(\w+)$/.exec(key);
      if (lineKey) {
        const hit = lineFields[lineKey[2].toLowerCase()];
        if (hit) out.push({ step: 1, line: Number(lineKey[1]), field: hit.field, message: hit.message });
        continue;
      }
      switch (key.toLowerCase()) {
        case 'clinicid':
          out.push({ step: 0, line: null, field: 'clinic', message: tx(t.intakeGapMissing, { item: t.clinic }) });
          break;
        case 'patientref':
          out.push({ step: 0, line: null, field: 'patientRef', message: tx(t.intakeGapMissing, { item: t.patientRef }) });
          break;
        case 'duedate':
          out.push({ step: 2, line: null, field: 'dueDate', message: t.intakeDueDatePast });
          break;
        case 'lines':
          out.push({ step: 1, line: null, field: 'lines', message: t.intakeTooManyLines });
          break;
        default:
          break;
      }
    }
    return out;
  }
  const serverErrorFor = (field: string, line: number | null = null) =>
    serverFieldErrors.find((e) => e.field === field && e.line === line)?.message;
  // A problem with no field map carries its own (localized) message; show it
  // rather than the generic "check the highlighted fields" line.
  const problemWithoutField =
    error instanceof ApiError &&
    Object.keys(error.problem.errors ?? {}).length === 0 &&
    (error.problem.detail ?? '').trim() !== ''
      ? (error.problem.detail ?? '').trim()
      : '';

  async function create(event: FormEvent) {
    event.preventDefault();
    // Double-submit guard: the review CTA stays mounted while the request is
    // in flight — a second Enter/click must not mint a duplicate case.
    if (busy) return;
    setBusy(true);
    setError(null);
    setServerFieldErrors([]);
    setWarnings([]);
    setCreatedCase(null);
    try {
      const created = await api<{ caseId: string; duplicateWarnings: { caseNumber: string }[] }>(
        `/orgs/${orgId}/cases`,
        {
          method: 'POST',
          body: JSON.stringify({
            clinicId,
            dentistId: null,
            patientRef: patientRef.trim(),
            priority: prio,
            dueDate: dueDate || null,
            notes: notes.trim() || null,
            lines: lines.map((l) => ({
              catalogItemId: l.itemId,
              // The value validated (and shown) is the trimmed FDI code: padded
              // input must never travel to the API.
              tooth: l.tooth.trim(),
              shade: l.shade.trim(),
              material: l.material.trim() || null,
              quantity: Number(l.quantity),
              notes: null,
            })),
          }),
        },
      );
      setWarnings(created.duplicateWarnings ?? []);
      // The create response carries the id, not the number: read the record
      // once for the number the confirmation names. A failed read still leaves
      // the case created, so the link is shown either way.
      let caseNumber = '';
      try {
        const fresh = await api<{ caseNumber: string }>(`/cases/${created.caseId}`);
        caseNumber = fresh.caseNumber ?? '';
      } catch {
        /* keep the confirmation without a number rather than hiding it */
      }
      setCreatedCase({ caseId: created.caseId, caseNumber });
      // A new case starts from a clean draft: drop the tab copy and suppress the
      // one write the reset below would otherwise trigger. Clinic/priority stay
      // as a convenience for filing the next case from the same lab.
      skipDraftWriteRef.current = true;
      clearIntakeDraft(orgId);
      setPatientRef('');
      setNotes('');
      setDueDate('');
      setLines([{ itemId: '', tooth: '', shade: '', material: '', quantity: 1 }]);
      setAttemptedNext(false);
      setStep(0);
      // Default sort is due date, so a case with a later (or absent) due date
      // can land on a page the user is not looking at: clear the filters and
      // return to page 1 so the new row is where they left off.
      resetFilters();
      list.refresh();
    } catch (err) {
      setError(err);
      const fieldErrors = mapServerFieldErrors(err);
      setServerFieldErrors(fieldErrors);
      // Jump to the earliest step that owns a named field, so the inline
      // message (and aria-invalid) is visible without guessing.
      if (fieldErrors.length > 0) {
        const target = [...fieldErrors].sort((a, b) => a.step - b.step)[0];
        setAttemptedNext(false);
        setStep(target.step);
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <Page
      title={t.cases}
      eyebrow={t.navGroupCases}
      description={<span className="tnum">{tx(t.totalCount, { count: list.data ? formatCount(list.data.total, lang) : '—' })}</span>}
      actions={(
        <span className="flex flex-wrap items-center gap-2">
          {canCreate ? (
            <Button
              type="button"
              onClick={() => {
                const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
                document.getElementById('case-new')?.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
              }}
            >
              {t.newCase} <FwdArrow />
            </Button>
          ) : null}
          <LearnLink orgId={orgId ?? ''} journey="cases" />
        </span>
      )}
    >
      <div className="flex flex-col gap-4">
        {canCreate ? (
        <Section title={t.newCase} hint={t.caseNumber} anchor="case-new">
          {/* G07: only the review step is a form — navigation buttons can never
              submit, and Enter outside review has no form to submit. */}
          <div className="flex max-w-3xl flex-col gap-4">
            {/* Progress rail: numbered chips on a connector line. Free navigation
                across steps with no data loss; Continue still validates the
                current step inline and the review step gates submit on gaps. */}
            <nav aria-label={t.newCase}>
              <ol className="grid grid-cols-2 gap-y-3 sm:grid-cols-4">
                {stepTitles.map((title, i) => {
                  const current = i === step;
                  const complete = i < step;
                  const invalid = !stepValid[i] && (complete || (current && attemptedNext));
                  const warn = current && gaps.length > 0 && i === 3;
                  return (
                    <li key={title} className="relative flex min-w-0 flex-col items-center">
                      {i < stepTitles.length - 1 ? (
                        <span
                          aria-hidden
                          className={cn(
                            'absolute top-[1.375rem] start-[calc(50%+1.5rem)] hidden h-0.5 w-[calc(50%-1.5rem)] rounded-full sm:block',
                            complete ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]',
                          )}
                        />
                      ) : null}
                      {i > 0 ? (
                        <span
                          aria-hidden
                          className={cn(
                            'absolute top-[1.375rem] end-[calc(50%+1.5rem)] hidden h-0.5 w-[calc(50%-1.5rem)] rounded-full sm:block',
                            complete || current ? 'bg-[var(--accent)]' : 'bg-[var(--border-strong)]',
                          )}
                        />
                      ) : null}
                      <button
                        type="button"
                        onClick={() => goStep(i)}
                        aria-current={current ? 'step' : undefined}
                        className={cn(
                          'relative z-10 flex min-h-[44px] w-full flex-col items-center gap-1.5 rounded-[var(--r-md)] px-1 pb-1 pt-1 text-center transition-colors',
                          'cursor-pointer hover:bg-[var(--surface-tint)]',
                        )}
                      >
                        <span
                          aria-hidden
                          className={cn(
                            'tnum inline-flex h-9 w-9 items-center justify-center rounded-full border text-sm font-bold',
                            'border-[var(--border-strong)] bg-[var(--surface)] text-[var(--ink-3)]',
                            complete && 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]',
                            current && 'border-transparent bg-[var(--accent)] text-[var(--on-accent)] ring-4 ring-[var(--accent-soft)]',
                            invalid && 'border-[var(--err)] bg-[var(--err-soft)] text-[var(--err)] ring-2 ring-[var(--err-soft)]',
                            warn && 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--warn)] ring-2 ring-[var(--warn-soft)]',
                          )}
                        >
                          {complete && !invalid ? <Check className="h-4 w-4" /> : i + 1}
                        </span>
                        <span
                          dir="auto"
                          className={cn(
                            'min-w-0 text-[0.75rem] leading-tight',
                            current ? 'font-semibold text-[var(--ink)]' : complete ? 'text-[var(--ink-2)]' : 'st-faint',
                          )}
                        >
                          {title}
                        </span>
                      </button>
                    </li>
                  );
                })}
              </ol>
            </nav>

            {/* One card per step: title, what it covers, then its fields. */}
            <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]">
              <header className="flex flex-wrap items-start justify-between gap-2 rounded-t-[var(--r-lg)] border-b border-[var(--border)] bg-[var(--surface-tint)] px-4 py-3">
                <div className="min-w-0">
                  <h3 ref={stepHeadingRef} tabIndex={-1} className="text-sm font-semibold">
                    {stepTitles[step]}
                  </h3>
                  <p dir="auto" className="mt-0.5 text-xs st-mute">{stepDescriptions[step]}</p>
                </div>
                <div className="flex shrink-0 items-center gap-2">
                  {hasDraftContent ? (
                    <UiButton type="button" variant="ghost" size="sm" onClick={startOver} className="text-xs">
                      {t.intakeStartOver}
                    </UiButton>
                  ) : null}
                  <span className="tnum shrink-0 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1 text-[0.6875rem] font-semibold st-mute">
                    {tx(t.intakeStepOf, { n: formatCount(step + 1, lang), total: formatCount(stepTitles.length, lang) })}
                  </span>
                </div>
              </header>
              <div className="flex flex-col gap-3 p-4">
            {attemptedNext && !canContinue ? (
              <div role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm st-err">
                <p>{t.errValidation}</p>
                {continueIssues.length > 0 ? (
                  <ul className="mt-1.5 flex flex-col gap-1 text-xs">
                    {continueIssues.map((issue) => (
                      <li key={issue} dir="auto">· {issue}</li>
                    ))}
                  </ul>
                ) : null}
              </div>
            ) : null}
            {step < 3 ? (
            <motion.div key={step} {...stepMotionProps(!!reduceMotion)} className="flex flex-col gap-3">
            {step === 0 ? (
              <div className="grid gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4 md:grid-cols-2">
                <Field label={t.clinic}>
                  <Select
                    value={clinicId}
                    onChange={(e) => { setServerFieldErrors([]); setClinicId(e.target.value); }}
                    required
                    aria-invalid={(attemptedNext && clinicId === '') || !!serverErrorFor('clinic')}
                  >
                    <option value="">{t.search}…</option>
                    {(clinics.data?.items ?? []).map((c) => (
                      <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
                    ))}
                  </Select>
                  {clinics.data && clinics.data.items.length === 0 ? (
                    <p className="mt-1 text-xs st-faint">{t.noClinicsYet}</p>
                  ) : null}
                  {serverErrorFor('clinic') ? (
                    <p role="alert" className="form-feedback text-xs st-err">{serverErrorFor('clinic')}</p>
                  ) : attemptedNext && clinicId === '' ? (
                    <p role="alert" className="form-feedback text-xs st-err">{tx(t.intakeGapMissing, { item: t.clinic })}</p>
                  ) : null}
                </Field>
                <Field label={t.patientRef}>
                  <TextInput
                    value={patientRef}
                    onChange={(e) => { setServerFieldErrors([]); setPatientRef(e.target.value); }}
                    required
                    maxLength={100}
                    aria-invalid={(attemptedNext && patientRef.trim() === '') || !!serverErrorFor('patientRef')}
                  />
                  {serverErrorFor('patientRef') ? (
                    <p role="alert" className="form-feedback text-xs st-err">{serverErrorFor('patientRef')}</p>
                  ) : attemptedNext && patientRef.trim() === '' ? (
                    <p role="alert" className="form-feedback text-xs st-err">{tx(t.intakeGapMissing, { item: t.patientRef })}</p>
                  ) : null}
                </Field>
              </div>
            ) : null}
            {step === 1 ? (
              <div className="flex flex-col gap-2.5">
                <p className="flex items-center gap-1.5 text-[0.8125rem] font-semibold">
                  {t.caseLines}
                  <span className="tnum rounded-[var(--r-pill)] bg-[var(--surface-tint)] px-2 py-0.5 text-[0.6875rem] font-bold st-mute">{formatCount(lines.length, lang)}</span>
                </p>
                <ul className="flex flex-col gap-2">
                  {lines.map((l, i) => {
                    const problems = rowErrors(l);
                    const serverProblems = serverFieldErrors
                      .filter((e) => e.line === i)
                      .map((e) => e.message)
                      .filter((m) => !problems.includes(m));
                    const lineProblems = [...problems, ...serverProblems];
                    const quantityValid = isValidQuantity(Number(l.quantity));
                    return (
                    <li key={i} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                      <div className="flex items-center justify-between gap-2 pb-2">
                        <p className="flex min-w-0 items-center gap-1.5 text-xs font-semibold st-mute">
                          <span aria-hidden className="tnum inline-flex h-5 min-w-5 items-center justify-center rounded-[var(--r-pill)] bg-[var(--surface)] px-1.5 text-[0.6875rem] font-bold">{formatCount(i + 1, lang)}</span>
                          <span className="truncate">{t.caseLines}</span>
                        </p>
                        <UiButton
                          type="button"
                          variant="ghost"
                          size="sm"
                          disabled={busy || lines.length <= 1}
                          onClick={() => setLines((prev) => prev.filter((_, j) => j !== i))}
                          aria-label={`${t.remove} ${formatCount(i + 1, lang)}`}
                          className="shrink-0 text-[var(--ink-2)] hover:bg-[var(--err-soft)] hover:text-[var(--err)] max-sm:min-w-[44px] max-sm:px-0"
                        >
                          <Trash2 className="h-4 w-4" aria-hidden />
                          <span className="hidden sm:inline">{t.remove}</span>
                        </UiButton>
                      </div>
                      <div role="group" aria-label={`${t.caseLines} ${formatCount(i + 1, lang)}`} className="grid grid-cols-2 gap-2 sm:grid-cols-7">
                        <LineIsland label={t.catalogItem} className="col-span-2">
                          <select value={l.itemId} onChange={(e) => setLine(i, { itemId: e.target.value })} required className={islandInput}>
                            <option value="">—</option>
                            {(catalog.data?.items ?? []).map((c) => (
                              <option key={c.itemId} value={c.itemId}>{c.code} · {c.name}</option>
                            ))}
                          </select>
                        </LineIsland>
                        <LineIsland label={t.tooth}>
                          <input dir="ltr" className={cn(islandInput, 'tnum')} placeholder="11–48 · 51–85" value={l.tooth} onChange={(e) => setLine(i, { tooth: e.target.value })} required maxLength={2} aria-invalid={attemptedNext && (!l.tooth.trim() || !isValidFdiTooth(l.tooth.trim())) ? true : undefined} aria-describedby={`tooth-hint-${i}`} />
                          <span id={`tooth-hint-${i}`} className="sr-only">FDI 11–48 · 51–85</span>
                        </LineIsland>
                        <LineIsland label={t.shade}>
                          <input dir="ltr" className={cn(islandInput, 'tnum')} placeholder="A2" value={l.shade} onChange={(e) => setLine(i, { shade: e.target.value })} required maxLength={50} />
                        </LineIsland>
                        <LineIsland label={t.material} className="col-span-2">
                          <input className={islandInput} value={l.material} onChange={(e) => setLine(i, { material: e.target.value })} maxLength={100} />
                        </LineIsland>
                        <LineIsland label={t.quantity} className="col-span-2 sm:col-span-1">
                          <input
                            dir="ltr"
                            className={cn(islandInput, 'tnum')}
                            type="number"
                            min={1}
                            max={32}
                            step={1}
                            inputMode="numeric"
                            value={l.quantity}
                            aria-invalid={!quantityValid}
                            onChange={(e) => setLine(i, { quantity: Number(e.target.value) })}
                          />
                        </LineIsland>
                      </div>
                      {lineProblems.length > 0 ? (
                        <ul role="status" aria-label={`${t.catalogItem} ${formatCount(i + 1, lang)}`} className="mt-2 flex flex-wrap gap-x-3 gap-y-1 text-xs st-err">
                          {lineProblems.map((p) => (
                            <li key={p} dir="auto">· {p}</li>
                          ))}
                        </ul>
                      ) : null}
                    </li>
                    );
                  })}
                  <li>
                    <UiButton
                      type="button"
                      variant="outline"
                      disabled={busy || lines.length >= 64}
                      title={lines.length >= 64 ? t.intakeTooManyLines : undefined}
                      onClick={() => setLines((prev) => (prev.length >= 64 ? prev : [...prev, { itemId: '', tooth: '', shade: '', material: '', quantity: 1 }]))}
                      className="w-full border-dashed text-[var(--ink-2)]"
                    >
                      <Plus className="h-4 w-4" aria-hidden />
                      {t.addLine}
                    </UiButton>
                    {lines.length > 64 ? (
                      <p role="status" className="form-feedback mt-1.5" data-kind="error">
                        {t.intakeTooManyLines}
                      </p>
                    ) : null}
                  </li>
                </ul>
              </div>
            ) : null}
            {step === 2 ? (
              <div className="flex flex-col gap-3">
                <div className="grid gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4 md:grid-cols-2">
                  <Field label={t.priority}>
                    <Select value={prio} onChange={(e) => setPrio(e.target.value)}>
                      <option value="Normal">{t.normal}</option>
                      <option value="Rush">{t.rush}</option>
                    </Select>
                  </Field>
                  <DueDatePicker
                    label={t.dueDate}
                    value={dueDate}
                    min={todayIso}
                    error={serverErrorFor('dueDate') ?? (dueDatePast ? t.intakeDueDatePast : undefined)}
                    onChange={(next) => { setServerFieldErrors([]); setDueDate(next); }}
                  />
                </div>
                <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 sm:p-4">
                  <Field label={t.note}>
                    <TextInput value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={2000} />
                  </Field>
                </div>
              </div>
            ) : null}
            </motion.div>
            ) : null}
            {step === 3 ? (
              <form onSubmit={create} className="flex flex-col gap-3">
                <motion.div key="review" {...stepMotionProps(!!reduceMotion)} className="flex flex-col gap-3">
                  <div className="grid gap-2.5 sm:grid-cols-2">
                    <ReviewCard title={`${t.clinic} · ${t.patientRef}`} editLabel={t.edit} onEdit={() => goStep(0)}>
                      <dl className="grid min-w-0 grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 text-sm">
                        <dt className="st-mute">{t.clinic}</dt>
                        <dd dir="auto" className="min-w-0 break-words">{wizardClinicName || '—'}</dd>
                        <dt className="st-mute">{t.patientRef}</dt>
                        <dd className="tnum min-w-0 break-words">{patientRef || '—'}</dd>
                      </dl>
                    </ReviewCard>
                    <ReviewCard title={`${t.priority} · ${t.dueDate}`} editLabel={t.edit} onEdit={() => goStep(2)}>
                      <dl className="grid min-w-0 grid-cols-[auto_minmax(0,1fr)] gap-x-3 gap-y-1 text-sm">
                        <dt className="st-mute">{t.priority}</dt>
                        <dd dir="auto">{prio === 'Rush' ? t.rush : t.normal}</dd>
                        <dt className="st-mute">{t.dueDate}</dt>
                        <dd className="tnum">{dueDate ? formatDateOnly(dueDate, lang, { dateStyle: 'medium' }) : '—'}</dd>
                        <dt className="st-mute">{t.note}</dt>
                        <dd dir="auto" className="min-w-0 break-words">{notes || '—'}</dd>
                      </dl>
                    </ReviewCard>
                    <ReviewCard title={t.caseLines} editLabel={t.edit} onEdit={() => goStep(1)} className="sm:col-span-2">
                      {lines.length === 0 ? (
                        <p className="text-sm st-mute">—</p>
                      ) : (
                        <ul className="flex flex-col gap-1.5">
                          {lines.map((l, i) => (
                            <li key={i} className="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-sm">
                              <span aria-hidden className="tnum inline-flex h-5 min-w-5 items-center justify-center rounded-[var(--r-pill)] bg-[var(--surface)] px-1.5 text-[0.6875rem] font-bold st-mute">{formatCount(i + 1, lang)}</span>
                              <bdi className="min-w-0 break-words">{wizardCatalogName(l.itemId) || '—'}</bdi>
                              <span aria-hidden className="text-[0.625rem] st-faint">·</span>
                              <span dir="ltr" className="tnum">{l.tooth.trim() || '—'}</span>
                              <span aria-hidden className="text-[0.625rem] st-faint">·</span>
                              <span dir="ltr" className="tnum">{l.shade || '—'}</span>
                              {l.material.trim() ? (
                                <>
                                  <span aria-hidden className="text-[0.625rem] st-faint">·</span>
                                  <span dir="auto" className="min-w-0 break-words">{t.material}: {l.material.trim()}</span>
                                </>
                              ) : null}
                              <span aria-hidden className="text-[0.625rem] st-faint">×</span>
                              <span className="tnum">{formatCount(l.quantity, lang)}</span>
                            </li>
                          ))}
                        </ul>
                      )}
                    </ReviewCard>
                  </div>
                  {gaps.length > 0 ? (
                    <div role="status" className="rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3">
                      <p className="text-sm font-medium st-warn">{tx(t.intakeGaps, { count: formatCount(gaps.length, lang) })}</p>
                      <ul className="mt-2 flex flex-wrap gap-1.5">
                        {reviewGaps.map((g) => (
                          <li key={g.label} className="max-w-full">
                            <UiButton
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => goStep(g.step)}
                              title={stepTitles[g.step]}
                              className="max-w-full border-[var(--warn)] bg-[var(--surface)] text-[var(--ink)]"
                            >
                              <span dir="auto" className="truncate">{g.label}</span>
                              <ArrowUpRight className="h-3.5 w-3.5 shrink-0 rtl:-scale-x-100" aria-hidden />
                            </UiButton>
                          </li>
                        ))}
                      </ul>
                    </div>
                  ) : null}
                </motion.div>
                <div className="sticky bottom-[calc(6rem+env(safe-area-inset-bottom,0px))] z-20 mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] bg-[var(--surface)] px-3 py-3 shadow-[var(--shadow-2)] md:bottom-0 md:pb-[max(0.75rem,env(safe-area-inset-bottom))]">
                  <UiButton type="button" variant="secondary" disabled={busy} onClick={() => goStep(step - 1)} className="max-sm:flex-1">
                    {t.intakeBack}
                  </UiButton>
                  <UiButton type="submit" disabled={busy || gaps.length > 0} className="max-sm:flex-1">
                    {t.submitCase}
                  </UiButton>
                </div>
              </form>
            ) : (
              <div className="sticky bottom-[calc(6rem+env(safe-area-inset-bottom,0px))] z-20 mt-1 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] bg-[var(--surface)]/95 pt-3 pb-3 md:bottom-0 md:pb-[max(0.75rem,env(safe-area-inset-bottom))]">
                <UiButton type="button" variant="secondary" disabled={busy || step === 0} onClick={() => goStep(step - 1)} className="max-sm:flex-1">
                  {t.intakeBack}
                </UiButton>
                <UiButton type="button" disabled={busy} onClick={handleContinue} className="max-sm:flex-1">
                  {t.intakeContinue}
                </UiButton>
              </div>
            )}
              </div>
            </div>
          </div>
          {createdCase ? (
            <div
              role="status"
              className="mt-2 flex flex-wrap items-center gap-x-2 gap-y-1 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] p-3 text-sm st-ok"
            >
              <Check className="h-4 w-4 shrink-0" aria-hidden />
              {createdCase.caseNumber ? (
                <span className="tnum" dir="auto">{tx(t.caseCreatedOk, { number: createdCase.caseNumber })}</span>
              ) : null}
              <Link
                to={`/org/${orgId}/cases/${createdCase.caseId}`}
                className="font-semibold underline decoration-dotted underline-offset-4 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
              >
                {t.openCase}
              </Link>
            </div>
          ) : null}
          {warnings.length > 0 ? (
            <p role="status" className="mt-2 rounded-[var(--r-md)] bg-[var(--warn-soft)] p-3 text-sm st-warn">
              {t.duplicateWarning} ({warnings.map((w) => w.caseNumber).join(', ')})
            </p>
          ) : null}
          {error ? (
            <div ref={createErrorRef} tabIndex={-1} className="mt-2 outline-none">
              {problemWithoutField ? (
                <p role="alert" className="rounded-[var(--r-md)] border border-[var(--err)] bg-[var(--err-soft)] p-3 text-sm st-err">
                  {problemWithoutField}
                </p>
              ) : (
                <ErrorBox error={error} />
              )}
            </div>
          ) : null}
        </Section>
        ) : null}

        <Section
          title={t.cases}
          hint={t.search}
          action={
            <label className="flex min-h-[44px] items-center gap-2 text-xs st-mute">
              <input type="checkbox" checked={showClosed} onChange={(e) => {
                const next = e.target.checked;
                setShowClosed(next);
                commitFilters(1, { includeClosed: next });
              }} className="h-4 w-4 accent-[var(--accent)]" />
              {t.showClosed}
            </label>
          }
        >
          <div className="mb-3 flex flex-col gap-3">
            {/* Toolbar: two-column grid on phones (search full width, then
                paired controls) so every action keeps a >=44px target at
                320px; reverts to the single wrapping row from sm up. */}
            <div className="grid grid-cols-2 items-center gap-2 sm:flex sm:flex-wrap">
              <form
                role="search"
                className="relative col-span-2 min-w-0 sm:min-w-[13rem] sm:flex-1"
                onSubmit={(e) => {
                  e.preventDefault();
                  commitFilters(1);
                }}
              >
                <button
                  type="submit"
                  aria-label={t.search}
                  title={t.search}
                  className="absolute inset-y-0 start-0 my-auto flex h-11 w-11 items-center justify-center rounded-full text-[var(--ink-3)] transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]"
                >
                  <Search aria-hidden className="h-4 w-4" />
                </button>
                <input
                  type="search"
                  value={q}
                  onChange={(e) => setQ(e.target.value)}
                  aria-label={t.search}
                  placeholder={`${t.search}…`}
                  className="h-11 w-full rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] ps-11 pe-11 text-sm text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors placeholder:text-[var(--ink-3)] focus:border-[var(--accent)] [&::-webkit-search-cancel-button]:hidden"
                />
                {q ? (
                  <button
                    type="button"
                    onClick={() => {
                      setQ('');
                      commitFilters(1, { q: '' });
                    }}
                    aria-label={t.clearFilter}
                    title={t.clearFilter}
                    className="absolute inset-y-0 end-0 my-auto flex h-11 w-11 items-center justify-center rounded-full st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)]"
                  >
                    <X aria-hidden className="h-4 w-4" />
                  </button>
                ) : null}
              </form>

              <div ref={viewsMenuRef} className="relative min-w-0">
                <UiButton
                  type="button"
                  variant="outline"
                  aria-haspopup="menu"
                  aria-expanded={viewsOpen}
                  onClick={() => setViewsOpen((v) => !v)}
                  title={activeView || t.savedViews}
                  className="w-full min-w-0 justify-between gap-1.5 rounded-[var(--r-pill)] px-2 max-[640px]:min-h-11 sm:w-auto sm:justify-center sm:gap-2 sm:px-3.5"
                >
                  <Bookmark aria-hidden className="h-4 w-4 shrink-0" />
                  <span className="min-w-0 flex-1 truncate text-start sm:flex-none">{activeView || t.savedViews}</span>
                  <ChevronDown aria-hidden className={cn('h-4 w-4 shrink-0 transition-transform', viewsOpen && 'rotate-180')} />
                </UiButton>
                {viewsOpen && viewsRect ? (
                  <div
                    role="menu"
                    aria-label={t.savedViews}
                    style={{
                      position: 'fixed',
                      top: viewsRect.top,
                      left: viewsRect.left,
                      width: viewsRect.width,
                      maxHeight: viewsRect.maxHeight,
                    }}
                    className="z-[var(--z-popover)] overflow-y-auto overscroll-contain rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-elevated)] p-2 shadow-[var(--shadow-2)]"
                  >
                    <p className="px-1.5 pb-1.5 text-[0.6875rem] font-semibold st-faint">{t.localViews}</p>
                    {views.length === 0 ? (
                      <p className="px-1.5 py-1.5 text-xs st-mute">{t.noSavedViews}</p>
                    ) : views.map((v) => (
                      <button
                        key={v.name}
                        type="button"
                        role="menuitemradio"
                        aria-checked={activeView === v.name}
                        onClick={() => {
                          setActiveView(v.name);
                          applyView(v.params);
                          setViewsOpen(false);
                        }}
                        className="flex min-h-[44px] w-full items-center justify-between gap-2 rounded-[var(--r-sm)] px-2 py-2 text-start text-sm transition-colors hover:bg-[var(--surface-tint)]"
                      >
                        <span className="flex min-w-0 items-center gap-2">
                          <span className="truncate">{v.name}</span>
                          {defaultView === v.name ? (
                            <span className="shrink-0 rounded-full bg-[var(--accent-soft)] px-1.5 text-[0.6875rem] font-semibold text-[var(--accent-ink)]">{t.wsIsDefault}</span>
                          ) : null}
                        </span>
                        {activeView === v.name ? <Check aria-hidden className="h-4 w-4 shrink-0 text-[var(--accent)]" /> : null}
                      </button>
                    ))}
                    <div className="mt-2 flex items-center gap-1.5 border-t border-[var(--border)] pt-2">
                      <input
                        value={viewName}
                        maxLength={CASE_VIEW_NAME_LIMIT}
                        onChange={(e) => setViewName(e.target.value)}
                        aria-label={t.saveCurrentView}
                        placeholder={t.saveCurrentView}
                        className="h-11 min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 text-xs text-[var(--ink)] outline-none focus:border-[var(--accent)] sm:h-9"
                      />
                      <UiButton type="button" size="sm" disabled={!viewName.trim()} onClick={saveView} className="shrink-0">
                        {t.save}
                      </UiButton>
                    </div>
                    {activeView ? (
                      <div className="mt-1.5 flex flex-wrap gap-1">
                        <UiButton type="button" variant="ghost" size="sm" onClick={toggleDefaultView} aria-pressed={defaultView === activeView}>
                          {defaultView === activeView ? t.wsIsDefault : t.wsSetDefault}
                        </UiButton>
                        <UiButton type="button" variant="ghost" size="sm" onClick={removeView}>
                          {t.deleteView}
                        </UiButton>
                      </div>
                    ) : null}
                    <p className="mt-1.5 px-1.5 text-[0.6875rem] st-faint">{t.localViewsHint}</p>
                  </div>
                ) : null}
              </div>

              <UiButton
                type="button"
                variant={moreOpen ? 'secondary' : 'outline'}
                onClick={() => setMoreOpen((v) => !v)}
                aria-expanded={moreOpen}
                aria-controls="case-more-filters"
                className="w-full min-w-0 justify-between gap-1.5 rounded-[var(--r-pill)] px-2 max-[640px]:min-h-11 sm:w-auto sm:justify-center sm:gap-2 sm:px-3.5"
              >
                <SlidersHorizontal aria-hidden className="h-4 w-4 shrink-0" />
                <span className="min-w-0 flex-1 truncate text-start sm:flex-none">{t.filters}</span>
                {advancedFilterCount > 0 ? (
                  <span className="tnum inline-flex min-w-5 shrink-0 items-center justify-center rounded-full bg-[var(--accent)] px-1.5 text-[0.6875rem] font-bold text-[var(--on-accent)]">
                    {formatCount(advancedFilterCount, lang)}
                  </span>
                ) : null}
                <ChevronDown aria-hidden className={cn('h-4 w-4 shrink-0 transition-transform', moreOpen && 'rotate-180')} />
              </UiButton>

              <UiButton
                type="button"
                variant="outline"
                disabled={exportBusy || pageItems.length === 0}
                onClick={() => void exportCasesCsv()}
                title={t.wsExportHint}
                className="w-full min-w-0 gap-1.5 rounded-[var(--r-pill)] px-2 max-[640px]:min-h-11 sm:w-auto sm:gap-2 sm:px-3.5"
              >
                <Download aria-hidden className="h-4 w-4 shrink-0" />
                <span className="truncate">{exportBusy ? t.loading : t.wsExport}</span>
              </UiButton>

              {/* Columns trigger + result count share the last phone cell;
                  `sm:contents` restores them as direct toolbar items on wider
                  screens without changing the DOM roles. */}
              <div className="flex min-w-0 items-center justify-between gap-2 sm:contents">
                <UiButton
                  type="button"
                  variant="ghost"
                  onClick={() => setColsOpen((v) => !v)}
                  aria-expanded={colsOpen}
                  aria-label={t.wsCustomize}
                  title={t.wsCustomize}
                  className="gap-2 rounded-[var(--r-pill)] max-[640px]:min-h-11 max-[640px]:min-w-11 max-sm:flex-1 max-sm:justify-center max-sm:border max-sm:border-[var(--border)]"
                >
                  <Columns3 aria-hidden className="h-4 w-4 shrink-0" />
                  <span className="hidden lg:inline">{t.wsColumns}</span>
                </UiButton>

                <span className="tnum shrink-0 text-xs st-faint" role="status">
                  {list.data ? formatCount(list.data.total, lang) : '—'}
                </span>
              </div>
            </div>

            {/* Status pills: one tap, same `status` URL param. */}
            <div className="flex flex-wrap items-center gap-1.5">
              <div role="group" aria-label={t.status} className="flex flex-wrap items-center gap-1.5">
                {[
                  { value: '', label: t.allStatuses },
                  { value: 'Draft', label: t.stDraft },
                  { value: 'Submitted', label: t.stSubmitted },
                  { value: 'Accepted', label: t.stAccepted },
                  { value: 'Rejected', label: t.stRejected },
                  { value: 'Cancelled', label: t.stCancelled },
                  { value: 'Completed', label: t.taskCompleted },
                ].map((option) => {
                  const isActive = status === option.value;
                  return (
                    <button
                      key={option.value || 'all'}
                      type="button"
                      aria-pressed={isActive}
                      onClick={() => applySelect({ status: option.value })}
                      className={cn(
                        'min-h-[44px] cursor-pointer rounded-[var(--r-pill)] border px-2.5 text-xs font-semibold transition-colors sm:px-3 xl:min-h-[36px]',
                        isActive
                          ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]'
                          : 'border-[var(--border)] bg-[var(--surface)] st-mute hover:border-[var(--accent)] hover:text-[var(--ink)]',
                      )}
                    >
                      {option.label}
                    </button>
                  );
                })}
              </div>
              {hasActiveFilters ? (
                <button
                  type="button"
                  onClick={resetFilters}
                  className="ms-auto inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-pill)] px-2.5 text-xs font-semibold st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] xl:min-h-[36px]"
                >
                  <X aria-hidden className="h-3.5 w-3.5" />
                  {t.clearFilters}
                </button>
              ) : null}
            </div>

            {/* Everything else hides behind one disclosure; selects still apply
                immediately, exactly like the previous flat form. */}
            {moreOpen ? (
              <div
                id="case-more-filters"
                className="grid gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 [&>*]:min-w-0 sm:grid-cols-2 sm:p-4 lg:grid-cols-4"
              >
                <Field label={t.clinic}>
                  <Select value={clinicFilter} onChange={(e) => applySelect({ clinicId: e.target.value })}>
                    <option value="">{t.allClinics}</option>
                    {(clinics.data?.items ?? []).map((c) => (
                      <option key={c.clinicId} value={c.clinicId}>{c.name}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.assignee}>
                  <Select value={assignee} onChange={(e) => applySelect({ assignedTo: e.target.value })}>
                    <option value="">{t.anyone}</option>
                    <option value="me">{t.assignedToMe}</option>
                    <option value="unassigned">{t.unassigned}</option>
                    {assignee && assignee !== 'me' && assignee !== 'unassigned' ? (
                      <option value={assignee}>{memberName(assignee)}</option>
                    ) : null}
                  </Select>
                </Field>
                <Field label={t.dueDate}>
                  {/* Server-supported due windows only (overdue | today | week);
                      a free calendar range would need a new API contract, so the
                      presets stay the single source of truth here. */}
                  <Select value={due} onChange={(e) => applySelect({ due: e.target.value })}>
                    <option value="">{t.anyTime}</option>
                    <option value="overdue">{t.overdue}</option>
                    <option value="today">{t.dueToday}</option>
                    <option value="week">{t.dueWeek}</option>
                  </Select>
                </Field>
                <Field label={t.priority}>
                  <Select value={priority} onChange={(e) => applySelect({ priority: e.target.value })}>
                    <option value="">—</option>
                    <option value="Normal">{t.normal}</option>
                    <option value="Rush">{t.rush}</option>
                  </Select>
                </Field>
                <Field label={t.sortBy}>
                  <Select value={sort} onChange={(e) => applySelect({ sort: e.target.value })}>
                    <option value="due">{t.sortDue}</option>
                    <option value="created">{t.sortCreated}</option>
                    <option value="number">{t.sortNumber}</option>
                  </Select>
                </Field>
                <div className="grid grid-cols-2 gap-2 sm:col-span-2 sm:flex sm:items-center sm:justify-end lg:col-span-3">
                  <UiButton type="button" variant="ghost" onClick={resetFilters} disabled={!hasActiveFilters}>
                    {t.resetFilters}
                  </UiButton>
                  <UiButton type="button" onClick={() => commitFilters(1)}>
                    {t.apply}
                  </UiButton>
                </div>
              </div>
            ) : null}
            {exportError ? <ErrorBox error={exportError} /> : null}
            {colsOpen ? (
              <ColumnManager
                columns={CASE_COLUMNS}
                visibleIds={caseCols.map((c) => c.id)}
                onChange={(ids) => {
                  writeWorkspaceLayout('cases', { v: WORKSPACE_LAYOUT_VERSION, columns: ids });
                  setColsTick((n) => n + 1);
                }}
                onReset={() => {
                  resetWorkspaceLayout('cases');
                  setColsTick((n) => n + 1);
                }}
              />
            ) : null}
          </div>
          {list.loading ? (
            <div role="status" aria-label={t.loading} className="flex flex-col gap-2">
              {[0, 1, 2, 3, 4].map((i) => (
                <div
                  key={i}
                  className="h-14 animate-pulse rounded-[var(--r-md)] bg-[var(--surface-tint)]"
                  style={{ opacity: 1 - i * 0.15 }}
                />
              ))}
            </div>
          ) : list.error ? (
            <ErrorBox error={list.error} onRetry={list.refresh} />
          ) : pageItems.length === 0 ? (
            <div className="flex flex-col items-center justify-center gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-10 text-center">
              <Inbox aria-hidden className="h-7 w-7 text-[var(--ink-3)]" />
              <p className="max-w-md text-sm st-mute" role="status">{!permsReady ? t.loading : !canCreate ? t.noCasesPermission : hasActiveFilters ? t.noCasesMatch : t.noCasesYet}</p>
              {hasActiveFilters ? (
                <UiButton type="button" variant="secondary" size="sm" className="min-h-[44px]" onClick={resetFilters}>
                  {t.resetFilters}
                </UiButton>
              ) : null}
            </div>
          ) : (
            <>
              {/* Desktop: crisp table, sticky blurred header, quiet row actions. */}
              <div className="hidden max-h-[70vh] overflow-auto rounded-[var(--r-md)] border border-[var(--border)] md:block">
                <table className="w-full border-separate border-spacing-0 text-sm">
                  <caption className="sr-only">{t.cases}</caption>
                  <thead>
                    <tr>
                      <th scope="col" className={`${thClass} w-10`}>
                        <input
                          ref={selectAllRef}
                          type="checkbox"
                          checked={allPageSelected}
                          onChange={togglePageSelection}
                          aria-label={t.selectAllPage}
                          className="h-4 w-4 accent-[var(--accent)]"
                        />
                      </th>
                      {orderedColumnIds.map((id) => (
                        <th key={id} scope="col" className={thClass}>{columnLabels[id] ?? id}</th>
                      ))}
                      <th scope="col" className={`${thClass} w-24 text-end`}>
                        <span className="sr-only">{t.quickActions}</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody className="[&>tr>td]:border-b [&>tr>td]:border-[var(--border)]">
                    {pageItems.map((c) => {
                      const isSelected = selectedIds.has(c.caseId);
                      return (
                        <tr
                          key={c.caseId}
                          className={cn(
                            'transition-colors hover:bg-[var(--surface-tint)]',
                            isSelected && 'bg-[var(--accent-soft)]',
                          )}
                        >
                          <td className="px-3 py-2.5 align-middle">
                            <input
                              type="checkbox"
                              checked={isSelected}
                              onChange={() => toggleRowSelection(c.caseId)}
                              aria-label={c.caseNumber}
                              className="h-4 w-4 accent-[var(--accent)]"
                            />
                          </td>
                          {orderedColumnIds.map((id) => (
                            <td
                              key={id}
                              className={cn(
                                'px-3 py-2.5 align-middle',
                                id === 'identity' && 'max-w-[16rem]',
                                id === 'clinic' && 'max-w-[14rem]',
                              )}
                            >
                              {id === 'identity' ? (
                                <Link
                                  to={`/org/${orgId}/cases/${c.caseId}`}
                                  className="group flex min-w-0 flex-col gap-0.5 rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                                >
                                  <span className="tnum truncate font-semibold text-[var(--ink)] transition-colors group-hover:text-[var(--accent-ink)]" title={`${c.caseNumber} · ${c.patientRef}`}>
                                    {c.caseNumber}<span aria-hidden className="px-1.5 st-faint">·</span>{c.patientRef}
                                  </span>
                                  <span className="tnum truncate text-xs st-faint">{formatCount(c.lineCount, lang)} {t.caseLines}</span>
                                </Link>
                              ) : id === 'clinic' ? (
                                <>
                                  <span className="block truncate" title={c.clinicName}>{c.clinicName}</span>
                                  {c.dentistName ? <span className="block truncate text-xs st-faint">{c.dentistName}</span> : null}
                                </>
                              ) : id === 'schedule' ? (
                                dueCell(c)
                              ) : id === 'assignee' ? (
                                <span className="block truncate text-[var(--ink-2)]">{memberName(c.assignedMembershipId)}</span>
                              ) : id === 'status' ? (
                                <div className="flex flex-wrap items-center gap-1.5">
                                  <Pill tone={caseStatusTone(c.status)}><StatusText code={c.status} /></Pill>
                                  {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                                </div>
                              ) : null}
                            </td>
                          ))}
                          <td className="px-2 py-2.5 align-middle">
                            <div className="flex items-center justify-end gap-1">
                              <Link
                                to={`/org/${orgId}/cases/${c.caseId}/workspace`}
                                aria-label={`${t.wsOpen360}: ${c.caseNumber}`}
                                title={t.wsOpen360}
                                className="inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-[var(--r-sm)] st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                              >
                                <Layers aria-hidden className="h-4 w-4" />
                              </Link>
                              <Link
                                to={`/org/${orgId}/cases/${c.caseId}`}
                                aria-label={`${t.openCase}: ${c.caseNumber}`}
                                title={t.openCase}
                                className="inline-flex min-h-[36px] min-w-[36px] items-center justify-center rounded-[var(--r-sm)] st-mute transition-colors hover:bg-[var(--surface-tint)] hover:text-[var(--ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                              >
                                <ArrowUpRight aria-hidden className="h-4 w-4" />
                              </Link>
                              <UiButton
                                type="button"
                                variant="ghost"
                                size="sm"
                                aria-label={`${t.wsInspect}: ${c.caseNumber}`}
                                title={t.wsInspect}
                                onClick={() => setInspectId(c.caseId)}
                                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !min-w-[36px] !px-0"
                              >
                                <span aria-hidden>···</span>
                              </UiButton>
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              {/* Mobile: card rows stay tappable and carry the same chips. */}
              <ul className="flex flex-col gap-2 md:hidden">
                {pageItems.map((c) => {
                  const isSelected = selectedIds.has(c.caseId);
                  return (
                    <li
                      key={c.caseId}
                      className={cn(
                        'relative min-h-[96px] rounded-[var(--r-md)] border py-2.5 ps-2.5 pe-0 transition-colors',
                        isSelected
                          ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                          : 'border-[var(--border)] bg-[var(--surface)]',
                      )}
                    >
                      {/* Content takes the full card width; the 44px select and
                          inspect targets stack in an inline-end rail so critical
                          values (patient ref, clinic, due) can wrap instead of
                          truncating to a few characters at 320px. */}
                      <Link
                        to={`/org/${orgId}/cases/${c.caseId}`}
                        className="flex min-w-0 flex-col gap-1 rounded-[var(--r-sm)] pe-14 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                      >
                        <span className="tnum break-words text-[0.9375rem] font-semibold leading-snug" title={`${c.caseNumber} · ${c.patientRef}`}>
                          {c.caseNumber}<span aria-hidden className="px-1.5 st-faint">·</span>{c.patientRef}
                        </span>
                        {mobileTextOrder.map((id) => id === 'clinic' && showClinicColumn ? (
                          <span key="clinic" className="block break-words text-xs leading-relaxed st-mute">
                            <span className="font-medium text-[var(--ink-2)]">{c.clinicName}</span>
                            {c.dentistName ? ` · ${c.dentistName}` : ''}
                            <span className="block text-[0.6875rem] st-faint">{formatCount(c.lineCount, lang)} {t.caseLines}</span>
                          </span>
                        ) : id === 'assignee' && showAssigneeColumn ? (
                          <span key="assignee" className="block break-words text-xs st-faint">
                            {t.assignee}: <span className="text-[var(--ink-2)]">{memberName(c.assignedMembershipId)}</span>
                          </span>
                        ) : null)}
                        <span className="mt-0.5 flex flex-wrap items-center gap-1.5">
                          {showStatusColumn ? <Pill tone={caseStatusTone(c.status)}><StatusText code={c.status} /></Pill> : null}
                          {showScheduleColumn ? dueCell(c) : null}
                          {c.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
                        </span>
                      </Link>
                      <Link
                        to={`/org/${orgId}/cases/${c.caseId}/workspace`}
                        className="relative z-10 mt-1 inline-flex min-h-[44px] max-w-full items-center gap-1.5 rounded-[var(--r-sm)] pe-14 text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                      >
                        <Layers aria-hidden className="h-3.5 w-3.5 shrink-0" />
                        <span className="break-words">{t.wsOpen360}</span>
                      </Link>
                      <label className="absolute end-1 top-1 flex min-h-[44px] min-w-[44px] items-center justify-center">
                        <input
                          type="checkbox"
                          checked={isSelected}
                          onChange={() => toggleRowSelection(c.caseId)}
                          aria-label={c.caseNumber}
                          className="h-4 w-4 accent-[var(--accent)]"
                        />
                      </label>
                      <UiButton
                        type="button"
                        variant="ghost"
                        size="sm"
                        aria-label={`${t.wsInspect}: ${c.caseNumber}`}
                        title={t.wsInspect}
                        onClick={() => setInspectId(c.caseId)}
                        className="absolute bottom-1 end-1 shrink-0 !min-h-[44px] !min-w-[44px] !px-0"
                      >
                        <span aria-hidden>···</span>
                      </UiButton>
                    </li>
                  );
                })}
              </ul>

              <div className="max-md:[&>button]:min-w-11">
                <Pager
                  page={page}
                  pages={listPages}
                  size={size}
                  prevLabel={t.prevPage}
                  nextLabel={t.nextPage}
                  sizeLabel={t.pageSize}
                  onPrev={() => commitFilters(page - 1)}
                  onNext={() => commitFilters(page + 1)}
                  onSizeChange={(next) => applySize(next)}
                />
              </div>

              {/* Floating bulk bar: page-local selection only. */}
              {selectedIds.size > 0 ? (
                <div
                  role="region"
                  aria-label={t.bulkActions}
                  className="fixed inset-x-0 bottom-[calc(6rem+env(safe-area-inset-bottom,0px))] z-20 mx-auto flex w-fit max-w-[calc(100vw-1.5rem)] flex-wrap items-center justify-center gap-1.5 rounded-[var(--r-lg)] border border-[var(--border-strong)] bg-[var(--surface-elevated)]/95 px-2.5 py-2 shadow-[var(--shadow-2)] backdrop-blur-md md:bottom-6"
                >
                  <span className="tnum px-1 text-sm font-semibold" aria-live="polite">
                    {formatCount(selectedIds.size, lang)} <span className="text-xs font-medium st-mute">{t.selectedCount}</span>
                  </span>
                  <UiButton type="button" size="sm" onClick={exportSelectedCsv} className="gap-1.5">
                    <Download aria-hidden className="h-4 w-4" />
                    {t.wsExport}
                  </UiButton>
                  <UiButton type="button" variant="ghost" size="sm" onClick={() => setSelectedIds(new Set<string>())}>
                    {t.clearSelection}
                  </UiButton>
                </div>
              ) : null}
            </>
          )}
        </Section>
        {(() => {
          const row = inspectId ? list.data?.items.find((c) => c.caseId === inspectId) ?? null : null;
          if (!row) return null;
          return (
            <QuickInspector
              title={`${row.caseNumber} · ${row.patientRef}`}
              onClose={() => setInspectId(null)}
              detailHref={`/org/${orgId}/cases/${row.caseId}`}
            >
              <p className="flex items-center gap-2">
                <Pill tone={caseStatusTone(row.status)}>
                  <StatusText code={row.status} />
                </Pill>
                {overdueIds.has(row.caseId) ? <Pill tone="err">{t.overdue}</Pill> : null}
                {row.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
              </p>
              <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-sm">
                <dt className="st-mute">{t.clinic}</dt>
                <dd className="truncate">{row.clinicName}</dd>
                {row.dentistName ? (<><dt className="st-mute">{t.dentist}</dt><dd className="truncate">{row.dentistName}</dd></>) : null}
                <dt className="st-mute">{t.assignee}</dt>
                <dd className="truncate">{memberName(row.assignedMembershipId)}</dd>
                {row.dueDate ? (<><dt className="st-mute">{t.dueDate}</dt><dd className="tnum">{formatDateOnly(row.dueDate, lang, { dateStyle: 'medium' })}</dd></>) : null}
              </dl>
            </QuickInspector>
          );
        })()}
      </div>
    </Page>
  );
}

import { CaseChartPage as ChartPage, CaseDetailBody } from './CaseDetail';

export function CaseDetailPage() {
  return <CaseDetailBody />;
}

export function CaseChartPage() {
  return <ChartPage />;
}
