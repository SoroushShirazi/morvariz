// MP14: Advanced Mesh Intelligence workspace.
// Reuses the existing asset store, version chain, ModelViewport, and authorized
// download endpoint. The UI never invents units, quality scores, volume, or
// self-intersection results: unsupported checks are shown as unsupported.

import { useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import * as THREE from 'three';
import { api, apiDownload } from '../api/client';
import { BackArrow, Button, ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Select, Skeleton, TextArea } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import { isParsableModel } from '../studio/formats';
import { ModelViewport, webglAvailable } from '../studio/ModelViewport';
import type { ViewportHandle } from '../studio/ModelViewport';
import { parseModelGeometry } from '../studio/modelParser';
import { Box, RotateCw, TriangleExclamationPoint } from 'lucide-react';
import {
  VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerFrame, ViewerReadout,
  ViewerTool, ViewerToolGroup, ViewerToolbar,
} from '../studio/ViewerChrome';

interface MeshBounds {
  minX: number; minY: number; minZ: number; maxX: number; maxY: number; maxZ: number;
}
interface MeshMetrics {
  vertexCount: number; triangleCount: number; edgeCount: number;
  duplicateVertexCount: number; duplicateFaceCount: number; degenerateTriangleCount: number;
  boundaryEdgeCount: number; nonManifoldEdgeCount: number; windingInconsistentEdgeCount: number;
  componentCount: number; largestComponentTriangles: number; smallestComponentTriangles: number;
  objectCount: number; surfaceAreaRaw: number; bounds?: MeshBounds | null;
  sizeX: number; sizeY: number; sizeZ: number;
  unitsKnown: boolean; unitLabel: string; unitSource: string;
  volumeAvailable: boolean; volumeRaw?: number | null; volumeNote: string;
}
interface MeshCheck { code: string; status: string; detail: string }
interface MeshFinding {
  findingId: string; code: string; category: string; severity: string; title: string;
  detail: string; evidence?: string | null; disposition: string; reviewNote?: string | null;
  reviewedByMembershipId?: string | null; reviewedAtUtc?: string | null;
}
interface MeshDerived {
  derivedId: string; sourceAssetId: string; sourceVersion: number; derivedAssetId: string;
  derivedVersion: number; operation: string; algorithmVersion: string;
  removedTriangleCount: number; remainingTriangleCount: number; createdAtUtc: string;
}
interface MeshAnalysisDetails {
  analysisId: string; assetId: string; assetVersion: number; fileName: string; format: string;
  status: string; analyzerVersion: string; sourceSha256: string; fileSizeBytes: number;
  createdByMembershipId: string; createdAtUtc: string; completedAtUtc?: string | null;
  errorCode?: string | null; errorMessage?: string | null; metrics?: MeshMetrics | null;
  checks: MeshCheck[]; metadata: Record<string, string>; findings: MeshFinding[];
  stale: boolean; canReview: boolean; derived?: MeshDerived[]; canDerive?: boolean;
}
interface MeshAnalysisSummary {
  analysisId: string; assetId: string; assetVersion: number; fileName: string; format: string;
  status: string; analyzerVersion: string; sourceSha256: string; fileSizeBytes: number;
  createdAtUtc: string; completedAtUtc?: string | null; errorCode?: string | null;
  errorMessage?: string | null; findingCount: number; stale: boolean;
}
interface MeshAssetVersion {
  assetId: string; version: number; fileName: string; sizeBytes: number;
  createdAtUtc: string; supersedesAssetId?: string | null; latestAnalysisId?: string | null;
  latestAnalysisStatus?: string | null; latestAnalyzedAtUtc?: string | null;
}
interface MeshHistory {
  assetId: string; fileName: string; contentType: string; sizeBytes: number; version: number;
  supersedesAssetId?: string | null; sha256: string; createdAtUtc: string;
  items: MeshAnalysisSummary[]; versions: MeshAssetVersion[];
  canRun: boolean; canReview: boolean; canDownload: boolean; canDerive: boolean;
}

type Tab = 'overview' | 'geometry' | 'findings' | 'metadata' | 'versions';

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function statusTone(status: string): 'ok' | 'warn' | 'err' | 'mute' {
  if (status === 'Completed') return 'ok';
  if (status === 'Unsupported') return 'warn';
  if (status === 'Failed') return 'err';
  return 'mute';
}

function severityTone(severity: string): 'ok' | 'warn' | 'err' | 'info' {
  if (severity === 'critical' || severity === 'error') return 'err';
  if (severity === 'warning') return 'warn';
  return 'info';
}

function checkTone(status: string): 'ok' | 'warn' | 'err' | 'mute' | 'info' {
  if (status === 'passed') return 'ok';
  if (status === 'finding') return 'warn';
  if (status === 'failed') return 'err';
  if (status === 'unsupported') return 'mute';
  return 'info';
}

function checkStatusLabel(t: Record<string, string>, status: string): string {
  if (status === 'passed') return t.miCheckPassed;
  if (status === 'finding') return t.miCheckFinding;
  if (status === 'unsupported') return t.miCheckUnsupported;
  if (status === 'skipped') return t.miCheckSkipped;
  if (status === 'failed') return t.miCheckFailed;
  return status;
}

function analysisStatusLabel(t: Record<string, string>, status: string): string {
  if (status === 'Completed') return t.miStatusCompleted;
  if (status === 'Unsupported') return t.miStatusUnsupported;
  if (status === 'Failed') return t.miStatusFailed;
  return status;
}

function Metric({ label, value, unit }: { label: string; value: string | number; unit?: string }) {
  return (
    <div className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
      <p className="text-[0.65rem] st-faint">{label}</p>
      <p className="tnum mt-0.5 text-base font-bold">
        {value}{unit ? <span className="ms-1 text-[0.65rem] font-medium st-faint">{unit}</span> : null}
      </p>
    </div>
  );
}

function MeshViewer({ assetId, fileName, canDownload }: { assetId: string; fileName: string; canDownload: boolean }) {
  const { t } = useLang();
  const [geometry, setGeometry] = useState<THREE.BufferGeometry | null>(null);
  const geometryRef = useRef<THREE.BufferGeometry | null>(null);
  const handleRef = useRef<ViewportHandle | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [attempt, setAttempt] = useState(0);
  const [stats, setStats] = useState<{ triangles: number; vertices: number; box: THREE.Box3 | null } | null>(null);
  const parsable = isParsableModel(fileName);
  const webgl = useMemo(() => webglAvailable(), []);
  const [boxVisible, setBoxVisible] = useState(false);
  const [wireframe, setWireframe] = useState(false);

  useEffect(() => {
    setGeometry(null);
    setStats(null);
    setError(null);
    if (!canDownload || !parsable) return;
    let cancelled = false;
    setLoading(true);
    apiDownload(`/files/${assetId}/content`)
      .then((blob) => blob.arrayBuffer())
      .then((buffer) => parseModelGeometry(fileName, buffer))
      .then((next) => {
        if (cancelled) { next.dispose(); return; }
        geometryRef.current?.dispose();
        geometryRef.current = next;
        setGeometry(next);
      })
      .catch((err: unknown) => { if (!cancelled) setError(err); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [assetId, fileName, canDownload, parsable, attempt]);

  useEffect(() => () => {
    geometryRef.current?.dispose();
    geometryRef.current = null;
  }, []);

  const models = useMemo(() => geometry
    ? [{
        id: 'mesh', geometry, visible: true, color: 0xd8dee6, opacity: 1,
        renderMode: 'solid' as const, position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
      }]
    : null, [geometry]);

  return (
    <div className="flex flex-col gap-2">
      <ViewerFrame
        label={fileName}
        toolbar={
          <ViewerToolbar label={t.toolbarCamera}>
            <ViewerToolGroup>
              <ViewerTool icon={VIEWER_ICONS.fit} label={t.dwFit} onClick={() => handleRef.current?.fit()} />
              <ViewerTool icon={VIEWER_ICONS.front} label={t.dwFront} onClick={() => handleRef.current?.setPreset('front')} />
              <ViewerTool icon={VIEWER_ICONS.top} label={t.dwTop} onClick={() => handleRef.current?.setPreset('top')} />
              <ViewerTool icon={VIEWER_ICONS.side} label={t.dwSide} onClick={() => handleRef.current?.setPreset('side')} />
            </ViewerToolGroup>
            <ViewerToolGroup>
              <ViewerTool
                icon={VIEWER_ICONS.wireframe}
                label={t.dwWireframe}
                active={wireframe}
                onClick={() => { const next = !wireframe; setWireframe(next); handleRef.current?.setWireframe(next); }}
              />
              <ViewerTool
                icon={VIEWER_ICONS.box}
                label={t.miBoundingBox}
                active={boxVisible}
                onClick={() => setBoxVisible((v) => !v)}
              />
            </ViewerToolGroup>
          </ViewerToolbar>
        }
        footer={
          <>
            <span>{t.miViewerHint}</span>
            {stats ? (
              <span className="ms-auto flex flex-wrap items-center gap-1.5">
                <ViewerReadout label={t.miTrianglesShort} value={stats.triangles.toLocaleString()} />
                <ViewerReadout label={t.miVerticesShort} value={stats.vertices.toLocaleString()} />
              </span>
            ) : null}
          </>
        }
      >
        <div className="relative h-[42dvh] min-h-[280px] sm:h-[52dvh] sm:min-h-[360px]">
          {!webgl ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwViewerUnavailable} body={t.dwViewerIndependent} detail="WebGL" />
          ) : !canDownload ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwNoDownloadPermission} body={t.dwViewerIndependent} detail="assets.download" />
          ) : !parsable ? (
            <ViewerEmpty icon={Box} title={t.dwUnsupportedAsset} body={t.dwSelectAsset} detail={fileName} />
          ) : error ? (
            <ViewerEmpty
              icon={TriangleExclamationPoint}
              tone="err"
              title={t.dwLoadFailed}
              body={fileName}
              detail={error instanceof Error ? error.message : undefined}
              actions={<ViewerAction primary icon={RotateCw} label={t.dwRetry} onClick={() => { setError(null); setAttempt((a) => a + 1); }} />}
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
              boxIds={boxVisible ? ['mesh'] : null}
              viewportLabel={fileName}
              onHandle={(handle) => { handleRef.current = handle; }}
              onStats={setStats}
              gridVisible
              lighting="neutral"
            />
          )}
        </div>
      </ViewerFrame>
    </div>
  );
}

export function MeshIntelligencePage() {
  const { t, lang } = useLang();
  const { orgId, assetId } = useParams();
  const history = useApi<MeshHistory>(assetId ? `/assets/${assetId}/mesh-analysis` : null);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const detail = useApi<MeshAnalysisDetails>(
    assetId && selectedId ? `/assets/${assetId}/mesh-analysis/${selectedId}` : null,
  );
  const [tab, setTab] = useState<Tab>('overview');
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState<unknown>(null);
  const [reviewing, setReviewing] = useState<string | null>(null);
  const [disposition, setDisposition] = useState('Acknowledged');
  const [reviewNote, setReviewNote] = useState('');
  const [deriveOpen, setDeriveOpen] = useState(false);
  const [deriveBusy, setDeriveBusy] = useState(false);
  const [deriveError, setDeriveError] = useState<unknown>(null);
  const [derived, setDerived] = useState<MeshDerived | null>(null);
  const [compareA, setCompareA] = useState('');
  const [compareB, setCompareB] = useState('');

  useEffect(() => {
    if (!history.data) return;
    const first = history.data.items[0]?.analysisId ?? null;
    setSelectedId((current) => current && history.data!.items.some((i) => i.analysisId === current)
      ? current : first);
    const versions = history.data.versions;
    const ids = new Set(versions.map((v) => v.assetId));
    setCompareA((current) => current && ids.has(current)
      ? current : versions[Math.max(0, versions.length - 2)]?.assetId || '');
    setCompareB((current) => current && ids.has(current)
      ? current : versions[versions.length - 1]?.assetId || '');
  }, [history.data?.assetId, history.data?.items.length, history.data?.versions.length]);

  useEffect(() => {
    // Derived-operation success banner and compare selections belong to the
    // asset they were produced for, never the next navigated asset. Same-asset
    // history refreshes (e.g. after deriving a new version) keep them visible.
    setDerived(null);
    setCompareA('');
    setCompareB('');
    setSelectedId(null);
  }, [assetId]);

  const data = history.data;
  const current = detail.data;
  const versions = data?.versions ?? [];
  const versionA = versions.find((v) => v.assetId === compareA) ?? null;
  const versionB = versions.find((v) => v.assetId === compareB) ?? null;
  const compareAnalysisA = useApi<MeshAnalysisDetails>(
    versionA?.latestAnalysisId ? `/assets/${versionA.assetId}/mesh-analysis/${versionA.latestAnalysisId}` : null,
  );
  const compareAnalysisB = useApi<MeshAnalysisDetails>(
    versionB?.latestAnalysisId ? `/assets/${versionB.assetId}/mesh-analysis/${versionB.latestAnalysisId}` : null,
  );

  async function runAnalysis() {
    setBusy(true);
    setActionError(null);
    try {
      const created = await api<{ analysisId: string }>(`/assets/${assetId}/mesh-analysis`, { method: 'POST' });
      setSelectedId(created.analysisId);
      history.refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function review(findingId: string) {
    if (!selectedId) return;
    setBusy(true);
    setActionError(null);
    try {
      await api(`/assets/${assetId}/mesh-analysis/${selectedId}/findings/${findingId}`, {
        method: 'PATCH',
        body: JSON.stringify({ disposition, note: reviewNote }),
      });
      setReviewing(null);
      setReviewNote('');
      detail.refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setBusy(false);
    }
  }

  async function derive() {
    if (!selectedId) return;
    setDeriveBusy(true);
    setDeriveError(null);
    try {
      const created = await api<MeshDerived>(`/assets/${assetId}/mesh-analysis/${selectedId}/derived`, {
        method: 'POST',
        body: JSON.stringify({ operation: 'drop-degenerate-triangles' }),
      });
      setDerived(created);
      setDeriveOpen(false);
      detail.refresh();
      history.refresh();
    } catch (err) {
      setDeriveError(err);
    } finally {
      setDeriveBusy(false);
    }
  }

  if (history.loading && !data) return <Page title={t.meshIntelligence}><Skeleton lines={6} /></Page>;
  if (history.error && !data) return <Page title={t.meshIntelligence}><ErrorBox error={history.error} onRetry={history.refresh} /></Page>;
  if (!data) return <Page title={t.meshIntelligence}><Empty /></Page>;

  const metrics = current?.metrics ?? null;
  const derivedList = current?.derived ?? [];
  // Selected-analysis read state. A pending or failed detail read must never be
  // rendered as "no analysis recorded" — that would read as an all-clear. The
  // selection effect runs after the first paint, so an existing history counts
  // as pending until its detail request actually starts.
  const analysisGate = (empty: ReactNode) =>
    !current && (detail.loading || (!selectedId && data.items.length > 0)) ? <Skeleton lines={3} />
    : detail.error && !current ? <div className="mt-3"><ErrorBox error={detail.error} onRetry={detail.refresh} /></div>
    : empty;
  const canOfferDerive = Boolean(
    data.canDerive && current?.canDerive && current.status === 'Completed' && !current.stale &&
    metrics && metrics.degenerateTriangleCount > 0 && current.format.startsWith('STL'),
  );
  const metricsA = compareAnalysisA.data?.metrics ?? null;
  const metricsB = compareAnalysisB.data?.metrics ?? null;
  const tabs: { key: Tab; label: string }[] = [
    { key: 'overview', label: t.miTabOverview },
    { key: 'geometry', label: t.miTabGeometry },
    { key: 'findings', label: `${t.miTabFindings}${current ? ` (${current.findings.length})` : ''}` },
    { key: 'metadata', label: t.miTabMetadata },
    { key: 'versions', label: t.miTabVersions },
  ];

  return (
    <Page
      title={t.meshIntelligence}
      eyebrow={data.fileName}
      description={<span className="tnum">{t.miVersion} {data.version} · {formatBytes(data.sizeBytes)} · {data.contentType}</span>}
      actions={
        <span className="flex w-full flex-col items-start gap-2 px-4 sm:w-auto sm:flex-row sm:items-center">
          <Link to={`/org/${orgId}/assets`} className="text-xs underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
            <BackArrow /> {t.miBackToAssets}
          </Link>
          <SecondaryButton
            onClick={() => void runAnalysis()}
            disabled={busy || !data.canRun}
          >
            {busy ? t.miRunning : data.items.length === 0 ? t.miRun : t.miRerun}
          </SecondaryButton>
        </span>
      }
    >
      <div className="flex flex-col gap-4">
        <div
          role="tablist"
          aria-label={t.meshIntelligence}
          onKeyDown={(e) => {
            const order = tabs.map((i) => i.key);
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
          className="scroll-fade-x flex gap-1 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
          {tabs.map((item) => (
            <button
              key={item.key}
              type="button"
              role="tab"
              aria-selected={tab === item.key}
              onClick={() => setTab(item.key)}
              className={`min-h-[44px] shrink-0 rounded-[var(--r-sm)] px-3 text-xs font-semibold ${
                tab === item.key ? 'bg-[var(--accent-soft)] text-[var(--accent-ink)]' : 'text-[var(--ink-2)] hover:bg-[var(--surface-tint)]'
              }`}
            >
              {item.label}
            </button>
          ))}
        </div>

        {actionError ? <ErrorBox error={actionError} /> : null}
        {/* Refresh failure with an analysis already on screen: keep the real
            numbers and flag them as stale instead of blanking the page. */}
        {history.error ? <ErrorBox error={history.error} onRetry={history.refresh} /> : null}
        {detail.error && current ? <ErrorBox error={detail.error} onRetry={detail.refresh} /> : null}

        {tab === 'overview' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <h2 className="font-display text-base font-bold">{t.miSummary}</h2>
              {!current ? analysisGate(
                <div className="mt-3 rounded-[var(--r-sm)] border border-dashed border-[var(--border-strong)] bg-[var(--surface-tint)] px-4 py-6 text-sm st-mute">
                  <p>{t.miNoAnalysis}</p>
                  <p className="mt-1 text-xs">{t.miSupportedFormats}</p>
                  <div className="mt-3">
                    <SecondaryButton onClick={() => void runAnalysis()} disabled={busy || !data.canRun}>
                      {busy ? t.miRunning : t.miRun}
                    </SecondaryButton>
                  </div>
                </div>,
              ) : (
                <div className="mt-3 flex flex-col gap-3">
                  <div className="flex flex-wrap items-center gap-2">
                    <Pill tone={statusTone(current.status)}>{analysisStatusLabel(t, current.status)}</Pill>
                    {current.stale ? <Pill tone="warn">{t.miStale}</Pill> : <Pill tone="mute">{t.miCurrent}</Pill>}
                    <span className="tnum text-xs st-faint">{current.format} · {current.analyzerVersion}</span>
                  </div>
                  {current.errorMessage ? (
                    <div className="rounded-[var(--r-sm)] bg-[var(--warn-soft)] px-3 py-2 text-xs text-[var(--warn)]">
                      <p className="font-semibold">{current.status === 'Failed' ? t.miAnalysisFailed : current.errorMessage}</p>
                      {current.status === 'Failed' ? <p className="tnum mt-0.5 text-[0.65rem] opacity-80">{current.errorCode} · {current.errorMessage}</p> : null}
                    </div>
                  ) : null}
                  {metrics ? (
                    <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
                      <Metric label={t.miVertices} value={metrics.vertexCount.toLocaleString()} />
                      <Metric label={t.miTriangles} value={metrics.triangleCount.toLocaleString()} />
                      <Metric label={t.miEdges} value={metrics.edgeCount.toLocaleString()} />
                      <Metric label={t.miComponents} value={metrics.componentCount.toLocaleString()} />
                      <Metric label={t.miBoundaryEdges} value={metrics.boundaryEdgeCount.toLocaleString()} />
                      <Metric label={t.miNonManifold} value={metrics.nonManifoldEdgeCount.toLocaleString()} />
                      <Metric label={t.miDegenerate} value={metrics.degenerateTriangleCount.toLocaleString()} />
                      <Metric label={t.miFindings} value={current.findings.length.toLocaleString()} />
                    </div>
                  ) : (
                    <p className="text-xs st-mute">{current.status === 'Unsupported' ? t.miUnsupported : t.miNoMetrics}</p>
                  )}
                  {!metrics?.unitsKnown ? <p className="text-xs st-mute">{t.miUnitsUnknown}</p> : null}
                  <p className="text-[0.68rem] st-faint">{t.miLimits}</p>
                </div>
              )}
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.miFile}</h2>
              <dl className="mt-2 grid gap-1.5 text-xs">
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miSourceFile}</dt><dd className="min-w-0 truncate font-semibold">{data.fileName}</dd></div>
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miVersion}</dt><dd className="tnum">{data.version}</dd></div>
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miSize}</dt><dd className="tnum">{formatBytes(data.sizeBytes)}</dd></div>
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miUploaded}</dt><dd className="tnum">{formatDateTime(data.createdAtUtc, lang)}</dd></div>
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miDetected}</dt><dd className="tnum">{current?.format ?? '—'}</dd></div>
                <div className="flex justify-between gap-2"><dt className="st-faint">{t.miAnalyzedAt}</dt><dd className="tnum">{current?.completedAtUtc ? formatDateTime(current.completedAtUtc, lang) : '—'}</dd></div>
              </dl>
              <p className="tnum mt-2 break-all text-[0.62rem] st-faint">SHA-256 {data.sha256.slice(0, 32)}…</p>
              <div className="mt-3 border-t border-[var(--border)] pt-3">
                <h3 className="text-xs font-bold">{t.miHistory}</h3>
                {data.items.length === 0 ? <p className="mt-1 text-xs st-mute">{t.miHistoryEmpty}</p> : (
                  <ul className="mt-2 flex flex-col gap-1.5">
                    {data.items.map((item) => (
                      <li key={item.analysisId}>
                        <button
                          type="button"
                          onClick={() => setSelectedId(item.analysisId)}
                          aria-pressed={selectedId === item.analysisId}
                          className={`w-full rounded-[var(--r-sm)] border px-2 py-1.5 text-start text-xs ${selectedId === item.analysisId ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)] hover:border-[var(--accent)]'}`}
                        >
                          <span className="flex items-center justify-between gap-2">
                            <Pill tone={statusTone(item.status)}>{analysisStatusLabel(t, item.status)}</Pill>
                            <span className="tnum st-faint">{formatDateTime(item.createdAtUtc, lang)}</span>
                          </span>
                          <span className="tnum mt-1 block st-faint">{item.format} · {item.analyzerVersion}{item.stale ? ` · ${t.miStale}` : ''}</span>
                        </button>
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-3">
              <h2 className="font-display text-base font-bold">{t.miViewer}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.miViewerHint}</p>
              <div className="mt-3">
                <MeshViewer assetId={data.assetId} fileName={data.fileName} canDownload={data.canDownload} />
              </div>
            </section>
          </div>
        ) : null}

        {tab === 'geometry' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <h2 className="font-display text-base font-bold">{t.miMetrics}</h2>
              {!metrics ? analysisGate(<p className="mt-2 text-xs st-mute">{t.miNoMetrics}</p>) : (
                <>
                  <div className="mt-3 grid grid-cols-2 gap-2 sm:grid-cols-4">
                    <Metric label={t.miVertices} value={metrics.vertexCount.toLocaleString()} />
                    <Metric label={t.miTriangles} value={metrics.triangleCount.toLocaleString()} />
                    <Metric label={t.miEdges} value={metrics.edgeCount.toLocaleString()} />
                    <Metric label={t.miComponents} value={metrics.componentCount.toLocaleString()} />
                    <Metric label={t.miDuplicateVertices} value={metrics.duplicateVertexCount.toLocaleString()} />
                    <Metric label={t.miDuplicateFaces} value={metrics.duplicateFaceCount.toLocaleString()} />
                    <Metric label={t.miDegenerate} value={metrics.degenerateTriangleCount.toLocaleString()} />
                    <Metric label={t.miBoundaryEdges} value={metrics.boundaryEdgeCount.toLocaleString()} />
                    <Metric label={t.miNonManifold} value={metrics.nonManifoldEdgeCount.toLocaleString()} />
                    <Metric label={t.miWinding} value={metrics.windingInconsistentEdgeCount.toLocaleString()} />
                    <Metric label={t.miLargestComponent} value={metrics.largestComponentTriangles.toLocaleString()} />
                    <Metric label={t.miSurfaceArea} value={metrics.surfaceAreaRaw.toFixed(2)} unit={metrics.unitsKnown ? `${metrics.unitLabel}²` : t.miRawArea} />
                  </div>
                  <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-3 text-xs">
                    <p className="font-semibold">{t.miBoundingBox}</p>
                    <p className="tnum mt-1">
                      {metrics.sizeX.toFixed(2)} × {metrics.sizeY.toFixed(2)} × {metrics.sizeZ.toFixed(2)} {metrics.unitLabel}
                    </p>
                    <p className="mt-1 st-faint">{metrics.unitsKnown ? metrics.unitSource : t.miUnitsUnknown}</p>
                  </div>
                  <div className="mt-3 grid gap-2 sm:grid-cols-2">
                    <p className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">{t.miVolumeUnsupported}</p>
                    <p className="rounded-[var(--r-sm)] bg-[var(--surface-tint)] px-3 py-2 text-xs st-mute">{t.miSelfIntersectionUnsupported}</p>
                  </div>
                  {(canOfferDerive || derivedList.length > 0 || derived) ? (
                    <div className="mt-3 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-3">
                      <h3 className="text-xs font-bold">{t.miDerivedOps}</h3>
                      <p className="mt-0.5 text-[0.68rem] st-mute">{t.miDerivedHint}</p>
                      {derived ? (
                        <p className="mt-2 rounded-[3px] bg-[var(--ok-soft)] px-2 py-1.5 text-xs">
                          {t.miDerivedCreated}{' '}
                          <Link to={`/org/${orgId}/assets/${derived.derivedAssetId}/intelligence`} className="font-semibold underline decoration-dotted underline-offset-2">
                            v{derived.derivedVersion}
                          </Link>
                        </p>
                      ) : null}
                      {derivedList.length > 0 ? (
                        <ul className="mt-2 flex flex-col gap-1.5">
                          {derivedList.map((item) => (
                            <li key={item.derivedId} className="flex flex-wrap items-center justify-between gap-2 rounded-[3px] bg-[var(--surface)] px-2 py-1.5 text-xs">
                              <span className="tnum">v{item.derivedVersion} · {item.operation} · -{item.removedTriangleCount} / {item.remainingTriangleCount}</span>
                              <Link to={`/org/${orgId}/assets/${item.derivedAssetId}/intelligence`} className="font-semibold underline decoration-dotted underline-offset-2">
                                {t.miOpenDerived}
                              </Link>
                            </li>
                          ))}
                        </ul>
                      ) : canOfferDerive ? (
                        <div className="mt-2">
                          <p className="text-xs st-mute">{t.miDerivedNotice}</p>
                          <Button onClick={() => setDeriveOpen(true)} disabled={deriveBusy || !selectedId}>{t.miRemoveDegenerate}</Button>
                        </div>
                      ) : null}
                      {deriveError ? <div className="mt-2"><ErrorBox error={deriveError} /></div> : null}
                    </div>
                  ) : null}
                </>
              )}
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.miChecks}</h2>
              {!current ? analysisGate(<p className="mt-2 text-xs st-mute">{t.miNoChecks}</p>)
                : current.checks.length === 0 ? <p className="mt-2 text-xs st-mute">{t.miNoChecks}</p> : (
                <ul className="mt-2 flex flex-col gap-1.5">
                  {current.checks.map((check) => (
                    <li key={check.code} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-xs">
                      <div className="flex items-center justify-between gap-2">
                        <span className="tnum font-semibold">{check.code}</span>
                        <Pill tone={checkTone(check.status)}>{checkStatusLabel(t, check.status)}</Pill>
                      </div>
                      <p className="mt-1 st-mute">{check.detail}</p>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          </div>
        ) : null}

        {tab === 'findings' ? (
          <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <h2 className="font-display text-base font-bold">{t.miFindings}</h2>
            <p className="mt-0.5 text-xs st-mute">{t.miAlgorithmPreserved}</p>
            {!current ? analysisGate(<p className="mt-2 text-xs st-mute">{t.miNoFindings}</p>)
              : current.findings.length === 0 ? <p className="mt-2 text-xs st-mute">{t.miNoFindings}</p> : (
              <ul className="mt-3 flex flex-col gap-2">
                {current.findings.map((finding) => (
                  <li key={finding.findingId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div className="min-w-0">
                        <p className="font-semibold">{finding.title}</p>
                        <p className="tnum text-[0.65rem] st-faint">{finding.code} · {finding.category}</p>
                      </div>
                      <span className="flex flex-wrap gap-1.5">
                        <Pill tone={severityTone(finding.severity)}>{finding.severity}</Pill>
                        <Pill tone={finding.disposition === 'Open' ? 'mute' : 'info'}>{finding.disposition}</Pill>
                      </span>
                    </div>
                    <p className="mt-1 st-mute">{finding.detail}</p>
                    {finding.evidence ? <p className="tnum mt-1 st-faint">{finding.evidence}</p> : null}
                    {finding.reviewNote ? <p className="mt-1 rounded-[3px] bg-[var(--surface-tint)] px-2 py-1 st-mute">{finding.reviewNote}</p> : null}
                    {current.canReview ? (
                      reviewing === finding.findingId ? (
                        <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
                          <Field label={t.miDisposition}>
                            <Select value={disposition} onChange={(e) => setDisposition(e.target.value)}>
                              <option value="Acknowledged">{t.miAcknowledged}</option>
                              <option value="NotApplicable">{t.miNotApplicable}</option>
                              <option value="Open">{t.miOpen}</option>
                            </Select>
                          </Field>
                          <Field label={t.miReviewNote}>
                            <TextArea value={reviewNote} onChange={(e) => setReviewNote(e.target.value)} maxLength={1000} />
                          </Field>
                          <div className="flex justify-end gap-2">
                            <SecondaryButton onClick={() => { setReviewing(null); setReviewNote(''); }}>{t.cancel}</SecondaryButton>
                            <Button onClick={() => void review(finding.findingId)} disabled={busy}>{t.miSaveReview}</Button>
                          </div>
                        </div>
                      ) : (
                        <button type="button" onClick={() => setReviewing(finding.findingId)} className="mt-2 text-[0.68rem] font-semibold underline decoration-dotted underline-offset-2">
                          {t.miReview}
                        </button>
                      )
                    ) : <p className="mt-1 text-[0.65rem] st-faint">{t.miNoReviewPermission}</p>}
                  </li>
                ))}
              </ul>
            )}
          </section>
        ) : null}

        {tab === 'metadata' ? (
          <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <h2 className="font-display text-base font-bold">{t.miMetadata}</h2>
            {!current ? analysisGate(<p className="mt-2 text-xs st-mute">{t.miNoMetadata}</p>)
              : Object.keys(current.metadata).length === 0 ? <p className="mt-2 text-xs st-mute">{t.miNoMetadata}</p> : (
              <dl className="mt-3 grid gap-2 text-xs sm:grid-cols-2">
                {Object.entries(current.metadata).map(([key, value]) => (
                  <div key={key} className="min-w-0 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5">
                    <dt className="tnum text-[0.65rem] st-faint">{key}</dt>
                    <dd className="mt-0.5 break-words">{value}</dd>
                  </div>
                ))}
              </dl>
            )}
          </section>
        ) : null}

        {tab === 'versions' ? (
          <div className="grid gap-3 xl:grid-cols-2">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.miVersions}</h2>
              <ul className="mt-3 flex flex-col gap-2">
                {versions.map((version) => (
                  <li key={version.assetId} className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                    <div className="min-w-0">
                      <p className="font-semibold"><span className="tnum">v{version.version}</span> · {version.fileName}</p>
                      <p className="tnum mt-0.5 st-faint">{formatBytes(version.sizeBytes)} · {formatDateTime(version.createdAtUtc, lang)}</p>
                    </div>
                    <span className="flex items-center gap-2">
                      <Pill tone={version.latestAnalysisStatus ? statusTone(version.latestAnalysisStatus) : 'mute'}>
                        {version.latestAnalysisStatus ? analysisStatusLabel(t, version.latestAnalysisStatus) : t.miNotAnalyzed}
                      </Pill>
                      {version.assetId !== data.assetId ? (
                        <Link to={`/org/${orgId}/assets/${version.assetId}/intelligence`} className="text-[0.68rem] font-semibold underline decoration-dotted underline-offset-2">
                          {t.miOpenVersion}
                        </Link>
                      ) : null}
                    </span>
                  </li>
                ))}
              </ul>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.miCompare}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.miCompareNote}</p>
              <div className="mt-3 grid gap-2 sm:grid-cols-2">
                <Field label={t.miCompareA}>
                  <Select value={compareA} onChange={(e) => setCompareA(e.target.value)}>
                    {versions.map((v) => <option key={v.assetId} value={v.assetId}>v{v.version} · {v.fileName}</option>)}
                  </Select>
                </Field>
                <Field label={t.miCompareB}>
                  <Select value={compareB} onChange={(e) => setCompareB(e.target.value)}>
                    {versions.map((v) => <option key={v.assetId} value={v.assetId}>v{v.version} · {v.fileName}</option>)}
                  </Select>
                </Field>
              </div>
              {compareAnalysisA.loading && !compareAnalysisA.data || compareAnalysisB.loading && !compareAnalysisB.data ? (
                <div className="mt-3"><Skeleton lines={4} /></div>
              ) : compareAnalysisA.error && !compareAnalysisA.data || compareAnalysisB.error && !compareAnalysisB.data ? (
                <div className="mt-3">
                  <ErrorBox
                    error={compareAnalysisA.error ?? compareAnalysisB.error}
                    onRetry={() => { compareAnalysisA.refresh(); compareAnalysisB.refresh(); }}
                  />
                </div>
              ) : !metricsA || !metricsB ? <p className="mt-3 text-xs st-mute">{t.miCompareUnavailable}</p> : (
                <div className="mt-3 overflow-x-auto">
                  <table className="w-full min-w-[420px] border-collapse text-xs">
                    <thead><tr className="border-b border-[var(--border)]">
                      <th className="px-2 py-1.5 text-start st-faint">{t.miMetric}</th>
                      <th className="px-2 py-1.5 text-start st-faint">v{versionA?.version}</th>
                      <th className="px-2 py-1.5 text-start st-faint">v{versionB?.version}</th>
                    </tr></thead>
                    <tbody>
                      {[
                        [t.miVertices, metricsA.vertexCount, metricsB.vertexCount],
                        [t.miTriangles, metricsA.triangleCount, metricsB.triangleCount],
                        [t.miComponents, metricsA.componentCount, metricsB.componentCount],
                        [t.miBoundaryEdges, metricsA.boundaryEdgeCount, metricsB.boundaryEdgeCount],
                        [t.miNonManifold, metricsA.nonManifoldEdgeCount, metricsB.nonManifoldEdgeCount],
                        [t.miDegenerate, metricsA.degenerateTriangleCount, metricsB.degenerateTriangleCount],
                        [t.miUnits, metricsA.unitLabel, metricsB.unitLabel],
                      ].map(([label, a, b]) => (
                        <tr key={String(label)} className="border-b border-[var(--border)]/60">
                          <td className="px-2 py-1.5 font-semibold">{label}</td>
                          <td className={`tnum px-2 py-1.5 ${a !== b ? 'bg-[var(--warn-soft)]' : ''}`}>{typeof a === 'number' ? a.toLocaleString() : a}</td>
                          <td className={`tnum px-2 py-1.5 ${a !== b ? 'bg-[var(--ok-soft)]' : ''}`}>{typeof b === 'number' ? b.toLocaleString() : b}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          </div>
        ) : null}
      </div>
      {deriveOpen ? (
        <ConfirmDialog
          title={t.miRemoveDegenerate}
          body={<p className="text-sm st-mute">{t.miDerivedConfirmBody}</p>}
          confirmLabel={t.miDerivedConfirm}
          cancelLabel={t.cancel}
          danger={false}
          busy={deriveBusy}
          onConfirm={derive}
          onCancel={() => setDeriveOpen(false)}
        />
      ) : null}
    </Page>
  );
}
