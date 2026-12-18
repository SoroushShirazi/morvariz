// Module 08: private evidence store (PDF/PNG/JPEG through IFileStore) and
// investigation findings with independent review.
import { useRef, useState } from 'react';
import { api, apiDownload, apiUpload } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import {
  Button, ErrorBox, Field, MutationStatus, Section, Select, Skeleton,
  TextArea, TextInput, useMutation,
} from '../ui';
import { useApi } from '../useApi';
import { formatBytes, saveBlob } from '../qualityPlans/shared';
import type {
  CapaEvidenceView, CapaFindingView, CapaInvestigationView,
} from './types';
import {
  EVIDENCE_CATEGORIES, FINDING_CATEGORIES, humanize, joinIds, joinLines,
  splitIds, splitLines, toneFor,
} from './shared';

export function CapaEvidencePanel({
  orgId, capaId, can, open, onChanged,
}: {
  orgId: string; capaId: string; can: (p: string) => boolean; open: boolean; onChanged: () => void;
}) {
  const { t, lang } = useLang();
  const evidence = useApi<CapaEvidenceView[]>(`/orgs/${orgId}/capa/${capaId}/evidence`);
  const findings = useApi<CapaFindingView[]>(`/orgs/${orgId}/capa/${capaId}/findings`);
  const investigations = useApi<CapaInvestigationView[]>(`/orgs/${orgId}/capa/${capaId}/investigations`);
  const latestInv = (investigations.data ?? []).slice().sort((a, b) =>
    (b.createdAtUtc ?? '').localeCompare(a.createdAtUtc ?? ''))[0] ?? null;
  const mutation = useMutation();
  const fileRef = useRef<HTMLInputElement>(null);
  const [file, setFile] = useState<File | null>(null);
  const [category, setCategory] = useState('Direct');
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [sourceRef, setSourceRef] = useState('');
  const [actionId, setActionId] = useState('');
  const [rootCauseId, setRootCauseId] = useState('');
  const [findingId, setFindingId] = useState('');
  const [checkId, setCheckId] = useState('');

  async function upload() {
    if (!file) return;
    const form = new FormData();
    form.append('file', file);
    form.append('category', category);
    form.append('title', title.trim());
    if (description.trim()) form.append('description', description.trim());
    if (sourceRef.trim()) form.append('sourceReference', sourceRef.trim());
    if (latestInv) form.append('investigationId', latestInv.investigationId);
    if (actionId.trim()) form.append('actionId', actionId.trim());
    if (rootCauseId.trim()) form.append('rootCauseId', rootCauseId.trim());
    if (findingId.trim()) form.append('findingId', findingId.trim());
    if (checkId.trim()) form.append('checkId', checkId.trim());
    await mutation.run(() => apiUpload(`/orgs/${orgId}/capa/${capaId}/evidence`, form),
      () => {
        evidence.refresh(); onChanged(); setTitle(''); setDescription(''); setSourceRef('');
        setFile(null); if (fileRef.current) fileRef.current.value = '';
      });
  }
  async function download(row: CapaEvidenceView) {
    await mutation.run(async () => {
      const blob = await apiDownload(`/orgs/${orgId}/capa/evidence/${row.evidenceId}/download`);
      saveBlob(blob, row.fileName);
    });
  }

  return (
    <div className="flex min-w-0 flex-col gap-3">
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mb-2"><ErrorBox error={mutation.error} /></div> : null}
      <Section title={t.capa_ws_evidence} hint={t.capa_ev_hint}>
        {evidence.error && !evidence.data ? <ErrorBox error={evidence.error} onRetry={evidence.refresh} /> : null}
        {evidence.loading && !evidence.data ? <Skeleton lines={3} /> : null}
        {evidence.data && evidence.data.length === 0 ? <p className="text-sm st-mute">{t.capa_ev_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(evidence.data ?? []).map((e) => (
            <li key={e.evidenceId} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-2.5">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <div className="break-words text-sm font-semibold">{e.title} <span className="text-xs st-mute">v{e.version}</span></div>
                  <div className="text-xs break-words st-mute">{humanize(e.category)} · {e.fileName} · {formatBytes(e.sizeBytes)} · {e.contentType}</div>
                  <div className="text-xs st-faint">{e.uploadedByName ?? e.uploadedByMembershipId.slice(0, 8)} · {formatDateTime(e.uploadedAtUtc, lang)} · SHA-256 {e.sha256.slice(0, 12)}…</div>
                  <div className="font-mono text-[0.68rem] break-all st-faint" dir="ltr">{e.evidenceId}</div>
                  {e.description ? <p className="mt-1 break-words text-xs st-mute">{e.description}</p> : null}
                </div>
                <Button type="button" disabled={mutation.busy} onClick={() => void download(e)}>{t.capa_ev_download}</Button>
              </div>
            </li>
          ))}
        </ul>
        {can('capa.manage') && open ? (
          <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
            <h3 className="text-sm font-semibold">{t.capa_ev_upload}</h3>
            <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
              <Field label={t.capa_ev_category}>
                <Select value={category} onChange={(e) => setCategory(e.target.value)}>
                  {EVIDENCE_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
                </Select>
              </Field>
              <Field label={t.capa_ev_title}><TextInput value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} /></Field>
              <Field label={t.capa_ev_desc}><TextInput value={description} onChange={(e) => setDescription(e.target.value)} maxLength={1000} /></Field>
              <Field label={t.capa_ev_source}><TextInput value={sourceRef} onChange={(e) => setSourceRef(e.target.value)} maxLength={300} /></Field>
              <Field label={t.capa_ev_file}>
                <input ref={fileRef} type="file" accept="application/pdf,image/png,image/jpeg"
                  onChange={(e) => setFile(e.target.files?.[0] ?? null)}
                  className="block min-h-[44px] w-full min-w-0 rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] p-2 text-sm" />
              </Field>
              <div className="grid grid-cols-1 gap-2">
                <Field label={`${t.capa_ev_investigation} (${latestInv ? latestInv.investigationId.slice(0, 8) : '—'})`}>
                  <TextInput value={latestInv?.investigationId ?? ''} readOnly disabled />
                </Field>
              </div>
              <Field label={t.capa_ev_action}><TextInput value={actionId} onChange={(e) => setActionId(e.target.value)} placeholder="GUID" /></Field>
              <Field label={t.capa_rc_desc}><TextInput value={rootCauseId} onChange={(e) => setRootCauseId(e.target.value)} placeholder="Root cause GUID" /></Field>
              <Field label={t.capa_fn_add}><TextInput value={findingId} onChange={(e) => setFindingId(e.target.value)} placeholder="Finding GUID" /></Field>
              <Field label={t.capa_ef_check_add}><TextInput value={checkId} onChange={(e) => setCheckId(e.target.value)} placeholder="Check GUID" /></Field>
            </div>
            <div><Button type="button" disabled={mutation.busy || !file || title.trim().length < 3} onClick={() => void upload()}>{t.capa_ev_upload}</Button></div>
          </div>
        ) : null}
      </Section>

      <Section title={t.capa_ws_findings}>
        {findings.error && !findings.data ? <ErrorBox error={findings.error} onRetry={findings.refresh} /> : null}
        {findings.loading && !findings.data ? <Skeleton lines={3} /> : null}
        {findings.data && findings.data.length === 0 ? <p className="text-sm st-mute">{t.capa_fn_none}</p> : null}
        <ul className="flex flex-col gap-2">
          {(findings.data ?? []).map((f) => (
            <FindingRow key={f.findingId} orgId={orgId} capaId={capaId} row={f}
              canManage={can('capa.manage') && open} canReview={can('capa.review') && open}
              onChanged={() => { findings.refresh(); onChanged(); }} />
          ))}
        </ul>
        {can('capa.manage') && open && latestInv && !['Concluded', 'Inconclusive', 'Cancelled'].includes(latestInv.status) ? (
          <CreateFindingForm key={latestInv.investigationId} orgId={orgId} invId={latestInv.investigationId}
            onCreated={() => { findings.refresh(); onChanged(); }} />
        ) : null}
      </Section>
    </div>
  );
}

function CreateFindingForm({
  orgId, invId, onCreated,
}: { orgId: string; invId: string; onCreated: () => void }) {
  const { t } = useLang();
  const mutation = useMutation();
  const [reference, setReference] = useState('');
  const [description, setDescription] = useState('');
  const [category, setCategory] = useState('Observation');
  const [confidence, setConfidence] = useState('');
  const [evidenceIds, setEvidenceIds] = useState('');
  const [sources, setSources] = useState('');
  async function create() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/investigations/${invId}/findings`, {
      method: 'POST',
      body: JSON.stringify({
        reference: reference.trim() || null, description: description.trim(),
        category, confidence: confidence.trim() || null,
        evidenceIds: splitIds(evidenceIds), sourceRecords: splitLines(sources), expectedRowVersion: null,
      }),
    }), () => { onCreated(); setReference(''); setDescription(''); setConfidence(''); setEvidenceIds(''); setSources(''); });
  }
  return (
    <div className="mt-3 flex flex-col gap-3 border-t border-[var(--border)] pt-3">
      <h3 className="text-sm font-semibold">{t.capa_fn_add}</h3>
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <ErrorBox error={mutation.error} /> : null}
      <div className="grid min-w-0 grid-cols-1 gap-3 sm:grid-cols-2">
        <Field label={t.capa_fn_ref}><TextInput value={reference} onChange={(e) => setReference(e.target.value)} maxLength={80} /></Field>
        <Field label={t.capa_fn_category}>
          <Select value={category} onChange={(e) => setCategory(e.target.value)}>
            {FINDING_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
          </Select>
        </Field>
        <Field label={t.capa_fn_confidence}><TextInput value={confidence} onChange={(e) => setConfidence(e.target.value)} maxLength={80} /></Field>
        <Field label={t.capa_fn_evidence}><TextInput value={evidenceIds} onChange={(e) => setEvidenceIds(e.target.value)} /></Field>
      </div>
      <Field label={t.capa_fn_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={3000} /></Field>
      <Field label={t.capa_fn_sources}><TextArea value={sources} onChange={(e) => setSources(e.target.value)} rows={2} /></Field>
      <div><Button type="button" disabled={mutation.busy || description.trim().length < 5} onClick={() => void create()}>{t.capa_fn_add}</Button></div>
    </div>
  );
}

function FindingRow({
  orgId, capaId, row, canManage, canReview, onChanged,
}: {
  orgId: string; capaId: string; row: CapaFindingView;
  canManage: boolean; canReview: boolean; onChanged: () => void;
}) {
  const { t } = useLang();
  const mutation = useMutation();
  const [note, setNote] = useState('');
  const [editing, setEditing] = useState(false);
  const [description, setDescription] = useState(row.description);
  const [category, setCategory] = useState(row.category);
  const [confidence, setConfidence] = useState(row.confidence ?? '');
  const [evidenceIds, setEvidenceIds] = useState(joinIds(row.evidenceIds));
  const [sources, setSources] = useState(joinLines(row.sourceRecords));
  const [reference, setReference] = useState(row.reference);
  async function submit() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/findings/${row.findingId}/submit?expectedRowVersion=${encodeURIComponent(row.rowVersion)}`, {
      method: 'POST', body: '{}',
    }), onChanged);
  }
  async function review(decision: 'Approve' | 'Reject' | 'RequestRevision') {
    await mutation.run(() => api(`/orgs/${orgId}/capa/findings/${row.findingId}/review`, {
      method: 'POST',
      body: JSON.stringify({ decision, note: note.trim() || null, expectedRowVersion: row.rowVersion }),
    }), () => { onChanged(); setNote(''); });
  }
  async function save() {
    await mutation.run(() => api(`/orgs/${orgId}/capa/findings/${row.findingId}`, {
      method: 'PUT',
      body: JSON.stringify({
        reference: reference.trim() || null, description: description.trim(), category,
        confidence: confidence.trim() || null, evidenceIds: splitIds(evidenceIds),
        sourceRecords: splitLines(sources), expectedRowVersion: row.rowVersion,
      }),
    }), () => { onChanged(); setEditing(false); });
  }
  const editable = canManage && ['Draft', 'NeedsRevision'].includes(row.status);
  const needsNote = row.status === 'Submitted';
  void capaId;
  return (
    <li className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] p-3">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="break-words text-sm font-semibold">{row.reference} · {humanize(row.category)}</div>
          {row.confidence ? <div className="text-xs st-mute">{t.capa_fn_confidence}: {row.confidence}</div> : null}
        </div>
        <span className={`text-xs font-semibold tone-${toneFor(row.status)}`}>{humanize(row.status)}</span>
      </div>
      <p className="mt-1 break-words text-sm">{row.description}</p>
      {row.evidenceIds.length > 0 ? <p className="mt-1 break-words text-xs st-mute">{t.capa_fn_evidence}: {row.evidenceIds.join(', ')}</p> : null}
      {row.sourceRecords.length > 0 ? <p className="mt-1 break-words text-xs st-mute">{t.capa_fn_sources}: {row.sourceRecords.join(', ')}</p> : null}
      {row.reviewNote ? <p className="mt-1 break-words text-xs st-faint">{t.capa_fn_note}: {row.reviewNote}</p> : null}
      <MutationStatus status={mutation.status} message={t.capa_saved} />
      {mutation.error ? <div className="mt-1"><ErrorBox error={mutation.error} /></div> : null}
      {editing ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          <div className="grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2">
            <Field label={t.capa_fn_ref}><TextInput value={reference} onChange={(e) => setReference(e.target.value)} maxLength={80} /></Field>
            <Field label={t.capa_fn_category}>
              <Select value={category} onChange={(e) => setCategory(e.target.value)}>
                {FINDING_CATEGORIES.map((c) => <option key={c} value={c}>{humanize(c)}</option>)}
              </Select>
            </Field>
            <Field label={t.capa_fn_confidence}><TextInput value={confidence} onChange={(e) => setConfidence(e.target.value)} maxLength={80} /></Field>
            <Field label={t.capa_fn_evidence}><TextInput value={evidenceIds} onChange={(e) => setEvidenceIds(e.target.value)} /></Field>
          </div>
          <Field label={t.capa_fn_desc}><TextArea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} maxLength={3000} /></Field>
          <Field label={t.capa_fn_sources}><TextArea value={sources} onChange={(e) => setSources(e.target.value)} rows={2} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="button" disabled={mutation.busy} onClick={() => void save()}>{t.capa_fn_save}</Button>
            <Button type="button" onClick={() => setEditing(false)}>{t.capa_cancel}</Button>
          </div>
        </div>
      ) : null}
      {!editing && (editable || (needsNote && canReview)) ? (
        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
          {(editable || needsNote) ? (
            <Field label={t.capa_fn_note}><TextInput value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} /></Field>
          ) : null}
          <div className="flex flex-wrap gap-2">
            {editable ? (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => void submit()}>{t.capa_fn_submit}</Button>
                <Button type="button" onClick={() => setEditing(true)}>{t.capa_fn_edit}</Button>
              </>
            ) : null}
            {needsNote && canReview ? (
              <>
                <Button type="button" disabled={mutation.busy} onClick={() => void review('Approve')}>{t.capa_fn_review_approve}</Button>
                <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void review('Reject')}>{t.capa_fn_review_reject}</Button>
                <Button type="button" disabled={mutation.busy || note.trim().length < 3} onClick={() => void review('RequestRevision')}>{t.capa_fn_review_revise}</Button>
              </>
            ) : null}
          </div>
        </div>
      ) : null}
    </li>
  );
}
