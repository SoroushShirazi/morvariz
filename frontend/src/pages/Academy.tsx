// Batch91: workforce academy — skills with provenance, courses with pinned
// revisions, enrollments, human-reviewed assessments, explicit equipment
// authorizations, revision-specific acknowledgments, requirements, team view.

import { useEffect, useState } from 'react';
import type { FormEvent, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import {
  BadgeCheck, BookOpen, ChevronRight, Clock, GraduationCap, ListChecks, Lock,
  Search, Users, Wrench,
} from 'lucide-react';
import { api } from '../api/client';
import { useLang, tx } from '../i18n/lang';
import type { Dict, Lang } from '../i18n/strings';
import { useAuth } from '../auth/session';
import {
  BackArrow, Empty, ErrorBox, Field, Page, Section, Select, Skeleton, StatusText, TextInput, useMutation,
} from '../components/ui';
import { Button } from '@/components/ui/button';
import { useApi } from '../components/useApi';
import { notifyPrefsUserChanged, usePrefsUser } from '../theme/prefs';
import {
  FIRST_STEPS_TOUR,
  JOURNEYS,
  LESSONS,
  completeLesson,
  dismissJourney,
  hasVisitedModule,
  isLessonComplete,
  isLessonStale,
  journeyProgress,
  readLearnProgress,
  startTour,
  setActiveJourney,
  type ExerciseDef,
  type JourneyDef,
  type LearnProgress,
  type LessonDef,
} from '../components/academyLearn';

type Tab = 'learn' | 'skills' | 'courses' | 'assessments' | 'equipment' | 'procedures' | 'team';

const TABS: Tab[] = ['learn', 'skills', 'courses', 'assessments', 'equipment', 'procedures', 'team'];

/* ---------------- shared surface primitives (page-local) ---------------- */

type ChipTone = 'mute' | 'ok' | 'warn' | 'err' | 'accent' | 'info';

const CHIP_TONE: Record<ChipTone, string> = {
  mute: 'border-[var(--border)] bg-[var(--surface)] text-[var(--ink-2)]',
  ok: 'border-transparent bg-[var(--ok-soft)] text-[var(--ok)]',
  warn: 'border-transparent bg-[var(--warn-soft)] text-[var(--warn)]',
  err: 'border-transparent bg-[var(--err-soft)] text-[var(--err)]',
  accent: 'border-transparent bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]',
  info: 'border-transparent bg-[var(--info-soft)] text-[var(--info)]',
};

function Chip({ children, tone = 'mute', icon: Icon }: {
  children: ReactNode;
  tone?: ChipTone;
  icon?: typeof BookOpen;
}) {
  return (
    <span className={`inline-flex min-h-[1.5rem] max-w-full items-center gap-1 rounded-[var(--r-pill)] border px-2 text-[0.6875rem] font-semibold ${CHIP_TONE[tone]}`}>
      {Icon ? <Icon aria-hidden className="h-3 w-3 shrink-0" /> : null}
      <span className="truncate">{children}</span>
    </span>
  );
}

/** Quiet segmented pill tabs shared by every academy view. */
function TabPills<T extends string>({ label, value, options, onChange }: {
  label: string;
  value: T;
  options: { value: T; label: string }[];
  onChange: (next: T) => void;
}) {
  return (
    <div
      role="tablist"
      aria-label={label}
      className="mb-4 flex max-w-full flex-wrap items-center gap-1 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] p-1"
    >
      {options.map((option) => {
        const active = option.value === value;
        return (
          <button
            key={option.value}
            type="button"
            role="tab"
            aria-selected={active}
            onClick={() => onChange(option.value)}
            className={`min-h-[44px] rounded-[var(--r-pill)] px-3 text-xs font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
              active
                ? 'bg-[var(--surface)] text-[var(--accent-ink)] shadow-[var(--shadow-1)] dark:text-[var(--accent)]'
                : 'text-[var(--ink-2)] hover:text-[var(--ink)]'
            }`}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}

/** Thin progress meter; the numeric value stays visible next to it. */
function Meter({ value, max, tone = 'accent', label }: {
  value: number;
  max: number;
  tone?: 'accent' | 'ok' | 'warn';
  label: string;
}) {
  const pct = max > 0 ? Math.max(0, Math.min(100, Math.round((value / max) * 100))) : 0;
  const fill = tone === 'ok' ? 'bg-[var(--ok)]' : tone === 'warn' ? 'bg-[var(--warn)]' : 'bg-[var(--accent)]';
  return (
    <div
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={max}
      aria-valuenow={value}
      className="h-1.5 w-full overflow-hidden rounded-[var(--r-pill)] bg-[var(--bg-deep)]"
    >
      <div className={`h-full rounded-[var(--r-pill)] transition-[width] duration-500 ${fill}`} style={{ width: `${pct}%` }} />
    </div>
  );
}

function StateChip({ state, t }: { state: 'done' | 'active' | 'stale' | 'new'; t: Dict }) {
  if (state === 'done') return <Chip tone="ok" icon={BadgeCheck}>{t.learnDone}</Chip>;
  if (state === 'active') return <Chip tone="accent" icon={BookOpen}>{t.learnInProgress}</Chip>;
  if (state === 'stale') return <Chip tone="warn" icon={Clock}>{t.learnUpdated}</Chip>;
  return <Chip tone="mute">{t.learnNotStarted}</Chip>;
}

function MeterTone(state: 'done' | 'active' | 'stale' | 'new'): 'ok' | 'accent' | 'warn' {
  if (state === 'done') return 'ok';
  if (state === 'stale') return 'warn';
  return 'accent';
}

export function AcademyPage() {
  const { t } = useLang();
  const { orgId } = useParams();
  const [params] = useSearchParams();
  const initial = params.get('tab');
  const [tab, setTab] = useState<Tab>(TABS.includes(initial as Tab) ? (initial as Tab) : 'learn');
  return (
    <Page title={t.academy} eyebrow={t.academyEyebrow} description={t.academyHint}>
      <TabPills
        label={t.academy}
        value={tab}
        onChange={(next) => setTab(next)}
        options={TABS.map((k) => ({
          value: k,
          label: k === 'learn' ? t.learn : t[`ac_${k}` as keyof typeof t] as string,
        }))}
      />
      {tab === 'learn' ? <LearnTab orgId={orgId ?? ''} /> : null}
      {tab === 'skills' ? <SkillsTab orgId={orgId ?? ''} /> : null}
      {tab === 'courses' ? <CoursesTab orgId={orgId ?? ''} /> : null}
      {tab === 'assessments' ? <AssessmentsTab orgId={orgId ?? ''} /> : null}
      {tab === 'equipment' ? <EquipmentTab orgId={orgId ?? ''} /> : null}
      {tab === 'procedures' ? <ProceduresTab orgId={orgId ?? ''} /> : null}
      {tab === 'team' ? <TeamTab orgId={orgId ?? ''} /> : null}
    </Page>
  );
}

function SkillsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [q, setQ] = useState('');
  const [debouncedQ, setDebouncedQ] = useState('');
  useEffect(() => {
    const timer = setTimeout(() => setDebouncedQ(q.trim()), 300);
    return () => clearTimeout(timer);
  }, [q]);
  const skills = useApi<{ skillId: string; name: string }[]>(`/orgs/${orgId}/skills?q=${encodeURIComponent(debouncedQ)}`);

  async function declareSkill(skillId: string, membershipId: string) {
    await mutation.run(() =>
      api(`/members/${membershipId}/skill-declarations`, {
        method: 'POST',
        body: JSON.stringify({ membershipId, skillId, detail: null }),
      }));
  }
  void declareSkill;

  return (
    <Section title={t.ac_skills} hint={t.ac_skillsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <div className="mb-3 max-w-md">
        <div className="relative">
          <Search aria-hidden className="pointer-events-none absolute start-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[var(--ink-3)]" />
          <TextInput
            value={q}
            onChange={(e) => setQ(e.target.value)}
            maxLength={100}
            aria-label={t.search}
            placeholder={t.search}
            className="ps-9"
            style={{ paddingInlineStart: '2.25rem' }}
          />
        </div>
      </div>
      {skills.loading && !skills.data ? <Skeleton lines={2} /> : skills.error && !skills.data ? <ErrorBox error={skills.error} onRetry={skills.refresh} /> : !skills.data || skills.data.length === 0 ? <Empty>{t.ac_noSkills}</Empty> : (
        <>
          {skills.error ? <div className="mb-2"><ErrorBox error={skills.error} onRetry={skills.refresh} /></div> : null}
          <ul className="grid gap-2 sm:grid-cols-2">
          {skills.data.map((s) => (
            <li key={s.skillId} dir="auto" className="flex flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <span className="truncate text-sm font-semibold">{s.name}</span>
              <span className="mt-1.5"><Chip tone="mute" icon={ListChecks}>{t.ac_declaredVsVerified}</Chip></span>
            </li>
          ))}
        </ul>
        </>
      )}
    </Section>
  );
}

function CoursesTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  void orgId;
  const courses = useApi<{ courseId: string; title: string; status: string; currentRevision: number }[]>('/workforce/courses');
  const mutation = useMutation();
  const [title, setTitle] = useState('');

  async function create(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() =>
      api('/workforce/courses', { method: 'POST', body: JSON.stringify({ title, description: null }) })
        .then(() => setTitle('')), courses.refresh);
  }

  async function setStatus(courseId: string, status: string) {
    await mutation.run(() =>
      api(`/workforce/courses/${courseId}/status`, { method: 'POST', body: JSON.stringify({ status }) }), courses.refresh);
  }

  const STAGES = ['Draft', 'Published', 'Archived'];

  return (
    <Section title={t.ac_courses} hint={t.ac_coursesHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {courses.loading && !courses.data ? <Skeleton lines={2} /> : courses.error && !courses.data ? <ErrorBox error={courses.error} onRetry={courses.refresh} /> : !courses.data || courses.data.length === 0 ? <Empty>{t.ac_noCourses}</Empty> : (
        <>
          {courses.error ? <div className="mb-2"><ErrorBox error={courses.error} onRetry={courses.refresh} /></div> : null}
          <ul className="mb-4 grid gap-2 sm:grid-cols-2">
          {courses.data.map((c) => {
            const stage = STAGES.indexOf(c.status);
            const tone: ChipTone = c.status === 'Published' ? 'ok' : c.status === 'Archived' ? 'mute' : 'info';
            return (
              <li key={c.courseId} className="flex flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
                <div className="flex items-start gap-2.5">
                  <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-[var(--r-sm)] bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]">
                    <GraduationCap className="h-4 w-4" />
                  </span>
                  <div className="min-w-0 flex-1">
                    <p dir="auto" className="truncate text-sm font-semibold">{c.title}</p>
                    <p className="mt-1 flex flex-wrap gap-1">
                      <Chip tone={tone}>{c.status === 'Published' ? t.crPublished : c.status === 'Archived' ? t.crArchived : t.crDraft}</Chip>
                      <Chip icon={ListChecks}>{tx(t.acRev, { n: c.currentRevision })}</Chip>
                    </p>
                  </div>
                </div>
                {/* Publish lifecycle, driven by the real course status. */}
                <div className="mt-2.5 grid grid-cols-3 gap-1" aria-hidden>
                  {STAGES.map((s, i) => (
                    <span
                      key={s}
                      className={`h-1.5 rounded-[var(--r-pill)] ${i <= stage ? (stage === 2 ? 'bg-[var(--ink-3)]' : stage === 1 ? 'bg-[var(--ok)]' : 'bg-[var(--accent)]') : 'bg-[var(--bg-deep)]'}`}
                    />
                  ))}
                </div>
                <div className="mt-2 flex flex-wrap items-center justify-end gap-1">
                  <Button type="button" size="sm" variant="secondary" onClick={() => void setStatus(c.courseId, 'Published')}>{t.ac_publish}</Button>
                  <Button type="button" size="sm" variant="ghost" onClick={() => void setStatus(c.courseId, 'Archived')}>{t.ac_archive}</Button>
                </div>
              </li>
            );
          })}
        </ul>
        </>
      )}
      <form onSubmit={create} className="flex max-w-lg flex-col gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 sm:flex-row sm:items-end">
        <div className="min-w-0 flex-1">
          <Field label={t.ac_courseTitle}>
            <TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} />
          </Field>
        </div>
        <Button type="submit" size="sm" disabled={mutation.busy || title.trim().length < 3}>{t.create}</Button>
      </form>
    </Section>
  );
}

interface AssessmentRow {
  assessmentId: string; membershipId: string; skillId?: string | null; kind: string;
  result: string; assessorMembershipId: string; decidedAtUtc?: string | null;
}

function AssessmentsTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId)?.membershipId ?? null;
  const reqs = useApi<{ requirementId: string; source: string; isMandatory: boolean; reason: string }[]>('/workforce/requirements');
  const assessments = useApi<AssessmentRow[]>('/workforce/assessments?pendingOnly=true');
  const members = useApi<{ membershipId: string; userName: string; status: string }[]>(`/orgs/${orgId}/members`);
  const skills = useApi<{ skillId: string; name: string }[]>(`/orgs/${orgId}/skills?q=`);
  const mutation = useMutation();
  const [reqSkillId, setReqSkillId] = useState('');
  const [reqReason, setReqReason] = useState('');
  const [memberId, setMemberId] = useState('');
  const [skillId, setSkillId] = useState('');
  const [assessorId, setAssessorId] = useState('');
  const [kind, setKind] = useState('Knowledge');
  const [evidence, setEvidence] = useState('');

  const activeMembers = (members.data ?? []).filter((m) => m.status === 'Active');
  const memberName = (id: string) => activeMembers.find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);
  const skillName = (id?: string | null) => (skills.data ?? []).find((sk) => sk.skillId === id)?.name ?? (id ? id.slice(0, 8) : '—');

  async function createReq(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() =>
      api('/workforce/requirements', {
        method: 'POST',
        body: JSON.stringify({ skillId: reqSkillId || null, procedureDocId: null, equipmentId: null, courseId: null, source: 'Organization', isMandatory: true, reason: reqReason }),
      }).then(() => {
        setReqSkillId('');
        setReqReason('');
      }), reqs.refresh);
  }

  async function createAssessment(event: FormEvent) {
    event.preventDefault();
    if (!memberId || !assessorId) return;
    await mutation.run(() =>
      api('/workforce/assessments', {
        method: 'POST',
        body: JSON.stringify({
          membershipId: memberId, skillId: skillId || null, kind, assessorMembershipId: assessorId,
          courseId: null, enrollmentId: null, procedureDocId: null, procedureRevision: null,
          equipmentId: null, evidence: evidence.trim() || null,
        }),
      }).then(() => {
        setEvidence('');
        setSkillId('');
      }), assessments.refresh);
  }

  async function decide(id: string, result: 'Pass' | 'Fail') {
    await mutation.run(() =>
      api(`/workforce/assessments/${id}/decision`, { method: 'POST', body: JSON.stringify({ result }) }),
      assessments.refresh);
  }

  return (
    <Section title={t.ac_assessments} hint={t.ac_assessmentsHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      {reqs.loading && !reqs.data ? <Skeleton lines={2} /> : reqs.error && !reqs.data ? <ErrorBox error={reqs.error} onRetry={reqs.refresh} /> : !reqs.data || reqs.data.length === 0 ? <Empty>{t.ac_noRequirements}</Empty> : (
        <>
          {reqs.error ? <div className="mb-2"><ErrorBox error={reqs.error} onRetry={reqs.refresh} /></div> : null}
          <ul className="mb-4 grid gap-2 sm:grid-cols-2">
          {reqs.data.map((r) => (
            <li key={r.requirementId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <div className="flex flex-wrap items-center gap-1.5">
                <Chip tone="accent" icon={ListChecks}><span dir="ltr">{r.source === 'Organization' ? t.rqOrg : r.source}</span></Chip>
                <Chip tone={r.isMandatory ? 'warn' : 'mute'}>{r.isMandatory ? t.ac_mandatory : t.ac_suggested}</Chip>
              </div>
              <p dir="auto" className="mt-1.5 line-clamp-2 text-xs leading-6 st-mute">{r.reason}</p>
            </li>
          ))}
        </ul>
        </>
      )}
      <form onSubmit={createReq} className="mb-4 grid max-w-2xl gap-2 rounded-[var(--r-md)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] p-3 sm:grid-cols-2">
        <Field label={t.ac_skillId}>
          <Select value={reqSkillId} onChange={(e) => setReqSkillId(e.target.value)} aria-label={t.ac_skillId}>
            <option value="">—</option>
            {(skills.data ?? []).map((sk) => <option key={sk.skillId} value={sk.skillId}>{sk.name}</option>)}
          </Select>
        </Field>
        <Field label={t.reason}>
          <TextInput value={reqReason} onChange={(e) => setReqReason(e.target.value)} maxLength={1000} />
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" size="sm" disabled={mutation.busy || reqReason.trim().length < 3}>{t.ac_addRequirement}</Button>
        </div>
      </form>

      <h3 className="mb-2 text-sm font-semibold">{t.ac_createAssessment}</h3>
      <form onSubmit={createAssessment} className="mb-4 grid max-w-3xl gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 sm:grid-cols-2">
        <Field label={t.ac_memberId}>
          <Select value={memberId} onChange={(e) => { setMemberId(e.target.value); if (assessorId === e.target.value) setAssessorId(''); }} aria-label={t.ac_memberId}>
            <option value="">—</option>
            {activeMembers.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
        </Field>
        <Field label={t.ac_assessorId}>
          <Select value={assessorId} onChange={(e) => setAssessorId(e.target.value)} aria-label={t.ac_assessorId}>
            <option value="">—</option>
            {activeMembers.filter((m) => m.membershipId !== memberId).map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
          </Select>
        </Field>
        <Field label={t.ac_skillId}>
          <Select value={skillId} onChange={(e) => setSkillId(e.target.value)} aria-label={t.ac_skillId}>
            <option value="">—</option>
            {(skills.data ?? []).map((sk) => <option key={sk.skillId} value={sk.skillId}>{sk.name}</option>)}
          </Select>
        </Field>
        <Field label={t.ac_kind}>
          <Select value={kind} onChange={(e) => setKind(e.target.value)} aria-label={t.ac_kind}>
            {['Knowledge', 'ProcedureAck', 'Practical', 'Equipment', 'Workflow', 'Quality'].map((k) => <option key={k} value={k}>{k}</option>)}
          </Select>
        </Field>
        <Field label={t.ac_evidence}>
          <TextInput value={evidence} onChange={(e) => setEvidence(e.target.value)} maxLength={2000} />
        </Field>
        <div className="flex items-end">
          <Button type="submit" size="sm" disabled={mutation.busy || !memberId || !assessorId}>{t.ac_createAssessment}</Button>
        </div>
      </form>

      <h3 className="mb-2 text-sm font-semibold">{t.ac_pendingAssessments}</h3>
      {assessments.loading && !assessments.data ? <Skeleton lines={2} /> : assessments.error && !assessments.data ? <ErrorBox error={assessments.error} onRetry={assessments.refresh} /> : !assessments.data || assessments.data.length === 0 ? <Empty>{t.ac_noAssessments}</Empty> : (
        <ul className="mb-3 grid gap-2 sm:grid-cols-2">
          {assessments.data.map((a) => (
            <li key={a.assessmentId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 text-xs shadow-[var(--shadow-1)]">
              <p className="font-semibold">{memberName(a.membershipId)} · {skillName(a.skillId)}</p>
              <p className="mt-1 st-mute">{a.kind} · <StatusText code={a.result} /></p>
              <p className="mt-0.5 st-faint">{t.ac_assessorId}: {memberName(a.assessorMembershipId)}</p>
              {a.result === 'Pending' && a.assessorMembershipId === me ? (
                <div className="mt-2 flex flex-wrap gap-1.5">
                  <Button type="button" size="sm" disabled={mutation.busy} onClick={() => void decide(a.assessmentId, 'Pass')}>{t.verdictPass}</Button>
                  <Button type="button" size="sm" variant="secondary" disabled={mutation.busy} onClick={() => void decide(a.assessmentId, 'Fail')}>{t.verdictFail}</Button>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
      <p className="mt-2 text-xs st-faint">{t.ac_assessmentNote}</p>
    </Section>
  );
}
function EquipmentTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  void orgId;
  const mutation = useMutation();
  const [memberId, setMemberId] = useState('');
  const [equipmentId, setEquipmentId] = useState('');
  const [operation, setOperation] = useState('');
  const [evidence, setEvidence] = useState('');

  async function authorize(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() =>
      api('/workforce/equipment-authorizations', {
        method: 'POST',
        body: JSON.stringify({ membershipId: memberId.trim(), equipmentId: equipmentId.trim(), operation, scope: null, evidence, validUntilUtc: null }),
      }).then(() => {
        setMemberId('');
        setEquipmentId('');
        setOperation('');
        setEvidence('');
      }));
  }

  return (
    <Section title={t.ac_equipment} hint={t.ac_equipmentHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form onSubmit={authorize} className="grid max-w-2xl gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 sm:grid-cols-2">
        <p className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide st-mute sm:col-span-2">
          <Wrench aria-hidden className="h-3.5 w-3.5" />
          {t.ac_equipment}
        </p>
        <Field label={t.ac_memberId}>
          <TextInput value={memberId} onChange={(e) => setMemberId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <Field label={t.ex_equipmentIdPh}>
          <TextInput value={equipmentId} onChange={(e) => setEquipmentId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <Field label={t.ac_operation}>
          <TextInput value={operation} onChange={(e) => setOperation(e.target.value)} maxLength={100} />
        </Field>
        <Field label={t.su_evidence}>
          <TextInput value={evidence} onChange={(e) => setEvidence(e.target.value)} maxLength={1000} />
        </Field>
        <div className="sm:col-span-2">
          <Button type="submit" disabled={mutation.busy || !memberId.trim() || !equipmentId.trim() || operation.trim().length < 3 || !evidence.trim()}>{t.ac_authorize}</Button>
        </div>
      </form>
    </Section>
  );
}

function ProceduresTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  void orgId;
  const mutation = useMutation();
  const [memberId, setMemberId] = useState('');
  const [docId, setDocId] = useState('');
  const [rev, setRev] = useState('');

  async function ack(event: FormEvent) {
    event.preventDefault();
    await mutation.run(() =>
      api('/workforce/procedure-acknowledgments', {
        method: 'POST',
        body: JSON.stringify({ membershipId: memberId.trim(), docId: docId.trim(), revisionNumber: Number(rev), required: true }),
      }).then(() => {
        setMemberId('');
        setDocId('');
        setRev('');
      }));
  }

  return (
    <Section title={t.ac_procedures} hint={t.ac_proceduresHint}>
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <form onSubmit={ack} className="grid max-w-2xl gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 sm:grid-cols-3">
        <Field label={t.ac_memberId}>
          <TextInput value={memberId} onChange={(e) => setMemberId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <Field label={t.ac_docId}>
          <TextInput value={docId} onChange={(e) => setDocId(e.target.value)} dir="ltr" className="tnum" maxLength={64} />
        </Field>
        <Field label={t.ac_revision}>
          <TextInput value={rev} onChange={(e) => setRev(e.target.value)} inputMode="numeric" dir="ltr" className="tnum" />
        </Field>
        <div className="sm:col-span-3">
          <Button type="submit" disabled={mutation.busy}>{t.ac_acknowledge}</Button>
        </div>
      </form>
    </Section>
  );
}

function TeamTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const team = useApi<{ membershipId: string; displayName: string; verifiedSkills: number; activeAuthorizations: number; pendingAssessments: number; missingAcks: number }[]>(`/workforce/team`);
  void orgId;
  return (
    <Section title={t.ac_team} hint={t.ac_teamHint}>
      {team.loading && !team.data ? <Skeleton lines={3} /> : team.error && !team.data ? <ErrorBox error={team.error} onRetry={team.refresh} /> : !team.data || team.data.length === 0 ? <Empty /> : (
        <>
          {team.error ? <div className="mb-2"><ErrorBox error={team.error} onRetry={team.refresh} /></div> : null}
          <ul className="grid gap-2 sm:grid-cols-2">
          {team.data.map((m) => (
            <li key={m.membershipId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
              <div className="flex items-center gap-2.5">
                <span aria-hidden className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-[var(--accent-soft)] text-xs font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">
                  {m.displayName.trim().charAt(0).toUpperCase() || <Users className="h-4 w-4" />}
                </span>
                <div className="min-w-0">
                  <p dir="auto" className="truncate text-sm font-semibold">{m.displayName}</p>
                </div>
              </div>
              <dl className="mt-2.5 grid grid-cols-1 gap-1.5 text-xs sm:grid-cols-2">
                <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5 min-w-0">
                  <dt className="truncate text-[0.625rem] uppercase tracking-wide st-faint">{t.ac_verifiedSkills}</dt>
                  <dd className="tnum font-bold st-ok" dir="ltr">{m.verifiedSkills}</dd>
                </div>
                <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5 min-w-0">
                  <dt className="truncate text-[0.625rem] uppercase tracking-wide st-faint">{t.ac_authorizations}</dt>
                  <dd className="tnum font-bold" dir="ltr">{m.activeAuthorizations}</dd>
                </div>
                <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5 min-w-0">
                  <dt className="truncate text-[0.625rem] uppercase tracking-wide st-faint">{t.ac_pending}</dt>
                  <dd className={`tnum font-bold ${m.pendingAssessments > 0 ? 'st-warn' : ''}`} dir="ltr">{m.pendingAssessments}</dd>
                </div>
                <div className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-2 py-1.5 min-w-0">
                  <dt className="truncate text-[0.625rem] uppercase tracking-wide st-faint">{t.ac_missingAcks}</dt>
                  <dd className={`tnum font-bold ${m.missingAcks > 0 ? 'st-err' : ''}`} dir="ltr">{m.missingAcks}</dd>
                </div>
              </dl>
            </li>
          ))}
        </ul>
        </>
      )}
    </Section>
  );
}

/* ---------------- MP05 product learning layer ----------------
 * Journeys teach the REAL application: every lesson links to existing
 * routes that enforce their own authorization. Progress for low-stakes
 * learning lives in a user-scoped device pref (version-pinned); formal
 * qualification stays in the workforce API (courses/enrollments above). */

function useLearnPerms(orgId: string) {
  const { memberships } = useAuth();
  const me = memberships.find((m) => m.orgId === orgId) ?? null;
  const effPerms = useApi<{ isOwner: boolean; permissions: { permission: string }[] }>(
    me ? `/memberships/${me.membershipId}/effective-permissions` : null,
  );
  function can(perm?: string): boolean | null {
    if (!perm) return true;
    if (!effPerms.data) return effPerms.error ? false : null;
    return effPerms.data.isOwner || effPerms.data.permissions.some((p) => p.permission === perm);
  }
  return { can };
}

function LearnTab({ orgId }: { orgId: string }) {
  const { t } = useLang();
  const [params, setParams] = useSearchParams();
  const [tick, setTick] = useState(0);
  usePrefsUser(() => setTick((n) => n + 1));
  void tick;
  const journeyId = params.get('journey');
  const lessonId = params.get('lesson');

  function openJourney(id: string | null, lesson?: string | null) {
    const next = new URLSearchParams(params);
    next.set('tab', 'learn');
    if (id) next.set('journey', id); else next.delete('journey');
    if (lesson) next.set('lesson', lesson); else next.delete('lesson');
    setParams(next, { preventScrollReset: true });
  }

  if (lessonId) {
    const lesson = LESSONS.find((l) => l.id === lessonId);
    if (!lesson) return <Section title={t.learn} hint={t.learnNotFoundHint}><Empty /></Section>;
    return (
      <LessonReader
        orgId={orgId}
        lesson={lesson}
        onBack={() => openJourney(lesson.journeyId)}
        onDone={() => openJourney(lesson.journeyId)}
      />
    );
  }
  if (journeyId) {
    const journey = JOURNEYS.find((j) => j.id === journeyId);
    if (!journey) return <Section title={t.learn} hint={t.learnNotFoundHint}><Empty /></Section>;
    return <JourneyDetail orgId={orgId} journey={journey} onBack={() => openJourney(null)} onOpenLesson={(id) => openJourney(journeyId, id)} />;
  }
  return <LearnHome orgId={orgId} onOpenJourney={(id) => openJourney(id)} onOpenLesson={(j, l) => openJourney(j, l)} />;
}

function journeyState(progress: LearnProgress, journeyId: string): 'done' | 'active' | 'new' | 'stale' {
  const { done, total } = journeyProgress(progress, journeyId);
  if (done >= total && total > 0) return 'done';
  const j = JOURNEYS.find((x) => x.id === journeyId);
  const stale = (j?.lessonIds ?? []).some((id) => isLessonStale(progress, id));
  if (stale && done > 0) return 'stale';
  if (done > 0) return 'active';
  return progress.activeJourney === journeyId ? 'active' : 'new';
}

function LearnHome({ orgId, onOpenJourney, onOpenLesson }: { orgId: string; onOpenJourney: (id: string) => void; onOpenLesson: (j: string, l: string) => void }) {
  const { t, lang } = useLang();
  const { can } = useLearnPerms(orgId);
  void lang;
  const [progress, setProgress] = useState<LearnProgress>(() => readLearnProgress());
  usePrefsUser(() => setProgress(readLearnProgress()));
  const visible = JOURNEYS.filter((j) => !j.need || can(j.need) !== false);
  const recommended = visible.find((j) => {
    const s = journeyState(progress, j.id);
    return (s === 'new' || s === 'active') && !progress.dismissed.includes(j.id);
  });
  const activeId = progress.activeJourney && visible.some((j) => j.id === progress.activeJourney) ? progress.activeJourney : null;
  const activeJourney = activeId ? JOURNEYS.find((j) => j.id === activeId) ?? null : null;
  const activeLesson = activeJourney ? activeJourney.lessonIds.find((id) => !isLessonComplete(progress, id)) ?? null : null;

  const [libQ, setLibQ] = useState('');
  const libQuery = libQ.trim().toLowerCase();
  const library = visible
    .flatMap((journey) => journey.lessonIds
      .map((id) => LESSONS.find((l) => l.id === id))
      .filter((lesson): lesson is LessonDef => !!lesson)
      .map((lesson) => ({ lesson, journey })))
    .filter(({ lesson, journey }) => {
      if (!libQuery) return true;
      const haystack = [
        t[lesson.titleKey as keyof typeof t],
        t[lesson.objectiveKey as keyof typeof t],
        t[journey.titleKey as keyof typeof t],
      ].join(' ').toLowerCase();
      return haystack.includes(libQuery);
    });

  return (
    <div className="flex flex-col gap-4">
      <Section title={t.learnWelcome} hint={t.learnHint}>
        {activeJourney && activeLesson ? (
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div className="min-w-0 flex-1">
                <p className="flex flex-wrap items-center gap-1.5">
                  <Chip tone="accent" icon={BookOpen}>{t[activeJourney.categoryKey as keyof typeof t] as string}</Chip>
                  <Chip tone="mute">{t.learnInProgress}</Chip>
                </p>
                <p className="mt-1.5 truncate text-sm font-semibold">{t[activeJourney.titleKey as keyof typeof t] as string}</p>
                <p className="truncate text-xs st-mute">{t[LESSONS.find((l) => l.id === activeLesson)?.titleKey as keyof typeof t] as string}</p>
                <div className="mt-2 flex max-w-sm items-center gap-2">
                  <Meter
                    value={journeyProgress(progress, activeJourney.id).done}
                    max={journeyProgress(progress, activeJourney.id).total}
                    tone={MeterTone(journeyState(progress, activeJourney.id))}
                    label={t[activeJourney.titleKey as keyof typeof t] as string}
                  />
                  <span className="tnum shrink-0 text-[0.6875rem] st-faint" dir="ltr">
                    {journeyProgress(progress, activeJourney.id).done}/{journeyProgress(progress, activeJourney.id).total}
                  </span>
                </div>
              </div>
              <Button type="button" size="sm" onClick={() => onOpenLesson(activeJourney.id, activeLesson)}>{t.learnResume}</Button>
            </div>
          </div>
        ) : (
          <p className="text-sm st-mute">{t.learnEmpty}</p>
        )}
      </Section>

      {recommended ? (
        <Section title={t.learnContinue} hint={t[recommended.descKey as keyof typeof t] as string}>
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="flex flex-wrap items-center gap-1.5 text-sm font-semibold">
              <Chip tone="accent" icon={BookOpen}>{t[recommended.categoryKey as keyof typeof t] as string}</Chip>
              <span className="truncate">{t[recommended.titleKey as keyof typeof t] as string}</span>
            </p>
            <span className="flex flex-wrap gap-2">
              <Button type="button" size="sm" onClick={() => onOpenJourney(recommended.id)}>{t.learnStart}</Button>
              <Button type="button" size="sm" variant="secondary" onClick={() => setProgress(dismissJourney(recommended.id))}>{t.learnDismiss}</Button>
            </span>
          </div>
        </Section>
      ) : null}

      <Section title={t.learnJourneys} hint={t.learnJourneysHint}>
        <ul className="grid gap-2 sm:grid-cols-2">
          {visible.map((j) => {
            const st = journeyState(progress, j.id);
            const { done, total } = journeyProgress(progress, j.id);
            const locked = !!j.need && can(j.need) === false;
            return (
              <li key={j.id} data-journey={j.id} className="flex flex-col rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--border-strong)]">
                <div className="flex flex-wrap items-start justify-between gap-1.5">
                  <Chip tone="mute">{t[j.categoryKey as keyof typeof t] as string}</Chip>
                  {locked ? <Chip tone="mute" icon={Lock}>{t.learnLocked}</Chip> : <StateChip state={st} t={t} />}
                </div>
                <p className="mt-1.5 truncate text-sm font-bold">{t[j.titleKey as keyof typeof t] as string}</p>
                <p className="mt-0.5 line-clamp-2 text-xs leading-5 st-faint">{t[j.descKey as keyof typeof t] as string}</p>
                <div className="mt-2.5 flex items-center gap-2">
                  <Meter value={done} max={total} tone={MeterTone(st)} label={t[j.titleKey as keyof typeof t] as string} />
                  <span className="tnum shrink-0 text-[0.6875rem] st-faint" dir="ltr">{done}/{total}</span>
                </div>
                <div className="mt-2 flex items-center justify-end gap-2">
                  {!locked ? (
                    <Button type="button" size="sm" variant="secondary" onClick={() => onOpenJourney(j.id)}>
                      {st === 'new' ? t.learnStart : st === 'done' ? t.learnRestart : t.learnResume}
                    </Button>
                  ) : null}
                </div>
              </li>
            );
          })}
        </ul>
      </Section>

      {/* Full catalogue: journeys group the curriculum, but a learner who knows
          the topic can jump straight to the lesson. Search runs over the active
          language's title and objective only. */}
      <Section title={t.learnLibrary} hint={t.learnLibraryHint}>
        <div className="mb-2 max-w-sm">
          <TextInput
            value={libQ}
            onChange={(e) => setLibQ(e.target.value)}
            placeholder={t.learnSearchLibrary}
            aria-label={t.learnSearchLibrary}
            maxLength={80}
          />
        </div>
        <ul className="flex flex-col gap-1.5">
          {library.map(({ lesson, journey }) => (
            <li key={lesson.id}>
              <button
                type="button"
                onClick={() => onOpenLesson(lesson.journeyId, lesson.id)}
                className="flex w-full min-w-0 flex-wrap items-center gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-start transition-colors hover:border-[var(--accent)]"
              >
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-semibold">{t[lesson.titleKey as keyof typeof t] as string}</span>
                  <span className="mt-0.5 block truncate text-[0.6875rem] st-faint">{t[journey.titleKey as keyof typeof t] as string} · {t[lesson.objectiveKey as keyof typeof t] as string}</span>
                </span>
                {isLessonComplete(progress, lesson.id) ? <StateChip state="done" t={t} /> : <StateChip state={progress.activeJourney === lesson.journeyId ? 'active' : 'new'} t={t} />}
              </button>
            </li>
          ))}
          {library.length === 0 ? <li className="text-xs st-mute">{t.learnLibraryHint}</li> : null}
        </ul>
      </Section>
    </div>
  );
}

function JourneyDetail({ orgId, journey, onBack, onOpenLesson }: { orgId: string; journey: JourneyDef; onBack: () => void; onOpenLesson: (id: string) => void }) {
  const { t } = useLang();
  void orgId;
  const [progress, setProgress] = useState<LearnProgress>(() => readLearnProgress());
  usePrefsUser(() => setProgress(readLearnProgress()));
  const lessons = journey.lessonIds.map((id) => LESSONS.find((l) => l.id === id)!).filter(Boolean);
  const { done, total } = journeyProgress(progress, journey.id);
  return (
    <div className="flex flex-col gap-4">
      <Button type="button" size="sm" variant="secondary" className="self-start" onClick={onBack} aria-label={t.learnTourBack}>
        <BackArrow />
      </Button>
      <Section title={t[journey.titleKey as keyof typeof t] as string} hint={t[journey.descKey as keyof typeof t] as string}>
        <div className="mb-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <Chip tone="accent" icon={BookOpen}>{t[journey.categoryKey as keyof typeof t] as string}</Chip>
            <span className="tnum text-xs font-semibold st-mute" dir="ltr">{done}/{total}</span>
          </div>
          <div className="mt-2"><Meter value={done} max={total} tone={MeterTone(journeyState(progress, journey.id))} label={t[journey.titleKey as keyof typeof t] as string} /></div>
        </div>
        <ol className="flex flex-col gap-1.5">
          {lessons.map((l, ix) => {
            const doneLesson = isLessonComplete(progress, l.id);
            const stale = isLessonStale(progress, l.id);
            return (
              <li key={l.id}>
                <button
                  type="button"
                  data-lesson={l.id}
                  onClick={() => { setActiveJourney(journey.id); onOpenLesson(l.id); }}
                  className="group flex min-h-[44px] w-full items-center gap-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-start text-sm transition-colors hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  <span className={`tnum grid h-7 w-7 shrink-0 place-items-center rounded-full text-[0.6875rem] font-bold ${doneLesson ? 'bg-[var(--ok-soft)] text-[var(--ok)]' : 'bg-[var(--accent-soft)] text-[var(--accent-ink)] dark:text-[var(--accent)]'}`}>
                    {doneLesson ? <BadgeCheck aria-hidden className="h-3.5 w-3.5" /> : ix + 1}
                  </span>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate font-semibold">{t[l.titleKey as keyof typeof t] as string}</span>
                    <span className="block truncate text-xs st-faint">{t[l.objectiveKey as keyof typeof t] as string}</span>
                  </span>
                  {doneLesson ? <Chip tone="ok">{t.learnDone}</Chip> : stale ? <Chip tone="warn" icon={Clock}>{t.learnUpdated}</Chip> : null}
                  <ChevronRight aria-hidden className="h-4 w-4 shrink-0 text-[var(--ink-3)] transition-colors group-hover:text-[var(--accent-ink)] rtl:rotate-180" />
                </button>
              </li>
            );
          })}
        </ol>
      </Section>
    </div>
  );
}

function LessonReader({ orgId, lesson, onBack, onDone }: { orgId: string; lesson: LessonDef; onBack: () => void; onDone: () => void }) {
  const { t, lang } = useLang();
  const [exerciseOk, setExerciseOk] = useState(false);
  const [finished, setFinished] = useState(false);
  return (
    <div className="flex flex-col gap-4">
      <Button type="button" size="sm" variant="secondary" className="self-start" onClick={onBack} aria-label={t.learnTourBack}>
        <BackArrow />
      </Button>
      <Section title={t[lesson.titleKey as keyof typeof t] as string} hint={t[lesson.objectiveKey as keyof typeof t] as string}>
        {/* Reading measure: comfortable line length for long-form lesson text. */}
        <article className="max-w-[70ch]">
          <p className="mb-1 text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.learnObjective}</p>
          <p className="mb-4 text-[0.9375rem] leading-7">{t[lesson.objectiveKey as keyof typeof t] as string}</p>
          {lesson.body[lang].map((p, i) => (
            <p key={i} className="mb-2.5 text-[0.9375rem] leading-8">{p}</p>
          ))}
          <p className="mb-1.5 mt-4 text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.learnSteps}</p>
          <ol className="mb-3 flex flex-col gap-2">
            {lesson.steps[lang].map((s, i) => (
              <li key={i} className="flex gap-2.5">
                <span aria-hidden className="tnum mt-1 grid h-5 w-5 shrink-0 place-items-center rounded-full bg-[var(--accent-soft)] text-[0.625rem] font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]">{i + 1}</span>
                <span className="min-w-0 text-[0.9375rem] leading-7">{s}</span>
              </li>
            ))}
          </ol>
          <p className="mb-1.5 mt-4 text-[0.6875rem] font-bold uppercase tracking-wide st-mute">{t.learnMistakes}</p>
          <ul className="mb-2 flex list-disc flex-col gap-1.5 ps-5 text-[0.9375rem] leading-7">
            {lesson.mistakes[lang].map((s, i) => <li key={i}>{s}</li>)}
          </ul>
          {lesson.warning ? <p className="mb-2 rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-2 text-sm st-warn">{lesson.warning[lang]}</p> : null}
        </article>
      </Section>

      {lesson.id === 'welcome-tour' ? <TourStarter orgId={orgId} onStarted={() => setExerciseOk(true)} /> : null}
      {lesson.exercise ? <ExerciseBlock orgId={orgId} lang={lang} exercise={lesson.exercise} onValid={() => setExerciseOk(true)} /> : null}

      {finished ? (
        <Section title={t.learnDone} hint={t.learnDoneHint}>
          <div className="flex flex-wrap items-center gap-2">
            <span className="inline-flex items-center gap-1.5 text-sm st-ok">
              <BadgeCheck aria-hidden className="h-4 w-4" />
              {t.learnDone}
            </span>
            <Button type="button" size="sm" onClick={onDone}>{t.learnResume}</Button>
          </div>
        </Section>
      ) : (
        <Button
          type="button"
          className="self-start"
          disabled={!!lesson.exercise && !exerciseOk}
          onClick={() => { completeLesson(lesson.id); setFinished(true); }}
        >
          {t.learnMarkComplete}
        </Button>
      )}
    </div>
  );
}

function ExerciseBlock({ orgId, lang, exercise, onValid }: { orgId: string; lang: Lang; exercise: ExerciseDef; onValid: () => void }) {
  if (exercise.kind === 'visit') {
    return <VisitExercise orgId={orgId} route={exercise.route} verifyLabel={exercise.verifyLabel[lang]} onValid={onValid} />;
  }
  return <CheckExercise exercise={exercise} lang={lang} onValid={onValid} />;
}

function VisitExercise({ orgId, route, verifyLabel, onValid }: { orgId: string; route: string; verifyLabel: string; onValid: () => void }) {
  const { t } = useLang();
  const [tick, setTick] = useState(0);
  usePrefsUser(() => setTick((n) => n + 1));
  void tick;
  // Verified from the shell's own route journal: the learner really navigated
  // to the module (recorded on every permitted route change, org-scoped).
  const visited = hasVisitedModule(orgId, route);
  return (
    <Section title={t.learnExercise} hint={t.learnExerciseHint}>
      <div className="flex flex-wrap items-center gap-2">
        <Link
          to={`/org/${orgId}${route}`}
          className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-4 py-2 text-sm font-semibold shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)] dark:hover:text-[var(--accent)]"
        >
          {verifyLabel}
          <ChevronRight aria-hidden className="h-4 w-4 rtl:rotate-180" />
        </Link>
        <Button
          type="button"
          size="sm"
          variant="secondary"
          disabled={!visited}
          onClick={onValid}
        >
          {t.learnVerifyVisit}
        </Button>
      </div>
      {visited ? <p role="status" className="mt-2 inline-flex items-center gap-1 text-xs font-semibold st-ok"><BadgeCheck aria-hidden className="h-3.5 w-3.5" />{t.learnVisited}</p> : null}
    </Section>
  );
}

function CheckExercise({ exercise, lang, onValid }: { exercise: Extract<ExerciseDef, { kind: 'check' }>; lang: Lang; onValid: () => void }) {
  const { t } = useLang();
  const [picked, setPicked] = useState<number | null>(null);
  const [answered, setAnswered] = useState<'ok' | 'bad' | null>(null);
  const options = exercise.options[lang];
  return (
    <Section title={t.learnCheck} hint={t.learnCheckHint}>
      <p className="mb-2 text-sm font-semibold">{exercise.question[lang]}</p>
      <div className="flex max-w-[70ch] flex-col gap-1.5" role="radiogroup" aria-label={exercise.question[lang]}>
        {options.map((o, i) => (
          <label
            key={i}
            className={`flex min-h-[44px] cursor-pointer items-center gap-2.5 rounded-[var(--r-md)] border px-3 py-2 text-sm transition-colors ${
              picked === i
                ? 'border-[var(--accent)] bg-[var(--accent-soft)]'
                : 'border-[var(--border)] bg-[var(--surface)] hover:border-[var(--border-strong)]'
            }`}
          >
            <input type="radio" name="check" checked={picked === i} onChange={() => { setPicked(i); setAnswered(null); }} className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
            <span>{o}</span>
          </label>
        ))}
      </div>
      <div className="mt-2 flex flex-wrap gap-2">
        <Button
          type="button"
          size="sm"
          disabled={picked === null}
          onClick={() => {
            if (picked === exercise.answer) { setAnswered('ok'); onValid(); }
            else setAnswered('bad');
          }}
        >
          {t.learnCheck}
        </Button>
        {answered === 'bad' ? (
          <Button type="button" size="sm" variant="secondary" onClick={() => { setPicked(null); setAnswered(null); }}>{t.learnTryAgain}</Button>
        ) : null}
      </div>
      {answered ? (
        <p role="status" className={`mt-2 inline-flex items-center gap-1.5 text-sm font-semibold ${answered === 'ok' ? 'st-ok' : 'st-err'}`}>
          {answered === 'ok' ? <BadgeCheck aria-hidden className="h-4 w-4" /> : null}
          {answered === 'ok' ? t.learnCorrect : t.learnIncorrect}
          <span className="font-normal st-mute">{exercise.explanation[lang]}</span>
        </p>
      ) : null}
    </Section>
  );
}

function TourStarter({ orgId, onStarted }: { orgId: string; onStarted: () => void }) {
  const { t } = useLang();
  void orgId;
  return (
    <Section title={t.learnStartTour} hint={t.learnStartTourHint}>
      <p className="mb-2 flex items-center gap-1.5 text-sm st-mute">
        <BookOpen aria-hidden className="h-4 w-4 text-[var(--ink-3)]" />
        <span className="tnum" dir="ltr">{FIRST_STEPS_TOUR.length}</span> · {t.learnExercise}
      </p>
      <Button
        type="button"
        onClick={() => {
          startTour('first-steps');
          notifyPrefsUserChanged();
          onStarted();
        }}
      >
        {t.learnStartTour}
      </Button>
    </Section>
  );
}
