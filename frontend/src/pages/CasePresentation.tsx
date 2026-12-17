// Interactive Dental Case Presentation.
// One audience-aware workspace over real case data: internal staff see the
// permitted complete case; clinic users receive only the server-approved clinic
// projection. The page never invents clinical findings or treats viewing as
// approval. 3D and chart components are reused from the existing product.

import { lazy, Suspense, useEffect, useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { api, apiDownload } from '../api/client';
import { useLang, tx, type Lang } from '../i18n/lang';
import { auditActionLabel } from '../i18n/eventLabels';
import type { Dict } from '../i18n/strings';
import { formatDateOnly, formatDateTime } from '../i18n/format';
import {
  Dialog, Empty, ErrorBox, FilePreviewDialog, Page, Pill, SecondaryButton,
  Section, Skeleton, StatusText, TextInput, Timeline,
} from '../components/ui';
import { useApi } from '../components/useApi';
import {
  ChartLegend, ChartToolbar, Odontogram, ToothTable,
  type CaseChart, type ChartView, type DentitionView, type Notation,
} from './Odontogram';
import { ToothDetailPanel } from './ToothDetail';

const CadCamPreview = lazy(() =>
  import('../studio/CadCamPreview').then((m) => ({ default: m.CadCamPreview })),
);

interface PresentationLine {
  tooth: string; catalogCode: string | null; catalogName: string | null;
  category: string | null; shade: string; material: string | null;
  quantity: number; status: string; unitRole: string | null; notes: string | null;
}

interface PresentationAsset {
  assetId: string; fileName: string; contentType: string; sizeBytes: number;
  version: number | null; sha256: string | null; role: string | null;
  createdAtUtc: string; contentPath: string;
}

interface PresentationHandoff {
  handoffId: string; assetId: string; assetVersion: number;
  sourceRevisionNumber: number | null; status: string; note: string | null;
  fileName: string | null; createdAtUtc: string;
}

interface PresentationApproval {
  approvalId: string; assetId: string; assetVersion: number;
  decision: string; reason: string; createdAtUtc: string;
}

interface PresentationRevisionRequest {
  requestId: string; assetId: string; assetVersion: number; body: string;
  status: string; resolutionNote: string | null; tooth: string | null;
  createdAtUtc: string; resolvedAtUtc: string | null;
}

interface PresentationDesign {
  activeHandoff: PresentationHandoff | null;
  handoffs: PresentationHandoff[];
  approvals: PresentationApproval[];
  revisions: PresentationRevisionRequest[];
}

interface PresentationOperation {
  operationId: string; type: string; status: string; equipmentName: string | null;
  startedAtUtc: string | null; completedAtUtc: string | null; outcome: string | null;
}

interface PresentationProductionTask {
  taskId: string; title: string; kind: string; status: string; priority: string;
  dueDate: string | null; createdAtUtc: string; startedAtUtc: string | null;
  completedAtUtc: string | null; statusNote: string | null;
  operations: PresentationOperation[];
  equipmentName: string | null; workcellName: string | null;
  blockerCodes: string[];
}

interface PresentationInspection {
  inspectionId: string; taskId: string | null; verdict: string;
  reason: string | null; createdAtUtc: string;
}

interface PresentationHold {
  holdId: string; scopeKind: string; scopeId: string; reason: string; createdAtUtc: string;
}

interface PresentationQuality {
  inspections: PresentationInspection[];
  holds: PresentationHold[];
}

interface PresentationMaterial {
  movementId: string; itemName: string; sku: string; lot: string | null;
  quantity: number; unit: string; type: string; expiryDate: string | null;
  createdAtUtc: string;
}

interface PresentationShipment {
  shipmentId: string; number: string; status: string; trackingRef: string | null;
  handedOverAtUtc: string | null; deliveredAtUtc: string | null; createdAtUtc: string;
}

interface PresentationTimeline {
  action: string; detail: string | null; atUtc: string; category: string;
}

interface PresentationMessage {
  noteId: string; body: string; isMine: boolean;
  replyToNoteId: string | null; createdAtUtc: string;
}

interface PresentationPermissions {
  canDownloadAssets: boolean; canOpenStudio: boolean;
  canComment: boolean; canUse3D: boolean;
}

interface CasePresentation {
  caseId: string; caseNumber: string; status: string; priority: string;
  dueDate: string | null; createdAtUtc: string; generatedAtUtc: string;
  audience: 'internal' | 'clinic'; isLive: boolean;
  clinicName: string; dentistName: string | null; patientRef: string;
  objective: string | null; restorationSummary: string | null;
  chart: CaseChart; lines: PresentationLine[]; assets: PresentationAsset[];
  design: PresentationDesign | null;
  production: PresentationProductionTask[] | null;
  quality: PresentationQuality | null;
  materials: PresentationMaterial[] | null;
  shipments: PresentationShipment[];
  timeline: PresentationTimeline[];
  messages: PresentationMessage[] | null;
  permissions: PresentationPermissions;
  unavailable: string[];
}

type SectionKey =
  | 'overview' | 'chart' | 'restorations' | 'media' | 'models' | 'design'
  | 'production' | 'quality' | 'materials' | 'documents' | 'timeline' | 'discussion' | 'shipments';

function unavailableLabel(t: Dict, key: string): string {
  switch (key) {
    case 'assets': return t.cpMedia;
    case 'design': return t.cpDesign;
    case 'designHandoffs': return t.cpHandoffs;
    case 'designApprovals': return t.cpApprovals;
    case 'production': return t.cpProduction;
    case 'quality': return t.cpQuality;
    case 'materials': return t.caseMaterials;
    case 'shipments': return t.cpShipments;
    case 'internalNotes': return t.cpDiscussion;
    default: return key;
  }
}

function isImage(contentType: string): boolean {
  return contentType.startsWith('image/');
}

function isModel(asset: PresentationAsset): boolean {
  return asset.contentType === 'model/stl' || asset.contentType === 'model/obj'
    || asset.contentType === 'model/ply' || asset.contentType === 'model/gltf-binary'
    || asset.contentType === 'model/gltf+json' || asset.contentType === 'model/3mf'
    || /\.(stl|obj|ply|glb|gltf|3mf)$/i.test(asset.fileName);
}

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'info' | 'mute' {
  if (status === 'Completed' || status === 'Done' || status === 'Accepted' || status === 'Pass') return 'ok';
  if (status === 'Rejected' || status === 'Cancelled' || status === 'Fail' || status === 'Blocked') return 'err';
  if (status === 'InProgress' || status === 'Submitted' || status === 'Active') return 'info';
  return 'mute';
}



function blockerLabel(t: Dict, code: string): string {
  switch (code) {
    case 'task.blocked': return t.pvBlockerTaskBlocked;
    case 'organization.suspended': return t.pvBlockerOrgSuspended;
    case 'quality.hold-active': return t.pvBlockerHoldActive;
    case 'quality.failed-without-rework': return t.pvBlockerFailedNoRework;
    case 'handoff.missing': return t.pvBlockerHandoffMissing;
    case 'handoff.newer-version': return t.pvBlockerDesignStale;
    case 'equipment.out-of-service': return t.pvBlockerEquipmentDown;
    case 'assets.missing': return t.pvBlockerAssetsMissing;
    default: return code;
  }
}

function eventLabel(t: Dict, lang: Lang, action: string): string {
  switch (action) {
    case 'case.created': return t.evCreated;
    case 'case.submitted': return t.evSubmitted;
    case 'case.accepted': return t.evAccepted;
    case 'case.rejected': return t.evRejected;
    case 'case.cancelled': return t.evCancelled;
    case 'case.completed': return t.evCompleted;
    case 'case.handoff-created': return t.evHandoffCreated;
    case 'case.handoff-superseded': return t.evHandoffSuperseded;
    case 'case.handoff-cancelled': return t.evHandoffCancelled;
    case 'case.task-created': return t.pvEvTaskCreated;
    case 'case.task-started': return t.pvEvTaskStarted;
    case 'case.task-completed': return t.pvEvTaskCompleted;
    case 'case.asset-uploaded': return t.pvEvAssetUploaded;
    case 'case.asset-versioned': return t.pvEvAssetVersioned;
    case 'case.asset-attached': return t.pvEvAssetAttached;
    case 'case.qc-failed': return t.pvEvQcFailed;
    case 'case.qc-passed': return t.pvEvQcPassed;
    case 'case.rework-created': return t.pvEvReworkCreated;
    case 'case.operation-recorded': return t.pvEvOperationRecorded;
    case 'case.operation-started': return t.pvEvOperationStarted;
    case 'case.operation-completed': return t.pvEvOperationCompleted;
    case 'case.operation-skipped': return t.pvEvOperationSkipped;
    case 'quality.hold-active': return t.pvBlockerHoldActive;
    case 'Consume': return t.stConsume;
    case 'Reserve': return t.stReserve;
    case 'Release': return t.stRelease;
    case 'Waste': return t.stWaste;
    case 'Receipt': return t.stReceipt;
    default: return auditActionLabel(action, lang);
  }
}

function ProtectedImage({ contentPath, alt, className }: {
  contentPath: string; alt: string; className?: string;
}) {
  const [url, setUrl] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);
  useEffect(() => {
    let active = true;
    let objectUrl: string | null = null;
    setUrl(null);
    setFailed(false);
    void apiDownload(contentPath)
      .then((blob) => {
        objectUrl = URL.createObjectURL(blob);
        if (active) setUrl(objectUrl);
      })
      .catch(() => { if (active) setFailed(true); });
    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [contentPath]);
  if (failed) return <div className="flex h-40 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface-tint)] text-xs st-mute">—</div>;
  if (!url) return <Skeleton lines={3} />;
  return <img src={url} alt={alt} loading="lazy" className={className} />;
}

export function CasePresentationPage({ audience }: { audience: 'internal' | 'clinic' }) {
  const { t, lang } = useLang();
  const { orgId, caseId } = useParams();
  const [params, setParams] = useSearchParams();
  const [selectedTooth, setSelectedTooth] = useState<string | null>(null);
  const [dentition, setDentition] = useState<DentitionView>('permanent');
  const [notation, setNotation] = useState<Notation>('FDI');
  const [chartView, setChartView] = useState<ChartView>('chart');
  const [mediaAsset, setMediaAsset] = useState<PresentationAsset | null>(null);
  const [modelAsset, setModelAsset] = useState<PresentationAsset | null>(null);
  const [documentFile, setDocumentFile] = useState<{ url: string; name: string; contentType: string } | null>(null);
  const [documentError, setDocumentError] = useState<unknown>(null);
  const [reply, setReply] = useState('');
  const [sending, setSending] = useState(false);
  const [messageError, setMessageError] = useState<unknown>(null);
  // Print is a complete document, not the on-screen tab: every available
  // section is rendered while print media is active (media query, the
  // beforeprint event and Playwright's emulateMedia/page.pdf all covered).
  const [printing, setPrinting] = useState(false);
  useEffect(() => {
    if (typeof window === 'undefined') return;
    const query = typeof window.matchMedia === 'function' ? window.matchMedia('print') : null;
    const sync = () => setPrinting(query ? query.matches : false);
    const before = () => setPrinting(true);
    const after = () => sync();
    sync();
    query?.addEventListener?.('change', sync);
    window.addEventListener('beforeprint', before);
    window.addEventListener('afterprint', after);
    return () => {
      query?.removeEventListener?.('change', sync);
      window.removeEventListener('beforeprint', before);
      window.removeEventListener('afterprint', after);
    };
  }, []);

  const apiPath = audience === 'internal'
    ? `/orgs/${orgId}/cases/${caseId}/presentation`
    : `/portal/cases/${caseId}/presentation`;
  const pres = useApi<CasePresentation>(caseId ? apiPath : null);

  const images = (pres.data?.assets ?? []).filter((a) => isImage(a.contentType));
  const models = (pres.data?.assets ?? []).filter(isModel);
  const documents = (pres.data?.assets ?? []).filter((a) => !isImage(a.contentType) && !isModel(a));

  const sections: { key: SectionKey; label: string }[] = pres.data ? [
    { key: 'overview', label: t.cpOverview },
    { key: 'chart', label: t.cpChart },
    ...(pres.data.lines.length > 0 ? [{ key: 'restorations' as const, label: t.cpRestorations }] : []),
    ...(images.length > 0 ? [{ key: 'media' as const, label: t.cpMedia }] : []),
    ...(models.length > 0 ? [{ key: 'models' as const, label: t.cpModels }] : []),
    ...(pres.data.design ? [{ key: 'design' as const, label: t.cpDesign }] : []),
    ...(pres.data.production ? [{ key: 'production' as const, label: t.cpProduction }] : []),
    ...(pres.data.quality ? [{ key: 'quality' as const, label: t.cpQuality }] : []),
    ...(pres.data.materials !== null ? [{ key: 'materials' as const, label: t.caseMaterials }] : []),
    ...(documents.length > 0 ? [{ key: 'documents' as const, label: t.cpDocuments }] : []),
    ...(pres.data.timeline.length > 0 ? [{ key: 'timeline' as const, label: t.cpTimeline }] : []),
    ...(pres.data.messages !== null ? [{ key: 'discussion' as const, label: t.cpDiscussion }] : []),
    ...(pres.data.shipments.length > 0 ? [{ key: 'shipments' as const, label: t.cpShipments }] : []),
  ] : [];
  const requestedSection = params.get('section');
  const current: SectionKey = sections.some((s) => s.key === requestedSection)
    ? requestedSection as SectionKey
    : 'overview';

  function go(section: SectionKey) {
    const next = new URLSearchParams(params);
    if (section === 'overview') next.delete('section');
    else next.set('section', section);
    setParams(next, { replace: true });
  }

  /** On screen: the selected section. In print: every available section, in
   *  order — the same set the section nav offers, never an empty placeholder. */
  const available = (section: SectionKey) => sections.some((s) => s.key === section);
  const showing = (section: SectionKey) => available(section) && (printing || current === section);

  async function openDocument(asset: PresentationAsset) {
    setDocumentError(null);
    try {
      const blob = await apiDownload(asset.contentPath);
      setDocumentFile({ url: URL.createObjectURL(blob), name: asset.fileName, contentType: asset.contentType });
    } catch (err) {
      setDocumentError(err);
    }
  }

  function closeDocument() {
    if (documentFile) URL.revokeObjectURL(documentFile.url);
    setDocumentFile(null);
  }

  async function sendReply() {
    if (!reply.trim() || sending) return;
    setSending(true);
    setMessageError(null);
    try {
      await api(`/portal/cases/${caseId}/notes`, {
        method: 'POST',
        body: JSON.stringify({ body: reply.trim(), replyToNoteId: null }),
      });
      setReply('');
      pres.refresh();
    } catch (err) {
      setMessageError(err);
    } finally {
      setSending(false);
    }
  }

  const backHref = audience === 'internal'
    ? `/org/${orgId}/cases/${caseId}`
    : `/portal/cases/${caseId}`;

  return (
    <Page
      title={pres.data?.caseNumber ?? t.cpTitle}
      eyebrow={audience === 'internal' ? t.cpInternalAudience : t.cpClinicAudience}
      description={pres.data ? (
        <span className="tnum">
          {pres.data.clinicName}
          {pres.data.dentistName ? ` · ${pres.data.dentistName}` : ''}
          {' · '}{pres.data.patientRef}
          {pres.data.dueDate ? ` · ${t.cpDue}: ${formatDateOnly(pres.data.dueDate, lang)}` : ''}
        </span>
      ) : undefined}
      actions={
        <div className="flex flex-wrap items-center gap-1.5 print:hidden">
          <SecondaryButton type="button" onClick={() => window.print()}>{t.cpPrint}</SecondaryButton>
          <Link to={backHref} className="inline-flex min-h-[44px] items-center rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 text-sm font-semibold hover:border-[var(--accent)]">
            {audience === 'internal' ? t.cpBackToCase : t.cpBackToPortal}
          </Link>
        </div>
      }
    >
      {pres.loading && !pres.data ? (
        <Skeleton lines={8} />
      ) : pres.error ? (
        <ErrorBox error={pres.error} onRetry={pres.refresh} />
      ) : pres.data ? (
        <div className="flex flex-col gap-4 print:block">
          <div className="flex flex-wrap items-center gap-1.5">
            <Pill tone={statusTone(pres.data.status)}><StatusText code={pres.data.status} /></Pill>
            {pres.data.priority === 'Rush' ? <Pill tone="warn">{t.rush}</Pill> : null}
            <Pill tone="info">{audience === 'internal' ? t.cpInternalAudience : t.cpClinicAudience}</Pill>
            {pres.data.isLive ? <Pill tone="mute">{t.cpLiveView}</Pill> : null}
            <span className="tnum text-[11px] st-faint">
              {t.cpGeneratedAt}: {formatDateTime(pres.data.generatedAtUtc, lang)}
            </span>
          </div>

          <div className="pres-print-grid grid min-w-0 gap-4 lg:grid-cols-[200px_minmax(0,1fr)]">
            <nav aria-label={t.cpSections} className="min-w-0 print:hidden lg:sticky lg:top-20 lg:h-max">
              <ul className="flex min-w-0 gap-1 overflow-x-auto pb-1 lg:flex-col lg:overflow-visible">
                {sections.map((section) => (
                  <li key={section.key} className="shrink-0">
                    <button
                      type="button"
                      onClick={() => go(section.key)}
                      aria-current={current === section.key ? 'page' : undefined}
                      className={`min-h-[44px] w-full whitespace-nowrap rounded-[var(--r-sm)] px-3 text-start text-sm transition-colors hover:bg-[var(--surface-tint)] ${
                        current === section.key
                          ? 'bg-[var(--accent-soft)] font-semibold text-[var(--accent-ink)]'
                          : 'st-mute'
                      }`}
                    >
                      {section.label}
                    </button>
                  </li>
                ))}
              </ul>
            </nav>

            <main className="pres-print-main min-w-0 print:w-full">
              {showing('overview') ? (
                <OverviewSection pres={pres.data} orgId={orgId ?? ''} audience={audience} lang={lang} onSection={go} />
              ) : null}
              {showing('chart') ? (
                <Section title={t.cpChart} hint={t.chartHint}>
                  <div className="print:hidden">
                    <ChartToolbar
                      dentition={dentition}
                      onDentition={setDentition}
                      notation={notation}
                      onNotation={setNotation}
                      view={chartView}
                      onView={setChartView}
                    />
                  </div>
                  <div className="mt-3 flex flex-col gap-4 2xl:flex-row">
                    <div className="min-w-0 flex-1 overflow-x-auto">
                      {chartView === 'chart' ? (
                        <Odontogram
                          chart={pres.data.chart}
                          selected={selectedTooth}
                          onSelect={setSelectedTooth}
                          dentition={dentition}
                          notation={notation}
                        />
                      ) : (
                        <ToothTable
                          chart={pres.data.chart}
                          dentition={dentition}
                          notation={notation}
                          selected={selectedTooth}
                          onSelect={setSelectedTooth}
                        />
                      )}
                      <div className="mt-3"><ChartLegend /></div>
                      <p className="mt-2 text-[0.68rem] st-faint">{t.chartAnatomyNote}</p>
                    </div>
                    <ToothDetailPanel
                      tooth={pres.data.chart.teeth.find((x) => x.code === selectedTooth) ?? null}
                      chart={pres.data.chart}
                      notation={notation}
                      orgId={audience === 'internal' ? orgId : undefined}
                      caseId={audience === 'internal' ? caseId : undefined}
                      showCaseFiles={audience === 'internal'}
                    />
                  </div>
                </Section>
              ) : null}
              {showing('restorations') ? <RestorationsSection pres={pres.data} /> : null}
              {showing('media') ? (
                <MediaSection pres={pres.data} images={images} onOpen={setMediaAsset} />
              ) : null}
              {showing('models') ? (
                <ModelsSection pres={pres.data} models={models} selected={modelAsset} onSelect={setModelAsset} orgId={orgId} lang={lang} />
              ) : null}
              {showing('design') ? <DesignSection pres={pres.data} lang={lang} /> : null}
              {showing('production') ? <ProductionSection pres={pres.data} lang={lang} /> : null}
              {showing('quality') ? <QualitySection pres={pres.data} lang={lang} /> : null}
              {showing('materials') ? <MaterialsSection pres={pres.data} lang={lang} /> : null}
              {showing('documents') ? (
                <DocumentsSection
                  pres={pres.data}
                  documents={documents}
                  lang={lang}
                  onOpen={openDocument}
                  error={documentError}
                />
              ) : null}
              {showing('timeline') ? <TimelineSection pres={pres.data} lang={lang} /> : null}
              {showing('discussion') ? (
                <DiscussionSection
                  pres={pres.data}
                  lang={lang}
                  reply={reply}
                  setReply={setReply}
                  send={sendReply}
                  sending={sending}
                  error={messageError}
                />
              ) : null}
              {showing('shipments') ? <ShipmentsSection pres={pres.data} lang={lang} /> : null}
            </main>
          </div>

          {audience === 'internal' && pres.data.unavailable.length > 0 ? (
            <p className="text-[11px] st-faint">
              {tx(t.pvUnavailable, { sections: pres.data.unavailable.map((k) => unavailableLabel(t, k)).join(', ') })}
            </p>
          ) : null}
          {audience === 'clinic' ? (
            <p className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">
              {t.cpClinicScopeNote}
            </p>
          ) : null}
          <p className="text-[11px] st-faint">{t.cpLiveNote}</p>

          {mediaAsset ? (
            <Dialog title={mediaAsset.fileName} onClose={() => setMediaAsset(null)} wide>
              <div className="flex flex-col gap-2">
                <ProtectedImage contentPath={mediaAsset.contentPath} alt={mediaAsset.fileName} className="max-h-[70dvh] w-full rounded-[var(--r-sm)] object-contain" />
                <AssetMeta asset={mediaAsset} lang={lang} />
              </div>
            </Dialog>
          ) : null}
          {documentFile ? <FilePreviewDialog file={documentFile} onClose={closeDocument} /> : null}
        </div>
      ) : (
        <Empty />
      )}
    </Page>
  );
}

function AssetMeta({ asset, lang }: { asset: PresentationAsset; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  return (
    <p className="tnum flex flex-wrap gap-x-3 gap-y-1 text-[11px] st-faint">
      <span>{asset.contentType}</span>
      <span>{formatBytes(asset.sizeBytes)}</span>
      {asset.version != null ? <span>{t.cpAssetVersion}: v{asset.version}</span> : null}
      <span>{formatDateTime(asset.createdAtUtc, lang)}</span>
      {asset.sha256 ? <span title={asset.sha256}>SHA-256: {asset.sha256.slice(0, 16)}…</span> : null}
    </p>
  );
}

function OverviewSection({ pres, orgId, audience, lang, onSection }: {
  pres: CasePresentation; orgId: string; audience: 'internal' | 'clinic';
  lang: ReturnType<typeof useLang>['lang'];
  onSection: (section: SectionKey) => void;
}) {
  const { t } = useLang();
  const counts = {
    lines: pres.lines.length,
    teeth: pres.chart.teethWithLines,
    media: pres.assets.filter((a) => isImage(a.contentType)).length,
    models: pres.assets.filter(isModel).length,
  };
  return (
    <div className="flex flex-col gap-4">
      <Section title={t.cpOverview} hint={t.cpOverviewHint}>
        <dl className="grid gap-2 text-sm sm:grid-cols-2 xl:grid-cols-4">
          <OverviewCell label={t.cpCaseNumber} value={pres.caseNumber} mono />
          <OverviewCell label={t.status} value={<StatusText code={pres.status} />} />
          <OverviewCell label={t.cpClinic} value={pres.clinicName} />
          <OverviewCell label={t.cpPatientRef} value={pres.patientRef} mono />
          <OverviewCell label={t.cpDue} value={pres.dueDate ? formatDateOnly(pres.dueDate, lang) : t.pvNotAvailable} mono />
          <OverviewCell label={t.cpCreated} value={formatDateTime(pres.createdAtUtc, lang)} mono />
          <OverviewCell label={t.cpRestorationSummary} value={pres.restorationSummary ?? t.pvNoRestoration} />
          <OverviewCell label={t.cpTeethWithRecords} value={tx(t.cpCount, { count: counts.teeth })} mono />
        </dl>
        {pres.objective ? (
          <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
            <p className="text-[11px] font-semibold st-faint">{t.cpObjective}</p>
            <p className="mt-1 whitespace-pre-wrap break-words text-sm">{pres.objective}</p>
          </div>
        ) : null}
        {pres.design?.activeHandoff ? (
          <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm">
            <p className="text-[11px] font-semibold st-faint">{t.cpActiveHandoff}</p>
            <p className="mt-1 font-semibold">
              {pres.design.activeHandoff.fileName ?? t.pvDesignAsset}
              {' · '}v{pres.design.activeHandoff.assetVersion}
              {pres.design.activeHandoff.sourceRevisionNumber != null ? ` · r${pres.design.activeHandoff.sourceRevisionNumber}` : ''}
            </p>
            <p className="tnum text-[11px] st-faint">{formatDateTime(pres.design.activeHandoff.createdAtUtc, lang)}</p>
          </div>
        ) : null}
        <div className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
          <CountCell label={t.cpRestorations} value={counts.lines} />
          <CountCell label={t.cpMedia} value={counts.media} />
          <CountCell label={t.cpModels} value={counts.models} />
          <CountCell label={t.cpTimeline} value={pres.timeline.length} />
        </div>
      </Section>

      {pres.timeline.length > 0 ? (
        <Section title={t.cpRecentActivity} hint={t.cpRecentActivityHint} action={<button type="button" onClick={() => onSection('timeline')} className="print:hidden text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">{t.cpTimeline}</button>}>
          <Timeline items={pres.timeline.slice(0, 6).map((e, i) => ({
            key: `${e.atUtc}-${i}`,
            title: eventLabel(t, lang, e.action),
            meta: <>{e.detail ? `${e.detail} · ` : ''}{formatDateTime(e.atUtc, lang)}</>,
            tone: e.category === 'quality' ? 'warn' : e.category === 'material' ? 'craft' : 'info',
          }))} />
        </Section>
      ) : null}

      {audience === 'clinic' ? (
        <p className="text-[11px] st-faint">{t.cpClinicScopeNote}</p>
      ) : (
        <div className="flex flex-wrap gap-2 print:hidden">
          <Link to={`/org/${orgId}/cases/${pres.caseId}`} className="text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
            {t.cpOpenCase}
          </Link>
          {pres.permissions.canOpenStudio ? (
            <Link to={`/org/${orgId}/studio?caseId=${pres.caseId}`} className="text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
              {t.cpOpenStudio}
            </Link>
          ) : null}
        </div>
      )}
    </div>
  );
}

function OverviewCell({ label, value, mono = false }: { label: string; value: ReactNode; mono?: boolean }) {
  return (
    <div className="pres-print-card rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2">
      <dt className="text-[10px] st-faint">{label}</dt>
      <dd className={`mt-0.5 break-words text-xs font-semibold leading-snug ${mono ? 'tnum' : ''}`} title={typeof value === 'string' ? value : undefined}>{value}</dd>
    </div>
  );
}

function CountCell({ label, value }: { label: string; value: number }) {
  return (
    <div className="pres-print-card rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-center">
      <dd className="tnum text-lg font-bold">{value}</dd>
      <dt className="text-[10px] st-faint">{label}</dt>
    </div>
  );
}

function RestorationsSection({ pres }: { pres: CasePresentation }) {
  const { t } = useLang();
  return (
    <Section title={t.cpRestorations} hint={t.cpRestorationsHint}>
      {pres.lines.length === 0 ? <Empty>{t.cpNoLines}</Empty> : (
        <div className="table-scroll" role="region" tabIndex={0} aria-label={t.cpRestorations}>
          <table className="w-full min-w-[640px] text-xs">
            <thead><tr className="border-b border-[var(--border)] text-start st-faint">
              <th className="py-1.5 text-start font-semibold">{t.cpTooth}</th>
              <th className="py-1.5 text-start font-semibold">{t.cpRestoration}</th>
              <th className="py-1.5 text-start font-semibold">{t.shade}</th>
              <th className="py-1.5 text-start font-semibold">{t.material}</th>
              <th className="py-1.5 text-start font-semibold">{t.quantity}</th>
              <th className="py-1.5 text-start font-semibold">{t.status}</th>
            </tr></thead>
            <tbody>{pres.lines.map((l, i) => (
              <tr key={`${l.tooth}-${i}`} className="border-b border-[var(--border)] last:border-0">
                <td className="tnum py-1.5 font-semibold">{l.tooth || '—'}</td>
                <td className="py-1.5">{l.catalogName ?? '—'}{l.category ? ` · ${l.category}` : ''}</td>
                <td className="tnum py-1.5">{l.shade}</td>
                <td className="py-1.5">{l.material ?? '—'}</td>
                <td className="tnum py-1.5">{l.quantity}</td>
                <td className="py-1.5"><Pill tone={statusTone(l.status)}><StatusText code={l.status} /></Pill></td>
              </tr>
            ))}</tbody>
          </table>
          {pres.lines.some((l) => l.notes) ? (
            <ul className="mt-3 flex flex-col gap-1.5">
              {pres.lines.filter((l) => l.notes).map((l, i) => (
                <li key={`note-${i}`} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                  <span className="font-semibold">{l.tooth || '—'}: </span>{l.notes}
                </li>
              ))}
            </ul>
          ) : null}
        </div>
      )}
      <p className="mt-3 text-[11px] st-faint">{t.cpRestorationsNote}</p>
    </Section>
  );
}

function MediaSection({ pres, images, onOpen }: {
  pres: CasePresentation; images: PresentationAsset[];
  onOpen: (asset: PresentationAsset) => void;
}) {
  const { t } = useLang();
  return (
    <Section title={t.cpMedia} hint={t.cpMediaHint}>
      {images.length === 0 ? <Empty>{t.cpNoMedia}</Empty> : (
        <>
          {!pres.permissions.canDownloadAssets ? <p className="mb-2 text-xs st-mute">{t.cpNoAssetAccess}</p> : null}
          <ul className="grid grid-cols-2 gap-2 sm:grid-cols-3">
            {images.map((a) => (
              <li key={a.assetId} className="min-w-0 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-1.5">
                {pres.permissions.canDownloadAssets ? (
                  <button type="button" onClick={() => onOpen(a)} className="block w-full overflow-hidden rounded-[var(--r-sm)] focus-visible:outline focus-visible:outline-2 focus-visible:outline-[var(--accent)]">
                    <ProtectedImage contentPath={a.contentPath} alt={a.fileName} className="h-36 w-full object-cover sm:h-44" />
                  </button>
                ) : (
                  <div className="flex h-36 items-center justify-center rounded-[var(--r-sm)] bg-[var(--surface)] text-xs st-faint">—</div>
                )}
                <p className="mt-1 truncate text-[11px] font-medium" title={a.fileName}>{a.fileName}</p>
                <p className="tnum text-[10px] st-faint">{formatBytes(a.sizeBytes)}</p>
              </li>
            ))}
          </ul>
        </>
      )}
    </Section>
  );
}

function ModelsSection({ pres, models, selected, onSelect, orgId, lang }: {
  pres: CasePresentation; models: PresentationAsset[];
  selected: PresentationAsset | null; onSelect: (asset: PresentationAsset | null) => void;
  orgId: string | undefined; lang: ReturnType<typeof useLang>['lang'];
}) {
  const { t } = useLang();
  const active = selected ?? models[0] ?? null;
  return (
    <Section title={t.cpModels} hint={t.cpModelsHint}>
      {models.length === 0 ? <Empty>{t.cpNoModels}</Empty> : (
        <div className="flex flex-col gap-3">
          <ul className="flex flex-wrap gap-1.5">
            {models.map((a) => (
              <li key={a.assetId}>
                <button
                  type="button"
                  onClick={() => onSelect(a)}
                  aria-pressed={active?.assetId === a.assetId}
                  className={`min-h-[44px] rounded-[var(--r-sm)] border px-2.5 py-1.5 text-start text-xs ${
                    active?.assetId === a.assetId
                      ? 'border-[var(--accent)] bg-[var(--accent-soft)] font-semibold'
                      : 'border-[var(--border)] bg-[var(--surface-tint)]'
                  }`}
                >
                  {a.fileName}
                  <span className="tnum block text-[10px] st-faint">v{a.version ?? '—'} · {formatBytes(a.sizeBytes)}</span>
                </button>
              </li>
            ))}
          </ul>
          {active ? (
            <div className="min-w-0">
              {!pres.permissions.canUse3D || !pres.permissions.canDownloadAssets ? (
                <p className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">{t.cpNoAssetAccess}</p>
              ) : (
                <Suspense fallback={<Skeleton lines={4} />}>
                  <div className="print:hidden">
                    <CadCamPreview assetId={active.assetId} fileName={active.fileName} contentPath={active.contentPath} />
                  </div>
                </Suspense>
              )}
              <div className="mt-1.5 flex flex-wrap items-center gap-2">
                <AssetMeta asset={active} lang={lang} />
                {pres.audience === 'internal' && pres.permissions.canOpenStudio && orgId ? (
                  <Link to={`/org/${orgId}/studio?caseId=${pres.caseId}&assetId=${active.assetId}`} className="text-[11px] font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-4">
                    {t.cpOpenStudio}
                  </Link>
                ) : null}
              </div>
              <p className="mt-1 text-[11px] st-faint">{t.cp3DNote}</p>
            </div>
          ) : null}
        </div>
      )}
    </Section>
  );
}

function DesignSection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  if (!pres.design) return <Section title={t.cpDesign} hint={t.cpDesignHint}><Empty>{t.cpNoDesign}</Empty></Section>;
  const d = pres.design;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.cpDesign} hint={t.cpDesignHint}>
        {d.activeHandoff ? (
          <div className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <p className="font-semibold">{d.activeHandoff.fileName ?? t.pvDesignAsset} · v{d.activeHandoff.assetVersion}</p>
              <Pill tone={statusTone(d.activeHandoff.status)}><StatusText code={d.activeHandoff.status} /></Pill>
            </div>
            <p className="tnum mt-1 text-[11px] st-faint">
              {d.activeHandoff.sourceRevisionNumber != null ? `${t.cpSourceRevision}: r${d.activeHandoff.sourceRevisionNumber} · ` : ''}
              {formatDateTime(d.activeHandoff.createdAtUtc, lang)}
            </p>
            {d.activeHandoff.note ? <p className="mt-1 whitespace-pre-wrap break-words text-xs">{d.activeHandoff.note}</p> : null}
          </div>
        ) : <p className="text-xs st-mute">{t.cpNoActiveHandoff}</p>}
      </Section>
      {d.handoffs.length > 1 ? (
        <Section title={t.cpHandoffs} hint={`${d.handoffs.length}`}>
          <ul className="flex flex-col gap-1.5">
            {d.handoffs.map((h) => (
              <li key={h.handoffId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="font-semibold">{h.fileName ?? h.assetId.slice(0, 8)} · v{h.assetVersion}</span>
                  <Pill tone={statusTone(h.status)}><StatusText code={h.status} /></Pill>
                </div>
                <p className="tnum text-[10px] st-faint">{formatDateTime(h.createdAtUtc, lang)}</p>
                {h.note ? <p className="mt-0.5 whitespace-pre-wrap break-words">{h.note}</p> : null}
              </li>
            ))}
          </ul>
        </Section>
      ) : null}
      {d.approvals.length > 0 ? (
        <Section title={t.cpApprovals} hint={`${d.approvals.length}`}>
          <ul className="flex flex-col gap-1.5">
            {d.approvals.map((a) => (
              <li key={a.approvalId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="font-semibold">v{a.assetVersion} · {t.cpDecision}: <StatusText code={a.decision} /></span>
                  <span className="tnum text-[10px] st-faint">{formatDateTime(a.createdAtUtc, lang)}</span>
                </div>
                <p className="mt-0.5 whitespace-pre-wrap break-words">{a.reason}</p>
              </li>
            ))}
          </ul>
        </Section>
      ) : null}
      {d.revisions.length > 0 ? (
        <Section title={t.cpRevisionRequests} hint={`${d.revisions.length}`}>
          <ul className="flex flex-col gap-1.5">
            {d.revisions.map((r) => (
              <li key={r.requestId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <span className="font-semibold">v{r.assetVersion}{r.tooth ? ` · ${r.tooth}` : ''}</span>
                  <Pill tone={statusTone(r.status)}><StatusText code={r.status} /></Pill>
                </div>
                <p className="mt-0.5 whitespace-pre-wrap break-words">{r.body}</p>
                {r.resolutionNote ? <p className="mt-0.5 st-mute">{r.resolutionNote}</p> : null}
                <p className="tnum text-[10px] st-faint">{formatDateTime(r.createdAtUtc, lang)}</p>
              </li>
            ))}
          </ul>
        </Section>
      ) : null}
      <p className="text-[11px] st-faint">{t.cpDesignNote}</p>
    </div>
  );
}

function ProductionSection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  if (!pres.production) return <Section title={t.cpProduction} hint={t.cpProductionHint}><Empty>{t.cpNoProduction}</Empty></Section>;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.cpProduction} hint={t.cpProductionHint}>
        {pres.production.length === 0 ? <Empty>{t.cpNoProduction}</Empty> : (
          <ul className="flex flex-col gap-2">
            {pres.production.map((task) => (
              <li key={task.taskId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-sm">
                <div className="flex flex-wrap items-start justify-between gap-2">
                  <div className="min-w-0">
                    <p className="font-semibold">{task.title}</p>
                    <p className="tnum text-[11px] st-faint">
                      {task.kind === 'Rework' ? t.kindRework : task.kind === 'Standard' ? t.kindStandard : task.kind} · <StatusText code={task.priority} />{task.dueDate ? ` · ${t.cpDue}: ${formatDateOnly(task.dueDate, lang)}` : ''}
                    </p>
                  </div>
                  <Pill tone={statusTone(task.status)}><StatusText code={task.status} /></Pill>
                </div>
                <p className="tnum mt-1 flex flex-wrap gap-x-3 text-[11px] st-mute">
                  {task.workcellName ? <span>{t.cpWorkcell}: {task.workcellName}</span> : null}
                  {task.equipmentName ? <span>{t.cpEquipment}: {task.equipmentName}</span> : null}
                  {task.startedAtUtc ? <span>{formatDateTime(task.startedAtUtc, lang)}</span> : null}
                </p>
                {task.statusNote ? <p className="mt-1 text-xs">{task.statusNote}</p> : null}
                {task.blockerCodes.length > 0 ? (
                  <ul className="mt-1 flex flex-wrap gap-1">
                    {task.blockerCodes.map((code) => <li key={code}><Pill tone={code.includes('blocked') || code.includes('hold') ? 'err' : 'warn'}>{blockerLabel(t, code)}</Pill></li>)}
                  </ul>
                ) : null}
                {task.operations.length > 0 ? (
                  <ol className="mt-2 flex flex-col gap-1.5 border-t border-[var(--border)] pt-2">
                    {task.operations.map((op) => (
                      <li key={op.operationId} className="flex flex-wrap items-center gap-1.5 text-xs">
                        <span className="font-semibold">{op.type}</span>
                        <Pill tone={statusTone(op.status)}><StatusText code={op.status} /></Pill>
                        {op.equipmentName ? <span className="st-faint">{op.equipmentName}</span> : null}
                        {op.outcome ? <span className="min-w-0 flex-1 truncate st-mute">{op.outcome}</span> : null}
                        <span className="tnum text-[10px] st-faint">
                          {op.startedAtUtc ? formatDateTime(op.startedAtUtc, lang) : '—'}
                          {op.completedAtUtc ? ` → ${formatDateTime(op.completedAtUtc, lang)}` : ''}
                        </span>
                      </li>
                    ))}
                  </ol>
                ) : <p className="mt-1 text-xs st-mute">{t.cpNoOperations}</p>}
              </li>
            ))}
          </ul>
        )}
      </Section>
      <p className="text-[11px] st-faint">{t.cpProductionNote}</p>
    </div>
  );
}

function QualitySection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  if (!pres.quality) return <Section title={t.cpQuality} hint={t.cpQualityHint}><Empty>{t.cpNoQuality}</Empty></Section>;
  return (
    <div className="flex flex-col gap-3">
      <Section title={t.cpQuality} hint={t.cpQualityHint}>
        {pres.quality.inspections.length === 0 ? <p className="text-xs st-mute">{t.cpNoInspections}</p> : (
          <ul className="flex flex-col gap-1.5">
            {pres.quality.inspections.map((i) => (
              <li key={i.inspectionId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
                <div className="flex flex-wrap items-center justify-between gap-1">
                  <Pill tone={i.verdict === 'Fail' ? 'err' : 'ok'}>{i.verdict === 'Pass' ? t.pvPass : t.pvFail}</Pill>
                  <span className="tnum text-[10px] st-faint">{formatDateTime(i.createdAtUtc, lang)}</span>
                </div>
                {i.reason ? <p className="mt-0.5">{i.reason}</p> : null}
              </li>
            ))}
          </ul>
        )}
        {pres.quality.holds.length > 0 ? (
          <div className="mt-2">
            <h4 className="mb-1 text-xs font-semibold">{t.cpHolds}</h4>
            <ul className="flex flex-col gap-1">
              {pres.quality.holds.map((h) => (
                <li key={h.holdId} className="rounded-[var(--r-sm)] border border-[var(--err)] bg-[var(--err-soft)] px-2.5 py-1.5 text-xs text-[var(--err)]">
                  <p className="font-semibold">{t.pvBlockerHoldActive}</p>
                  <p>{h.reason}</p>
                </li>
              ))}
            </ul>
          </div>
        ) : <p className="mt-2 text-xs st-mute">{t.cpNoHolds}</p>}
      </Section>
      <p className="text-[11px] st-faint">{t.cpQualityNote}</p>
    </div>
  );
}

function MaterialsSection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  const rows = pres.materials ?? [];
  return (
    <Section title={t.caseMaterials}>
      {rows.length === 0 ? <Empty>{t.noMovements}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {rows.map((m) => (
            <li key={m.movementId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="flex min-w-0 flex-wrap items-center gap-1.5">
                  <Pill tone="info"><StatusText code={m.type} /></Pill>
                  <span className="truncate font-semibold">{m.itemName}</span>
                  <span className="tnum st-faint" dir="ltr">{m.sku}</span>
                </span>
                <span className="tnum font-semibold">{m.quantity} {m.unit}</span>
              </div>
              <p className="tnum mt-1 flex flex-wrap gap-x-3 st-faint">
                {m.lot ? <span>{t.lot ?? 'Lot'}: {m.lot}</span> : null}
                {m.expiryDate ? <span>{t.expiryDate ?? 'Expiry'}: {formatDateOnly(m.expiryDate, lang)}</span> : null}
                <span>{formatDateTime(m.createdAtUtc, lang)}</span>
              </p>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function DocumentsSection({ pres, documents, lang, onOpen, error }: {
  pres: CasePresentation; documents: PresentationAsset[];
  lang: ReturnType<typeof useLang>['lang'];
  onOpen: (asset: PresentationAsset) => void; error: unknown;
}) {
  const { t } = useLang();
  return (
    <Section title={t.cpDocuments} hint={t.cpDocumentsHint}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {documents.length === 0 ? <Empty>{t.cpNoDocuments}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {documents.map((a) => (
            <li key={a.assetId} className="rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs">
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div className="min-w-0">
                  <p className="truncate font-semibold">{a.fileName}</p>
                  <AssetMeta asset={a} lang={lang} />
                  {a.role ? <p className="mt-0.5 st-faint">{a.role}</p> : null}
                </div>
                {pres.permissions.canDownloadAssets ? (
                  <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={() => void onOpen(a)}>
                    {t.preview}
                  </SecondaryButton>
                ) : null}
              </div>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function TimelineSection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  return (
    <Section title={t.cpTimeline} hint={t.cpTimelineHint}>
      {pres.timeline.length === 0 ? <Empty>{t.cpNoTimeline}</Empty> : (
        <Timeline items={pres.timeline.map((e, i) => ({
          key: `${e.atUtc}-${i}`,
          title: eventLabel(t, lang, e.action),
          meta: <>{e.detail ? `${e.detail} · ` : ''}{formatDateTime(e.atUtc, lang)}</>,
          tone: e.category === 'quality' ? 'warn' : e.category === 'material' ? 'craft' : 'info',
        }))} />
      )}
    </Section>
  );
}

function DiscussionSection({ pres, lang, reply, setReply, send, sending, error }: {
  pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'];
  reply: string; setReply: (value: string) => void;
  send: () => void; sending: boolean; error: unknown;
}) {
  const { t } = useLang();
  const messages = pres.messages ?? [];
  return (
    <Section title={t.cpDiscussion} hint={t.cpDiscussionHint}>
      {error ? <div className="mb-2"><ErrorBox error={error} /></div> : null}
      {messages.length === 0 ? <Empty>{t.cpNoMessages}</Empty> : (
        <ul className="mb-3 flex flex-col gap-2">
          {messages.map((m) => (
            <li key={m.noteId} className={`rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-sm ${m.isMine ? '' : 'border-s-2 border-s-[var(--accent)]'}`}>
              <p className="whitespace-pre-wrap break-words">{m.body}</p>
              <p className="tnum mt-1 text-[11px] st-faint">
                <span className="font-semibold">{m.isMine ? t.cpYou : t.cpLab}</span>
                {' · '}{formatDateTime(m.createdAtUtc, lang)}
              </p>
            </li>
          ))}
        </ul>
      )}
      {pres.permissions.canComment ? (
        <div className="flex flex-col gap-2 sm:flex-row print:hidden">
          <TextInput value={reply} onChange={(e) => setReply(e.target.value)} placeholder={t.cpReplyPlaceholder} maxLength={2000} aria-label={t.cpReplyPlaceholder} className="flex-1" />
          <SecondaryButton type="button" disabled={sending || !reply.trim()} onClick={send}>{t.cpSend}</SecondaryButton>
        </div>
      ) : null}
      <p className="mt-2 text-[11px] st-faint">{t.cpDiscussionNote}</p>
    </Section>
  );
}

function ShipmentsSection({ pres, lang }: { pres: CasePresentation; lang: ReturnType<typeof useLang>['lang'] }) {
  const { t } = useLang();
  return (
    <Section title={t.cpShipments} hint={t.cpShipmentsHint}>
      {pres.shipments.length === 0 ? <Empty>{t.cpNoShipments}</Empty> : (
        <ul className="flex flex-col gap-1.5">
          {pres.shipments.map((s) => (
            <li key={s.shipmentId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-1.5 text-xs">
              <div className="flex flex-wrap items-center justify-between gap-1">
                <span className="tnum font-semibold">{s.number}</span>
                <Pill tone={statusTone(s.status)}><StatusText code={s.status} /></Pill>
              </div>
              <p className="tnum mt-0.5 st-faint">{s.trackingRef ?? '—'} · {formatDateTime(s.createdAtUtc, lang)}</p>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}
