// Phase 30: finite-capacity scheduling workbench. Plans are proposals over
// real tasks and active workcells; nothing here completes production work.

import { useEffect, useMemo, useRef, useState } from 'react';
import { CalendarDays, Lock } from 'lucide-react';
import { Link, useNavigate, useParams } from 'react-router';
import { api } from '../api/client';
import { Calendar } from '@/components/ui/calendar';
import { Button, Empty, ErrorBox, Field, Page, Pill, Section, Skeleton, TextInput } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatDate, formatDateTime } from '../i18n/format';
import { dateLocaleOf, tx, useLang } from '../i18n/lang';
import type { Dict } from '../i18n/strings';

interface PlanSummary {
  planId: string; name: string; status: string; branchId?: string | null;
  versionNumber: number; scheduledCount: number; unscheduledCount: number;
  solverStatus: string; updatedAtUtc: string;
}
interface Allocation {
  allocationId: string; taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  taskStatus: string; workcellId: string; workcellName: string; startUtc: string; endUtc: string;
  minutes: number; locked: boolean; isManual: boolean; durationSource: string; latenessMinutes: number;
}
interface Unscheduled {
  taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  code: string; detail: string; dueDate?: string | null;
}
interface Version {
  versionId: string; versionNumber: number; status: string; assumptionMinutes: number;
  windowStartMinute: number; windowEndMinute: number; workdays: string; horizonDays: number;
  solverStatus: string; algorithmVersion: string; scheduledCount: number; unscheduledCount: number;
  tardinessMinutes: number; makespanMinutes: number; publishedAtUtc?: string | null;
}
interface PlanView {
  planId: string; name: string; status: string; branchId?: string | null;
  currentVersionId?: string | null; createdAtUtc: string; updatedAtUtc: string;
  version?: Version | null; allocations: Allocation[]; unscheduled: Unscheduled[];
  warnings: string[]; dataSource: string; refreshMode: string;
}
interface ScenarioResult {
  name: string; status: string; scheduledCount: number; unscheduledCount: number;
  tardinessMinutes: number; makespanMinutes: number; warnings: string[];
  baselineTardinessMinutes: number; baselineUnscheduledCount: number;
}
interface VarianceRow {
  taskId: string; caseId: string; caseNumber: string; taskTitle: string;
  plannedStartUtc?: string | null; plannedEndUtc?: string | null;
  actualStartUtc?: string | null; actualEndUtc?: string | null;
  plannedWorkcellName?: string | null; startDeviationMinutes?: number | null;
  endDeviationMinutes?: number | null; state: string;
}

const WORKDAYS = [1, 2, 3, 4, 5, 6, 0];
const DAY_LABELS: Record<string, string[]> = {
  en: ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'],
  fa: ['یکشنبه', 'دوشنبه', 'سه‌شنبه', 'چهارشنبه', 'پنجشنبه', 'جمعه', 'شنبه'],
  ar: ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'],
  de: ['So', 'Mo', 'Di', 'Mi', 'Do', 'Fr', 'Sa'],
};

function tr(t: Dict, key: string): string {
  return (t as unknown as Record<string, string>)[key] ?? key;
}

function statusLabel(t: Dict, status: string): string {
  const k = `schedStatus_${status}`;
  const v = tr(t, k);
  return v === k ? status : v;
}

function solverLabel(t: Dict, status: string): string {
  // The server sends `not-optimized`: dictionary keys use underscores, so an
  // unnormalized code used to leak through as the raw label.
  const k = `schedSolver_${status.replaceAll('-', '_')}`;
  const v = tr(t, k);
  return v === k ? status : v;
}

function reasonLabel(t: Dict, code: string): string {
  const k = `schedReason_${code.replaceAll('-', '_')}`;
  const v = tr(t, k);
  return v === k ? `${t.schedReason_unknown} (${code})` : v;
}

/**
 * Plan/scenario warnings arrive from the engine as authored English sentences
 * (no stable warning codes in the contract yet). Map each known sentence to
 * dictionary copy so the Persian/Arabic/German page never shows English prose;
 * an unrecognized sentence is still shown verbatim rather than dropped.
 */
function warningLabel(t: Dict, warning: string): string {
  let m = /^Task limit (\d+) reached; the remaining (\d+) were not planned\.$/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_taskLimit'), { limit: m[1], count: m[2] });
  if (warning.startsWith('No active workcell exists in this scope'))
    return tr(t, 'schedWarning_noWorkcell');
  if (warning.startsWith('No valid working day was configured'))
    return tr(t, 'schedWarning_workdaysFallback');
  if (warning.startsWith('The working window was invalid'))
    return tr(t, 'schedWarning_windowFallback');
  m = /^Pinned task (.+?) is no longer eligible/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_pinIneligible'), { task: m[1] });
  m = /^Pinned task (.+?) is under a hard constraint \((.+?)\)/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_pinHardConstraint'), { task: m[1], reason: reasonLabel(t, m[2]) });
  m = /^Pinned task (.+?) references an inactive workcell/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_pinInactiveWorkcell'), { task: m[1] });
  m = /^Pinned allocations overlap on workcell (.+?);/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_pinOverlap'), { workcell: m[1] });
  m = /^Task (.+?) starts before predecessor (.+?) finishes/.exec(warning);
  if (m) return tx(tr(t, 'schedWarning_predecessorOrder'), { task: m[1], predecessor: m[2] });
  return warning;
}

export function SchedulingPage() {
  const { orgId } = useParams();
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const plans = useApi<PlanSummary[]>(`/orgs/${orgId}/scheduling/plans`);
  const [name, setName] = useState('');
  const [assumption, setAssumption] = useState(120);
  const [winStart, setWinStart] = useState(480);
  const [winEnd, setWinEnd] = useState(1020);
  const [horizon, setHorizon] = useState(14);
  const [days, setDays] = useState<number[]>([1, 2, 3, 4, 5]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  // Validation is revealed only after the user interacts with the form: a pristine
  // create panel must not greet the user with a red "check the fields" alert.
  const [touched, setTouched] = useState(false);

  async function create() {
    setBusy(true); setError(null);
    try {
      const created = await api<PlanView>(`/orgs/${orgId}/scheduling/plans`, {
        method: 'POST',
        body: JSON.stringify({
          name: name.trim(), branchId: null, assumptionMinutes: assumption,
          windowStartMinute: winStart, windowEndMinute: winEnd,
          horizonDays: horizon, workdays: days,
        }),
      });
      navigate(`/org/${orgId}/scheduling/${created.planId}`);
    } catch (cause) { setError(cause); } finally { setBusy(false); }
  }

  const items = plans.data ?? [];
  const assumptionValid = Number.isFinite(assumption) && assumption >= 5 && assumption <= 1440;
  const windowValid = Number.isFinite(winStart) && Number.isFinite(winEnd)
    && winStart >= 0 && winStart <= 1439 && winEnd >= 1 && winEnd <= 1440 && winStart < winEnd;
  const horizonValid = Number.isFinite(horizon) && horizon >= 1 && horizon <= 90;
  const formValid = name.trim().length >= 2 && days.length > 0 && assumptionValid && windowValid && horizonValid;
  // A workday list can only be emptied by interacting, so that case is always shown.
  const showValidation = (touched || days.length === 0) && !formValid;
  return (
    <Page title={t.schedTitle} eyebrow={t.schedEyebrow} description={t.schedHint}
      actions={(
        <Link to={`/org/${orgId}/production-planning`}
          className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] transition-colors hover:bg-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2">
          {t.po_openWorkspace}
        </Link>
      )}>
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_360px]">
        <Section title={t.schedPlans} hint={t.schedPlansHint}>
          {plans.loading && !plans.data ? <Skeleton lines={4} /> : plans.error && !plans.data ? (
            <ErrorBox error={plans.error} onRetry={plans.refresh} />
          ) : items.length === 0 ? (
            <Empty>{t.schedEmpty}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {items.map((plan) => (
                <li key={plan.planId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5 shadow-[var(--shadow-1)] transition-[box-shadow,transform] duration-[var(--dur-std)] ease-[var(--ease-out)] motion-safe:hover:-translate-y-0.5 hover:shadow-[var(--shadow-2)]">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <Link to={`/org/${orgId}/scheduling/${plan.planId}`} className="inline-flex min-h-[44px] items-center font-medium underline">
                      {plan.name}
                    </Link>
                    <Pill tone={plan.status === 'Published' || plan.status === 'Active' ? 'ok'
                      : plan.status === 'InReview' ? 'info' : 'mute'}>
                      {statusLabel(t, plan.status)}
                    </Pill>
                  </div>
                  <p className="mt-1 text-xs st-mute">
                    v{plan.versionNumber} · {t.schedScheduled}: {plan.scheduledCount} · {t.schedUnscheduled}: {plan.unscheduledCount}
                    {' · '}{solverLabel(t, plan.solverStatus)} · {formatDateTime(plan.updatedAtUtc, lang)}
                  </p>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.schedCreate} hint={t.schedCreateHint}>
          <div className="flex flex-col gap-2">
            <Field label={t.schedName}><TextInput value={name} maxLength={120} aria-invalid={touched && name.trim().length < 2} onBlur={() => setTouched(true)} onChange={(e) => setName(e.target.value)} /></Field>
            <Field label={t.schedAssumption}><TextInput type="number" min={5} max={1440} value={assumption} aria-invalid={!assumptionValid} aria-describedby="sched-assumption-hint" onChange={(e) => setAssumption(Number(e.target.value))} /></Field>
            <p id="sched-assumption-hint" className="tnum text-xs st-faint" dir="ltr">5–1440</p>
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
              <Field label={`${t.schedWindow} — ${t.schedStart}`}><TextInput type="number" min={0} max={1439} value={winStart} aria-invalid={!windowValid} aria-describedby="sched-window-hint" onChange={(e) => setWinStart(Number(e.target.value))} /></Field>
              <Field label={`${t.schedWindow} — ${t.schedEnd}`}><TextInput type="number" min={1} max={1440} value={winEnd} aria-invalid={!windowValid} aria-describedby="sched-window-hint" onChange={(e) => setWinEnd(Number(e.target.value))} /></Field>
            </div>
            <p id="sched-window-hint" className="tnum text-xs st-faint" dir="ltr">0–1440</p>
            <Field label={t.schedHorizon}><TextInput type="number" min={1} max={90} value={horizon} aria-invalid={!horizonValid} aria-describedby="sched-horizon-hint" onChange={(e) => setHorizon(Number(e.target.value))} /></Field>
            <p id="sched-horizon-hint" className="tnum text-xs st-faint" dir="ltr">1–90</p>
            <Field label={t.schedWorkdays}>
              <div className="flex flex-wrap gap-1">
                {WORKDAYS.map((d) => (
                  <label key={d} className="flex min-h-[44px] items-center gap-1 rounded border border-[var(--border)] px-2 py-1 text-xs">
                    <input type="checkbox" checked={days.includes(d)}
                      onChange={() => { setTouched(true); setDays((current) => current.includes(d)
                        ? current.filter((x) => x !== d) : [...current, d]); }} />
                    {(DAY_LABELS[lang] ?? DAY_LABELS.en)[d]}
                  </label>
                ))}
              </div>
            </Field>
            <Button type="button" disabled={busy || !formValid} onClick={() => void create()}>
              {t.schedCreateBtn}
            </Button>
            {showValidation ? <p role="alert" className="form-feedback" data-kind="error">{t.errValidation}</p> : null}
          </div>
        </Section>
      </div>
    </Page>
  );
}

export function SchedulePlanPage() {
  const { orgId, planId } = useParams();
  const { t, lang } = useLang();
  const plan = useApi<PlanView>(`/orgs/${orgId}/scheduling/plans/${planId}`);
  const variance = useApi<VarianceRow[]>(`/orgs/${orgId}/scheduling/plans/${planId}/variance`);
  const [selected, setSelected] = useState<string | null>(null);
  const [busy, setBusy] = useState<string | null>(null);
  const [decisionNote, setDecisionNote] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [scenarioMinutes, setScenarioMinutes] = useState(120);
  const [scenario, setScenario] = useState<ScenarioResult | null>(null);
  // Timeline view date: purely local view state (highlight + popover anchor).
  // It never enters the plan payload or any write request.
  const [viewDate, setViewDate] = useState<Date | null>(null);
  const [dateOpen, setDateOpen] = useState(false);
  const datePopoverRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!dateOpen) return;
    const onKey = (event: KeyboardEvent) => { if (event.key === 'Escape') setDateOpen(false); };
    const onPointer = (event: PointerEvent) => {
      if (datePopoverRef.current && !datePopoverRef.current.contains(event.target as Node)) setDateOpen(false);
    };
    document.addEventListener('keydown', onKey);
    document.addEventListener('pointerdown', onPointer);
    return () => {
      document.removeEventListener('keydown', onKey);
      document.removeEventListener('pointerdown', onPointer);
    };
  }, [dateOpen]);

  const data = plan.data;
  const days = useMemo(() => {
    if (!data || data.allocations.length === 0) return [];
    const starts = data.allocations.map((a) => Date.parse(a.startUtc));
    const ends = data.allocations.map((a) => Date.parse(a.endUtc));
    const from = new Date(Math.min(...starts)); from.setUTCHours(0, 0, 0, 0);
    const to = new Date(Math.max(...ends)); to.setUTCHours(24, 0, 0, 0);
    const fmt = new Intl.DateTimeFormat(dateLocaleOf(lang), { timeZone: 'UTC', month: 'numeric', day: 'numeric' });
    const list: { key: string; label: string }[] = [];
    for (let cursor = from.getTime(); cursor < to.getTime(); cursor += 86400000) {
      const at = new Date(cursor);
      list.push({
        key: at.toISOString().slice(0, 10),
        label: fmt.format(at),
      });
    }
    return list;
  }, [data, lang]);

  const range = useMemo(() => {
    if (!data || data.allocations.length === 0) return null;
    const from = Math.min(...data.allocations.map((a) => Date.parse(a.startUtc)));
    const to = Math.max(...data.allocations.map((a) => Date.parse(a.endUtc)));
    return { from, to, span: Math.max(1, to - from) };
  }, [data]);

  const dayWidth = days.length > 0 ? 100 / days.length : 100;
  const nowMs = Date.now();
  const todayPct = range && nowMs >= range.from && nowMs <= range.to
    ? ((nowMs - range.from) / range.span) * 100
    : null;
  const pickedUtc = viewDate
    ? Date.UTC(viewDate.getFullYear(), viewDate.getMonth(), viewDate.getDate())
    : null;
  const pickedPct = range && pickedUtc != null && pickedUtc >= range.from && pickedUtc <= range.to
    ? ((pickedUtc - range.from) / range.span) * 100
    : null;
  const pickedKey = pickedUtc != null ? new Date(pickedUtc).toISOString().slice(0, 10) : null;

  async function act(action: string) {
    setBusy(action); setError(null);
    try {
      if (action === 'optimize') {
        await api(`/orgs/${orgId}/scheduling/plans/${planId}/optimize`, { method: 'POST' });
      } else if (action === 'submit') {
        await api(`/orgs/${orgId}/scheduling/plans/${planId}/submit`, { method: 'POST' });
      } else if (action === 'approve' || action === 'reject') {
        // The decision note is written into the plan's audit record; the
        // operator's own words are required rather than a fabricated literal.
        await api(`/orgs/${orgId}/scheduling/plans/${planId}/decision`, {
          method: 'POST',
          body: JSON.stringify({ decision: action === 'approve' ? 'Approve' : 'Reject', note: decisionNote.trim() || null }),
        });
        setDecisionNote('');
      } else if (action === 'publish') {
        await api(`/orgs/${orgId}/scheduling/plans/${planId}/publish`, { method: 'POST' });
      }
      plan.refresh(); variance.refresh();
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }

  async function toggleLock(allocation: Allocation) {
    setBusy('lock'); setError(null);
    try {
      await api(`/orgs/${orgId}/scheduling/plans/${planId}/allocations/${allocation.allocationId}/lock?locked=${!allocation.locked}`, { method: 'POST' });
      plan.refresh();
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }

  const scenarioValid = Number.isFinite(scenarioMinutes) && scenarioMinutes >= 5 && scenarioMinutes <= 1440;

  async function runScenario() {
    setBusy('scenario'); setError(null);
    try {
      setScenario(await api<ScenarioResult>(`/orgs/${orgId}/scheduling/plans/${planId}/scenario`, {
        method: 'POST',
        body: JSON.stringify({ name: 'Window alternative', excludeWorkcellIds: [], assumptionMinutes: scenarioMinutes }),
      }));
    } catch (cause) { setError(cause); } finally { setBusy(null); }
  }

  if (plan.loading && !data) return <Page title={t.schedTitle}><Skeleton lines={8} /></Page>;
  if (!data) return <Page title={t.schedTitle}><ErrorBox error={plan.error} onRetry={plan.refresh} /></Page>;

  const version = data.version;
  const inspector = data.allocations.find((a) => a.allocationId === selected) ?? null;
  const lanes = Array.from(new Set(data.allocations.map((a) => a.workcellName))).sort();
  const draft = version?.status === 'Draft';
  const inReview = version?.status === 'InReview';
  const approved = version?.status === 'Approved';

  return (
    <Page
      title={data.name}
      eyebrow={t.schedEyebrow}
      description={t.schedHint}
      actions={
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={data.status === 'Published' || data.status === 'Active' ? 'ok' : 'mute'}>{statusLabel(t, data.status)}</Pill>
          {version ? <Pill tone="info">v{version.versionNumber}</Pill> : null}
          <span className="text-xs st-mute">{version ? solverLabel(t, version.solverStatus) : solverLabel(t, 'not_optimized')}</span>
        </div>
      }
    >
      <div className="mb-3 flex flex-wrap items-end gap-2">
        <Button type="button" disabled={busy !== null || !draft} onClick={() => void act('optimize')}>{t.schedOptimize}</Button>
        <Button type="button" disabled={busy !== null || !draft || (version?.scheduledCount ?? 0) === 0} onClick={() => void act('submit')}>{t.schedSubmit}</Button>
        <Button type="button" disabled={busy !== null || !inReview} onClick={() => void act('approve')}>{t.schedApprove}</Button>
        <Button type="button" disabled={busy !== null || !inReview || decisionNote.trim().length < 3} onClick={() => void act('reject')}>{t.schedReject}</Button>
        <Button type="button" disabled={busy !== null || !approved} onClick={() => void act('publish')}>{t.schedPublish}</Button>
        <Button type="button" disabled={busy !== null} onClick={() => { plan.refresh(); variance.refresh(); }}>{t.schedRefresh}</Button>
        <Link className="inline-flex min-h-[44px] items-center self-center text-sm underline" to={`/org/${orgId}/scheduling`}>{t.schedPlans}</Link>
      </div>
      {inReview ? (
        <div className="mb-3 max-w-xl">
          <Field label={t.autoReviewNote}>
            <TextInput
              value={decisionNote}
              maxLength={500}
              onChange={(e) => setDecisionNote(e.target.value)}
            />
          </Field>
        </div>
      ) : null}
      {error ? <div className="mb-3"><ErrorBox error={error} /></div> : null}

      {version ? (
        <p className="mb-3 text-xs st-mute">
          {t.schedAssumption}: {version.assumptionMinutes} · {t.schedWindow}: {version.windowStartMinute}–{version.windowEndMinute}
          {' · '}{t.schedHorizon}: {version.horizonDays} {t.schedDays} · {version.algorithmVersion}
          {' · '}{t.schedScheduled}: {version.scheduledCount} · {t.schedUnscheduled}: {version.unscheduledCount}
          {' · '}{t.schedLate}: {version.tardinessMinutes} · {t.schedMakespan}: {version.makespanMinutes}
        </p>
      ) : null}

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_320px]">
        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.schedTimeline} hint={t.schedTimelineHint}>
            {data.allocations.length === 0 ? <Empty>{t.schedUnscheduledHint}</Empty> : (
              <div className="rounded-[var(--r-md)] border border-[var(--border)] shadow-[var(--shadow-1)]">
                <div className="flex flex-wrap items-center justify-between gap-2 rounded-t-[var(--r-md)] border-b border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <div className="flex flex-wrap items-center gap-3 text-[0.7rem] st-mute">
                    <span className="inline-flex items-center gap-1.5">
                      <span aria-hidden className="h-2 w-2 rounded-full bg-[var(--accent-soft)] ring-1 ring-[var(--accent)]" />
                      {t.schedScheduled}
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <span aria-hidden className="h-2 w-2 rounded-full bg-[var(--warn-soft)] ring-1 ring-[var(--warn)]" />
                      {t.locked}
                    </span>
                    {todayPct != null ? (
                      <span className="inline-flex items-center gap-1.5">
                        <span aria-hidden className="h-2 w-2 rounded-full bg-[var(--warn)]" />
                        {t.forecastToday}
                      </span>
                    ) : null}
                  </div>
                  <div className="relative" ref={datePopoverRef}>
                    <button type="button" onClick={() => setDateOpen((open) => !open)}
                      aria-expanded={dateOpen} aria-haspopup="dialog"
                      className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 text-xs font-semibold shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                      <CalendarDays aria-hidden className="h-4 w-4" />
                      <span className="tnum">{viewDate ? formatDate(viewDate.toISOString(), lang) : t.forecastToday}</span>
                    </button>
                    {dateOpen ? (
                      <div role="dialog" aria-label={t.schedTimeline}
                        className="absolute end-0 top-full z-30 mt-2 w-[19rem] max-w-[calc(100vw-2rem)] rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1.5 shadow-[var(--shadow-2)]">
                        <Calendar mode="single" selected={viewDate ?? undefined}
                          onSelect={(next) => { setViewDate(next ?? null); setDateOpen(false); }}
                          footer={(
                            <button type="button"
                              onClick={() => { setViewDate(new Date()); setDateOpen(false); }}
                              className="min-h-[36px] w-full rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--accent-ink)] transition-colors hover:bg-[var(--accent-soft)]">
                              {t.forecastToday}
                            </button>
                          )} />
                      </div>
                    ) : null}
                  </div>
                </div>

                <div className="px-3 pb-3 pt-2">
                  <div className="relative mb-1 h-5">
                    <div className="absolute inset-0 grid"
                      style={{ gridTemplateColumns: `repeat(${days.length}, minmax(0, 1fr))` }}>
                      {days.map((d) => (
                        <time key={d.key} dateTime={d.key} title={d.key}
                          className={`truncate border-s border-[var(--border)] ps-1 text-[0.62rem] st-faint first:border-s-0 ${
                            pickedKey === d.key ? 'font-bold text-[var(--accent-ink)]' : ''
                          }`}>
                          {d.label}
                        </time>
                      ))}
                    </div>
                  </div>
                  <div className="flex flex-col gap-1.5">
                    {lanes.map((lane) => {
                      const laneAllocations = data.allocations.filter((a) => a.workcellName === lane);
                      return (
                        <div key={lane} role="group" aria-label={`${t.schedCell}: ${lane}`}
                          className="grid grid-cols-1 gap-1 sm:grid-cols-[minmax(5.5rem,8.5rem)_minmax(0,1fr)] sm:items-center sm:gap-2">
                          <div className="flex min-w-0 items-center justify-between gap-2">
                            <p className="truncate text-xs font-semibold" aria-hidden="true">{lane}</p>
                            <span className="tnum shrink-0 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-1.5 py-0.5 text-[0.62rem] font-bold tabular-nums st-mute">
                              {laneAllocations.length}
                            </span>
                          </div>
                          <div className="relative h-11 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)]">
                            {days.map((d, i) => i === 0 ? null : (
                              <span key={d.key} aria-hidden className="absolute inset-y-0 w-px bg-[var(--border)]"
                                style={{ insetInlineStart: `${i * dayWidth}%` }} />
                            ))}
                            {pickedPct != null ? (
                              <span aria-hidden className="absolute inset-y-0 w-px bg-[var(--accent)] opacity-70"
                                style={{ insetInlineStart: `${pickedPct}%` }} />
                            ) : null}
                            {todayPct != null ? (
                              <span aria-hidden className="absolute inset-y-0 z-10 w-0.5 bg-[var(--warn)]"
                                style={{ insetInlineStart: `${todayPct}%` }} />
                            ) : null}
                            {range ? laneAllocations.map((a) => {
                              const left = ((Date.parse(a.startUtc) - range.from) / range.span) * 100;
                              const width = Math.max(2, ((Date.parse(a.endUtc) - Date.parse(a.startUtc)) / range.span) * 100);
                              const isSelected = selected === a.allocationId;
                              const interval = `${formatDateTime(a.startUtc, lang)} → ${formatDateTime(a.endUtc, lang)}`;
                              return (
                                <div key={a.allocationId} className="group absolute inset-y-1 z-20"
                                  style={{ insetInlineStart: `${left}%`, width: `${width}%` }}>
                                  <button type="button"
                                    onClick={() => setSelected(a.allocationId)}
                                    aria-label={`${a.caseNumber} · ${a.taskTitle} · ${a.workcellName} · ${interval}${a.locked ? ` · ${t.locked}` : ''}`}
                                    aria-pressed={isSelected}
                                    className={`relative flex h-full w-full items-center gap-1 overflow-hidden rounded-[var(--r-sm)] border px-1.5 text-[0.65rem] shadow-[var(--shadow-1)] transition-[background-color,border-color,color,box-shadow] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-1 focus-visible:ring-offset-[var(--surface)] ${
                                      isSelected
                                        ? 'border-[var(--accent)] bg-[var(--accent)] font-bold text-[var(--on-accent)]'
                                        : a.locked
                                          ? 'border-[var(--warn)] bg-[var(--warn-soft)] text-[var(--ink)] hover:shadow-[var(--shadow-2)]'
                                          : 'border-[var(--accent)]/50 bg-[var(--accent-soft)] text-[var(--accent-ink)] hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)]'
                                    }`}>
                                    <span className="truncate">{a.caseNumber}</span>
                                    {a.locked ? <Lock aria-hidden className="h-3 w-3 shrink-0" /> : null}
                                  </button>
                                  <span className="pointer-events-none absolute bottom-[calc(100%+0.4rem)] start-0 z-30 hidden w-max max-w-[18rem] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2 py-1 text-[0.68rem] text-[var(--ink)] shadow-[var(--shadow-2)] group-focus-within:block group-hover:block">
                                    <span className="block font-bold">{a.caseNumber} · {a.taskTitle}</span>
                                    <span className="tnum mt-0.5 block font-normal st-mute" dir="ltr">{interval}</span>
                                    <span className="mt-0.5 flex items-center gap-1 text-[0.65rem] st-faint">
                                      {a.workcellName}
                                      {a.locked ? <><Lock aria-hidden className="h-3 w-3" />{t.locked}</> : null}
                                    </span>
                                  </span>
                                </div>
                              );
                            }) : null}
                          </div>
                        </div>
                      );
                    })}
                  </div>
                </div>
              </div>
            )}
          </Section>

          <Section title={t.schedUnscheduled} hint={t.schedUnscheduledHint}>
            {data.unscheduled.length === 0 ? <Empty>{t.schedScheduled}</Empty> : (
              <ul className="flex flex-col gap-1.5 text-sm">
                {data.unscheduled.map((u) => (
                  <li key={u.taskId} className="flex flex-wrap items-start justify-between gap-2 border-b border-[var(--border)] pb-1">
                    <div className="min-w-0">
                      <Link to={`/org/${orgId}/cases/${u.caseId}`} className="underline">{u.caseNumber}</Link>
                      <p className="truncate text-xs st-mute">{u.taskTitle}</p>
                    </div>
                    <Pill tone="warn">{reasonLabel(t, u.code)}</Pill>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          <Section title={t.schedVariance} hint={t.schedVarianceHint}>
            {variance.loading && !variance.data ? <Skeleton lines={2} /> : variance.error && !variance.data ? (
              <ErrorBox error={variance.error} onRetry={variance.refresh} />
            ) : !variance.data || variance.data.length === 0 ? <Empty>{t.schedNoVariance}</Empty> : (
              <div tabIndex={0} className="table-scroll">
                <table className="w-full min-w-[36rem] text-sm">
                  <thead>
                    <tr className="text-xs st-mute">
                      <th scope="col" className="py-1 text-start">{t.schedCase}</th>
                      <th scope="col" className="py-1 text-start">{t.schedTask}</th>
                      <th scope="col" className="py-1 text-start">{t.schedPlanned}</th>
                      <th scope="col" className="py-1 text-start">{t.schedActual}</th>
                      <th scope="col" className="py-1 text-end">{t.schedDeviation}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {variance.data.map((row) => (
                      <tr key={row.taskId} className="border-t border-[var(--border)]">
                        <td className="py-1">{row.caseNumber}</td>
                        <td className="max-w-[12rem] truncate py-1">{row.taskTitle}</td>
                        <td className="py-1 text-xs">{row.plannedStartUtc ? <time dateTime={row.plannedStartUtc}>{formatDateTime(row.plannedStartUtc, lang)}</time> : '—'}</td>
                        <td className="py-1 text-xs">{row.actualStartUtc ? <time dateTime={row.actualStartUtc}>{formatDateTime(row.actualStartUtc, lang)}</time> : '—'}</td>
                        <td className="tnum py-1 text-end tabular-nums">{row.startDeviationMinutes ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Section>
        </div>

        <div className="flex min-w-0 flex-col gap-4">
          <Section title={t.schedInspector} hint={t.schedInspectorHint}>
            {!inspector ? <p className="text-sm st-mute">{t.schedNoSelection}</p> : (
              <div className="flex flex-col gap-1.5 text-sm">
                <Link to={`/org/${orgId}/cases/${inspector.caseId}`} className="font-medium underline">{inspector.caseNumber}</Link>
                <p className="text-xs st-mute">{inspector.taskTitle}</p>
                <p className="text-xs">{t.schedCell}: {inspector.workcellName}</p>
                <p className="text-xs">{t.schedStart}: <time dateTime={inspector.startUtc}>{formatDateTime(inspector.startUtc, lang)}</time></p>
                <p className="text-xs">{t.schedEnd}: <time dateTime={inspector.endUtc}>{formatDateTime(inspector.endUtc, lang)}</time></p>
                <p className="text-xs">{t.schedMinutes}: {inspector.minutes} · {inspector.durationSource}</p>
                <Button type="button" disabled={busy !== null || !draft} onClick={() => void toggleLock(inspector)}>
                  {inspector.locked ? t.schedUnlock : t.schedLock}
                </Button>
              </div>
            )}
          </Section>

          <Section title={t.schedScenario} hint={t.schedScenarioHint}>
            <div className="flex flex-col gap-2">
              <Field label={t.schedScenarioMinutes}>
                <TextInput type="number" min={5} max={1440} value={scenarioMinutes} aria-invalid={!scenarioValid} aria-describedby="sched-scenario-hint"
                  onChange={(e) => setScenarioMinutes(Number(e.target.value))} />
              </Field>
              <p id="sched-scenario-hint" className="tnum text-xs st-faint" dir="ltr">5–1440</p>
              <Button type="button" disabled={busy !== null || !scenarioValid} onClick={() => void runScenario()}>{t.schedRunScenario}</Button>
              {scenario ? (
                <div role="status" className="rounded border border-[var(--border)] p-2 text-xs">
                  <p className="font-medium">{scenario.name} · {solverLabel(t, scenario.status)}</p>
                  <p>{t.schedScheduled}: {scenario.scheduledCount} · {t.schedUnscheduled}: {scenario.unscheduledCount}</p>
                  <p>{t.schedLate}: {scenario.tardinessMinutes} ({scenario.baselineTardinessMinutes})</p>
                  <p>{t.schedMakespan}: {scenario.makespanMinutes}</p>
                  {scenario.warnings.map((w) => <p key={w} className="mt-1 st-mute">{warningLabel(t, w)}</p>)}
                </div>
              ) : null}
            </div>
          </Section>

          {data.warnings.length > 0 ? (
            <Section title={t.schedWarnings} hint={t.schedWarningsHint}>
              <ul className="flex flex-col gap-1 text-xs st-mute">
                {data.warnings.map((w) => <li key={w}>{warningLabel(t, w)}</li>)}
              </ul>
            </Section>
          ) : null}
        </div>
      </div>
    </Page>
  );
}
