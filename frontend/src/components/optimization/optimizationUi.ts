// Module 05: pure helpers for the advanced production planning workspace.
// Kept free of React/DOM so layout math, payload validation and payload
// construction are unit-testable and shared across desktop/mobile surfaces.

import type {
  OptimizationAllocationView,
  OptimizationRunView,
  OptimizationWeights,
  PlanningTaskView,
  SimulationRequestView,
} from './optimizationTypes';

export const DEFAULT_WEIGHTS: OptimizationWeights = {
  lateness: 5, maxLateness: 3, completionTime: 2, workloadBalance: 3, disruption: 2,
};

export const OPTIMIZATION_POLICIES = ['DueDateFirst', 'PriorityFirst', 'Balanced'] as const;

export const SCENARIO_TYPES = [
  'AdditionalUrgentCase', 'EquipmentDowntime', 'TechnicianAbsence',
  'DemandIncrease', 'MaterialShortage', 'Custom',
] as const;

export const WORKCELL_CALENDAR_KINDS = ['Organization', 'Workcell', 'Equipment', 'Membership'] as const;

export function runStatusKey(status: string): string {
  return `po_status_${status}`;
}

export function runStatusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' | 'craft' {
  switch (status) {
    case 'Published': return 'ok';
    case 'Approved': return 'info';
    case 'UnderReview': return 'warn';
    case 'Proposed': return 'craft';
    case 'Queued':
    case 'Running': return 'info';
    case 'Rejected':
    case 'Failed': return 'err';
    case 'Cancelled':
    case 'Superseded': return 'mute';
    default: return 'mute';
  }
}

export function severityTone(severity: string): 'err' | 'warn' | 'info' | 'mute' {
  switch (severity.toLowerCase()) {
    case 'high': return 'err';
    case 'medium': return 'warn';
    case 'low': return 'info';
    default: return 'mute';
  }
}

export function insightTitleKey(code: string): string {
  return `po_insight_${code.replaceAll('-', '_')}`;
}

export function scenarioLabelKey(scenarioType: string): string {
  return `po_scenario_${scenarioType}`;
}

export function unscheduledReasonKey(code: string): string {
  return `po_reason_${code.replaceAll('-', '_')}`;
}

export function blockedCodeKey(code: string): string {
  return `po_blocked_${code.replaceAll('-', '_')}`;
}

export function durationSourceKey(source: string): string {
  switch (source) {
    case 'routing-operation': return 'po_source_routing';
    case 'planning-detail': return 'po_source_detail';
    default: return 'po_source_assumption';
  }
}

export function materialReadinessKey(readiness: string): string {
  switch (readiness) {
    case 'ready': return 'po_material_ready';
    case 'shortage': return 'po_material_shortage';
    case 'none': return 'po_material_none';
    default: return 'po_material_unknown';
  }
}

export function simulationChangeKey(changeType: string): string {
  switch (changeType) {
    case 'Delayed': return 'po_change_delayed';
    case 'Earlier': return 'po_change_earlier';
    case 'NoLongerScheduled': return 'po_change_removed';
    case 'NewlyScheduled': return 'po_change_new';
    case 'Scheduled': return 'po_change_scheduled';
    case 'Resized': return 'po_change_resized';
    case 'Reassigned': return 'po_change_reassigned';
    case 'Unscheduled': return 'po_change_unscheduled';
    case 'UnscheduledChanged': return 'po_change_unscheduled_changed';
    default: return 'po_change_changed';
  }
}

export function formatMinutes(minutes: number, minUnit: string): string {
  const value = Math.max(0, Math.round(minutes));
  if (value < 60) return `${value} ${minUnit}`;
  const hours = Math.floor(value / 60);
  const rest = value % 60;
  return rest === 0 ? `${hours}h` : `${hours}h ${rest} ${minUnit}`;
}

export function signedDelta(value: number): string {
  return value > 0 ? `+${value}` : String(value);
}

/** Browser-local datetime-local value for an ISO instant. */
export function toLocalDateTimeInput(iso?: string | null): string {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

/** Converts a datetime-local input to UTC ISO; returns null when invalid/blank. */
export function fromLocalDateTimeInput(value?: string | null): string | null {
  if (!value || !value.trim()) return null;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return null;
  return date.toISOString();
}

export interface RunFormState {
  horizonDays: number;
  defaultDurationMinutes: number;
  priorityPolicy: string;
  weights: OptimizationWeights;
  horizonStartLocal?: string;
}

export function validateRunForm(form: RunFormState): boolean {
  const int = (n: number) => Number.isInteger(n);
  return int(form.horizonDays) && form.horizonDays >= 1 && form.horizonDays <= 31
    && int(form.defaultDurationMinutes) && form.defaultDurationMinutes >= 5 && form.defaultDurationMinutes <= 1440
    && (OPTIMIZATION_POLICIES as readonly string[]).includes(form.priorityPolicy)
    && (Object.values(form.weights) as number[]).every((w) => Number.isFinite(w) && w >= 0 && w <= 10)
    && (!form.horizonStartLocal || fromLocalDateTimeInput(form.horizonStartLocal) !== null);
}

export interface RunRequestPayload {
  branchId?: string | null;
  horizonDays: number;
  horizonStartUtc?: string | null;
  defaultDurationMinutes: number;
  priorityPolicy: string;
  weights: OptimizationWeights;
  idempotencyKey?: string | null;
}

export function buildRunRequest(form: RunFormState, idempotencyKey?: string): RunRequestPayload {
  return {
    branchId: null,
    horizonDays: form.horizonDays,
    horizonStartUtc: fromLocalDateTimeInput(form.horizonStartLocal),
    defaultDurationMinutes: form.defaultDurationMinutes,
    priorityPolicy: form.priorityPolicy,
    weights: { ...form.weights },
    idempotencyKey: idempotencyKey ?? null,
  };
}

export interface AllocationMovePayload {
  workcellId: string;
  startUtc: string;
  technicianMembershipId?: string | null;
  clearTechnician: boolean;
  equipmentId?: string | null;
  clearEquipment: boolean;
  lock?: boolean | null;
  reason: string;
  expectedRowVersion?: string | null;
}

export function buildMovePayload(input: {
  workcellId: string;
  startLocal: string;
  technicianId: string;
  clearTechnician: boolean;
  equipmentId: string;
  clearEquipment: boolean;
  lock: boolean;
  reason: string;
  expectedRowVersion?: string | null;
}): AllocationMovePayload | null {
  const startUtc = fromLocalDateTimeInput(input.startLocal);
  if (!startUtc || !input.workcellId) return null;
  return {
    workcellId: input.workcellId,
    startUtc,
    technicianMembershipId: input.clearTechnician || !input.technicianId ? null : input.technicianId,
    clearTechnician: input.clearTechnician,
    equipmentId: input.clearEquipment || !input.equipmentId ? null : input.equipmentId,
    clearEquipment: input.clearEquipment,
    lock: input.lock,
    reason: input.reason.trim(),
    expectedRowVersion: input.expectedRowVersion ?? null,
  };
}

export function buildReassignPayload(input: {
  technicianId: string;
  clearTechnician: boolean;
  reason: string;
  expectedRowVersion?: string | null;
}) {
  return {
    technicianMembershipId: input.clearTechnician ? null : input.technicianId || null,
    clearTechnician: input.clearTechnician,
    reason: input.reason.trim(),
    expectedRowVersion: input.expectedRowVersion ?? null,
  };
}

export interface SimulationShortageDraft {
  itemId: string;
  availableQuantity: string;
}

export interface SimulationTaskDraft {
  title: string;
  estimatedMinutes: string;
  dueAtLocal?: string;
  priority: string;
  requiredWorkcellId?: string;
  requiredWorkcellCategory?: string;
  requiredSkillId?: string;
  requiredEquipmentId?: string;
  canInterrupt?: boolean;
}

export interface SimulationDraft {
  name: string;
  scenarioType: string;
  baseRunId?: string;
  horizonDays: string;
  excludeEquipmentIds: string[];
  excludeWorkcellIds: string[];
  absentMembershipIds: string[];
  materialShortages: SimulationShortageDraft[];
  additionalTasks: SimulationTaskDraft[];
}

export function validateSimulationDraft(draft: SimulationDraft): string[] {
  const errors: string[] = [];
  const name = draft.name.trim();
  if (name.length < 2 || name.length > 120) errors.push('po_errSimName');
  if (!(SCENARIO_TYPES as readonly string[]).includes(draft.scenarioType)) errors.push('po_errSimScenario');
  if (!draft.baseRunId) {
    const days = Number(draft.horizonDays);
    if (!Number.isInteger(days) || days < 1 || days > 31) errors.push('po_errSimHorizon');
  }
  const tasksOk = draft.additionalTasks.every((task) => {
    const minutes = Number(task.estimatedMinutes);
    return task.title.trim().length >= 1 && task.title.trim().length <= 200
      && Number.isInteger(minutes) && minutes >= 1 && minutes <= 1440
      && (!task.dueAtLocal || fromLocalDateTimeInput(task.dueAtLocal) !== null);
  });
  if (!tasksOk) errors.push('po_errSimTasks');
  const shortagesOk = draft.materialShortages.every((s) => {
    const qty = Number(s.availableQuantity);
    return Boolean(s.itemId) && Number.isFinite(qty) && qty >= 0 && qty <= 1_000_000;
  });
  if (!shortagesOk) errors.push('po_errSimShortage');

  switch (draft.scenarioType) {
    case 'AdditionalUrgentCase':
      if (draft.additionalTasks.length === 0) errors.push('po_errSimNeedTasks');
      break;
    case 'DemandIncrease':
      if (draft.additionalTasks.length === 0) errors.push('po_errSimNeedTasks');
      break;
    case 'EquipmentDowntime':
      if (draft.excludeEquipmentIds.length === 0 && draft.excludeWorkcellIds.length === 0)
        errors.push('po_errSimNeedResource');
      break;
    case 'TechnicianAbsence':
      if (draft.absentMembershipIds.length === 0) errors.push('po_errSimNeedTechnician');
      break;
    case 'MaterialShortage':
      if (draft.materialShortages.length === 0) errors.push('po_errSimNeedMaterial');
      break;
    case 'Custom':
      if (draft.excludeEquipmentIds.length === 0 && draft.excludeWorkcellIds.length === 0
        && draft.absentMembershipIds.length === 0 && draft.materialShortages.length === 0
        && draft.additionalTasks.length === 0) errors.push('po_errSimNeedScenario');
      break;
    default:
      break;
  }
  return Array.from(new Set(errors));
}

export function buildSimulationRequest(draft: SimulationDraft): SimulationRequestView {
  const additionalTasks = draft.additionalTasks.map((task) => ({
    title: task.title.trim(),
    estimatedMinutes: Number(task.estimatedMinutes),
    dueAtUtc: fromLocalDateTimeInput(task.dueAtLocal),
    priority: task.priority || 'Normal',
    requiredWorkcellId: task.requiredWorkcellId || null,
    requiredWorkcellCategory: task.requiredWorkcellCategory?.trim() || null,
    requiredSkillId: task.requiredSkillId || null,
    requiredEquipmentId: task.requiredEquipmentId || null,
    canInterrupt: task.canInterrupt ?? false,
    setupMinutes: null,
    cleanupMinutes: null,
    materials: null,
    caseId: null,
  }));
  return {
    name: draft.name.trim(),
    scenarioType: draft.scenarioType,
    baseRunId: draft.baseRunId || null,
    horizonDays: draft.baseRunId ? null : Number(draft.horizonDays),
    excludeEquipmentIds: draft.excludeEquipmentIds.length > 0 ? [...draft.excludeEquipmentIds] : null,
    excludeWorkcellIds: draft.excludeWorkcellIds.length > 0 ? [...draft.excludeWorkcellIds] : null,
    absentMembershipIds: draft.absentMembershipIds.length > 0 ? [...draft.absentMembershipIds] : null,
    materialShortages: draft.materialShortages.length > 0
      ? draft.materialShortages.map((s) => ({
        itemId: s.itemId, availableQuantity: Number(s.availableQuantity),
      }))
      : null,
    additionalTasks: additionalTasks.length > 0 ? additionalTasks : null,
  };
}

export interface WorkcellGroup {
  workcellId: string;
  workcellName: string;
  items: OptimizationAllocationView[];
}

export function groupAllocationsByWorkcell(
  allocations: OptimizationAllocationView[],
): WorkcellGroup[] {
  const map = new Map<string, WorkcellGroup>();
  for (const allocation of allocations) {
    let group = map.get(allocation.workcellId);
    if (!group) {
      group = { workcellId: allocation.workcellId, workcellName: allocation.workcellName, items: [] };
      map.set(allocation.workcellId, group);
    }
    group.items.push(allocation);
  }
  return Array.from(map.values())
    .map((group) => ({
      ...group,
      items: [...group.items].sort((a, b) =>
        a.startUtc.localeCompare(b.startUtc) || a.taskId.localeCompare(b.taskId)),
    }))
    .sort((a, b) =>
      a.workcellName.localeCompare(b.workcellName) || a.workcellId.localeCompare(b.workcellId));
}

export interface BoardRange {
  fromMs: number;
  toMs: number;
  spanMs: number;
  days: string[];
}

export function buildBoardRange(allocations: OptimizationAllocationView[]): BoardRange | null {
  if (allocations.length === 0) return null;
  let min = Number.POSITIVE_INFINITY;
  let max = Number.NEGATIVE_INFINITY;
  for (const allocation of allocations) {
    const start = Date.parse(allocation.startUtc);
    const end = Date.parse(allocation.endUtc);
    if (Number.isFinite(start)) min = Math.min(min, start);
    if (Number.isFinite(end)) max = Math.max(max, end);
  }
  if (!Number.isFinite(min) || !Number.isFinite(max)) return null;
  const from = new Date(min);
  from.setUTCHours(0, 0, 0, 0);
  const to = new Date(max);
  to.setUTCHours(24, 0, 0, 0);
  const fromMs = from.getTime();
  const toMs = Math.max(to.getTime(), fromMs + 86_400_000);
  const days: string[] = [];
  for (let cursor = fromMs; cursor < toMs && days.length < 62; cursor += 86_400_000) {
    days.push(new Date(cursor).toISOString().slice(0, 10));
  }
  return { fromMs, toMs, spanMs: Math.max(1, toMs - fromMs), days };
}

export function allocationBarPercent(
  allocation: { startUtc: string; endUtc: string }, range: BoardRange,
): { leftPct: number; widthPct: number } {
  const start = Date.parse(allocation.startUtc);
  const end = Date.parse(allocation.endUtc);
  const left = Math.max(0, Math.min(100, ((start - range.fromMs) / range.spanMs) * 100));
  const right = Math.max(0, Math.min(100, ((end - range.fromMs) / range.spanMs) * 100));
  return { leftPct: left, widthPct: Math.max(1, right - left) };
}

export interface BacklogFilters {
  search: string;
  status: string;
  priority: string;
  material: string;
}

export function filterBacklog(items: PlanningTaskView[], filters: BacklogFilters): PlanningTaskView[] {
  const needle = filters.search.trim().toLowerCase();
  return items.filter((item) => {
    if (needle) {
      const haystack = `${item.title} ${item.caseNumber} ${item.caseId}`.toLowerCase();
      if (!haystack.includes(needle)) return false;
    }
    if (filters.status && filters.status !== 'all' && item.status !== filters.status) return false;
    if (filters.priority && filters.priority !== 'all' && item.priority !== filters.priority) return false;
    if (filters.material && filters.material !== 'all' && item.materialReadiness !== filters.material)
      return false;
    return true;
  });
}

export function isRunInFlight(run: Pick<OptimizationRunView, 'status'>): boolean {
  return run.status === 'Queued' || run.status === 'Running';
}

export function isRunReviewable(status: string): boolean {
  return status === 'Proposed' || status === 'UnderReview' || status === 'Approved';
}
