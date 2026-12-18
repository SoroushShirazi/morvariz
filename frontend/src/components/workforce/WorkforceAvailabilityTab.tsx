// Module 06: availability board (working calendars/shifts, approved leave and
// requests), availability request submission/approval and weekly shift editor.

import { useEffect, useMemo, useState } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateTime } from '../../i18n/format';
import type {
  AvailabilityRecordView, TechnicianAvailabilityBoardRow, WorkforceAvailabilityBoardView,
  WorkforceShiftAssignmentView, WorkforceShiftView,
} from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, SubHeading, WfError } from './workforceBits';
import {
  availabilityKindLabel, availabilityVisibilityLabel, buildAvailabilityPayload, dayLabel,
  formatMinutesShort, minutesToTime, parseTimeToMinutes, toDateTimeInput,
  validateAvailabilityDraft, type AvailabilityDraft,
} from './workforceUi';

const KINDS = ['PlannedAbsence', 'Training', 'TemporaryUnavailability', 'SpecialAvailability', 'UnplannedAbsence', 'ApprovedLeave', 'SickLeave'];
const VISIBILITIES: ('Operational' | 'Private')[] = ['Operational', 'Private'];

interface Props {
  orgId: string;
  canManage: boolean;
  canAvailabilityManage: boolean;
  members: { membershipId: string; displayName: string }[];
  onSharedChanged: () => void;
}

interface ShiftRowDraft { day: string; start: string; end: string }

export function WorkforceAvailabilityTab({
  orgId, canManage, canAvailabilityManage, members, onSharedChanged,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const base = `/orgs/${orgId}/workforce`;
  const board = useApi<WorkforceAvailabilityBoardView>(`${base}/availability/board`);
  const records = useApi<AvailabilityRecordView[]>(`${base}/availability`);
  const [notice, setNotice] = useState('');

  // ---- new request ----
  const [reqOpen, setReqOpen] = useState(false);
  const [draft, setDraft] = useState<AvailabilityDraft>({
    membershipId: '', kind: 'PlannedAbsence', startLocal: toDateTimeInput(), endLocal: '',
    visibility: 'Operational', reason: '', submit: true,
  });
  const [reqBusy, setReqBusy] = useState(false);
  const [reqError, setReqError] = useState<unknown>(null);
  const [reqTouched, setReqTouched] = useState(false);
  function openRequest() {
    const start = new Date(Date.now() + 86_400_000);
    const end = new Date(start.getTime() + 8 * 3_600_000);
    setDraft({
      membershipId: members[0]?.membershipId ?? '', kind: 'PlannedAbsence',
      startLocal: toDateTimeInput(start), endLocal: toDateTimeInput(end),
      visibility: 'Operational', reason: '', submit: true,
    });
    setReqTouched(false); setReqError(null); setReqOpen(true);
  }
  async function saveRequest() {
    setReqTouched(true); setReqError(null);
    if (!validateAvailabilityDraft(draft)) return;
    setReqBusy(true);
    try {
      await api(`${base}/availability`, { method: 'POST', body: JSON.stringify(buildAvailabilityPayload(draft)) });
      setReqOpen(false); setNotice(t.wf_saved);
      board.refresh(); records.refresh(); onSharedChanged();
    } catch (e) { setReqError(e); } finally { setReqBusy(false); }
  }

  // ---- decision ----
  const [decisionTarget, setDecisionTarget] = useState<AvailabilityRecordView | null>(null);
  const [decisionKind, setDecisionKind] = useState<'approve' | 'reject'>('approve');
  const [decisionNote, setDecisionNote] = useState('');
  const [decisionBusy, setDecisionBusy] = useState(false);
  const [decisionError, setDecisionError] = useState<unknown>(null);
  async function decide() {
    if (!decisionTarget) return;
    setDecisionBusy(true); setDecisionError(null);
    try {
      await api(`${base}/availability/${decisionTarget.availabilityId}/${decisionKind}`, {
        method: 'POST',
        body: JSON.stringify({ note: decisionNote.trim() || null, expectedRowVersion: decisionTarget.rowVersion }),
      });
      setDecisionTarget(null); setDecisionNote(''); setNotice(t.wf_saved);
      board.refresh(); records.refresh(); onSharedChanged();
    } catch (e) { setDecisionError(e); } finally { setDecisionBusy(false); }
  }

  // ---- shifts dialog ----
  const [shiftMember, setShiftMember] = useState<{ membershipId: string; displayName: string } | null>(null);

  const boardRows = board.data?.technicians ?? [];
  const recordList = records.data ?? [];

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>

      <Section
        title={t.wf_avail_title}
        hint={t.wf_avail_hint}
        action={(
          <div className="flex flex-wrap items-center gap-2">
            <SecondaryButton type="button" onClick={() => { board.refresh(); records.refresh(); onSharedChanged(); }}>
              <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
            </SecondaryButton>
            {canManage || canAvailabilityManage ? (
              <Button type="button" onClick={openRequest}><Plus size={14} aria-hidden="true" />{t.wf_avail_newRequest}</Button>
            ) : null}
          </div>
        )}
      >
        {board.loading && !board.data ? <Skeleton lines={4} /> : null}
        {board.error ? <ErrorBox error={board.error} onRetry={board.refresh} /> : null}
        {board.data && boardRows.length === 0 ? <Empty>{t.wf_avail_empty}</Empty> : null}
        {boardRows.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {boardRows.map((row) => (
              <BoardRow key={row.membershipId} row={row} canEdit={canAvailabilityManage}
                onEditShifts={() => setShiftMember({ membershipId: row.membershipId, displayName: row.displayName })} />
            ))}
          </ul>
        ) : null}
        {board.data && board.data.notes.length > 0 ? (
          <ul className="mt-2 flex list-disc flex-col gap-1 ps-5 text-xs st-mute">
            {board.data.notes.map((n, i) => <li key={i} className="break-words" dir="auto">{n}</li>)}
          </ul>
        ) : null}
        <p className="mt-2 text-xs st-mute">{t.wf_avail_privateNote}</p>
      </Section>

      <Section title={t.wf_avail_records}>
        {records.loading && !records.data ? <Skeleton lines={3} /> : null}
        {records.error ? <ErrorBox error={records.error} onRetry={records.refresh} /> : null}
        {records.data && recordList.length === 0 ? <Empty>{t.wf_avail_noRecords}</Empty> : null}
        {recordList.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {recordList.map((r) => (
              <li key={r.availabilityId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                    <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                      <span className="break-words text-sm font-bold" dir="auto">{r.memberName}</span>
                      <StatusPill code={r.status} />
                      <Pill tone="mute">{availabilityKindLabel(dict, r.kind)}</Pill>
                      <Pill tone={r.visibility === 'Private' ? 'warn' : 'info'}>{availabilityVisibilityLabel(dict, r.visibility)}</Pill>
                    </div>
                    <p className="mt-1 text-xs st-mute tnum">
                      {formatDateTime(r.startUtc, lang)} – {formatDateTime(r.endUtc, lang)}
                    </p>
                    {r.reason ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{r.reason}</p> : null}
                    <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                      {r.requestedByName ? <span>{t.wf_avail_requestedBy}: {r.requestedByName}</span> : null}
                      {r.reviewedByName ? <span>{t.wf_avail_reviewedBy}: {r.reviewedByName}</span> : null}
                      {r.reviewNote ? <span dir="auto">{t.wf_avail_decisionNote}: {r.reviewNote}</span> : null}
                    </div>
                  </div>
                  {r.canReview && canAvailabilityManage && ['Submitted', 'Pending'].includes(r.status) ? (
                    <div className="flex flex-wrap items-center gap-2">
                      <Button type="button" onClick={() => { setDecisionTarget(r); setDecisionKind('approve'); setDecisionNote(''); setDecisionError(null); }}>
                        {t.wf_avail_approve}
                      </Button>
                      <SecondaryButton type="button" onClick={() => { setDecisionTarget(r); setDecisionKind('reject'); setDecisionNote(''); setDecisionError(null); }}>
                        {t.wf_avail_reject}
                      </SecondaryButton>
                    </div>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
        ) : null}
      </Section>

      {reqOpen ? (
        <Dialog title={t.wf_avail_requestTitle} onClose={() => setReqOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveRequest(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_avail_member}>
                <Select value={draft.membershipId} required onChange={(e) => setDraft({ ...draft, membershipId: e.target.value })}>
                  <option value="">{t.wf_choose}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_avail_kind}>
                <Select value={draft.kind} onChange={(e) => setDraft({ ...draft, kind: e.target.value })}>
                  {KINDS.map((k) => <option key={k} value={k}>{availabilityKindLabel(dict, k)}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_avail_start}>
                <TextInput type="datetime-local" value={draft.startLocal} required
                  onChange={(e) => setDraft({ ...draft, startLocal: e.target.value })} />
              </Field>
              <Field label={t.wf_avail_end}>
                <TextInput type="datetime-local" value={draft.endLocal} required
                  onChange={(e) => setDraft({ ...draft, endLocal: e.target.value })} />
              </Field>
              <Field label={t.wf_avail_visibility}>
                <Select value={draft.visibility}
                  onChange={(e) => setDraft({ ...draft, visibility: e.target.value === 'Private' ? 'Private' : 'Operational' })}>
                  {VISIBILITIES.map((v) => <option key={v} value={v}>{availabilityVisibilityLabel(dict, v)}</option>)}
                </Select>
              </Field>
              <label className="inline-flex min-h-[44px] items-center gap-2 self-end text-sm">
                <input type="checkbox" className="h-4 w-4" checked={draft.submit}
                  onChange={(e) => setDraft({ ...draft, submit: e.target.checked })} />
                {t.wf_avail_submitApproval}
              </label>
            </div>
            <Field label={t.wf_reason}>
              <TextArea value={draft.reason} maxLength={1000} onChange={(e) => setDraft({ ...draft, reason: e.target.value })} />
            </Field>
            {reqTouched && !validateAvailabilityDraft(draft) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {reqError ? <WfError error={reqError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setReqOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={reqBusy}>{reqBusy ? t.wf_saving : t.wf_create}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {decisionTarget ? (
        <Dialog title={decisionKind === 'approve' ? t.wf_avail_approve : t.wf_avail_reject} onClose={() => setDecisionTarget(null)}>
          <div className="flex min-w-0 flex-col gap-3">
            <p className="text-sm font-semibold" dir="auto">{decisionTarget.memberName}</p>
            <p className="text-xs st-mute tnum">
              {formatDateTime(decisionTarget.startUtc, lang)} – {formatDateTime(decisionTarget.endUtc, lang)}
            </p>
            <Field label={t.wf_avail_decisionNote}>
              <TextArea value={decisionNote} maxLength={1000} onChange={(e) => setDecisionNote(e.target.value)} />
            </Field>
            {decisionError ? <WfError error={decisionError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setDecisionTarget(null)}>{t.wf_cancel}</SecondaryButton>
              <Button type="button" disabled={decisionBusy} onClick={() => void decide()}>
                {decisionBusy ? t.wf_saving : t.wf_apply}
              </Button>
            </div>
          </div>
        </Dialog>
      ) : null}

      {shiftMember ? (
        <ShiftDialog key={shiftMember.membershipId} orgId={orgId} member={shiftMember}
          onClose={() => setShiftMember(null)}
          onSaved={() => { setShiftMember(null); setNotice(t.wf_saved); board.refresh(); }} />
      ) : null}
    </div>
  );
}

function BoardRow({ row, canEdit, onEditShifts }: {
  row: TechnicianAvailabilityBoardRow;
  canEdit: boolean;
  onEditShifts: () => void;
}) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const shiftText = row.shifts.length === 0
    ? t.wf_avail_noShifts
    : row.shifts.map((s) => `${dayLabel(dict, s.dayOfWeek)} ${minutesToTime(s.startMinute)}–${minutesToTime(s.endMinute)}`).join(' · ');
  return (
    <li className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
      <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
        <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
          <div className="flex min-w-0 flex-wrap items-center gap-1.5">
            <span className="break-words text-sm font-bold" dir="auto">{row.displayName}</span>
            <StatusPill code={row.operationalStatus} />
            {row.departmentName ? <Pill tone="mute">{row.departmentName}</Pill> : null}
            {row.primaryWorkcellName ? <Pill tone="mute">{row.primaryWorkcellName}</Pill> : null}
          </div>
          <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
            <span className="break-words" dir="auto">{row.effectiveCalendarName}</span>
            <span className="break-words" dir="auto">{row.timeZoneId}</span>
          </div>
          <p className="mt-1 break-words text-xs st-mute" dir="auto">{shiftText}</p>
        </div>
        {canEdit ? (
          <SecondaryButton type="button" onClick={onEditShifts}>{t.wf_avail_editShifts}</SecondaryButton>
        ) : null}
      </div>
      <dl className="mt-2 grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
        {([
          [t.wf_avail_gross, row.grossMinutes],
          [t.wf_avail_break, row.breakMinutes],
          [t.wf_avail_unavailable, row.unavailableMinutes],
          [t.wf_avail_available, row.availableMinutes],
        ] as [string, number][]).map(([label, minutes]) => (
          <div key={label} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2">
            <dt className="text-[0.68rem] st-mute">{label}</dt>
            <dd className="text-sm font-bold tnum" title={`${formatCount(minutes, lang)} ${t.wf_minutes}`}>{formatMinutesShort(minutes)}</dd>
          </div>
        ))}
      </dl>
      <div className="mt-2 min-w-0">
        <SubHeading>{t.wf_avail_unavailable}</SubHeading>
        {row.blocks.length === 0 ? (
          <p className="text-xs st-mute">{t.wf_avail_noBlocks}</p>
        ) : (
          <ul className="flex min-w-0 flex-col gap-1.5">
            {row.blocks.map((b, i) => (
              <li key={i} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5 text-xs">
                <span className="min-w-0 break-words" dir="auto">
                  {b.safeLabel || availabilityKindLabel(dict, b.kind)}
                  {b.private ? ` · ${availabilityVisibilityLabel(dict, 'Private')}` : ''}
                </span>
                <span className="tnum st-mute">
                  {formatDateTime(b.startUtc, lang)} – {formatDateTime(b.endUtc, lang)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </div>
    </li>
  );
}

function ShiftDialog({ orgId, member, onClose, onSaved }: {
  orgId: string;
  member: { membershipId: string; displayName: string };
  onClose: () => void;
  onSaved: () => void;
}) {
  const { t } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const base = `/orgs/${orgId}/workforce`;
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<unknown>(null);
  const [name, setName] = useState(`${member.displayName} shifts`);
  const [tz, setTz] = useState('UTC');
  const [shifts, setShifts] = useState<ShiftRowDraft[]>([{ day: '1', start: '08:00', end: '17:00' }]);
  const [exceptions, setExceptions] = useState<WorkforceShiftAssignmentView['exceptions']>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [touched, setTouched] = useState(false);

  useEffect(() => {
    let active = true;
    setLoading(true); setLoadError(null);
    api<WorkforceShiftAssignmentView>(`${base}/technicians/${member.membershipId}/shifts`)
      .then((view) => {
        if (!active) return;
        setName(view.name || `${member.displayName} shifts`);
        setTz(view.timeZoneId || 'UTC');
        setShifts(view.shifts.length > 0
          ? view.shifts.map((s: WorkforceShiftView) => ({
            day: String(s.dayOfWeek), start: minutesToTime(s.startMinute), end: minutesToTime(s.endMinute),
          }))
          : [{ day: '1', start: '08:00', end: '17:00' }]);
        setExceptions(view.exceptions ?? []);
      })
      .catch((e) => { if (active) setLoadError(e); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, [base, member.membershipId, member.displayName]);

  const valid = useMemo(() => name.trim().length > 0 && tz.trim().length > 0 && shifts.length > 0
    && shifts.every((s) => {
      const start = parseTimeToMinutes(s.start);
      const end = parseTimeToMinutes(s.end);
      return start !== null && end !== null && end > start;
    }), [name, tz, shifts]);

  async function save() {
    setTouched(true); setError(null);
    if (!valid) return;
    setBusy(true);
    try {
      await api(`${base}/technicians/${member.membershipId}/shifts`, {
        method: 'PUT',
        body: JSON.stringify({
          name: name.trim(), timeZoneId: tz.trim(),
          shifts: shifts.map((s) => ({
            dayOfWeek: Number(s.day),
            startMinute: parseTimeToMinutes(s.start) ?? 0,
            endMinute: parseTimeToMinutes(s.end) ?? 0,
            breakStartMinute: null, breakEndMinute: null,
          })),
          exceptions: exceptions.map((e) => ({
            date: e.date, kind: e.kind, startMinute: e.startMinute ?? null, endMinute: e.endMinute ?? null,
            breakStartMinute: e.breakStartMinute ?? null, breakEndMinute: e.breakEndMinute ?? null,
          })),
        }),
      });
      onSaved();
    } catch (e) { setError(e); } finally { setBusy(false); }
  }

  return (
    <Dialog title={t.wf_avail_shiftsTitle.replace('{name}', member.displayName)} onClose={onClose} wide>
      {loading ? <Skeleton lines={4} /> : null}
      {loadError ? <ErrorBox error={loadError} /> : null}
      {!loading && !loadError ? (
        <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void save(); }}>
          <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
            <Field label={t.wf_avail_shiftName}>
              <TextInput value={name} maxLength={120} required onChange={(e) => setName(e.target.value)} />
            </Field>
            <Field label={t.wf_avail_timezone}>
              <TextInput value={tz} maxLength={64} required onChange={(e) => setTz(e.target.value)} />
            </Field>
          </div>
          <div className="min-w-0">
            <div className="mb-1.5 flex flex-wrap items-center justify-between gap-2">
              <span className="text-[0.8125rem] font-semibold">{t.wf_avail_shifts}</span>
              <SecondaryButton type="button" onClick={() => setShifts([...shifts, { day: '1', start: '08:00', end: '17:00' }])}>
                <Plus size={14} aria-hidden="true" />{t.wf_avail_addShift}
              </SecondaryButton>
            </div>
            <ul className="flex min-w-0 flex-col gap-2">
              {shifts.map((s, index) => (
                <li key={index} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                  <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-12">
                    <div className="sm:col-span-4">
                      <Field label={t.wf_avail_day}>
                        <Select value={s.day} onChange={(e) => setShifts(shifts.map((x, i) => i === index ? { ...x, day: e.target.value } : x))}>
                          {[0, 1, 2, 3, 4, 5, 6].map((d) => <option key={d} value={d}>{dayLabel(dict, d)}</option>)}
                        </Select>
                      </Field>
                    </div>
                    <div className="sm:col-span-3">
                      <Field label={t.wf_avail_startTime}>
                        <TextInput type="time" value={s.start} onChange={(e) => setShifts(shifts.map((x, i) => i === index ? { ...x, start: e.target.value } : x))} />
                      </Field>
                    </div>
                    <div className="sm:col-span-3">
                      <Field label={t.wf_avail_endTime}>
                        <TextInput type="time" value={s.end} onChange={(e) => setShifts(shifts.map((x, i) => i === index ? { ...x, end: e.target.value } : x))} />
                      </Field>
                    </div>
                    <div className="flex items-end sm:col-span-2">
                      <SecondaryButton type="button" disabled={shifts.length <= 1}
                        onClick={() => setShifts(shifts.filter((_, i) => i !== index))}>
                        {t.wf_person_remove}
                      </SecondaryButton>
                    </div>
                  </div>
                </li>
              ))}
            </ul>
          </div>
          {touched && !valid ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
          {error ? <WfError error={error} /> : null}
          <div className="flex flex-wrap justify-end gap-2">
            <SecondaryButton type="button" onClick={onClose}>{t.wf_cancel}</SecondaryButton>
            <Button type="submit" disabled={busy}>{busy ? t.wf_saving : t.wf_avail_setShifts}</Button>
          </div>
        </form>
      ) : null}
    </Dialog>
  );
}
