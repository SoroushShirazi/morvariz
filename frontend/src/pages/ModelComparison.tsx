// MP16: Model Comparison & Revision Intelligence workspace.
// Compares exact asset versions in one existing version chain. File identity,
// metadata, structure and a real deterministic sampled nearest-surface pass are
// separate. No registration, no signed distance, no invented difference map.

import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
import * as THREE from 'three';
import { api, apiDownload } from '../api/client';
import { useApi } from '../components/useApi';
import { BackArrow, Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton } from '../components/ui';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { formatNumber, isPlausibleDistance } from '../studio/dimensions';
import { ModelViewport, webglAvailable } from '../studio/ModelViewport';
import type { ViewportHandle, ViewportModel } from '../studio/ModelViewport';
import { parseModelGeometry } from '../studio/modelParser';
import { isParsableModel } from '../studio/formats';
import { Box, RotateCw, TriangleExclamationPoint } from 'lucide-react';
import {
  VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerFrame,
  ViewerTool, ViewerToolGroup, ViewerToolbar,
} from '../studio/ViewerChrome';

interface VersionOption {
  assetId: string; version: number; fileName: string; sizeBytes: number; sha256: string;
  supersedesAssetId?: string | null; createdAtUtc: string; isTarget: boolean;
}
interface HistoryItem {
  comparisonId: string; status: string; compatibility: string;
  referenceVersion: number; targetVersion: number;
  referenceFileName: string; targetFileName: string;
  createdAtUtc: string; exactBinary: boolean; symmetricMax?: number | null; unitLabel?: string | null;
}
interface RevisionContext {
  revisionId: string;
  caseId: string; caseNumber: string; designId: string; revisionNumber: number;
  changeSummary: string; objective: string; constraints: string; handoffNotes: string;
  sourceAssetId?: string | null; sourceAssetVersion?: number | null;
  createdAtUtc: string;
  reviewSessionId?: string | null; reviewStatus?: string | null; reviewTitle?: string | null;
}
interface MeasurementContext {
  measurementId: string; caseId: string; name: string; type: string; method: string;
  resultValue: number; unitLabel: string; sourceSha256?: string | null;
  assetVersion?: number | null; createdAtUtc: string; continuity: string;
}
interface Workspace {
  targetAssetId: string; targetVersion: number; targetFileName: string;
  targetContentType: string; targetSizeBytes: number; targetSha256: string;
  versions: VersionOption[]; defaultReferenceAssetId?: string | null;
  history: HistoryItem[]; revisions: RevisionContext[]; measurements: MeasurementContext[];
  canRun: boolean;
}
interface FileView {
  referenceSha256: string; targetSha256: string; sameBinary: boolean;
  referenceSizeBytes: number; targetSizeBytes: number; sameSize: boolean;
  referenceContentType: string; targetContentType: string;
  referenceExtension: string; targetExtension: string;
  referenceDetectedFormat: string; targetDetectedFormat: string; sameDetectedFormat: boolean;
}
interface MetadataChange { key: string; reference?: string | null; target?: string | null; status: string }
interface MetadataView { changes: MetadataChange[]; unchangedCount: number }
interface StructureRow { code: string; referenceValue?: string | null; targetValue?: string | null; changed: boolean }
interface StructureView { rows: StructureRow[]; topologyChanged: boolean }
interface Metric { mean: number; rms: number; max: number; sampleCount: number; definition: string }
interface HeatPoint { x: number; y: number; z: number; distance: number }
interface GeometryView {
  available: boolean; method: string; exactBinary: boolean; unitLabel: string;
  coordinateSpace: string; alignment: string;
  sourceToTarget?: Metric | null; targetToSource?: Metric | null;
  symmetricMean?: number | null; symmetricRms?: number | null; symmetricMax?: number | null;
  heatmapMax?: number | null; heatmapSampleCount: number; heatmapTotalVertices: number;
  heatmap: HeatPoint[]; unavailableReason?: string | null; notes: string[];
}
interface Finding { code: string; category: string; severity: string; title: string; detail: string }
interface ComparisonDetails {
  comparisonId: string; status: string; compatibility: string;
  algorithmVersion: string; configurationHash: string; configurationJson: string;
  referenceAssetId: string; referenceVersion: number; referenceFileName: string; referenceSha256: string;
  targetAssetId: string; targetVersion: number; targetFileName: string; targetSha256: string;
  file?: FileView | null; metadata?: MetadataView | null; structure?: StructureView | null;
  geometry?: GeometryView | null; findings: Finding[];
  errorCode?: string | null; errorMessage?: string | null;
  createdByMembershipId: string; createdAtUtc: string; completedAtUtc?: string | null;
}

function fmt(n: number | null | undefined, digits = 3): string {
  // Fixed-point only: comparison distances once rendered as `2.724e+23`.
  return formatNumber(n, digits);
}

function heatColor(ratio: number): THREE.Color {
  const t = Math.max(0, Math.min(1, ratio));
  return new THREE.Color().setHSL(0.62 - 0.5 * t, 0.9, 0.52);
}

function useAssetGeometry(assetId: string | null, fileName: string | null, enabled: boolean) {
  const [geometry, setGeometry] = useState<THREE.BufferGeometry | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const ref = useRef<THREE.BufferGeometry | null>(null);
  const parsable = fileName ? isParsableModel(fileName) : false;
  useEffect(() => {
    setGeometry(null);
    setError(null);
    if (!enabled || !assetId || !fileName || !parsable) return;
    let cancelled = false;
    setLoading(true);
    apiDownload(`/files/${assetId}/content`)
      .then((blob) => blob.arrayBuffer())
      .then((buffer) => parseModelGeometry(fileName, buffer))
      .then((next) => {
        if (cancelled) { next.dispose(); return; }
        ref.current?.dispose();
        ref.current = next;
        setGeometry(next);
      })
      .catch((err: unknown) => { if (!cancelled) setError(err); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [assetId, fileName, enabled, parsable, attempt]);
  useEffect(() => () => { ref.current?.dispose(); ref.current = null; }, []);
  return { geometry, error, loading, parsable, retry: () => { setError(null); setAttempt((a) => a + 1); } };
}

function ComparisonViewport({
  assetId, fileName, label, sublabel, geometry, geometryError, loading, canDownload,
  heatmap, heatmapOn, onCameraChange, onHandle, onRetry,
}: {
  assetId: string; fileName: string; label: string; sublabel: string;
  geometry: THREE.BufferGeometry | null; geometryError: unknown; loading: boolean;
  canDownload: boolean; heatmap: HeatPoint[] | null; heatmapOn: boolean;
  onCameraChange: (state: { position: { x: number; y: number; z: number }; target: { x: number; y: number; z: number } }) => void;
  onHandle: (handle: ViewportHandle | null) => void;
  onRetry?: () => void;
}) {
  const { t } = useLang();
  const webgl = useMemo(() => webglAvailable(), []);
  const viewportRef = useRef<ViewportHandle | null>(null);
  const [heatGeometry, setHeatGeometry] = useState<THREE.BufferGeometry | null>(null);
  useEffect(() => {
    if (!geometry) return;
    // Source geometry is compared in stored coordinates and can sit far from the
    // origin; frame the real bounds once the viewport has the model.
    const timer = window.setTimeout(() => viewportRef.current?.fit(), 120);
    return () => window.clearTimeout(timer);
  }, [geometry]);
  useEffect(() => {
    if (!heatmap || heatmap.length === 0) { setHeatGeometry(null); return; }
    const max = Math.max(...heatmap.map((p) => p.distance), 1e-12);
    const positions = new Float32Array(heatmap.length * 3);
    const colors = new Float32Array(heatmap.length * 3);
    heatmap.forEach((p, i) => {
      positions[i * 3] = p.x; positions[i * 3 + 1] = p.y; positions[i * 3 + 2] = p.z;
      const c = heatColor(p.distance / max);
      colors[i * 3] = c.r; colors[i * 3 + 1] = c.g; colors[i * 3 + 2] = c.b;
    });
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
    g.setAttribute('color', new THREE.BufferAttribute(colors, 3));
    g.computeBoundingSphere();
    setHeatGeometry(g);
    return () => g.dispose();
  }, [heatmap]);

  const models = useMemo<ViewportModel[] | null>(() => {
    if (!geometry) return null;
    const list: ViewportModel[] = [{
      id: 'mesh', geometry, visible: true, color: 0xd8dee6, opacity: 1,
      renderMode: 'solid', position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
    }];
    if (heatGeometry && heatmapOn) {
      list.push({
        id: 'heatmap', geometry: heatGeometry, visible: true, color: 0xffffff, opacity: 1,
        renderMode: 'points', position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
      });
    }
    return list;
  }, [geometry, heatGeometry, heatmapOn]);

  return (
    <div className="flex min-w-0 flex-col gap-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <p className="eyebrow">{label}</p>
          <p className="truncate text-sm font-semibold">{fileName}</p>
        </div>
        <Pill tone="mute" >{sublabel}</Pill>
      </div>
      <ViewerFrame
        label={fileName}
        toolbar={
          <ViewerToolbar label={`${label} · ${t.toolbarCamera}`}>
            <ViewerToolGroup>
              <ViewerTool icon={VIEWER_ICONS.fit} label={t.dwFit} onClick={() => viewportRef.current?.fit()} />
              <ViewerTool icon={VIEWER_ICONS.front} label={t.dwFront} onClick={() => viewportRef.current?.setPreset('front')} />
              <ViewerTool icon={VIEWER_ICONS.top} label={t.dwTop} onClick={() => viewportRef.current?.setPreset('top')} />
              <ViewerTool icon={VIEWER_ICONS.side} label={t.dwSide} onClick={() => viewportRef.current?.setPreset('side')} />
              <ViewerTool icon={VIEWER_ICONS.iso} label={t.dwIso} onClick={() => viewportRef.current?.setPreset('iso')} />
            </ViewerToolGroup>
          </ViewerToolbar>
        }
        footer={
          <>
            <span className="font-mono tabular-nums" dir="ltr" title={assetId}>{assetId ? `${assetId.slice(0, 8)}…` : '—'}</span>
            {heatmapOn && heatmap && heatmap.length > 0 ? <span className="ms-auto">{t.mcHeatmap}</span> : null}
          </>
        }
      >
        <div className="relative h-[36dvh] min-h-[260px] sm:h-[46dvh] sm:min-h-[360px]">
          {!webgl ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwViewerUnavailable} body={t.dwViewerIndependent} detail="WebGL" />
          ) : !canDownload ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwNoDownloadPermission} body={t.dwViewerIndependent} detail="assets.download" />
          ) : !isParsableModel(fileName) ? (
            <ViewerEmpty icon={Box} title={t.dwUnsupportedAsset} body={t.dwSelectAsset} detail={fileName} />
          ) : geometryError ? (
            <ViewerEmpty
              icon={TriangleExclamationPoint}
              tone="err"
              title={t.dwLoadFailed}
              body={fileName}
              detail={geometryError instanceof Error ? geometryError.message : undefined}
              actions={onRetry ? <ViewerAction primary icon={RotateCw} label={t.retry} onClick={onRetry} /> : null}
            />
          ) : loading || !geometry ? (
            <div role="status" className="flex h-full items-center justify-center gap-2 text-sm text-white/60">
              <span aria-hidden className="h-2 w-2 animate-pulse rounded-full bg-[var(--accent)]" />
              {t.loading}
            </div>
          ) : (
            <ModelViewport
              geometry={null}
              models={models}
              statsModelId="mesh"
              overlayModelId="mesh"
              viewportLabel={fileName}
              onHandle={(handle) => { viewportRef.current = handle; onHandle(handle); }}
              onCameraChange={onCameraChange}
              gridVisible
              lighting="neutral"
            />
          )}
        </div>
      </ViewerFrame>
    </div>
  );
}

export function ModelComparisonPage() {
  const { t, lang } = useLang();
  const { orgId, assetId } = useParams();
  const workspace = useApi<Workspace>(assetId ? `/assets/${assetId}/mesh-comparisons` : null);
  const data = workspace.data;
  const [referenceId, setReferenceId] = useState('');
  const [result, setResult] = useState<ComparisonDetails | null>(null);
  const [detailsError, setDetailsError] = useState<unknown>(null);
  const [runError, setRunError] = useState<unknown>(null);
  const [running, setRunning] = useState(false);
  const [tab, setTab] = useState<'overview' | 'geometry' | 'structure' | 'metadata' | 'revisions' | 'history'>('overview');
  const [syncCameras, setSyncCameras] = useState(true);
  const [heatmapOn, setHeatmapOn] = useState(true);
  const [revisionA, setRevisionA] = useState('');
  const [revisionB, setRevisionB] = useState('');
  const targetHandle = useRef<ViewportHandle | null>(null);
  const referenceHandle = useRef<ViewportHandle | null>(null);
  const syncing = useRef(false);

  const fill = (template: string, values: Record<string, string>) =>
    Object.entries(values).reduce((acc, [key, value]) => acc.split(`{${key}}`).join(value), template);
  const statusLabel = (status: string) =>
    status === 'Completed' ? t.mcStatusCompleted
      : status === 'CompletedWithLimitations' ? t.mcStatusCompletedWithLimitations
        : status === 'Incompatible' ? t.mcStatusIncompatible
          : status === 'Failed' ? t.mcStatusFailed : status;
  const compatibilityLabel = (compatibility?: string | null) =>
    compatibility === 'same-binary' ? t.mcCompatSameBinary
      : compatibility === 'direct-raw-coordinates' ? t.mcCompatDirectRaw
        : compatibility === 'direct-declared-units' ? t.mcCompatDirectDeclared
          : compatibility === 'unit-mismatch' ? t.mcCompatUnitMismatch
            : compatibility === 'unsupported' ? t.mcCompatUnsupported
              : compatibility === 'failed' ? t.mcCompatFailed : compatibility ?? '';
  const metaStatusLabel = (status: string) =>
    status === 'added' ? t.mcMetaAdded
      : status === 'removed' ? t.mcMetaRemoved
        : status === 'changed' ? t.mcMetaChanged : status;
  const measurementTypeLabel = (type: string) =>
    type === 'distance' ? t.mcTypeDistance
      : type === 'angle' ? t.mcTypeAngle
        : type === 'bounds' ? t.mcTypeBounds
          : type === 'surface-distance' ? t.mcTypeSurfaceDistance : t.mcTypeOther;
  const severityLabel = (severity: string) =>
    severity === 'warning' ? t.mcSeverityWarning : t.mcSeverityInfo;
  const reviewStatusLabel = (status?: string | null) =>
    status === 'Open' ? t.mcReviewOpen
      : status === 'Closed' ? t.mcReviewClosed
        : status === 'Archived' ? t.mcReviewArchived : status ?? '';
  const revisionOptionLabel = (revision: RevisionContext) =>
    `${revision.caseNumber} · ${t.mcRevision} ${revision.revisionNumber}`;
  const methodLabel = (method?: string | null) =>
    method === 'sampled-nearest-surface-unsigned' || method === 'sampled-nearest-surface'
      ? t.mcMethodSampledNearestSurface : method ?? t.mcUnavailable;
  const unitLabelText = (label?: string | null) =>
    label === 'coordinate units' ? t.pmRawUnits : label ?? '';
  const coordinateSpaceLabel = (space?: string | null) =>
    space === 'mesh-local' ? t.pmMeshLocal : space ?? '';
  const alignmentLabel = (alignment?: string | null) =>
    alignment === 'none' ? t.mcAlignmentNone : alignment ?? '';
  const geometryReason = (reason?: string | null) => {
    if (!reason) return t.mcUnavailable;
    if (reason.startsWith('The two versions use different unit contexts')) return t.mcReasonUnitMismatch;
    if (reason.startsWith('One or both files are not supported')) return t.mcReasonUnsupported;
    if (reason.startsWith('One or both meshes have no triangles')) return t.mcReasonNoTriangles;
    if (reason.includes('Degenerate or numerically invalid')) return t.mcReasonInvalidGeometry;
    return reason;
  };
  const errorMessageLabel = (code?: string | null, message?: string | null) =>
    code === 'unsupported-format' ? t.mcErrorUnsupportedFormat : message ?? '';
  const findingView = (finding: Finding): { title: string; detail: string } => {
    switch (finding.code) {
      case 'file.binary-identical':
        return { title: t.mcFindBinaryIdenticalTitle, detail: t.mcFindBinaryIdenticalDetail };
      case 'file.binary-changed':
        return { title: t.mcFindBinaryChangedTitle, detail: t.mcFindBinaryChangedDetail };
      case 'file.format-changed':
        return {
          title: t.mcFindFormatChangedTitle,
          detail: fill(t.mcFindFormatChangedDetail, {
            from: result?.file?.referenceDetectedFormat ?? '—',
            to: result?.file?.targetDetectedFormat ?? '—',
          }),
        };
      case 'structure.topology-changed':
        return { title: t.mcFindTopologyChangedTitle, detail: t.mcFindTopologyChangedDetail };
      case 'compatibility.unit-mismatch':
        return { title: t.mcFindUnitMismatchTitle, detail: t.mcFindUnitMismatchDetail };
      case 'compatibility.no-registration':
        return { title: t.mcFindNoRegistrationTitle, detail: t.mcFindNoRegistrationDetail };
      case 'geometry.sampled-nearest-surface':
        return {
          title: t.mcFindGeometrySampledTitle,
          detail: fill(t.mcFindGeometrySampledDetail, {
            max: isPlausibleDistance(result?.geometry?.symmetricMax)
              ? fmt(result?.geometry?.symmetricMax)
              : t.mcNotComparable,
            unit: unitLabelText(result?.geometry?.unitLabel),
          }),
        };
      case 'geometry.unavailable':
        return { title: t.mcFindGeometryUnavailableTitle, detail: t.mcFindGeometryUnavailableDetail };
      case 'file.unsupported-format':
        return {
          title: t.mcFindUnsupportedFormatTitle,
          detail: fill(t.mcFindUnsupportedFormatDetail, {
            reference: result?.file?.referenceDetectedFormat ?? '—',
            target: result?.file?.targetDetectedFormat ?? '—',
          }),
        };
      default:
        return { title: finding.title, detail: finding.detail };
    }
  };

  useEffect(() => {
    if (!data) return;
    setReferenceId((current) => current || data.defaultReferenceAssetId || '');
  }, [data]);

  useEffect(() => {
    if (!data || data.revisions.length === 0) return;
    const firstDesign = data.revisions[0].designId;
    const sameDesign = data.revisions
      .filter((revision) => revision.designId === firstDesign)
      .sort((a, b) => a.revisionNumber - b.revisionNumber || a.createdAtUtc.localeCompare(b.createdAtUtc));
    setRevisionA((current) => current || sameDesign[Math.max(0, sameDesign.length - 2)]?.revisionId || '');
    setRevisionB((current) => current || sameDesign[sameDesign.length - 1]?.revisionId || '');
  }, [data]);

  const selectedReference = data?.versions.find((v) => v.assetId === referenceId) ?? null;
  const viewTargetId = result?.targetAssetId ?? data?.targetAssetId ?? null;
  const viewTargetName = result?.targetFileName ?? data?.targetFileName ?? '';
  const viewTargetVersion = result?.targetVersion ?? data?.targetVersion ?? 0;
  const viewReferenceId = result?.referenceAssetId ?? (referenceId || null);
  const viewReferenceName = result?.referenceFileName ?? selectedReference?.fileName ?? '';
  const viewReferenceVersion = result?.referenceVersion ?? selectedReference?.version ?? 0;

  const targetGeometry = useAssetGeometry(viewTargetId, viewTargetName, Boolean(data));
  const referenceGeometry = useAssetGeometry(
    result?.referenceAssetId ?? (referenceId || null),
    result?.referenceFileName ?? selectedReference?.fileName ?? null,
    Boolean(data && (result || selectedReference)),
  );

  function syncFromTarget(state: { position: { x: number; y: number; z: number }; target: { x: number; y: number; z: number } }) {
    if (!syncCameras || syncing.current) return;
    syncing.current = true;
    referenceHandle.current?.setCameraState(state.position, state.target);
    syncing.current = false;
  }
  function syncFromReference(state: { position: { x: number; y: number; z: number }; target: { x: number; y: number; z: number } }) {
    if (!syncCameras || syncing.current) return;
    syncing.current = true;
    targetHandle.current?.setCameraState(state.position, state.target);
    syncing.current = false;
  }

  async function run() {
    if (!assetId || !referenceId) return;
    setRunning(true);
    setRunError(null);
    try {
      const created = await api<ComparisonDetails>(`/assets/${assetId}/mesh-comparisons`, {
        method: 'POST',
        body: JSON.stringify({ referenceAssetId: referenceId }),
      });
      setResult(created);
      setTab('overview');
      workspace.refresh();
    } catch (err) {
      setRunError(err);
    } finally {
      setRunning(false);
    }
  }

  async function openComparison(id: string) {
    if (!assetId) return;
    setDetailsError(null);
    try {
      const details = await api<ComparisonDetails>(`/assets/${assetId}/mesh-comparisons/${id}`);
      setResult(details);
      setReferenceId(details.referenceAssetId);
      setTab('overview');
    } catch (err) {
      setDetailsError(err);
    }
  }

  if (workspace.loading && !data) return <Page title={t.mcTitle}><Skeleton lines={8} /></Page>;
  if (workspace.error && !data) return <Page title={t.mcTitle}><ErrorBox error={workspace.error} onRetry={workspace.refresh} /></Page>;
  if (!data) return <Page title={t.mcTitle}><Empty /></Page>;

  const revA = data.revisions.find((revision) => revision.revisionId === revisionA) ?? null;
  const revB = data.revisions.find((revision) => revision.revisionId === revisionB) ?? null;
  const sameRevisionDesign = Boolean(revA && revB && revA.designId === revB.designId);
  const canDiffRevisions = Boolean(revA && revB && revA.revisionId !== revB.revisionId && sameRevisionDesign);
  const revisionDiffFields = revA && revB ? [
    { key: 'objective', label: t.mcRevObjective, a: revA.objective, b: revB.objective },
    { key: 'constraints', label: t.mcRevConstraints, a: revA.constraints, b: revB.constraints },
    { key: 'handoffNotes', label: t.mcRevHandoff, a: revA.handoffNotes, b: revB.handoffNotes },
    { key: 'sourceVersion', label: t.mcSourceVersion, a: revA.sourceAssetVersion?.toString() ?? '', b: revB.sourceAssetVersion?.toString() ?? '' },
    { key: 'changeSummary', label: t.mcRevChangeSummary, a: revA.changeSummary, b: revB.changeSummary },
  ] : [];
  const revisionFieldStatus = (a: string, b: string) =>
    a === b ? t.mcUnchanged : a === '' ? t.mcMetaAdded : b === '' ? t.mcMetaRemoved : t.mcMetaChanged;

  const geometry = result?.geometry ?? null;
  const heatmap = geometry?.available ? geometry.heatmap : null;
  const heatmapMax = geometry?.heatmapMax ?? 0;
  // A sampled nearest-surface distance cannot exceed the loaded mesh reality by
  // twenty orders of magnitude; when it does, the pass is invalid and the UI
  // says so instead of printing an impossible number.
  const distancesComparable = geometry?.available
    ? isPlausibleDistance(geometry.symmetricMax)
      && isPlausibleDistance(geometry.symmetricMean)
      && isPlausibleDistance(geometry.symmetricRms)
      && isPlausibleDistance(geometry.sourceToTarget?.max)
      && isPlausibleDistance(geometry.targetToSource?.max)
    : true;
  const distanceText = (value: number | null | undefined, digits = 3) =>
    isPlausibleDistance(value) ? fmt(value, digits) : t.mcNotComparable;
  const metricLabels: Record<string, string> = {
    vertices: t.mcMetricVertices,
    triangles: t.mcMetricTriangles,
    edges: t.mcMetricEdges,
    components: t.mcMetricComponents,
    boundaryEdges: t.mcMetricBoundaryEdges,
    nonManifoldEdges: t.mcMetricNonManifoldEdges,
    duplicateVertices: t.mcMetricDuplicateVertices,
    duplicateFaces: t.mcMetricDuplicateFaces,
    degenerateTriangles: t.mcMetricDegenerateTriangles,
    windingInconsistentEdges: t.mcMetricWindingInconsistentEdges,
    objects: t.mcMetricObjects,
    sizeX: t.mcMetricSizeX,
    sizeY: t.mcMetricSizeY,
    sizeZ: t.mcMetricSizeZ,
    surfaceAreaRaw: t.mcMetricSurfaceAreaRaw,
  };

  return (
    <Page
      title={t.mcTitle}
      eyebrow={(
        <Link to={`/org/${orgId}/assets`} className="inline-flex items-center gap-1 hover:underline">
          <BackArrow /> {t.mcBackToAssets}
        </Link>
      )}
      description={t.mcSubtitle}
      actions={(
        <div className="flex flex-wrap items-center gap-2">
          {result ? <Pill tone={result.status === 'Completed' ? 'ok' : result.status === 'Incompatible' ? 'warn' : 'warn'}>{statusLabel(result.status)}</Pill> : null}
          {result?.file?.sameBinary ? <Pill tone="info">{t.mcByteIdentical}</Pill> : null}
          <Button disabled={running || !referenceId || referenceId === viewTargetId || !data.canRun} onClick={() => void run()}>
            {running ? t.mcRunning : t.mcRun}
          </Button>
        </div>
      )}
    >
      <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_20rem]">
        <div className="min-w-0">
          <Section title={t.mcSetup} hint={t.mcSetupHint}>
            <div className="grid gap-2 sm:grid-cols-2">
              <Field label={t.mcReferenceVersion}>
                <Select value={referenceId} onChange={(e) => { setReferenceId(e.target.value); setResult(null); setRunError(null); }}>
                  <option value="">{t.mcChooseVersion}</option>
                  {data.versions.filter((v) => v.assetId !== viewTargetId).map((v) => (
                    <option key={v.assetId} value={v.assetId}>
                      v{v.version} · {v.fileName} · {v.sha256.slice(0, 8)}…
                    </option>
                  ))}
                </Select>
              </Field>
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                <p className="st-faint">{t.mcTargetVersion}</p>
                <p className="mt-0.5 font-semibold">v{viewTargetVersion} · {viewTargetName}</p>
                <p className="tnum mt-0.5 break-all st-faint" dir="ltr" title={viewTargetId ?? undefined}>{viewTargetId ? `${viewTargetId.slice(0, 8)}…` : '—'}</p>
              </div>
            </div>
            <div className="mt-2 flex flex-wrap items-center gap-2">
              <SecondaryButton onClick={() => { targetHandle.current?.fit(); referenceHandle.current?.fit(); }}>{t.mcFitBoth}</SecondaryButton>
              <label className="flex items-center gap-2 text-xs st-mute">
                <input type="checkbox" checked={syncCameras} onChange={(e) => setSyncCameras(e.target.checked)} />
                {t.mcSyncCameras}
              </label>
              {geometry?.available && heatmap?.length ? (
                <label className="flex items-center gap-2 text-xs st-mute">
                  <input type="checkbox" checked={heatmapOn} onChange={(e) => setHeatmapOn(e.target.checked)} />
                  {t.mcDifferencePoints}
                </label>
              ) : null}
            </div>
            {runError ? <div className="mt-2"><ErrorBox error={runError} /></div> : null}
          </Section>

          <div className="mt-3 grid gap-3 lg:grid-cols-2">
            <ComparisonViewport
              assetId={viewReferenceId ?? ''}
              fileName={viewReferenceName || t.mcChooseVersion}
              label={t.mcReference}
              sublabel={viewReferenceVersion ? `v${viewReferenceVersion}` : '—'}
              geometry={referenceGeometry.geometry}
              geometryError={referenceGeometry.error}
              loading={referenceGeometry.loading}
              canDownload
              heatmap={null}
              heatmapOn={false}
              onCameraChange={syncFromReference}
              onHandle={(handle) => { referenceHandle.current = handle; }}
              onRetry={referenceGeometry.retry}
            />
            <ComparisonViewport
              assetId={viewTargetId ?? ''}
              fileName={viewTargetName}
              label={t.mcTarget}
              sublabel={`v${viewTargetVersion}`}
              geometry={targetGeometry.geometry}
              geometryError={targetGeometry.error}
              loading={targetGeometry.loading}
              canDownload
              heatmap={heatmap}
              heatmapOn={heatmapOn}
              onCameraChange={syncFromTarget}
              onHandle={(handle) => { targetHandle.current = handle; }}
              onRetry={targetGeometry.retry}
            />
          </div>

          {geometry?.available && heatmap?.length && tab !== 'geometry' ? (
            <div className="mt-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface)] p-2.5">
              <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                <span className="font-semibold">{t.mcHeatmap}</span>
                <span className="tnum" dir="ltr">0 … {distanceText(heatmapMax)} {unitLabelText(geometry.unitLabel)}</span>
              </div>
              <div className="mt-1.5 h-2 w-full rounded-full" style={{ background: 'linear-gradient(90deg,#2563eb,#22d3ee,#facc15)' }} aria-hidden />
              <p className="mt-1 text-[0.65rem] st-faint">{t.mcHeatmapHint}</p>
            </div>
          ) : null}

          <div
            role="tablist"
            aria-label={t.mcTitle}
            onKeyDown={(e) => {
              const order = ['overview', 'geometry', 'structure', 'metadata', 'revisions', 'history'] as const;
              const at = order.indexOf(tab);
              const rtl = typeof document !== 'undefined' && document.dir === 'rtl';
              let next: number | null = null;
              if (e.key === 'ArrowRight') next = (at + (rtl ? order.length - 1 : 1)) % order.length;
              else if (e.key === 'ArrowLeft') next = (at + (rtl ? 1 : order.length - 1)) % order.length;
              else if (e.key === 'Home') next = 0;
              else if (e.key === 'End') next = order.length - 1;
              if (next === null) return;
              e.preventDefault();
              setTab(order[next]);
              e.currentTarget.querySelectorAll<HTMLElement>('[role="tab"]')[next]?.focus();
            }}
            className="mt-3 flex flex-wrap gap-1.5">
            {(['overview', 'geometry', 'structure', 'metadata', 'revisions', 'history'] as const).map((value) => (
              <button key={value} type="button" role="tab" aria-selected={tab === value} onClick={() => setTab(value)}
                className={`min-h-[44px] rounded-[var(--r-sm)] border px-3 py-1.5 text-xs font-semibold ${tab === value ? 'border-[var(--accent)] bg-[var(--accent-soft)] text-[var(--accent-ink)]' : 'border-[var(--border)] hover:bg-[var(--bg)]'}`}>
                {value === 'overview' ? t.mcOverview : value === 'geometry' ? t.mcGeometryTab : value === 'structure' ? t.mcStructure : value === 'metadata' ? t.mcMetadata : value === 'revisions' ? t.mcRevisions : t.mcHistory}
              </button>
            ))}
          </div>

          {detailsError ? <div className="mt-2"><ErrorBox error={detailsError} /></div> : null}

          {!result && tab !== 'history' && tab !== 'revisions' ? (
            <Section title={t.mcNoResult} hint={t.mcNoResultHint}>
              <p className="text-sm st-mute">{t.mcNoResultBody}</p>
            </Section>
          ) : tab === 'overview' ? (
            <div className="mt-3 flex flex-col gap-3">
              <Section title={t.mcComparison} hint={`${t.mcMethod}: ${methodLabel(result!.geometry?.method)}`}>
                <dl className="grid grid-cols-2 gap-x-3 gap-y-1.5 text-xs sm:grid-cols-4">
                  <div><dt className="st-faint">{t.mcStatus}</dt><dd className="font-semibold">{statusLabel(result!.status)}</dd></div>
                  <div><dt className="st-faint">{t.mcCompatibility}</dt><dd>{compatibilityLabel(result!.compatibility)}</dd></div>
                  <div><dt className="st-faint">{t.mcReference}</dt><dd>v{result!.referenceVersion}</dd></div>
                  <div><dt className="st-faint">{t.mcTarget}</dt><dd>v{result!.targetVersion}</dd></div>
                  <div><dt className="st-faint">{t.mcAlgorithm}</dt><dd className="tnum" dir="ltr">{result!.algorithmVersion}</dd></div>
                  <div><dt className="st-faint">{t.mcCreated}</dt><dd>{formatDateTime(result!.createdAtUtc, lang)}</dd></div>
                  <div className="col-span-2"><dt className="st-faint">SHA-256</dt><dd className="tnum break-all" dir="ltr">{result!.referenceSha256.slice(0, 16)}… → {result!.targetSha256.slice(0, 16)}…</dd></div>
                </dl>
                {result!.errorMessage ? <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--warn-soft)] p-2 text-xs text-[var(--warn)]">{errorMessageLabel(result!.errorCode, result!.errorMessage)}</p> : null}
              </Section>

              <Section title={t.mcFileIdentity} hint={t.mcFileIdentityHint}>
                {result!.file ? (
                  <div className="grid gap-2 text-xs sm:grid-cols-2">
                    <p><span className="st-faint">{t.mcBinary}</span> <strong>{result!.file.sameBinary ? t.mcSame : t.mcDifferent}</strong></p>
                    <p><span className="st-faint">{t.mcSize}</span> <span className="tnum" dir="ltr">{result!.file.referenceSizeBytes} → {result!.file.targetSizeBytes}</span></p>
                    <p><span className="st-faint">{t.mcFormat}</span> {result!.file.referenceDetectedFormat} → {result!.file.targetDetectedFormat}</p>
                    <p><span className="st-faint">{t.mcExtension}</span> {result!.file.referenceExtension} → {result!.file.targetExtension}</p>
                  </div>
                ) : <p className="text-xs st-mute">{t.mcUnavailable}</p>}
              </Section>

              <Section title={t.mcFindings} hint={t.mcFindingsHint}>
                {result!.findings.length === 0 ? <p className="text-xs st-mute">{t.mcNoFindings}</p> : (
                  <ul className="flex flex-col gap-1.5">
                    {result!.findings.map((f) => {
                      const view = findingView(f);
                      return (
                        <li key={f.code} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                          <div className="flex flex-wrap items-center gap-2"><strong>{view.title}</strong><Pill tone={f.severity === 'warning' ? 'warn' : 'info'}>{severityLabel(f.severity)}</Pill><span className="tnum st-faint">{f.code}</span></div>
                          <p className="mt-0.5 st-mute">{view.detail}</p>
                          {lang !== 'en' ? <p className="mt-0.5 text-[0.65rem] st-faint" dir="ltr">{f.detail}</p> : null}
                        </li>
                      );
                    })}
                  </ul>
                )}
              </Section>
            </div>
          ) : tab === 'geometry' ? (
            <div className="mt-3 flex flex-col gap-3">
              {!geometry ? <Section title={t.mcGeometryTab} hint={t.mcGeometryTabHint}><p className="text-xs st-mute">{t.mcUnavailable}</p></Section> :
                !geometry.available ? <Section title={t.mcGeometryTab} hint={t.mcGeometryTabHint}><p className="rounded-[var(--r-sm)] bg-[var(--warn-soft)] p-2 text-xs text-[var(--warn)]">{geometryReason(geometry.unavailableReason)}</p></Section> :
                <>
                  <Section title={t.mcGeometryMetrics} hint={`${unitLabelText(geometry.unitLabel)} · ${coordinateSpaceLabel(geometry.coordinateSpace)} · ${t.mcAlignment}: ${alignmentLabel(geometry.alignment)}`}>
                    {!distancesComparable ? (
                      <p role="status" className="mb-2 rounded-[var(--r-sm)] bg-[var(--warn-soft)] p-2 text-xs text-[var(--warn)]">
                        <strong>{t.mcNotComparable}.</strong> {t.mcNotComparableHint}
                      </p>
                    ) : null}
                    <div className="grid gap-2 sm:grid-cols-3">
                      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5"><p className="st-faint text-xs">{t.mcSymmetricMax}</p><p className="tnum mt-0.5 text-lg font-semibold" dir="ltr">{distanceText(geometry.symmetricMax)}</p><p className="text-[0.65rem] st-faint">{unitLabelText(geometry.unitLabel)}</p></div>
                      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5"><p className="st-faint text-xs">{t.mcSymmetricMean}</p><p className="tnum mt-0.5 text-lg font-semibold" dir="ltr">{distanceText(geometry.symmetricMean)}</p><p className="text-[0.65rem] st-faint">{unitLabelText(geometry.unitLabel)}</p></div>
                      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5"><p className="st-faint text-xs">{t.mcSymmetricRms}</p><p className="tnum mt-0.5 text-lg font-semibold" dir="ltr">{distanceText(geometry.symmetricRms)}</p><p className="text-[0.65rem] st-faint">{unitLabelText(geometry.unitLabel)}</p></div>
                    </div>
                    <div className="mt-2 grid gap-2 text-xs sm:grid-cols-2">
                      <p><span className="st-faint">{t.mcReferenceToTarget}</span> <span className="tnum" dir="ltr">{distanceText(geometry.sourceToTarget?.mean)} / {distanceText(geometry.sourceToTarget?.max)}</span></p>
                      <p><span className="st-faint">{t.mcTargetToReference}</span> <span className="tnum" dir="ltr">{distanceText(geometry.targetToSource?.mean)} / {distanceText(geometry.targetToSource?.max)}</span></p>
                      <p><span className="st-faint">{t.mcSamples}</span> <span className="tnum" dir="ltr">{geometry.sourceToTarget?.sampleCount} / {geometry.targetToSource?.sampleCount}</span></p>
                      <p><span className="st-faint">{t.mcHeatmapSamples}</span> <span className="tnum" dir="ltr">{geometry.heatmapSampleCount} / {geometry.heatmapTotalVertices}</span></p>
                    </div>
                    <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--surface-tint)] p-2 text-xs st-mute">{t.mcGeometryNotice}</p>
                    {lang === 'en' ? (
                      <ul className="mt-2 flex flex-col gap-0.5 text-[0.68rem] st-faint">
                        {geometry.notes.map((n) => <li key={n}>· {n}</li>)}
                      </ul>
                    ) : null}
                  </Section>
                  <Section title={t.mcHeatmap} hint={t.mcHeatmapHint}>
                    <div className="grid grid-cols-[1fr_auto] gap-2 text-xs">
                      <div className="h-3 rounded-full" style={{ background: 'linear-gradient(90deg,#2563eb,#22d3ee,#facc15)' }} aria-hidden />
                      <span className="tnum" dir="ltr">0 … {distanceText(heatmapMax)} {unitLabelText(geometry.unitLabel)}</span>
                    </div>
                    <p className="mt-1.5 text-[0.68rem] st-faint">{t.mcHeatmapLegend}</p>
                  </Section>
                </>}
            </div>
          ) : tab === 'structure' ? (
            <div className="mt-3">
              {!result!.structure ? <Section title={t.mcStructure}><p className="text-xs st-mute">{t.mcUnavailable}</p></Section> : (
                <Section title={t.mcStructure} hint={result!.structure.topologyChanged ? t.mcTopologyChanged : t.mcTopologySame}>
                  <div className="overflow-x-auto">
                    <table className="w-full min-w-[28rem] text-xs">
                      <thead><tr className="border-b border-[var(--border)] text-start"><th className="p-1.5 text-start">{t.mcMetric}</th><th className="p-1.5 text-start">{t.mcReference}</th><th className="p-1.5 text-start">{t.mcTarget}</th><th className="p-1.5 text-start">{t.mcChanged}</th></tr></thead>
                      <tbody>{result!.structure.rows.map((row) => (
                        <tr key={row.code} className={`border-b border-[var(--border)]/60 ${row.changed ? 'bg-[var(--warn-soft)]/40' : ''}`}>
                          <td className="p-1.5 font-semibold">{metricLabels[row.code] ?? row.code}</td>
                          <td className="tnum p-1.5" dir="ltr">{row.referenceValue}</td>
                          <td className="tnum p-1.5" dir="ltr">{row.targetValue}</td>
                          <td className="p-1.5">{row.changed ? '•' : ''}</td>
                        </tr>
                      ))}</tbody>
                    </table>
                  </div>
                </Section>
              )}
            </div>
          ) : tab === 'metadata' ? (
            <div className="mt-3">
              {!result!.metadata ? <Section title={t.mcMetadata}><p className="text-xs st-mute">{t.mcUnavailable}</p></Section> : (
                <Section title={t.mcMetadata} hint={`${t.mcChanges}: ${result!.metadata.changes.length} · ${t.mcUnchanged}: ${result!.metadata.unchangedCount}`}>
                  {result!.metadata.changes.length === 0 ? <p className="text-xs st-mute">{t.mcNoMetadataChanges}</p> : (
                    <ul className="flex flex-col gap-1.5">
                      {result!.metadata.changes.map((change) => (
                        <li key={change.key} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2 text-xs">
                          <div className="flex flex-wrap items-center justify-between gap-2"><strong className="tnum" dir="ltr">{change.key}</strong><Pill tone="info">{metaStatusLabel(change.status)}</Pill></div>
                          <p className="mt-0.5 break-all st-mute" dir="ltr">{change.reference ?? '—'} → {change.target ?? '—'}</p>
                        </li>
                      ))}
                    </ul>
                  )}
                </Section>
              )}
            </div>
          ) : tab === 'revisions' ? (
            <div className="mt-3 flex flex-col gap-3">
              <Section title={t.mcRevisionLineage} hint={`${data.revisions.length}`}>
                {data.revisions.length === 0 ? <p className="text-xs st-mute">{t.mcNoRevisions}</p> : (
                  <ol className="flex flex-col gap-2">
                    {data.revisions.map((revision) => (
                      <li key={revision.revisionId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5 text-xs">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <strong>{t.mcRevision} {revision.revisionNumber} · {revision.caseNumber}</strong>
                          <span className="tnum st-faint">{formatDateTime(revision.createdAtUtc, lang)}</span>
                        </div>
                        <p className="mt-1 st-mute">{revision.changeSummary}</p>
                        {revision.reviewStatus ? (
                          <div className="mt-1 flex flex-wrap items-center gap-2">
                            <Pill tone={revision.reviewStatus === 'Open' ? 'info' : 'mute'}>
                              {t.mcReview}: {reviewStatusLabel(revision.reviewStatus)}
                            </Pill>
                            {revision.reviewTitle ? <span className="st-faint">{revision.reviewTitle}</span> : null}
                          </div>
                        ) : null}
                        <p className="mt-1 st-faint">
                          <span>{t.mcSourceVersion}:</span>{' '}
                          <span className="tnum" dir="ltr">{revision.sourceAssetVersion ?? '—'} · {revision.sourceAssetId ?? '—'}</span>
                        </p>
                        <Link to={`/org/${orgId}/design/${revision.caseId}`} className="mt-1 inline-block font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">{t.mcOpenDesign}</Link>
                      </li>
                    ))}
                  </ol>
                )}
              </Section>
              <Section title={t.mcCompareRevisions} hint={t.mcRevisionDiffHint}>
                {data.revisions.length < 2 ? <p className="text-xs st-mute">{t.mcNoRevisionDiff}</p> : (
                  <>
                    <div className="grid gap-2 sm:grid-cols-2">
                      <Field label={t.mcEarlierRevision}>
                        <Select value={revisionA} onChange={(event) => setRevisionA(event.target.value)}>
                          <option value="">{t.mcChooseVersion}</option>
                          {data.revisions.map((revision) => (
                            <option key={revision.revisionId} value={revision.revisionId}>{revisionOptionLabel(revision)}</option>
                          ))}
                        </Select>
                      </Field>
                      <Field label={t.mcLaterRevision}>
                        <Select value={revisionB} onChange={(event) => setRevisionB(event.target.value)}>
                          <option value="">{t.mcChooseVersion}</option>
                          {data.revisions.map((revision) => (
                            <option key={revision.revisionId} value={revision.revisionId}>{revisionOptionLabel(revision)}</option>
                          ))}
                        </Select>
                      </Field>
                    </div>
                    {revA && revB && !sameRevisionDesign ? (
                      <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--warn-soft)] p-2 text-xs text-[var(--warn)]">{t.mcRevisionDiffSameDesign}</p>
                    ) : null}
                    {canDiffRevisions ? (
                      <div className="mt-2 overflow-x-auto">
                        <table className="w-full min-w-[34rem] text-xs">
                          <thead>
                            <tr className="border-b border-[var(--border)]">
                              <th className="p-1.5 text-start">{t.mcRevField}</th>
                              <th className="p-1.5 text-start">{t.mcEarlierRevision}</th>
                              <th className="p-1.5 text-start">{t.mcLaterRevision}</th>
                              <th className="p-1.5 text-start">{t.mcChanged}</th>
                            </tr>
                          </thead>
                          <tbody>
                            {revisionDiffFields.map((field) => {
                              const changed = field.a !== field.b;
                              return (
                                <tr key={field.key} className={`border-b border-[var(--border)]/60 ${changed ? 'bg-[var(--warn-soft)]/40' : ''}`}>
                                  <td className="p-1.5 font-semibold">{field.label}</td>
                                  <td className="max-w-[18rem] whitespace-pre-wrap break-words p-1.5">{field.a === '' ? '—' : field.a}</td>
                                  <td className="max-w-[18rem] whitespace-pre-wrap break-words p-1.5">{field.b === '' ? '—' : field.b}</td>
                                  <td className="p-1.5">{changed ? <Pill tone="warn">{revisionFieldStatus(field.a, field.b)}</Pill> : <span className="st-faint">{t.mcUnchanged}</span>}</td>
                                </tr>
                              );
                            })}
                          </tbody>
                        </table>
                      </div>
                    ) : revA && revB && sameRevisionDesign && revA.revisionId === revB.revisionId ? (
                      <p className="mt-2 text-xs st-mute">{t.mcNoRevisionDiff}</p>
                    ) : null}
                  </>
                )}
              </Section>
              <Section title={t.mcMeasurementContinuity} hint={t.mcMeasurementContinuityHint}>
                {data.measurements.length === 0 ? <p className="text-xs st-mute">{t.mcNoMeasurements}</p> : (
                  <ul className="flex flex-col gap-1.5 text-xs">
                    {data.measurements.map((m) => (
                      <li key={m.measurementId} className="rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                        <div className="flex flex-wrap items-center justify-between gap-2"><strong>{m.name}</strong><Pill tone={m.continuity === 'exact-target-source' ? 'ok' : 'warn'}>{m.continuity === 'exact-target-source' ? t.mcExactSource : t.mcHistorical}</Pill></div>
                        <p className="mt-0.5 st-mute">
                          <span>{measurementTypeLabel(m.type)} · </span>
                          <span className="tnum" dir="ltr">{fmt(m.resultValue)} {unitLabelText(m.unitLabel)} · v{m.assetVersion ?? '—'}</span>
                        </p>
                        <p className="mt-0.5 text-[0.65rem] st-faint">{t.mcMeasurementNotice}</p>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>
            </div>
          ) : (
            <div className="mt-3">
              <Section title={t.mcHistory} hint={`${data.history.length}`}>
                {data.history.length === 0 ? <p className="text-xs st-mute">{t.mcNoHistory}</p> : (
                  <ul className="flex flex-col gap-1.5">
                    {data.history.map((item) => (
                      <li key={item.comparisonId}>
                        <button type="button" onClick={() => void openComparison(item.comparisonId)}
                          className={`w-full rounded-[var(--r-sm)] border p-2.5 text-start text-xs ${result?.comparisonId === item.comparisonId ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)] hover:bg-[var(--bg)]'}`}>
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <strong>v{item.referenceVersion} → v{item.targetVersion}</strong>
                            <Pill tone={item.status === 'Completed' ? 'ok' : 'warn'}>{statusLabel(item.status)}</Pill>
                          </div>
                          <p className="tnum mt-0.5 st-mute" dir="ltr">{item.referenceFileName} → {item.targetFileName} · {item.exactBinary ? t.mcByteIdentical : `${isPlausibleDistance(item.symmetricMax) ? fmt(item.symmetricMax) : t.mcNotComparable} ${unitLabelText(item.unitLabel)}`}</p>
                          <p className="mt-0.5 text-[0.65rem] st-faint">{formatDateTime(item.createdAtUtc, lang)}</p>
                        </button>
                      </li>
                    ))}
                  </ul>
                )}
              </Section>
            </div>
          )}
        </div>

        <aside className="flex min-w-0 flex-col gap-3">
          <Section title={t.mcCompatibility} hint={compatibilityLabel(result?.compatibility)}>
            <p className="text-xs st-mute">{t.mcCompatibilityHint}</p>
            {result?.file ? (
              <div className="mt-2 flex flex-col gap-1 text-xs">
                <span>{t.mcReferenceSha}: <span className="tnum break-all" dir="ltr">{result.file.referenceSha256.slice(0, 20)}…</span></span>
                <span>{t.mcTargetSha}: <span className="tnum break-all" dir="ltr">{result.file.targetSha256.slice(0, 20)}…</span></span>
                <span>{result.file.sameBinary ? t.mcSameBinary : t.mcDifferentBinary}</span>
              </div>
            ) : null}
          </Section>
          <Section title={t.mcLimitations} hint={t.mcLimitationsHint}>
            <ul className="flex list-disc flex-col gap-1 ps-4 text-[0.68rem] st-mute">
              <li>{t.mcNoRegistration}</li>
              <li>{t.mcSampledOnly}</li>
              <li>{t.mcNoSigned}</li>
              <li>{t.mcNoClinical}</li>
            </ul>
          </Section>
          <Section title={t.mcVersionHistory} hint={`${data.versions.length}`}>
            <ul className="flex flex-col gap-1 text-xs">
              {data.versions.map((version) => (
                <li key={version.assetId} className={`rounded-[3px] px-2 py-1 ${version.assetId === viewTargetId ? 'bg-[var(--accent-soft)] font-semibold' : ''}`}>
                  <span className="tnum" dir="ltr">v{version.version} · {version.fileName}</span>
                </li>
              ))}
            </ul>
          </Section>
        </aside>
      </div>
    </Page>
  );
}
