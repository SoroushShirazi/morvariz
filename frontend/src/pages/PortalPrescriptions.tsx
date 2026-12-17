// Module 03: mobile-first clinic smart prescription directory + historical
// submission snapshot viewer + amendment entry point.

import { useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import {
  ArrowLeft, CheckCircle2, Clock, FileText, History, Plus, RefreshCw, Trash2,
} from 'lucide-react';
import { api, apiDownload } from '../api/client';
import { useLang } from '../i18n/lang';
import { formatDate, formatDateTime } from '../i18n/format';
import {
  Button, Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Skeleton, StatusText,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { PrescriptionSnapshotFields } from '../components/prescriptions/PrescriptionFormRenderer';
import { downloadBlob, newIdempotencyKey } from '../components/prescriptions/helpers';
import {
  type PortalPrescriptionTemplateSummary, type PortalSubmissionListView,
  type PrescriptionAmendmentView, type PrescriptionDraftDetails,
  type PrescriptionDraftListView, type PrescriptionSubmissionDetails,
} from '../components/prescriptions/model';

function submissionTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Submitted') return 'info';
  if (status === 'Accepted' || status === 'Completed') return 'ok';
  if (status === 'Rejected' || status === 'Cancelled') return 'err';
  return 'mute';
}

function amendmentStatusLabel(t: Record<string, string>, status: string): string {
  if (status === 'Open') return t.rxOpenAmendment;
  if (status === 'Resolved') return t.pRxEvtRevised;
  if (status === 'Cancelled') return t.pRxEvtCancelled;
  return status;
}

function amendmentTone(status: string): 'warn' | 'ok' | 'err' {
  if (status === 'Resolved') return 'ok';
  if (status === 'Cancelled') return 'err';
  return 'warn';
}

export function PortalPrescriptionsPage() {
  const { t, lang } = useLang();
  const navigate = useNavigate();
  const account = useApi<{ accountStatus?: string; canWrite?: boolean; CanWrite?: boolean }>('/portal/account');
  const templates = useApi<PortalPrescriptionTemplateSummary[]>(`/portal/prescriptions/templates?lang=${lang}`);
  const drafts = useApi<PrescriptionDraftListView>('/portal/prescriptions/drafts?page=1&pageSize=20');
  const submissions = useApi<PortalSubmissionListView>(`/portal/prescriptions/submissions?page=1&pageSize=20&lang=${lang}`);
  const [startingId, setStartingId] = useState<string | null>(null);
  const [startError, setStartError] = useState<unknown>(null);
  const [discardId, setDiscardId] = useState<string | null>(null);
  const [discardBusy, setDiscardBusy] = useState<string | null>(null);

  const canWrite = account.data
    ? (account.data.canWrite ?? account.data.CanWrite ?? true) && account.data.accountStatus !== 'Closed'
    : true;

  async function startPrescription(templateId: string) {
    if (startingId) return;
    setStartingId(templateId);
    setStartError(null);
    try {
      const key = newIdempotencyKey('rx-draft');
      const created = await api<PrescriptionDraftDetails>('/portal/prescriptions/drafts', {
        method: 'POST',
        headers: { 'Idempotency-Key': key },
        body: JSON.stringify({ templateId, values: {} }),
      });
      navigate(`/portal/prescriptions/fill/${created.draftId}`);
    } catch (err) {
      setStartError(err);
    } finally {
      setStartingId(null);
    }
  }

  async function discardDraft(draftId: string) {
    if (discardBusy) return;
    setDiscardBusy(draftId);
    try {
      await api(`/portal/prescriptions/drafts/${draftId}/discard`, { method: 'POST' });
      setDiscardId(null);
      drafts.refresh();
    } catch {
      /* keep draft visible; discard can be retried */
    } finally {
      setDiscardBusy(null);
    }
  }

  const templateItems = templates.data ?? [];
  const draftItems = drafts.data?.items ?? [];
  const submissionItems = submissions.data?.items ?? [];

  return (
    <Page
      title={t.rxPortalTitle}
      eyebrow={t.portal}
      description={t.rxPortalHint}
      actions={
        <SecondaryButton type="button" onClick={() => { templates.refresh(); drafts.refresh(); submissions.refresh(); }}>
          <RefreshCw aria-hidden className="h-4 w-4" />
          {t.rxRefresh}
        </SecondaryButton>
      }
    >
      {!canWrite ? (
        <p className="mb-4 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 text-sm font-semibold" role="note">
          {t.pAcct_readOnlyHint}
        </p>
      ) : null}
      {startError ? <div className="mb-4"><ErrorBox error={startError} /></div> : null}

      <div className="flex min-w-0 flex-col gap-4">
        <Section title={t.rxChooseTemplate} hint={t.rxPortalHint}>
          {templates.loading && !templates.data ? (
            <Skeleton lines={4} />
          ) : templates.error && !templates.data ? (
            <ErrorBox error={templates.error} onRetry={templates.refresh} />
          ) : templateItems.length === 0 ? (
            <Empty>{t.rxEmptyTemplates}</Empty>
          ) : (
            <ul className="grid min-w-0 gap-3 sm:grid-cols-2">
              {templateItems.map((tpl) => (
                <li
                  key={tpl.templateId}
                  className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]"
                >
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Pill tone="info">{tpl.productCategory}</Pill>
                    <Pill tone="mute">{t.rxVersionN.replace('{n}', String(tpl.versionNumber))}</Pill>
                  </div>
                  <h3 className="break-words text-base font-bold">{tpl.name}</h3>
                  {tpl.description ? <p className="break-words text-xs st-mute">{tpl.description}</p> : null}
                  <p className="mt-auto flex flex-wrap gap-x-3 gap-y-1 pt-1 text-[0.6875rem] st-faint">
                    <span>{t.rxSectionCount.replace('{n}', String(tpl.sectionCount))}</span>
                    <span>{t.rxFieldCount.replace('{n}', String(tpl.fieldCount))}</span>
                    {tpl.requiredAttachmentFieldCount > 0 ? (
                      <span>{t.rxTemplateAttachmentsCount.replace('{n}', String(tpl.requiredAttachmentFieldCount))}</span>
                    ) : null}
                  </p>
                  <Button
                    type="button"
                    disabled={!canWrite || startingId !== null}
                    onClick={() => void startPrescription(tpl.templateId)}
                    className="mt-1 w-full"
                  >
                    <Plus aria-hidden className="h-4 w-4" />
                    {startingId === tpl.templateId ? t.rxLoading : t.rxStartPrescription}
                  </Button>
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section
          title={t.rxMyDrafts}
          hint={`${drafts.data?.total ?? 0}`}
          action={
            <SecondaryButton type="button" onClick={drafts.refresh} className="text-xs">
              <RefreshCw aria-hidden className="h-3.5 w-3.5" />
              {t.rxRefresh}
            </SecondaryButton>
          }
        >
          {drafts.loading && !drafts.data ? (
            <Skeleton lines={3} />
          ) : drafts.error && !drafts.data ? (
            <ErrorBox error={drafts.error} onRetry={drafts.refresh} />
          ) : draftItems.length === 0 ? (
            <Empty>{t.rxNoDrafts}</Empty>
          ) : (
            <ul className="flex min-w-0 flex-col gap-2">
              {draftItems.map((draft) => (
                <li
                  key={draft.draftId}
                  className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] sm:flex-row sm:items-center"
                >
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Pill tone="warn">{t.rxStatusDraft}</Pill>
                      <Pill tone="mute">{t.rxVersionN.replace('{n}', String(draft.templateVersionNumber))}</Pill>
                      {draft.patientRef ? <span className="break-all text-sm font-bold">{draft.patientRef}</span> : null}
                    </div>
                    <p className="mt-1 break-words text-sm font-semibold">{draft.templateName}</p>
                    <p className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[0.6875rem] st-faint">
                      <Clock aria-hidden className="h-3 w-3" />
                      <span className="tnum">{formatDateTime(draft.updatedAtUtc, lang)}</span>
                      <code dir="ltr">{draft.templateCode}</code>
                    </p>
                  </div>
                  {discardId === draft.draftId ? (
                    <div className="flex min-w-0 flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-2">
                      <p className="text-xs font-semibold">{t.rxDiscardConfirm}</p>
                      <div className="flex flex-wrap gap-1.5">
                        <Button
                          type="button"
                          disabled={discardBusy === draft.draftId}
                          onClick={() => void discardDraft(draft.draftId)}
                          className="!min-h-[44px] px-3 text-xs"
                        >
                          {t.rxDiscard}
                        </Button>
                        <SecondaryButton type="button" onClick={() => setDiscardId(null)} className="!min-h-[44px] px-3 text-xs">
                          {t.rxCancel}
                        </SecondaryButton>
                      </div>
                    </div>
                  ) : (
                    <div className="flex flex-wrap gap-1.5 sm:shrink-0">
                      <Link
                        to={`/portal/prescriptions/fill/${draft.draftId}`}
                        className="inline-flex min-h-[44px] flex-1 items-center justify-center gap-1.5 rounded-[var(--r-sm)] bg-[var(--accent)] px-3.5 text-xs font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] hover:bg-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)] sm:flex-none"
                      >
                        {t.rxResume}
                      </Link>
                      <SecondaryButton
                        type="button"
                        disabled={!canWrite}
                        onClick={() => setDiscardId(draft.draftId)}
                        className="!min-h-[44px] px-2.5 text-xs"
                        aria-label={t.rxDiscard}
                      >
                        <Trash2 aria-hidden className="h-3.5 w-3.5" />
                        {t.rxDiscard}
                      </SecondaryButton>
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}
        </Section>

        <Section
          title={t.rxMySubmissions}
          hint={`${submissions.data?.total ?? 0}`}
          action={
            <SecondaryButton type="button" onClick={submissions.refresh} className="text-xs">
              <RefreshCw aria-hidden className="h-3.5 w-3.5" />
              {t.rxRefresh}
            </SecondaryButton>
          }
        >
          {submissions.loading && !submissions.data ? (
            <Skeleton lines={3} />
          ) : submissions.error && !submissions.data ? (
            <ErrorBox error={submissions.error} onRetry={submissions.refresh} />
          ) : submissionItems.length === 0 ? (
            <Empty>{t.rxNoSubmissions}</Empty>
          ) : (
            <ul className="flex min-w-0 flex-col gap-2">
              {submissionItems.map((sub) => (
                <li key={sub.submissionId} className="min-w-0">
                  <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3 shadow-[var(--shadow-1)] transition-colors hover:border-[var(--accent)] sm:flex-row sm:items-center">
                    <Link
                      to={`/portal/prescriptions/submissions/${sub.submissionId}`}
                      className="flex min-w-0 flex-1 flex-col gap-1.5 rounded-[var(--r-sm)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                    >
                      <span className="flex flex-wrap items-center gap-1.5">
                        <Pill tone={submissionTone(sub.status)}><StatusText code={sub.status} /></Pill>
                        <Pill tone="mute">{t.rxVersionN.replace('{n}', String(sub.templateVersionNumber))}</Pill>
                        <span className="text-xs st-mute">{t.pRxRevisionRow.replace('{n}', String(sub.revisionNumber))}</span>
                        {sub.hasOpenAmendment ? <Pill tone="warn">{t.rxOpenAmendment}</Pill> : null}
                        {!sub.isCurrent ? <Pill tone="mute">{t.rxHistoricalVersion}</Pill> : null}
                      </span>
                      <span className="break-words text-sm font-bold">{sub.templateName}</span>
                      <span className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-[0.6875rem] st-mute">
                        <span className="break-all font-semibold text-[var(--ink)]">{sub.patientRef}</span>
                        {sub.caseNumber ? <span className="tnum rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 font-bold text-[var(--ink)]">{sub.caseNumber}</span> : null}
                        <span className="tnum">{formatDateTime(sub.submittedAtUtc, lang)}</span>
                      </span>
                    </Link>
                    <div className="flex flex-wrap gap-1.5 sm:shrink-0">
                      {sub.caseNumber ? (
                        <Link
                          to={`/portal/cases/${sub.caseId}`}
                          className="inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                        >
                          {t.rxOpenCase}
                        </Link>
                      ) : null}
                      <Link
                        to={`/portal/prescriptions/submissions/${sub.submissionId}`}
                        className="inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                      >
                        {t.rxOpenSubmission}
                      </Link>
                    </div>
                  </div>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </Page>
  );
}

export function PortalPrescriptionDetailPage() {
  const { submissionId = '' } = useParams();
  const { t, lang } = useLang();
  const [params] = useSearchParams();
  const created = params.get('created') === '1';
  const amended = params.get('amended') === '1';
  const detail = useApi<PrescriptionSubmissionDetails>(
    submissionId ? `/portal/prescriptions/submissions/${submissionId}?lang=${lang}` : null,
  );
  const [downloadError, setDownloadError] = useState<unknown>(null);

  async function download(assetId: string, fileName: string) {
    setDownloadError(null);
    try {
      const blob = await apiDownload(`/portal/prescriptions/uploads/${assetId}/content`);
      downloadBlob(blob, fileName);
    } catch (err) {
      setDownloadError(err);
    }
  }

  if (detail.loading && !detail.data) {
    return (
      <Page title={t.rxSnapshotTitle} eyebrow={t.rxPortalTitle}>
        <Skeleton lines={6} />
      </Page>
    );
  }
  if (detail.error && !detail.data) {
    return (
      <Page title={t.rxSnapshotTitle} eyebrow={t.rxPortalTitle}>
        <ErrorBox error={detail.error} onRetry={detail.refresh} />
      </Page>
    );
  }
  if (!detail.data) {
    return (
      <Page title={t.rxSnapshotTitle} eyebrow={t.rxPortalTitle}>
        <Empty>{t.errNotFound}</Empty>
      </Page>
    );
  }
  const d = detail.data;
  const openAmendment = d.openAmendment;
  const historical = d.templateVersionStatus !== 'Published';

  return (
    <Page
      title={d.templateName}
      eyebrow={
        <Link to="/portal/prescriptions" className="inline-flex min-h-[44px] items-center gap-1 underline-offset-4 hover:underline">
          <ArrowLeft aria-hidden className="h-3.5 w-3.5 rtl:rotate-180" />
          {t.rxBackToPortal}
        </Link>
      }
      description={
        <span className="flex flex-wrap items-center gap-1.5">
          <code className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.6875rem] font-bold text-[var(--ink)]" dir="ltr">{d.templateCode}</code>
          <span>{d.productCategory}</span>
          <span>·</span>
          <span>{t.rxVersionN.replace('{n}', String(d.templateVersionNumber))}</span>
          <span>·</span>
          <span>{t.pRxRevisionRow.replace('{n}', String(d.revisionNumber))}</span>
        </span>
      }
      actions={
        <SecondaryButton type="button" onClick={detail.refresh} className="text-xs">
          <RefreshCw aria-hidden className="h-3.5 w-3.5" />
          {t.rxRefresh}
        </SecondaryButton>
      }
    >
      <div className="flex min-w-0 flex-col gap-4">
        {created || amended ? (
          <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--ok)] bg-[var(--ok-soft)] p-3.5 text-sm" role="status">
            <p className="flex items-start gap-2 font-bold text-[var(--ok)]">
              <CheckCircle2 aria-hidden className="mt-0.5 h-4 w-4 shrink-0" />
              {t.rxSubmittedSuccess}
            </p>
            <p className="text-xs st-mute">{t.rxSubmittedHint}</p>
            {d.caseNumber ? (
              <div className="flex flex-wrap items-center gap-2">
                <span className="tnum rounded-[var(--r-sm)] bg-[var(--surface)] px-2 py-1 text-sm font-bold">{d.caseNumber}</span>
                <Link
                  to={`/portal/cases/${d.caseId}`}
                  className="inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] border border-[var(--border-strong)] bg-[var(--surface)] px-3 text-xs font-semibold hover:border-[var(--accent)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
                >
                  {t.rxOpenCase}
                </Link>
              </div>
            ) : null}
          </div>
        ) : null}

        {openAmendment ? (
          <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-lg)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3.5 text-sm" role="note">
            <div className="flex flex-wrap items-center gap-2">
              <Pill tone="warn">{t.rxOpenAmendment}</Pill>
              <span className="tnum text-xs st-mute">{formatDateTime(openAmendment.requestedAtUtc, lang)}</span>
            </div>
            <p className="break-words font-semibold" dir="auto">{openAmendment.reason}</p>
            <Link
              to={`/portal/prescriptions/submissions/${d.submissionId}/amend?amendmentId=${openAmendment.amendmentRequestId}`}
              className="inline-flex min-h-[44px] items-center justify-center gap-1.5 self-start rounded-[var(--r-sm)] bg-[var(--accent)] px-4 text-sm font-semibold text-[var(--on-accent)] shadow-[var(--shadow-1)] hover:bg-[var(--accent-ink)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]"
            >
              {t.rxAmendPrescription}
            </Link>
          </div>
        ) : null}

        <Section title={t.rxSnapshotTitle}>
          <div className="mb-3 flex min-w-0 flex-wrap items-center gap-1.5">
            <Pill tone={submissionTone(d.status)}><StatusText code={d.status} /></Pill>
            <Pill tone={historical ? 'warn' : 'ok'}>
              {t.rxVersionN.replace('{n}', String(d.templateVersionNumber))}
              {historical ? ` · ${t.rxHistoricalVersion}` : ` · ${t.rxStatusPublished}`}
            </Pill>
            <span className="tnum text-xs st-mute">{t.pRxRevisionRow.replace('{n}', String(d.revisionNumber))}</span>
            {!d.isCurrent ? <Pill tone="mute">{t.rxHistoricalVersion}</Pill> : null}
            {d.caseNumber ? (
              <Link
                to={`/portal/cases/${d.caseId}`}
                className="tnum inline-flex min-h-[44px] items-center rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-2 text-xs font-bold text-[var(--ink)] underline underline-offset-4"
              >
                {d.caseNumber}
              </Link>
            ) : null}
          </div>
          <dl className="grid min-w-0 gap-2 text-sm sm:grid-cols-2">
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
              <dt className="text-[0.6875rem] font-semibold st-mute">{t.rxPatientRef}</dt>
              <dd className="mt-0.5 break-all font-bold" dir="auto">{d.patientRef}</dd>
            </div>
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
              <dt className="text-[0.6875rem] font-semibold st-mute">{t.rxSubmittedAt}</dt>
              <dd className="tnum mt-0.5 font-semibold">{formatDateTime(d.submittedAtUtc, lang)}</dd>
            </div>
            <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
              <dt className="text-[0.6875rem] font-semibold st-mute">{t.rxPriority}</dt>
              <dd className="mt-0.5 font-semibold">{d.priority}</dd>
            </div>
            {d.dueDate ? (
              <div className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                <dt className="text-[0.6875rem] font-semibold st-mute">{t.rxCoreDueDate}</dt>
                <dd className="tnum mt-0.5 font-semibold">{formatDate(d.dueDate, lang)}</dd>
              </div>
            ) : null}
          </dl>
          <p className="mt-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute" role="note">
            {t.rxSnapshotSchemaNote.replace('{version}', String(d.templateVersionNumber))}
          </p>
        </Section>

        <Section title={t.rxReviewTitle}>
          <PrescriptionSnapshotFields
            fields={d.fields.map((f) => ({
              fieldKey: f.fieldKey,
              label: f.label,
              sectionLabel: f.sectionLabel,
              displayValue: f.displayValue,
              type: f.type,
            }))}
            attachments={d.attachments}
            onDownload={(assetId, fileName) => void download(assetId, fileName)}
          />
          {downloadError ? <div className="mt-2"><ErrorBox error={downloadError} /></div> : null}
          {d.attachments.length > 0 ? (
            <div className="mt-3">
              <h4 className="mb-1.5 flex items-center gap-1.5 text-xs font-bold st-mute">
                <FileText aria-hidden className="h-3.5 w-3.5" />
                {t.rxAttachments} ({d.attachments.length})
              </h4>
              <ul className="flex flex-wrap gap-1.5">
                {d.attachments.map((att) => (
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
        </Section>

        {d.amendments.length > 0 ? (
          <Section title={t.rxAmendments} hint={`${d.amendments.length}`}>
            <ul className="flex min-w-0 flex-col gap-2">
              {d.amendments.map((amendment: PrescriptionAmendmentView) => (
                <li key={amendment.amendmentRequestId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Pill tone={amendmentTone(amendment.status)}>{amendmentStatusLabel(t, amendment.status)}</Pill>
                    <span className="tnum text-xs st-mute">{formatDateTime(amendment.requestedAtUtc, lang)}</span>
                  </div>
                  <p className="mt-1.5 break-words" dir="auto">{amendment.reason}</p>
                  {amendment.resolvedAtUtc ? (
                    <p className="mt-1 text-xs st-mute">
                      {t.rxSubmittedAt}: <span className="tnum">{formatDateTime(amendment.resolvedAtUtc, lang)}</span>
                    </p>
                  ) : null}
                  {amendment.amendmentSubmissionId ? (
                    <Link
                      to={`/portal/prescriptions/submissions/${amendment.amendmentSubmissionId}`}
                      className="mt-1 inline-flex min-h-[44px] items-center gap-1 text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                    >
                      <History aria-hidden className="h-3.5 w-3.5" />
                      {t.rxOpenSubmission}
                    </Link>
                  ) : null}
                </li>
              ))}
            </ul>
          </Section>
        ) : null}

        {d.parentSubmissionId ? (
          <Link
            to={`/portal/prescriptions/submissions/${d.parentSubmissionId}`}
            className="inline-flex min-h-[44px] items-center gap-1.5 self-start text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
          >
            <History aria-hidden className="h-3.5 w-3.5" />
            {t.rxHistoricalVersion}
          </Link>
        ) : null}
      </div>
    </Page>
  );
}
