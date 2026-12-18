import { describe, expect, it } from 'vitest';
import {
  DEFAULT_WEIGHTS, allocationBarPercent, buildBoardRange, buildMovePayload, buildRunRequest,
  buildSimulationRequest, filterBacklog, formatMinutes, fromLocalDateTimeInput,
  groupAllocationsByWorkcell, insightTitleKey, isRunInFlight, materialReadinessKey,
  runStatusTone, scenarioLabelKey, signedDelta, simulationChangeKey, toLocalDateTimeInput,
  unscheduledReasonKey, validateRunForm, validateSimulationDraft,
  type SimulationDraft,
} from './optimizationUi';
import type { OptimizationAllocationView, PlanningTaskView } from './optimizationTypes';

function allocation(overrides: Partial<OptimizationAllocationView> = {}): OptimizationAllocationView {
  return {
    taskId: '00000000-0000-0000-0000-000000000001',
    caseId: '00000000-0000-0000-0000-000000000011',
    caseNumber: 'CASE-1',
    taskTitle: 'Mill crown',
    taskKind: 'Standard',
    taskPriority: 'Normal',
    workcellId: 'cell-a',
    workcellName: 'Mill A',
    startUtc: '2026-01-05T08:00:00.000Z',
    endUtc: '2026-01-05T09:00:00.000Z',
    setupMinutes: 0,
    processingMinutes: 60,
    cleanupMinutes: 0,
    minutes: 60,
    latenessMinutes: 0,
    durationSource: 'planning-detail',
    locked: false,
    isManual: false,
    explanation: 'Scheduled in Mill A',
    ...overrides,
  };
}

function task(overrides: Partial<PlanningTaskView> = {}): PlanningTaskView {
  return {
    taskId: '00000000-0000-0000-0000-000000000001',
    caseId: '00000000-0000-0000-0000-000000000011',
    caseNumber: 'CASE-1',
    title: 'Mill crown',
    kind: 'Standard',
    status: 'Open',
    priority: 'Normal',
    isOverdue: false,
    setupMinutes: 0,
    cleanupMinutes: 0,
    canInterrupt: false,
    requiresTechnician: true,
    durationSource: 'planning-detail',
    materialRequirements: [],
    materialReadiness: 'none',
    ...overrides,
  };
}

function baseDraft(overrides: Partial<SimulationDraft> = {}): SimulationDraft {
  return {
    name: 'Mill downtime',
    scenarioType: 'EquipmentDowntime',
    baseRunId: 'run-1',
    horizonDays: '3',
    excludeEquipmentIds: ['eq-1'],
    excludeWorkcellIds: [],
    absentMembershipIds: [],
    materialShortages: [],
    additionalTasks: [],
    ...overrides,
  };
}

describe('optimization UI helpers', () => {
  it('maps statuses, codes and tone consistently', () => {
    expect(runStatusTone('Published')).toBe('ok');
    expect(runStatusTone('Proposed')).toBe('craft');
    expect(runStatusTone('Failed')).toBe('err');
    expect(runStatusTone('Queued')).toBe('info');
    expect(isRunInFlight({ status: 'Running' })).toBe(true);
    expect(isRunInFlight({ status: 'Proposed' })).toBe(false);
    expect(insightTitleKey('workcell-overload')).toBe('po_insight_workcell_overload');
    expect(scenarioLabelKey('EquipmentDowntime')).toBe('po_scenario_EquipmentDowntime');
    expect(unscheduledReasonKey('material-shortage')).toBe('po_reason_material_shortage');
    expect(materialReadinessKey('shortage')).toBe('po_material_shortage');
    expect(simulationChangeKey('NoLongerScheduled')).toBe('po_change_removed');
    expect(signedDelta(3)).toBe('+3');
    expect(signedDelta(-2)).toBe('-2');
    expect(signedDelta(0)).toBe('0');
    expect(formatMinutes(45, 'min')).toBe('45 min');
    expect(formatMinutes(120, 'min')).toBe('2h');
    expect(formatMinutes(135, 'min')).toBe('2h 15 min');
  });

  it('builds valid run requests and rejects invalid form values', () => {
    const form = {
      horizonDays: 5, defaultDurationMinutes: 90, priorityPolicy: 'Balanced',
      weights: { ...DEFAULT_WEIGHTS }, horizonStartLocal: '2026-01-05T09:30',
    };
    expect(validateRunForm(form)).toBe(true);
    const payload = buildRunRequest(form, 'key-1');
    expect(payload.horizonDays).toBe(5);
    expect(payload.priorityPolicy).toBe('Balanced');
    expect(payload.idempotencyKey).toBe('key-1');
    expect(payload.horizonStartUtc).toBeTruthy();
    expect(validateRunForm({ ...form, horizonDays: 0 })).toBe(false);
    expect(validateRunForm({ ...form, priorityPolicy: 'Bogus' })).toBe(false);
    expect(validateRunForm({ ...form, weights: { ...DEFAULT_WEIGHTS, lateness: 11 } })).toBe(false);
    expect(validateRunForm({ ...form, defaultDurationMinutes: 1441 })).toBe(false);
  });

  it('round-trips local datetime inputs and validates manual move payloads', () => {
    const local = toLocalDateTimeInput('2026-01-05T08:30:00.000Z');
    expect(local).toMatch(/^2026-01-05T\d{2}:\d{2}$/);
    expect(fromLocalDateTimeInput('')).toBeNull();
    expect(fromLocalDateTimeInput('not-a-date')).toBeNull();
    expect(fromLocalDateTimeInput(local)).toBeTruthy();
    const payload = buildMovePayload({
      workcellId: 'cell-a', startLocal: '2026-01-05T11:30', technicianId: 'tech-1',
      clearTechnician: false, equipmentId: '', clearEquipment: true, lock: true,
      reason: '  Urgent insert  ', expectedRowVersion: 'RV',
    });
    expect(payload).not.toBeNull();
    expect(payload!.startUtc).toBeTruthy();
    expect(payload!.reason).toBe('Urgent insert');
    expect(payload!.clearEquipment).toBe(true);
    expect(payload!.equipmentId).toBeNull();
    expect(payload!.lock).toBe(true);
    expect(payload!.expectedRowVersion).toBe('RV');
    expect(buildMovePayload({
      workcellId: '', startLocal: '2026-01-05T11:30', technicianId: '', clearTechnician: false,
      equipmentId: '', clearEquipment: false, lock: false, reason: 'x',
    })).toBeNull();
  });

  it('groups allocations by workcell and computes board percentages', () => {
    const a = allocation();
    const b = allocation({
      taskId: '00000000-0000-0000-0000-000000000002', workcellName: 'Mill B', workcellId: 'cell-b',
      startUtc: '2026-01-06T08:00:00.000Z', endUtc: '2026-01-06T10:00:00.000Z', minutes: 120,
    });
    const c = allocation({
      taskId: '00000000-0000-0000-0000-000000000003', startUtc: '2026-01-05T10:00:00.000Z',
      endUtc: '2026-01-05T11:00:00.000Z',
    });
    const groups = groupAllocationsByWorkcell([b, c, a]);
    expect(groups.map((g) => g.workcellName)).toEqual(['Mill A', 'Mill B']);
    expect(groups[0].items.map((i) => i.startUtc)).toEqual([a.startUtc, c.startUtc]);
    const range = buildBoardRange([a, b]);
    expect(range).not.toBeNull();
    expect(range!.days).toEqual(['2026-01-05', '2026-01-06']);
    const pos = allocationBarPercent(a, range!);
    expect(pos.leftPct).toBeCloseTo(100 / 6, 5);
    expect(pos.widthPct).toBeCloseTo(100 / 48, 1);
    const posB = allocationBarPercent(b, range!);
    expect(posB.leftPct).toBeGreaterThan(50);
    expect(posB.leftPct + posB.widthPct).toBeLessThanOrEqual(100.0001);
    expect(buildBoardRange([])).toBeNull();
  });

  it('filters the backlog by search, status, priority and material readiness', () => {
    const items = [
      task({ taskId: 't1', title: 'Mill zirconia', priority: 'Urgent', status: 'Open', materialReadiness: 'ready' }),
      task({ taskId: 't2', title: 'Scan model', status: 'Blocked', priority: 'Normal', materialReadiness: 'shortage', caseNumber: 'CASE-2' }),
      task({ taskId: 't3', title: 'Polish', status: 'Open', priority: 'Low', materialReadiness: 'none' }),
    ];
    expect(filterBacklog(items, { search: 'zircon', status: 'all', priority: 'all', material: 'all' })).toHaveLength(1);
    expect(filterBacklog(items, { search: '', status: 'Blocked', priority: 'all', material: 'all' })).toHaveLength(1);
    expect(filterBacklog(items, { search: '', status: 'all', priority: 'Low', material: 'all' })[0].taskId).toBe('t3');
    expect(filterBacklog(items, { search: 'case-2', status: 'all', priority: 'all', material: 'shortage' })[0].taskId).toBe('t2');
    expect(filterBacklog(items, { search: '', status: 'Open', priority: 'all', material: 'shortage' })).toHaveLength(0);
  });

  it('validates scenario requirements and builds simulation payloads', () => {
    expect(validateSimulationDraft(baseDraft())).toEqual([]);
    expect(validateSimulationDraft(baseDraft({ name: 'x' }))).toContain('po_errSimName');
    expect(validateSimulationDraft(baseDraft({ baseRunId: '', horizonDays: '99' }))).toContain('po_errSimHorizon');
    expect(validateSimulationDraft(baseDraft({ excludeEquipmentIds: [], excludeWorkcellIds: [] }))).toContain('po_errSimNeedResource');
    expect(validateSimulationDraft(baseDraft({
      scenarioType: 'TechnicianAbsence', excludeEquipmentIds: [], absentMembershipIds: [],
    }))).toContain('po_errSimNeedTechnician');
    expect(validateSimulationDraft(baseDraft({
      scenarioType: 'MaterialShortage', excludeEquipmentIds: [], materialShortages: [],
    }))).toContain('po_errSimNeedMaterial');
    expect(validateSimulationDraft(baseDraft({
      scenarioType: 'DemandIncrease', excludeEquipmentIds: [], additionalTasks: [],
    }))).toContain('po_errSimNeedTasks');
    expect(validateSimulationDraft(baseDraft({
      scenarioType: 'Custom', excludeEquipmentIds: [],
    }))).toContain('po_errSimNeedScenario');
    expect(validateSimulationDraft(baseDraft({
      scenarioType: 'EquipmentDowntime', excludeEquipmentIds: ['eq-1'],
      additionalTasks: [{ title: '', estimatedMinutes: '0', priority: 'Urgent' }],
    }))).toContain('po_errSimTasks');

    const payload = buildSimulationRequest(baseDraft({
      excludeWorkcellIds: ['cell-1'],
      materialShortages: [{ itemId: 'item-1', availableQuantity: '2.5' }],
      additionalTasks: [{
        title: ' Urgent crown ', estimatedMinutes: '45', priority: 'Urgent',
        dueAtLocal: '2026-01-06T12:00', requiredWorkcellId: 'cell-1', canInterrupt: true,
      }],
    }));
    expect(payload.name).toBe('Mill downtime');
    expect(payload.baseRunId).toBe('run-1');
    expect(payload.horizonDays).toBeNull();
    expect(payload.excludeEquipmentIds).toEqual(['eq-1']);
    expect(payload.excludeWorkcellIds).toEqual(['cell-1']);
    expect(payload.materialShortages).toEqual([{ itemId: 'item-1', availableQuantity: 2.5 }]);
    expect(payload.additionalTasks?.[0]).toMatchObject({
      title: 'Urgent crown', estimatedMinutes: 45, priority: 'Urgent',
      requiredWorkcellId: 'cell-1', canInterrupt: true,
    });
    expect(payload.additionalTasks?.[0].dueAtUtc).toBeTruthy();
    expect(buildSimulationRequest(baseDraft({ baseRunId: '' })).horizonDays).toBe(3);
  });
});
