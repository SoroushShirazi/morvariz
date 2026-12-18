// Module 05: production backlog tab with live filters, material readiness,
// required resources and delegated task hold (ProductionService).

import { useMemo, useState } from 'react';
import { Lock, Search } from 'lucide-react';
import { api } from '../../api/client';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TableCaption, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatDateOnly } from '../../i18n/format';
import { localeOf } from '../../i18n/lang';
import type { ApiState, PlanningBacklogView, PlanningTaskView } from './optimizationTypes';
import {
  DurationText, FieldError, InlineNotice, label,
} from './optimizationBits';
import {
  blockedCodeKey, durationSourceKey, filterBacklog, materialReadinessKey,
} from './optimizationUi';

interface Props {
  orgId: string;
  backlog: ApiState<PlanningBacklogView>;
  canHold: boolean;
  onChanged: () => void;
}

export function PlanningBacklogTab({ orgId, backlog, canHold, onChanged }: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('all');
  const [priority, setPriority] = useState('all');
  const [material, setMaterial] = useState('all');
  const [holdTask, setHoldTask] = useState<PlanningTaskView | null>(null);
  const [holdReason, setHoldReason] = useState('');
  const [holdBusy, setHoldBusy] = useState(false);
  const [holdError, setHoldError] = useState<unknown>(null);
  const [notice, setNotice] = useState('');
  const [touched, setTouched] = useState(false);

  const items = useMemo(
    () => filterBacklog(backlog.data?.items ?? [], { search, status, priority, material }),
    [backlog.data, search, status, priority, material],
  );

  const statusLabel = (value: string) => label(dict, `po_taskStatus_${value}`, value);
  const priorityLabel = (value: string) => label(dict, `po_priority_${value}`, value);

  function openHold(task: PlanningTaskView) {
    setHoldTask(task);
    setHoldReason('');
    setHoldError(null);
    setTouched(false);
  }

  async function submitHold() {
    if (!holdTask) return;
    setTouched(true);
    const reason = holdReason.trim();
    if (reason.length < 1) return;
    setHoldBusy(true);
    setHoldError(null);
    try {
      await api(`/orgs/${orgId}/production/planning/tasks/${holdTask.taskId}/hold`, {
        method: 'POST',
        body: JSON.stringify({ reason, expectedRowVersion: null }),
      });
      setHoldTask(null);
      setHoldReason('');
      setNotice(t.po_holdSuccess);
      backlog.refresh();
      onChanged();
    } catch (cause) {
      setHoldError(cause);
    } finally {
      setHoldBusy(false);
    }
  }

  if (backlog.loading && !backlog.data) {
    return <Section title={t.po_backlogTitle}><Skeleton lines={8} /></Section>;
  }
  if (!backlog.data) {
    return (
      <Section title={t.po_backlogTitle}>
        <ErrorBox error={backlog.error} onRetry={backlog.refresh} />
      </Section>
    );
  }

  const materialsCell = (task: PlanningTaskView) => {
    if (task.materialRequirements.length === 0) {
      return <span className="text-xs st-faint">{label(dict, materialReadinessKey('none'))}</span>;
    }
    return (
      <ul className="flex max-w-xs flex-col gap-1">
        {task.materialRequirements.map((req) => (
          <li key={req.itemId} className="flex flex-wrap items-center gap-1 text-xs">
            <span className="font-medium">{req.name}</span>
            <span className="tnum st-mute">
              {req.requiredQuantity} {req.unit}
            </span>
            {req.covered ? (
              <Pill tone="ok">{t.po_material_ready}</Pill>
            ) : (
              <Pill tone="err" >
                {t.po_shortBy
                  .split('{qty}').join(String(Math.max(0, req.requiredQuantity - req.availableQuantity).toLocaleString(localeOf(lang), { maximumFractionDigits: 4 })))
                  .split('{unit}').join(req.unit)}
              </Pill>
            )}
          </li>
        ))}
      </ul>
    );
  };

  const resourcesCell = (task: PlanningTaskView) => (
    <div className="flex flex-wrap gap-1">
      {task.requiredWorkcellName ? <Pill tone="mute">{t.po_workcell}: {task.requiredWorkcellName}</Pill> : null}
      {task.requiredEquipmentName ? <Pill tone="mute">{t.po_equipment}: {task.requiredEquipmentName}</Pill> : null}
      {task.requiredSkillName ? <Pill tone="info">{t.po_skill}: {task.requiredSkillName}</Pill> : null}
      {task.blockedCode ? (
        <Pill tone="err">{label(dict, blockedCodeKey(task.blockedCode), task.blockedCode)}</Pill>
      ) : null}
    </div>
  );

  const holdEnabled = canHold && holdReason.trim().length > 0 && !holdBusy;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <Section
        title={t.po_backlogTitle}
        hint={t.po_backlogHint}
        action={<Pill tone="info">{items.length} / {backlog.data.total}</Pill>}
      >
        {notice ? <div className="mb-3"><InlineNotice>{notice}</InlineNotice></div> : null}
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label={t.po_search}>
            <div className="relative">
              <Search size={15} aria-hidden="true" className="pointer-events-none absolute inset-y-0 start-3 my-auto st-faint" />
              <TextInput value={search} onChange={(e) => setSearch(e.target.value)}
                placeholder={t.po_search} className="ps-9" />
            </div>
          </Field>
          <Field label={t.po_filterStatus}>
            <Select value={status} onChange={(e) => setStatus(e.target.value)}>
              <option value="all">{t.po_filterAny}</option>
              {['Open', 'Blocked'].map((value) => (
                <option key={value} value={value}>{statusLabel(value)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.po_filterPriority}>
            <Select value={priority} onChange={(e) => setPriority(e.target.value)}>
              <option value="all">{t.po_filterAny}</option>
              {['Urgent', 'High', 'Normal', 'Low'].map((value) => (
                <option key={value} value={value}>{priorityLabel(value)}</option>
              ))}
            </Select>
          </Field>
          <Field label={t.po_filterMaterial}>
            <Select value={material} onChange={(e) => setMaterial(e.target.value)}>
              <option value="all">{t.po_filterAny}</option>
              {['ready', 'shortage', 'none'].map((value) => (
                <option key={value} value={value}>{label(dict, materialReadinessKey(value))}</option>
              ))}
            </Select>
          </Field>
        </div>

        {items.length === 0 ? (
          <div className="mt-4"><Empty>{t.po_noTasks}</Empty></div>
        ) : (
          <>
            <div className="mt-4 hidden min-w-0 overflow-x-auto md:block">
              <table className="w-full min-w-[960px] border-collapse text-start text-sm">
                <TableCaption>{t.po_backlogTitle}</TableCaption>
                <thead>
                  <tr className="border-b border-[var(--border)] text-start text-xs st-mute">
                    <th scope="col" className="px-2 py-2 text-start">{t.po_task}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_status}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_priority}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_due}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_assigned}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_workcell} / {t.po_equipment}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_materials}</th>
                    <th scope="col" className="px-2 py-2 text-start">{t.po_minutes}</th>
                    {canHold ? <th scope="col" className="px-2 py-2 text-start">{t.po_holdTask}</th> : null}
                  </tr>
                </thead>
                <tbody>
                  {items.map((task) => (
                    <tr key={task.taskId} className="border-b border-[var(--border)] align-top">
                      <td className="px-2 py-2.5">
                        <div className="font-medium">{task.title}</div>
                        <div className="text-xs st-mute">{task.caseNumber}{task.operationName ? ` · ${task.operationName}` : ''}</div>
                        {task.statusNote ? <div className="mt-1 text-xs st-mute">{task.statusNote}</div> : null}
                      </td>
                      <td className="px-2 py-2.5">
                        <Pill tone={task.status === 'Blocked' ? 'err' : 'info'}>{statusLabel(task.status)}</Pill>
                        {task.isOverdue ? <div className="mt-1"><Pill tone="err">{t.po_overdue}</Pill></div> : null}
                      </td>
                      <td className="px-2 py-2.5">
                        <Pill tone={task.priority === 'Urgent' ? 'err' : task.priority === 'High' ? 'warn' : 'mute'}>
                          {priorityLabel(task.priority)}
                        </Pill>
                      </td>
                      <td className="px-2 py-2.5 text-xs tnum">
                        {task.dueDate ? formatDateOnly(task.dueDate, lang) : t.po_none}
                      </td>
                      <td className="px-2 py-2.5 text-xs">
                        {task.assignedName ?? (task.assignedMembershipId ? task.assignedMembershipId.slice(0, 8) : t.po_unassigned)}
                      </td>
                      <td className="px-2 py-2.5">{resourcesCell(task)}</td>
                      <td className="px-2 py-2.5">{materialsCell(task)}</td>
                      <td className="px-2 py-2.5 text-xs tnum">
                        <DurationText minutes={task.effectiveMinutes ?? task.plannedMinutes ?? 0} />
                        <div className="mt-1 st-faint">{label(dict, durationSourceKey(task.durationSource), task.durationSource)}</div>
                      </td>
                      {canHold ? (
                        <td className="px-2 py-2.5">
                          <SecondaryButton type="button" onClick={() => openHold(task)}
                            disabled={task.status === 'Blocked'} title={task.status === 'Blocked' ? t.po_blocked : undefined}>
                            <Lock size={14} aria-hidden="true" />{t.po_holdTask}
                          </SecondaryButton>
                        </td>
                      ) : null}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <ul className="mt-4 flex flex-col gap-2.5 md:hidden">
              {items.map((task) => (
                <li key={task.taskId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                  <div className="flex flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0">
                      <div className="text-sm font-semibold">{task.title}</div>
                      <div className="text-xs st-mute">{task.caseNumber}{task.operationName ? ` · ${task.operationName}` : ''}</div>
                    </div>
                    <div className="flex flex-wrap gap-1">
                      <Pill tone={task.status === 'Blocked' ? 'err' : 'info'}>{statusLabel(task.status)}</Pill>
                      <Pill tone={task.priority === 'Urgent' ? 'err' : task.priority === 'High' ? 'warn' : 'mute'}>
                        {priorityLabel(task.priority)}
                      </Pill>
                    </div>
                  </div>
                  <dl className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1 text-xs">
                    <div><dt className="st-mute">{t.po_due}</dt><dd className="tnum">{task.dueDate ? formatDateOnly(task.dueDate, lang) : t.po_none}</dd></div>
                    <div><dt className="st-mute">{t.po_assigned}</dt><dd>{task.assignedName ?? t.po_unassigned}</dd></div>
                    <div><dt className="st-mute">{t.po_minutes}</dt><dd><DurationText minutes={task.effectiveMinutes ?? task.plannedMinutes ?? 0} /></dd></div>
                    <div><dt className="st-mute">{t.po_materialReadiness}</dt><dd>{label(dict, materialReadinessKey(task.materialReadiness))}</dd></div>
                  </dl>
                  <div className="mt-2 flex flex-wrap gap-1">{resourcesCell(task)}</div>
                  {task.materialRequirements.length > 0 ? (
                    <div className="mt-2">{materialsCell(task)}</div>
                  ) : null}
                  {task.statusNote ? <p className="mt-2 text-xs st-mute">{task.statusNote}</p> : null}
                  {canHold ? (
                    <div className="mt-2.5">
                      <SecondaryButton type="button" onClick={() => openHold(task)}
                        disabled={task.status === 'Blocked'} className="w-full">
                        <Lock size={14} aria-hidden="true" />{t.po_holdTask}
                      </SecondaryButton>
                    </div>
                  ) : null}
                </li>
              ))}
            </ul>
          </>
        )}
      </Section>

      {holdTask ? (
        <Dialog title={t.po_holdTitle} onClose={() => setHoldTask(null)}>
          <div className="flex flex-col gap-3">
            <p className="text-sm font-medium">{holdTask.title} · {holdTask.caseNumber}</p>
            <p className="text-xs leading-5 st-mute">{t.po_holdHint}</p>
            <Field label={t.po_holdReason}>
              <TextArea value={holdReason} autoFocus maxLength={2000}
                aria-invalid={touched && holdReason.trim().length === 0}
                onChange={(e) => setHoldReason(e.target.value)}
                placeholder={t.po_holdReason} />
            </Field>
            {touched && holdReason.trim().length === 0 ? <FieldError>{t.po_errHoldReason}</FieldError> : null}
            {holdError ? <ErrorBox error={holdError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setHoldTask(null)} disabled={holdBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void submitHold()} disabled={!holdEnabled}>
                {holdBusy ? t.po_saving : t.po_holdConfirm}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
