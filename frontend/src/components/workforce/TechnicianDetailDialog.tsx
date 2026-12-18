// Module 06: technician professional record — authoritative profile, status
// history, work-center and org-unit assignments, private documents with
// authorized blob download, competencies, certifications, workload and
// server-side explainable eligibility evaluation.

import { useEffect, useMemo, useState } from 'react';
import { Download, Plus, Save, Trash2, Upload } from 'lucide-react';
import { api, apiDownload, apiUpload } from '../../api/client';
import {
  Button, Dialog, ErrorBox, Field, Pill, SecondaryButton, Select, Skeleton,
  TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime } from '../../i18n/format';
import { saveBlob } from '../../utils/csv';
import { useApi } from '../useApi';
import type {
  EligibilityEvaluationView, MemberCompetencyView, TechnicianCertificationView,
  TechnicianProfileView, TechnicianStatusHistoryView, WorkforceDocumentView,
  WorkforceOrgUnitRefView, WorkforceWorkcellRefView, WorkforceWorkloadView,
} from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, SubHeading, WfError } from './workforceBits';
import { docKindLabel, unitKindLabel } from './workforceUi';

interface Props {
  orgId: string;
  membershipId: string;
  memberName: string;
  canManage: boolean;
  orgUnits: WorkforceOrgUnitRefView[];
  workcells: WorkforceWorkcellRefView[];
  onClose: () => void;
  onChanged: () => void;
}

const STAT_OPTIONS = ['Active', 'Suspended', 'Inactive', 'Invited', 'Archived'];
const DOC_KINDS = ['Certificate', 'AssessmentEvidence', 'TrainingEvidence', 'QualificationRecord', 'Other'];

export function TechnicianDetailDialog({
  orgId, membershipId, memberName, canManage, orgUnits, workcells, onClose, onChanged,
}: Props) {
  const { t, lang } = useLang();
  const dict = t as unknown as Record<string, unknown>;
  const base = `/orgs/${orgId}/workforce`;
  const profile = useApi<TechnicianProfileView>(`${base}/technicians/${membershipId}`);
  const history = useApi<TechnicianStatusHistoryView[]>(`${base}/technicians/${membershipId}/history`);
  const documents = useApi<WorkforceDocumentView[]>(`${base}/technicians/${membershipId}/documents`);
  const competencies = useApi<MemberCompetencyView[]>(`${base}/technicians/${membershipId}/competencies`);
  const certifications = useApi<TechnicianCertificationView[]>(`${base}/certifications?membershipId=${membershipId}`);
  const workload = useApi<WorkforceWorkloadView>(`${base}/technicians/${membershipId}/workload`);

  const [notice, setNotice] = useState('');

  // ---- profile form ----
  const [ready, setReady] = useState(false);
  const [form, setForm] = useState({
    professionalIdentifier: '', jobTitle: '', professionalRole: '', primaryDepartmentId: '',
    primaryWorkcellId: '', biography: '', contactEmail: '', contactPhone: '', joinedDate: '',
  });
  const [profileBusy, setProfileBusy] = useState(false);
  const [profileError, setProfileError] = useState<unknown>(null);
  useEffect(() => {
    const p = profile.data;
    if (!p || ready) return;
    setForm({
      professionalIdentifier: p.professionalIdentifier ?? '',
      jobTitle: p.jobTitle ?? '',
      professionalRole: p.professionalRole ?? '',
      primaryDepartmentId: p.primaryDepartmentId ?? '',
      primaryWorkcellId: p.primaryWorkcellId ?? '',
      biography: p.biography ?? '',
      contactEmail: p.contactEmail ?? '',
      contactPhone: p.contactPhone ?? '',
      joinedDate: p.joinedAtUtc ? p.joinedAtUtc.slice(0, 10) : '',
    });
    setStatusValue(p.operationalStatus || 'Active');
    setReady(true);
  }, [profile.data, ready]);

  async function saveProfile() {
    setProfileBusy(true); setProfileError(null);
    try {
      const payload = {
        professionalIdentifier: form.professionalIdentifier.trim() || null,
        jobTitle: form.jobTitle.trim() || null,
        professionalRole: form.professionalRole.trim() || null,
        primaryDepartmentId: form.primaryDepartmentId || null,
        primaryWorkcellId: form.primaryWorkcellId || null,
        biography: form.biography.trim() || null,
        contactEmail: form.contactEmail.trim() || null,
        contactPhone: form.contactPhone.trim() || null,
        joinedAtUtc: form.joinedDate ? new Date(`${form.joinedDate}T00:00:00Z`).toISOString() : null,
      };
      if (profile.data?.hasProfile) {
        await api(`${base}/technicians/${membershipId}`, {
          method: 'PUT',
          body: JSON.stringify({ ...payload, expectedRowVersion: profile.data.rowVersion ?? null }),
        });
      } else {
        await api(`${base}/technicians`, {
          method: 'POST',
          body: JSON.stringify({ membershipId, ...payload }),
        });
      }
      setNotice(t.wf_saved);
      profile.refresh(); onChanged();
    } catch (e) { setProfileError(e); } finally { setProfileBusy(false); }
  }

  // ---- operational status ----
  const [statusValue, setStatusValue] = useState('Active');
  const [statusReason, setStatusReason] = useState('');
  const [statusBusy, setStatusBusy] = useState(false);
  const [statusError, setStatusError] = useState<unknown>(null);
  async function changeStatus() {
    if (!statusReason.trim()) return;
    setStatusBusy(true); setStatusError(null);
    try {
      await api(`${base}/technicians/${membershipId}/status`, {
        method: 'PATCH',
        body: JSON.stringify({
          status: statusValue, reason: statusReason.trim(),
          expectedRowVersion: profile.data?.rowVersion ?? null,
        }),
      });
      setStatusReason(''); setNotice(t.wf_saved);
      profile.refresh(); history.refresh(); onChanged();
    } catch (e) { setStatusError(e); } finally { setStatusBusy(false); }
  }

  // ---- work centers ----
  const [wcPick, setWcPick] = useState('');
  const [wcPrimary, setWcPrimary] = useState(false);
  const [wcBusy, setWcBusy] = useState(false);
  const [wcError, setWcError] = useState<unknown>(null);
  async function assignWorkcenter() {
    if (!wcPick) return;
    setWcBusy(true); setWcError(null);
    try {
      await api(`${base}/technicians/${membershipId}/work-centers`, {
        method: 'POST',
        body: JSON.stringify({ workcellId: wcPick, isPrimary: wcPrimary, effectiveFromUtc: null, notes: null }),
      });
      setWcPick(''); setWcPrimary(false); setNotice(t.wf_saved);
      profile.refresh(); onChanged();
    } catch (e) { setWcError(e); } finally { setWcBusy(false); }
  }
  async function endWorkcenter(assignmentId: string) {
    setWcError(null);
    try {
      await api(`${base}/technicians/${membershipId}/work-centers/${assignmentId}`, { method: 'DELETE' });
      setNotice(t.wf_saved); profile.refresh(); onChanged();
    } catch (e) { setWcError(e); }
  }

  // ---- org units ----
  const linkedUnitIds = useMemo(
    () => new Set((profile.data?.orgUnits ?? []).map((u) => u.orgUnitId)),
    [profile.data],
  );
  const [unitPick, setUnitPick] = useState('');
  const [unitLead, setUnitLead] = useState(false);
  const [unitBusy, setUnitBusy] = useState(false);
  const [unitError, setUnitError] = useState<unknown>(null);
  async function addOrgUnit() {
    if (!unitPick) return;
    setUnitBusy(true); setUnitError(null);
    try {
      await api(`${base}/org-units/${unitPick}/members`, {
        method: 'POST', body: JSON.stringify({ membershipId, isLead: unitLead }),
      });
      setUnitPick(''); setUnitLead(false); setNotice(t.wf_saved);
      profile.refresh(); onChanged();
    } catch (e) { setUnitError(e); } finally { setUnitBusy(false); }
  }
  async function removeOrgUnit(unitId: string) {
    setUnitError(null);
    try {
      await api(`${base}/org-units/${unitId}/members/${membershipId}`, { method: 'DELETE' });
      setNotice(t.wf_saved); profile.refresh(); onChanged();
    } catch (e) { setUnitError(e); }
  }

  // ---- documents ----
  const [docFile, setDocFile] = useState<File | null>(null);
  const [docKind, setDocKind] = useState('Certificate');
  const [docBusy, setDocBusy] = useState(false);
  const [docDownloading, setDocDownloading] = useState<string | null>(null);
  const [docError, setDocError] = useState<unknown>(null);
  const [docTouched, setDocTouched] = useState(false);
  async function uploadDocument() {
    setDocTouched(true); setDocError(null);
    if (!docFile) return;
    setDocBusy(true);
    try {
      const fd = new FormData();
      fd.append('file', docFile);
      fd.append('kind', docKind);
      await apiUpload<WorkforceDocumentView>(`${base}/technicians/${membershipId}/documents`, fd);
      setDocFile(null); setDocTouched(false); setNotice(t.wf_saved);
      documents.refresh(); onChanged();
    } catch (e) { setDocError(e); } finally { setDocBusy(false); }
  }
  async function downloadDocument(doc: WorkforceDocumentView) {
    setDocDownloading(doc.documentId); setDocError(null);
    try {
      const blob = await apiDownload(`${base}/documents/${doc.documentId}/download`);
      saveBlob(doc.fileName, blob);
    } catch (e) { setDocError(e); } finally { setDocDownloading(null); }
  }

  // ---- eligibility ----
  const [elKey, setElKey] = useState('');
  const [elName, setElName] = useState('');
  const [elWorkcell, setElWorkcell] = useState('');
  const [elBusy, setElBusy] = useState(false);
  const [elError, setElError] = useState<unknown>(null);
  const [elResult, setElResult] = useState<EligibilityEvaluationView | null>(null);
  async function evaluateEligibility() {
    setElBusy(true); setElError(null);
    try {
      const result = await api<EligibilityEvaluationView>(`${base}/eligibility/evaluate`, {
        method: 'POST',
        body: JSON.stringify({
          membershipId, taskId: null,
          operationKey: elKey.trim() || null,
          operationName: elName.trim() || null,
          workcellId: elWorkcell || null,
          equipmentId: null,
          requiredOperation: null,
          fromUtc: null,
          toUtc: null,
        }),
      });
      setElResult(result);
    } catch (e) { setElError(e); setElResult(null); } finally { setElBusy(false); }
  }

  const data = profile.data;

  return (
    <Dialog title={t.wf_person_title.replace('{name}', memberName)} onClose={onClose} wide>
      <div className="flex min-w-0 flex-col gap-4">
        <InlineNotice>{notice}</InlineNotice>
        {profile.loading && !data ? <Skeleton lines={5} /> : null}
        {profile.error ? <ErrorBox error={profile.error} onRetry={profile.refresh} /> : null}

        {data ? (
          <>
            <div className="flex min-w-0 flex-wrap items-center gap-1.5">
              <StatusPill code={data.operationalStatus} />
              <Pill tone="mute">{data.membershipStatus}</Pill>
              {data.jobTitle ? <Pill tone="info">{data.jobTitle}</Pill> : null}
              {data.primaryWorkcellName ? <Pill tone="mute">{data.primaryWorkcellName}</Pill> : null}
            </div>

            {!data.hasProfile ? (
              <p className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-3 py-2 text-xs st-mute">
                {t.wf_person_noProfile}
              </p>
            ) : null}

            {/* Profile */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_profile}</SubHeading>
              <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveProfile(); }}>
                <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                  <Field label={t.wf_person_professionalId}>
                    <TextInput value={form.professionalIdentifier} maxLength={64} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, professionalIdentifier: e.target.value })} />
                  </Field>
                  <Field label={t.wf_person_jobTitle}>
                    <TextInput value={form.jobTitle} maxLength={120} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, jobTitle: e.target.value })} />
                  </Field>
                  <Field label={t.wf_person_role}>
                    <TextInput value={form.professionalRole} maxLength={120} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, professionalRole: e.target.value })} />
                  </Field>
                  <Field label={t.wf_person_department}>
                    <Select value={form.primaryDepartmentId} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, primaryDepartmentId: e.target.value })}>
                      <option value="">{t.wf_none}</option>
                      {orgUnits.filter((u) => u.kind === 'Department').map((u) => (
                        <option key={u.orgUnitId} value={u.orgUnitId}>{u.name}</option>
                      ))}
                    </Select>
                  </Field>
                  <Field label={t.wf_person_primaryWorkcell}>
                    <Select value={form.primaryWorkcellId} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, primaryWorkcellId: e.target.value })}>
                      <option value="">{t.wf_none}</option>
                      {workcells.map((w) => (
                        <option key={w.workcellId} value={w.workcellId}>{w.name}</option>
                      ))}
                    </Select>
                  </Field>
                  <Field label={t.wf_person_joinedAt}>
                    <TextInput type="date" value={form.joinedDate} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, joinedDate: e.target.value })} />
                  </Field>
                  <Field label={t.wf_person_contactEmail}>
                    <TextInput type="email" value={form.contactEmail} maxLength={254} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, contactEmail: e.target.value })} />
                  </Field>
                  <Field label={t.wf_person_contactPhone}>
                    <TextInput value={form.contactPhone} maxLength={60} disabled={!canManage}
                      onChange={(e) => setForm({ ...form, contactPhone: e.target.value })} />
                  </Field>
                </div>
                <Field label={t.wf_person_biography}>
                  <TextArea value={form.biography} maxLength={2000} disabled={!canManage}
                    onChange={(e) => setForm({ ...form, biography: e.target.value })} />
                </Field>
                {profileError ? <WfError error={profileError} /> : null}
                {canManage ? (
                  <div className="flex justify-end">
                    <Button type="submit" disabled={profileBusy}>
                      <Save size={14} aria-hidden="true" />{profileBusy ? t.wf_saving : t.wf_person_saveProfile}
                    </Button>
                  </div>
                ) : null}
              </form>
            </section>

            {/* Operational status + history */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_statusSection}</SubHeading>
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.wf_status}>
                  <Select value={statusValue} disabled={!canManage} onChange={(e) => setStatusValue(e.target.value)}>
                    {STAT_OPTIONS.map((s) => <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>)}
                  </Select>
                </Field>
                <Field label={t.wf_person_statusReason}>
                  <TextInput value={statusReason} maxLength={500} disabled={!canManage}
                    onChange={(e) => setStatusReason(e.target.value)} />
                </Field>
              </div>
              {statusError ? <WfError error={statusError} /> : null}
              {canManage ? (
                <div className="mt-2 flex justify-end">
                  <SecondaryButton type="button" disabled={statusBusy || !statusReason.trim()} onClick={() => void changeStatus()}>
                    {statusBusy ? t.wf_saving : t.wf_person_statusChange}
                  </SecondaryButton>
                </div>
              ) : null}
              <div className="mt-3 min-w-0">
                <SubHeading>{t.wf_person_history}</SubHeading>
                {history.loading && !history.data ? <Skeleton lines={2} announce={false} /> : null}
                {history.error ? <ErrorBox error={history.error} onRetry={history.refresh} /> : null}
                {history.data && history.data.length === 0 ? <p className="text-xs st-mute">{t.wf_person_noHistory}</p> : null}
                {history.data && history.data.length > 0 ? (
                  <ul className="flex min-w-0 flex-col gap-1.5">
                    {history.data.map((h) => (
                      <li key={h.historyId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-xs">
                        <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                          <StatusPill code={h.previousStatus} />
                          <span aria-hidden="true">→</span>
                          <StatusPill code={h.newStatus} />
                          <span className="tnum st-mute">{formatDateTime(h.occurredAtUtc, lang)}</span>
                        </div>
                        <p className="mt-1 break-words" dir="auto">{h.reason}</p>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </div>
            </section>

            {/* Work centers */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_workcenters}</SubHeading>
              {data.workcenters.length === 0 ? (
                <p className="text-xs st-mute">{t.wf_person_noWorkcenters}</p>
              ) : (
                <ul className="flex min-w-0 flex-col gap-2">
                  {data.workcenters.map((wc) => (
                    <li key={wc.assignmentId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                      <div className="min-w-0">
                        <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                          <span className="break-words text-sm font-semibold" dir="auto">{wc.workcellName}</span>
                          {wc.isPrimary ? <Pill tone="info">{t.wf_person_primary}</Pill> : null}
                          {wc.isActive ? <StatusPill code="Active" tone="ok" /> : <Pill tone="mute">{t.wf_skills_inactive}</Pill>}
                        </div>
                        <p className="mt-0.5 text-xs st-mute tnum">
                          {t.wf_person_effectiveFrom}: {formatDateTime(wc.effectiveFromUtc, lang)}
                          {wc.effectiveToUtc ? ` · ${t.wf_to}: ${formatDateTime(wc.effectiveToUtc, lang)}` : ` · ${t.wf_person_noEnd}`}
                        </p>
                      </div>
                      {canManage && wc.isActive ? (
                        <SecondaryButton type="button" onClick={() => void endWorkcenter(wc.assignmentId)}>
                          {t.wf_person_end}
                        </SecondaryButton>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
              {canManage ? (
                <div className="mt-3 flex min-w-0 flex-wrap items-end gap-2">
                  <div className="min-w-0 flex-1 basis-[12rem]">
                    <Field label={t.wf_person_workcenter}>
                      <Select value={wcPick} onChange={(e) => setWcPick(e.target.value)}>
                        <option value="">{t.wf_choose}</option>
                        {workcells.filter((w) => w.isActive).map((w) => (
                          <option key={w.workcellId} value={w.workcellId}>{w.name}</option>
                        ))}
                      </Select>
                    </Field>
                  </div>
                  <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                    <input type="checkbox" className="h-4 w-4" checked={wcPrimary} onChange={(e) => setWcPrimary(e.target.checked)} />
                    {t.wf_person_primary}
                  </label>
                  <SecondaryButton type="button" disabled={wcBusy || !wcPick} onClick={() => void assignWorkcenter()}>
                    <Plus size={14} aria-hidden="true" />{t.wf_person_assignWorkcenter}
                  </SecondaryButton>
                </div>
              ) : null}
              {wcError ? <WfError error={wcError} /> : null}
            </section>

            {/* Org units */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_orgUnits}</SubHeading>
              {data.orgUnits.length === 0 ? (
                <p className="text-xs st-mute">{t.wf_person_noOrgUnits}</p>
              ) : (
                <ul className="flex min-w-0 flex-col gap-1.5">
                  {data.orgUnits.map((u) => (
                    <li key={u.orgUnitId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5">
                      <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="break-words text-sm font-semibold" dir="auto">{u.name}</span>
                        <Pill tone="mute">{unitKindLabel(dict, u.kind)}</Pill>
                        {u.isLead ? <Pill tone="info">{t.wf_person_isLead}</Pill> : null}
                      </div>
                      {canManage ? (
                        <button type="button" onClick={() => void removeOrgUnit(u.orgUnitId)}
                          className="inline-flex min-h-[44px] items-center gap-1 rounded-[var(--r-sm)] px-2 text-xs font-semibold text-[var(--err)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]">
                          <Trash2 size={14} aria-hidden="true" />{t.wf_person_remove}
                        </button>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
              {canManage ? (
                <div className="mt-3 flex min-w-0 flex-wrap items-end gap-2">
                  <div className="min-w-0 flex-1 basis-[12rem]">
                    <Field label={t.wf_person_selectUnit}>
                      <Select value={unitPick} onChange={(e) => setUnitPick(e.target.value)}>
                        <option value="">{t.wf_choose}</option>
                        {orgUnits.filter((u) => !linkedUnitIds.has(u.orgUnitId)).map((u) => (
                          <option key={u.orgUnitId} value={u.orgUnitId}>{u.name} · {unitKindLabel(dict, u.kind)}</option>
                        ))}
                      </Select>
                    </Field>
                  </div>
                  <label className="inline-flex min-h-[44px] items-center gap-2 text-sm">
                    <input type="checkbox" className="h-4 w-4" checked={unitLead} onChange={(e) => setUnitLead(e.target.checked)} />
                    {t.wf_person_isLead}
                  </label>
                  <SecondaryButton type="button" disabled={unitBusy || !unitPick} onClick={() => void addOrgUnit()}>
                    <Plus size={14} aria-hidden="true" />{t.wf_person_addOrgUnit}
                  </SecondaryButton>
                </div>
              ) : null}
              {unitError ? <WfError error={unitError} /> : null}
            </section>

            {/* Documents */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_docs}</SubHeading>
              {documents.loading && !documents.data ? <Skeleton lines={2} announce={false} /> : null}
              {documents.error ? <ErrorBox error={documents.error} onRetry={documents.refresh} /> : null}
              {documents.data && documents.data.length === 0 ? <p className="text-xs st-mute">{t.wf_person_noDocs}</p> : null}
              {documents.data && documents.data.length > 0 ? (
                <ul className="flex min-w-0 flex-col gap-2">
                  {documents.data.map((doc) => (
                    <li key={doc.documentId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                      <div className="min-w-0">
                        <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                          <span className="break-words text-sm font-semibold" dir="auto">{doc.fileName}</span>
                          <Pill tone="mute">{docKindLabel(dict, doc.kind)}</Pill>
                        </div>
                        <p className="mt-0.5 text-xs st-mute tnum">
                          {formatCount(doc.sizeBytes, lang)} {t.wf_date}: {formatDateTime(doc.createdAtUtc, lang)}
                        </p>
                      </div>
                      <SecondaryButton type="button" disabled={docDownloading === doc.documentId}
                        onClick={() => void downloadDocument(doc)}>
                        <Download size={14} aria-hidden="true" />{t.wf_person_download}
                      </SecondaryButton>
                    </li>
                  ))}
                </ul>
              ) : null}
              {canManage ? (
                <div className="mt-3 flex min-w-0 flex-col gap-2">
                  <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                    <Field label={t.wf_person_docKind}>
                      <Select value={docKind} onChange={(e) => setDocKind(e.target.value)}>
                        {DOC_KINDS.map((k) => <option key={k} value={k}>{docKindLabel(dict, k)}</option>)}
                      </Select>
                    </Field>
                    <Field label={t.wf_person_file}>
                      <input type="file" accept=".pdf,.png,.jpg,.jpeg" aria-label={t.wf_person_file}
                        onChange={(e) => setDocFile(e.target.files?.[0] ?? null)}
                        className="block min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-2 py-1.5 text-xs file:me-2 file:rounded-[var(--r-sm)] file:border-0 file:bg-[var(--bg)] file:px-2 file:py-1.5 file:text-xs file:font-semibold" />
                    </Field>
                  </div>
                  {docTouched && !docFile ? <FieldError>{t.wf_person_fileRequired}</FieldError> : null}
                  {docError ? <WfError error={docError} /> : null}
                  <div className="flex justify-end">
                    <SecondaryButton type="button" disabled={docBusy} onClick={() => void uploadDocument()}>
                      <Upload size={14} aria-hidden="true" />{docBusy ? t.wf_person_uploading : t.wf_person_upload}
                    </SecondaryButton>
                  </div>
                </div>
              ) : null}
            </section>

            {/* Competencies + certifications */}
            <div className="grid min-w-0 gap-4 sm:grid-cols-2">
              <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <SubHeading>{t.wf_person_competencies}</SubHeading>
                {competencies.loading && !competencies.data ? <Skeleton lines={2} announce={false} /> : null}
                {competencies.error ? <ErrorBox error={competencies.error} onRetry={competencies.refresh} /> : null}
                {competencies.data && competencies.data.length === 0 ? <p className="text-xs st-mute">{t.wf_person_noCompetencies}</p> : null}
                {competencies.data && competencies.data.length > 0 ? (
                  <ul className="flex min-w-0 flex-col gap-1.5">
                    {competencies.data.map((c) => (
                      <li key={c.skillId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5">
                        <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                          <span className="break-words text-sm font-semibold" dir="auto">{c.skillName}</span>
                          <StatusPill code={c.effectiveStatus || c.status} />
                          {c.verifiedLevelOrdinal != null ? (
                            <Pill tone="ok">{t.wf_level.replace('{number}', String(c.verifiedLevelOrdinal))}</Pill>
                          ) : c.claimedLevelOrdinal != null ? (
                            <Pill tone="mute">{t.wf_comp_claimed}: {t.wf_level.replace('{number}', String(c.claimedLevelOrdinal))}</Pill>
                          ) : null}
                        </div>
                        {c.expiresAtUtc ? (
                          <p className="mt-0.5 text-xs st-mute tnum">{t.wf_comp_expires}: {formatDateTime(c.expiresAtUtc, lang)}</p>
                        ) : null}
                      </li>
                    ))}
                  </ul>
                ) : null}
              </section>
              <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
                <SubHeading>{t.wf_person_certifications}</SubHeading>
                {certifications.loading && !certifications.data ? <Skeleton lines={2} announce={false} /> : null}
                {certifications.error ? <ErrorBox error={certifications.error} onRetry={certifications.refresh} /> : null}
                {certifications.data && certifications.data.length === 0 ? <p className="text-xs st-mute">{t.wf_person_noCertifications}</p> : null}
                {certifications.data && certifications.data.length > 0 ? (
                  <ul className="flex min-w-0 flex-col gap-1.5">
                    {certifications.data.map((c) => (
                      <li key={c.certificationId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5">
                        <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                          <span className="break-words text-sm font-semibold" dir="auto">{c.certificationTypeName}</span>
                          <StatusPill code={c.effectiveStatus || c.status} />
                        </div>
                        <p className="mt-0.5 text-xs st-mute tnum">
                          {c.certificateNumber ? `${c.certificateNumber} · ` : ''}
                          {c.expiryDate ? formatDateOnly(c.expiryDate, lang) : '—'}
                          {c.daysToExpiry != null ? ` · ${t.wf_cert_daysLeft.replace('{days}', String(c.daysToExpiry))}` : ''}
                        </p>
                      </li>
                    ))}
                  </ul>
                ) : null}
              </section>
            </div>

            {/* Workload */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_workload}</SubHeading>
              <p className="mb-2 text-xs st-mute">{t.wf_person_workloadHint}</p>
              {workload.loading && !workload.data ? <Skeleton lines={2} announce={false} /> : null}
              {workload.error ? <ErrorBox error={workload.error} onRetry={workload.refresh} /> : null}
              {workload.data ? (
                <>
                  <dl className="grid min-w-0 grid-cols-2 gap-2 sm:grid-cols-4">
                    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <dt className="text-[0.68rem] st-mute">{t.wf_ov_available}</dt>
                      <dd className="text-sm font-bold tnum">{formatCount(workload.data.availableMinutes, lang)}</dd>
                    </div>
                    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <dt className="text-[0.68rem] st-mute">{t.wf_ov_planned}</dt>
                      <dd className="text-sm font-bold tnum">{formatCount(workload.data.plannedMinutes, lang)}</dd>
                    </div>
                    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <dt className="text-[0.68rem] st-mute">{t.wf_cap_actual}</dt>
                      <dd className="text-sm font-bold tnum">{formatCount(workload.data.actualRecordedMinutes, lang)}</dd>
                    </div>
                    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                      <dt className="text-[0.68rem] st-mute">{t.wf_people_workload}</dt>
                      <dd><StatusPill code={workload.data.workloadIndicator} /></dd>
                    </div>
                  </dl>
                  <p className="mt-1.5 break-words text-xs st-mute" dir="auto">{workload.data.workloadReason}</p>
                  <div className="mt-2 min-w-0">
                    <SubHeading>{t.wf_person_assignedTasks}</SubHeading>
                    {workload.data.assignedTasks.length === 0 ? (
                      <p className="text-xs st-mute">{t.wf_person_workloadEmpty}</p>
                    ) : (
                      <ul className="flex min-w-0 flex-col gap-1.5">
                        {workload.data.assignedTasks.map((task) => (
                          <li key={task.taskId} className="flex min-w-0 flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-xs">
                            <span className="min-w-0 break-words font-semibold" dir="auto">{task.title} · {task.caseNumber}</span>
                            <span className="flex items-center gap-1.5">
                              <StatusPill code={task.status} />
                              {task.dueDate ? <span className="tnum st-mute">{formatDateOnly(task.dueDate, lang)}</span> : null}
                            </span>
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                </>
              ) : null}
            </section>

            {/* Eligibility */}
            <section className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] p-3">
              <SubHeading>{t.wf_person_eligibility}</SubHeading>
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-3">
                <Field label={t.wf_person_elOperationKey}>
                  <TextInput value={elKey} maxLength={64} onChange={(e) => setElKey(e.target.value)} />
                </Field>
                <Field label={t.wf_person_elOperationName}>
                  <TextInput value={elName} maxLength={150} onChange={(e) => setElName(e.target.value)} />
                </Field>
                <Field label={t.wf_person_elWorkcell}>
                  <Select value={elWorkcell} onChange={(e) => setElWorkcell(e.target.value)}>
                    <option value="">{t.wf_none}</option>
                    {workcells.map((w) => <option key={w.workcellId} value={w.workcellId}>{w.name}</option>)}
                  </Select>
                </Field>
              </div>
              <div className="mt-2 flex justify-end">
                <SecondaryButton type="button" disabled={elBusy} onClick={() => void evaluateEligibility()}>
                  {elBusy ? t.wf_saving : t.wf_person_elEvaluate}
                </SecondaryButton>
              </div>
              {elError ? <WfError error={elError} /> : null}
              {elResult ? (
                <div className="mt-3 min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                  <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                    <StatusPill code={elResult.decision} />
                    <span className="tnum text-xs st-mute">{formatDateTime(elResult.evaluatedAtUtc, lang)}</span>
                  </div>
                  <p className="mt-1.5 break-words text-sm font-semibold" dir="auto">{elResult.summary}</p>
                  {elResult.reasons.length > 0 ? (
                    <div className="mt-2">
                      <SubHeading>{t.wf_person_elReasons}</SubHeading>
                      <ul className="flex list-disc flex-col gap-1 ps-5 text-xs">
                        {elResult.reasons.map((r, i) => (
                          <li key={`${r.code}-${i}`} className="break-words" dir="auto">{r.message}</li>
                        ))}
                      </ul>
                    </div>
                  ) : null}
                  <div className="mt-2 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
                    {([
                      [t.wf_person_elSatisfied, elResult.satisfied],
                      [t.wf_person_elMissing, elResult.missing],
                      [t.wf_person_elExpired, elResult.expired],
                      [t.wf_person_elRestricted, elResult.restricted],
                    ] as [string, string[]][]).map(([label, items]) => (
                      <div key={label} className="min-w-0">
                        <div className="text-[0.68rem] font-bold st-mute">{label}</div>
                        {items.length === 0 ? (
                          <p className="text-xs st-mute">—</p>
                        ) : (
                          <ul className="list-disc ps-4 text-xs">
                            {items.map((item, i) => <li key={i} className="break-words" dir="auto">{item}</li>)}
                          </ul>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              ) : (
                <p className="mt-2 text-xs st-mute">{t.wf_person_elNoResult}</p>
              )}
            </section>
            <div className="flex justify-end">
              <SecondaryButton type="button" onClick={onClose}>{t.wf_close}</SecondaryButton>
            </div>
          </>
        ) : null}
        {!data && !profile.loading ? (
          <div className="flex justify-end">
            <SecondaryButton type="button" onClick={onClose}>{t.wf_close}</SecondaryButton>
          </div>
        ) : null}
      </div>
    </Dialog>
  );
}
