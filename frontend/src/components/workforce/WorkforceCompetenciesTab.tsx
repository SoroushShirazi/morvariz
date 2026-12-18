// Module 06: competency lifecycle (declare -> submit -> evidence -> verify /
// reject / reassess / status), scheduled assessments, and the skill matrix.

import { useMemo, useState } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import type {
  CompetencyAssessmentView, MemberCompetencyView, ProficiencyFrameworkView,
  SkillCatalogItemView, SkillMatrixView,
} from './workforceTypes';
import { FieldError, InlineNotice, PagerBar, StatusPill, WfError } from './workforceBits';
import {
  isoOrNull, matrixCellTone, matrixStateKey, methodLabel, pageCount, toDateTimeInput,
} from './workforceUi';

interface MemberOpt { membershipId: string; displayName: string }

interface Props {
  orgId: string;
  canManage: boolean;
  canAssess: boolean;
  canVerify: boolean;
  skills: SkillCatalogItemView[];
  frameworks: ProficiencyFrameworkView[];
  members: MemberOpt[];
  onSharedChanged: () => void;
}

const METHODS = ['Observation', 'Practical', 'WrittenTest', 'Portfolio', 'Interview'];
const STATUS_TARGETS = ['Suspended', 'Revoked'];

export function WorkforceCompetenciesTab({
  orgId, canManage, canAssess, canVerify, skills, frameworks, members, onSharedChanged,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const base = `/orgs/${orgId}/workforce`;

  const [queueStatus, setQueueStatus] = useState('');
  const queue = useApi<MemberCompetencyView[]>(
    `${base}/competencies/review-queue${queueStatus ? `?status=${encodeURIComponent(queueStatus)}` : ''}`,
  );
  const [pendingOnly, setPendingOnly] = useState(false);
  const assessments = useApi<CompetencyAssessmentView[]>(
    `${base}/assessments?pendingOnly=${pendingOnly ? 'true' : 'false'}`,
  );
  const [matrixPage, setMatrixPage] = useState(1);
  const matrix = useApi<SkillMatrixView>(`${base}/skill-matrix?page=${matrixPage}&pageSize=15`);

  const [notice, setNotice] = useState('');

  const skillName = useMemo(() => new Map(skills.map((s) => [s.skillId, s.name])), [skills]);
  const maxLevel = useMemo(() => {
    const defaultFw = frameworks.find((f) => f.isDefault) ?? frameworks[0];
    const max = defaultFw?.levels.reduce((m, l) => Math.max(m, l.ordinal), 0) ?? 0;
    return Math.max(1, max || 5);
  }, [frameworks]);
  const levelOptions = useMemo(() => Array.from({ length: maxLevel }, (_, i) => i + 1), [maxLevel]);

  function refreshAll() {
    queue.refresh();
    assessments.refresh();
    matrix.refresh();
    onSharedChanged();
  }

  // ---- declare dialog ----
  const [declareOpen, setDeclareOpen] = useState(false);
  const [decMember, setDecMember] = useState('');
  const [decSkill, setDecSkill] = useState('');
  const [decLevel, setDecLevel] = useState('1');
  const [decNote, setDecNote] = useState('');
  const [decBusy, setDecBusy] = useState(false);
  const [decError, setDecError] = useState<unknown>(null);
  const [decTouched, setDecTouched] = useState(false);
  function openDeclare() {
    setDecMember(members[0]?.membershipId ?? '');
    setDecSkill(skills[0]?.skillId ?? '');
    setDecLevel('1'); setDecNote(''); setDecTouched(false); setDecError(null); setDeclareOpen(true);
  }
  async function saveDeclare() {
    setDecTouched(true); setDecError(null);
    if (!decMember || !decSkill) return;
    setDecBusy(true);
    try {
      await api(`${base}/technicians/${decMember}/competencies`, {
        method: 'POST',
        body: JSON.stringify({
          skillId: decSkill, claimedLevelOrdinal: Number(decLevel) || null,
          evidenceNote: decNote.trim() || null, evidenceDocumentId: null,
        }),
      });
      setDeclareOpen(false); setNotice(t.wf_saved); refreshAll();
    } catch (e) { setDecError(e); } finally { setDecBusy(false); }
  }

  // ---- queue dialog state ----
  type QueueAction = 'submit' | 'evidence' | 'approve' | 'reject' | 'reassess' | 'status';
  const [action, setAction] = useState<QueueAction | null>(null);
  const [comp, setComp] = useState<MemberCompetencyView | null>(null);
  const [note, setNote] = useState('');
  const [decisionLevel, setDecisionLevel] = useState('1');
  const [effectiveFrom, setEffectiveFrom] = useState('');
  const [expiresAt, setExpiresAt] = useState('');
  const [nextDue, setNextDue] = useState('');
  const [restrictions, setRestrictions] = useState('');
  const [conditional, setConditional] = useState(false);
  const [reassessWhen, setReassessWhen] = useState('');
  const [reassessAssessor, setReassessAssessor] = useState('');
  const [statusTarget, setStatusTarget] = useState('Suspended');
  const [actionBusy, setActionBusy] = useState(false);
  const [actionError, setActionError] = useState<unknown>(null);
  const [actionTouched, setActionTouched] = useState(false);

  function openAction(kind: QueueAction, c: MemberCompetencyView) {
    setComp(c); setAction(kind);
    setNote(''); setDecisionLevel(String(c.verifiedLevelOrdinal ?? c.claimedLevelOrdinal ?? 1));
    setEffectiveFrom(toDateTimeInput()); setExpiresAt(''); setNextDue(''); setRestrictions(c.restrictions ?? '');
    setConditional(c.effectiveStatus === 'ConditionallyQualified');
    setReassessWhen(''); setReassessAssessor(c.assessorMembershipId ?? '');
    setStatusTarget('Suspended'); setActionError(null); setActionTouched(false);
  }

  async function submitAction() {
    if (!comp || !action) return;
    setActionTouched(true); setActionError(null);
    const compPath = `${base}/technicians/${comp.membershipId}/competencies/${comp.skillId}`;
    setActionBusy(true);
    try {
      if (action === 'submit') {
        await api(`${compPath}/submit`, {
          method: 'POST', body: JSON.stringify({ evidenceNote: note.trim() || null, evidenceDocumentId: null }),
        });
      } else if (action === 'evidence') {
        if (note.trim().length < 3) return;
        await api(`${compPath}/request-evidence`, { method: 'POST', body: JSON.stringify({ note: note.trim() }) });
      } else if (action === 'approve') {
        if (note.trim().length < 3) return;
        await api(`${compPath}/approve`, {
          method: 'POST',
          body: JSON.stringify({
            verifiedLevelOrdinal: Number(decisionLevel),
            effectiveFromUtc: isoOrNull(effectiveFrom),
            expiresAtUtc: isoOrNull(expiresAt),
            restrictions: restrictions.trim() || null,
            nextAssessmentDueAtUtc: isoOrNull(nextDue),
            conditionallyQualified: conditional,
            note: note.trim(),
            expectedRowVersion: comp.rowVersion,
          }),
        });
      } else if (action === 'reject') {
        if (note.trim().length < 3) return;
        await api(`${compPath}/reject`, { method: 'POST', body: JSON.stringify({ reason: note.trim() }) });
      } else if (action === 'reassess') {
        if (note.trim().length < 3) return;
        await api(`${compPath}/reassess`, {
          method: 'POST',
          body: JSON.stringify({
            note: note.trim(), scheduledForUtc: isoOrNull(reassessWhen),
            assessorMembershipId: reassessAssessor || null,
          }),
        });
      } else if (action === 'status') {
        if (note.trim().length < 3) return;
        await api(`${compPath}/status`, {
          method: 'POST', body: JSON.stringify({ status: statusTarget, reason: note.trim() }),
        });
      }
      setAction(null); setNotice(t.wf_saved); refreshAll();
    } catch (e) { setActionError(e); } finally { setActionBusy(false); }
  }

  // ---- schedule assessment ----
  const [assessOpen, setAssessOpen] = useState(false);
  const [asMember, setAsMember] = useState('');
  const [asSkill, setAsSkill] = useState('');
  const [asMethod, setAsMethod] = useState('Practical');
  const [asAssessor, setAsAssessor] = useState('');
  const [asWhen, setAsWhen] = useState('');
  const [asCriteria, setAsCriteria] = useState('');
  const [asLevel, setAsLevel] = useState('');
  const [asNote, setAsNote] = useState('');
  const [asBusy, setAsBusy] = useState(false);
  const [asError, setAsError] = useState<unknown>(null);
  const [asTouched, setAsTouched] = useState(false);
  function openSchedule() {
    setAsMember(members[0]?.membershipId ?? ''); setAsSkill(skills[0]?.skillId ?? '');
    setAsMethod('Practical'); setAsAssessor(members[0]?.membershipId ?? ''); setAsWhen('');
    setAsCriteria(''); setAsLevel(''); setAsNote(''); setAsError(null); setAsTouched(false); setAssessOpen(true);
  }
  async function saveAssessment() {
    setAsTouched(true); setAsError(null);
    if (!asMember || !asSkill || !asAssessor) return;
    setAsBusy(true);
    try {
      await api(`${base}/assessments`, {
        method: 'POST',
        body: JSON.stringify({
          membershipId: asMember, skillId: asSkill, method: asMethod, assessorMembershipId: asAssessor,
          scheduledForUtc: isoOrNull(asWhen), criteriaNotes: asCriteria.trim() || null,
          claimedLevelOrdinal: asLevel ? Number(asLevel) : null,
          evidenceNote: asNote.trim() || null, evidenceDocumentId: null,
        }),
      });
      setAssessOpen(false); setNotice(t.wf_saved); refreshAll();
    } catch (e) { setAsError(e); } finally { setAsBusy(false); }
  }

  // ---- complete assessment ----
  const [completeTarget, setCompleteTarget] = useState<CompetencyAssessmentView | null>(null);
  const [cmpResult, setCmpResult] = useState('Pass');
  const [cmpLevel, setCmpLevel] = useState('');
  const [cmpFrom, setCmpFrom] = useState('');
  const [cmpExpires, setCmpExpires] = useState('');
  const [cmpNext, setCmpNext] = useState('');
  const [cmpRestrictions, setCmpRestrictions] = useState('');
  const [cmpComments, setCmpComments] = useState('');
  const [cmpNote, setCmpNote] = useState('');
  const [cmpBusy, setCmpBusy] = useState(false);
  const [cmpError, setCmpError] = useState<unknown>(null);
  const [cmpTouched, setCmpTouched] = useState(false);
  function openComplete(a: CompetencyAssessmentView) {
    setCompleteTarget(a); setCmpResult('Pass'); setCmpLevel(String(a.assessedLevelOrdinal ?? a.claimedLevelOrdinal ?? 1));
    setCmpFrom(toDateTimeInput()); setCmpExpires(''); setCmpNext(''); setCmpRestrictions('');
    setCmpComments(a.criteriaNotes ?? ''); setCmpNote(''); setCmpError(null); setCmpTouched(false);
  }
  async function saveComplete() {
    if (!completeTarget) return;
    setCmpTouched(true); setCmpError(null);
    if (cmpResult === 'Pass' && !cmpLevel) return;
    if (cmpNote.trim().length < 3) return;
    setCmpBusy(true);
    try {
      await api(`${base}/assessments/${completeTarget.assessmentId}/complete`, {
        method: 'POST',
        body: JSON.stringify({
          result: cmpResult,
          assessedLevelOrdinal: cmpResult === 'Pass' && cmpLevel ? Number(cmpLevel) : null,
          effectiveFromUtc: isoOrNull(cmpFrom),
          expiresAtUtc: isoOrNull(cmpExpires),
          restrictions: cmpRestrictions.trim() || null,
          evidenceNote: completeTarget.evidenceNote ?? null,
          evidenceDocumentId: null,
          reviewerComments: cmpComments.trim() || null,
          nextAssessmentDueAtUtc: isoOrNull(cmpNext),
          note: cmpNote.trim(),
          expectedRowVersion: completeTarget.rowVersion,
        }),
      });
      setCompleteTarget(null); setNotice(t.wf_saved); refreshAll();
    } catch (e) { setCmpError(e); } finally { setCmpBusy(false); }
  }

  const queueItems = queue.data ?? [];
  const assessItems = assessments.data ?? [];
  const matrixData = matrix.data;
  const matrixPages = pageCount(matrixData?.totalRows ?? 0, matrixData?.pageSize ?? 15);

  const actionTitle = action === 'submit' ? t.wf_comp_submit
    : action === 'evidence' ? t.wf_comp_requestEvidenceTitle
      : action === 'approve' ? t.wf_comp_approveTitle
        : action === 'reject' ? t.wf_comp_rejectTitle
          : action === 'reassess' ? t.wf_comp_reassessTitle
            : t.wf_comp_statusTitle;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>

      <Section
        title={t.wf_comp_title}
        hint={t.wf_comp_hint}
        action={(
          <div className="flex flex-wrap items-center gap-2">
            <div className="w-44">
              <Select aria-label={t.wf_status} value={queueStatus} onChange={(e) => setQueueStatus(e.target.value)}>
                <option value="">{t.wf_people_statusAll}</option>
                {['SelfDeclared', 'PendingAssessment', 'UnderReview', 'Verified', 'Rejected', 'Suspended', 'Revoked', 'Expired'].map((s) => (
                  <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>
                ))}
              </Select>
            </div>
            <SecondaryButton type="button" onClick={refreshAll}><RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}</SecondaryButton>
            {canManage || canAssess ? (
              <Button type="button" onClick={openDeclare}><Plus size={14} aria-hidden="true" />{t.wf_comp_declare}</Button>
            ) : null}
          </div>
        )}
      >
        {queue.loading && !queue.data ? <Skeleton lines={4} /> : null}
        {queue.error ? <ErrorBox error={queue.error} onRetry={queue.refresh} /> : null}
        {queue.data && queueItems.length === 0 ? <Empty>{t.wf_comp_empty}</Empty> : null}
        {queueItems.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {queueItems.map((c) => {
              const open = ['SelfDeclared', 'PendingAssessment', 'UnderReview', 'LegacyUnverified'].includes(c.effectiveStatus);
              const canSubmit = c.status === 'SelfDeclared' && (canManage || canAssess);
              const canEvidence = canAssess && ['PendingAssessment', 'UnderReview'].includes(c.status);
              const canVerifyNow = canVerify && ['PendingAssessment', 'UnderReview', 'LegacyUnverified'].includes(c.status);
              const canReject = canVerify && ['SelfDeclared', 'PendingAssessment', 'UnderReview'].includes(c.status);
              return (
                <li key={`${c.membershipId}-${c.skillId}`} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                  <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                      <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="break-words text-sm font-bold" dir="auto">{c.memberName}</span>
                        <span aria-hidden="true">·</span>
                        <span className="break-words text-sm font-semibold" dir="auto">{c.skillName}</span>
                        <StatusPill code={c.effectiveStatus || c.status} />
                        {c.effectiveStatus !== c.status ? <Pill tone="mute">{t.wf_comp_status}: {t[`wf_st_${c.status}` as keyof typeof t]}</Pill> : null}
                        {c.verifiedLevelName ? <Pill tone="ok">{t.wf_comp_verifiedLevel}: {c.verifiedLevelName}</Pill> : null}
                        {c.claimedLevelOrdinal != null && !c.verifiedLevelOrdinal ? (
                          <Pill tone="mute">{t.wf_comp_claimed}: {t.wf_level.replace('{number}', String(c.claimedLevelOrdinal))}</Pill>
                        ) : null}
                      </div>
                      {c.evidenceNote ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{c.evidenceNote}</p> : null}
                      <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                        {c.assessorName ? <span>{t.wf_comp_assessor}: {c.assessorName}</span> : null}
                        {c.expiresAtUtc ? <span className="tnum">{t.wf_comp_expires}: {formatDateTime(c.expiresAtUtc, lang)}</span> : null}
                        {c.restrictions ? <span className="break-words">{t.wf_comp_restrictions}: {c.restrictions}</span> : null}
                      </div>
                    </div>
                    <div className="flex min-w-0 flex-wrap items-center gap-2">
                      {canSubmit ? (
                        <SecondaryButton type="button" onClick={() => openAction('submit', c)}>{t.wf_comp_submit}</SecondaryButton>
                      ) : null}
                      {canEvidence ? (
                        <SecondaryButton type="button" onClick={() => openAction('evidence', c)}>{t.wf_comp_requestEvidence}</SecondaryButton>
                      ) : null}
                      {canVerifyNow ? (
                        <Button type="button" onClick={() => openAction('approve', c)}>{t.wf_comp_approve}</Button>
                      ) : null}
                      {canReject ? (
                        <SecondaryButton type="button" onClick={() => openAction('reject', c)}>{t.wf_comp_reject}</SecondaryButton>
                      ) : null}
                      {canVerify && !open ? (
                        <SecondaryButton type="button" onClick={() => openAction('reassess', c)}>{t.wf_comp_reassess}</SecondaryButton>
                      ) : null}
                      {canVerify && !open ? (
                        <SecondaryButton type="button" onClick={() => openAction('status', c)}>{t.wf_comp_suspend}</SecondaryButton>
                      ) : null}
                    </div>
                  </div>
                </li>
              );
            })}
          </ul>
        ) : null}
      </Section>

      <Section
        title={t.wf_assess_title}
        hint={t.wf_assess_hint}
        action={(
          <div className="flex flex-wrap items-center gap-2">
            <label className="inline-flex min-h-[44px] items-center gap-2 text-xs">
              <input type="checkbox" className="h-4 w-4" checked={pendingOnly}
                onChange={(e) => setPendingOnly(e.target.checked)} />
              {t.wf_assess_pendingOnly}
            </label>
            {canAssess ? (
              <Button type="button" onClick={openSchedule}><Plus size={14} aria-hidden="true" />{t.wf_assess_new}</Button>
            ) : null}
          </div>
        )}
      >
        {assessments.loading && !assessments.data ? <Skeleton lines={3} /> : null}
        {assessments.error ? <ErrorBox error={assessments.error} onRetry={assessments.refresh} /> : null}
        {assessments.data && assessItems.length === 0 ? <Empty>{t.wf_assess_empty}</Empty> : null}
        {assessItems.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {assessItems.map((a) => (
              <li key={a.assessmentId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-bold" dir="auto">{a.memberName} · {a.skillName}</span>
                      <StatusPill code={a.result} />
                      <Pill tone="mute">{methodLabel(dict, a.method)}</Pill>
                    </div>
                    <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                      <span>{t.wf_assess_assessor}: {a.assessorName || '—'}</span>
                      {a.scheduledForUtc ? <span className="tnum">{t.wf_assess_scheduled}: {formatDateTime(a.scheduledForUtc, lang)}</span> : null}
                      {a.completedAtUtc ? <span className="tnum">{t.wf_assess_completedAt}: {formatDateTime(a.completedAtUtc, lang)}</span> : null}
                      {a.assessedLevelOrdinal != null ? <span>{t.wf_assess_level}: {t.wf_level.replace('{number}', String(a.assessedLevelOrdinal))}</span> : null}
                    </div>
                    {a.criteriaNotes ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{a.criteriaNotes}</p> : null}
                    {a.reviewerComments ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{a.reviewerComments}</p> : null}
                  </div>
                  {canAssess && a.result === 'Pending' ? (
                    <SecondaryButton type="button" onClick={() => openComplete(a)}>{t.wf_assess_complete}</SecondaryButton>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </Section>

      <Section title={t.wf_matrix_title} hint={t.wf_matrix_hint}>
        {matrix.loading && !matrixData ? <Skeleton lines={4} /> : null}
        {matrix.error ? <ErrorBox error={matrix.error} onRetry={matrix.refresh} /> : null}
        {matrixData && matrixData.rows.length === 0 ? <Empty>{t.wf_matrix_empty}</Empty> : null}
        {matrixData && matrixData.rows.length > 0 ? (
          <div className="min-w-0 overflow-x-auto" role="group" tabIndex={0} aria-label={t.wf_matrix_title}>
            <table className="w-full text-start text-sm" style={{ minWidth: `${Math.max(560, 230 + matrixData.columns.length * 150)}px` }}>
              <caption className="sr-only">{t.wf_matrix_title}</caption>
              <thead>
                <tr className="border-b border-[var(--border)] text-xs st-mute">
                  <th scope="col" className="sticky start-0 bg-[var(--surface)] px-2 py-2 text-start font-semibold">{t.wf_matrix_person}</th>
                  {matrixData.columns.map((col) => (
                    <th key={col.skillId} scope="col" className="px-2 py-2 text-start font-semibold" dir="auto">
                      <span className="break-words">{col.name}</span>
                      {!col.isActive ? <span className="ms-1 text-[0.65rem]">({t.wf_skills_inactive})</span> : null}
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {matrixData.rows.map((row) => (
                  <tr key={row.membershipId} className="border-b border-[var(--border)] align-top">
                    <th scope="row" className="sticky start-0 bg-[var(--surface)] px-2 py-2 text-start align-top">
                      <span className="break-words text-sm font-semibold" dir="auto">{row.displayName}</span>
                      <div className="text-xs st-mute" dir="auto">{row.jobTitle || row.primaryWorkcellName || ''}</div>
                    </th>
                    {matrixData.columns.map((col) => {
                      const cell = row.cells.find((c) => c.skillId === col.skillId);
                      const state = cell?.state ?? 'NoDeclaredSkill';
                      return (
                        <td key={col.skillId} className="px-2 py-2">
                          <Pill tone={matrixCellTone(state)}>
                            {t[matrixStateKey(state) as keyof typeof t]}
                          </Pill>
                          {cell?.verifiedLevelName ? (
                            <div className="mt-1 text-xs font-semibold" dir="auto">{cell.verifiedLevelName}</div>
                          ) : cell?.claimedLevelOrdinal != null ? (
                            <div className="mt-1 text-xs st-mute">{t.wf_level.replace('{number}', String(cell.claimedLevelOrdinal))}</div>
                          ) : null}
                          {cell?.expiresAtUtc ? (
                            <div className="mt-0.5 text-[0.65rem] st-mute tnum">{formatDateOnly(cell.expiresAtUtc.slice(0, 10), lang)}</div>
                          ) : null}
                        </td>
                      );
                    })}
                  </tr>
                ))}
              </tbody>
            </table>
            {matrixPages > 1 ? (
              <PagerBar page={matrixData.page} pages={matrixPages}
                onPrev={() => setMatrixPage((p) => Math.max(1, p - 1))}
                onNext={() => setMatrixPage((p) => Math.min(matrixPages, p + 1))} />
            ) : null}
          </div>
        ) : null}
        {matrixData && matrixData.notes.length > 0 ? (
          <ul className="mt-2 flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
            {matrixData.notes.map((n, i) => <li key={i} className="break-words" dir="auto">{n}</li>)}
          </ul>
        ) : null}
      </Section>

      {/* Declare dialog */}
      {declareOpen ? (
        <Dialog title={t.wf_comp_declareTitle} onClose={() => setDeclareOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveDeclare(); }}>
            <Field label={t.wf_comp_member}>
              <Select value={decMember} required onChange={(e) => setDecMember(e.target.value)}>
                <option value="">{t.wf_choose}</option>
                {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
              </Select>
            </Field>
            <Field label={t.wf_comp_skill}>
              <Select value={decSkill} required onChange={(e) => setDecSkill(e.target.value)}>
                <option value="">{t.wf_choose}</option>
                {skills.map((s) => <option key={s.skillId} value={s.skillId}>{s.name}</option>)}
              </Select>
            </Field>
            <Field label={t.wf_comp_claimedLevel}>
              <Select value={decLevel} onChange={(e) => setDecLevel(e.target.value)}>
                {levelOptions.map((l) => <option key={l} value={l}>{t.wf_level.replace('{number}', String(l))}</option>)}
              </Select>
            </Field>
            <Field label={t.wf_comp_evidenceNote}>
              <TextArea value={decNote} maxLength={2000} onChange={(e) => setDecNote(e.target.value)} />
            </Field>
            {decTouched && (!decMember || !decSkill) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {decError ? <WfError error={decError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setDeclareOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={decBusy}>{decBusy ? t.wf_saving : t.wf_create}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {/* Queue action dialog */}
      {action && comp ? (
        <Dialog title={actionTitle} onClose={() => setAction(null)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void submitAction(); }}>
            <p className="break-words text-sm">
              <span className="font-semibold" dir="auto">{comp.memberName}</span> · <span dir="auto">{skillName.get(comp.skillId) ?? comp.skillName}</span>
            </p>
            {action === 'approve' ? (
              <>
                <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                  <Field label={t.wf_comp_verifyLevel}>
                    <Select value={decisionLevel} onChange={(e) => setDecisionLevel(e.target.value)}>
                      {levelOptions.map((l) => <option key={l} value={l}>{t.wf_level.replace('{number}', String(l))}</option>)}
                    </Select>
                  </Field>
                  <Field label={t.wf_comp_effectiveFrom}>
                    <TextInput type="datetime-local" value={effectiveFrom} onChange={(e) => setEffectiveFrom(e.target.value)} />
                  </Field>
                  <Field label={t.wf_comp_expiresAt}>
                    <TextInput type="datetime-local" value={expiresAt} onChange={(e) => setExpiresAt(e.target.value)} />
                  </Field>
                  <Field label={t.wf_comp_nextAssessment}>
                    <TextInput type="datetime-local" value={nextDue} onChange={(e) => setNextDue(e.target.value)} />
                  </Field>
                </div>
                <Field label={t.wf_comp_restrictions}>
                  <TextInput value={restrictions} maxLength={500} onChange={(e) => setRestrictions(e.target.value)} />
                </Field>
                <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                  <input type="checkbox" className="h-4 w-4" checked={conditional}
                    onChange={(e) => setConditional(e.target.checked)} />
                  {t.wf_comp_conditional}
                </label>
              </>
            ) : null}
            {action === 'reassess' ? (
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.wf_comp_scheduledFor}>
                  <TextInput type="datetime-local" value={reassessWhen} onChange={(e) => setReassessWhen(e.target.value)} />
                </Field>
                <Field label={t.wf_comp_assessor}>
                  <Select value={reassessAssessor} onChange={(e) => setReassessAssessor(e.target.value)}>
                    <option value="">{t.wf_none}</option>
                    {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                  </Select>
                </Field>
              </div>
            ) : null}
            {action === 'status' ? (
              <Field label={t.wf_comp_statusSelect}>
                <Select value={statusTarget} onChange={(e) => setStatusTarget(e.target.value)}>
                  {STATUS_TARGETS.map((s) => <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>)}
                </Select>
              </Field>
            ) : null}
            <Field label={action === 'reject' ? t.wf_reason : t.wf_comp_decisionNote}>
              <TextArea value={note} maxLength={1000} required onChange={(e) => setNote(e.target.value)} />
            </Field>
            {actionTouched && action !== 'submit' && note.trim().length < 3 ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {actionError ? <WfError error={actionError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setAction(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={actionBusy}>{actionBusy ? t.wf_saving : t.wf_apply}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {/* Schedule assessment dialog */}
      {assessOpen ? (
        <Dialog title={t.wf_assess_newTitle} onClose={() => setAssessOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveAssessment(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_assess_member}>
                <Select value={asMember} required onChange={(e) => setAsMember(e.target.value)}>
                  <option value="">{t.wf_choose}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_assess_skill}>
                <Select value={asSkill} required onChange={(e) => setAsSkill(e.target.value)}>
                  <option value="">{t.wf_choose}</option>
                  {skills.map((s) => <option key={s.skillId} value={s.skillId}>{s.name}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_assess_method}>
                <Select value={asMethod} onChange={(e) => setAsMethod(e.target.value)}>
                  {METHODS.map((m) => <option key={m} value={m}>{methodLabel(dict, m)}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_assess_assessor}>
                <Select value={asAssessor} required onChange={(e) => setAsAssessor(e.target.value)}>
                  <option value="">{t.wf_choose}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_assess_scheduled}>
                <TextInput type="datetime-local" value={asWhen} onChange={(e) => setAsWhen(e.target.value)} />
              </Field>
              <Field label={t.wf_assess_level}>
                <TextInput type="number" min={1} max={maxLevel} value={asLevel}
                  onChange={(e) => setAsLevel(e.target.value)} />
              </Field>
            </div>
            <Field label={t.wf_assess_criteria}>
              <TextArea value={asCriteria} maxLength={2000} onChange={(e) => setAsCriteria(e.target.value)} />
            </Field>
            <Field label={t.wf_assess_evidenceNote}>
              <TextInput value={asNote} maxLength={500} onChange={(e) => setAsNote(e.target.value)} />
            </Field>
            {asTouched && (!asMember || !asSkill || !asAssessor) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {asError ? <WfError error={asError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setAssessOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={asBusy}>{asBusy ? t.wf_saving : t.wf_create}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {/* Complete assessment dialog */}
      {completeTarget ? (
        <Dialog title={t.wf_assess_completeTitle} onClose={() => setCompleteTarget(null)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveComplete(); }}>
            <p className="break-words text-sm">
              <span className="font-semibold" dir="auto">{completeTarget.memberName}</span> · <span dir="auto">{completeTarget.skillName}</span>
            </p>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_assess_result}>
                <Select value={cmpResult} onChange={(e) => setCmpResult(e.target.value)}>
                  <option value="Pass">{t.wf_st_Pass}</option>
                  <option value="Fail">{t.wf_assess_fail}</option>
                  <option value="Incomplete">{t.wf_assess_incomplete}</option>
                </Select>
              </Field>
              <Field label={t.wf_assess_level}>
                <Select value={cmpLevel} disabled={cmpResult !== 'Pass'} onChange={(e) => setCmpLevel(e.target.value)}>
                  <option value="">{t.wf_none}</option>
                  {levelOptions.map((l) => <option key={l} value={l}>{t.wf_level.replace('{number}', String(l))}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_comp_effectiveFrom}>
                <TextInput type="datetime-local" value={cmpFrom} onChange={(e) => setCmpFrom(e.target.value)} />
              </Field>
              <Field label={t.wf_comp_expiresAt}>
                <TextInput type="datetime-local" value={cmpExpires} onChange={(e) => setCmpExpires(e.target.value)} />
              </Field>
              <Field label={t.wf_comp_nextAssessment}>
                <TextInput type="datetime-local" value={cmpNext} onChange={(e) => setCmpNext(e.target.value)} />
              </Field>
              <Field label={t.wf_comp_restrictions}>
                <TextInput value={cmpRestrictions} maxLength={500} onChange={(e) => setCmpRestrictions(e.target.value)} />
              </Field>
            </div>
            <Field label={t.wf_assess_comments}>
              <TextArea value={cmpComments} maxLength={2000} onChange={(e) => setCmpComments(e.target.value)} />
            </Field>
            <Field label={t.wf_comp_decisionNote}>
              <TextArea value={cmpNote} maxLength={1000} required onChange={(e) => setCmpNote(e.target.value)} />
            </Field>
            {cmpTouched && (cmpNote.trim().length < 3 || (cmpResult === 'Pass' && !cmpLevel)) ? (
              <FieldError>{t.wf_invalidForm}</FieldError>
            ) : null}
            {cmpError ? <WfError error={cmpError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setCompleteTarget(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={cmpBusy}>{cmpBusy ? t.wf_saving : t.wf_apply}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}
    </div>
  );
}
