// Module 05: resources, capacity, calendars, manual unavailability and
// routing/version administration. Configuration writes stay explicit and
// server-validated; planning reads never mutate execution or inventory.

import { useEffect, useMemo, useState } from 'react';
import { CalendarDays, Gauge, Plus, Save, Trash2, Wrench } from 'lucide-react';
import { api } from '../../api/client';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextInput,
} from '../ui';
import { DateTimeInput } from '../DateTimeInput';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import type {
  ApiState, AppliedRoutingView, CalendarView, PlanningBacklogView, PlanningResourcesView,
  ProductionCapacityView, ResourceUnavailabilityView, RoutingDetailsView, RoutingSummaryView,
} from './optimizationTypes';
import { FieldError, InlineNotice, UtilBar, label } from './optimizationBits';
import { fromLocalDateTimeInput, formatMinutes } from './optimizationUi';

interface Props {
  orgId: string;
  resources: ApiState<PlanningResourcesView>;
  capacity: ApiState<ProductionCapacityView>;
  calendars: ApiState<CalendarView[]>;
  unavailability: ApiState<ResourceUnavailabilityView[]>;
  routings: ApiState<RoutingSummaryView[]>;
  backlog: ApiState<PlanningBacklogView>;
  canManage: boolean;
  onChanged: () => void;
}

interface OperationDraft {
  key: string;
  name: string;
  minutes: string;
  setup: string;
  cleanup: string;
  workcellId: string;
  equipmentId: string;
  skillId: string;
  priority: string;
  predecessors: string;
  canInterrupt: boolean;
  requiresTechnician: boolean;
  qualityCheckpoint: boolean;
}

function emptyOperation(): OperationDraft {
  return {
    key: '', name: '', minutes: '30', setup: '0', cleanup: '0',
    workcellId: '', equipmentId: '', skillId: '', priority: 'Normal',
    predecessors: '', canInterrupt: false, requiresTechnician: true, qualityCheckpoint: false,
  };
}

function minutesToTime(value?: number | null): string {
  if (value === null || value === undefined) return '';
  const h = Math.floor(value / 60);
  const m = value % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

function timeToMinutes(value: string): number | null {
  if (!value) return null;
  const [h, m] = value.split(':').map(Number);
  if (!Number.isFinite(h) || !Number.isFinite(m)) return null;
  return h * 60 + m;
}

export function PlanningResourcesTab({
  orgId, resources, capacity, calendars, unavailability, routings, backlog,
  canManage, onChanged,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const [notice, setNotice] = useState('');

  // Workcell capacity profile dialog
  const [profileCell, setProfileCell] = useState<PlanningResourcesView['workcells'][number] | null>(null);
  const [profileCapacity, setProfileCapacity] = useState('1');
  const [profileUnit, setProfileUnit] = useState('parallel-slots');
  const [profileNotes, setProfileNotes] = useState('');
  const [profileBusy, setProfileBusy] = useState(false);
  const [profileError, setProfileError] = useState<unknown>(null);
  const [profileTouched, setProfileTouched] = useState(false);

  // Calendar dialog
  const [calendarOpen, setCalendarOpen] = useState(false);
  const [calendarEdit, setCalendarEdit] = useState<CalendarView | null>(null);
  const [calendarName, setCalendarName] = useState('');
  const [timeZone, setTimeZone] = useState('UTC');
  const [calendarDays, setCalendarDays] = useState<number[]>([1, 2, 3, 4, 5]);
  const [shiftStart, setShiftStart] = useState('08:00');
  const [shiftEnd, setShiftEnd] = useState('17:00');
  const [breakEnabled, setBreakEnabled] = useState(false);
  const [breakStart, setBreakStart] = useState('12:00');
  const [breakEnd, setBreakEnd] = useState('13:00');
  const [calendarBusy, setCalendarBusy] = useState(false);
  const [calendarError, setCalendarError] = useState<unknown>(null);
  const [calendarInvalid, setCalendarInvalid] = useState('');

  // Unavailability
  const [unKind, setUnKind] = useState('Workcell');
  const [unResource, setUnResource] = useState('');
  const [unFrom, setUnFrom] = useState('');
  const [unTo, setUnTo] = useState('');
  const [unReason, setUnReason] = useState('');
  const [unBusy, setUnBusy] = useState(false);
  const [unError, setUnError] = useState<unknown>(null);
  const [unInvalid, setUnInvalid] = useState('');

  // Routings
  const [selectedRoutingId, setSelectedRoutingId] = useState<string | null>(null);
  const [routingDetail, setRoutingDetail] = useState<RoutingDetailsView | null>(null);
  const [routingLoading, setRoutingLoading] = useState(false);
  const [routingError, setRoutingError] = useState<unknown>(null);
  const [routingNotice, setRoutingNotice] = useState('');
  const [routingBusy, setRoutingBusy] = useState(false);
  const [createOpen, setCreateOpen] = useState(false);
  const [rCode, setRCode] = useState('');
  const [rName, setRName] = useState('');
  const [rCategory, setRCategory] = useState('Crown');
  const [rDescription, setRDescription] = useState('');
  const [rOps, setROps] = useState<OperationDraft[]>([emptyOperation()]);
  const [rInvalid, setRInvalid] = useState('');
  const [rError, setRError] = useState<unknown>(null);
  const [applyCaseId, setApplyCaseId] = useState('');
  const [applyRoutingId, setApplyRoutingId] = useState('');
  const [applyConfirm, setApplyConfirm] = useState(false);
  const [applyBusy, setApplyBusy] = useState(false);
  const [applyError, setApplyError] = useState<unknown>(null);
  const [applyResult, setApplyResult] = useState<AppliedRoutingView | null>(null);

  const workcells = resources.data?.workcells ?? [];
  const equipmentList = resources.data?.equipment ?? [];
  const technicians = resources.data?.technicians ?? [];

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

  const publishedRoutings = (routings.data ?? []).filter((r) => r.status === 'Published');

  const unResourceOptions = unKind === 'Workcell'
    ? workcells.map((w) => ({ id: w.workcellId, name: w.name }))
    : unKind === 'Equipment'
      ? equipmentList.map((e) => ({ id: e.equipmentId, name: e.name }))
      : technicians.map((tech) => ({ id: tech.membershipId, name: tech.displayName }));

  useEffect(() => {
    if (!unResourceOptions.some((r) => r.id === unResource)) {
      setUnResource(unResourceOptions[0]?.id ?? '');
    }
  }, [unKind, resources.data]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    if (!selectedRoutingId) {
      setRoutingDetail(null);
      return;
    }
    let cancelled = false;
    setRoutingLoading(true);
    setRoutingError(null);
    api<RoutingDetailsView>(`/orgs/${orgId}/production/routings/${selectedRoutingId}`)
      .then((detail) => { if (!cancelled) setRoutingDetail(detail); })
      .catch((cause) => { if (!cancelled) setRoutingError(cause); })
      .finally(() => { if (!cancelled) setRoutingLoading(false); });
    return () => { cancelled = true; };
  }, [orgId, selectedRoutingId, routings.data]);

  function openProfile(cell: PlanningResourcesView['workcells'][number]) {
    setProfileCell(cell);
    setProfileCapacity(String(cell.capacity));
    setProfileUnit(cell.capacityUnit || 'parallel-slots');
    setProfileNotes(cell.profileNotes ?? '');
    setProfileError(null);
    setProfileTouched(false);
  }

  async function saveProfile() {
    if (!profileCell) return;
    setProfileTouched(true);
    setProfileError(null);
    const cap = Number(profileCapacity);
    if (!Number.isInteger(cap) || cap < 1 || cap > 20) return;
    setProfileBusy(true);
    try {
      await api(`/orgs/${orgId}/production/workcells/${profileCell.workcellId}/profile`, {
        method: 'PUT',
        body: JSON.stringify({ capacity: cap, capacityUnit: profileUnit.trim() || 'parallel-slots', notes: profileNotes.trim() || null }),
      });
      setProfileCell(null);
      setNotice(t.po_profileSaved);
      resources.refresh();
      capacity.refresh();
      onChanged();
    } catch (cause) {
      setProfileError(cause);
    } finally {
      setProfileBusy(false);
    }
  }

  function openCalendar(calendar: CalendarView | null) {
    setCalendarEdit(calendar);
    setCalendarName(calendar?.name ?? '');
    setTimeZone(calendar?.timeZoneId ?? 'UTC');
    const firstShift = calendar?.shifts[0];
    setCalendarDays(calendar ? Array.from(new Set(calendar.shifts.map((s) => s.dayOfWeek))) : [1, 2, 3, 4, 5]);
    setShiftStart(minutesToTime(firstShift?.startMinute ?? 480));
    setShiftEnd(minutesToTime(firstShift?.endMinute ?? 1020));
    setBreakEnabled(Boolean(firstShift?.breakStartMinute !== null && firstShift?.breakStartMinute !== undefined));
    setBreakStart(minutesToTime(firstShift?.breakStartMinute ?? 720));
    setBreakEnd(minutesToTime(firstShift?.breakEndMinute ?? 780));
    setCalendarError(null);
    setCalendarInvalid('');
    setCalendarOpen(true);
  }

  async function saveCalendar() {
    setCalendarError(null);
    setCalendarInvalid('');
    const start = timeToMinutes(shiftStart);
    const end = timeToMinutes(shiftEnd);
    const bStart = breakEnabled ? timeToMinutes(breakStart) : null;
    const bEnd = breakEnabled ? timeToMinutes(breakEnd) : null;
    if (calendarName.trim().length < 1 || timeZone.trim().length < 1 || calendarDays.length === 0
      || start === null || end === null || end <= start || start < 0 || end > 1440
      || (breakEnabled && (bStart === null || bEnd === null || bStart < start || bEnd > end || bEnd <= bStart))) {
      setCalendarInvalid(t.po_errCalendar);
      return;
    }
    setCalendarBusy(true);
    try {
      const payload = {
        branchId: calendarEdit?.branchId ?? null,
        scopeKind: calendarEdit?.scopeKind ?? 'Organization',
        scopeId: calendarEdit?.scopeId ?? null,
        name: calendarName.trim(),
        timeZoneId: timeZone.trim(),
        isActive: true,
        shifts: calendarDays.map((day) => ({
          dayOfWeek: day, startMinute: start, endMinute: end,
          breakStartMinute: bStart, breakEndMinute: bEnd,
        })),
        exceptions: (calendarEdit?.exceptions ?? []).map((e) => ({
          date: e.date, kind: e.kind, startMinute: e.startMinute, endMinute: e.endMinute,
          breakStartMinute: e.breakStartMinute, breakEndMinute: e.breakEndMinute, reason: e.reason ?? null,
        })),
      };
      if (calendarEdit) {
        await api(`/orgs/${orgId}/production/calendars/${calendarEdit.calendarId}`, {
          method: 'PUT', body: JSON.stringify(payload),
        });
      } else {
        await api(`/orgs/${orgId}/production/calendars`, {
          method: 'POST', body: JSON.stringify(payload),
        });
      }
      setCalendarOpen(false);
      setNotice(t.po_calendarSaved);
      calendars.refresh();
      resources.refresh();
      onChanged();
    } catch (cause) {
      setCalendarError(cause);
    } finally {
      setCalendarBusy(false);
    }
  }

  async function addUnavailability() {
    setUnError(null);
    setUnInvalid('');
    const startUtc = fromLocalDateTimeInput(unFrom);
    const endUtc = fromLocalDateTimeInput(unTo);
    if (!unResource || !startUtc || !endUtc || endUtc <= startUtc || unReason.trim().length < 3) {
      setUnInvalid(t.po_errUnavailability);
      return;
    }
    setUnBusy(true);
    try {
      await api(`/orgs/${orgId}/production/unavailability`, {
        method: 'POST',
        body: JSON.stringify({
          resourceKind: unKind, resourceId: unResource, startUtc, endUtc, reason: unReason.trim(),
        }),
      });
      setUnReason('');
      setNotice(t.po_unavailableAdded);
      unavailability.refresh();
      resources.refresh();
      onChanged();
    } catch (cause) {
      setUnError(cause);
    } finally {
      setUnBusy(false);
    }
  }

  async function removeUnavailability(blockId: string) {
    setUnError(null);
    try {
      await api(`/orgs/${orgId}/production/unavailability/${blockId}`, { method: 'DELETE' });
      unavailability.refresh();
      resources.refresh();
      onChanged();
    } catch (cause) {
      setUnError(cause);
    }
  }

  async function publishRouting() {
    if (!routingDetail) return;
    setRoutingBusy(true);
    setRoutingError(null);
    setRoutingNotice('');
    try {
      await api(`/orgs/${orgId}/production/routings/${routingDetail.routingId}/publish`, { method: 'POST' });
      setRoutingNotice(t.po_routingPublished);
      routings.refresh();
      setSelectedRoutingId(routingDetail.routingId);
      backendRefreshRouting(routingDetail.routingId);
    } catch (cause) {
      setRoutingError(cause);
    } finally {
      setRoutingBusy(false);
    }
  }

  async function archiveRouting() {
    if (!routingDetail) return;
    setRoutingBusy(true);
    setRoutingError(null);
    setRoutingNotice('');
    try {
      await api(`/orgs/${orgId}/production/routings/${routingDetail.routingId}/archive`, { method: 'POST' });
      setRoutingNotice(t.po_routingArchived);
      routings.refresh();
      backendRefreshRouting(routingDetail.routingId);
    } catch (cause) {
      setRoutingError(cause);
    } finally {
      setRoutingBusy(false);
    }
  }

  function backendRefreshRouting(routingId: string) {
    setRoutingLoading(true);
    api<RoutingDetailsView>(`/orgs/${orgId}/production/routings/${routingId}`)
      .then((detail) => setRoutingDetail(detail))
      .catch((cause) => setRoutingError(cause))
      .finally(() => setRoutingLoading(false));
  }

  function openCreateRouting() {
    setRCode('');
    setRName('');
    setRCategory('Crown');
    setRDescription('');
    setROps([emptyOperation()]);
    setRInvalid('');
    setRError(null);
    setCreateOpen(true);
  }

  function patchOp(index: number, patch: Partial<OperationDraft>) {
    setROps((list) => list.map((op, i) => i === index ? { ...op, ...patch } : op));
  }

  async function createRouting() {
    setRInvalid('');
    setRError(null);
    const keys = new Set<string>();
    let valid = rCode.trim().length >= 2 && rName.trim().length >= 2
      && rCategory.trim().length >= 1 && rOps.length > 0;
    for (const op of rOps) {
      const key = op.key.trim();
      const minutes = Number(op.minutes);
      const setup = Number(op.setup || '0');
      const cleanup = Number(op.cleanup || '0');
      if (key.length < 1 || keys.has(key.toLowerCase()) || op.name.trim().length < 1
        || !Number.isInteger(minutes) || minutes < 1 || minutes > 1440
        || !Number.isInteger(setup) || setup < 0 || setup > 480
        || !Number.isInteger(cleanup) || cleanup < 0 || cleanup > 480) {
        valid = false;
      }
      keys.add(key.toLowerCase());
    }
    if (!valid) {
      setRInvalid(t.po_errRouting);
      return;
    }
    setRoutingBusy(true);
    try {
      const payload = {
        code: rCode.trim().toUpperCase(),
        name: rName.trim(),
        productCategory: rCategory.trim(),
        description: rDescription.trim() || null,
        operations: rOps.map((op) => ({
          key: op.key.trim(),
          name: op.name.trim(),
          description: null,
          requiredWorkcellId: op.workcellId || null,
          requiredWorkcellCategory: null,
          requiredEquipmentId: op.equipmentId || null,
          requiredSkillId: op.skillId || null,
          estimatedMinutes: Number(op.minutes),
          setupMinutes: Number(op.setup || '0'),
          cleanupMinutes: Number(op.cleanup || '0'),
          canInterrupt: op.canInterrupt,
          requiresTechnician: op.requiresTechnician,
          priority: op.priority || null,
          qualityCheckpoint: op.qualityCheckpoint,
          predecessorKeys: op.predecessors.split(',').map((x) => x.trim()).filter(Boolean),
          materials: null,
        })),
      };
      const created = await api<RoutingDetailsView>(`/orgs/${orgId}/production/routings`, {
        method: 'POST', body: JSON.stringify(payload),
      });
      setCreateOpen(false);
      setNotice(t.po_routingSaved);
      routings.refresh();
      setSelectedRoutingId(created.routingId);
      backendRefreshRouting(created.routingId);
    } catch (cause) {
      setRError(cause);
    } finally {
      setRoutingBusy(false);
    }
  }

  async function applyRouting() {
    setApplyError(null);
    setApplyResult(null);
    const caseId = applyCaseId.trim();
    if (!/^[0-9a-fA-F-]{36}$/.test(caseId)) {
      setApplyError(new Error(t.po_errCase));
      return;
    }
    setApplyBusy(true);
    try {
      const applied = await api<AppliedRoutingView>(`/orgs/${orgId}/production/cases/${caseId}/routing`, {
        method: 'POST',
        body: JSON.stringify({
          routingId: applyRoutingId || null, routingVersionId: null,
          confirmManualTasksExist: applyConfirm ? true : null,
        }),
      });
      setApplyResult(applied);
      onChanged();
    } catch (cause) {
      setApplyError(cause);
    } finally {
      setApplyBusy(false);
    }
  }

  if (resources.loading && !resources.data) {
    return <Section title={t.po_resTitle}><Skeleton lines={8} /></Section>;
  }
  if (!resources.data) {
    return (
      <Section title={t.po_resTitle}>
        <ErrorBox error={resources.error} onRetry={resources.refresh} />
      </Section>
    );
  }

  const resourceData = resources.data;
  const capacityCells = new Map((capacity.data?.workcells ?? []).map((row) => [row.workcellId, row]));
  const profileCap = Number(profileCapacity);
  const profileValid = Number.isInteger(profileCap) && profileCap >= 1 && profileCap <= 20;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      {notice ? <InlineNotice>{notice}</InlineNotice> : null}

      <Section title={t.po_capacity} hint={t.po_capacityHint} action={<Gauge size={16} aria-hidden="true" />}>
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {resourceData.workcells.map((cell) => {
            const cap = capacityCells.get(cell.workcellId);
            const pct = cap?.plannedUtilizationPercent ?? cell.plannedUtilizationPercent;
            const available = cap?.availableMinutes ?? cell.availableMinutesInWindow;
            const planned = cap?.plannedMinutes ?? cell.plannedMinutesInWindow;
            const remaining = cap?.remainingMinutes ?? Math.max(0, available - planned);
            return (
              <article key={cell.workcellId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <h3 className="truncate text-sm font-semibold">{cell.name}</h3>
                    <p className="text-xs st-mute">
                      {cell.category ?? t.po_none} Â· {cell.capacity} {t.po_slots}
                    </p>
                  </div>
                  {canManage ? (
                    <SecondaryButton type="button" onClick={() => openProfile(cell)}>
                      <Save size={14} aria-hidden="true" />{t.po_editCapacity}
                    </SecondaryButton>
                  ) : null}
                </div>
                <div className="mt-2"><UtilBar percent={pct} name={cell.name} /></div>
                <div className="mt-1.5 grid grid-cols-2 gap-x-3 gap-y-0.5 text-xs st-mute tnum">
                  <span>{t.po_available}: {formatMinutes(available, t.po_minUnit)}</span>
                  <span>{t.po_planned}: {formatMinutes(planned, t.po_minUnit)}</span>
                  <span>{t.po_remaining}: {formatMinutes(remaining, t.po_minUnit)}</span>
                  <span>{t.po_calendarSource}: {label(dict, `po_source_${cell.effectiveCalendarSource === 'fallback-8x5-utc' ? 'fallback' : cell.effectiveCalendarSource.replace('branch-default', 'branch').replace('organization-default', 'org').replace('workcell', 'workcell')}`, cell.effectiveCalendarSource)}</span>
                </div>
                {cell.effectiveCalendar ? (
                  <p className="mt-1 text-xs st-mute">{t.po_effectiveCalendar}: {cell.effectiveCalendar.name} ({cell.effectiveCalendar.timeZoneId})</p>
                ) : (
                  <p className="mt-1 text-xs st-mute">{t.po_noCalendar}</p>
                )}
                {cell.equipmentNames.length > 0 ? (
                  <p className="mt-1 text-xs st-mute">{t.po_equipment}: {cell.equipmentNames.join(', ')}</p>
                ) : null}
              </article>
            );
          })}
        </div>

        <div className="mt-4 grid gap-4 lg:grid-cols-2">
          <div className="min-w-0">
            <h3 className="mb-2 text-sm font-semibold">{t.po_equipmentRes}</h3>
            {resourceData.equipment.length === 0 ? <Empty>{t.po_none}</Empty> : (
              <ul className="flex flex-col gap-2">
                {resourceData.equipment.map((eq) => (
                  <li key={eq.equipmentId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <strong className="text-sm">{eq.name}</strong>
                      <Pill tone={eq.available ? 'ok' : 'err'}>
                        {eq.available ? t.po_availableNow : t.po_unavailableNow}
                      </Pill>
                    </div>
                    <p className="mt-1 text-xs st-mute">
                      {eq.workcellNames.join(', ') || t.po_none} Â· {t.po_planned}: {formatMinutes(eq.plannedMinutesInWindow, t.po_minUnit)}
                    </p>
                    {eq.blockingReasons.length > 0 ? (
                      <p className="mt-1 text-xs text-[var(--err)]" dir="auto">{t.po_reasons}: {eq.blockingReasons.join('; ')}</p>
                    ) : null}
                    {eq.calendar ? (
                      <p className="mt-1 text-xs st-mute">{t.po_effectiveCalendar}: {eq.calendar.name}</p>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div className="min-w-0">
            <h3 className="mb-2 text-sm font-semibold">{t.po_technicians}</h3>
            {resourceData.technicians.length === 0 ? <Empty>{t.po_none}</Empty> : (
              <ul className="flex flex-col gap-2">
                {resourceData.technicians.map((tech) => (
                  <li key={tech.membershipId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <strong className="text-sm">{tech.displayName}</strong>
                      <div className="flex flex-wrap gap-1">
                        <Pill tone={tech.unavailableNow ? 'err' : 'ok'}>
                          {tech.unavailableNow ? t.po_unavailableNow : t.po_availableNow}
                        </Pill>
                        {tech.hasVerifiedSkillEvidence ? <Pill tone="info">{t.po_verifiedEvidence}</Pill> : null}
                      </div>
                    </div>
                    <p className="mt-1 text-xs st-mute">
                      {t.po_skills}: {tech.skills.join(', ') || t.po_none}
                      {' Â· '}{t.po_planned}: {formatMinutes(tech.plannedMinutesInWindow, t.po_minUnit)}
                    </p>
                    {!tech.hasVerifiedSkillEvidence ? <p className="mt-0.5 text-[0.6875rem] st-faint">{t.po_noEvidence}</p> : null}
                    {tech.unavailabilityReasons.length > 0 ? (
                      <p className="mt-1 text-xs text-[var(--warn)]" dir="auto">{t.po_reasons}: {tech.unavailabilityReasons.join('; ')}</p>
                    ) : null}
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      </Section>

      <div className="grid min-w-0 gap-4 xl:grid-cols-2">
        <Section title={t.po_calendars}
          action={canManage ? (
            <Button type="button" onClick={() => openCalendar(null)}><Plus size={14} aria-hidden="true" />{t.po_newCalendar}</Button>
          ) : undefined}>
          {(calendars.data ?? []).length === 0 ? <Empty>{t.po_noCalendar}</Empty> : (
            <ul className="flex flex-col gap-2">
              {(calendars.data ?? []).map((calendar) => (
                <li key={calendar.calendarId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="min-w-0">
                      <strong className="text-sm">{calendar.name}</strong>
                      <p className="text-xs st-mute">
                        {calendar.scopeKind} Â· {calendar.timeZoneId}
                        {' Â· '}{t.po_shiftSummary}: {calendar.shifts.length}
                        {' Â· '}{t.po_exceptionsCount}: {calendar.exceptions.length}
                      </p>
                      <p className="mt-0.5 text-[0.6875rem] st-faint">
                        {calendar.shifts.slice(0, 3).map((s) => `${label(dict, `po_day_${s.dayOfWeek}`)} ${minutesToTime(s.startMinute)}–${minutesToTime(s.endMinute)}`).join(' Â· ')}
                        {calendar.shifts.length > 3 ? ' ...' : ''}
                      </p>
                    </div>
                    {canManage ? (
                      <SecondaryButton type="button" onClick={() => openCalendar(calendar)}>
                        <CalendarDays size={14} aria-hidden="true" />{t.po_editCalendar}
                      </SecondaryButton>
                    ) : null}
                  </div>
                </li>
              ))}
            </ul>
          )}
          {resourceData.notes.length > 0 ? (
            <ul className="mt-3 flex flex-col gap-1 text-xs st-mute">
              {resourceData.notes.map((note, index) => <li key={index} dir="auto">• {note}</li>)}
            </ul>
          ) : null}
        </Section>

        <Section title={t.po_unavailability} hint={t.po_unavailabilityHint}>
          {canManage ? (
            <div className="mb-3 flex flex-col gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
              <div className="grid gap-2 sm:grid-cols-2">
                <Field label={t.po_resourceKind}>
                  <Select value={unKind} onChange={(e) => setUnKind(e.target.value)}>
                    {['Workcell', 'Equipment', 'Membership'].map((kind) => (
                      <option key={kind} value={kind}>{label(dict, `po_kind_${kind}`, kind)}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.po_resource}>
                  <Select value={unResource} onChange={(e) => setUnResource(e.target.value)}>
                    <option value="">{t.po_select}</option>
                    {unResourceOptions.map((item) => (
                      <option key={item.id} value={item.id}>{item.name}</option>
                    ))}
                  </Select>
                </Field>
              </div>
              <div className="grid gap-2 sm:grid-cols-2">
                <Field label={t.po_from}>
                  <DateTimeInput value={unFrom} onChange={(e) => setUnFrom(e.target.value)} />
                </Field>
                <Field label={t.po_to}>
                  <DateTimeInput value={unTo} onChange={(e) => setUnTo(e.target.value)} />
                </Field>
              </div>
              <Field label={t.po_reason}>
                <TextInput value={unReason} maxLength={500} onChange={(e) => setUnReason(e.target.value)} />
              </Field>
              {unInvalid ? <FieldError>{unInvalid}</FieldError> : null}
              {unError ? <ErrorBox error={unError} /> : null}
              <div>
                <Button type="button" onClick={() => void addUnavailability()} disabled={unBusy}>
                  <Plus size={14} aria-hidden="true" />{unBusy ? t.po_saving : t.po_addUnavailability}
                </Button>
              </div>
            </div>
          ) : null}
          {(unavailability.data ?? []).length === 0 ? <Empty>{t.po_noUnavailability}</Empty> : (
            <ul className="flex flex-col gap-2">
              {(unavailability.data ?? []).map((block) => (
                <li key={block.blockId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                  <div className="min-w-0">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Pill tone="warn">{label(dict, `po_kind_${block.resourceKind}`, block.resourceKind)}</Pill>
                      <strong className="text-sm">{block.resourceName ?? block.resourceId.slice(0, 8)}</strong>
                    </div>
                    <p className="mt-1 text-xs st-mute">
                      {formatDateTime(block.startUtc, lang)} – {formatDateTime(block.endUtc, lang)}
                    </p>
                    <p className="mt-0.5 text-xs" dir="auto">{block.reason}</p>
                  </div>
                  {canManage ? (
                    <SecondaryButton type="button" onClick={() => void removeUnavailability(block.blockId)}>
                      <Trash2 size={14} aria-hidden="true" />{t.po_delete}
                    </SecondaryButton>
                  ) : null}
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>

      <Section title={t.po_routings} hint={t.po_routingHint}
        action={canManage ? (
          <Button type="button" onClick={openCreateRouting}><Plus size={14} aria-hidden="true" />{t.po_createRouting}</Button>
        ) : undefined}>
        <div className="grid min-w-0 gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)]">
          <div className="min-w-0">
            {(routings.data ?? []).length === 0 ? <Empty>{t.po_noRoutings}</Empty> : (
              <ul className="flex flex-col gap-2">
                {(routings.data ?? []).map((routing) => (
                  <li key={routing.routingId}>
                    <button type="button" onClick={() => setSelectedRoutingId(routing.routingId)}
                      aria-pressed={selectedRoutingId === routing.routingId}
                      className={`flex min-h-[44px] w-full min-w-0 flex-col gap-0.5 rounded-[var(--r-sm)] border p-2.5 text-start focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] ${
                        selectedRoutingId === routing.routingId
                          ? 'border-[var(--accent)] bg-[var(--bg)]'
                          : 'border-[var(--border)] hover:border-[var(--accent)]'
                      }`}>
                      <span className="flex flex-wrap items-center gap-2 text-sm font-semibold">
                        {routing.code} Â· {routing.name}
                        <Pill tone={routing.status === 'Published' ? 'ok' : routing.status === 'Archived' ? 'mute' : 'warn'}>
                          {label(dict, `po_${routing.status.toLowerCase()}`, routing.status)}
                        </Pill>
                      </span>
                      <span className="text-xs st-mute">
                        {routing.productCategory} Â· {t.po_versions}: {routing.versionCount} Â· {t.po_routingOperations}: {routing.operationCount}
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div className="flex min-w-0 flex-col gap-3">
            {routingNotice ? <InlineNotice>{routingNotice}</InlineNotice> : null}
            {routingError ? <ErrorBox error={routingError} /> : null}
            {!selectedRoutingId ? <p className="text-xs st-mute">{t.po_routingDetails}: {t.po_select}</p> : routingLoading && !routingDetail ? (
              <Skeleton lines={4} />
            ) : routingDetail ? (
              <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <h3 className="text-sm font-semibold">{routingDetail.code} Â· {routingDetail.name}</h3>
                    <p className="text-xs st-mute">{routingDetail.productCategory}{routingDetail.description ? ` Â· ${routingDetail.description}` : ''}</p>
                  </div>
                  <div className="flex flex-wrap gap-2">
                    {canManage && routingDetail.draft ? (
                      <Button type="button" onClick={() => void publishRouting()} disabled={routingBusy}>
                        {routingBusy ? t.po_saving : t.po_publishRouting}
                      </Button>
                    ) : null}
                    {canManage && routingDetail.status !== 'Archived' ? (
                      <SecondaryButton type="button" onClick={() => void archiveRouting()} disabled={routingBusy}>
                        {t.po_archiveRouting}
                      </SecondaryButton>
                    ) : null}
                  </div>
                </div>
                {!routingDetail.draft ? <p className="mt-2 text-xs st-mute">{t.po_noDraft}</p> : null}
                {routingDetail.published ? (
                  <div className="mt-3">
                    <div className="mb-1 text-xs font-semibold">
                      {t.po_published} v{routingDetail.published.versionNumber} Â· {formatDateTime(routingDetail.published.publishedAtUtc ?? routingDetail.published.createdAtUtc, lang)}
                    </div>
                    <ul className="flex flex-col gap-1">
                      {routingDetail.published.operations.map((op) => (
                        <li key={op.key} className="rounded border border-[var(--border)] px-2 py-1 text-xs">
                          <span className="font-semibold">{op.key}</span> Â· {op.name} Â· {formatMinutes(op.estimatedMinutes, t.po_minUnit)} Â· +{op.setupMinutes}/{op.cleanupMinutes}
                          {op.predecessorKeys.length > 0 ? ` Â· â† ${op.predecessorKeys.join(', ')}` : ''}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
                {routingDetail.draft ? (
                  <div className="mt-3">
                    <div className="mb-1 text-xs font-semibold">{t.po_draft} v{routingDetail.draft.versionNumber}</div>
                    <ul className="flex flex-col gap-1">
                      {routingDetail.draft.operations.map((op) => (
                        <li key={op.key} className="rounded border border-[var(--border)] px-2 py-1 text-xs">
                          <span className="font-semibold">{op.key}</span> Â· {op.name} Â· {formatMinutes(op.estimatedMinutes, t.po_minUnit)}
                        </li>
                      ))}
                    </ul>
                  </div>
                ) : null}
                <div className="mt-3">
                  <div className="mb-1 text-xs font-semibold">{t.po_versions}</div>
                  <div className="flex flex-wrap gap-1.5">
                    {routingDetail.versions.map((version) => (
                      <Pill key={version.versionId} tone={version.status === 'Published' ? 'ok' : version.status === 'Archived' ? 'mute' : 'warn'}>
                        v{version.versionNumber} Â· {label(dict, `po_${version.status.toLowerCase()}`, version.status)}
                      </Pill>
                    ))}
                  </div>
                </div>
              </div>
            ) : null}

            {canManage ? (
              <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-3">
                <h3 className="mb-2 text-sm font-semibold">{t.po_applyRouting}</h3>
                <div className="grid gap-2 sm:grid-cols-2">
                  <Field label={t.po_applyCaseId}>
                    <TextInput value={applyCaseId} maxLength={64}
                      onChange={(e) => setApplyCaseId(e.target.value)} placeholder="00000000-0000-0000-0000-000000000000" />
                  </Field>
                  <Field label={t.po_routings}>
                    <Select value={applyRoutingId} onChange={(e) => setApplyRoutingId(e.target.value)}>
                      <option value="">{t.po_simBaseAuto}</option>
                      {publishedRoutings.map((routing) => (
                        <option key={routing.routingId} value={routing.routingId}>{routing.code} Â· {routing.name}</option>
                      ))}
                    </Select>
                  </Field>
                </div>
                <label className="mt-2 flex min-h-[44px] items-center gap-2 text-sm">
                  <input type="checkbox" checked={applyConfirm} onChange={(e) => setApplyConfirm(e.target.checked)} />
                  {t.po_applyConfirm}
                </label>
                {applyError ? <ErrorBox error={applyError} /> : null}
                {applyResult ? (
                  <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5 text-xs">
                    <p className="font-medium">
                      {applyResult.reused ? t.po_applyReused : t.po_applySuccess}
                    </p>
                    <p className="mt-1 st-mute">
                      {applyResult.routingCode} v{applyResult.versionNumber} Â· {t.po_applyTasks}: {applyResult.taskIds.length}
                    </p>
                  </div>
                ) : null}
                <div className="mt-2">
                  <Button type="button" onClick={() => void applyRouting()} disabled={applyBusy || applyCaseId.trim().length === 0}>
                    <Wrench size={14} aria-hidden="true" />{applyBusy ? t.po_applying : t.po_applyRouting}
                  </Button>
                </div>
              </div>
            ) : null}
          </div>
        </div>
      </Section>

      {profileCell ? (
        <Dialog title={`${t.po_editCapacity} Â· ${profileCell.name}`} onClose={() => setProfileCell(null)}>
          <div className="flex flex-col gap-3">
            <Field label={t.po_capacitySlots}>
              <TextInput type="number" min={1} max={20} value={profileCapacity}
                aria-invalid={profileTouched && !profileValid}
                onChange={(e) => setProfileCapacity(e.target.value)} />
            </Field>
            {profileTouched && !profileValid ? <FieldError>{t.po_errProfile}</FieldError> : null}
            <Field label={t.po_capacityUnit}>
              <TextInput value={profileUnit} maxLength={40} onChange={(e) => setProfileUnit(e.target.value)} />
            </Field>
            <Field label={t.po_profileNotes}>
              <TextInput value={profileNotes} maxLength={500} onChange={(e) => setProfileNotes(e.target.value)} />
            </Field>
            {profileError ? <ErrorBox error={profileError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setProfileCell(null)} disabled={profileBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void saveProfile()} disabled={profileBusy || !profileValid}>
                {profileBusy ? t.po_saving : t.po_saveProfile}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {calendarOpen ? (
        <Dialog title={calendarEdit ? t.po_editCalendar : t.po_newCalendar} onClose={() => setCalendarOpen(false)}>
          <div className="flex flex-col gap-3">
            <Field label={t.po_calendarName}>
              <TextInput value={calendarName} maxLength={120} autoFocus onChange={(e) => setCalendarName(e.target.value)} />
            </Field>
            <Field label={t.po_timezone}>
              <TextInput value={timeZone} maxLength={64} onChange={(e) => setTimeZone(e.target.value)} />
            </Field>
            <div>
              <div className="mb-1.5 text-[0.8125rem] font-semibold">{t.po_weekdays}</div>
              <div className="flex flex-wrap gap-1.5">
                {[1, 2, 3, 4, 5, 6, 0].map((day) => (
                  <label key={day} className="flex min-h-[44px] items-center gap-1.5 rounded border border-[var(--border)] px-2.5 text-xs">
                    <input type="checkbox" checked={calendarDays.includes(day)}
                      onChange={() => setCalendarDays((list) => list.includes(day) ? list.filter((x) => x !== day) : [...list, day])} />
                    {label(dict, `po_day_${day}`)}
                  </label>
                ))}
              </div>
            </div>
            <div className="grid gap-2 sm:grid-cols-2">
              <Field label={t.po_shiftStart}>
                <TextInput type="time" value={shiftStart} onChange={(e) => setShiftStart(e.target.value)} />
              </Field>
              <Field label={t.po_shiftEnd}>
                <TextInput type="time" value={shiftEnd} onChange={(e) => setShiftEnd(e.target.value)} />
              </Field>
            </div>
            <label className="flex min-h-[44px] items-center gap-2 text-sm">
              <input type="checkbox" checked={breakEnabled} onChange={(e) => setBreakEnabled(e.target.checked)} />
              {t.po_breakStart} / {t.po_breakEnd}
            </label>
            {breakEnabled ? (
              <div className="grid gap-2 sm:grid-cols-2">
                <Field label={t.po_breakStart}>
                  <TextInput type="time" value={breakStart} onChange={(e) => setBreakStart(e.target.value)} />
                </Field>
                <Field label={t.po_breakEnd}>
                  <TextInput type="time" value={breakEnd} onChange={(e) => setBreakEnd(e.target.value)} />
                </Field>
              </div>
            ) : null}
            {calendarInvalid ? <FieldError>{calendarInvalid}</FieldError> : null}
            {calendarError ? <ErrorBox error={calendarError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setCalendarOpen(false)} disabled={calendarBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void saveCalendar()} disabled={calendarBusy}>
                {calendarBusy ? t.po_saving : t.po_saveCalendar}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {createOpen ? (
        <Dialog title={t.po_createRouting} onClose={() => setCreateOpen(false)} wide>
          <div className="flex max-h-[70vh] flex-col gap-3 overflow-y-auto pe-1">
            <div className="grid gap-2 sm:grid-cols-2">
              <Field label={t.po_routingCode}>
                <TextInput value={rCode} maxLength={40} autoFocus onChange={(e) => setRCode(e.target.value)} />
              </Field>
              <Field label={t.po_routingName}>
                <TextInput value={rName} maxLength={200} onChange={(e) => setRName(e.target.value)} />
              </Field>
              <Field label={t.po_routingCategory}>
                <TextInput value={rCategory} maxLength={100} onChange={(e) => setRCategory(e.target.value)} />
              </Field>
              <Field label={t.po_routingDescription}>
                <TextInput value={rDescription} maxLength={1000} onChange={(e) => setRDescription(e.target.value)} />
              </Field>
            </div>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-sm font-semibold">{t.po_routingOperations}</span>
              <SecondaryButton type="button" onClick={() => setROps((list) => [...list, emptyOperation()])}>
                <Plus size={14} aria-hidden="true" />{t.po_addOperation}
              </SecondaryButton>
            </div>
            <ul className="flex flex-col gap-2.5">
              {rOps.map((op, index) => (
                <li key={index} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
                  <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
                    <Field label={t.po_opKey}>
                      <TextInput value={op.key} maxLength={40} onChange={(e) => patchOp(index, { key: e.target.value })} />
                    </Field>
                    <Field label={t.po_opName}>
                      <TextInput value={op.name} maxLength={120} onChange={(e) => patchOp(index, { name: e.target.value })} />
                    </Field>
                    <Field label={t.po_opMinutes}>
                      <TextInput type="number" min={1} max={1440} value={op.minutes}
                        onChange={(e) => patchOp(index, { minutes: e.target.value })} />
                    </Field>
                    <Field label={`${t.po_opMinutes} (+setup/cleanup)`}>
                      <div className="flex gap-2">
                        <TextInput type="number" min={0} max={480} value={op.setup} aria-label="setup"
                          onChange={(e) => patchOp(index, { setup: e.target.value })} />
                        <TextInput type="number" min={0} max={480} value={op.cleanup} aria-label="cleanup"
                          onChange={(e) => patchOp(index, { cleanup: e.target.value })} />
                      </div>
                    </Field>
                    <Field label={t.po_opWorkcell}>
                      <Select value={op.workcellId} onChange={(e) => patchOp(index, { workcellId: e.target.value })}>
                        <option value="">{t.po_none}</option>
                        {workcells.map((cell) => (
                          <option key={cell.workcellId} value={cell.workcellId}>{cell.name}</option>
                        ))}
                      </Select>
                    </Field>
                    <Field label={t.po_opEquipment}>
                      <Select value={op.equipmentId} onChange={(e) => patchOp(index, { equipmentId: e.target.value })}>
                        <option value="">{t.po_none}</option>
                        {equipmentList.map((eq) => (
                          <option key={eq.equipmentId} value={eq.equipmentId}>{eq.name}</option>
                        ))}
                      </Select>
                    </Field>
                    <Field label={t.po_opSkill}>
                      <Select value={op.skillId} onChange={(e) => patchOp(index, { skillId: e.target.value })}>
                        <option value="">{t.po_none}</option>
                        {skillOptions.map((skill) => (
                          <option key={skill.id} value={skill.id}>{skill.name}</option>
                        ))}
                      </Select>
                    </Field>
                    <Field label={t.po_opPriority}>
                      <Select value={op.priority} onChange={(e) => patchOp(index, { priority: e.target.value })}>
                        {['Low', 'Normal', 'High', 'Urgent'].map((p) => (
                          <option key={p} value={p}>{label(dict, `po_priority_${p}`, p)}</option>
                        ))}
                      </Select>
                    </Field>
                    <Field label={t.po_opPredecessors}>
                      <TextInput value={op.predecessors} maxLength={200}
                        placeholder={t.po_opPredHint}
                        onChange={(e) => patchOp(index, { predecessors: e.target.value })} />
                    </Field>
                  </div>
                  <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1">
                    <label className="flex min-h-[44px] items-center gap-2 text-xs">
                      <input type="checkbox" checked={op.requiresTechnician}
                        onChange={(e) => patchOp(index, { requiresTechnician: e.target.checked })} />
                      {t.po_opRequiresTech}
                    </label>
                    <label className="flex min-h-[44px] items-center gap-2 text-xs">
                      <input type="checkbox" checked={op.canInterrupt}
                        onChange={(e) => patchOp(index, { canInterrupt: e.target.checked })} />
                      {t.po_opInterrupt}
                    </label>
                    <label className="flex min-h-[44px] items-center gap-2 text-xs">
                      <input type="checkbox" checked={op.qualityCheckpoint}
                        onChange={(e) => patchOp(index, { qualityCheckpoint: e.target.checked })} />
                      {t.po_opQuality}
                    </label>
                    <SecondaryButton type="button"
                      onClick={() => setROps((list) => list.filter((_, i) => i !== index))}
                      disabled={rOps.length <= 1}>
                      <Trash2 size={14} aria-hidden="true" />{t.po_removeOp}
                    </SecondaryButton>
                  </div>
                </li>
              ))}
            </ul>
            {rInvalid ? <FieldError>{rInvalid}</FieldError> : null}
            {rError ? <ErrorBox error={rError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setCreateOpen(false)} disabled={routingBusy}>{t.po_cancel}</SecondaryButton>
              <Button type="button" onClick={() => void createRouting()} disabled={routingBusy}>
                {routingBusy ? t.po_saving : t.po_createRouting}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}
    </div>
  );
}
