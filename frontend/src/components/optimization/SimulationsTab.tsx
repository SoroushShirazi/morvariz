// Module 05: what-if simulation tab. Simulations are computed on an in-memory
// copy by the backend and never mutate live tasks, schedules or inventory.

import { useMemo, useState } from 'react';
import { FlaskConical, Plus, Trash2 } from 'lucide-react';
import { api } from '../../api/client';
import {
  Button, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select, Skeleton,
  TextInput,
} from '../ui';
import { DateTimeInput } from '../DateTimeInput';
import { useLang } from '../../i18n/lang';
import { formatDateTime, formatTime } from '../../i18n/format';
import type {
  ApiState, OptimizationRunListResponse, PlanningBacklogView, PlanningResourcesView,
  SimulationDetailsView, SimulationSummaryView,
} from './optimizationTypes';
import { InlineNotice, MetricTile, label } from './optimizationBits';
import {
  SCENARIO_TYPES, buildSimulationRequest, scenarioLabelKey, signedDelta,
  simulationChangeKey, unscheduledReasonKey, validateSimulationDraft,
  type SimulationDraft, type SimulationTaskDraft,
} from './optimizationUi';

interface Props {
  orgId: string;
  runs: ApiState<OptimizationRunListResponse>;
  backlog: ApiState<PlanningBacklogView>;
  resources: ApiState<PlanningResourcesView>;
  simulations: ApiState<SimulationSummaryView[]>;
  canManage: boolean;
  onSimulationsChanged: () => void;
  onOpenBacklog: () => void;
}

function emptyTask(): SimulationTaskDraft {
  return {
    title: '', estimatedMinutes: '60', dueAtLocal: '', priority: 'Normal',
    requiredWorkcellId: '', requiredWorkcellCategory: '', requiredSkillId: '',
    requiredEquipmentId: '', canInterrupt: false,
  };
}

function emptyDraft(): SimulationDraft {
  return {
    name: '', scenarioType: 'EquipmentDowntime', baseRunId: '', horizonDays: '3',
    excludeEquipmentIds: [], excludeWorkcellIds: [], absentMembershipIds: [],
    materialShortages: [], additionalTasks: [],
  };
}

function formatAllocationSummary(allocation: {
  workcellName: string; startUtc: string; endUtc: string;
  technicianName?: string | null; equipmentName?: string | null;
}, lang: Parameters<typeof formatDateTime>[1]): string {
  const parts = [
    allocation.workcellName,
    `${formatDateTime(allocation.startUtc, lang)}–${formatTime(allocation.endUtc, lang)}`,
  ];
  if (allocation.technicianName) parts.push(allocation.technicianName);
  if (allocation.equipmentName) parts.push(allocation.equipmentName);
  return parts.join(' Â· ');
}

export function PlanningSimulationsTab({
  orgId, runs, backlog, resources, simulations, canManage,
  onSimulationsChanged, onOpenBacklog,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, string>;
  const [draft, setDraft] = useState<SimulationDraft>(() => emptyDraft());
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [validation, setValidation] = useState<string[]>([]);
  const [notice, setNotice] = useState('');
  const [current, setCurrent] = useState<SimulationDetailsView | null>(null);
  const [loadingId, setLoadingId] = useState<string | null>(null);
  const [loadError, setLoadError] = useState<unknown>(null);

  const materialItems = useMemo(() => {
    const map = new Map<string, { name: string; unit: string }>();
    for (const task of backlog.data?.items ?? []) {
      for (const material of task.materialRequirements) {
        if (!map.has(material.itemId)) map.set(material.itemId, { name: material.name, unit: material.unit });
      }
    }
    return Array.from(map.entries()).map(([itemId, info]) => ({ itemId, ...info }))
      .sort((a, b) => a.name.localeCompare(b.name));
  }, [backlog.data]);

  const skillOptions = useMemo(() => {
    const map = new Map<string, string>();
    for (const task of backlog.data?.items ?? []) {
      if (task.requiredSkillId && task.requiredSkillName && !map.has(task.requiredSkillId)) {
        map.set(task.requiredSkillId, task.requiredSkillName);
      }
    }
    return Array.from(map.entries()).map(([id, name]) => ({ id, name }))
      .sort((a, b) => a.name.localeCompare(b.name));
  }, [backlog.data]);

  const runOptions = useMemo(() => (runs.data?.items ?? [])
    .filter((run) => run.scheduledCount !== null && run.scheduledCount !== undefined)
    .slice(0, 20), [runs.data]);

  const workcells = resources.data?.workcells ?? [];
  const equipment = resources.data?.equipment ?? [];
  const technicians = resources.data?.technicians ?? [];

  const isDowntime = draft.scenarioType === 'EquipmentDowntime' || draft.scenarioType === 'Custom';
  const isAbsence = draft.scenarioType === 'TechnicianAbsence' || draft.scenarioType === 'Custom';
  const isShortage = draft.scenarioType === 'MaterialShortage' || draft.scenarioType === 'Custom';
  const isTasks = draft.scenarioType === 'AdditionalUrgentCase'
    || draft.scenarioType === 'DemandIncrease' || draft.scenarioType === 'Custom';

  function patchDraft(patch: Partial<SimulationDraft>) {
    setDraft((currentDraft) => ({ ...currentDraft, ...patch }));
    setValidation([]);
  }

  function toggleId(field: 'excludeEquipmentIds' | 'excludeWorkcellIds' | 'absentMembershipIds', id: string) {
    setDraft((currentDraft) => {
      const list = currentDraft[field];
      return {
        ...currentDraft,
        [field]: list.includes(id) ? list.filter((x) => x !== id) : [...list, id],
      };
    });
    setValidation([]);
  }

  function patchTask(index: number, patch: Partial<SimulationTaskDraft>) {
    setDraft((currentDraft) => ({
      ...currentDraft,
      additionalTasks: currentDraft.additionalTasks.map((task, i) => i === index ? { ...task, ...patch } : task),
    }));
    setValidation([]);
  }

  async function submit() {
    setError(null);
    setNotice('');
    const errors = canManage ? validateSimulationDraft(draft) : ['po_forbidden'];
    setValidation(errors);
    if (errors.length > 0) return;
    setBusy(true);
    try {
      const payload = buildSimulationRequest(draft);
      const created = await api<SimulationDetailsView>(`/orgs/${orgId}/production/simulations`, {
        method: 'POST', body: JSON.stringify(payload),
      });
      setCurrent(created);
      setNotice(t.po_simSuccess);
      onSimulationsChanged();
    } catch (cause) {
      setError(cause);
    } finally {
      setBusy(false);
    }
  }

  async function openSimulation(simulationId: string) {
    setLoadError(null);
    setLoadingId(simulationId);
    try {
      const details = await api<SimulationDetailsView>(`/orgs/${orgId}/production/simulations/${simulationId}`);
      setCurrent(details);
    } catch (cause) {
      setLoadError(cause);
    } finally {
      setLoadingId(null);
    }
  }

  const validationText = validation.filter((key) => key !== 'po_forbidden')
    .map((key) => label(dict, key, key));
  const comparison = current?.result?.comparison;
  const envelope = current?.result;

  const metricRows: { key: string; label: string; baseline: string; scenario: string; delta: string }[] = comparison ? [
    {
      key: 'late', label: t.po_lateCount,
      baseline: String(comparison.baselineMetrics.lateCount),
      scenario: String(comparison.scenarioMetrics.lateCount),
      delta: signedDelta(comparison.lateCountDelta),
    },
    {
      key: 'lateness', label: t.po_totalLateness,
      baseline: `${comparison.baselineMetrics.totalLatenessMinutes} ${t.po_minUnit}`,
      scenario: `${comparison.scenarioMetrics.totalLatenessMinutes} ${t.po_minUnit}`,
      delta: signedDelta(comparison.totalLatenessDelta),
    },
    {
      key: 'makespan', label: t.po_makespan,
      baseline: `${comparison.baselineMetrics.makespanMinutes} ${t.po_minUnit}`,
      scenario: `${comparison.scenarioMetrics.makespanMinutes} ${t.po_minUnit}`,
      delta: signedDelta(comparison.makespanDelta),
    },
    {
      key: 'scheduled', label: t.po_scheduled,
      baseline: String(envelope?.baselineResult.allocations.length ?? 0),
      scenario: String(envelope?.scenarioResult.allocations.length ?? 0),
      delta: signedDelta(comparison.scheduledDelta),
    },
    {
      key: 'unscheduled', label: t.po_unscheduled,
      baseline: String(envelope?.baselineResult.unscheduled.length ?? 0),
      scenario: String(envelope?.scenarioResult.unscheduled.length ?? 0),
      delta: signedDelta(comparison.unscheduledDelta),
    },
  ] : [];

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section title={t.po_simTitle} hint={t.po_simHint}
        action={<Pill tone="info">{t.po_simReadOnly}</Pill>}>
        <div className="flex flex-col gap-3">
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <Field label={t.po_simName}>
              <TextInput value={draft.name} maxLength={120}
                placeholder={t.po_simName}
                onChange={(e) => patchDraft({ name: e.target.value })} />
            </Field>
            <Field label={t.po_scenarioType}>
              <Select value={draft.scenarioType}
                onChange={(e) => patchDraft({ scenarioType: e.target.value })}>
                {SCENARIO_TYPES.map((item) => (
                  <option key={item} value={item}>{label(dict, scenarioLabelKey(item), item)}</option>
                ))}
              </Select>
            </Field>
            <Field label={t.po_simBaseRun}>
              <Select value={draft.baseRunId} onChange={(e) => patchDraft({ baseRunId: e.target.value })}>
                <option value="">{t.po_simBaseAuto}</option>
                {runOptions.map((run) => (
                  <option key={run.runId} value={run.runId}>
                    {run.runId.slice(0, 8)} Â· {label(dict, `po_status_${run.status}`, run.status)} Â· {run.scheduledCount ?? 0}/{run.unscheduledCount ?? 0}
                  </option>
                ))}
              </Select>
            </Field>
            <Field label={t.po_simHorizonDays}>
              <TextInput type="number" min={1} max={31} value={draft.horizonDays}
                disabled={Boolean(draft.baseRunId)}
                onChange={(e) => patchDraft({ horizonDays: e.target.value })} />
            </Field>
          </div>

          {isDowntime ? (
            <div className="grid gap-3 md:grid-cols-2">
              <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                <div className="mb-2 text-sm font-semibold">{t.po_simExcludeEquipment}</div>
                {equipment.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                  <ul className="flex flex-col gap-1">
                    {equipment.map((eq) => (
                      <li key={eq.equipmentId}>
                        <label className="flex min-h-[44px] items-center gap-2 text-sm">
                          <input type="checkbox"
                            checked={draft.excludeEquipmentIds.includes(eq.equipmentId)}
                            onChange={() => toggleId('excludeEquipmentIds', eq.equipmentId)} />
                          <span className="min-w-0">{eq.name}</span>
                          {!eq.available ? <Pill tone="err">{t.po_unavailableNow}</Pill> : null}
                        </label>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
              <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                <div className="mb-2 text-sm font-semibold">{t.po_simExcludeWorkcells}</div>
                {workcells.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                  <ul className="flex flex-col gap-1">
                    {workcells.map((cell) => (
                      <li key={cell.workcellId}>
                        <label className="flex min-h-[44px] items-center gap-2 text-sm">
                          <input type="checkbox"
                            checked={draft.excludeWorkcellIds.includes(cell.workcellId)}
                            onChange={() => toggleId('excludeWorkcellIds', cell.workcellId)} />
                          <span className="min-w-0">{cell.name}</span>
                          <span className="text-xs st-mute">{cell.capacity} {t.po_slots}</span>
                        </label>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </div>
          ) : null}

          {isAbsence ? (
            <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
              <div className="mb-2 text-sm font-semibold">{t.po_simAbsentTechnicians}</div>
              {technicians.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                <ul className="grid gap-1 sm:grid-cols-2 lg:grid-cols-3">
                  {technicians.map((tech) => (
                    <li key={tech.membershipId}>
                      <label className="flex min-h-[44px] items-center gap-2 text-sm">
                        <input type="checkbox"
                          checked={draft.absentMembershipIds.includes(tech.membershipId)}
                          onChange={() => toggleId('absentMembershipIds', tech.membershipId)} />
                        <span className="min-w-0">{tech.displayName}</span>
                      </label>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}

          {isShortage ? (
            <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
              <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                <span className="text-sm font-semibold">{t.po_simShortages}</span>
                <SecondaryButton type="button"
                  disabled={materialItems.length === 0}
                  onClick={() => patchDraft({
                    materialShortages: [...draft.materialShortages, {
                      itemId: materialItems[0]?.itemId ?? '', availableQuantity: '0',
                    }],
                  })}>
                  <Plus size={14} aria-hidden="true" />{t.po_simAddShortage}
                </SecondaryButton>
              </div>
              {materialItems.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : null}
              {draft.materialShortages.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                <ul className="flex flex-col gap-2">
                  {draft.materialShortages.map((row, index) => (
                    <li key={`${row.itemId}-${index}`} className="grid gap-2 sm:grid-cols-[minmax(0,1fr)_10rem_auto] sm:items-end">
                      <Field label={t.po_simItem}>
                        <Select value={row.itemId} onChange={(e) => patchDraft({
                          materialShortages: draft.materialShortages.map((x, i) => i === index ? { ...x, itemId: e.target.value } : x),
                        })}>
                          {materialItems.map((item) => (
                            <option key={item.itemId} value={item.itemId}>{item.name} ({item.unit})</option>
                          ))}
                        </Select>
                      </Field>
                      <Field label={t.po_simAvailableQty}>
                        <TextInput type="number" min={0} step="0.1" value={row.availableQuantity}
                          onChange={(e) => patchDraft({
                            materialShortages: draft.materialShortages.map((x, i) => i === index ? { ...x, availableQuantity: e.target.value } : x),
                          })} />
                      </Field>
                      <SecondaryButton type="button"
                        onClick={() => patchDraft({ materialShortages: draft.materialShortages.filter((_, i) => i !== index) })}>
                        <Trash2 size={14} aria-hidden="true" />{t.po_remove}
                      </SecondaryButton>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}

          {isTasks ? (
            <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
              <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                <span className="text-sm font-semibold">{t.po_simAdditionalTasks}</span>
                <SecondaryButton type="button"
                  onClick={() => patchDraft({ additionalTasks: [...draft.additionalTasks, emptyTask()] })}>
                  <Plus size={14} aria-hidden="true" />{t.po_simAddTask}
                </SecondaryButton>
              </div>
              {draft.additionalTasks.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                <ul className="flex flex-col gap-3">
                  {draft.additionalTasks.map((task, index) => (
                    <li key={index} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                      <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
                        <Field label={t.po_simTaskTitle}>
                          <TextInput value={task.title} maxLength={200}
                            onChange={(e) => patchTask(index, { title: e.target.value })} />
                        </Field>
                        <Field label={t.po_simTaskMinutes}>
                          <TextInput type="number" min={1} max={1440} value={task.estimatedMinutes}
                            onChange={(e) => patchTask(index, { estimatedMinutes: e.target.value })} />
                        </Field>
                        <Field label={t.po_simTaskPriority}>
                          <Select value={task.priority} onChange={(e) => patchTask(index, { priority: e.target.value })}>
                            {['Low', 'Normal', 'High', 'Urgent'].map((p) => (
                              <option key={p} value={p}>{label(dict, `po_priority_${p}`, p)}</option>
                            ))}
                          </Select>
                        </Field>
                        <Field label={t.po_simTaskDue}>
                          <DateTimeInput value={task.dueAtLocal ?? ''}
                            onChange={(e) => patchTask(index, { dueAtLocal: e.target.value })} />
                        </Field>
                        <Field label={t.po_simTaskWorkcell}>
                          <Select value={task.requiredWorkcellId ?? ''}
                            onChange={(e) => patchTask(index, { requiredWorkcellId: e.target.value })}>
                            <option value="">{t.po_none}</option>
                            {workcells.map((cell) => (
                              <option key={cell.workcellId} value={cell.workcellId}>{cell.name}</option>
                            ))}
                          </Select>
                        </Field>
                        <Field label={t.po_simTaskSkill}>
                          <Select value={task.requiredSkillId ?? ''}
                            onChange={(e) => patchTask(index, { requiredSkillId: e.target.value })}>
                            <option value="">{t.po_none}</option>
                            {skillOptions.map((skill) => (
                              <option key={skill.id} value={skill.id}>{skill.name}</option>
                            ))}
                          </Select>
                        </Field>
                        <Field label={t.po_simTaskEquipment}>
                          <Select value={task.requiredEquipmentId ?? ''}
                            onChange={(e) => patchTask(index, { requiredEquipmentId: e.target.value })}>
                            <option value="">{t.po_none}</option>
                            {equipment.map((eq) => (
                              <option key={eq.equipmentId} value={eq.equipmentId}>{eq.name}</option>
                            ))}
                          </Select>
                        </Field>
                        <Field label={t.po_simTaskCategory}>
                          <TextInput value={task.requiredWorkcellCategory ?? ''} maxLength={80}
                            onChange={(e) => patchTask(index, { requiredWorkcellCategory: e.target.value })} />
                        </Field>
                      </div>
                      <div className="mt-2 flex flex-wrap items-center justify-between gap-2">
                        <label className="flex min-h-[44px] items-center gap-2 text-sm">
                          <input type="checkbox" checked={task.canInterrupt ?? false}
                            onChange={(e) => patchTask(index, { canInterrupt: e.target.checked })} />
                          {t.po_simTaskInterrupt}
                        </label>
                        <SecondaryButton type="button"
                          onClick={() => patchDraft({ additionalTasks: draft.additionalTasks.filter((_, i) => i !== index) })}>
                          <Trash2 size={14} aria-hidden="true" />{t.po_simRemove}
                        </SecondaryButton>
                      </div>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ) : null}

          {validationText.length > 0 ? (
            <div role="alert" className="form-feedback" data-kind="error">
              {validationText.map((message) => <p key={message}>{message}</p>)}
            </div>
          ) : null}
          {error ? <ErrorBox error={error} /> : null}
          {notice ? <InlineNotice>{notice}</InlineNotice> : null}
          {!canManage ? <p className="text-xs st-mute">{t.po_required}</p> : null}
          <div className="flex flex-wrap items-center gap-2">
            <Button type="button" onClick={() => void submit()} disabled={busy || !canManage}>
              <FlaskConical size={15} aria-hidden="true" />{busy ? t.po_simRunning : t.po_simRun}
            </Button>
            <SecondaryButton type="button" onClick={() => setDraft(emptyDraft())} disabled={busy}>
              {t.po_refresh}
            </SecondaryButton>
            <Button type="button" onClick={onOpenBacklog}>{t.po_openBacklog}</Button>
          </div>
        </div>
      </Section>

      <div className="grid min-w-0 gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.6fr)]">
        <Section title={t.po_simHistory}
          action={<Pill tone="info">{simulations.data?.length ?? 0}</Pill>}>
          {loadError ? <div className="mb-2"><ErrorBox error={loadError} /></div> : null}
          {simulations.loading && !simulations.data ? <Skeleton lines={4} /> : simulations.error && !simulations.data ? (
            <ErrorBox error={simulations.error} onRetry={simulations.refresh} />
          ) : (simulations.data?.length ?? 0) === 0 ? (
            <Empty>{t.po_noSims}</Empty>
          ) : (
            <ul className="flex flex-col gap-2">
              {simulations.data!.map((sim) => (
                <li key={sim.simulationId}>
                  <button type="button" onClick={() => void openSimulation(sim.simulationId)}
                    disabled={loadingId === sim.simulationId}
                    className={`flex min-h-[44px] w-full min-w-0 flex-col gap-0.5 rounded-[var(--r-sm)] border p-2.5 text-start transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                      current?.summary.simulationId === sim.simulationId
                        ? 'border-[var(--accent)] bg-[var(--bg)]'
                        : 'border-[var(--border)] hover:border-[var(--accent)]'
                    }`}>
                    <span className="flex flex-wrap items-center gap-2 text-sm font-semibold">
                      {sim.name}
                      <Pill tone={sim.status === 'Completed' ? 'ok' : 'err'}>{sim.status}</Pill>
                    </span>
                    <span className="text-xs st-mute">
                      {label(dict, scenarioLabelKey(sim.scenarioType), sim.scenarioType)}
                      {' Â· '}{formatDateTime(sim.createdAtUtc, lang)}
                      {' Â· '}{t.po_scheduled}: {sim.scenarioScheduledCount ?? '-'}
                      {' Â· '}{t.po_unscheduled}: {sim.scenarioUnscheduledCount ?? '-'}
                    </span>
                    <span className="text-xs st-mute">
                      Î” {t.po_makespan}: {sim.makespanDelta !== null && sim.makespanDelta !== undefined ? signedDelta(sim.makespanDelta) : '-'} {t.po_minUnit}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section title={t.po_simComparisonHint}
          action={current ? (
            <Pill tone="info">{label(dict, scenarioLabelKey(current.summary.scenarioType), current.summary.scenarioType)}</Pill>
          ) : undefined}>
          {!current ? <Empty>{t.po_simPick}</Empty> : !envelope || !comparison ? (
            <Empty>{t.po_simPick}</Empty>
          ) : (
            <div className="flex flex-col gap-4">
              <div className="flex flex-wrap items-center gap-2">
                <strong className="text-base">{current.summary.name}</strong>
                <Pill tone={current.summary.status === 'Completed' ? 'ok' : 'err'}>{current.summary.status}</Pill>
                <span className="text-xs st-mute">{t.po_simSource}: {envelope.baselineSource}</span>
              </div>

              <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <MetricTile label={`Î” ${t.po_lateCount}`} value={signedDelta(comparison.lateCountDelta)} />
                <MetricTile label={`Î” ${t.po_makespan}`} value={<span>{signedDelta(comparison.makespanDelta)} <small>{t.po_minUnit}</small></span>} />
                <MetricTile label={`Î” ${t.po_scheduled}`} value={signedDelta(comparison.scheduledDelta)} />
                <MetricTile label={`Î” ${t.po_unscheduled}`} value={signedDelta(comparison.unscheduledDelta)} />
              </div>

              <div className="min-w-0 overflow-x-auto">
                <table className="w-full min-w-[420px] border-collapse text-sm">
                  <caption className="sr-only">{t.po_metrics}</caption>
                  <thead>
                    <tr className="border-b border-[var(--border)] text-xs st-mute">
                      <th scope="col" className="px-2 py-2 text-start">{t.po_metrics}</th>
                      <th scope="col" className="px-2 py-2 text-start">{t.po_simBaseline}</th>
                      <th scope="col" className="px-2 py-2 text-start">{t.po_simScenario}</th>
                      <th scope="col" className="px-2 py-2 text-start">{t.po_simDelta}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {metricRows.map((row) => (
                      <tr key={row.key} className="border-b border-[var(--border)]">
                        <th scope="row" className="px-2 py-2 text-start font-medium">{row.label}</th>
                        <td className="px-2 py-2 tnum">{row.baseline}</td>
                        <td className="px-2 py-2 tnum">{row.scenario}</td>
                        <td className="px-2 py-2 font-semibold tnum">{row.delta}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              <div>
                <h3 className="mb-2 text-sm font-semibold">{t.po_simConflicts}</h3>
                {comparison.resourceConflicts.length === 0 ? <p className="text-xs st-mute">{t.po_none}</p> : (
                  <ul className="flex flex-col gap-1.5">
                    {comparison.resourceConflicts.map((line, index) => (
                      <li key={index} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-xs" dir="auto">
                        {line}
                      </li>
                    ))}
                  </ul>
                )}
              </div>

              {comparison.displacedTaskTitles.length > 0 ? (
                <div>
                  <h3 className="mb-1.5 text-sm font-semibold">{t.po_simDisplaced}</h3>
                  <div className="flex flex-wrap gap-1.5">
                    {comparison.displacedTaskTitles.map((title, index) => (
                      <Pill key={`${title}-${index}`} tone="warn">{title}</Pill>
                    ))}
                  </div>
                </div>
              ) : null}

              <div>
                <h3 className="mb-2 text-sm font-semibold">{t.po_affectedTasks}</h3>
                {comparison.affectedTasks.length === 0 ? <Empty>{t.po_simNoAffected}</Empty> : (
                  <ul className="flex flex-col gap-2">
                    {comparison.affectedTasks.map((change) => (
                      <li key={change.taskId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <strong className="text-sm">{change.taskTitle}</strong>
                          <Pill tone="info">{label(dict, simulationChangeKey(change.changeType), change.changeType)}</Pill>
                          <span className="text-xs st-mute">{change.caseNumber}</span>
                        </div>
                        <div className="mt-1.5 grid gap-1 text-xs sm:grid-cols-2">
                          <p className="min-w-0">
                            <span className="st-mute">{t.po_simBaseline}: </span>
                            {change.before
                              ? formatAllocationSummary(change.before, lang)
                              : change.afterUnscheduled
                                ? label(dict, unscheduledReasonKey(change.afterUnscheduled.code), change.afterUnscheduled.code)
                                : t.po_none}
                          </p>
                          <p className="min-w-0">
                            <span className="st-mute">{t.po_simScenario}: </span>
                            {change.after
                              ? formatAllocationSummary(change.after, lang)
                              : change.afterUnscheduled
                                ? `${label(dict, unscheduledReasonKey(change.afterUnscheduled.code), change.afterUnscheduled.code)} — ${change.afterUnscheduled.detail}`
                                : t.po_none}
                          </p>
                        </div>
                        <p className="mt-1 text-xs leading-5" dir="auto">{change.impact}</p>
                      </li>
                    ))}
                  </ul>
                )}
              </div>

              {envelope.scenarioResult.unscheduled.length > 0 ? (
                <div>
                  <h3 className="mb-1.5 text-sm font-semibold">{t.po_unscheduledTitle}</h3>
                  <ul className="flex flex-col gap-1.5">
                    {envelope.scenarioResult.unscheduled.map((item) => (
                      <li key={item.taskId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-xs">
                        <span className="font-semibold">{item.taskTitle}</span>
                        {' Â· '}<span>{label(dict, unscheduledReasonKey(item.code), item.code)}</span>
                        {' — '}<span dir="auto">{item.detail}</span>
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}

              <p className="text-xs leading-5 st-mute">{t.po_simComparisonHint}</p>
            </div>
          )}
        </Section>
      </div>
    </div>
  );
}
