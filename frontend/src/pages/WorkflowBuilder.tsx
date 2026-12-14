// Workflow Builder: edit a draft stage/transition graph. A published version is
// immutable; editing clones it into a new draft. Saving writes the edited
// stages and transitions back to the draft via PATCH.

import { useEffect, useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router';
import { api } from '../api/client';
import { useLang } from '../i18n/lang';
import { Page, Section, Pill, Button, SecondaryButton, Dialog, Empty, ErrorBox, Skeleton, Field, TextInput, Select, useMutation } from '../components/ui';
import { useApi } from '../components/useApi';

type StageType = 'Start' | 'Task' | 'Approval' | 'Condition' | 'Parallel' | 'Notification' | 'Delay' | 'End';
type AssignmentMode = 'Manual' | 'Auto' | 'Group';

interface WorkflowStageView {
  stageId: string;
  stageKey: string;
  name: string;
  description: string | null;
  stageType: string;
  sortOrder: number;
  positionX: number;
  positionY: number;
  assignmentMode: string;
  assigneeMembershipId: string | null;
  assigneeMembershipName: string | null;
  assigneeRoleId: string | null;
  assigneeRoleName: string | null;
  assigneeOrgUnitId: string | null;
  assigneeOrgUnitName: string | null;
  dueHours: number | null;
  priority: string;
  allowReturn: boolean;
  formFields: { key: string; label: string; type: string; required: boolean; options: string[] }[];
  checklist: { key: string; label: string; required: boolean }[];
}

interface WorkflowTransitionView {
  transitionId: string;
  fromStageId: string;
  toStageId: string;
  label: string | null;
  outcome: string;
  conditions: { field: string; operator: string; value: string | null }[];
  sortOrder: number;
}

interface WorkflowVersionView {
  versionId: string;
  versionNumber: number;
  status: string;
  changeSummary: string | null;
  createdAtUtc: string;
  publishedAtUtc: string | null;
}

interface WorkflowDefinitionView {
  workflowDefinitionId: string;
  name: string;
  description: string | null;
  category: string;
  isActive: boolean;
  publishedVersionId: string | null;
  publishedVersionNumber: number | null;
  draftVersionId: string | null;
  draftVersionNumber: number | null;
  versionCount: number;
  updatedAtUtc: string;
}

interface WorkflowDefinitionDetail {
  definition: WorkflowDefinitionView;
  draft: WorkflowVersionView | null;
  versions: WorkflowVersionView[];
  stages: WorkflowStageView[];
  transitions: WorkflowTransitionView[];
  validationErrors: string[];
}

const STAGE_TYPES: { value: StageType; labelKey: 'wbTypeStart' | 'wbTypeTask' | 'wbTypeApproval' | 'wbTypeCondition' | 'wbTypeParallel' | 'wbTypeNotification' | 'wbTypeDelay' | 'wbTypeEnd' }[] = [
  { value: 'Start', labelKey: 'wbTypeStart' },
  { value: 'Task', labelKey: 'wbTypeTask' },
  { value: 'Approval', labelKey: 'wbTypeApproval' },
  { value: 'Condition', labelKey: 'wbTypeCondition' },
  { value: 'Parallel', labelKey: 'wbTypeParallel' },
  { value: 'Notification', labelKey: 'wbTypeNotification' },
  { value: 'Delay', labelKey: 'wbTypeDelay' },
  { value: 'End', labelKey: 'wbTypeEnd' },
];

const ASSIGNMENTS: { value: AssignmentMode; labelKey: 'wbManual' | 'wbAuto' | 'wbGroup' }[] = [
  { value: 'Manual', labelKey: 'wbManual' },
  { value: 'Auto', labelKey: 'wbAuto' },
  { value: 'Group', labelKey: 'wbGroup' },
];

function stageTypeLabel(stageType: string, t: Record<string, string>): string {
  const found = STAGE_TYPES.find((s) => s.value === stageType);
  return found ? t[found.labelKey] : stageType;
}

function outcomeLabel(outcome: string, t: Record<string, string>): string {
  switch (outcome) {
    case 'Complete': return t.wbOutComplete;
    case 'Approve': return t.wbOutApprove;
    case 'Reject': return t.wbOutReject;
    case 'Condition': return t.wbOutCondition;
    default: return outcome;
  }
}

interface EditableStage {
  stageId: string | null;
  stageKey: string;
  name: string;
  description: string;
  stageType: StageType;
  sortOrder: number;
  assignmentMode: AssignmentMode;
  dueHours: string;
  allowReturn: boolean;
}

function toEditable(s: WorkflowStageView): EditableStage {
  return {
    stageId: s.stageId,
    stageKey: s.stageKey,
    name: s.name,
    description: s.description ?? '',
    stageType: (STAGE_TYPES.some((x) => x.value === s.stageType) ? s.stageType : 'Task') as StageType,
    sortOrder: s.sortOrder,
    assignmentMode: (ASSIGNMENTS.some((x) => x.value === s.assignmentMode) ? s.assignmentMode : 'Manual') as AssignmentMode,
    dueHours: s.dueHours == null ? '' : String(s.dueHours),
    allowReturn: s.allowReturn,
  };
}

function blankStage(order: number): EditableStage {
  return {
    stageId: null,
    stageKey: `stage-${order + 1}`,
    name: '',
    description: '',
    stageType: 'Task',
    sortOrder: order,
    assignmentMode: 'Manual',
    dueHours: '',
    allowReturn: false,
  };
}

export function WorkflowBuilderPage() {
  const { t } = useLang();
  const { orgId, definitionId } = useParams<{ orgId: string; definitionId: string }>();
  const base = `/org/${orgId}`;

  const detail = useApi<WorkflowDefinitionDetail>(orgId && definitionId ? `/orgs/${orgId}/workflow-definitions/${definitionId}` : null);
  const { run: runSave, busy: busySave, error: saveError } = useMutation();
  const { run: runPublish, busy: busyPublish, error: publishError } = useMutation();

  const [editOpen, setEditOpen] = useState(false);
  const [editStage, setEditStage] = useState<EditableStage | null>(null);

  useEffect(() => {
    if (!editOpen) setEditStage(null);
  }, [editOpen]);

  function openAdd() {
    const count = detail.data?.stages.length ?? 0;
    setEditStage(blankStage(count));
    setEditOpen(true);
  }

  function openEdit(stage: WorkflowStageView) {
    setEditStage(toEditable(stage));
    setEditOpen(true);
  }

  async function saveGraph(event: FormEvent) {
    event.preventDefault();
    if (!editStage || !editStage.name.trim()) return;
    const ok = await runSave(async () => {
      // Build the full graph payload: all untouched stages verbatim, the
      // edited (or new) stage with dialog values applied.
      const stagesPayload = (detail.data?.stages ?? []).map((s) => {
        if (editStage.stageId && s.stageId !== editStage.stageId) return stagePayloadOf(s);
        if (!editStage.stageId) return stagePayloadOf(s);
        return {
          stageKey: s.stageKey,
          name: editStage.name.trim(),
          stageType: editStage.stageType,
          sortOrder: s.sortOrder,
          description: editStage.description.trim() || null,
          positionX: s.positionX,
          positionY: s.positionY,
          assignmentMode: editStage.assignmentMode,
          assigneeMembershipId: s.assigneeMembershipId,
          assigneeRoleId: s.assigneeRoleId,
          assigneeOrgUnitId: s.assigneeOrgUnitId,
          dueHours: editStage.dueHours.trim() === '' ? null : Number(editStage.dueHours),
          priority: s.priority,
          allowReturn: editStage.allowReturn,
          formFields: s.formFields,
          checklist: s.checklist,
        };
      });
      if (!editStage.stageId) {
        stagesPayload.push({
          stageKey: editStage.stageKey.trim() || `stage-${stagesPayload.length + 1}`,
          name: editStage.name.trim(),
          stageType: editStage.stageType,
          sortOrder: Math.max(-1, ...stagesPayload.map((s) => s.sortOrder)) + 1,
          description: editStage.description.trim() || null,
          positionX: 120 + stagesPayload.length * 40,
          positionY: 120,
          assignmentMode: editStage.assignmentMode,
          assigneeMembershipId: null,
          assigneeRoleId: null,
          assigneeOrgUnitId: null,
          dueHours: editStage.dueHours.trim() === '' ? null : Number(editStage.dueHours),
          priority: 'Normal',
          allowReturn: editStage.allowReturn,
          formFields: [],
          checklist: [],
        });
      }
      await api(`/orgs/${orgId}/workflow-definitions/${definitionId}/draft`, {
        method: 'PATCH',
        body: JSON.stringify({
          changeSummary: t.wbDraftSummary,
          stages: stagesPayload,
          transitions: (detail.data?.transitions ?? []).map((tr) => {
            const from = (detail.data?.stages ?? []).find((s) => s.stageId === tr.fromStageId);
            const to = (detail.data?.stages ?? []).find((s) => s.stageId === tr.toStageId);
            return {
              fromStageKey: from?.stageKey ?? '',
              toStageKey: to?.stageKey ?? '',
              outcome: tr.outcome,
              label: tr.label || null,
              conditions: tr.conditions,
              sortOrder: tr.sortOrder,
            };
          }),
        }),
      });
      detail.refresh();
    });
    if (ok) setEditOpen(false);
  }

  function stagePayloadOf(s: WorkflowStageView) {
    return {
      stageKey: s.stageKey,
      name: s.name,
      stageType: s.stageType,
      sortOrder: s.sortOrder,
      description: s.description || null,
      positionX: s.positionX,
      positionY: s.positionY,
      assignmentMode: s.assignmentMode,
      assigneeMembershipId: s.assigneeMembershipId,
      assigneeRoleId: s.assigneeRoleId,
      assigneeOrgUnitId: s.assigneeOrgUnitId,
      dueHours: s.dueHours ?? null,
      priority: s.priority,
      allowReturn: s.allowReturn,
      formFields: s.formFields,
      checklist: s.checklist,
    };
  }

  async function publish() {
    await runPublish(async () => {
      await api(`/orgs/${orgId}/workflow-definitions/${definitionId}/publish`, { method: 'POST' });
      detail.refresh();
    });
  }

  const draft = detail.data?.draft;
  const stages = detail.data?.stages ?? [];
  const transitions = detail.data?.transitions ?? [];
  const errors = detail.data?.validationErrors ?? [];
  const stageById = new Map(stages.map((s) => [s.stageId, s]));

  if (detail.loading && !detail.data) return <Skeleton lines={4} />;
  if (detail.error && !detail.data) return <ErrorBox error={detail.error} onRetry={() => detail.refresh()} />;

  return (
    <Page title={`${t.wfBuilder} · ${detail.data?.definition.name ?? ''}`} eyebrow={t.wfeTitle}
      description={t.wfListDesc}>
      {saveError ? <div className="mb-3"><ErrorBox error={saveError} onRetry={() => detail.refresh()} /></div> : null}
      {publishError ? <div className="mb-3"><ErrorBox error={publishError} onRetry={() => detail.refresh()} /></div> : null}
      {errors.length > 0 && (
        <ErrorBox error={errors.join(' · ')} onRetry={() => detail.refresh()} />
      )}
      <Section title={t.wfDefinitions} hint={t.wbTransitionsHint}>
        <div className="space-y-2">
          {stages.length === 0 ? <Empty>{t.wbNoStages}</Empty> : (
            <div className="divide-y divide-[var(--border)]">
              {stages.map((s) => (
                <div key={s.stageId} className="px-3 py-2.5 flex items-center justify-between">
                  <div className="flex items-center gap-2 flex-1 min-w-0">
                    <Pill tone={s.stageType === 'Start' ? 'craft' : s.stageType === 'End' ? 'mute' : 'info'}>{stageTypeLabel(s.stageType, t)}</Pill>
                    <span className="font-medium truncate">{s.name}</span>
                    {s.allowReturn && <span className="text-[var(--warn)] text-[0.75rem] shrink-0">{t.wbReturnAllowed}</span>}
                  </div>
                  <div className="flex items-center gap-1 shrink-0">
                    <SecondaryButton onClick={() => openEdit(s)}>{t.comOpen}</SecondaryButton>
                  </div>
                </div>
              ))}
            </div>
          )}
          <div className="mt-3 flex items-center gap-2">
            <Button onClick={openAdd}>{t.wbAddStage}</Button>
          </div>
        </div>
      </Section>

      <Section title={t.wbTransitionsTitle} hint={t.wbTransitionsHint}>
        <div className="divide-y divide-[var(--border)]">
          {transitions.length === 0 ? <Empty>{t.wbNoTransitions}</Empty> : (
            <div className="space-y-1">
              {transitions.map((tr) => {
                const from = stageById.get(tr.fromStageId);
                const to = stageById.get(tr.toStageId);
                return (
                  <div key={tr.transitionId} className="px-3 py-2 text-sm">
                    <div className="truncate" dir="auto">{from?.name ?? '?'} → {to?.name ?? '?'}</div>
                    <div className="text-xs st-mute">{outcomeLabel(tr.outcome, t)}{tr.label ? ` · ${tr.label}` : ''}</div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </Section>

      <div className="mt-5 flex flex-wrap items-center justify-between gap-2">
        <div>
          {draft && draft.status === 'Draft' && (
            <Button onClick={publish} disabled={busyPublish || errors.length > 0}>{errors.length > 0 ? t.wbValidationErrors : t.wfPublish}</Button>
          )}
        </div>
        <Link
          to={`${base}/workflows`}
          className="inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-1.5 text-sm font-medium text-[var(--ink)] shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] hover:text-[var(--accent-ink)]"
        >
          {t.navBack}
        </Link>
      </div>

      {editOpen && editStage && (
        <Dialog title={editStage.stageId ? t.wbEditStage : t.wbAddStage} onClose={() => setEditOpen(false)}>
          <form onSubmit={saveGraph} className="space-y-3">
            <Field label={t.wfName}>
              <TextInput value={editStage.name} onChange={(e) => setEditStage({ ...editStage, name: e.target.value })} required autoFocus />
            </Field>
            <Field label={t.wbStageType}>
              <Select value={editStage.stageType} onChange={(e) => setEditStage({ ...editStage, stageType: e.target.value as StageType })}>
                {STAGE_TYPES.map((st) => (<option key={st.value} value={st.value}>{t[st.labelKey]}</option>))}
              </Select>
            </Field>
            <Field label={t.wbAssignMode}>
              <Select value={editStage.assignmentMode} onChange={(e) => setEditStage({ ...editStage, assignmentMode: e.target.value as AssignmentMode })}>
                {ASSIGNMENTS.map((a) => (<option key={a.value} value={a.value}>{t[a.labelKey]}</option>))}
              </Select>
            </Field>
            <Field label={t.wbDueHours}>
              <TextInput type="number" min={0} value={editStage.dueHours} onChange={(e) => setEditStage({ ...editStage, dueHours: e.target.value })} dir="ltr" className="tnum" />
            </Field>
            <label className="flex items-center gap-2 text-sm">
              <input type="checkbox" checked={editStage.allowReturn} onChange={(e) => setEditStage({ ...editStage, allowReturn: e.target.checked })} className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
              <span>{t.wfReturn}</span>
            </label>
            <div className="mt-4 flex items-center justify-end gap-2">
              <SecondaryButton onClick={() => setEditOpen(false)} type="button">{t.cancel}</SecondaryButton>
              <Button type="submit" disabled={busySave || !editStage.name.trim()}>{t.save}</Button>
            </div>
          </form>
        </Dialog>
      )}
    </Page>
  );
}
