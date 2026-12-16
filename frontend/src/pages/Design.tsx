// MP13: Restoration Design Workspace.
// One case-scoped surface over existing authorities: case/prescription lines,
// case asset versions + scan roles, measurements, version-anchored observations,
// approvals/pin, handoffs, and the MP12 dental chart. The only new editable data
// is the technician design brief and its immutable specification revisions.
// No CAD authoring, no tooth-to-mesh mapping, no clinical/manufacturing claims.

import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useParams } from 'react-router';
import * as THREE from 'three';
import { api, apiDownload } from '../api/client';
import { BackArrow, Button, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Select, Skeleton, StatusText, TextArea, TextInput } from '../components/ui';
import { useApi } from '../components/useApi';
import { formatDateTime } from '../i18n/format';
import { useLang } from '../i18n/lang';
import { isParsableModel } from '../studio/formats';
import { ModelViewport, webglAvailable } from '../studio/ModelViewport';
import type { ViewportHandle } from '../studio/ModelViewport';
import { parseModelGeometry } from '../studio/modelParser';
import { Box, RotateCw, TriangleExclamationPoint } from 'lucide-react';
import {
  DataReadout, VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerFrame,
  ViewerTool, ViewerToolGroup, ViewerToolbar,
} from '../studio/ViewerChrome';
import { readPref, usePrefsUser, writePref } from '../theme/prefs';
import {
  ChartLegend, ChartToolbar, Odontogram, ToothTable,
  type CaseChart, type ChartView, type DentitionView, type Notation,
} from './Odontogram';
import { ToothDetailPanel, scanRoleLabel } from './ToothDetail';

interface DesignLine {
  caseLineId: string; tooth: string; catalogCode: string; catalogName: string;
  shade: string; shadeSystem?: string | null; material?: string | null;
  quantity: number; status: string; prosthesisGroupId?: string | null;
  unitRole?: string | null; notes?: string | null;
}
interface DesignAsset {
  assetId: string; fileName: string; contentType: string; sizeBytes: number;
  version: number; supersedesAssetId?: string | null; role?: string | null;
  createdAtUtc: string; sha256: string;
}
interface DesignBrief {
  designId: string; objective: string; constraints: string; handoffNotes: string;
  sourceAssetId?: string | null; sourceAssetVersion?: number | null;
  updatedByMembershipId: string; createdAtUtc: string; updatedAtUtc: string;
  rowVersion: string;
}
interface DesignRevision {
  revisionId: string; revisionNumber: number; objective: string; constraints: string;
  handoffNotes: string; sourceAssetId?: string | null; sourceAssetVersion?: number | null;
  changeSummary: string; createdByMembershipId: string; createdAtUtc: string;
}
interface DesignObservation {
  requestId: string; assetId: string; assetVersion: number; tooth?: string | null;
  body: string; status: string; resolutionNote?: string | null;
  createdByMembershipId: string; createdAtUtc: string;
  resolvedByMembershipId?: string | null; resolvedAtUtc?: string | null;
}
interface DesignApproval {
  approvalId: string; assetId: string; assetVersion: number; decision: string;
  reason: string; createdByMembershipId: string; createdAtUtc: string;
}
interface DesignHandoff {
  handoffId: string; assetId: string; assetVersion: number; taskId?: string | null;
  supersedesHandoffId?: string | null; sourceRevisionNumber?: number | null;
  note?: string | null; status: string; createdByMembershipId: string; createdAtUtc: string;
}
interface DesignMeasurement {
  measurementId: string; assetId: string; label: string; distanceModelUnits: number;
  scaleIsMillimetres: boolean; tooth?: string | null; createdAtUtc: string;
}
interface DesignWorkspace {
  caseId: string; caseNumber: string; caseStatus: string; patientRef: string;
  clinicName: string; dentistName?: string | null; priority: string;
  dueDate?: string | null; assignedMembershipId?: string | null;
  numberingSystem: string; caseNotes?: string | null;
  lines: DesignLine[]; assets: DesignAsset[]; design?: DesignBrief | null;
  revisions: DesignRevision[]; annotations: DesignObservation[];
  approvals: DesignApproval[]; pinnedApprovalId?: string | null;
  handoffs: DesignHandoff[]; measurements: DesignMeasurement[];
  canEdit: boolean; canReview: boolean; canHandoff: boolean; canDownloadAssets: boolean;
}
interface Member { membershipId: string; userName: string }
interface TaskRow { taskId: string; title: string; status: string }
interface TaskPage { items: TaskRow[]; total: number }

type Tab = 'overview' | 'canvas' | 'specs' | 'anatomy' | 'observations' | 'revisions' | 'review' | 'handoff';

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function Tabs({ tab, onChange }: { tab: Tab; onChange: (next: Tab) => void }) {
  const { t } = useLang();
  const items: { key: Tab; label: string }[] = [
    { key: 'overview', label: t.dwTabOverview },
    { key: 'canvas', label: t.dwTabCanvas },
    { key: 'specs', label: t.dwTabSpecs },
    { key: 'anatomy', label: t.dwTabAnatomy },
    { key: 'observations', label: t.dwTabObservations },
    { key: 'revisions', label: t.dwTabRevisions },
    { key: 'review', label: t.dwTabReview },
    { key: 'handoff', label: t.dwTabHandoff },
  ];
  // Arrow-key navigation across tabs (RTL-aware); Tab/Enter/Space keep native behavior.
  function onKeyDown(e: React.KeyboardEvent<HTMLDivElement>) {
    const order = items.map((i) => i.key);
    const at = order.indexOf(tab);
    const rtl = typeof document !== 'undefined' && document.dir === 'rtl';
    let next: number | null = null;
    if (e.key === 'ArrowRight') next = (at + (rtl ? order.length - 1 : 1)) % order.length;
    else if (e.key === 'ArrowLeft') next = (at + (rtl ? 1 : order.length - 1)) % order.length;
    else if (e.key === 'Home') next = 0;
    else if (e.key === 'End') next = order.length - 1;
    if (next === null) return;
    e.preventDefault();
    onChange(order[next]);
    e.currentTarget.querySelectorAll<HTMLElement>('[role="tab"]')[next]?.focus();
  }
  return (
    <div role="tablist" aria-label={t.designWorkspace} onKeyDown={onKeyDown} className="scroll-fade-x flex gap-1 overflow-x-auto rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1">
      {items.map((item) => (
        <button
          key={item.key}
          type="button"
          role="tab"
          aria-selected={tab === item.key}
          onClick={() => onChange(item.key)}
          className={`min-h-[44px] shrink-0 rounded-[var(--r-sm)] px-3 text-xs font-semibold transition-colors ${
            tab === item.key
              ? 'bg-[var(--accent-soft)] text-[var(--accent-ink)]'
              : 'text-[var(--ink-2)] hover:bg-[var(--surface-tint)]'
          }`}
        >
          {item.label}
        </button>
      ))}
    </div>
  );
}

function AssetSelect({
  assets, value, onChange, allowEmpty = true,
}: {
  assets: DesignAsset[];
  value: string;
  onChange: (value: string) => void;
  allowEmpty?: boolean;
}) {
  const { t } = useLang();
  return (
    <Select value={value} onChange={(e) => onChange(e.target.value)}>
      {allowEmpty ? <option value="">{t.dwNoSource}</option> : null}
      {assets.map((asset) => (
        <option key={asset.assetId} value={asset.assetId}>
          {asset.fileName} · v{asset.version}{asset.role ? ` · ${scanRoleLabel(t, asset.role)}` : ''}
        </option>
      ))}
    </Select>
  );
}

function DesignCanvas({
  assets, selectedAssetId, onSelectAsset, canDownload, orgId,
}: {
  assets: DesignAsset[];
  selectedAssetId: string;
  onSelectAsset: (id: string) => void;
  canDownload: boolean;
  orgId?: string;
}) {
  const { t } = useLang();
  const { caseId } = useParams();
  const asset = assets.find((a) => a.assetId === selectedAssetId) ?? null;
  const analysis = useApi<{ items: { analysisId: string; status: string; stale: boolean; findingCount: number }[]; canRun: boolean }>(
    selectedAssetId ? `/assets/${selectedAssetId}/mesh-analysis` : null,
  );
  const latest = analysis.data?.items[0] ?? null;
  const statusLabel = latest?.status === 'Completed' ? t.miStatusCompleted
    : latest?.status === 'Unsupported' ? t.miStatusUnsupported
    : latest?.status === 'Failed' ? t.miStatusFailed
    : t.miNotAnalyzed;
  const parsable = asset ? isParsableModel(asset.fileName) : false;
  const [geometry, setGeometry] = useState<THREE.BufferGeometry | null>(null);
  const geometryRef = useRef<THREE.BufferGeometry | null>(null);
  const handleRef = useRef<ViewportHandle | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [retryKey, setRetryKey] = useState(0);
  const [wireframe, setWireframe] = useState(false);
  const [grid, setGrid] = useState(true);
  const [fullscreen, setFullscreen] = useState(false);
  const [stats, setStats] = useState<{ triangles: number; vertices: number; box: THREE.Box3 | null } | null>(null);
  const fittedRef = useRef(false);
  const containerRef = useRef<HTMLDivElement>(null);
  const webgl = useMemo(() => webglAvailable(), []);

  useEffect(() => {
    setGeometry(null);
    setError(null);
    setStats(null);
    fittedRef.current = false;
    if (!asset || !parsable || !canDownload) {
      geometryRef.current?.dispose();
      geometryRef.current = null;
      return;
    }
    let cancelled = false;
    setLoading(true);
    apiDownload(`/files/${asset.assetId}/content`)
      .then((blob) => blob.arrayBuffer())
      .then((buffer) => parseModelGeometry(asset.fileName, buffer))
      .then((next) => {
        if (cancelled) { next.dispose(); return; }
        geometryRef.current?.dispose();
        geometryRef.current = next;
        setGeometry(next);
      })
      .catch((err: unknown) => { if (!cancelled) setError(err); })
      .finally(() => { if (!cancelled) setLoading(false); });
    return () => { cancelled = true; };
  }, [asset?.assetId, asset?.fileName, parsable, canDownload, retryKey]);

  useEffect(() => () => {
    geometryRef.current?.dispose();
    geometryRef.current = null;
  }, []);

  useEffect(() => {
    const onFs = () => setFullscreen(Boolean(document.fullscreenElement));
    document.addEventListener('fullscreenchange', onFs);
    return () => document.removeEventListener('fullscreenchange', onFs);
  }, []);

  const models = useMemo(() => geometry
    ? [{
        id: 'design', geometry, visible: true, color: 0xd8dee6, opacity: 1,
        renderMode: 'solid' as const, position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
      }]
    : null, [geometry]);

  const dims = stats?.box
    ? { x: stats.box.max.x - stats.box.min.x, y: stats.box.max.y - stats.box.min.y, z: stats.box.max.z - stats.box.min.z }
    : null;

  // Fit from the reported bounds. The viewport's fit uses the scene mesh set; at
  // first stats it can still reflect the default camera. A bounds-derived front
  // pose gives a predictable first view and leaves orbit/zoom fully available.
  function frameModel(handle: ViewportHandle, box: THREE.Box3) {
    const center = box.getCenter(new THREE.Vector3());
    const size = box.getSize(new THREE.Vector3());
    const radius = Math.max(size.x, size.y, size.z, 0.001);
    const distance = radius * 2.2;
    handle.setCameraState({ x: center.x, y: center.y, z: center.z + distance }, center);
  }

  async function toggleFullscreen() {
    try {
      if (document.fullscreenElement) await document.exitFullscreen();
      else await containerRef.current?.requestFullscreen();
    } catch { /* browser refusal stays local; the button keeps its label */ }
  }

  return (
    <div className="flex flex-col gap-3">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="min-w-0 flex-1">
          <p className="eyebrow">{t.dwAssetPicker}</p>
          <div className="mt-1.5 max-w-md">
            <AssetSelect assets={assets} value={selectedAssetId} onChange={onSelectAsset} allowEmpty={assets.length === 0} />
          </div>
        </div>
        {asset ? (
          <p className="tnum text-xs st-faint">
            v{asset.version} · {formatBytes(asset.sizeBytes)}
            {asset.role ? ` · ${scanRoleLabel(t, asset.role)}` : ''}
          </p>
        ) : null}
      </div>

      <div ref={containerRef} className={fullscreen ? 'bg-[#070b10] p-2' : undefined}>
        <ViewerFrame
          label={asset?.fileName}
          toolbar={
            <ViewerToolbar label={t.toolbarCamera}>
              <ViewerToolGroup>
                <ViewerTool icon={VIEWER_ICONS.fit} label={t.dwFit} onClick={() => handleRef.current?.fit()} />
                <ViewerTool icon={VIEWER_ICONS.front} label={t.dwFront} onClick={() => handleRef.current?.setPreset('front')} />
                <ViewerTool icon={VIEWER_ICONS.top} label={t.dwTop} onClick={() => handleRef.current?.setPreset('top')} />
                <ViewerTool icon={VIEWER_ICONS.side} label={t.dwSide} onClick={() => handleRef.current?.setPreset('side')} />
                <ViewerTool icon={VIEWER_ICONS.iso} label={t.dwIso} onClick={() => handleRef.current?.setPreset('iso')} />
              </ViewerToolGroup>
              <ViewerToolGroup>
                <ViewerTool
                  icon={VIEWER_ICONS.wireframe}
                  label={t.dwWireframe}
                  active={wireframe}
                  onClick={() => { const next = !wireframe; setWireframe(next); handleRef.current?.setWireframe(next); }}
                />
                <ViewerTool
                  icon={VIEWER_ICONS.grid}
                  label={t.dwGrid}
                  active={grid}
                  onClick={() => { const next = !grid; setGrid(next); handleRef.current?.setGridVisible(next); }}
                />
              </ViewerToolGroup>
              <ViewerToolGroup className="ms-auto">
                <ViewerTool
                  icon={fullscreen ? VIEWER_ICONS.exitFullscreen : VIEWER_ICONS.fullscreen}
                  label={fullscreen ? t.dwExitFullscreen : t.dwFullscreen}
                  onClick={() => void toggleFullscreen()}
                />
              </ViewerToolGroup>
            </ViewerToolbar>
          }
          footer={
            <>
              <span>{t.dwViewerIndependent}</span>
              {asset ? (
                <span className="ms-auto font-mono tabular-nums" dir="ltr" title={asset.sha256}>
                  {t.dwAssetIntegrity}: {asset.sha256.slice(0, 16)}…
                </span>
              ) : null}
            </>
          }
        >
          <div className={`relative ${fullscreen ? 'h-[calc(100dvh-56px)]' : 'h-[38dvh] min-h-[260px] sm:h-[52dvh] sm:min-h-[360px]'}`}>
            {!asset ? (
              <ViewerEmpty
                icon={Box}
                title={t.dwSelectAsset}
                body={t.dwNoModelAssets}
                actions={orgId ? (
                  <Link
                    to={`/org/${orgId}/assets`}
                    className="inline-flex min-h-[44px] items-center gap-1.5 rounded-[var(--r-pill)] border border-white/15 bg-white/[0.03] px-3 text-xs font-semibold text-white/80 transition-colors hover:border-white/30 hover:bg-white/10 hover:text-white"
                  >
                    {t.assets}
                  </Link>
                ) : null}
              />
            ) : !webgl ? (
              <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwViewerUnavailable} body={t.dwViewerIndependent} detail="WebGL" />
            ) : !canDownload ? (
              <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwNoDownloadPermission} body={t.dwViewerIndependent} detail="assets.download" />
            ) : !parsable ? (
              <ViewerEmpty icon={Box} title={t.dwUnsupportedAsset} body={t.dwSelectAsset} detail={asset.fileName} />
            ) : error ? (
              <ViewerEmpty
                icon={TriangleExclamationPoint}
                tone="err"
                title={t.dwLoadFailed}
                body={asset.fileName}
                detail={error instanceof Error ? error.message : undefined}
                actions={<ViewerAction primary icon={RotateCw} label={t.dwRetry} onClick={() => { setError(null); setRetryKey((k) => k + 1); }} />}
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
                viewportLabel={asset.fileName}
                onHandle={(handle) => { handleRef.current = handle; }}
                onStats={(next) => {
                  setStats(next);
                  if (!fittedRef.current && next.box && handleRef.current) {
                    fittedRef.current = true;
                    const box = next.box.clone();
                    window.requestAnimationFrame(() => {
                      if (handleRef.current) frameModel(handleRef.current, box);
                    });
                  }
                }}
                gridVisible={grid}
                lighting="neutral"
              />
            )}
          </div>
        </ViewerFrame>
      </div>


      {asset ? (
        <div className="flex flex-wrap items-center gap-1.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-2 shadow-[var(--shadow-1)]">
          <DataReadout label={t.dwAssetVersion} value={`v${asset.version}`} />
          <DataReadout label={t.dwTriangles} value={stats?.triangles ?? '—'} />
          <DataReadout label={t.dwVertices} value={stats?.vertices ?? '—'} />
          <DataReadout
            label={t.dwDimensions}
            value={dims ? `${dims.x.toFixed(1)} × ${dims.y.toFixed(1)} × ${dims.z.toFixed(1)}` : '—'}
            unit={t.dwModelUnits}
          />
          <span className="ms-auto text-[0.66rem] st-faint">{formatBytes(asset.sizeBytes)}</span>
        </div>
      ) : null}

      {asset ? (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2 text-xs">
          <span>
            <span className="font-semibold">{t.meshIntelligence}</span>
            <span className="ms-2">{statusLabel}</span>
            {latest ? <span className="tnum ms-2 st-faint">{latest.findingCount} {t.miFindings}</span> : null}
            {latest?.stale ? <span className="ms-2 text-[var(--warn)]">{t.miStale}</span> : null}
          </span>
          <span className="flex flex-wrap items-center gap-3">
            <Link
              to={`/org/${orgId}/assets/${asset.assetId}/intelligence`}
              className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2"
            >
              {t.meshIntelligence}
            </Link>
            <Link
              to={`/org/${orgId}/assets/${asset.assetId}/compare`}
              className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2"
            >
              {t.mcTitle}
            </Link>
            <Link
              to={`/org/${orgId}/reviews/new?caseId=${caseId}&assetId=${asset.assetId}`}
              className="font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2"
            >
              {t.rvTitle}
            </Link>
          </span>
        </div>
      ) : null}
    </div>
  );
}

export function DesignWorkspacePage() {
  const { t, lang } = useLang();
  const { orgId, caseId } = useParams();
  const ws = useApi<DesignWorkspace>(caseId ? `/cases/${caseId}/design-workspace` : null);
  const chart = useApi<CaseChart>(caseId ? `/cases/${caseId}/chart` : null);
  const roster = useApi<Member[]>(orgId ? `/orgs/${orgId}/members` : null);
  const tasks = useApi<TaskPage>(caseId ? `/cases/${caseId}/tasks` : null);

  const [tab, setTab] = useState<Tab>('overview');
  const [selectedAssetId, setSelectedAssetId] = useState('');
  const [selectedTooth, setSelectedTooth] = useState<string | null>(null);
  const [dentition, setDentition] = useState<DentitionView>('permanent');
  const [notation, setNotationState] = useState<Notation>(() => {
    const saved = readPref('toothNumbering');
    return saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI';
  });
  usePrefsUser(() => {
    const saved = readPref('toothNumbering');
    setNotationState(saved === 'Universal' || saved === 'Palmer' ? saved : 'FDI');
  });
  function setNotation(next: Notation) {
    setNotationState(next);
    writePref('toothNumbering', next);
  }
  const [chartView, setChartView] = useState<ChartView>('chart');

  const [draft, setDraft] = useState({ objective: '', constraints: '', handoffNotes: '', sourceAssetId: '' });
  const [briefBusy, setBriefBusy] = useState(false);
  const [briefError, setBriefError] = useState<unknown>(null);
  const [message, setMessage] = useState<string | null>(null);

  const [revSummary, setRevSummary] = useState('');
  const [revAssetId, setRevAssetId] = useState('');
  const [revBusy, setRevBusy] = useState(false);
  const [revError, setRevError] = useState<unknown>(null);
  const [compareA, setCompareA] = useState('');
  const [compareB, setCompareB] = useState('');

  const [obsAssetId, setObsAssetId] = useState('');
  const [obsTooth, setObsTooth] = useState('');
  const [obsBody, setObsBody] = useState('');
  const [obsBusy, setObsBusy] = useState(false);
  const [obsError, setObsError] = useState<unknown>(null);
  const [resolvingId, setResolvingId] = useState<string | null>(null);
  const [resolutionNote, setResolutionNote] = useState('');

  const [decAssetId, setDecAssetId] = useState('');
  const [decision, setDecision] = useState('Approved');
  const [decReason, setDecReason] = useState('');
  const [decBusy, setDecBusy] = useState(false);
  const [decError, setDecError] = useState<unknown>(null);

  const [hoAssetId, setHoAssetId] = useState('');
  const [hoTaskId, setHOTaskId] = useState('');
  const [hoNote, setHoNote] = useState('');
  const [hoBusy, setHoBusy] = useState(false);
  const [hoError, setHoError] = useState<unknown>(null);

  const data = ws.data;
  const assets = data?.assets ?? [];
  const modelAssets = assets.filter((a) => isParsableModel(a.fileName));
  const lines = data?.lines ?? [];
  const revisions = data?.revisions ?? [];
  const annotations = data?.annotations ?? [];
  const approvals = data?.approvals ?? [];
  const handoffs = data?.handoffs ?? [];
  const openObservations = annotations.filter((a) => a.status === 'Open');
  const pinned = approvals.find((a) => a.approvalId === data?.pinnedApprovalId);
  const activeHandoff = handoffs.find((h) => h.status === 'Active');
  const memberName = (id?: string | null) =>
    (id ? roster.data?.find((m) => m.membershipId === id)?.userName : null) ?? '—';

  useEffect(() => {
    if (!data) return;
    const next = data.design?.sourceAssetId
      ?? modelAssets[0]?.assetId
      ?? data.assets[0]?.assetId
      ?? '';
    setSelectedAssetId((current) => current && data.assets.some((a) => a.assetId === current) ? current : next);
    setRevAssetId((current) => current || data.design?.sourceAssetId || modelAssets[0]?.assetId || '');
    setObsAssetId((current) => current || modelAssets[0]?.assetId || data.assets[0]?.assetId || '');
    setDecAssetId((current) => current || modelAssets[0]?.assetId || data.assets[0]?.assetId || '');
    setHoAssetId((current) => current || modelAssets[0]?.assetId || data.assets[0]?.assetId || '');
  }, [data?.caseId, data?.design?.designId, data?.assets.length]);

  useEffect(() => {
    if (!data?.design) return;
    setDraft({
      objective: data.design.objective,
      constraints: data.design.constraints,
      handoffNotes: data.design.handoffNotes,
      sourceAssetId: data.design.sourceAssetId ?? '',
    });
  }, [data?.design?.designId, data?.design?.updatedAtUtc]);

  useEffect(() => {
    if (!message) return;
    const timer = window.setTimeout(() => setMessage(null), 4500);
    return () => window.clearTimeout(timer);
  }, [message]);

  const dirty = Boolean(data) && (
    draft.objective !== (data?.design?.objective ?? '')
    || draft.constraints !== (data?.design?.constraints ?? '')
    || draft.handoffNotes !== (data?.design?.handoffNotes ?? '')
    || draft.sourceAssetId !== (data?.design?.sourceAssetId ?? '')
  );

  const nextAction = !data?.design ? t.dwActionSaveBrief
    : modelAssets.length === 0 ? t.dwActionAttachAsset
    : openObservations.length > 0 ? t.dwActionResolveObservations
    : revisions.length === 0 ? t.dwActionCreateRevision
    : !pinned ? t.dwActionReview
    : !activeHandoff ? t.dwActionHandoff
    : t.dwActionDone;

  const revisable = data?.canEdit && !briefBusy;

  async function saveBrief() {
    setBriefBusy(true);
    setBriefError(null);
    try {
      await api(`/cases/${caseId}/design`, {
        method: 'PUT',
        body: JSON.stringify({
          objective: draft.objective,
          constraints: draft.constraints,
          handoffNotes: draft.handoffNotes,
          sourceAssetId: draft.sourceAssetId || null,
          expectedRowVersion: data?.design?.rowVersion ?? null,
        }),
      });
      setMessage(t.dwSaved);
      ws.refresh();
    } catch (err) {
      setBriefError(err);
    } finally {
      setBriefBusy(false);
    }
  }

  async function createRevision() {
    setRevBusy(true);
    setRevError(null);
    try {
      await api(`/cases/${caseId}/design/revisions`, {
        method: 'POST',
        body: JSON.stringify({ changeSummary: revSummary, sourceAssetId: revAssetId || null }),
      });
      setRevSummary('');
      setMessage(t.dwRevisionCreated);
      ws.refresh();
    } catch (err) {
      setRevError(err);
    } finally {
      setRevBusy(false);
    }
  }

  async function addObservation() {
    setObsBusy(true);
    setObsError(null);
    try {
      await api(`/cases/${caseId}/revision-requests`, {
        method: 'POST',
        body: JSON.stringify({ assetId: obsAssetId, body: obsBody, tooth: obsTooth || null }),
      });
      setObsBody('');
      setMessage(t.dwObservationPosted);
      ws.refresh();
    } catch (err) {
      setObsError(err);
    } finally {
      setObsBusy(false);
    }
  }

  async function closeObservation(requestId: string, outcome: 'resolve' | 'reject') {
    setObsBusy(true);
    setObsError(null);
    try {
      await api(`/cases/${caseId}/revision-requests/${requestId}/${outcome}`, {
        method: 'POST',
        body: JSON.stringify({ resolutionNote }),
      });
      setResolvingId(null);
      setResolutionNote('');
      setMessage(t.dwObservationClosed);
      ws.refresh();
    } catch (err) {
      setObsError(err);
    } finally {
      setObsBusy(false);
    }
  }

  async function recordDecision() {
    setDecBusy(true);
    setDecError(null);
    try {
      await api(`/cases/${caseId}/approvals`, {
        method: 'POST',
        body: JSON.stringify({ assetId: decAssetId, decision, reason: decReason }),
      });
      setDecReason('');
      setMessage(t.dwDecisionRecorded);
      ws.refresh();
    } catch (err) {
      setDecError(err);
    } finally {
      setDecBusy(false);
    }
  }

  async function pin(approvalId: string) {
    setDecBusy(true);
    setDecError(null);
    try {
      await api(`/cases/${caseId}/approvals/pin`, { method: 'POST', body: JSON.stringify({ approvalId }) });
      setMessage(t.dwPinChanged);
      ws.refresh();
    } catch (err) {
      setDecError(err);
    } finally {
      setDecBusy(false);
    }
  }

  async function unpin() {
    setDecBusy(true);
    setDecError(null);
    try {
      await api(`/cases/${caseId}/approvals/unpin`, { method: 'POST' });
      setMessage(t.dwPinChanged);
      ws.refresh();
    } catch (err) {
      setDecError(err);
    } finally {
      setDecBusy(false);
    }
  }

  async function createHandoff() {
    const asset = assets.find((a) => a.assetId === hoAssetId);
    if (!asset) return;
    setHoBusy(true);
    setHoError(null);
    try {
      await api(`/cases/${caseId}/handoffs`, {
        method: 'POST',
        body: JSON.stringify({
          assetId: asset.assetId,
          assetVersion: asset.version,
          taskId: hoTaskId || null,
          supersedesHandoffId: null,
          note: hoNote || null,
          sourceRevisionNumber: null,
        }),
      });
      setHoNote('');
      setMessage(t.dwHandoffCreated);
      ws.refresh();
    } catch (err) {
      setHoError(err);
    } finally {
      setHoBusy(false);
    }
  }

  if (ws.loading && !data) {
    return <Page title={t.designWorkspace}><Skeleton lines={6} /></Page>;
  }
  if (ws.error && !data) {
    return <Page title={t.designWorkspace}><ErrorBox error={ws.error} onRetry={ws.refresh} /></Page>;
  }
  if (!data) {
    return <Page title={t.designWorkspace}><Empty /></Page>;
  }

  const currentRevision = revisions[0] ?? null;
  const revisionA = revisions.find((r) => r.revisionId === compareA) ?? null;
  const revisionB = revisions.find((r) => r.revisionId === compareB) ?? null;
  const chartAssets = assets.map((a) => ({
    assetId: a.assetId, fileName: a.fileName, contentType: a.contentType,
    sizeBytes: a.sizeBytes, version: a.version, role: a.role, createdAtUtc: a.createdAtUtc,
  }));

  return (
    <Page
      title={t.designWorkspace}
      eyebrow={data.caseNumber}
      description={<span className="tnum">{data.clinicName} · {data.patientRef} · <StatusText code={data.caseStatus} /></span>}
      actions={
        <span className="flex flex-wrap items-center gap-2">
          <Pill tone={data.caseStatus === 'Completed' ? 'ok' : 'mute'}>{data.caseStatus}</Pill>
          <Link to={`/org/${orgId}/cases/${caseId}`} className="text-xs underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
            <BackArrow /> {t.dwBackToCase}
          </Link>
          <Link to={`/org/${orgId}/studio?caseId=${caseId}${selectedAssetId ? `&assetId=${selectedAssetId}` : ''}`} className="text-xs underline decoration-dotted underline-offset-2 hover:text-[var(--accent-ink)]">
            {t.dwOpenStudio}
          </Link>
          <SecondaryButton onClick={ws.refresh}>{t.dwRefresh}</SecondaryButton>
        </span>
      }
    >
      <div className="flex flex-col gap-4">
        <Tabs tab={tab} onChange={setTab} />
        {message ? <p role="status" className="rounded-[var(--r-sm)] bg-[var(--ok-soft)] px-3 py-2 text-xs st-ok">{message}</p> : null}

        {tab === 'overview' ? (
          <div className="grid gap-3 lg:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] lg:col-span-2">
              <h2 className="font-display text-base font-bold">{t.dwTabOverview}</h2>
              <dl className="mt-3 grid gap-2 text-xs sm:grid-cols-2">
                <div><dt className="st-faint">{t.clinic}</dt><dd className="mt-0.5 font-semibold">{data.clinicName}</dd></div>
                <div><dt className="st-faint">{t.dentist}</dt><dd className="mt-0.5">{data.dentistName ?? '—'}</dd></div>
                <div><dt className="st-faint">{t.patientRef}</dt><dd className="tnum mt-0.5">{data.patientRef}</dd></div>
                <div><dt className="st-faint">{t.priority}</dt><dd className="mt-0.5">{data.priority}</dd></div>
                <div><dt className="st-faint">{t.dueDate}</dt><dd className="tnum mt-0.5">{data.dueDate ?? '—'}</dd></div>
                <div><dt className="st-faint">{t.dwAssigned}</dt><dd className="mt-0.5">{memberName(data.assignedMembershipId)}</dd></div>
              </dl>
              <div className="mt-4 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <p className="st-faint text-[0.68rem]">{t.dwTeeth}</p>
                  <p className="tnum mt-0.5 text-lg font-bold">{lines.length}</p>
                </div>
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <p className="st-faint text-[0.68rem]">{t.dwSourceFiles}</p>
                  <p className="tnum mt-0.5 text-lg font-bold">{assets.length}</p>
                </div>
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <p className="st-faint text-[0.68rem]">{t.dwOpenObservations}</p>
                  <p className="tnum mt-0.5 text-lg font-bold">{openObservations.length}</p>
                </div>
                <div className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-3 py-2">
                  <p className="st-faint text-[0.68rem]">{t.dwTabRevisions}</p>
                  <p className="tnum mt-0.5 text-lg font-bold">{revisions.length}</p>
                </div>
              </div>
              <div className="mt-4 rounded-[var(--r-sm)] border border-[var(--accent)] bg-[var(--accent-soft)] px-3 py-2.5">
                <p className="text-[0.68rem] font-bold uppercase tracking-[0.14em] text-[var(--accent-ink)]">{t.dwNextAction}</p>
                <p className="mt-0.5 text-sm font-semibold">{nextAction}</p>
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwDesignBrief}</h2>
              {data.design ? (
                <div className="mt-2 flex flex-col gap-2 text-xs">
                  <p className="whitespace-pre-wrap">{data.design.objective || '—'}</p>
                  <p className="st-faint">{t.dwUpdated}: {memberName(data.design.updatedByMembershipId)} · {formatDateTime(data.design.updatedAtUtc, lang)}</p>
                  <Link to="#" onClick={(e) => { e.preventDefault(); setTab('specs'); }} className="text-xs underline decoration-dotted underline-offset-2">
                    {t.dwTabSpecs}
                  </Link>
                </div>
              ) : (
                <p className="mt-2 text-xs st-mute">{t.dwNoDesignYet}</p>
              )}
              <div className="mt-4 border-t border-[var(--border)] pt-3 text-xs">
                <p className="st-faint">{t.dwTabReview}</p>
                <p className="mt-0.5">{pinned ? `${pinned.decision} · v${pinned.assetVersion}` : t.dwNoApprovals}</p>
                <p className="mt-2 st-faint">{t.dwTabHandoff}</p>
                <p className="mt-0.5">{activeHandoff ? `${t.dwActive} · v${activeHandoff.assetVersion}` : t.dwNoHandoff}</p>
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] lg:col-span-3">
              <h2 className="font-display text-base font-bold">{t.dwTeeth}</h2>
              {lines.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoTeeth}</p> : (
                <div className="mt-2 flex flex-wrap gap-1.5">
                  {lines.map((line) => (
                    <button
                      key={line.caseLineId}
                      type="button"
                      onClick={() => { setSelectedTooth(line.tooth); setTab('anatomy'); }}
                      className="tnum inline-flex min-h-[36px] items-center gap-1.5 rounded-[var(--r-pill)] border border-[var(--border)] px-3 text-xs font-semibold hover:border-[var(--accent)]"
                    >
                      <bdi>{line.tooth}</bdi>
                      <span className="font-normal st-mute">{line.catalogName}</span>
                      {line.unitRole ? <span className="st-faint">· {line.unitRole}</span> : null}
                    </button>
                  ))}
                </div>
              )}
            </section>
          </div>
        ) : null}

        {tab === 'canvas' ? (
          <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <DesignCanvas assets={assets} selectedAssetId={selectedAssetId} onSelectAsset={setSelectedAssetId} canDownload={data.canDownloadAssets} orgId={orgId} />
            <div className="mt-4 border-t border-[var(--border)] pt-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-xs font-bold">{t.dwMeasurements}</h3>
                {selectedAssetId ? (
                  <Link to={`/org/${orgId}/cases/${caseId}/measure/${selectedAssetId}`}
                    className="text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">
                    {t.pmTitle} →
                  </Link>
                ) : null}
              </div>
              {data.measurements.length === 0 ? <p className="mt-1 text-xs st-mute">{t.dwNoMeasurements}</p> : (
                <ul className="mt-2 flex flex-col gap-1.5">
                  {data.measurements.map((m) => (
                    <li key={m.measurementId} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-1.5 text-xs">
                      <span className="font-medium">{m.label}{m.tooth ? ` · ${m.tooth}` : ''}</span>
                      <span className="st-mute">{m.distanceModelUnits.toFixed(3)} {m.scaleIsMillimetres ? 'mm' : t.dwModelUnits}</span>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </section>
        ) : null}

        {tab === 'specs' ? (
          <div className="grid gap-3 xl:grid-cols-2">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwPrescription}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.dwPrescriptionHint}</p>
              {lines.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoTeeth}</p> : (
                <div className="mt-3 overflow-x-auto">
                  <table className="w-full min-w-[400px] border-collapse text-xs">
                    <thead>
                      <tr className="border-b border-[var(--border)] text-start">
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.tooth}</th>
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.catalogItem}</th>
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.shade}</th>
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.material}</th>
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.dwUnitRole}</th>
                        <th className="px-1.5 py-1.5 text-start st-faint">{t.status}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {lines.map((line) => (
                        <tr key={line.caseLineId} className="border-b border-[var(--border)]/60">
                          <td className="tnum px-1.5 py-2 font-bold"><bdi>{line.tooth}</bdi></td>
                          <td className="px-1.5 py-2">{line.catalogName}<span className="tnum block st-faint">{line.catalogCode}</span></td>
                          <td className="tnum px-1.5 py-2">{line.shade}{line.shadeSystem ? ` (${line.shadeSystem})` : ''}</td>
                          <td className="px-1.5 py-2">{line.material ?? '—'}</td>
                          <td className="px-1.5 py-2">{line.unitRole ?? '—'}</td>
                          <td className="px-1.5 py-2"><StatusText code={line.status} /></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <h2 className="font-display text-base font-bold">{t.dwDesignBrief}</h2>
                  <p className="mt-0.5 text-xs st-mute">{data.design ? `${t.dwUpdated}: ${memberName(data.design.updatedByMembershipId)} · ${formatDateTime(data.design.updatedAtUtc, lang)}` : t.dwNoDesignYet}</p>
                </div>
                {data.design ? <Pill tone="mute">{currentRevision ? `r${currentRevision.revisionNumber}` : t.dwCurrent}</Pill> : null}
              </div>
              <div className="mt-3 flex flex-col gap-3">
                <Field label={t.dwObjective}>
                  <TextArea value={draft.objective} onChange={(e) => setDraft((d) => ({ ...d, objective: e.target.value }))} maxLength={2000} placeholder={t.dwObjectivePh} disabled={!revisable} />
                </Field>
                <Field label={t.dwConstraints}>
                  <TextArea value={draft.constraints} onChange={(e) => setDraft((d) => ({ ...d, constraints: e.target.value }))} maxLength={2000} placeholder={t.dwConstraintsPh} disabled={!revisable} />
                </Field>
                <Field label={t.dwHandoffNotes}>
                  <TextArea value={draft.handoffNotes} onChange={(e) => setDraft((d) => ({ ...d, handoffNotes: e.target.value }))} maxLength={1000} placeholder={t.dwHandoffNotesPh} disabled={!revisable} />
                </Field>
                <Field label={t.dwSourceAsset}>
                  <AssetSelect assets={assets} value={draft.sourceAssetId} onChange={(value) => setDraft((d) => ({ ...d, sourceAssetId: value }))} />
                </Field>
                {!data.canEdit ? <p className="text-xs st-mute">{data.caseStatus === 'Completed' || data.caseStatus === 'Cancelled' || data.caseStatus === 'Rejected' ? t.dwClosedCase : t.dwPermissionEdit}</p> : null}
                {briefError ? <ErrorBox error={briefError} /> : null}
                <div className="flex flex-wrap items-center justify-end gap-2">
                  <SecondaryButton
                    onClick={() => setDraft({
                      objective: data.design?.objective ?? '',
                      constraints: data.design?.constraints ?? '',
                      handoffNotes: data.design?.handoffNotes ?? '',
                      sourceAssetId: data.design?.sourceAssetId ?? '',
                    })}
                    disabled={!dirty || briefBusy}
                  >{t.cancel}</SecondaryButton>
                  <Button onClick={() => void saveBrief()} disabled={!revisable || !dirty}>{briefBusy ? t.loading : t.save}</Button>
                </div>
              </div>
            </section>
          </div>
        ) : null}

        {tab === 'anatomy' ? (
          <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
            <h2 className="font-display text-base font-bold">{t.dwTabAnatomy}</h2>
            <p className="mt-0.5 text-xs st-mute">{t.dwAnatomyHint}</p>
            {chart.loading ? <Skeleton lines={4} /> : chart.error ? <ErrorBox error={chart.error} onRetry={chart.refresh} /> : chart.data ? (
              <div className="mt-3 flex flex-col gap-3">
                <ChartToolbar dentition={dentition} onDentition={setDentition} notation={notation} onNotation={setNotation} view={chartView} onView={setChartView} />
                <div className="flex flex-col gap-4 lg:flex-row">
                  <div className="min-w-0 flex-1 overflow-x-auto">
                    {chartView === 'chart' ? (
                      <Odontogram chart={chart.data} selected={selectedTooth} onSelect={setSelectedTooth} dentition={dentition} notation={notation} />
                    ) : (
                      <ToothTable chart={chart.data} selected={selectedTooth} onSelect={setSelectedTooth} dentition={dentition} notation={notation} />
                    )}
                    <div className="mt-3"><ChartLegend /></div>
                  </div>
                  <ToothDetailPanel
                    tooth={chart.data.teeth.find((tooth) => tooth.code === selectedTooth) ?? null}
                    chart={{ ...chart.data, assets: chartAssets }}
                    notation={notation}
                    orgId={orgId}
                    caseId={caseId ?? ''}
                  />
                </div>
                <p className="text-[0.68rem] st-faint">{t.dwAnatomyNoMapping}</p>
              </div>
            ) : <Empty />}
          </section>
        ) : null}

        {tab === 'observations' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwNewObservation}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.dwObservationsHint}</p>
              <div className="mt-3 flex flex-col gap-3">
                <Field label={t.dwObservationAsset}>
                  <Select value={obsAssetId} onChange={(e) => setObsAssetId(e.target.value)} required>
                    <option value="">—</option>
                    {assets.map((asset) => <option key={asset.assetId} value={asset.assetId}>{asset.fileName} · v{asset.version}</option>)}
                  </Select>
                </Field>
                <Field label={t.dwObservationTooth}>
                  <Select value={obsTooth} onChange={(e) => { setObsTooth(e.target.value); if (e.target.value) setSelectedTooth(e.target.value); }}>
                    <option value="">—</option>
                    {lines.map((line) => <option key={line.caseLineId} value={line.tooth}>{line.tooth} · {line.catalogName}</option>)}
                  </Select>
                </Field>
                <Field label={t.dwObservationBody}>
                  <TextArea value={obsBody} onChange={(e) => setObsBody(e.target.value)} maxLength={2000} placeholder={t.dwObservationBodyPh} />
                </Field>
                {assets.length === 0 ? <p className="text-xs st-mute">{t.dwNoObservationAssets}</p> : null}
                {obsError ? <ErrorBox error={obsError} /> : null}
                <Button onClick={() => void addObservation()} disabled={obsBusy || !obsAssetId || !obsBody.trim() || !data.canReview}>
                  {obsBusy ? t.loading : t.dwPostObservation}
                </Button>
                {!data.canReview ? <p className="text-xs st-mute">{t.dwNoReviewPermission}</p> : null}
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <h2 className="font-display text-base font-bold">{t.dwTabObservations}</h2>
              {annotations.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoObservations}</p> : (
                <ul className="mt-3 flex flex-col gap-2">
                  {annotations.map((observation) => {
                    const asset = assets.find((a) => a.assetId === observation.assetId);
                    const stale = asset ? observation.assetVersion < asset.version : false;
                    return (
                      <li key={observation.requestId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <p className="min-w-0 flex-1">{observation.body}</p>
                          <Pill tone={observation.status === 'Open' ? 'warn' : observation.status === 'Resolved' ? 'ok' : 'mute'}>
                            {observation.status === 'Open' ? t.dwOpen : observation.status === 'Resolved' ? t.dwResolved : t.dwRejected}
                          </Pill>
                        </div>
                        <p className="tnum mt-1 flex flex-wrap gap-x-2 gap-y-0.5 st-faint">
                          {observation.tooth ? <bdi>{observation.tooth}</bdi> : null}
                          <span>{asset?.fileName ?? observation.assetId.slice(0, 8)} · v{observation.assetVersion}</span>
                          <span>· {t.dwBy} {memberName(observation.createdByMembershipId)}</span>
                          <span>· {formatDateTime(observation.createdAtUtc, lang)}</span>
                        </p>
                        {stale ? <p className="mt-1 text-[var(--warn)]">{t.dwOlderVersion}</p> : null}
                        {observation.resolutionNote ? <p className="mt-1 st-mute">{observation.resolutionNote}</p> : null}
                        {observation.status === 'Open' && data.canReview ? (
                          resolvingId === observation.requestId ? (
                            <div className="mt-2 flex flex-col gap-2 border-t border-[var(--border)] pt-2">
                              <TextInput value={resolutionNote} onChange={(e) => setResolutionNote(e.target.value)} placeholder={t.dwResolutionPh} maxLength={1000} aria-label={t.dwResolutionNote} />
                              <div className="flex flex-wrap justify-end gap-2">
                                <SecondaryButton onClick={() => { setResolvingId(null); setResolutionNote(''); }}>{t.cancel}</SecondaryButton>
                                <SecondaryButton onClick={() => void closeObservation(observation.requestId, 'reject')} disabled={obsBusy || resolutionNote.trim().length < 3}>{t.dwReject}</SecondaryButton>
                                <Button onClick={() => void closeObservation(observation.requestId, 'resolve')} disabled={obsBusy || resolutionNote.trim().length < 3}>{t.dwResolve}</Button>
                              </div>
                            </div>
                          ) : (
                            <button type="button" onClick={() => setResolvingId(observation.requestId)} className="mt-2 text-[0.68rem] font-semibold underline decoration-dotted underline-offset-2">
                              {t.dwResolve} / {t.dwReject}
                            </button>
                          )
                        ) : null}
                      </li>
                    );
                  })}
                </ul>
              )}
            </section>
          </div>
        ) : null}

        {tab === 'revisions' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwNewRevision}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.dwRevisionsHint}</p>
              <div className="mt-3 flex flex-col gap-3">
                <Field label={t.dwChangeSummary}>
                  <TextArea value={revSummary} onChange={(e) => setRevSummary(e.target.value)} maxLength={500} placeholder={t.dwChangeSummaryPh} />
                </Field>
                <Field label={t.dwSourceAsset}>
                  <AssetSelect assets={assets} value={revAssetId} onChange={setRevAssetId} />
                </Field>
                {revError ? <ErrorBox error={revError} /> : null}
                <Button onClick={() => void createRevision()} disabled={revBusy || revSummary.trim().length < 3 || !data.canEdit || !data.design}>
                  {revBusy ? t.loading : t.dwCreateRevision}
                </Button>
                {!data.design ? <p className="text-xs st-mute">{t.dwNoDesignYet}</p> : null}
              </div>
              <div className="mt-4 border-t border-[var(--border)] pt-3">
                <h3 className="text-xs font-bold">{t.dwCompare}</h3>
                {revisions.length < 2 ? <p className="mt-1 text-xs st-mute">{t.dwNoRevisions}</p> : (
                  <div className="mt-2 flex flex-col gap-2">
                    <Select value={compareA} onChange={(e) => setCompareA(e.target.value)} aria-label={t.dwCompareFrom}>
                      <option value="">{t.dwCompareFrom}</option>
                      {revisions.map((r) => <option key={r.revisionId} value={r.revisionId}>r{r.revisionNumber} · {r.changeSummary}</option>)}
                    </Select>
                    <Select value={compareB} onChange={(e) => setCompareB(e.target.value)} aria-label={t.dwCompareTo}>
                      <option value="">{t.dwCompareTo}</option>
                      {revisions.map((r) => <option key={r.revisionId} value={r.revisionId}>r{r.revisionNumber} · {r.changeSummary}</option>)}
                    </Select>
                  </div>
                )}
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <h2 className="font-display text-base font-bold">{t.dwTabRevisions}</h2>
              {revisions.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoRevisions}</p> : (
                <ul className="mt-3 flex flex-col gap-2">
                  {revisions.map((revision) => (
                    <li key={revision.revisionId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                      <div className="flex flex-wrap items-start justify-between gap-2">
                        <p className="font-semibold"><span className="tnum">r{revision.revisionNumber}</span> · {revision.changeSummary}</p>
                        {revision.revisionId === currentRevision?.revisionId ? <Pill tone="ok">{t.dwCurrent}</Pill> : null}
                      </div>
                      <p className="tnum mt-1 flex flex-wrap gap-x-2 gap-y-0.5 st-faint">
                        <span>{t.dwBy} {memberName(revision.createdByMembershipId)}</span>
                        <span>· {formatDateTime(revision.createdAtUtc, lang)}</span>
                        {revision.sourceAssetVersion ? <span>· v{revision.sourceAssetVersion}</span> : null}
                      </p>
                      <p className="mt-1 line-clamp-2 st-mute">{revision.objective || '—'}</p>
                    </li>
                  ))}
                </ul>
              )}
              {revisionA && revisionB ? (
                <div className="mt-4 overflow-x-auto border-t border-[var(--border)] pt-3">
                  <h3 className="text-xs font-bold">r{revisionA.revisionNumber} → r{revisionB.revisionNumber}</h3>
                  <table className="mt-2 w-full min-w-[520px] border-collapse text-xs">
                    <thead>
                      <tr className="border-b border-[var(--border)]">
                        <th className="px-2 py-1.5 text-start st-faint">{t.dwField}</th>
                        <th className="px-2 py-1.5 text-start st-faint">r{revisionA.revisionNumber}</th>
                        <th className="px-2 py-1.5 text-start st-faint">r{revisionB.revisionNumber}</th>
                      </tr>
                    </thead>
                    <tbody>
                      {[
                        [t.dwObjective, revisionA.objective, revisionB.objective],
                        [t.dwConstraints, revisionA.constraints, revisionB.constraints],
                        [t.dwHandoffNotes, revisionA.handoffNotes, revisionB.handoffNotes],
                        [t.dwSourceVersion, revisionA.sourceAssetVersion ? `v${revisionA.sourceAssetVersion}` : '—', revisionB.sourceAssetVersion ? `v${revisionB.sourceAssetVersion}` : '—'],
                        [t.dwChangeSummary, revisionA.changeSummary, revisionB.changeSummary],
                      ].map(([label, before, after]) => (
                        <tr key={label} className="border-b border-[var(--border)]/60 align-top">
                          <td className="px-2 py-2 font-semibold">{label}</td>
                          <td className={`px-2 py-2 ${before !== after ? 'bg-[var(--warn-soft)]' : ''}`}>{before || '—'}</td>
                          <td className={`px-2 py-2 ${before !== after ? 'bg-[var(--ok-soft)]' : ''}`}>{after || '—'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                  <p className="mt-2 text-[0.68rem] st-faint">{t.dwSpecComparisonNote}</p>
                </div>
              ) : null}
            </section>
          </div>
        ) : null}

        {tab === 'review' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwRecordDecision}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.dwReviewHint}</p>
              <div className="mt-3 flex flex-col gap-3">
                <Field label={t.dwDecision}><Select value={decision} onChange={(e) => setDecision(e.target.value)}>
                  <option value="Approved">{t.dwApproved}</option>
                  <option value="Rejected">{t.dwRejectedDecision}</option>
                </Select></Field>
                <Field label={t.dwObservationAsset}>
                  <Select value={decAssetId} onChange={(e) => setDecAssetId(e.target.value)}>
                    <option value="">—</option>
                    {assets.map((asset) => <option key={asset.assetId} value={asset.assetId}>{asset.fileName} · v{asset.version}</option>)}
                  </Select>
                </Field>
                <Field label={t.dwReason}>
                  <TextArea value={decReason} onChange={(e) => setDecReason(e.target.value)} maxLength={1000} placeholder={t.dwReasonPh} />
                </Field>
                {decError ? <ErrorBox error={decError} /> : null}
                <Button onClick={() => void recordDecision()} disabled={decBusy || !decAssetId || decReason.trim().length < 3 || !data.canReview}>
                  {decBusy ? t.loading : t.dwRecordDecision}
                </Button>
                {!data.canReview ? <p className="text-xs st-mute">{t.dwNoReviewPermission}</p> : null}
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="font-display text-base font-bold">{t.dwTabReview}</h2>
                {pinned ? (
                  <button type="button" onClick={() => void unpin()} disabled={decBusy || !data.canReview} className="text-xs underline decoration-dotted underline-offset-2">
                    {t.dwUnpin}
                  </button>
                ) : null}
              </div>
              {approvals.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoApprovals}</p> : (
                <ul className="mt-3 flex flex-col gap-2">
                  {approvals.map((approval) => {
                    const asset = assets.find((a) => a.assetId === approval.assetId);
                    return (
                      <li key={approval.approvalId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <p><Pill tone={approval.decision === 'Approved' ? 'ok' : 'err'}>{approval.decision}</Pill></p>
                          <span className="tnum st-faint">{asset?.fileName ?? approval.assetId.slice(0, 8)} · v{approval.assetVersion}</span>
                        </div>
                        <p className="mt-1 st-mute">{approval.reason}</p>
                        <p className="tnum mt-1 flex flex-wrap gap-x-2 st-faint">
                          <span>{t.dwBy} {memberName(approval.createdByMembershipId)}</span>
                          <span>· {formatDateTime(approval.createdAtUtc, lang)}</span>
                          {pinned?.approvalId === approval.approvalId ? <span>· {t.dwPinned}</span> : null}
                        </p>
                        {pinned?.approvalId !== approval.approvalId && data.canReview ? (
                          <button type="button" onClick={() => void pin(approval.approvalId)} disabled={decBusy} className="mt-1 text-[0.68rem] font-semibold underline decoration-dotted underline-offset-2">
                            {t.dwPin}
                          </button>
                        ) : null}
                      </li>
                    );
                  })}
                </ul>
              )}
              <p className="mt-3 text-[0.68rem] st-faint">{t.dwReviewVersionNote}</p>
            </section>
          </div>
        ) : null}

        {tab === 'handoff' ? (
          <div className="grid gap-3 xl:grid-cols-3">
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)]">
              <h2 className="font-display text-base font-bold">{t.dwCreateHandoff}</h2>
              <p className="mt-0.5 text-xs st-mute">{t.dwHandoffHint}</p>
              <div className="mt-3 flex flex-col gap-3">
                <Field label={t.dwHandoffAsset}>
                  <Select value={hoAssetId} onChange={(e) => setHoAssetId(e.target.value)}>
                    <option value="">—</option>
                    {assets.map((asset) => <option key={asset.assetId} value={asset.assetId}>{asset.fileName} · v{asset.version}</option>)}
                  </Select>
                </Field>
                <Field label={t.dwHandoffTask}>
                  <Select value={hoTaskId} onChange={(e) => setHOTaskId(e.target.value)}>
                    <option value="">{t.dwNoTask}</option>
                    {(tasks.data?.items ?? []).filter((task) => task.status !== 'Completed' && task.status !== 'Cancelled').map((task) => (
                      <option key={task.taskId} value={task.taskId}>{task.title}</option>
                    ))}
                  </Select>
                </Field>
                <Field label={t.dwHandoffNote}>
                  <TextArea value={hoNote} onChange={(e) => setHoNote(e.target.value)} maxLength={1000} placeholder={t.dwHandoffNotePh} />
                </Field>
                {hoError ? <ErrorBox error={hoError} /> : null}
                <Button onClick={() => void createHandoff()} disabled={hoBusy || !hoAssetId || !data.canHandoff}>
                  {hoBusy ? t.loading : t.dwCreateHandoff}
                </Button>
                {!data.canHandoff ? <p className="text-xs st-mute">{data.caseStatus === 'Accepted' ? t.dwNoHandoffPermission : t.dwHandoffNeedsAccepted}</p> : null}
                <p className="text-[0.68rem] st-faint">{t.dwHandoffBlocked}</p>
              </div>
            </section>
            <section className="min-w-0 rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-4 shadow-[var(--shadow-1)] xl:col-span-2">
              <h2 className="font-display text-base font-bold">{t.dwHandoffHistory}</h2>
              {handoffs.length === 0 ? <p className="mt-2 text-xs st-mute">{t.dwNoHandoff}</p> : (
                <ul className="mt-3 flex flex-col gap-2">
                  {handoffs.map((handoff) => {
                    const asset = assets.find((a) => a.assetId === handoff.assetId);
                    return (
                      <li key={handoff.handoffId} className="rounded-[var(--r-sm)] border border-[var(--border)] px-3 py-2 text-xs">
                        <div className="flex flex-wrap items-start justify-between gap-2">
                          <p className="tnum font-semibold">{asset?.fileName ?? handoff.assetId.slice(0, 8)} · v{handoff.assetVersion}</p>
                          <Pill tone={handoff.status === 'Active' ? 'ok' : 'mute'}>
                            {handoff.status === 'Active' ? t.dwActive : handoff.status === 'Superseded' ? t.dwSuperseded : t.dwCancelled}
                          </Pill>
                        </div>
                        {handoff.note ? <p className="mt-1 st-mute">{handoff.note}</p> : null}
                        <p className="tnum mt-1 flex flex-wrap gap-x-2 st-faint">
                          <span>{t.dwBy} {memberName(handoff.createdByMembershipId)}</span>
                          <span>· {formatDateTime(handoff.createdAtUtc, lang)}</span>
                          {handoff.taskId ? <span>· {t.dwHandoffTask}</span> : null}
                        </p>
                      </li>
                    );
                  })}
                </ul>
              )}
            </section>
          </div>
        ) : null}
      </div>
    </Page>
  );
}
