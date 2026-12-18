// Module 06: technician certification lifecycle and certification type catalog.

import { useState } from 'react';
import { Plus, RefreshCw } from 'lucide-react';
import { api } from '../../api/client';
import { useApi } from '../useApi';
import {
  Button, Dialog, Empty, ErrorBox, Field, Pill, SecondaryButton, Section, Select,
  Skeleton, TextArea, TextInput,
} from '../ui';
import { useLang } from '../../i18n/lang';
import { formatDateOnly, formatDateTime } from '../../i18n/format';
import type { CertificationTypeView, TechnicianCertificationView } from './workforceTypes';
import { FieldError, InlineNotice, StatusPill, WfError } from './workforceBits';
import { certificationTone, dateOnlyOrNull } from './workforceUi';

const CERT_STATUSES = ['Draft', 'Submitted', 'PendingVerification', 'Verified', 'ExpiringSoon', 'Expired', 'Rejected', 'Suspended', 'Revoked', 'Superseded', 'Renewed'];

interface Props {
  orgId: string;
  canManage: boolean;
  canManageSkills: boolean;
  canVerify: boolean;
  certTypes: CertificationTypeView[];
  members: { membershipId: string; displayName: string }[];
  onSharedChanged: () => void;
}

export function WorkforceCertificationsTab({
  orgId, canManage, canManageSkills, canVerify, certTypes, members, onSharedChanged,
}: Props) {
  const { t, lang } = useLang();
  const base = `/orgs/${orgId}/workforce`;
  const [statusFilter, setStatusFilter] = useState('');
  const [memberFilter, setMemberFilter] = useState('');
  const [expiringOnly, setExpiringOnly] = useState(false);
  const params = new URLSearchParams();
  if (statusFilter) params.set('status', statusFilter);
  if (memberFilter) params.set('membershipId', memberFilter);
  if (expiringOnly) params.set('expiring', 'true');
  const list = useApi<TechnicianCertificationView[]>(`${base}/certifications${params.toString() ? `?${params.toString()}` : ''}`);

  const [notice, setNotice] = useState('');
  const [rowError, setRowError] = useState<unknown>(null);
  const records = list.data ?? [];
  const activeTypes = certTypes.filter((c) => c.isActive);

  function refresh() { list.refresh(); onSharedChanged(); }

  // ---- create record ----
  const [newOpen, setNewOpen] = useState(false);
  const [newDraft, setNewDraft] = useState({
    membershipId: '', certificationTypeId: '', certificateNumber: '', issuingOrganization: '',
    issueDate: '', expiryDate: '',
  });
  const [newBusy, setNewBusy] = useState(false);
  const [newError, setNewError] = useState<unknown>(null);
  const [newTouched, setNewTouched] = useState(false);
  function openNew() {
    setNewDraft({
      membershipId: members[0]?.membershipId ?? '', certificationTypeId: activeTypes[0]?.certificationTypeId ?? '',
      certificateNumber: '', issuingOrganization: '', issueDate: '', expiryDate: '',
    });
    setNewTouched(false); setNewError(null); setNewOpen(true);
  }
  async function saveNew() {
    setNewTouched(true); setNewError(null);
    if (!newDraft.membershipId || !newDraft.certificationTypeId) return;
    setNewBusy(true);
    try {
      await api(`${base}/certifications`, {
        method: 'POST',
        body: JSON.stringify({
          membershipId: newDraft.membershipId,
          certificationTypeId: newDraft.certificationTypeId,
          certificateNumber: newDraft.certificateNumber.trim() || null,
          issuingOrganization: newDraft.issuingOrganization.trim() || null,
          issueDate: dateOnlyOrNull(newDraft.issueDate),
          expiryDate: dateOnlyOrNull(newDraft.expiryDate),
          supportingDocumentId: null, notes: null,
        }),
      });
      setNewOpen(false); setNotice(t.wf_saved); refresh();
    } catch (e) { setNewError(e); } finally { setNewBusy(false); }
  }

  // ---- lifecycle action ----
  type Action = 'verify' | 'reject' | 'renew' | 'status';
  const [action, setAction] = useState<Action | null>(null);
  const [target, setTarget] = useState<TechnicianCertificationView | null>(null);
  const [actNote, setActNote] = useState('');
  const [actMethod, setActMethod] = useState('Document review');
  const [actNumber, setActNumber] = useState('');
  const [actIssuer, setActIssuer] = useState('');
  const [actIssue, setActIssue] = useState('');
  const [actExpiry, setActExpiry] = useState('');
  const [actRestrictions, setActRestrictions] = useState('');
  const [actStatus, setActStatus] = useState('Suspended');
  const [actBusy, setActBusy] = useState(false);
  const [actError, setActError] = useState<unknown>(null);
  const [actTouched, setActTouched] = useState(false);
  const [rowBusyId, setRowBusyId] = useState<string | null>(null);

  function openAction(kind: Action, c: TechnicianCertificationView) {
    setTarget(c); setAction(kind); setActNote('');
    setActMethod('Document review');
    setActNumber(c.certificateNumber ?? ''); setActIssuer(c.issuingOrganization ?? '');
    setActIssue(c.issueDate ?? ''); setActExpiry(c.expiryDate ?? '');
    setActRestrictions(c.restrictions ?? '');
    setActStatus(c.status === 'Suspended' || c.status === 'Revoked' ? 'Verified' : 'Suspended');
    setActError(null); setActTouched(false);
  }

  async function submitAction() {
    if (!target || !action) return;
    setActTouched(true); setActError(null);
    if (action !== 'renew' && actNote.trim().length < 3) return;
    setActBusy(true);
    try {
      if (action === 'verify') {
        await api(`${base}/certifications/${target.certificationId}/verify`, {
          method: 'POST',
          body: JSON.stringify({
            verificationMethod: actMethod.trim() || null,
            certificateNumber: actNumber.trim() || null,
            issuingOrganization: actIssuer.trim() || null,
            issueDate: dateOnlyOrNull(actIssue),
            expiryDate: dateOnlyOrNull(actExpiry),
            restrictions: actRestrictions.trim() || null,
            note: actNote.trim(), expectedRowVersion: target.rowVersion,
          }),
        });
      } else if (action === 'reject') {
        await api(`${base}/certifications/${target.certificationId}/reject`, {
          method: 'POST', body: JSON.stringify({ reason: actNote.trim(), expectedRowVersion: target.rowVersion }),
        });
      } else if (action === 'renew') {
        await api(`${base}/certifications/${target.certificationId}/renew`, {
          method: 'POST',
          body: JSON.stringify({
            certificateNumber: actNumber.trim() || null,
            issuingOrganization: actIssuer.trim() || null,
            issueDate: dateOnlyOrNull(actIssue),
            expiryDate: dateOnlyOrNull(actExpiry),
            supportingDocumentId: null, notes: actNote.trim() || null,
            expectedRowVersion: target.rowVersion,
          }),
        });
      } else if (action === 'status') {
        await api(`${base}/certifications/${target.certificationId}/status`, {
          method: 'POST',
          body: JSON.stringify({ status: actStatus, reason: actNote.trim(), expectedRowVersion: target.rowVersion }),
        });
      }
      setAction(null); setTarget(null); setNotice(t.wf_saved); refresh();
    } catch (e) { setActError(e); } finally { setActBusy(false); }
  }

  async function submitForVerification(c: TechnicianCertificationView) {
    setRowBusyId(c.certificationId); setNotice(''); setRowError(null);
    try {
      await api(`${base}/certifications/${c.certificationId}/submit`, {
        method: 'POST', body: JSON.stringify({ note: null }),
      });
      setNotice(t.wf_saved); refresh();
    } catch (e) { setRowError(e); } finally { setRowBusyId(null); }
  }

  // ---- certification types ----
  const [typeOpen, setTypeOpen] = useState(false);
  const [typeEdit, setTypeEdit] = useState<CertificationTypeView | null>(null);
  const [typeDraft, setTypeDraft] = useState({
    code: '', name: '', issuingOrganization: '', requiredIssuingBody: '', description: '',
    defaultValidityMonths: '', renewalRequirements: '', isMandatory: false,
  });
  const [typeBusy, setTypeBusy] = useState(false);
  const [typeError, setTypeError] = useState<unknown>(null);
  const [typeTouched, setTypeTouched] = useState(false);

  function openTypeCreate() {
    setTypeEdit(null);
    setTypeDraft({ code: '', name: '', issuingOrganization: '', requiredIssuingBody: '', description: '', defaultValidityMonths: '', renewalRequirements: '', isMandatory: false });
    setTypeTouched(false); setTypeError(null); setTypeOpen(true);
  }
  function openTypeEdit(c: CertificationTypeView) {
    setTypeEdit(c);
    setTypeDraft({
      code: c.code, name: c.name, issuingOrganization: c.issuingOrganization ?? '',
      requiredIssuingBody: c.requiredIssuingBody ?? '', description: c.description ?? '',
      defaultValidityMonths: c.defaultValidityMonths == null ? '' : String(c.defaultValidityMonths),
      renewalRequirements: c.renewalRequirements ?? '', isMandatory: c.isMandatory,
    });
    setTypeTouched(false); setTypeError(null); setTypeOpen(true);
  }
  async function saveType() {
    setTypeTouched(true); setTypeError(null);
    if (typeDraft.code.trim().length < 1 || typeDraft.name.trim().length < 2) return;
    if (typeDraft.defaultValidityMonths.trim() !== '') {
      const n = Number(typeDraft.defaultValidityMonths);
      if (!Number.isInteger(n) || n < 1 || n > 240) return;
    }
    setTypeBusy(true);
    try {
      const payload = {
        code: typeDraft.code.trim(), name: typeDraft.name.trim(),
        issuingOrganization: typeDraft.issuingOrganization.trim() || null,
        requiredIssuingBody: typeDraft.requiredIssuingBody.trim() || null,
        description: typeDraft.description.trim() || null,
        category: typeEdit?.category ?? null,
        defaultValidityMonths: typeDraft.defaultValidityMonths.trim() === '' ? null : Number(typeDraft.defaultValidityMonths),
        renewalRequirements: typeDraft.renewalRequirements.trim() || null,
        isMandatory: typeDraft.isMandatory,
        applicableOperations: typeEdit?.applicableOperations ?? [],
        applicableSkillIds: typeEdit?.applicableSkillIds ?? [],
        isActive: typeEdit?.isActive ?? true,
        expectedRowVersion: typeEdit?.rowVersion ?? null,
      };
      if (typeEdit) {
        await api(`${base}/certification-types/${typeEdit.certificationTypeId}`, { method: 'PUT', body: JSON.stringify(payload) });
      } else {
        const { expectedRowVersion: _rv, ...createPayload } = payload;
        await api(`${base}/certification-types`, { method: 'POST', body: JSON.stringify(createPayload) });
      }
      setTypeOpen(false); setNotice(t.wf_saved); refresh();
    } catch (e) { setTypeError(e); } finally { setTypeBusy(false); }
  }

  const actionTitle = action === 'verify' ? t.wf_cert_verifyTitle
    : action === 'reject' ? t.wf_cert_rejectTitle
      : action === 'renew' ? t.wf_cert_renewTitle : t.wf_cert_statusChange;

  return (
    <div className="flex min-w-0 flex-col gap-4">
      <InlineNotice>{notice}</InlineNotice>

      <Section
        title={t.wf_cert_title}
        hint={t.wf_cert_hint}
        action={(
          <div className="flex flex-wrap items-center gap-2">
            <SecondaryButton type="button" onClick={() => { list.refresh(); onSharedChanged(); }}>
              <RefreshCw size={14} aria-hidden="true" />{t.wf_refresh}
            </SecondaryButton>
            {canManage ? (
              <Button type="button" onClick={openNew}><Plus size={14} aria-hidden="true" />{t.wf_cert_new}</Button>
            ) : null}
          </div>
        )}
      >
        <div className="mb-3 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-3">
          <Field label={t.wf_status}>
            <Select value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">{t.wf_people_statusAll}</option>
              {CERT_STATUSES.map((s) => <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>)}
            </Select>
          </Field>
          <Field label={t.wf_cert_member}>
            <Select value={memberFilter} onChange={(e) => setMemberFilter(e.target.value)}>
              <option value="">{t.wf_all}</option>
              {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
            </Select>
          </Field>
          <label className="inline-flex min-h-[44px] items-center gap-2 self-end text-sm">
            <input type="checkbox" className="h-4 w-4" checked={expiringOnly}
              onChange={(e) => setExpiringOnly(e.target.checked)} />
            {t.wf_cert_expiringOnly}
          </label>
        </div>

        {list.loading && !list.data ? <Skeleton lines={4} /> : null}
        {list.error ? <ErrorBox error={list.error} onRetry={list.refresh} /> : null}
        {rowError ? <WfError error={rowError} /> : null}
        {list.data && records.length === 0 ? <Empty>{t.wf_cert_empty}</Empty> : null}
        {records.length > 0 ? (
          <ul className="flex min-w-0 flex-col gap-2">
            {records.map((c) => {
              const open = ['Submitted', 'PendingVerification'].includes(c.status);
              const canRenew = ['Verified', 'ExpiringSoon', 'Expired'].includes(c.effectiveStatus || c.status) && canManage;
              const canStatus = canVerify && (
                ['Verified', 'ExpiringSoon'].includes(c.effectiveStatus || c.status)
                || ['Suspended', 'Revoked'].includes(c.status)
              );
              return (
                <li key={c.certificationId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                  <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                    <div className="min-w-0 flex-1 basis-[min(100%,16rem)]">
                      <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                        <span className="break-words text-sm font-bold" dir="auto">{c.memberName}</span>
                        <span aria-hidden="true">·</span>
                        <span className="break-words text-sm font-semibold" dir="auto">{c.certificationTypeName}</span>
                        <StatusPill code={c.effectiveStatus || c.status} tone={certificationTone(c.effectiveStatus || c.status)} />
                        {c.effectiveStatus && c.effectiveStatus !== c.status ? (
                          <Pill tone="mute">{t.wf_status}: {t[`wf_st_${c.status}` as keyof typeof t]}</Pill>
                        ) : null}
                        {c.daysToExpiry != null ? (
                          <Pill tone={c.daysToExpiry < 0 ? 'err' : c.daysToExpiry <= 30 ? 'warn' : 'mute'}>
                            {t.wf_cert_daysLeft.replace('{days}', String(c.daysToExpiry))}
                          </Pill>
                        ) : null}
                      </div>
                      <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                        {c.certificateNumber ? <span dir="auto">{t.wf_cert_number}: {c.certificateNumber}</span> : null}
                        {c.issuingOrganization ? <span dir="auto">{t.wf_cert_issuer}: {c.issuingOrganization}</span> : null}
                        {c.issueDate ? <span className="tnum">{t.wf_cert_issueDate}: {formatDateOnly(c.issueDate, lang)}</span> : null}
                        {c.expiryDate ? <span className="tnum">{t.wf_cert_expiryDate}: {formatDateOnly(c.expiryDate, lang)}</span> : null}
                        {c.verifiedAtUtc ? <span className="tnum">{t.wf_cert_verifiedAt}: {formatDateTime(c.verifiedAtUtc, lang)}</span> : null}
                      </div>
                      {c.reviewerName ? <p className="mt-1 text-xs st-mute">{t.wf_avail_reviewedBy}: {c.reviewerName}</p> : null}
                      {c.restrictions ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{t.wf_cert_restrictions}: {c.restrictions}</p> : null}
                      {c.notes ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{c.notes}</p> : null}
                    </div>
                    <div className="flex min-w-0 flex-wrap items-center gap-2">
                      {c.status === 'Draft' && (canManage || canVerify) ? (
                        <SecondaryButton type="button" disabled={rowBusyId === c.certificationId}
                          onClick={() => void submitForVerification(c)}>
                          {t.wf_cert_submit}
                        </SecondaryButton>
                      ) : null}
                      {open && canVerify ? (
                        <>
                          <Button type="button" onClick={() => openAction('verify', c)}>{t.wf_cert_verify}</Button>
                          <SecondaryButton type="button" onClick={() => openAction('reject', c)}>{t.wf_comp_reject}</SecondaryButton>
                        </>
                      ) : null}
                      {canRenew ? (
                        <SecondaryButton type="button" onClick={() => openAction('renew', c)}>{t.wf_cert_renew}</SecondaryButton>
                      ) : null}
                      {canStatus ? (
                        <SecondaryButton type="button" onClick={() => openAction('status', c)}>{t.wf_cert_statusChange}</SecondaryButton>
                      ) : null}
                    </div>
                  </div>
                </li>
              );
            })}
          </ul>
        ) : null}
      </Section>

      <Section
        title={t.wf_ct_title}
        hint={t.wf_ct_hint}
        action={canManageSkills ? (
          <SecondaryButton type="button" onClick={openTypeCreate}><Plus size={14} aria-hidden="true" />{t.wf_ct_new}</SecondaryButton>
        ) : undefined}
      >
        {certTypes.length === 0 ? <Empty>{t.wf_ct_empty}</Empty> : (
          <ul className="flex min-w-0 flex-col gap-2">
            {certTypes.map((ct) => (
              <li key={ct.certificationTypeId} className="flex min-w-0 flex-wrap items-start justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2">
                <div className="min-w-0 flex-1 basis-[min(100%,14rem)]">
                  <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                    <span className="break-words text-sm font-semibold" dir="auto">{ct.name}</span>
                    <Pill tone="mute">{ct.code}</Pill>
                    {ct.isMandatory ? <Pill tone="warn">{t.wf_ct_mandatory}</Pill> : null}
                    {ct.isActive ? <StatusPill code="Active" tone="ok" /> : <Pill tone="mute">{t.wf_skills_inactive}</Pill>}
                    {ct.defaultValidityMonths != null ? (
                      <Pill tone="mute">{t.wf_ct_validityMonths}: {ct.defaultValidityMonths}</Pill>
                    ) : null}
                  </div>
                  <div className="mt-1 flex min-w-0 flex-wrap gap-x-3 gap-y-1 text-xs st-mute">
                    {ct.issuingOrganization ? <span dir="auto">{t.wf_ct_issuingOrg}: {ct.issuingOrganization}</span> : null}
                    {ct.requiredIssuingBody ? <span dir="auto">{t.wf_ct_requiredBody}: {ct.requiredIssuingBody}</span> : null}
                  </div>
                  {ct.renewalRequirements ? <p className="mt-1 break-words text-xs st-mute" dir="auto">{t.wf_ct_renewal}: {ct.renewalRequirements}</p> : null}
                </div>
                {canManageSkills ? (
                  <SecondaryButton type="button" onClick={() => openTypeEdit(ct)}>{t.wf_edit}</SecondaryButton>
                ) : null}
              </li>
            ))}
          </ul>
        )}
      </Section>

      {/* Create record */}
      {newOpen ? (
        <Dialog title={t.wf_cert_newTitle} onClose={() => setNewOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveNew(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_cert_member}>
                <Select value={newDraft.membershipId} required onChange={(e) => setNewDraft({ ...newDraft, membershipId: e.target.value })}>
                  <option value="">{t.wf_choose}</option>
                  {members.map((m) => <option key={m.membershipId} value={m.membershipId}>{m.displayName}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_cert_type}>
                <Select value={newDraft.certificationTypeId} required onChange={(e) => setNewDraft({ ...newDraft, certificationTypeId: e.target.value })}>
                  <option value="">{t.wf_choose}</option>
                  {activeTypes.map((c) => <option key={c.certificationTypeId} value={c.certificationTypeId}>{c.name}</option>)}
                </Select>
              </Field>
              <Field label={t.wf_cert_number}>
                <TextInput value={newDraft.certificateNumber} maxLength={120}
                  onChange={(e) => setNewDraft({ ...newDraft, certificateNumber: e.target.value })} />
              </Field>
              <Field label={t.wf_cert_issuer}>
                <TextInput value={newDraft.issuingOrganization} maxLength={200}
                  onChange={(e) => setNewDraft({ ...newDraft, issuingOrganization: e.target.value })} />
              </Field>
              <Field label={t.wf_cert_issueDate}>
                <TextInput type="date" value={newDraft.issueDate} onChange={(e) => setNewDraft({ ...newDraft, issueDate: e.target.value })} />
              </Field>
              <Field label={t.wf_cert_expiryDate}>
                <TextInput type="date" value={newDraft.expiryDate} onChange={(e) => setNewDraft({ ...newDraft, expiryDate: e.target.value })} />
              </Field>
            </div>
            {newTouched && (!newDraft.membershipId || !newDraft.certificationTypeId) ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {newError ? <WfError error={newError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setNewOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={newBusy}>{newBusy ? t.wf_saving : t.wf_create}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {/* Lifecycle action */}
      {action && target ? (
        <Dialog title={actionTitle} onClose={() => { setAction(null); setTarget(null); }} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void submitAction(); }}>
            <p className="break-words text-sm">
              <span className="font-semibold" dir="auto">{target.memberName}</span> · <span dir="auto">{target.certificationTypeName}</span>
            </p>
            {action === 'verify' ? (
              <>
                <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                  <Field label={t.wf_cert_verifyMethod}>
                    <TextInput value={actMethod} maxLength={120} onChange={(e) => setActMethod(e.target.value)} />
                  </Field>
                  <Field label={t.wf_cert_number}>
                    <TextInput value={actNumber} maxLength={120} onChange={(e) => setActNumber(e.target.value)} />
                  </Field>
                  <Field label={t.wf_cert_issuer}>
                    <TextInput value={actIssuer} maxLength={200} onChange={(e) => setActIssuer(e.target.value)} />
                  </Field>
                  <Field label={t.wf_cert_issueDate}>
                    <TextInput type="date" value={actIssue} onChange={(e) => setActIssue(e.target.value)} />
                  </Field>
                  <Field label={t.wf_cert_expiryDate}>
                    <TextInput type="date" value={actExpiry} onChange={(e) => setActExpiry(e.target.value)} />
                  </Field>
                  <Field label={t.wf_cert_restrictions}>
                    <TextInput value={actRestrictions} maxLength={500} onChange={(e) => setActRestrictions(e.target.value)} />
                  </Field>
                </div>
              </>
            ) : null}
            {action === 'renew' ? (
              <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
                <Field label={t.wf_cert_number}>
                  <TextInput value={actNumber} maxLength={120} onChange={(e) => setActNumber(e.target.value)} />
                </Field>
                <Field label={t.wf_cert_issuer}>
                  <TextInput value={actIssuer} maxLength={200} onChange={(e) => setActIssuer(e.target.value)} />
                </Field>
                <Field label={t.wf_cert_issueDate}>
                  <TextInput type="date" value={actIssue} onChange={(e) => setActIssue(e.target.value)} />
                </Field>
                <Field label={t.wf_cert_expiryDate}>
                  <TextInput type="date" value={actExpiry} onChange={(e) => setActExpiry(e.target.value)} />
                </Field>
              </div>
            ) : null}
            {action === 'status' ? (
              <Field label={t.wf_comp_statusSelect}>
                <Select value={actStatus} onChange={(e) => setActStatus(e.target.value)}>
                  {['Suspended', 'Revoked', 'Verified'].map((s) => (
                    <option key={s} value={s}>{t[`wf_st_${s}` as keyof typeof t]}</option>
                  ))}
                </Select>
              </Field>
            ) : null}
            <Field label={action === 'reject' ? t.wf_reason : action === 'renew' ? t.wf_notes : action === 'status' ? t.wf_reason : t.wf_cert_verifyNote}>
              <TextArea value={actNote} maxLength={1000} required={action !== 'renew'} onChange={(e) => setActNote(e.target.value)} />
            </Field>
            {actTouched && action !== 'renew' && actNote.trim().length < 3 ? <FieldError>{t.wf_invalidForm}</FieldError> : null}
            {actError ? <WfError error={actError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => { setAction(null); setTarget(null); }}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={actBusy}>{actBusy ? t.wf_saving : t.wf_apply}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}

      {/* Certification type dialog */}
      {typeOpen ? (
        <Dialog title={typeEdit ? t.wf_edit : t.wf_ct_newTitle} onClose={() => setTypeOpen(false)} wide>
          <form className="flex min-w-0 flex-col gap-3" onSubmit={(e) => { e.preventDefault(); void saveType(); }}>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.wf_name}>
                <TextInput value={typeDraft.name} maxLength={150} required onChange={(e) => setTypeDraft({ ...typeDraft, name: e.target.value })} />
              </Field>
              <Field label={t.wf_code}>
                <TextInput value={typeDraft.code} maxLength={64} required onChange={(e) => setTypeDraft({ ...typeDraft, code: e.target.value })} />
              </Field>
              <Field label={t.wf_ct_issuingOrg}>
                <TextInput value={typeDraft.issuingOrganization} maxLength={200}
                  onChange={(e) => setTypeDraft({ ...typeDraft, issuingOrganization: e.target.value })} />
              </Field>
              <Field label={t.wf_ct_requiredBody}>
                <TextInput value={typeDraft.requiredIssuingBody} maxLength={200}
                  onChange={(e) => setTypeDraft({ ...typeDraft, requiredIssuingBody: e.target.value })} />
              </Field>
              <Field label={t.wf_ct_validityMonths}>
                <TextInput type="number" min={1} max={240} value={typeDraft.defaultValidityMonths}
                  onChange={(e) => setTypeDraft({ ...typeDraft, defaultValidityMonths: e.target.value })} />
              </Field>
              <label className="inline-flex min-h-[44px] items-center gap-2 self-end text-sm">
                <input type="checkbox" className="h-4 w-4" checked={typeDraft.isMandatory}
                  onChange={(e) => setTypeDraft({ ...typeDraft, isMandatory: e.target.checked })} />
                {t.wf_ct_mandatory}
              </label>
            </div>
            <Field label={t.wf_description}>
              <TextArea value={typeDraft.description} onChange={(e) => setTypeDraft({ ...typeDraft, description: e.target.value })} />
            </Field>
            <Field label={t.wf_ct_renewal}>
              <TextArea value={typeDraft.renewalRequirements}
                onChange={(e) => setTypeDraft({ ...typeDraft, renewalRequirements: e.target.value })} />
            </Field>
            {typeTouched && (typeDraft.code.trim().length < 1 || typeDraft.name.trim().length < 2) ? (
              <FieldError>{t.wf_invalidForm}</FieldError>
            ) : null}
            {typeError ? <WfError error={typeError} /> : null}
            <div className="flex flex-wrap justify-end gap-2">
              <SecondaryButton type="button" onClick={() => setTypeOpen(false)}>{t.wf_cancel}</SecondaryButton>
              <Button type="submit" disabled={typeBusy}>{typeBusy ? t.wf_saving : t.wf_save}</Button>
            </div>
          </form>
        </Dialog>
      ) : null}
    </div>
  );
}
