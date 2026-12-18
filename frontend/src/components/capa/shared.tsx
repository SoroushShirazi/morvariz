// Module 08: CAPA shared presentation helpers. All decision-making stays on
// the server; this file only maps stable server codes to localized labels,
// tones and reusable accessible form controls.
import type { Dict } from '../../i18n/strings';
import { Pill } from '../ui';

export const SOURCE_TYPES = [
  'QualityPlanInspection', 'QualityPlanNonconformance', 'LegacyNonconformance',
  'EquipmentIncident', 'ProductionTask', 'CaseFeedback', 'InternalReview', 'Management',
] as const;
export const EXTERNAL_SOURCE_TYPES = SOURCE_TYPES.filter((s) => s !== 'Management');
export const PRIORITIES = ['Low', 'Medium', 'High', 'Urgent'] as const;
export const SEVERITIES = ['Low', 'Moderate', 'Major', 'High', 'Critical'] as const;
export const VISIBILITIES = ['Internal', 'Restricted'] as const;
export const RISK_CATEGORIES = ['Low', 'Moderate', 'High', 'Critical'] as const;
export const RISK_METHODS = ['Qualitative', 'RiskMatrix', 'ThreeFactor'] as const;
export const RISK_KINDS = ['Initial', 'AfterContainment', 'Residual', 'Final'] as const;
export const SCOPE_TYPES = [
  'SingleProduct', 'MultipleCases', 'ProductionBatch', 'MaterialBatch', 'WorkCenter',
  'Equipment', 'ProductionRouting', 'TechnicianGroup', 'TimeInterval', 'ProductFamily',
  'RecurringProcess', 'MultipleRecordTypes', 'Other',
] as const;
export const CONTAINMENT_INTEGRATIONS = [
  'QualityHold', 'ProductionPause', 'InventoryQuarantine', 'EquipmentRestriction',
  'DispatchPrevention', 'AdditionalInspection', 'EvidencePreservation', 'Manual',
] as const;
export const ACTION_CATEGORIES = [
  'ProcessModification', 'WorkInstructionRevision', 'RoutingModification',
  'EquipmentConfiguration', 'EquipmentMaintenance', 'MaterialHandling',
  'InspectionRuleUpdate', 'QualificationDevelopment', 'SoftwareWorkflowChange',
  'AccessAdjustment', 'DocumentationChange', 'SupplierAction', 'Other',
] as const;
export const CHANGE_TYPES = [
  'None', 'QualityPlan', 'InspectionTemplate', 'ProductionRouting',
  'WorkforceQualification', 'EquipmentConfiguration', 'Documentation', 'Workflow', 'Other',
] as const;
export const ROOT_CAUSE_CATEGORIES = [
  'Process', 'Equipment', 'Material', 'HumanFactors', 'Design', 'Documentation',
  'System', 'Measurement', 'Environment', 'Other',
] as const;
export const FINDING_CATEGORIES = [
  'Observation', 'Evidence', 'Process', 'System', 'People', 'Material',
  'Equipment', 'Documentation', 'Other',
] as const;
export const EVIDENCE_CATEGORIES = [
  'Direct', 'Supporting', 'Observation', 'Assumption', 'Hypothesis', 'Contradictory', 'Other',
] as const;
export const ACTIVITY_KINDS = [
  'RecordReview', 'InspectionEvidenceReview', 'ProductionHistoryReview', 'MeasurementComparison',
  'EquipmentHistoryReview', 'MaterialBatchReview', 'ProcessComparison', 'QualificationReview',
  'WorkflowAnalysis', 'InterviewAssessment', 'ReproductionTesting', 'Other',
] as const;
export const PARTICIPANT_ROLES = [
  'QualityManager', 'ProductionManager', 'Technician', 'EquipmentSpecialist',
  'InventorySpecialist', 'Supervisor', 'Other',
] as const;
export const REVIEW_FREQUENCIES = ['Daily', 'Weekly', 'Monthly', 'Quarterly', 'EndOfObservation'] as const;
export const EFFECTIVENESS_RESULTS = [
  'Effective', 'PartiallyEffective', 'NotEffective', 'InsufficientEvidence',
  'MonitoringIncomplete', 'RequiresAdditionalReview',
] as const;
export const EFFECTIVENESS_COMPARISONS = [
  'GreaterThanOrEqual', 'LessThanOrEqual', 'GreaterThan', 'LessThan', 'Equals',
] as const;
export const FISHBONE_STATES = [
  'Unvalidated', 'Hypothesis', 'Supported', 'Contradictory', 'Confirmed', 'Rejected',
] as const;
export const FAULT_NODE_TYPES = ['TopEvent', 'Intermediate', 'BasicEvent'] as const;
export const FAULT_GATES = ['None', 'And', 'Or'] as const;
export const CAUSE_EFFECT_KINDS = [
  'Defect', 'ProductionStage', 'ProcessDeviation', 'EquipmentCondition', 'MaterialCondition',
  'HumanFactor', 'DocumentationGap', 'SystemConfiguration', 'ContributingCondition',
] as const;
export const CAUSE_EFFECT_RELATIONSHIPS = ['ContributesTo', 'Explains', 'OccursAt', 'AssociatedWith'] as const;

export function humanize(code: string): string {
  return code
    .replace(/_/g, ' ')
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .trim();
}

export function dyn(t: Dict, key: string): string {
  const value = (t as unknown as Record<string, string>)[key];
  return value && value.length > 0 ? value : humanize(key);
}

export function capaStatusLabel(t: Dict, code: string): string {
  return dyn(t, `capa_status_${code}`);
}

export function actionStatusLabel(t: Dict, code: string): string {
  return dyn(t, `capa_astatus_${code}`);
}

export function riskLabel(t: Dict, code: string): string {
  return dyn(t, `capa_risk_${code}`);
}

export function filterCodeLabel(t: Dict, prefix: string, code: string): string {
  const key = `capa_${prefix}_${code}`;
  const raw = (t as unknown as Record<string, string>)[key];
  return raw && raw.length > 0 ? raw : humanize(code);
}

export type Tone = 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft';

export function toneFor(code: string): Tone {
  if (/^(Closed|Completed|Approved|Verified|Effective|Released|Active|Concluded|Confirmed|ConfirmedRecurrence|ConfirmedSharedRootCause|Published|Passed|ConfirmedRelated)$/i.test(code)) return 'ok';
  if (/^(Rejected|Cancelled|Failed|Failed|Blocked|NotEffective|InsufficientEvidence|Critical|CriticalRisk)$/i.test(code)) return 'err';
  if (/^(Closed)$/i.test(code)) return 'ok';
  if (/^(Reopened|Submitted|UnderReview|UnderInitialReview|Pending|PendingApproval|EffectivenessPending|EffectivenessReview|RootCauseReview|ActionPlanReview|PartiallyEffective|RequiresAdditionalReview|MonitoringIncomplete|Overdue|Escalated|NeedsRevision|Supported|Proposed|Suggested|Inconclusive|Draft|Outcome)/i.test(code)) return 'warn';
  if (/^(InProgress|ActionsInProgress|ContainmentInProgress|ActionPlanning|ActionPlanApproved|ActionsCompleted|EffectivenessMonitoring|RootCauseApproved|ApprovedAt|Active)$/i.test(code)) return 'info';
  return 'mute';
}

export function Badge({ tone, children }: { tone: Tone; children: React.ReactNode }) {
  return <Pill tone={tone}>{children}</Pill>;
}

export function splitLines(value: string): string[] {
  return value.split(/\r?\n/).map((v) => v.trim()).filter(Boolean);
}

export function splitIds(value: string): string[] {
  return value.split(/[\s,]+/).map((v) => v.trim()).filter(Boolean);
}

export function joinLines(values?: readonly string[] | null): string {
  return (values ?? []).join('\n');
}

export function joinIds(values?: readonly string[] | null): string {
  return (values ?? []).join(', ');
}

export function todayDate(offsetDays = 0): string {
  const d = new Date(Date.now() + offsetDays * 86400000);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

export function isoFromDateInput(value: string): string | null {
  return value.trim() ? value.trim() : null;
}

export function dateTimeLocalToIso(value: string): string | null {
  if (!value.trim()) return null;
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? null : d.toISOString();
}

export function toIsoFromDateTimeLocal(value: string): string | null {
  return dateTimeLocalToIso(value);
}

export function memberName(members: { membershipId: string; userName: string }[], id?: string | null): string {
  if (!id) return '—';
  return members.find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);
}

export function errorText(value: unknown): string {
  if (value instanceof Error) return value.message;
  return '';
}

export function CheckField({
  label, checked, onChange, disabled,
}: { label: string; checked: boolean; onChange: (v: boolean) => void; disabled?: boolean }) {
  return (
    <label className="flex min-h-[44px] items-center gap-2 text-sm font-semibold">
      <input type="checkbox" className="h-5 w-5" checked={checked} disabled={disabled}
        onChange={(e) => onChange(e.target.checked)} />
      <span className="break-words">{label}</span>
    </label>
  );
}

export function MemberSelect({
  label, value, onChange, members, placeholder, required, allowEmpty,
}: {
  label: string;
  value: string;
  onChange: (v: string) => void;
  members: { membershipId: string; userName: string }[];
  placeholder?: string;
  required?: boolean;
  allowEmpty?: boolean;
}) {
  return (
    <label className="block">
      <span className="mb-1.5 block text-[0.8125rem] font-semibold">{label}{required ? ' *' : ''}</span>
      <select value={value} onChange={(e) => onChange(e.target.value)} required={required}
        className="min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm text-[var(--ink)]">
        {allowEmpty || !required ? <option value="">{placeholder ?? '—'}</option> : null}
        {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.userName}</option>)}
      </select>
    </label>
  );
}

export function SummaryCard({ label, value, hint }: { label: string; value: React.ReactNode; hint?: React.ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="text-xs break-words st-mute">{label}</div>
      <div className="mt-1 break-words text-sm font-semibold">{value}</div>
      {hint ? <div className="mt-1 break-words text-xs st-faint">{hint}</div> : null}
    </div>
  );
}

export function Pre({ children }: { children: React.ReactNode }) {
  return <pre className="max-h-72 max-w-full overflow-auto rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2 text-xs whitespace-pre-wrap break-words" dir="ltr">{children}</pre>;
}

export function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5 text-sm">
      <div className="text-xs font-semibold st-mute">{label}</div>
      <div className="mt-1 break-words">{children}</div>
    </div>
  );
}
