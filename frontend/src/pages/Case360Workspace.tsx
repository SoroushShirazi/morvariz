// Module 04: Case 360 workspace (staff + clinic portal). Read-only composition
// over every owning module: the page renders only server-authorized sections,
// server-derived attention and allowed actions, and delegates every command
// (revisions, collaboration, uploads) to its owning module surface.

import { useEffect, useId, useRef, useState, type FormEvent, type ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { ArrowLeft, Clock, RefreshCw, Upload } from 'lucide-react';
import { api, apiDownload, apiUpload } from '../api/client';
import { useAuth } from '../auth/session';
import { usePermissions } from '../auth/usePermissions';
import { useLang } from '../i18n/lang';
import { formatCount, formatDateOnly, formatDateTime } from '../i18n/format';
import {
  Button, Empty, ErrorBox, Page, Pill, SecondaryButton, Section, Skeleton, StatusText,
} from '../components/ui';
import { useApi } from '../components/useApi';
import { useDisplayPrefs } from '../theme/display';
import { CaseCollaborationCenter } from './CaseCollaborationCenter';
import { CasePrescriptionsPanel } from '../components/prescriptions/CasePrescriptionsPanel';
import { PrescriptionSnapshotFields } from '../components/prescriptions/PrescriptionFormRenderer';
import { downloadBlob } from '../components/prescriptions/helpers';
import type { PrescriptionSubmissionDetails } from '../components/prescriptions/model';
import {
  ActionsBar, ApprovalsBody, AttentionBody, DeliveryBody, FilesList, FinancialBody, InfoRow,
  OverviewStrip, ProductionBody, QualityBody, SectionStateNotice, TimelineList,
  type RenderHrefLink,
} from '../components/case360/Case360Parts';
import {
  actionLabel, actionStyleClass, isSectionAvailable, mergeTimelinePages, priorityLabel,
  priorityTone, sectionState, statusTone,
  type Case360Mode, type CaseWorkspaceFileSummary, type CaseWorkspaceSection,
  type CaseWorkspaceTimelineItem, type CaseWorkspaceTimelinePage, type CaseWorkspaceView,
} from '../components/case360/model';

interface PortalAccountLite {
  canRead?: boolean;
  canWrite?: boolean;
  CanRead?: boolean;
  CanWrite?: boolean;
}

const secondaryLinkClass =
  'inline-flex min-h-[44px] items-center justify-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border-strong)] bg-[var(--surface)] px-3.5 py-2 text-sm font-semibold text-[var(--ink)] transition-colors hover:bg-[var(--surface-tint)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--accent)]';

export function Case360WorkspacePage() {
  const { orgId, caseId } = useParams();
  return <Case360Workspace mode="staff" orgId={orgId ?? ''} caseId={caseId ?? ''} />;
}

export function PortalCaseWorkspacePage() {
  const { caseId } = useParams();
  return <Case360Workspace mode="portal" caseId={caseId ?? ''} />;
}

/** Portal current-submission snapshot: immutable fields + attachments fetched
 * from the owning Module 03 portal endpoint, rendered display-only. */
function PortalPrescriptionSnapshot({ submissionId }: { submissionId: string }) {
  const { t, lang } = useLang();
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

  if (detail.loading && !detail.data) return <Skeleton lines={3} announce={false} />;
  if (detail.error && !detail.data) return <ErrorBox error={detail.error} onRetry={detail.refresh} />;
  if (!detail.data) return <Empty>{t.wsPrescriptionEmpty}</Empty>;
  return (
    <div className="mt-1 flex min-w-0 flex-col gap-2">
      {downloadError ? <ErrorBox error={downloadError} /> : null}
      <PrescriptionSnapshotFields
        fields={detail.data.fields.map((f) => ({
          fieldKey: f.fieldKey,
          label: f.label,
          sectionLabel: f.sectionLabel,
          displayValue: f.displayValue,
          type: f.type,
        }))}
        attachments={detail.data.attachments}
        onDownload={(assetId, fileName) => void download(assetId, fileName)}
      />
    </div>
  );
}

function Case360Workspace({
  mode, caseId, orgId = '',
}: {
  mode: Case360Mode;
  caseId: string;
  orgId?: string;
}) {
  const { t, lang } = useLang();
  useDisplayPrefs();
  const { activeOrgId } = useAuth();
  const permOrgId = mode === 'staff' ? orgId : (activeOrgId ?? undefined);
  const perms = usePermissions(permOrgId);
  const base = mode === 'staff' ? `/cases/${caseId}/workspace` : `/portal/cases/${caseId}/workspace`;
  const workspacePath = caseId ? `${base}?lang=${lang}` : null;
  const ws = useApi<CaseWorkspaceView>(workspacePath);
  const account = useApi<PortalAccountLite>(mode === 'portal' ? '/portal/account' : null);
  const accountCanWrite = mode === 'portal'
    ? (account.data ? (account.data.canWrite ?? account.data.CanWrite ?? true) : true)
    : true;

  const fileInputId = useId();
  const uploadFormRef = useRef<HTMLFormElement>(null);
  const [pickedFile, setPickedFile] = useState<File | null>(null);
  const [uploadBusy, setUploadBusy] = useState(false);
  const [uploadError, setUploadError] = useState<unknown>(null);
  const [uploadOk, setUploadOk] = useState(false);
  const [downloadingId, setDownloadingId] = useState<string | null>(null);
  const [downloadError, setDownloadError] = useState<unknown>(null);

  const [timelineItems, setTimelineItems] = useState<CaseWorkspaceTimelineItem[]>([]);
  const [timelineCursor, setTimelineCursor] = useState<string | null>(null);
  const [timelineHasMore, setTimelineHasMore] = useState(false);
  const [timelineLoadingMore, setTimelineLoadingMore] = useState(false);
  const [timelineError, setTimelineError] = useState<unknown>(null);

  // Reset timeline paging whenever the workspace response is (re)loaded.
  useEffect(() => {
    const section = ws.data?.timeline;
    if (section && section.status === 'Available' && section.data) {
      setTimelineItems(section.data.items);
      setTimelineCursor(section.data.nextCursor ?? null);
      setTimelineHasMore(section.data.hasMore);
    } else {
      setTimelineItems([]);
      setTimelineCursor(null);
      setTimelineHasMore(false);
    }
    setTimelineError(null);
  }, [ws.data]);

  async function loadMoreTimeline() {
    if (timelineLoadingMore || !timelineCursor) return;
    setTimelineLoadingMore(true);
    setTimelineError(null);
    try {
      const page = await api<CaseWorkspaceTimelinePage>(
        `${base}/timeline?limit=20&cursor=${encodeURIComponent(timelineCursor)}`,
      );
      setTimelineItems((prev) => mergeTimelinePages(prev, page.items ?? []));
      setTimelineCursor(page.nextCursor ?? null);
      setTimelineHasMore(!!page.hasMore);
    } catch (err) {
      setTimelineError(err);
    } finally {
      setTimelineLoadingMore(false);
    }
  }

  async function uploadFile(event: FormEvent) {
    event.preventDefault();
    if (!pickedFile || uploadBusy) return;
    setUploadBusy(true);
    setUploadError(null);
    setUploadOk(false);
    try {
      const form = new FormData();
      form.append('file', pickedFile);
      if (mode === 'staff') {
        await apiUpload(`/orgs/${orgId}/files?caseId=${caseId}`, form);
      } else {
        await apiUpload(`/portal/cases/${caseId}/files`, form);
      }
      setUploadOk(true);
      setPickedFile(null);
      uploadFormRef.current?.reset();
      ws.refresh();
    } catch (err) {
      setUploadError(err);
    } finally {
      setUploadBusy(false);
    }
  }

  async function downloadFile(file: CaseWorkspaceFileSummary) {
    if (downloadingId) return;
    setDownloadingId(file.assetId);
    setDownloadError(null);
    try {
      const path = mode === 'staff'
        ? `/files/${file.assetId}/content`
        : `/portal/cases/${caseId}/files/${file.assetId}/content`;
      const blob = await apiDownload(path);
      downloadBlob(blob, file.fileName);
    } catch (err) {
      setDownloadError(err);
    } finally {
      setDownloadingId(null);
    }
  }

  const renderLink: RenderHrefLink = (href, className, children, key) => (
    href.startsWith('#')
      ? <a key={key} href={href} className={className}>{children}</a>
      : <Link key={key} to={href} className={className}>{children}</Link>
  );

  const eyebrow = mode === 'portal' ? t.portal : t.cases;

  if (!caseId || (mode === 'staff' && !orgId)) {
    return (
      <Page title={t.ws360Title} eyebrow={eyebrow}>
        <Empty>{t.wsSectionUnavailable}</Empty>
      </Page>
    );
  }

  if (ws.loading && !ws.data) {
    return (
      <Page title={t.ws360Title} eyebrow={eyebrow}>
        <Skeleton lines={6} />
      </Page>
    );
  }

  if (!ws.data) {
    return (
      <Page
        title={t.ws360Title}
        eyebrow={eyebrow}
        actions={
          <SecondaryButton type="button" onClick={ws.refresh}>
            <RefreshCw aria-hidden className="h-4 w-4" />
            {t.wsRefresh}
          </SecondaryButton>
        }
      >
        <ErrorBox error={ws.error} onRetry={ws.refresh} />
      </Page>
    );
  }

  const data = ws.data;
  const header = data.header;
  const actions = data.actions ?? [];
  const backHref = mode === 'staff' ? `/org/${orgId}/cases/${caseId}` : `/portal/cases/${caseId}`;
  const canUploadFile = actions.some((a) => a.key === 'upload-file')
    && (mode === 'staff' || accountCanWrite);
  const amendAction = actions.find((a) => a.key === 'amend-prescription');

  const staffCanWrite = perms.ready && perms.can('cases.update');
  const portalCanWriteCollab = perms.ready && perms.can('portal.communicate') && accountCanWrite;
  const collabAnchor = mode === 'staff' ? 'workspace-collaboration' : 'portal-workspace-collaboration';

  function noticeFor<T>(section: CaseWorkspaceSection<T>): ReactNode {
    const state = sectionState(section);
    return (
      <SectionStateNotice
        kind={state === 'forbidden' ? 'forbidden' : 'unavailable'}
        onRetry={state === 'unavailable' ? ws.refresh : undefined}
      />
    );
  }

  // Portal prescription summary + immutable snapshot from Module 03.
  let portalPrescription: ReactNode = null;
  if (mode === 'portal') {
    if (isSectionAvailable(data.prescription)) {
      const p = data.prescription.data;
      if (!p.latestSubmissionId) {
        portalPrescription = <Empty>{t.wsPrescriptionEmpty}</Empty>;
      } else {
        portalPrescription = (
          <div className="flex min-w-0 flex-col gap-3">
            <div className="flex min-w-0 flex-wrap items-center gap-1.5">
              {p.submissionStatus ? (
                <Pill tone={statusTone(p.submissionStatus)}>
                  <StatusText code={p.submissionStatus} />
                </Pill>
              ) : null}
              {p.templateName ? (
                <span className="break-words text-sm font-bold text-[var(--ink)]">{p.templateName}</span>
              ) : null}
              {p.templateCode ? (
                <code className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-[0.68rem] font-bold text-[var(--ink)]" dir="ltr">
                  {p.templateCode}
                </code>
              ) : null}
              {p.templateVersionNumber != null ? (
                <Pill tone="mute">{t.wsTemplateVersionN.replace('{n}', String(p.templateVersionNumber))}</Pill>
              ) : null}
              {p.revisionNumber != null ? (
                <Pill tone="info">{t.wsPrescriptionRevN.replace('{n}', String(p.revisionNumber))}</Pill>
              ) : null}
            </div>
            {p.openAmendmentRequestId ? (
              <div className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--warn)] bg-[var(--warn-soft)] p-3 text-sm" role="note">
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone="warn">{t.rxOpenAmendment}</Pill>
                </div>
                <p className="break-words font-semibold text-[var(--ink)]">
                  {t.wsPrescriptionOpenAmendmentClinic}
                </p>
                {p.openAmendmentReason ? (
                  <p className="break-words text-xs text-[var(--ink)]" dir="auto">{p.openAmendmentReason}</p>
                ) : null}
                {amendAction ? (
                  <div className="flex flex-wrap gap-2">
                    {renderLink(
                      amendAction.href,
                      actionStyleClass('primary'),
                      actionLabel(t, 'amend-prescription'),
                      'amend-prescription-link',
                    )}
                  </div>
                ) : null}
              </div>
            ) : null}
            {p.teeth.length > 0 || p.highlights.length > 0 ? (
              <dl className="grid min-w-0 gap-2 sm:grid-cols-2">
                {p.teeth.length > 0 ? (
                  <InfoRow label={t.wsTeeth}>
                    <span className="tnum inline-flex flex-wrap gap-1" dir="ltr">
                      {p.teeth.map((tooth) => (
                        <span key={tooth} className="rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-1.5 py-0.5 text-xs">
                          {tooth}
                        </span>
                      ))}
                    </span>
                  </InfoRow>
                ) : null}
                {p.highlights.length > 0 ? (
                  <InfoRow label={t.wsHighlights}>
                    <ul className="flex min-w-0 flex-col gap-1">
                      {p.highlights.map((h) => (
                        <li key={h.binding} className="break-words text-xs">
                          <span className="st-mute">{h.label}:</span> {h.displayValue}
                        </li>
                      ))}
                    </ul>
                  </InfoRow>
                ) : null}
              </dl>
            ) : null}
            {p.revisions.length > 0 ? (
              <div className="min-w-0">
                <h3 className="mb-1.5 text-xs font-bold st-mute">{t.wsPrescriptionRevisions}</h3>
                <ul className="flex min-w-0 flex-col gap-1.5">
                  {p.revisions.map((r) => (
                    <li
                      key={r.submissionId}
                      className="flex min-w-0 flex-wrap items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs"
                    >
                      <Pill tone={statusTone(r.status)}><StatusText code={r.status} /></Pill>
                      <span className="tnum font-semibold">
                        {t.wsPrescriptionRevN.replace('{n}', String(r.revisionNumber))}
                      </span>
                      <span className="tnum st-mute">
                        {t.wsTemplateVersionN.replace('{n}', String(r.templateVersionNumber))}
                      </span>
                      {r.isCurrent ? <Pill tone="ok">{t.wsFileLatest}</Pill> : null}
                      <span className="tnum st-faint">{formatDateTime(r.submittedAtUtc, lang)}</span>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}
            <div className="flex flex-wrap gap-2">
              {renderLink(
                `/portal/prescriptions/submissions/${p.latestSubmissionId}`,
                actionStyleClass('secondary'),
                t.wsPrescriptionOpen,
                'open-full-prescription',
              )}
            </div>
            <PortalPrescriptionSnapshot submissionId={p.latestSubmissionId} />
          </div>
        );
      }
    } else {
      portalPrescription = noticeFor(data.prescription);
    }
  }

  return (
    <Page
      title={header.displayTitle || header.caseNumber}
      eyebrow={
        <span className="inline-flex flex-wrap items-center gap-1.5">
          <span className="tnum" dir="ltr">{header.caseNumber}</span>
          <span aria-hidden>·</span>
          <span className="break-words">{eyebrow}</span>
        </span>
      }
      description={
        <span className="break-words">
          {t.patientRef}: <span className="font-semibold" dir="auto">{header.patientRef}</span>
        </span>
      }
      actions={
        <>
          <Link to={backHref} className={secondaryLinkClass}>
            <ArrowLeft aria-hidden className="h-4 w-4 rtl:rotate-180" />
            {t.wsBackToCase}
          </Link>
          <SecondaryButton type="button" onClick={ws.refresh}>
            <RefreshCw aria-hidden className="h-4 w-4" />
            {t.wsRefresh}
          </SecondaryButton>
        </>
      }
    >
      <div data-testid="case360-workspace" className="flex min-w-0 flex-col gap-4">
        {ws.error ? <ErrorBox error={ws.error} onRetry={ws.refresh} /> : null}

        <header
          data-testid="case360-header"
          className="min-w-0 overflow-hidden rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] shadow-[var(--shadow-1)]"
        >
          <div
            aria-hidden
            className="h-1 bg-[linear-gradient(90deg,var(--accent)_0%,var(--accent-2)_55%,var(--craft)_100%)] rtl:bg-[linear-gradient(270deg,var(--accent)_0%,var(--accent-2)_55%,var(--craft)_100%)]"
          />
          <div className="p-4 sm:p-5">
            <div className="flex min-w-0 flex-wrap items-start justify-between gap-3">
              <div className="min-w-0">
                <div className="flex flex-wrap items-center gap-1.5">
                  <Pill tone={statusTone(header.status)}>
                    <StatusText code={header.status} />
                  </Pill>
                  {header.priority ? (
                    <Pill tone={priorityTone(header.priority)}>{priorityLabel(t, header.priority)}</Pill>
                  ) : null}
                  {header.currentPrescriptionReference ? (
                    <span className="inline-flex min-w-0 flex-wrap items-center gap-1 rounded-[var(--r-sm)] bg-[var(--bg-deep)] px-2 py-0.5 text-[0.68rem] font-semibold text-[var(--ink)]">
                      <span>{t.wsPrescriptionRef}:</span>
                      <code className="break-all" dir="ltr">{header.currentPrescriptionReference}</code>
                      {header.currentPrescriptionVersion != null ? (
                        <span className="tnum">v{header.currentPrescriptionVersion}</span>
                      ) : null}
                      {header.currentPrescriptionRevision != null ? (
                        <span className="tnum">
                          {t.wsPrescriptionRevN.replace('{n}', String(header.currentPrescriptionRevision))}
                        </span>
                      ) : null}
                    </span>
                  ) : null}
                </div>
              </div>
              {header.lastActivityAtUtc ? (
                <p className="tnum flex min-w-0 items-center gap-1.5 text-xs st-mute">
                  <Clock aria-hidden className="h-3.5 w-3.5 shrink-0" />
                  <span>{t.wsLastActivity}: {formatDateTime(header.lastActivityAtUtc, lang)}</span>
                </p>
              ) : null}
            </div>
            <dl className="mt-3 grid min-w-0 grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-4">
              <InfoRow label={t.clinic}>{header.clinicName}</InfoRow>
              {header.dentistName ? <InfoRow label={t.dentist}>{header.dentistName}</InfoRow> : null}
              {mode === 'staff' ? (
                <InfoRow label={t.wsAssigned}>{header.assignedName ?? t.wsNoValue}</InfoRow>
              ) : null}
              {mode === 'staff' ? (
                <InfoRow label={t.wsBranch}>{header.branchName ?? t.wsNoValue}</InfoRow>
              ) : null}
              <InfoRow label={t.dueDate}>
                {header.dueDate ? formatDateOnly(header.dueDate, lang) : t.wsNoValue}
              </InfoRow>
              {mode === 'staff' && header.categories.length > 0 ? (
                <InfoRow label={t.wsCategories}>{header.categories.join(', ')}</InfoRow>
              ) : null}
            </dl>
          </div>
        </header>

        <Section title={t.wsOverview}>
          <OverviewStrip overview={data.overview} mode={mode} />
        </Section>

        <Section title={t.wsAttentionTitle} hint={t.wsAttentionHint}>
          <AttentionBody items={data.attention ?? []} mode={mode} renderLink={renderLink} />
        </Section>

        <Section title={t.wsActionsTitle} hint={t.wsActionsHint}>
          <ActionsBar actions={actions} renderLink={renderLink} />
        </Section>

        {mode === 'staff' ? (
          isSectionAvailable(data.prescription) ? (
            <CasePrescriptionsPanel
              caseId={caseId}
              orgId={orgId}
              anchor="workspace-prescriptions"
              onChanged={ws.refresh}
            />
          ) : (
            <Section anchor="workspace-prescriptions" title={t.rxNavTitle}>
              {noticeFor(data.prescription)}
            </Section>
          )
        ) : (
          <Section
            anchor="portal-workspace-prescriptions"
            title={t.wsPrescriptionTitle}
            hint={t.wsPrescriptionHint}
          >
            {portalPrescription}
          </Section>
        )}

        <Section
          anchor={mode === 'staff' ? 'workspace-files' : 'portal-workspace-files'}
          title={t.wsFilesTitle}
          hint={t.wsFilesHint}
        >
          {isSectionAvailable(data.files) ? (
            <div className="flex min-w-0 flex-col gap-3">
              <div className="flex min-w-0 flex-wrap items-center gap-1.5">
                <Pill tone="mute">
                  {t.wsFilesSummary
                    .replace('{total}', formatCount(data.files.data.totalAssets, lang))
                    .replace('{version}', formatCount(data.files.data.latestVersion, lang))}
                </Pill>
                {mode === 'staff' ? (
                  <Pill tone="info">
                    {t.wsFilesPortalVisible.replace(
                      '{count}',
                      formatCount(data.files.data.portalVisibleCount, lang),
                    )}
                  </Pill>
                ) : null}
              </div>
              {canUploadFile ? (
                <form
                  ref={uploadFormRef}
                  onSubmit={(e) => void uploadFile(e)}
                  className="flex min-w-0 flex-col gap-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3"
                >
                  {uploadError ? <ErrorBox error={uploadError} /> : null}
                  {uploadOk ? (
                    <p
                      role="status"
                      className="rounded-[var(--r-sm)] border border-[var(--ok)] bg-[var(--ok-soft)] px-2.5 py-2 text-xs font-semibold text-[var(--ok)]"
                    >
                      {t.wsFileUploaded}
                    </p>
                  ) : null}
                  <label htmlFor={fileInputId} className="text-xs font-semibold text-[var(--ink)]">
                    {t.wsFileChoose}
                  </label>
                  <input
                    id={fileInputId}
                    name="file"
                    type="file"
                    onChange={(e) => {
                      setPickedFile(e.target.files?.[0] ?? null);
                      setUploadOk(false);
                    }}
                    className="block w-full min-w-0 max-w-full text-sm file:me-3 file:min-h-[44px] file:rounded-[var(--r-sm)] file:border-0 file:bg-[var(--accent-soft)] file:px-3 file:text-sm file:font-semibold file:text-[var(--accent-ink)]"
                  />
                  <Button type="submit" disabled={!pickedFile || uploadBusy} className="self-start">
                    <Upload aria-hidden className="h-4 w-4" />
                    {uploadBusy ? t.wsFileUploading : t.wsFileUpload}
                  </Button>
                </form>
              ) : null}
              {downloadError ? <ErrorBox error={downloadError} /> : null}
              <FilesList
                files={data.files.data.recent ?? []}
                mode={mode}
                onDownload={(f) => void downloadFile(f)}
                downloadingId={downloadingId}
              />
            </div>
          ) : noticeFor(data.files)}
        </Section>

        {isSectionAvailable(data.collaboration) ? (
          <CaseCollaborationCenter
            mode={mode === 'staff' ? 'lab' : 'portal'}
            caseId={caseId}
            orgId={mode === 'staff' ? orgId : undefined}
            canWrite={mode === 'staff' ? staffCanWrite : portalCanWriteCollab}
            canInternal={mode === 'staff' && perms.can('messages.internal')}
            canClinicVisible={mode === 'portal' ? true : perms.can('messages.customer')}
            canUpload={mode === 'staff'
              ? perms.can('assets.upload')
              : perms.ready && perms.can('portal.orders.create') && accountCanWrite}
            canShare={mode === 'staff' && perms.can('assets.share')}
            onChanged={ws.refresh}
            anchor={collabAnchor}
          />
        ) : (
          <Section anchor={collabAnchor} title={t.wsCat_collaboration}>
            {noticeFor(data.collaboration)}
          </Section>
        )}

        {mode === 'staff' ? (
          <>
            <Section anchor="workspace-production" title={t.wsProductionTitle} hint={t.wsProductionHint}>
              {isSectionAvailable(data.production)
                ? <ProductionBody data={data.production.data} />
                : noticeFor(data.production)}
            </Section>
            <Section anchor="workspace-quality" title={t.wsQualityTitle} hint={t.wsQualityHint}>
              {isSectionAvailable(data.quality)
                ? <QualityBody data={data.quality.data} />
                : noticeFor(data.quality)}
            </Section>
          </>
        ) : null}

        <Section
          anchor={mode === 'staff' ? 'workspace-approvals' : 'portal-workspace-approvals'}
          title={t.wsApprovalsTitle}
          hint={t.wsApprovalsHint}
        >
          {isSectionAvailable(data.approvals)
            ? <ApprovalsBody data={data.approvals.data} mode={mode} />
            : noticeFor(data.approvals)}
        </Section>

        <Section
          anchor={mode === 'staff' ? 'workspace-delivery' : 'portal-workspace-delivery'}
          title={t.wsDeliveryTitle}
          hint={t.wsDeliveryHint}
        >
          {isSectionAvailable(data.delivery)
            ? <DeliveryBody data={data.delivery.data} />
            : noticeFor(data.delivery)}
        </Section>

        <Section
          anchor={mode === 'staff' ? 'workspace-financial' : 'portal-workspace-financial'}
          title={t.wsFinanceTitle}
          hint={t.wsFinanceHint}
        >
          {isSectionAvailable(data.financial)
            ? <FinancialBody data={data.financial.data} />
            : noticeFor(data.financial)}
        </Section>

        <Section
          anchor={mode === 'staff' ? 'workspace-timeline' : 'portal-workspace-timeline'}
          title={t.wsTimelineTitle}
          hint={t.wsTimelineHint}
        >
          {isSectionAvailable(data.timeline) ? (
            <TimelineList
              items={timelineItems}
              mode={mode}
              onLoadMore={() => void loadMoreTimeline()}
              hasMore={timelineHasMore}
              loadingMore={timelineLoadingMore}
              loadError={timelineError}
              onRetry={() => void loadMoreTimeline()}
            />
          ) : noticeFor(data.timeline)}
        </Section>
      </div>
    </Page>
  );
}
