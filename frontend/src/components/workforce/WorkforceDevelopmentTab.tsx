// Module 06: individual skill development plans, milestones and evidence.
// Completion never verifies qualification automatically; the server reminder
// is shown on every plan.

import { useState } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatDateOnly } from '../../i18n/format';
import type {
  DevelopmentMilestoneView, DevelopmentPlanView, SkillCatalogItemView,
} from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, SubHeading, WfError } from './workforceBits';
import {
  buildDevelopmentPayload, dateOnlyOrNull, validateDevelopmentDraft, type DevelopmentDraft,
} from './workforceUi';

const PLAN_STATUSES = ['Draft', 'Planned', 'InProgress', 'OnHold', 'AwaitingAssessment', 'Completed', 'Cancelled'];
const MILESTONE_STATUSES = ['Pending', 'InProgress', 'Completed'];

interface Props {
  orgId: string;
  canManage: boolean;
  skills: SkillCatalogItemView[];
  members: { membershipId: string; displayName: string }[];
  onSharedChanged: () => void;
}

export function WorkforceDevelopmentTab({ orgId, canManage, skills, members, onSharedChanged }: Props) {
  const { t, lang } = useLang();
  const base = `/orgs/${orgId}/workforce`;
  const plans = useApi<DevelopmentPlanView[]>(`${base}/development-plans`);
  const [notice, setNotice] = useState('');
  const list = plans.data ?? [];

  function refresh() { plans.refresh(); onSharedChanged(); }

  // ---- create plan ----
  const [newOpen, setNewOpen] = useState(false);
  const [draft, setDraft] = useState<DevelopmentDraft>({
    membershipId: '', targetSkillId: '', targetLevelOrdinal: '2', objective: '',
    mentorMembershipId: '', targetCompletionDate: '', assessmentRequired: true,
  });
  const [newBusy, setNewBusy] = useState(false);
  const [newError, setNewError] = useState<unknown>(null);
  const [newTouched, setNewTouched] = useState(false);
  function openNew() {
    setDraft({
      membershipId: members[0]?.membershipId ?? '', targetSkillId: skills[0]?.skillId ?? '',
      targetLevelOrdinal: '2', objective: '', mentorMembershipId: members[0]?.membershipId ?? '',
      targetCompletionDate: '', assessmentRequired: true,
    });
    setNewTouched(false); setNewError(null); setNewOpen(true);
  }
  async function saveNew() {
    setNewTouched(true); setNewError(null);
    if (!validateDevelopmentDraft(draft)) return;
    setNewBusy(true);
    try {
      await api(`${base}/development-plans`, { method: 'POST', body: JSON.stringify(buildDevelopmentPayload(draft)) });
      setNewOpen(false); setNotice(t.wf_saved); refresh();
    } catch (e) { setNewError(e); } finally { setNewBusy(false); }
  }

  // ---- add milestone ----
  const [msPlan, setMsPlan] = useState<DevelopmentPlanView | null>(null);
  const [msTitle, setMsTitle] = useState('');
  const [msDue, setMsDue] = useState('');
  const [msBusy, setMsBusy] = useState(false);
  const [msError, setMsError] = useState<unknown>(null);
  const [msTouched, setMsTouched] = useState(false);
  function openAddMilestone(plan: DevelopmentPlanView) {
    setMsPlan(plan); setMsTitle(''); setMsDue(''); setMsError(null); setMsTouched(false);
  }
  async function saveMilestone() {
    if (!msPlan) return;
    setMsTouched(true); setMsError(null);
    if (msTitle.trim().length < 2) return;
    setMsBusy(true);
    try {
      await api(`${base}/development-plans/${msPlan.planId}/milestones`, {
        method: 'POST', body: JSON.stringify({ title: msTitle.trim(), dueDate: dateOnlyOrNull(msDue) }),
      });
      setMsPlan(null); setNotice(t.wf_saved); refresh();
    } catch (e) { setMsError(e); } finally { setMsBusy(false); }
  }

  // ---- update milestone ----
  const [msTarget, setMsTarget] = useState<DevelopmentMilestoneView | null>(null);
  const [msStatus, setMsStatus] = useState('Completed');
  const [msEvidence, setMsEvidence] = useState('');
  const [msUpdateBusy, setMsUpdateBusy] = useState(false);
  const [msUpdateError, setMsUpdateError] = useState<unknown>(null);
  function openUpdateMilestone(m: DevelopmentMilestoneView) {
    setMsTarget(m); setMsStatus('Completed'); setMsEvidence(m.evidenceNote ?? ''); setMsUpdateError(null);
  }
  async function saveMilestoneUpdate() {
    if (!msTarget) return;
    setMsUpdateBusy(true); setMsUpdateError(null);
    try {
      await api(`${base}/development-plans/milestones/${msTarget.milestoneId}`, {
        method: 'PUT',
        body: JSON.stringify({
          title: msTarget.title, dueDate: msTarget.dueDate ?? null, status: msStatus,
          evidenceNote: msEvidence.trim() || null, evidenceDocumentId: msTarget.evidenceDocumentId ?? null,
          expectedRowVersion: msTarget.rowVersion,
        }),
      });
      setMsTarget(null); setNotice(t.wf_saved); refresh();
    } catch (e) { setMsUpdateError(e); } finally { setMsUpdateBusy(false); }
  }

  // ---- update plan status ----
  const [planTarget, setPlanTarget] = useState<DevelopmentPlanView | null>(null);
  const [planStatus, setPlanStatus] = useState('InProgress');
  const [planNote, setPlanNote] = useState('');
  const [planReview, setPlanReview] = useState('');
  const [planBusy, setPlanBusy] = useState(false);
  const [planError, setPlanError] = useState<unknown>(null);
  const [planTouched, setPlanTouched] = useState(false);
  function openUpdatePlan(plan: DevelopmentPlanView) {
    setPlanTarget(plan); setPlanStatus('InProgress'); setPlanNote(''); setPlanReview(plan.reviewNotes ?? '');
    setPlanError(null); setPlanTouched(false);
  }
  async function savePlanUpdate() {
    if (!planTarget) return;
    setPlanTouched(true); setPlanError(null);
    if (planNote.trim().length < 3) return;
    setPlanBusy(true);
    try {
      await api(`${base}/development-plans/${planTarget.planId}`, {
        method: 'PUT',
        body: JSON.stringify({
          objective: planTarget.objective, targetLevelOrdinal: planTarget.targetLevelOrdinal,
          mentorMembershipId: planTarget.mentorMembershipId ?? null,
          supervisorMembershipId: planTarget.supervisorMembershipId ?? null,
          targetCompletionDate: planTarget.targetCompletionDate ?? null,
          status: planStatus, assessmentRequired: planTarget.assessmentRequired,
          reviewNotes: planReview.trim() || null, note: planNote.trim(),
          expectedRowVersion: planTarget.rowVersion,
        }),
      });
      setPlanTarget(null); setNotice(t.wf_saved); refresh();
    } catch (e) { setPlanError(e); } finally { setPlanBusy(false); }
  }

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>
      <Section
        title={t.wf_dev_title}
        hint={t.wf_dev_hint}
        action={(
          <div className="flex flex-wrap items-center gap-2">
            <SecondaryButton type="button" onClick={refresh}><RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}</SecondaryButton>
            {canManage ? (
              <Button type="button" onClick={openNew}><Plus size={14} aria-hidden="true" />{t.wf_dev_new}</Button>
            ) : null}
          </div>
        )}
      >
        {plans.loading && !plans.data ? <Skeleton lines={4} /> : null}
        {plans.error ? <ErrorBox error={plans.error} onRetry={plans.refresh} /> : null}
        {plans.data && list.length === 0 ? <Empty>{t.wf_dev_empty}</Empty> : null}
        {list.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-3">
            {list.map((plan) => {
              const done = plan.milestones.filter((m) => m.status === 'Completed').length;
              return (
                <li key={plan.planId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                  <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                      <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="break-words text-sm font-bold" dir="auto">{plan.memberName}</span>
                        <span aria-hidden="true">·</span>
                        <span className="break-words text-sm font-semibold" dir="auto">{plan.targetSkillName}</span>
                        <StatusPill code={plan.status} />
                        <Pill tone="info">{t.wf_dev_targetLevel}: {t.wf_level.replace('{number}', String(plan.targetLevelOrdinal))}</Pill>
                        {plan.assessmentRequired ? <Pill tone="warn">{t.wf_dev_assessmentRequired}</Pill> : null}
                      </div>
                      <p className="mt-1 break-words text-sm" dir="auto">{plan.objective}</p>
                      <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                        {plan.mentorName ? <span>{t.wf_dev_mentor}: {plan.mentorName}</span> : null}
                        {plan.targetCompletionDate ? (
                          <span className="tnum">{t.wf_dev_targetDate}: {formatDateOnly(plan.targetCompletionDate, lang)}</span>
                        ) : null}
                        <span>{t.wf_dev_progress.replace('{done}', String(done)).replace('{total}', String(plan.milestones.length))}</span>
                      </div>
                      {plan.qualificationNote ? (
                        <p className="mt-1 break-words text-xs st-mute" dir="auto">{t.wf_dev_qualNote}: {plan.qualificationNote}</p>
                      ) : null}
                    </div>
                    {canManage ? (
                      <div className="flex flex-wrap items-center gap-2">
                        <SecondaryButton type="button" onClick={() => openAddMilestone(plan)}>{t.wf_dev_addMilestone}</SecondaryButton>
                        <SecondaryButton type="button" onClick={() => openUpdatePlan(plan)}>{t.wf_dev_updatePlan}</SecondaryButton>
                      </div>
                    ) : null}
                  </div>
                  <div className="mt-2 min-w-0">
                    <SubHeading>{t.wf_dev_milestones}</SubHeading>
                    {plan.milestones.length === 0 ? (
                      <p className="text-xs st-mute">{t.wf_dev_noMilestones}</p>
                    ) : (
                      <ul className="flex min-w-0 flex-col gap-1.5">
                        {plan.milestones.map((m) => (
                          <li key={m.milestoneId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-2">
                            <div className="min-w-0">
                              <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                                <span className="break-words text-sm font-semibold" dir="auto">{m.title}</span>
                                <StatusPill code={m.status} />
                                {m.isOverdue ? <Pill tone="err">{t.wf_dev_overdue}</Pill> : null}
                              </div>
                              <div className="mt-0.5 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                                {m.dueDate ? <span className="tnum">{t.wf_dev_milestoneDue}: {formatDateOnly(m.dueDate, lang)}</span> : null}
                                {m.completedAtUtc ? <span className="tnum">{t.wf_st_Completed}</span> : null}
                              </div>
                              {m.evidenceNote ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{m.evidenceNote}</p> : null}
                            </div>
                            {canManage ? (
                              <SecondaryButton type="button" onClick={() => openUpdateMilestone(m)}>{t.wf_dev_updateMilestone}</SecondaryButton>
                            ) : null}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>
        ) : null}
      </Section>

      {newOpen ? (
        <Dialog title={t.wf_dev_newTitle} onClose={() => setNewOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveNew(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_dev_member}>
                <Select value={draft.membershipId} required onChange={(e) => setDraft({ ...draft, membershipId: e.target.value })}>
                  <option value="">{t.wf_choose}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_dev_skill}>
                <Select value={draft.targetSkillId} required onChange={(e) => setDraft({ ...draft, targetSkillId: e.target.value })}>
                  <option value="">{t.wf_choose}</option>
                  {skills.map((s) => <option key={s.skillId} value={s.skillId}>{s.name}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_dev_targetLevel}>
                <Select value={draft.targetLevelOrdinal} onChange={(e) => setDraft({ ...draft, targetLevelOrdinal: e.target.value })}>
                  {Array.from({ length: 10 }, (_, i) => i + 1).map((l) => (
                    <option key={l} value={l}>{t.wf_level.replace('{number}', String(l))}</option>
                  ))}
                </Select>
              </Field>
              <Field label={t.wf_dev_mentor}>
                <Select value={draft.mentorMembershipId} onChange={(e) => setDraft({ ...draft, mentorMembershipId: e.target.value })}>
                  <option value="">{t.wf_none}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_dev_targetDate}>
                <TextInput type="date" value={draft.targetCompletionDate}
                  onChange={(e) => setDraft({ ...draft, targetCompletionDate: e.target.value })} />
              </Field>
              <label className="inline-flex min-h-[44px] items-center gap-2 self-end text-sm">
                <input type="checkbox" className="h-4 w-4" checked={draft.assessmentRequired}
                  onChange={(e) => setDraft({ ...draft, assessmentRequired: e.target.checked })} />
                {t.wf_dev_assessmentRequired}
              </label>
            </div>
            <Field label={t.wf_dev_objective}>
              <TextArea value={draft.objective} maxLength={2000} required
                onChange={(e) => setDraft({ ...draft, objective: e.target.value })} />
            </Field>
            {newTouched && !validateDevelopmentDraft(draft) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {newError ? <WfError error={newError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setNewOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={newBusy}>{newBusy ? t.wf_saving : t.wf_create}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {msPlan ? (
        <Dialog title={t.wf_dev_addMilestone} onClose={() => setMsPlan(null)}>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveMilestone(); }}>
            <Field label={t.wf_dev_milestoneTitle}>
              <TextInput value={msTitle} maxLength={200} required onChange={(e) => setMsTitle(e.target.value)} />
            </Field>
            <Field label={t.wf_dev_milestoneDue}>
              <TextInput type="date" value={msDue} onChange={(e) => setMsDue(e.target.value)} />
            </Field>
            {msTouched && msTitle.trim().length < 2 ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {msError ? <WfError error={msError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setMsPlan(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={msBusy}>{msBusy ? t.wf_saving : t.wf_add}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {msTarget ? (
        <Dialog title={t.wf_dev_updateMilestone} onClose={() => setMsTarget(null)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveMilestoneUpdate(); }}>
            <p className="break-words text-sm font-semibold" dir="auto">{msTarget.title}</p>
            <Field label={t.wf_dev_milestoneStatus}>
              <Select value={msStatus} onChange={(e) => setMsStatus(e.target.value)}>
                {MILESTONE_STATUSES.map((s) => <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>)}
              </Select>
            </Field>
            <Field label={t.wf_dev_evidenceNote}>
              <TextArea value={msEvidence} maxLength={2000} onChange={(e) => setMsEvidence(e.target.value)} />
            </Field>
            {msUpdateError ? <WfError error={msUpdateError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setMsTarget(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={msUpdateBusy}>{msUpdateBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {planTarget ? (
        <Dialog title={t.wf_dev_updatePlanTitle} onClose={() => setPlanTarget(null)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void savePlanUpdate(); }}>
            <p className="break-words text-sm font-semibold" dir="auto">{planTarget.memberName} · {planTarget.targetSkillName}</p>
            <Field label={t.wf_dev_status}>
              <Select value={planStatus} onChange={(e) => setPlanStatus(e.target.value)}>
                {PLAN_STATUSES.map((s) => <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>)}
              </Select>
            </Field>
            <Field label={t.wf_dev_reviewNotes}>
              <TextArea value={planReview} maxLength={2000} onChange={(e) => setPlanReview(e.target.value)} />
            </Field>
            <Field label={t.wf_note}>
              <TextArea value={planNote} maxLength={1000} required onChange={(e) => setPlanNote(e.target.value)} />
            </Field>
            {planTouched && planNote.trim().length < 3 ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {planError ? <WfError error={planError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setPlanTarget(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={planBusy}>{planBusy ? t.wf_saving : t.wf_apply}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}
    </div>
  );
}
