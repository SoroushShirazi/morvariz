// Module 03: staff case prescription panel (read immutable submission snapshot
// + request a controlled revision). Uses existing cases.read / cases.update.

import { useState, type FormEvent } from 'react';
import { FileText, RefreshCw, Send } from 'lucide-react';
import { api, apiDownload } from '../../api/client';
import { useLang } from '../../i18n/lang';
import { formatDateTime } from '../../i18n/format';
import { Button, Empty, ErrorBox, Pill, SecondaryButton, Section, Skeleton, StatusText } from '../ui';
import { useApi } from '../useApi';
import { PrescriptionSnapshotFields } from './PrescriptionFormRenderer';
import { downloadBlob, newIdempotencyKey } from './helpers';
import type { PrescriptionAmendmentView, PrescriptionCaseView, PrescriptionSubmissionDetails } from './model';

function requestTone(status: string): 'warn' | 'ok' | 'err' {
  if (status === 'Resolved') return 'ok';
  if (status === 'Cancelled') return 'err';
  return 'warn';
}

function amendmentLabel(t: Record<string, string>, status: string): string {
  if (status === 'Open') return t.rxOpenAmendment;
  if (status === 'Resolved') return t.pRxEvtRevised;
  if (status === 'Cancelled') return t.pRxEvtCancelled;
  return status;
}

export function CasePrescriptionsPanel({
  caseId, orgId, anchor = 'case-prescriptions', onChanged,
}: {
  caseId: string;
  orgId: string;
  /** Module 04: workspace pages can deep-link their own section id. */
  anchor?: string;
  onChanged?: () => void;
}) {
  const { t, lang } = useLang();
  const view = useApi<PrescriptionCaseView>(
    orgId && caseId ? `/orgs/${orgId}/prescriptions/cases/${caseId}/prescriptions?lang=${lang}` : null,
  );
  const [requestingId, setRequestingId] = useState<string | null>(null);
  const [reason, setReason] = useState('');
  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [successId, setSuccessId] = useState<string | null>(null);
  const [downloadError, setDownloadError] = useState<unknown>(null);

  async function download(assetId: string, fileName: string) {
    setDownloadError(null);
    try {
      const blob = await apiDownload(`/files/${assetId}/content`);
      downloadBlob(blob, fileName);
    } catch (err) {
      setDownloadError(err);
    }
  }

  async function submitRequest(e: FormEvent, submission: PrescriptionSubmissionDetails) {
    e.preventDefault();
    const trimmed = reason.trim();
    if (trimmed.length < 3 || busyId) return;
    setBusyId(submission.submissionId);
    setError(null);
    setSuccessId(null);
    try {
      await api(`/orgs/${orgId}/prescriptions/submissions/${submission.submissionId}/amendment-requests`, {
        method: 'POST',
        headers: { 'Idempotency-Key': newIdempotencyKey('rx-amend-req') },
        body: JSON.stringify({ reason: trimmed }),
      });
      setReason('');
      setRequestingId(null);
      setSuccessId(submission.submissionId);
      view.refresh();
      onChanged?.();
    } catch (err) {
      setError(err);
    } finally {
      setBusyId(null);
    }
  }

  const submissions = [...(view.data?.submissions ?? [])].sort((a, b) => b.revisionNumber - a.revisionNumber);

  return (
    <div className="scroll-mt-20">
      <Section
        anchor={anchor}
        title={t.rxNavTitle}
        hint={t.rxSnapshotSchemaNote.replace('{version}', String(submissions[0]?.templateVersionNumber ?? 1))}
        action={
          <SecondaryButton type="button" onClick={view.refresh} className="text-xs">
            <RefreshCw aria-hidden className="h-3.5 w-3.5" />
            {t.rxRefresh}
          </SecondaryButton>
        }
      >
        {view.loading && !view.data ? (
          <Skeleton lines={4} />
        ) : view.error && !view.data ? (
          <ErrorBox error={view.error} onRetry={view.refresh} />
        ) : submissions.length === 0 ? (
          <Empty>{t.rxNoSubmissions}</Empty>
        ) : (
          <div className="flex min-w-0 flex-col gap-3">
            {downloadError ? <ErrorBox error={downloadError} /> : null}
            {error ? <ErrorBox error={error} /> : null}
            {successId ? (
              <p className="rounded-[var(--r-md)] border border-[var(--ok)] bg-[var(--ok-soft)] p-2.5 text-xs font-semibold text-[var(--ok)]" role="status">
                {t.rxRevisionRequested}
              </p>
            ) : null}
            <ul className="flex min-w-0 flex-col gap-3">
              {submissions.map((sub) => {
                const hasOpen = !!sub.openAmendment;
                return (
                  <li key={sub.submissionId} className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                    <div className="flex min-w-0 flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <Pill tone={submissionTone(sub.status)}><StatusText code={sub.status} /></Pill>
                          <Pill tone="info">{t.rxVersionN.replace('{n}', String(sub.templateVersionNumber))}</Pill>
                          <span className="tnum text-xs st-mute">{t.pRxRevisionRow.replace('{n}', String(sub.revisionNumber))}</span>
                          {sub.isCurrent ? <Pill tone="ok">{t.rxReview}</Pill> : <Pill tone="mute">{t.rxHistoricalVersion}</Pill>}
                          {sub.openAmendment ? <Pill tone="warn">{t.rxOpenAmendment}</Pill> : null}
                        </div>
                        <p className="mt-1 break-words text-sm font-bold">{sub.templateName}</p>
                        <p className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[0.6875rem] st-mute">
                          <span className="break-all font-semibold text-[var(--ink)]">{sub.patientRef}</span>
                          <span className="tnum">{formatDateTime(sub.submittedAtUtc, lang)}</span>
                          <code dir="ltr">{sub.templateCode}</code>
                        </p>
                      </div>
                      {sub.isCurrent && !hasOpen ? (
                        <SecondaryButton
                          type="button"
                          onClick={() => {
                            setRequestingId(requestingId === sub.submissionId ? null : sub.submissionId);
                            setReason('');
                            setError(null);
                            setSuccessId(null);
                          }}
                          className="!min-h-[44px] px-3 text-xs"
                        >
                          {t.rxRequestRevision}
                        </SecondaryButton>
                      ) : null}
                    </div>

                    {sub.openAmendment ? (
                      <div className="mt-2 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2.5 text-xs" role="note">
                        <p className="font-bold">{t.rxOpenAmendment} · <span className="tnum">{formatDateTime(sub.openAmendment.requestedAtUtc, lang)}</span></p>
                        <p className="mt-1 break-words" dir="auto">{sub.openAmendment.reason}</p>
                      </div>
                    ) : null}

                    {requestingId === sub.submissionId ? (
                      <form onSubmit={(e) => void submitRequest(e, sub)} className="mt-2 flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--surface)] p-2.5">
                        <label className="flex min-w-0 flex-col gap-1 text-xs font-semibold">
                          {t.rxRevisionReason}
                          <textarea
                            value={reason}
                            onChange={(e) => setReason(e.target.value)}
                            minLength={3}
                            maxLength={500}
                            rows={3}
                            placeholder={t.rxRevisionReasonPh}
                            aria-label={t.rxRevisionReason}
                            className="min-h-[96px] w-full rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 py-2 text-sm leading-6 focus:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                          />
                        </label>
                        <div className="flex flex-wrap gap-2">
                          <Button type="submit" disabled={busyId === sub.submissionId || reason.trim().length < 3} className="!min-h-[44px]">
                            <Send aria-hidden className="h-4 w-4" />
                            {busyId === sub.submissionId ? t.rxRequestingRevision : t.rxRequestRevision}
                          </Button>
                          <SecondaryButton type="button" onClick={() => setRequestingId(null)}>
                            {t.rxCancel}
                          </SecondaryButton>
                        </div>
                      </form>
                    ) : null}

                    <div className="mt-3 border-t border-[var(--border)] pt-3">
                      <PrescriptionSnapshotFields
                        fields={sub.fields.map((f) => ({
                          fieldKey: f.fieldKey,
                          label: f.label,
                          sectionLabel: f.sectionLabel,
                          displayValue: f.displayValue,
                          type: f.type,
                        }))}
                        attachments={sub.attachments}
                        onDownload={(assetId, fileName) => void download(assetId, fileName)}
                      />
                      {sub.attachments.length > 0 ? (
                        <div className="mt-2">
                          <p className="mb-1 flex items-center gap-1.5 text-[0.6875rem] font-bold st-mute">
                            <FileText aria-hidden className="h-3.5 w-3.5" />
                            {t.rxAttachments} ({sub.attachments.length})
                          </p>
                          <ul className="flex flex-wrap gap-1.5">
                            {sub.attachments.map((att) => (
                              <li key={`${att.assetId}-${att.fieldKey}`}>
                                <button
                                  type="button"
                                  onClick={() => void download(att.assetId, att.fileName)}
                                  className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                                >
                                  <FileText aria-hidden className="h-3.5 w-3.5" />
                                  <span className="max-w-[220px] truncate">{att.fileName}</span>
                                </button>
                              </li>
                            ))}
                          </ul>
                        </div>
                      ) : null}
                    </div>

                    {sub.amendments.length > 0 ? (
                      <div className="mt-3 border-t border-[var(--border)] pt-2">
                        <p className="mb-1 text-[0.6875rem] font-bold st-mute">{t.rxAmendments} ({sub.amendments.length})</p>
                        <ul className="flex flex-col gap-1">
                          {sub.amendments.map((a: PrescriptionAmendmentView) => (
                            <li key={a.amendmentRequestId} className="flex min-w-0 flex-wrap items-center gap-1.5 text-[0.6875rem]">
                              <Pill tone={requestTone(a.status)}>{amendmentLabel(t, a.status)}</Pill>
                              <span className="min-w-0 flex-1 break-words">{a.reason}</span>
                              <span className="tnum st-faint">{formatDateTime(a.requestedAtUtc, lang)}</span>
                            </li>
                          ))}
                        </ul>
                      </div>
                    ) : null}
                  </li>
                );
              })}
            </ul>
          </div>
        )}
      </Section>
    </div>
  );
}

function submissionTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Submitted') return 'info';
  if (status === 'Accepted' || status === 'Completed') return 'ok';
  if (status === 'Rejected' || status === 'Cancelled') return 'err';
  return 'mute';
}
