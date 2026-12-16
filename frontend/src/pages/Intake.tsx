// MP22: laboratory intake review workspace over Submitted cases. Documents and
// extracted candidates are evidence; the reviewer explicitly confirms/corrects
// values, applies line edits, requests clarification, and accepts through the
// existing case workflow.

import { useEffect, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload } from '../api/client';
import { formatDate, formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import { isValidFdiTooth } from '../utils/tooth';
import type { Dict } from '../i18n/strings';
import { Button } from '@/components/ui/button';
import {
  Dialog, Empty, ErrorBox, Field, FilePreviewDialog, Page, Pill,
  SecondaryButton, Section, Select, Skeleton, StatusText, TextArea, TextInput,
} from '../components/ui';
import { DateInput } from '../components/DateInput';
import { useApi } from '../components/useApi';

interface IntakeCase {
  caseId: string; caseNumber: string; status: string; clinicId: string; clinicName: string;
  dentistName?: string | null; patientRef: string; priority: string; dueDate?: string | null;
  notes?: string | null; lineCount: number; revisionCount: number; createdAtUtc: string;
  submittedAtUtc?: string | null;
}
interface IntakeLine {
  caseLineId: string; catalogItemId: string; tooth: string; shade: string;
  material?: string | null; quantity: number; notes?: string | null;
  shadeSystem?: string | null; implantSystem?: string | null;
  implantComponentRef?: string | null; prosthesisGroupId?: string | null;
  unitRole?: string | null;
  snapshotItemName?: string | null; snapshotItemCode?: string | null; status: string;
}
interface IntakeCandidate {
  candidateId: string; fieldKey: string; sourceType: string; sourceAssetId?: string | null;
  sourceFileName?: string | null; sourceText?: string | null; originalValue?: string | null;
  normalizedValue?: string | null; proposedValue?: string | null; status: string;
  reviewNote?: string | null; reviewedAtUtc?: string | null;
}
interface IntakeDocument {
  documentId: string; assetId: string; fileName: string; contentType: string; sizeBytes: number;
  processingStatus: string; extractionMethod: string; processedAtUtc?: string | null;
}
interface IntakeFinding {
  code: string; severity: string; fieldKey: string; detail?: string | null; needsReview: boolean;
}
interface IntakeClarification {
  clarificationId: string; fieldKeys: string; question: string; status: string;
  response?: string | null; askedAtUtc: string; answeredAtUtc?: string | null; resolvedAtUtc?: string | null;
}
interface IntakeDuplicate {
  caseId: string; caseNumber: string; status: string; createdAtUtc: string;
}
interface IntakeDetail {
  case: IntakeCase; lines: IntakeLine[]; assets: { assetId: string; fileName: string; contentType: string }[];
  documents: IntakeDocument[]; candidates: IntakeCandidate[]; findings: IntakeFinding[];
  clarifications: IntakeClarification[]; duplicates: IntakeDuplicate[];
  reviewStatus: string; lastProcessedAtUtc?: string | null;
  permissions: { canReview: boolean; canAccept: boolean; canClarify: boolean; canViewAssets: boolean; canDownloadAssets?: boolean };
}
interface IntakeQueueItem {
  caseId: string; caseNumber: string; clinicName: string; patientRef: string; status: string;
  priority: string; dueDate?: string | null; submittedAtUtc: string; lineCount: number;
  documentCount: number; candidateCount: number; conflictCount: number;
  openClarifications: number; reviewStatus: string;
}
interface IntakeQueuePage {
  items: IntakeQueueItem[]; total: number; page: number; pageSize: number;
}

function ArrowIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ? `${className} rtl:rotate-180` : 'size-3.5 rtl:rotate-180'}
    >
      <path d="M5 12h14m-5.5-5.5L19 12l-5.5 5.5" />
    </svg>
  );
}

function SearchIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4'}
    >
      <circle cx="11" cy="11" r="6.5" />
      <path d="m16 16 4.5 4.5" />
    </svg>
  );
}

function CheckIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2.2"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4'}
    >
      <path d="m5 12.5 4.5 4.5L19 7" />
    </svg>
  );
}

function DocIcon({ className }: { className?: string }) {
  return (
    <svg
      aria-hidden
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.7"
      strokeLinecap="round"
      strokeLinejoin="round"
      className={className ?? 'size-4'}
    >
      <path d="M6 3h7l5 5v13H6z" />
      <path d="M13 3v5h5M9 13h6M9 17h4" />
    </svg>
  );
}

function reviewPill(t: Dict, status: string): { label: string; tone: 'ok' | 'warn' | 'err' | 'info' | 'mute' } {
  switch (status) {
    case 'NeedsReview': return { label: t.inNeedsReview, tone: 'warn' };
    case 'Clarification': return { label: t.inClarification, tone: 'err' };
    case 'Ready': return { label: t.inReady, tone: 'ok' };
    case 'Accepted': return { label: t.inAccepted, tone: 'ok' };
    case 'Rejected': return { label: t.inRejected, tone: 'err' };
    default: return { label: t.inNew, tone: 'mute' };
  }
}

/** Operational severity of a queue row, derived only from recorded facts. */
function queueRail(row: IntakeQueueItem): string {
  if (row.conflictCount > 0) return 'bg-[var(--err)]';
  if (row.openClarifications > 0) return 'bg-[var(--warn)]';
  if (row.reviewStatus === 'Ready') return 'bg-[var(--ok)]';
  return 'bg-[var(--accent)]';
}

function docStatusLabel(t: Dict, status: string): string {
  switch (status) {
    case 'TextExtracted': return t.inDocExtracted;
    case 'PartiallyExtracted': return t.inDocPartial;
    case 'Unsupported': return t.inDocUnsupported;
    case 'Failed': return t.inDocFailed;
    default: return t.inDocStored;
  }
}

function findingLabel(t: Dict, code: string): string {
  switch (code) {
    case 'patient-ref-missing': return t.inFindPatientMissing;
    case 'lines-missing': return t.inFindLinesMissing;
    case 'due-date-missing': return t.inFindDueMissing;
    case 'no-documents': return t.inFindNoDocs;
    case 'document-unprocessed': return t.inFindDocUnprocessed;
    case 'document-partially-processed': return t.inFindPartial;
    case 'candidate-conflict': return t.inFindConflict;
    case 'candidate-unreviewed': return t.inFindUnreviewed;
    case 'candidate-unmapped': return t.inFindUnmapped;
    case 'clarification-open': return t.inFindClarification;
    case 'duplicate-candidate': return t.inFindDuplicate;
    case 'review-ready': return t.inFindReady;
    default: return code;
  }
}

function candidateTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Verified' || status === 'Corrected') return 'ok';
  if (status === 'Conflict') return 'err';
  if (status === 'Proposed') return 'warn';
  if (status === 'Unmapped') return 'mute';
  return 'info';
}

function candidateStatusLabel(t: Dict, status: string): string {
  switch (status) {
    case 'Proposed': return t.inStProposed;
    case 'Match': return t.inStMatch;
    case 'Conflict': return t.inStConflict;
    case 'Verified': return t.inStVerified;
    case 'Corrected': return t.inStCorrected;
    case 'Rejected': return t.inStRejected;
    case 'Unknown': return t.inStUnknown;
    case 'Unmapped': return t.inStUnmapped;
    default: return status;
  }
}

function clarificationStatusLabel(t: Dict, status: string): string {
  switch (status) {
    case 'Answered': return t.inAnswered;
    case 'Resolved': return t.inResolved;
    default: return t.inClarificationOpen;
  }
}

function severityLabel(t: Dict, severity: string): string {
  switch (severity) {
    case 'Error': return t.inSevError;
    case 'NeedsReview': return t.inNeedsReview;
    case 'Warning': return t.inSevWarning;
    default: return t.inSevInfo;
  }
}

function severityTone(severity: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (severity === 'Error') return 'err';
  if (severity === 'NeedsReview' || severity === 'Warning') return 'warn';
  return 'info';
}

function severityRail(severity: string): string {
  if (severity === 'Error') return 'bg-[var(--err)]';
  if (severity === 'NeedsReview' || severity === 'Warning') return 'bg-[var(--warn)]';
  return 'bg-[var(--accent)]';
}

function fieldLabel(t: Dict, key: string): string {
  switch (key) {
    case 'patientRef': return t.patientRef;
    case 'priority': return t.priority;
    case 'dueDate': return t.dueDate;
    case 'notes': return t.note;
    case 'tooth': return t.tooth;
    case 'shade': return t.shade;
    case 'material': return t.material;
    case 'quantity': return t.quantity;
    case 'restoration': return t.inRestoration;
    case 'documents': return t.inDocuments;
    case 'duplicates': return t.inDuplicates;
    case 'lines': return t.inLines;
    case 'unmapped': return t.inUnmapped;
    default: return key;
  }
}

function fieldKeysLabel(t: Dict, keys: string): string {
  if (!keys || keys === 'general') return t.inGeneral;
  return keys.split(',').map((key) => fieldLabel(t, key.trim())).join(' · ');
}

function sameText(a?: string | null, b?: string | null): boolean {
  return (a ?? '') === (b ?? '');
}

function lineMatches(a: IntakeLine, b: IntakeLine): boolean {
  return a.catalogItemId === b.catalogItemId
    && sameText(a.tooth, b.tooth)
    && sameText(a.shade, b.shade)
    && sameText(a.material, b.material)
    && a.quantity === b.quantity
    && sameText(a.notes, b.notes)
    && sameText(a.shadeSystem, b.shadeSystem)
    && sameText(a.implantSystem, b.implantSystem)
    && sameText(a.implantComponentRef, b.implantComponentRef)
    && sameText(a.prosthesisGroupId, b.prosthesisGroupId)
    && sameText(a.unitRole, b.unitRole);
}

function StatChip({
  label, value, tone,
}: {
  label: string;
  value: number;
  tone?: 'err' | 'warn' | 'ok' | 'mute';
}) {
  const valueTone = tone === 'err' ? 'st-err' : tone === 'warn' ? 'st-warn' : tone === 'ok' ? 'st-ok' : '';
  return (
    <span className="inline-flex min-h-[24px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[11px]">
      <span className="st-faint">{label}</span>
      <span className={`tnum font-bold ${valueTone}`}>{value}</span>
    </span>
  );
}

export function IntakePage() {
  const { caseId } = useParams();
  return caseId ? <IntakeDetailPage caseId={caseId} /> : <IntakeQueuePage />;
}

function IntakeQueuePage() {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const [params, setParams] = useSearchParams();
  const [q, setQ] = useState(params.get('q') ?? '');
  const status = params.get('status') ?? 'Submitted';
  const page = Math.max(1, Number(params.get('page') ?? '1') || 1);
  const queue = useApi<IntakeQueuePage>(orgId
    ? `/orgs/${orgId}/intake?q=${encodeURIComponent(params.get('q') ?? '')}&status=${status}&page=${page}&pageSize=25`
    : null);

  function commit(patch: Record<string, string | null>) {
    const next = new URLSearchParams(params);
    for (const [k, v] of Object.entries(patch)) {
      if (v === null || v === '') next.delete(k); else next.set(k, v);
    }
    setParams(next, { replace: true });
  }

  const pages = queue.data ? Math.max(1, Math.ceil(queue.data.total / queue.data.pageSize)) : 1;

  return (
    <Page
      title={t.inTitle}
      eyebrow={t.inEyebrow}
      description={t.inIntro}
      actions={
        <Button asChild variant="secondary">
          <Link to={`/org/${orgId}/cases`}>{t.inBack}</Link>
        </Button>
      }
    >
      <div className="flex flex-col gap-3">
        <form
          className="flex flex-wrap items-end gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]"
          onSubmit={(e) => { e.preventDefault(); commit({ q: q.trim() || null, page: null }); }}
        >
          <Field label={t.inSearch}>
            <div className="relative">
              <span aria-hidden className="pointer-events-none absolute inset-y-0 start-3 flex items-center st-faint">
                <SearchIcon className="size-4" />
              </span>
              <TextInput
                value={q}
                onChange={(e) => setQ(e.target.value)}
                maxLength={100}
                className="ps-9!"
              />
            </div>
          </Field>
          <Field label={t.inStatus}>
            <Select value={status} onChange={(e) => commit({ status: e.target.value, page: null })}>
              <option value="Submitted">{t.inStatusSubmitted}</option>
              <option value="Accepted">{t.inAccepted}</option>
              <option value="Rejected">{t.inRejected}</option>
            </Select>
          </Field>
          <Button type="submit">{t.inSearch}</Button>
          <SecondaryButton type="button" onClick={() => queue.refresh()}>{t.inRefresh}</SecondaryButton>
        </form>

        {queue.loading && !queue.data ? (
          <div className="flex flex-col gap-2" role="status" aria-live="polite">
            <span className="sr-only">{t.loading}</span>
            {[0, 1, 2].map((i) => (
              <div
                key={i}
                className="h-[118px] animate-pulse rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)]"
                style={{ opacity: 1 - i * 0.16 }}
              />
            ))}
          </div>
        ) : queue.error ? (
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)]">
            <ErrorBox error={queue.error} onRetry={queue.refresh} />
          </div>
        ) : !queue.data || queue.data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 rounded-[var(--r-lg)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-12 text-center">
            <span aria-hidden className="inline-flex h-11 w-11 items-center justify-center rounded-full bg-[var(--surface)] text-[var(--ink-3)] shadow-[var(--shadow-1)]">
              <DocIcon className="size-5" />
            </span>
            <p className="max-w-sm text-sm st-mute">{t.inQueueEmpty}</p>
          </div>
        ) : (
          <ul className="flex flex-col gap-2">
            {queue.data.items.map((row) => {
              const review = reviewPill(t, row.reviewStatus);
              return (
                <li key={row.caseId}>
                  <Link
                    to={`/org/${orgId}/intake/${row.caseId}`}
                    className="group relative block overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)] transition-[border-color,box-shadow,transform] duration-[var(--dur-std)] hover:-translate-y-px hover:border-[var(--accent)] hover:shadow-[var(--shadow-2)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
                  >
                    <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${queueRail(row)}`} />
                    <div className="flex flex-col gap-2 p-3.5 ps-4 sm:p-4 sm:ps-5">
                      <div className="flex flex-wrap items-start justify-between gap-x-3 gap-y-1.5">
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-1.5">
                            <span className="font-mono text-[11px] font-bold st-mute" dir="ltr">{row.caseNumber}</span>
                            <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-0.5 text-[10px] font-semibold">
                              <StatusText code={row.status} />
                            </span>
                            {row.priority === 'Rush' ? <Pill tone="err">{t.rush}</Pill> : null}
                          </div>
                          <p className="mt-1 truncate font-display text-base font-bold tracking-tight">{row.clinicName}</p>
                          <p className="tnum truncate text-xs st-mute">
                            <span className="st-faint">{t.patientRef}:</span> {row.patientRef}
                          </p>
                        </div>
                        <div className="flex shrink-0 flex-col items-end gap-1">
                          <Pill tone={review.tone}>{review.label}</Pill>
                          <span className="tnum text-[11px] st-faint">
                            {t.inReceived}: {formatDateTime(row.submittedAtUtc, lang)}
                          </span>
                        </div>
                      </div>
                      <div className="flex flex-wrap items-center gap-1.5">
                        <StatChip label={t.inLines} value={row.lineCount} />
                        <StatChip label={t.inDocuments} value={row.documentCount} />
                        <StatChip label={t.inSuggestions} value={row.candidateCount} />
                        <StatChip
                          label={t.inConflicts}
                          value={row.conflictCount}
                          tone={row.conflictCount > 0 ? 'err' : undefined}
                        />
                        <StatChip
                          label={t.inOpenClarifications}
                          value={row.openClarifications}
                          tone={row.openClarifications > 0 ? 'warn' : undefined}
                        />
                        <span className="ms-auto inline-flex items-center gap-1 text-[11px] font-semibold text-[var(--accent-ink)] opacity-0 transition-opacity duration-[var(--dur-std)] group-hover:opacity-100 group-focus-visible:opacity-100 dark:text-[var(--accent)]">
                          <span aria-hidden><ArrowIcon className="size-3.5" /></span>
                        </span>
                      </div>
                    </div>
                  </Link>
                </li>
              );
            })}
          </ul>
        )}

        {queue.data && queue.data.total > queue.data.pageSize ? (
          <div className="flex items-center justify-between text-xs">
            <SecondaryButton type="button" disabled={page <= 1} onClick={() => commit({ page: String(page - 1) })}>{t.inPrevious}</SecondaryButton>
            <span className="tnum st-faint">{page} / {pages}</span>
            <SecondaryButton type="button" disabled={page >= pages} onClick={() => commit({ page: String(page + 1) })}>{t.inNext}</SecondaryButton>
          </div>
        ) : null}
      </div>
    </Page>
  );
}

function IntakeDetailPage({ caseId }: { caseId: string }) {
  const { t, lang } = useLang();
  const { orgId } = useParams();
  const detail = useApi<IntakeDetail>(orgId ? `/orgs/${orgId}/intake/${caseId}` : null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [lines, setLines] = useState<IntakeLine[]>([]);
  const [header, setHeader] = useState({
    patientRef: '', priority: 'Normal', dueDate: '', notes: '',
  });
  const [headerDirty, setHeaderDirty] = useState({
    patientRef: false, priority: false, dueDate: false, notes: false,
  });
  const [applyReason, setApplyReason] = useState('');
  const [correcting, setCorrecting] = useState<string | null>(null);
  const [correction, setCorrection] = useState('');
  const [question, setQuestion] = useState('');
  const [fieldKeys, setFieldKeys] = useState('');
  const [clarifyOpen, setClarifyOpen] = useState(false);
  const [preview, setPreview] = useState<{ url: string; name: string; contentType: string } | null>(null);
  const [acceptOpen, setAcceptOpen] = useState(false);
  const [rejectOpen, setRejectOpen] = useState(false);
  const [rejectReason, setRejectReason] = useState('');

  useEffect(() => {
    if (!detail.data) return;
    setLines(detail.data.lines.map((l) => ({ ...l })));
    setHeader({
      patientRef: detail.data.case.patientRef ?? '',
      priority: detail.data.case.priority ?? 'Normal',
      dueDate: detail.data.case.dueDate ?? '',
      notes: detail.data.case.notes ?? '',
    });
    setHeaderDirty({ patientRef: false, priority: false, dueDate: false, notes: false });
    setApplyReason('');
  }, [detail.data?.case.caseId, detail.data?.case.revisionCount]);

  function editHeader(key: 'patientRef' | 'priority' | 'dueDate' | 'notes', value: string) {
    setHeader((prev) => ({ ...prev, [key]: value }));
    setHeaderDirty((prev) => ({ ...prev, [key]: true }));
  }

  async function run(action: () => Promise<unknown>, success: string): Promise<boolean> {
    if (busy) return false;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await action();
      setNotice(success);
      detail.refresh();
      return true;
    } catch (err) {
      setError(err);
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function analyze(reprocess: boolean) {
    if (!orgId) return;
    await run(() => api(`/orgs/${orgId}/intake/${caseId}/analyze`, {
      method: 'POST', body: JSON.stringify({ reprocess }),
    }), t.inAnalyzed);
  }

  async function reviewCandidate(candidate: IntakeCandidate, action: string, value?: string) {
    if (!orgId) return;
    await run(() => api(`/orgs/${orgId}/intake/${caseId}/candidates/${candidate.candidateId}/review`, {
      method: 'POST', body: JSON.stringify({ action, value: value ?? null, note: null }),
    }), t.inSaved);
    setCorrecting(null);
    setCorrection('');
  }

  async function apply() {
    if (!orgId) return;
    await run(() => api(`/orgs/${orgId}/intake/${caseId}/apply`, {
      method: 'POST',
      body: JSON.stringify({
        patientRef: headerDirty.patientRef ? header.patientRef.trim() : null,
        priority: headerDirty.priority ? header.priority : null,
        dueDate: headerDirty.dueDate && header.dueDate ? header.dueDate : null,
        clearDueDate: headerDirty.dueDate && !header.dueDate,
        notes: headerDirty.notes ? header.notes.trim() : null,
        reason: applyReason.trim() || null,
        lines: lines.map((l) => ({
          catalogItemId: l.catalogItemId, tooth: l.tooth, shade: l.shade,
          material: l.material ?? null, quantity: l.quantity, notes: l.notes ?? null,
          shadeSystem: l.shadeSystem ?? null,
          implantSystem: l.implantSystem ?? null,
          implantComponentRef: l.implantComponentRef ?? null,
          prosthesisGroupId: l.prosthesisGroupId ?? null,
          unitRole: l.unitRole ?? null,
        })),
      }),
    }), t.inApplied);
  }

  async function clarify() {
    if (!orgId || question.trim().length < 3) return;
    const ok = await run(() => api(`/orgs/${orgId}/intake/${caseId}/clarify`, {
      method: 'POST', body: JSON.stringify({ question: question.trim(), fieldKeys: fieldKeys.trim() || 'general' }),
    }), t.inClarificationSent);
    if (ok) {
      setClarifyOpen(false);
      setQuestion('');
      setFieldKeys('');
    }
  }

  async function resolve(id: string) {
    if (!orgId) return;
    await run(() => api(`/orgs/${orgId}/intake/${caseId}/clarifications/${id}/resolve`, { method: 'POST' }), t.inResolved);
  }

  async function accept() {
    if (!orgId) return;
    const ok = await run(() => api(`/orgs/${orgId}/intake/${caseId}/accept`, { method: 'POST' }), t.inAcceptedToast);
    if (ok) setAcceptOpen(false);
  }

  async function reject() {
    if (!orgId || rejectReason.trim().length < 3) return;
    const ok = await run(() => api(`/orgs/${orgId}/intake/${caseId}/reject`, {
      method: 'POST', body: JSON.stringify({ reason: rejectReason.trim() }),
    }), t.inRejectedToast);
    if (ok) {
      setRejectOpen(false);
      setRejectReason('');
    }
  }

  async function openDocument(doc: IntakeDocument) {
    if (!doc) return;
    try {
      const blob = await apiDownload(`/files/${doc.assetId}/content`);
      setPreview({ url: URL.createObjectURL(blob), name: doc.fileName, contentType: doc.contentType });
    } catch (err) {
      setError(err);
    }
  }

  if (detail.loading && !detail.data) {
    return (
      <Page title={t.inDetail} eyebrow={t.inEyebrow}>
        <div className="flex flex-col gap-3">
          <div className="h-14 animate-pulse rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)]" />
          <Skeleton lines={8} />
        </div>
      </Page>
    );
  }
  if (detail.error) {
    return (
      <Page title={t.inDetail} eyebrow={t.inEyebrow}>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </Page>
    );
  }
  if (!detail.data) {
    return (
      <Page title={t.inDetail} eyebrow={t.inEyebrow}>
        <Empty>{t.inNoData}</Empty>
      </Page>
    );
  }

  const d = detail.data;
  const review = reviewPill(t, d.reviewStatus);
  const editable = d.permissions.canReview && d.case.status === 'Submitted';
  const canAccept = d.permissions.canAccept && d.case.status === 'Submitted';
  const canPreview = d.permissions.canDownloadAssets === true;
  const openCandidates = d.candidates.filter((c) => c.status !== 'Rejected');
  const linesDirty = lines.length !== d.lines.length
    || lines.some((line, index) => !lineMatches(line, d.lines[index]));
  const headerChanged =
    (headerDirty.patientRef && header.patientRef.trim() !== d.case.patientRef)
    || (headerDirty.priority && header.priority !== d.case.priority)
    || (headerDirty.dueDate && header.dueDate !== (d.case.dueDate ?? ''))
    || (headerDirty.notes && header.notes.trim() !== (d.case.notes ?? ''));
  const candidateWouldChange = (field: string, proposed?: string | null): boolean => {
    switch (field) {
      case 'patientRef': return (proposed ?? '') !== d.case.patientRef;
      case 'priority': return (proposed ?? '') !== d.case.priority;
      case 'dueDate': return (proposed ?? '') !== (d.case.dueDate ?? '');
      case 'notes': return (proposed ?? '') !== (d.case.notes ?? '');
      default: return false;
    }
  };
  const verifiedPending = d.candidates.some((c) =>
    (c.status === 'Verified' || c.status === 'Corrected')
    && candidateWouldChange(c.fieldKey, c.proposedValue));
  const hasPendingChanges = headerChanged || linesDirty || verifiedPending;
  const canApply = editable && hasPendingChanges && header.patientRef.trim().length > 0 && lines.length > 0;
  const acceptBlocked = d.candidates.some((c) => c.status === 'Conflict')
    || d.clarifications.some((c) => c.status === 'Open' || c.status === 'Answered');

  return (
    <Page
      title={d.case.caseNumber}
      eyebrow={t.inDetail}
      description={
        <span className="tnum">
          {d.case.clinicName} · {d.case.patientRef}
          {d.case.dueDate ? ` · ${t.dueDate}: ${formatDate(d.case.dueDate, lang)}` : ''}
        </span>
      }
      actions={
        <div className="flex flex-wrap items-center gap-1.5">
          <Button asChild variant="secondary" size="sm" className="min-h-[44px]">
            <Link to={`/org/${orgId}/cases/${caseId}`}>{t.inOpenCase}</Link>
          </Button>
        </div>
      }
    >
      <div className="flex flex-col gap-3">
        {error ? <ErrorBox error={error} /> : null}
        {notice ? (
          <p
            role="status"
            className="flex items-center gap-2 rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] px-3 py-2 text-sm text-[var(--ok)]"
          >
            <CheckIcon className="size-4 shrink-0" />
            <span>{notice}</span>
          </p>
        ) : null}

        <div className="flex flex-wrap items-center gap-x-2 gap-y-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
          <Link
            to={`/org/${orgId}/intake`}
            className="inline-flex items-center gap-1 text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2 dark:text-[var(--accent)]"
          >
            <ArrowIcon className="size-3 rotate-180 rtl:rotate-0" />
            {t.inBack}
          </Link>
          <span aria-hidden className="h-4 w-px bg-[var(--border-strong)]" />
          <span className="inline-flex items-center rounded-[var(--r-pill)] border border-[var(--border)] bg-[var(--surface)] px-2 py-0.5 text-[10px] font-semibold">
            <StatusText code={d.case.status} />
          </span>
          {d.reviewStatus !== d.case.status ? (
            <span className="inline-flex items-center gap-1 text-[11px]">
              <span className="st-faint">{t.inReview}</span>
              <Pill tone={review.tone}>{review.label}</Pill>
            </span>
          ) : null}
          {d.case.priority === 'Rush' ? <Pill tone="err">{t.rush}</Pill> : null}
          <span className="tnum ms-auto flex flex-wrap items-center gap-x-3 gap-y-1 text-[11px] st-faint">
            {d.lastProcessedAtUtc ? <span>{t.inProcessed}: {formatDateTime(d.lastProcessedAtUtc, lang)}</span> : null}
            <span>{t.inRevisionCount}: {d.case.revisionCount}</span>
          </span>
        </div>

        <div className="grid min-w-0 gap-3 xl:grid-cols-[280px_minmax(0,1fr)] min-[1700px]:grid-cols-[280px_minmax(0,1fr)_300px]">
          <div className="flex min-w-0 flex-col gap-3">
            <Section title={t.inDocumentsTitle} hint={`${d.documents.length}`}>
              {d.documents.length === 0 ? <Empty>{d.assets.length > 0 ? t.inRunAnalysisForDocs : t.inNoDocuments}</Empty> : (
                <ul className="flex flex-col gap-1.5">
                  {d.documents.map((doc) => (
                    <li
                      key={doc.documentId}
                      className="group rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs transition-colors duration-[var(--dur-std)] hover:border-[var(--border-strong)]"
                    >
                      <div className="flex items-start gap-2">
                        <span aria-hidden className="mt-0.5 inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface)] text-[var(--ink-2)]">
                          <DocIcon className="size-3.5" />
                        </span>
                        <div className="min-w-0 flex-1">
                          <p className="truncate font-semibold" title={doc.fileName}>{doc.fileName}</p>
                          <p className="tnum text-[10px] st-faint">{doc.contentType} · {Math.round(doc.sizeBytes / 1024)} KB</p>
                        </div>
                        <Pill tone={doc.processingStatus === 'TextExtracted' ? 'ok' : doc.processingStatus === 'Failed' ? 'err' : 'warn'}>
                          {docStatusLabel(t, doc.processingStatus)}
                        </Pill>
                      </div>
                      <div className="mt-1.5 flex items-center justify-between gap-2">
                        <p className="min-w-0 truncate text-[10px] st-faint">{doc.extractionMethod}</p>
                        {canPreview ? (
                          <SecondaryButton type="button" className="!min-h-[32px] !py-0.5 text-[11px]" onClick={() => void openDocument(doc)}>
                            {t.inPreview}
                          </SecondaryButton>
                        ) : null}
                      </div>
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-2 text-[10px] st-faint">{t.inExtractionNote}</p>
            </Section>

            <Section title={t.inDuplicates} hint={`${d.duplicates.length}`}>
              {d.duplicates.length === 0 ? <p className="text-xs st-mute">{t.inNoDuplicates}</p> : (
                <ul className="flex flex-col gap-1.5">
                  {d.duplicates.map((dup) => (
                    <li key={dup.caseId} className="rounded-[var(--r-sm)] border border-[var(--warn)] bg-[var(--warn-soft)] px-2.5 py-1.5 text-xs">
                      <Link to={`/org/${orgId}/cases/${dup.caseId}`} className="tnum font-semibold underline decoration-dotted underline-offset-2">
                        {dup.caseNumber}
                      </Link>
                      <p className="tnum mt-0.5 flex flex-wrap items-center gap-1 st-mute">
                        <span className="font-semibold"><StatusText code={dup.status} /></span>
                        <span>· {formatDateTime(dup.createdAtUtc, lang)}</span>
                      </p>
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-1 text-[10px] st-faint">{t.inDuplicateNote}</p>
            </Section>
          </div>

          <div className="flex min-w-0 flex-col gap-3">
            <Section title={t.inCaseHeader} hint={t.inCaseHeaderHint}>
              <div className="grid gap-2 sm:grid-cols-2">
                <Field label={t.patientRef}>
                  <TextInput
                    value={header.patientRef}
                    disabled={!editable}
                    required
                    aria-required="true"
                    maxLength={100}
                    dir="ltr"
                    onChange={(e) => editHeader('patientRef', e.target.value)}
                  />
                </Field>
                <Field label={t.priority}>
                  <Select
                    value={header.priority}
                    disabled={!editable}
                    onChange={(e) => editHeader('priority', e.target.value)}
                  >
                    <option value="Normal">{t.normal}</option>
                    <option value="Rush">{t.rush}</option>
                  </Select>
                </Field>
                <Field label={t.dueDate}>
                  <DateInput
                    
                    value={header.dueDate}
                    disabled={!editable}
                    dir="ltr"
                    onChange={(e) => editHeader('dueDate', e.target.value)}
                  />
                </Field>
                <Field label={t.note}>
                  <TextArea
                    value={header.notes}
                    disabled={!editable}
                    rows={2}
                    maxLength={2000}
                    dir="auto"
                    aria-label={t.note}
                    onChange={(e) => editHeader('notes', e.target.value)}
                  />
                </Field>
              </div>
            </Section>

            <Section title={t.inSubmittedLines} hint={`${lines.length}`}>
              {lines.length === 0 ? <Empty /> : (
              <>
              <ul className="flex flex-col gap-2 md:hidden">
                {lines.map((line, i) => (
                  <li key={line.caseLineId || i} className="rounded-[var(--r-md)] border border-[var(--border)] p-3" aria-label={`${t.tooth} ${i + 1}`}>
                    <p className="text-sm font-semibold">{line.snapshotItemCode ? `${line.snapshotItemCode} · ` : ''}{line.snapshotItemName ?? line.catalogItemId.slice(0, 8)}</p>
                    <div className="mt-2 grid grid-cols-2 gap-2">
                      <Field label={t.tooth}>
                        <TextInput value={line.tooth} disabled={!editable} maxLength={8} className="tnum min-h-[44px]" dir="ltr" aria-label={`${t.tooth} ${i + 1}`} aria-invalid={line.tooth && !isValidFdiTooth(line.tooth) ? true : undefined} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, tooth: e.target.value } : x))} />
                      </Field>
                      <Field label={t.shade}>
                        <TextInput value={line.shade} disabled={!editable} maxLength={50} className="min-h-[44px]" dir="ltr" aria-label={`${t.shade} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, shade: e.target.value } : x))} />
                      </Field>
                      <Field label={t.material}>
                        <TextInput value={line.material ?? ''} disabled={!editable} maxLength={100} className="min-h-[44px]" dir="ltr" aria-label={`${t.material} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, material: e.target.value } : x))} />
                      </Field>
                      <Field label={t.quantity}>
                        <TextInput type="number" min={1} max={32} value={line.quantity} disabled={!editable} className="tnum min-h-[44px]" dir="ltr" aria-label={`${t.quantity} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, quantity: Math.min(32, Math.max(1, Math.trunc(Number(e.target.value)) || 1)) } : x))} />
                      </Field>
                    </div>
                    <div className="mt-2">
                      <Field label={t.note}>
                        <TextInput value={line.notes ?? ''} disabled={!editable} maxLength={2000} className="min-h-[44px]" dir="auto" aria-label={`${t.note} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, notes: e.target.value } : x))} />
                      </Field>
                    </div>
                  </li>
                ))}
              </ul>
              <div className="hidden overflow-x-auto md:block">
                <table className="w-full min-w-[600px] text-xs" aria-label={t.inSubmittedLines}>
                  <thead>
                    <tr className="border-b border-[var(--border)] text-start st-faint">
                      <th className="py-1.5 pe-2 text-start">{t.inRestoration}</th>
                      <th className="py-1.5 pe-2 text-start">{t.tooth}</th>
                      <th className="py-1.5 pe-2 text-start">{t.shade}</th>
                      <th className="py-1.5 pe-2 text-start">{t.material}</th>
                      <th className="py-1.5 pe-2 text-start">{t.quantity}</th>
                      <th className="py-1.5 pe-2 text-start">{t.note}</th>
                    </tr>
                  </thead>
                  <tbody>
                    {lines.map((line, i) => (
                      <tr key={line.caseLineId || i} className="border-b border-[var(--border)] last:border-0">
                        <td className="py-1.5">{line.snapshotItemCode ? `${line.snapshotItemCode} · ` : ''}{line.snapshotItemName ?? line.catalogItemId.slice(0, 8)}</td>
                        <td className="py-1.5 pe-1.5"><TextInput value={line.tooth} disabled={!editable} maxLength={8} className="tnum min-h-[44px]" dir="ltr" aria-label={`${t.tooth} ${i + 1}`} aria-invalid={line.tooth && !isValidFdiTooth(line.tooth) ? true : undefined} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, tooth: e.target.value } : x))} /></td>
                        <td className="py-1.5 pe-1.5"><TextInput value={line.shade} disabled={!editable} maxLength={50} className="min-h-[44px]" dir="ltr" aria-label={`${t.shade} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, shade: e.target.value } : x))} /></td>
                        <td className="py-1.5 pe-1.5"><TextInput value={line.material ?? ''} disabled={!editable} maxLength={100} className="min-h-[44px]" dir="ltr" aria-label={`${t.material} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, material: e.target.value } : x))} /></td>
                        <td className="py-1.5 pe-1.5"><TextInput type="number" min={1} max={32} value={line.quantity} disabled={!editable} className="tnum min-h-[44px] !w-20" dir="ltr" aria-label={`${t.quantity} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, quantity: Math.min(32, Math.max(1, Math.trunc(Number(e.target.value)) || 1)) } : x))} /></td>
                        <td className="py-1.5 pe-1.5"><TextInput value={line.notes ?? ''} disabled={!editable} maxLength={2000} className="min-h-[44px]" dir="auto" aria-label={`${t.note} ${i + 1}`} onChange={(e) => setLines((prev) => prev.map((x, j) => j === i ? { ...x, notes: e.target.value } : x))} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              </>
              )}
              {editable ? (
                <div className="mt-3 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5">
                  <div className="grid gap-2 sm:grid-cols-[minmax(0,1fr)_auto] sm:items-end">
                    <Field label={t.inApplyReason}>
                      <TextInput
                        value={applyReason}
                        onChange={(e) => setApplyReason(e.target.value)}
                        maxLength={500}
                        placeholder={t.inApplyReasonHint}
                      />
                    </Field>
                    <Button type="button" disabled={busy || !canApply} onClick={() => void apply()}>{t.inApply}</Button>
                  </div>
                  <p className={`mt-1 text-[10px] ${hasPendingChanges ? 'st-warn' : 'st-faint'}`}>
                    {hasPendingChanges ? t.inApplyHint : t.inNothingToApply}
                  </p>
                </div>
              ) : null}
            </Section>

            <Section title={t.inCandidates} hint={`${openCandidates.length}`}>
              {openCandidates.length === 0 ? <Empty>{t.inNoCandidates}</Empty> : (
                <ul className="flex flex-col gap-2">
                  {openCandidates.map((c) => (
                    <li key={c.candidateId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <div className="min-w-0">
                          <p className="text-xs font-bold">{fieldLabel(t, c.fieldKey)}</p>
                          <p className="flex items-center gap-1 truncate text-[10px] st-faint">
                            <DocIcon className="size-3 shrink-0" />
                            <span className="truncate">{c.sourceFileName ?? t.inSourceDocument}</span>
                          </p>
                        </div>
                        <Pill tone={candidateTone(c.status)}>{candidateStatusLabel(t, c.status)}</Pill>
                      </div>

                      <div className="mt-2 grid gap-1.5 sm:grid-cols-[minmax(0,1fr)_auto_minmax(0,1fr)] sm:items-stretch">
                        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] px-2.5 py-1.5">
                          <p className="text-[10px] st-faint">{t.inOriginal}</p>
                          <p className="mt-0.5 break-words text-xs font-semibold" dir="auto">{c.originalValue ?? '—'}</p>
                        </div>
                        <span aria-hidden className="hidden items-center justify-center st-faint sm:flex">
                          <ArrowIcon className="size-3.5" />
                        </span>
                        <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--accent)] bg-[var(--accent-soft)] px-2.5 py-1.5">
                          <p className="text-[10px] st-mute">{t.inSuggested}</p>
                          <p className="mt-0.5 break-words text-xs font-bold text-[var(--accent-ink)] dark:text-[var(--accent)]" dir="auto">
                            {c.proposedValue ?? '—'}
                          </p>
                        </div>
                      </div>

                      {c.sourceText ? (
                        <p className="mt-2 break-words border-s-2 border-[var(--border-strong)] bg-[var(--surface)] px-2 py-1 font-mono text-[11px] st-mute" dir="auto">
                          {c.sourceText}
                        </p>
                      ) : null}
                      {c.reviewNote ? <p className="mt-1 text-[10px] st-mute" dir="auto">{c.reviewNote}</p> : null}

                      {editable && c.fieldKey === 'unmapped' ? (
                        <div className="mt-2 flex flex-wrap items-center gap-1.5">
                          <SecondaryButton type="button" disabled={busy} className="min-h-[44px] !py-1 text-xs" onClick={() => void reviewCandidate(c, 'reject')}>{t.inReject}</SecondaryButton>
                          <p className="text-[10px] st-mute">{t.inUnmappedNote}</p>
                        </div>
                      ) : editable ? (
                        <div className="mt-2 flex flex-wrap items-center gap-1.5">
                          <Button
                            type="button"
                            disabled={busy}
                            className="min-h-[44px]"
                            onClick={() => void reviewCandidate(c, 'confirm')}
                          >
                            <CheckIcon className="size-3.5" />
                            {t.inConfirm}
                          </Button>
                          <SecondaryButton type="button" disabled={busy} className="min-h-[44px] !py-1 text-xs" onClick={() => { setCorrecting(c.candidateId); setCorrection(c.proposedValue ?? ''); }}>{t.inCorrect}</SecondaryButton>
                          <SecondaryButton type="button" disabled={busy} className="min-h-[44px] !py-1 text-xs" onClick={() => void reviewCandidate(c, 'unknown')}>{t.inUnknown}</SecondaryButton>
                          <SecondaryButton type="button" disabled={busy} className="min-h-[44px] !py-1 text-xs" onClick={() => void reviewCandidate(c, 'reject')}>{t.inReject}</SecondaryButton>
                          {correcting === c.candidateId ? (
                            <span className="flex w-full items-center gap-1.5">
                              <TextInput value={correction} onChange={(e) => setCorrection(e.target.value)} maxLength={300} className="min-h-[44px] flex-1" dir="auto" aria-label={`${fieldLabel(t, c.fieldKey)} – ${t.inCorrect}`} />
                              <Button type="button" className="min-h-[44px]" disabled={busy || !correction.trim()} onClick={() => void reviewCandidate(c, 'correct', correction.trim())}>{t.inSaveCorrection}</Button>
                            </span>
                          ) : null}
                        </div>
                      ) : null}
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-2 text-[10px] st-faint">{t.inCandidateNote}</p>
            </Section>

            <Section title={t.inFindings} hint={`${d.findings.length}`}>
              {d.findings.length === 0 ? <p className="text-xs st-mute">{t.inNoFindings}</p> : (
                <ul className="flex flex-col gap-1.5">
                  {d.findings.map((f, i) => (
                    <li key={`${f.code}-${i}`} className="relative overflow-hidden rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 ps-3.5 text-xs">
                      <span aria-hidden className={`absolute inset-y-0 start-0 w-1 ${severityRail(f.severity)}`} />
                      <div className="flex flex-wrap items-center justify-between gap-1">
                        <span className="font-semibold">{findingLabel(t, f.code)}</span>
                        <Pill tone={severityTone(f.severity)}>{severityLabel(t, f.severity)}</Pill>
                      </div>
                      {f.detail ? <p className="mt-0.5 break-words st-mute" dir="auto">{f.detail}</p> : null}
                      {f.fieldKey && f.fieldKey !== 'review' ? <p className="tnum mt-0.5 text-[10px] st-faint">{fieldLabel(t, f.fieldKey)}</p> : null}
                    </li>
                  ))}
                </ul>
              )}
            </Section>
          </div>

          <aside className="flex min-w-0 flex-col gap-3 xl:col-span-2 2xl:col-span-1">
            <Section title={t.inReviewActions} hint={t.inReviewActionsHint}>
              {!d.permissions.canReview ? <p className="text-xs st-mute">{t.inNoPermission}</p> : d.case.status !== 'Submitted' ? (
                <p className="text-xs st-mute">{t.inNotSubmitted}</p>
              ) : (
                <div className="flex flex-col gap-1.5">
                  <SecondaryButton type="button" disabled={busy || !d.permissions.canViewAssets} onClick={() => void analyze(false)}>{t.inAnalyze}</SecondaryButton>
                  <SecondaryButton type="button" disabled={busy || !d.permissions.canViewAssets} onClick={() => void analyze(true)}>{t.inReprocess}</SecondaryButton>
                  {!d.permissions.canViewAssets ? <p className="text-[10px] st-mute">{t.inNoAssetsPermission}</p> : null}
                  {canAccept ? (
                    <>
                      <Button type="button" disabled={busy || acceptBlocked} onClick={() => setAcceptOpen(true)}>{t.inAccept}</Button>
                      {acceptBlocked ? <p className="text-[10px] st-warn">{t.inAcceptBlocked}</p> : null}
                      <SecondaryButton type="button" disabled={busy} onClick={() => setRejectOpen(true)}>{t.inRejectIntake}</SecondaryButton>
                    </>
                  ) : (
                    <p className="text-[10px] st-mute">{t.inNoAcceptPermission}</p>
                  )}
                </div>
              )}
              <p className="mt-2 text-[10px] st-faint">{t.inActionNote}</p>
            </Section>

            <Section
              title={t.inClarifications}
              hint={`${d.clarifications.length}`}
              action={editable ? (
                <Button type="button" variant="outline" size="sm" onClick={() => setClarifyOpen(true)}>
                  {t.inSendClarification}
                </Button>
              ) : undefined}
            >
              {d.clarifications.length === 0 ? <p className="text-xs st-mute">{t.inNoClarifications}</p> : (
                <ul className="flex flex-col gap-1.5">
                  {d.clarifications.map((c) => {
                    const tone = c.status === 'Resolved' ? 'ok' : c.status === 'Answered' ? 'info' : 'warn';
                    return (
                      <li key={c.clarificationId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                        <div className="flex items-center justify-between gap-1">
                          <Pill tone={tone}>{clarificationStatusLabel(t, c.status)}</Pill>
                          <span className="tnum text-[10px] st-faint">{formatDateTime(c.askedAtUtc, lang)}</span>
                        </div>
                        <p className="mt-1 break-words font-semibold" dir="auto">{c.question}</p>
                        <p className="tnum text-[10px] st-faint">{fieldKeysLabel(t, c.fieldKeys)}</p>
                        {c.response ? (
                          <p className="mt-1 break-words border-s-2 border-[var(--accent)] bg-[var(--surface)] px-2 py-1" dir="auto">{c.response}</p>
                        ) : null}
                        {editable && c.status === 'Answered' ? (
                          <SecondaryButton type="button" className="mt-1 !min-h-[32px] !py-0.5 text-[11px]" disabled={busy} onClick={() => void resolve(c.clarificationId)}>{t.inResolve}</SecondaryButton>
                        ) : null}
                      </li>
                    );
                  })}
                </ul>
              )}
            </Section>

            <p className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-[10px] st-faint">{t.inLocalNote}</p>
          </aside>
        </div>
      </div>
      {editable || canAccept ? (
        <div className="sticky bottom-0 z-20 mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] bg-[var(--surface)]/95 px-3 py-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] shadow-[var(--shadow-2)]">
          <p className="min-w-0 flex-1 text-xs st-mute">
            {hasPendingChanges ? t.inApplyHint : acceptBlocked ? t.inAcceptBlocked : t.inNothingToApply}
          </p>
          <span className="flex flex-wrap items-center gap-2">
            {editable ? <Button type="button" disabled={busy || !canApply} onClick={() => void apply()}>{t.inApply}</Button> : null}
            {canAccept ? <Button type="button" disabled={busy || acceptBlocked} onClick={() => setAcceptOpen(true)}>{t.inAccept}</Button> : null}
            {canAccept ? <SecondaryButton type="button" disabled={busy} onClick={() => setRejectOpen(true)}>{t.inRejectIntake}</SecondaryButton> : null}
          </span>
        </div>
      ) : null}

      {preview ? <FilePreviewDialog file={preview} onClose={() => { URL.revokeObjectURL(preview.url); setPreview(null); }} /> : null}

      {clarifyOpen ? (
        <Dialog title={t.inSendClarification} onClose={() => setClarifyOpen(false)}>
          <div className="flex flex-col gap-2">
            <Field label={t.inQuestion}>
              <TextArea value={question} onChange={(e) => setQuestion(e.target.value)} maxLength={2000} rows={3} />
            </Field>
            <Field label={t.inFieldKeys}>
              <TextInput value={fieldKeys} onChange={(e) => setFieldKeys(e.target.value)} maxLength={400} placeholder={t.inFieldKeysPlaceholder} />
            </Field>
          </div>
          <div className="mt-3 flex justify-end gap-2">
            <SecondaryButton type="button" onClick={() => setClarifyOpen(false)}>{t.cancel}</SecondaryButton>
            <Button type="button" disabled={busy || question.trim().length < 3} onClick={() => void clarify()}>{t.inSendClarification}</Button>
          </div>
        </Dialog>
      ) : null}

      {acceptOpen ? (
        <Dialog title={t.inAcceptTitle} onClose={() => setAcceptOpen(false)}>
          <p className="text-sm">{t.inAcceptBody}</p>
          <div className="mt-3 flex justify-end gap-2">
            <SecondaryButton type="button" onClick={() => setAcceptOpen(false)}>{t.cancel}</SecondaryButton>
            <Button type="button" disabled={busy || acceptBlocked} onClick={() => void accept()}>{t.inConfirmAccept}</Button>
          </div>
        </Dialog>
      ) : null}

      {rejectOpen ? (
        <Dialog title={t.inRejectIntake} onClose={() => setRejectOpen(false)}>
          <p className="mb-2 text-sm st-mute">{t.inRejectBody}</p>
          <Field label={t.inRejectReason}>
            <TextInput value={rejectReason} onChange={(e) => setRejectReason(e.target.value)} maxLength={1000} />
          </Field>
          {rejectReason.trim().length < 3 ? (
            <p className="mt-1 text-xs st-faint" role="alert">{t.reasonTooShort}</p>
          ) : null}
          <div className="mt-3 flex justify-end gap-2">
            <SecondaryButton type="button" onClick={() => setRejectOpen(false)}>{t.cancel}</SecondaryButton>
            <Button type="button" disabled={busy || rejectReason.trim().length < 3} onClick={() => void reject()}>{t.inConfirmReject}</Button>
          </div>
        </Dialog>
      ) : null}
    </Page>
  );
}
