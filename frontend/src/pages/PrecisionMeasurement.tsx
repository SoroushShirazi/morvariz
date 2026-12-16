// MP15: Precision Measurement & Analysis workspace.
// Real mesh raycasting through the existing ModelViewport, server-recalculated
// results, exact asset-version provenance, explicit raw-coordinate units, and
// immutable historical records. No mm inference, no surface-distance claim,
// no registration, no clinical conclusion.

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router';
import * as THREE from 'three';
import { api, apiDownload } from '../api/client';
import { useApi } from '../components/useApi';
import { BackArrow, Button, ConfirmDialog, Empty, ErrorBox, Field, Page, Pill, SecondaryButton, Section, Select, Skeleton, TextArea } from '../components/ui';
import { useLang } from '../i18n/lang';
import { formatDateTime } from '../i18n/format';
import { ModelViewport, webglAvailable } from '../studio/ModelViewport';
import type { MeasurementSegment, Vec3, ViewportHandle, ViewportModel } from '../studio/ModelViewport';
import { parseModelGeometry } from '../studio/modelParser';
import { isParsableModel } from '../studio/formats';
import { Box, Layers, RotateCw, Ruler, Spline, Triangle, TriangleExclamationPoint } from 'lucide-react';
import {
  DataReadout, VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerFrame,
  ViewerTool, ViewerToolGroup, ViewerToolLight, ViewerToolbar,
} from '../studio/ViewerChrome';

type Tool = 'distance' | 'angle' | 'bounds' | 'surface' | 'section' | null;

interface Anchor { x: number; y: number; z: number; faceIndex?: number | null }

interface MeasurementSummary {
  measurementId: string; caseId: string; assetId: string;
  assetFileName: string; assetVersion?: number | null; sourceSha256?: string | null;
  type: string; method: string; name: string;
  resultValue: number; resultDetailJson?: string | null;
  unitState: string; unitLabel: string; coordinateSpace: string;
  algorithmVersion?: string | null; featureKey?: string | null; note?: string | null;
  tooth?: string | null; anchors: Anchor[]; path?: { x: number; y: number; z: number }[];
  createdByMembershipId: string; createdAtUtc: string;
  stale: boolean; superseded: boolean; archived: boolean;
}

interface Workspace {
  caseId: string; assetId: string; fileName: string; contentType: string; sizeBytes: number;
  version: number; sha256: string; supersedesAssetId?: string | null;
  unitState: string; unitLabel: string; coordinateSpace: string;
  canCreate: boolean; canRead: boolean; canDownload: boolean; superseded: boolean;
  unitDeclared: boolean;
  unitDeclaration?: { declarationId: string; assetId: string; assetVersion: number; sourceSha256: string; unit: string; unitState: string; note?: string | null; declaredByMembershipId: string; declaredAtUtc: string } | null;
  measurements: MeasurementSummary[];
  relatedMeasurements: MeasurementSummary[];
  versions: { assetId: string; version: number; fileName: string; sizeBytes: number; sha256: string; supersedesAssetId?: string | null; createdAtUtc: string }[];
}

interface Comparison {
  earlierId: string; laterId: string; earlierValue: number; laterValue: number;
  difference: number; relativeDifference?: number | null;
  type: string; method: string; unitLabel: string; sameSourceGeometry: boolean;
  correspondence: string; note: string;
}

interface SurfacePathResult {
  assetId: string; assetVersion: number; sourceSha256: string;
  length: number; start: { x: number; y: number; z: number }; end: { x: number; y: number; z: number };
  startProjectedToNearestVertex: boolean; endProjectedToNearestVertex: boolean;
  truncated: boolean; graphVertexCount: number; graphEdgeCount: number;
  coordinateSpace: string; unitState: string; unitLabel: string;
  points: { x: number; y: number; z: number }[];
}

interface SectionResult {
  assetId: string; assetVersion: number; sourceSha256: string;
  originX: number; originY: number; originZ: number;
  normalX: number; normalY: number; normalZ: number;
  segmentCount: number; totalLength: number; truncated: boolean;
  segments: { ax: number; ay: number; az: number; bx: number; by: number; bz: number }[];
}

function SectionProfile({ section }: { section: SectionResult }) {
  const { t } = useLang();
  const axes: Array<'x' | 'y' | 'z'> = ['x', 'y', 'z'];
  const drop = axes.reduce((best, axis) =>
    Math.abs(axis === 'x' ? section.normalX : axis === 'y' ? section.normalY : section.normalZ) >
    Math.abs(best === 'x' ? section.normalX : best === 'y' ? section.normalY : section.normalZ)
      ? axis : best, 'x' as 'x' | 'y' | 'z');
  const [u, v] = axes.filter((axis) => axis !== drop);
  const get = (s: SectionResult['segments'][number], axis: 'x' | 'y' | 'z', end: 'a' | 'b') =>
    axis === 'x' ? (end === 'a' ? s.ax : s.bx) : axis === 'y' ? (end === 'a' ? s.ay : s.by) : (end === 'a' ? s.az : s.bz);
  let minU = Infinity, maxU = -Infinity, minV = Infinity, maxV = -Infinity;
  for (const s of section.segments) {
    minU = Math.min(minU, get(s, u, 'a'), get(s, u, 'b'));
    maxU = Math.max(maxU, get(s, u, 'a'), get(s, u, 'b'));
    minV = Math.min(minV, get(s, v, 'a'), get(s, v, 'b'));
    maxV = Math.max(maxV, get(s, v, 'a'), get(s, v, 'b'));
  }
  const spanU = Math.max(maxU - minU, 1e-9);
  const spanV = Math.max(maxV - minV, 1e-9);
  const map = (value: number, min: number, span: number, size: number) =>
    10 + ((value - min) / span) * (size - 20);
  return (
    <svg viewBox="0 0 320 180" role="img" aria-label={t.pmSectionProfileChart} className="mt-2 w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] text-[var(--accent)]">
      {section.segments.map((s, i) => (
        <line key={i}
          x1={map(get(s, u, 'a'), minU, spanU, 320)} y1={170 - map(get(s, v, 'a'), minV, spanV, 180)}
          x2={map(get(s, u, 'b'), minU, spanU, 320)} y2={170 - map(get(s, v, 'b'), minV, spanV, 180)}
          stroke="currentColor" strokeWidth="1" />
      ))}
    </svg>
  );
}

function distance(a: Vec3, b: Vec3): number {
  return Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);
}

function angleAt(a: Vec3, vertex: Vec3, c: Vec3): number | null {
  const ax = a.x - vertex.x, ay = a.y - vertex.y, az = a.z - vertex.z;
  const cx = c.x - vertex.x, cy = c.y - vertex.y, cz = c.z - vertex.z;
  const la = Math.hypot(ax, ay, az), lc = Math.hypot(cx, cy, cz);
  if (la <= 1e-12 || lc <= 1e-12) return null;
  const cosine = Math.max(-1, Math.min(1, (ax * cx + ay * cy + az * cz) / (la * lc)));
  return Math.acos(cosine) * (180 / Math.PI);
}

function cross(a: Vec3, b: Vec3): Vec3 {
  return { x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x };
}

function sub(a: Vec3, b: Vec3): Vec3 {
  return { x: a.x - b.x, y: a.y - b.y, z: a.z - b.z };
}

function fmt(value: number, digits = 3): string {
  return Number.isFinite(value) ? value.toFixed(digits) : '—';
}

function unitText(state: string, label: string, fallback: string, declared: string): string {
  if (state === 'unknown') return fallback;
  if (state === 'declared') return declared;
  return label;
}

function boundsOf(detail: string | null | undefined): { x: number; y: number; z: number } | null {
  if (!detail) return null;
  try {
    const parsed = JSON.parse(detail) as { sizeX?: number; sizeY?: number; sizeZ?: number };
    if (typeof parsed.sizeX !== 'number' || typeof parsed.sizeY !== 'number' || typeof parsed.sizeZ !== 'number') return null;
    return { x: parsed.sizeX, y: parsed.sizeY, z: parsed.sizeZ };
  } catch {
    return null;
  }
}

function ReferenceViewer({
  assetId, fileName, canDownload, measureMode, onPoint, segments, markers, selectedId,
}: {
  assetId: string; fileName: string; canDownload: boolean; measureMode: boolean;
  onPoint: (point: Vec3) => void; segments: MeasurementSegment[]; markers: Vec3[];
  selectedId: string | null;
}) {
  const { t } = useLang();
  const [geometry, setGeometry] = useState<THREE.BufferGeometry | null>(null);
  const geometryRef = useRef<THREE.BufferGeometry | null>(null);
  const handleRef = useRef<ViewportHandle | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [attempt, setAttempt] = useState(0);
  const [boxVisible, setBoxVisible] = useState(false);
  const [wireframe, setWireframe] = useState(false);
  const parsable = isParsableModel(fileName);
  const webgl = useMemo(() => webglAvailable(), []);

  useEffect(() => {
    setGeometry(null);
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

  useEffect(() => {
    if (!geometry) return;
    const id = window.requestAnimationFrame(() => handleRef.current?.fit());
    return () => window.cancelAnimationFrame(id);
  }, [geometry]);

  const models = useMemo<ViewportModel[] | null>(() => geometry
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
        footer={<span>{t.pmCenterKeyboardHint}</span>}
      >
        <div className="relative h-[44dvh] min-h-[320px] sm:h-[58dvh] sm:min-h-[420px]">
          {!webgl ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwViewerUnavailable} body={t.dwViewerIndependent} detail="WebGL" />
          ) : !canDownload ? (
            <ViewerEmpty icon={VIEWER_ICONS.box} title={t.dwNoDownloadPermission} body={t.pmNoDownload} detail="assets.download" />
          ) : !parsable ? (
            <ViewerEmpty icon={Box} title={t.dwUnsupportedAsset} body={t.dwSelectAsset} detail={fileName} />
          ) : error ? (
            <ViewerEmpty
              icon={TriangleExclamationPoint}
              tone="err"
              title={t.dwLoadFailed}
              body={fileName}
              detail={error instanceof Error ? error.message : undefined}
              actions={<ViewerAction primary icon={RotateCw} label={t.retry} onClick={() => { setError(null); setAttempt((a) => a + 1); }} />}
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
              boxIds={boxVisible ? ['mesh'] : null}
              viewportLabel={fileName}
              measureMode={measureMode}
              onSurfacePoint={onPoint}
              segments={segments}
              markers={markers}
              selectedId={selectedId}
              overlayOnTop
              onHandle={(handle) => { handleRef.current = handle; }}
              gridVisible
              lighting="neutral"
            />
          )}
        </div>
      </ViewerFrame>
    </div>
  );
}

export function PrecisionMeasurementPage() {
  const { t, lang } = useLang();
  const { orgId, caseId, assetId } = useParams();
  const navigate = useNavigate();
  const ws = useApi<Workspace>(
    caseId && assetId ? `/cases/${caseId}/precision-measurements?assetId=${assetId}` : null,
  );
  const data = ws.data;

  const [tool, setTool] = useState<Tool>(null);
  const [pending, setPending] = useState<Vec3[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [name, setName] = useState('');
  const [featureKey, setFeatureKey] = useState('');
  const [note, setNote] = useState('');
  const [tooth, setTooth] = useState('');
  const [saving, setSaving] = useState(false);
  const [actionError, setActionError] = useState<unknown>(null);
  const [section, setSection] = useState<SectionResult | null>(null);
  const [sectionError, setSectionError] = useState<unknown>(null);
  const [sectionBusy, setSectionBusy] = useState(false);
  const [sectionAxis, setSectionAxis] = useState<'x' | 'y' | 'z'>('z');
  const [surfacePath, setSurfacePath] = useState<SurfacePathResult | null>(null);
  const [surfaceBusy, setSurfaceBusy] = useState(false);
  const [surfaceError, setSurfaceError] = useState<unknown>(null);
  const [discardTarget, setDiscardTarget] = useState<{ tool: Tool } | { navigateTo: string } | null>(null);
  const [unitOpen, setUnitOpen] = useState(false);
  const [unitBusy, setUnitBusy] = useState(false);
  const [archiveOpen, setArchiveOpen] = useState(false);
  const [archiveBusy, setArchiveBusy] = useState(false);
  const [compareA, setCompareA] = useState('');
  const [compareB, setCompareB] = useState('');
  const [comparison, setComparison] = useState<Comparison | null>(null);
  const [compareError, setCompareError] = useState<unknown>(null);
  const [compareBusy, setCompareBusy] = useState(false);

  const selected = data?.measurements.find((m) => m.measurementId === selectedId) ?? null;
  const visible = useMemo(() => (data?.measurements ?? []).filter((m) => !m.archived), [data]);

  useEffect(() => {
    if (!selected) return;
    setName(selected.name);
    setFeatureKey(selected.featureKey ?? '');
    setNote(selected.note ?? '');
    setTooth(selected.tooth ?? '');
  }, [selected]);

  useEffect(() => {
    if (!data) return;
    const all = [...data.measurements, ...data.relatedMeasurements];
    if (compareA === '' && all.length > 0) setCompareA(all[0].measurementId);
    if (compareB === '' && all.length > 1) setCompareB(all[1].measurementId);
  }, [data, compareA, compareB]);

  const addPoint = useCallback((point: Vec3) => {
    setActionError(null);
    setPending((current) => {
      const limit = tool === 'angle' || tool === 'section' ? 3 : 2;
      if (current.length >= limit) return [point];
      return [...current, point];
    });
  }, [tool]);

  const applyTool = (next: Tool) => {
    setTool(next);
    setPending([]);
    // Starting a new measurement tool must not inherit the previously
    // selected saved measurement's metadata into the new-measurement form.
    setSelectedId(null);
    setName('');
    setFeatureKey('');
    setNote('');
    setTooth('');
    setActionError(null);
    setSection(null);
    setSectionError(null);
    setSurfacePath(null);
    setSurfaceError(null);
  };

  const startTool = (next: Tool) => {
    if (pending.length > 0) {
      setDiscardTarget({ tool: next });
      return;
    }
    applyTool(next);
  };

  useEffect(() => {
    if (pending.length === 0) return;
    const onBeforeUnload = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', onBeforeUnload);
    return () => window.removeEventListener('beforeunload', onBeforeUnload);
  }, [pending.length]);

  const measureMode = tool === 'distance' || tool === 'angle' || tool === 'surface' || tool === 'section';

  const savedSegments = useMemo<MeasurementSegment[]>(() => {
    const out: MeasurementSegment[] = [];
    for (const m of visible) {
      if (m.type === 'distance' && m.anchors.length >= 2) {
        out.push({ id: m.measurementId, a: m.anchors[0], b: m.anchors[1] });
      } else if (m.type === 'angle' && m.anchors.length >= 3) {
        out.push({ id: `${m.measurementId}-a`, a: m.anchors[0], b: m.anchors[1] });
        out.push({ id: `${m.measurementId}-b`, a: m.anchors[1], b: m.anchors[2] });
      } else if (m.type === 'surface-distance' && (m.path?.length ?? 0) >= 2) {
        for (let i = 0; i < m.path!.length - 1; i++) {
          out.push({ id: `${m.measurementId}-sp-${i}`, a: m.path![i], b: m.path![i + 1] });
        }
      }
    }
    return out;
  }, [visible]);

  const pendingSegments = useMemo<MeasurementSegment[]>(() => {
    if (pending.length < 2) return [];
    if (tool === 'angle' || tool === 'section') {
      const out: MeasurementSegment[] = [{ id: 'pending-a', a: pending[0], b: pending[1] }];
      if (pending.length >= 3) out.push({ id: 'pending-b', a: pending[1], b: pending[2] });
      return out;
    }
    return [{ id: 'pending', a: pending[0], b: pending[1] }];
  }, [pending, tool]);

  const surfacePreviewSegments = useMemo<MeasurementSegment[]>(() => {
    const points = surfacePath?.points ?? [];
    const out: MeasurementSegment[] = [];
    for (let i = 0; i < points.length - 1; i++) out.push({ id: `surface-${i}`, a: points[i], b: points[i + 1] });
    return out;
  }, [surfacePath]);

  const sectionSegments = useMemo<MeasurementSegment[]>(() => (section?.segments ?? []).map((s, i) => ({
    id: `section-${i}`,
    a: { x: s.ax, y: s.ay, z: s.az },
    b: { x: s.bx, y: s.by, z: s.bz },
  })), [section]);

  const sectionMarkers = useMemo<Vec3[]>(() => {
    if (!section || section.segments.length === 0) return [];
    const step = Math.max(1, Math.ceil(section.segments.length / 80));
    const points: Vec3[] = [];
    section.segments.forEach((s, i) => {
      if (i % step !== 0) return;
      points.push({ x: s.ax, y: s.ay, z: s.az });
      points.push({ x: s.bx, y: s.by, z: s.bz });
    });
    return points;
  }, [section]);

  const segments = useMemo(() => [...savedSegments, ...pendingSegments, ...surfacePreviewSegments, ...sectionSegments],
    [savedSegments, pendingSegments, surfacePreviewSegments, sectionSegments]);

  const liveDistance = useMemo(() => (tool === 'distance' && pending.length >= 2 ? distance(pending[0], pending[1]) : null),
    [tool, pending]);
  const liveAngle = useMemo(() => (tool === 'angle' && pending.length >= 3 ? angleAt(pending[0], pending[1], pending[2]) : null),
    [tool, pending]);

  const allMeasurements = useMemo(() => {
    if (!data) return [];
    const byId = new Map<string, MeasurementSummary>();
    for (const m of [...data.measurements, ...data.relatedMeasurements]) byId.set(m.measurementId, m);
    return [...byId.values()];
  }, [data]);

  useEffect(() => {
    if (tool !== 'surface' || !caseId || !assetId || pending.length !== 2) return;
    let cancelled = false;
    setSurfaceBusy(true);
    setSurfaceError(null);
    setSurfacePath(null);
    api<SurfacePathResult>(`/cases/${caseId}/precision-measurements/surface-path`, {
      method: 'POST',
      body: JSON.stringify({
        assetId, ax: pending[0].x, ay: pending[0].y, az: pending[0].z,
        bx: pending[1].x, by: pending[1].y, bz: pending[1].z,
      }),
    })
      .then((result) => { if (!cancelled) setSurfacePath(result); })
      .catch((err: unknown) => { if (!cancelled) setSurfaceError(err); })
      .finally(() => { if (!cancelled) setSurfaceBusy(false); });
    return () => { cancelled = true; };
  }, [tool, caseId, assetId, pending]);

  const refresh = () => { ws.refresh(); };

  async function saveMeasurement(type: 'distance' | 'angle') {
    if (!caseId || !assetId || !data?.canCreate) return;
    const anchors = pending.slice(0, type === 'angle' ? 3 : 2);
    if (anchors.length < (type === 'angle' ? 3 : 2)) return;
    if (type === 'distance' && distance(anchors[0], anchors[1]) <= 1e-12) {
      setActionError(new Error(t.pmPointsMustDiffer));
      return;
    }
    if (type === 'angle' && angleAt(anchors[0], anchors[1], anchors[2]) === null) {
      setActionError(new Error(t.pmAngleDegenerate));
      return;
    }
    setSaving(true);
    setActionError(null);
    try {
      const created = await api<MeasurementSummary>(`/cases/${caseId}/precision-measurements`, {
        method: 'POST',
        body: JSON.stringify({
          type, assetId, name: name.trim() || (type === 'angle' ? t.pmAngle : t.pmDistance),
          note: note.trim() || null,
          featureKey: featureKey.trim() || null, tooth: tooth.trim() || null,
          anchors: anchors.map((p) => ({ x: p.x, y: p.y, z: p.z })),
        }),
      });
      setSelectedId(created.measurementId);
      setPending([]);
      setTool(null);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setSaving(false);
    }
  }

  async function saveSurface() {
    if (!caseId || !assetId || !data?.canCreate || pending.length < 2 || !surfacePath) return;
    setSaving(true);
    setActionError(null);
    try {
      const created = await api<MeasurementSummary>(`/cases/${caseId}/precision-measurements`, {
        method: 'POST',
        body: JSON.stringify({
          type: 'surface-distance', assetId,
          name: name.trim() || t.pmSurfaceDistance,
          note: note.trim() || null,
          featureKey: featureKey.trim() || null, tooth: tooth.trim() || null,
          anchors: pending.slice(0, 2).map((p) => ({ x: p.x, y: p.y, z: p.z })),
        }),
      });
      setSelectedId(created.measurementId);
      setPending([]);
      setSurfacePath(null);
      setTool(null);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setSaving(false);
    }
  }

  async function saveBounds() {
    if (!caseId || !assetId || !data?.canCreate) return;
    setSaving(true);
    setActionError(null);
    try {
      const created = await api<MeasurementSummary>(`/cases/${caseId}/precision-measurements`, {
        method: 'POST',
        body: JSON.stringify({
          type: 'bounds', assetId, name: name.trim() || t.pmBoundsResult,
          note: note.trim() || null,
          featureKey: featureKey.trim() || null, tooth: tooth.trim() || null, anchors: [],
        }),
      });
      setSelectedId(created.measurementId);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setSaving(false);
    }
  }

  async function computeSection() {
    if (!caseId || !assetId || pending.length < 3) return;
    const normal = cross(sub(pending[1], pending[0]), sub(pending[2], pending[0]));
    if (Math.hypot(normal.x, normal.y, normal.z) <= 1e-12) {
      setSectionError(new Error(t.pmSectionCollinear));
      return;
    }
    setSectionBusy(true);
    setSectionError(null);
    try {
      const result = await api<SectionResult>(`/cases/${caseId}/precision-measurements/section`, {
        method: 'POST',
        body: JSON.stringify({
          assetId,
          originX: pending[0].x, originY: pending[0].y, originZ: pending[0].z,
          normalX: normal.x, normalY: normal.y, normalZ: normal.z,
        }),
      });
      setSection(result);
    } catch (err) {
      setSectionError(err);
    } finally {
      setSectionBusy(false);
    }
  }

  async function computeAxisSection() {
    if (!caseId || !assetId) return;
    setSectionBusy(true);
    setSectionError(null);
    try {
      const result = await api<SectionResult>(`/cases/${caseId}/precision-measurements/section-axis`, {
        method: 'POST',
        body: JSON.stringify({ assetId, axis: sectionAxis }),
      });
      setSection(result);
    } catch (err) {
      setSectionError(err);
    } finally {
      setSectionBusy(false);
    }
  }

  async function saveMetadata() {
    if (!caseId || !selected || !data?.canCreate) return;
    setSaving(true);
    setActionError(null);
    try {
      const updated = await api<MeasurementSummary>(`/cases/${caseId}/precision-measurements/${selected.measurementId}`, {
        method: 'PATCH',
        body: JSON.stringify({
          name: name.trim() || null, note: note.trim() || null,
          featureKey: featureKey.trim() || null, tooth: tooth.trim() || null,
        }),
      });
      setSelectedId(updated.measurementId);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setSaving(false);
    }
  }

  async function declareUnit() {
    if (!caseId || !assetId || !data?.canCreate) return;
    setUnitBusy(true);
    setActionError(null);
    try {
      await api(`/cases/${caseId}/precision-measurements/unit-declaration`, {
        method: 'POST',
        body: JSON.stringify({ assetId, unit: 'mm', note: null }),
      });
      setUnitOpen(false);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setUnitBusy(false);
    }
  }

  async function archiveMeasurement() {
    if (!caseId || !selected) return;
    setArchiveBusy(true);
    setActionError(null);
    try {
      await api(`/cases/${caseId}/precision-measurements/${selected.measurementId}/archive`, { method: 'POST' });
      setArchiveOpen(false);
      setSelectedId(null);
      refresh();
    } catch (err) {
      setActionError(err);
    } finally {
      setArchiveBusy(false);
    }
  }

  async function compare() {
    if (!caseId || !compareA || !compareB) return;
    setCompareBusy(true);
    setCompareError(null);
    setComparison(null);
    try {
      const result = await api<Comparison>(`/cases/${caseId}/precision-measurements/compare`, {
        method: 'POST',
        body: JSON.stringify({ earlierId: compareA, laterId: compareB }),
      });
      setComparison(result);
    } catch (err) {
      setCompareError(err);
    } finally {
      setCompareBusy(false);
    }
  }

  if (ws.loading && !data) return <Page title={t.pmTitle}><Skeleton lines={8} /></Page>;
  if (ws.error && !data) return <Page title={t.pmTitle}><ErrorBox error={ws.error} onRetry={refresh} /></Page>;
  if (!data) return <Page title={t.pmTitle}><Empty /></Page>;

  const bounds = selected?.type === 'bounds' ? boundsOf(selected.resultDetailJson) : null;

  return (
    <Page
      title={t.pmTitle}
      eyebrow={(
        <span className="flex items-center gap-2">
          {orgId && caseId ? (
            <Link
              to={`/org/${orgId}/design/${caseId}`}
              className="inline-flex items-center gap-1 hover:underline"
              onClick={(event) => {
                if (pending.length > 0) {
                  event.preventDefault();
                  setDiscardTarget({ navigateTo: `/org/${orgId}/design/${caseId}` });
                }
              }}
            >
              <BackArrow /> {t.pmBackToCase}
            </Link>
          ) : null}
        </span>
      )}
      description={t.pmSubtitle}
      actions={(
        <div className="flex flex-wrap items-center gap-2">
          <Pill tone={data.unitState === 'declared' ? 'info' : 'warn'}>
            {data.unitState === 'declared' ? t.pmDeclaredMillimetres : t.pmRawUnits}
          </Pill>
          <Pill tone="info">v{data.version}</Pill>
          {data.superseded ? <Pill tone="warn">{t.pmSuperseded}</Pill> : null}
        </div>
      )}
    >
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_24rem]">
        <div className="min-w-0 flex flex-col gap-4">
          <Section title={t.pmSource} hint={t.pmServerSupported}>
            <div className="grid gap-2 text-xs sm:grid-cols-2 lg:grid-cols-4">
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                <p className="st-faint">{t.pmAsset}</p>
                <p className="mt-0.5 break-words font-semibold">{data.fileName}</p>
              </div>
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                <p className="st-faint">{t.pmVersion}</p>
                <p className="tnum mt-0.5 font-semibold" dir="ltr">v{data.version} · {data.sha256.slice(0, 12)}…</p>
              </div>
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                <p className="st-faint">{t.pmUnitState}</p>
                <p className="mt-0.5 font-semibold">
                  {data.unitState === 'declared' ? t.pmDeclaredMillimetres : t.pmRawUnits}
                </p>
              </div>
              <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5">
                <p className="st-faint">{t.pmCoordinateSpace}</p>
                <p className="mt-0.5 font-semibold">{t.pmMeshLocal}</p>
              </div>
            </div>
            {data.unitState === 'declared' ? (
              <div className="mt-2 rounded-[var(--r-sm)] bg-[var(--info-soft)] px-3 py-2 text-xs text-[var(--info)]">
                <p>{t.pmDeclaredUnitsBody}</p>
                {data.unitDeclaration ? (
                  <p className="tnum mt-1 opacity-80" dir="ltr">
                    {data.unitDeclaration.unit} · v{data.unitDeclaration.assetVersion} · {formatDateTime(data.unitDeclaration.declaredAtUtc, lang)}
                  </p>
                ) : null}
              </div>
            ) : (
              <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--warn-soft)] px-3 py-2 text-xs text-[var(--warn)]">
                {t.pmRawUnitsBody}
              </p>
            )}
            {!data.unitDeclaration && data.canCreate ? (
              <div className="mt-2">
                <SecondaryButton onClick={() => setUnitOpen(true)}>{t.pmDeclareMillimetres}</SecondaryButton>
                <p className="mt-1 text-[0.68rem] st-faint">{t.pmDeclareMillimetresHint}</p>
              </div>
            ) : null}
            <p className="mt-1.5 text-[0.68rem] st-faint">{t.pmDecimalsNotice}</p>
          </Section>

          <div className="grid gap-3 lg:grid-cols-[11.5rem_minmax(0,1fr)]">
            <div className="hidden flex-col gap-1.5 sm:flex" role="group" aria-label={t.pmTools}>
              <p className="eyebrow" aria-hidden>{t.pmTools}</p>
              <div className="flex flex-col gap-0.5 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] p-1 shadow-[var(--shadow-1)]">
                <ViewerToolLight className="w-full justify-start" icon={Ruler} label={t.pmDistance} active={tool === 'distance'} onClick={() => startTool('distance')} />
                <ViewerToolLight className="w-full justify-start" icon={Triangle} label={t.pmAngle} active={tool === 'angle'} onClick={() => startTool('angle')} />
                <ViewerToolLight className="w-full justify-start" icon={Spline} label={t.pmSurfaceDistance} active={tool === 'surface'} onClick={() => startTool('surface')} />
                <ViewerToolLight className="w-full justify-start" icon={Box} label={t.pmBounds} active={tool === 'bounds'} onClick={() => startTool('bounds')} />
                <ViewerToolLight className="w-full justify-start" icon={Layers} label={t.pmSection} active={tool === 'section'} onClick={() => startTool('section')} />
              </div>
              <p className="mt-1 text-[0.68rem] st-faint">{t.pmUnavailableTitle}</p>
              <p className="text-[0.68rem] st-faint">{t.pmUnavailableBody}</p>
            </div>

            <div className="min-w-0 flex flex-col gap-3">
              <div className="hidden sm:block">
                <ReferenceViewer
                  assetId={data.assetId}
                  fileName={data.fileName}
                  canDownload={data.canDownload}
                  measureMode={measureMode}
                  onPoint={addPoint}
                  segments={segments}
                  markers={[...pending, ...sectionMarkers]}
                  selectedId={selectedId}
                />
              </div>
              <p className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] p-2.5 text-xs st-mute sm:hidden">
                {t.pmMobileNotice}
              </p>

              {/* Point picking needs the desktop viewport; mobile keeps history + details (see notice above). */}
              <div className="hidden sm:block">
              <Section title={tool ? t.pmLiveResult : t.pmTools} hint={
                tool === 'distance' ? t.pmDistanceHint :
                tool === 'angle' ? t.pmAngleHint :
                tool === 'section' ? t.pmSectionHint :
                tool === 'bounds' ? t.pmBoundsHint : t.pmEmptyDetail
              }>
                {measureMode ? (
                  <div className="flex flex-col gap-2">
                    <p className="text-xs st-mute">
                      {t.pmPickStep.replace('{n}', String(Math.min(pending.length + 1, tool === 'angle' || tool === 'section' ? 3 : 2)))
                        .replace('{total}', tool === 'angle' || tool === 'section' ? '3' : '2')}
                    </p>
                    <ol className="flex flex-wrap gap-1.5">
                      {pending.map((p, i) => (
                        <li key={i} dir="ltr">
                          <DataReadout
                            label={t.pmPoint.replace('{n}', String(i + 1))}
                            value={`${fmt(p.x)}, ${fmt(p.y)}, ${fmt(p.z)}`}
                          />
                        </li>
                      ))}
                    </ol>
                    <div className="flex flex-wrap gap-1.5">
                      <SecondaryButton disabled={pending.length === 0} onClick={() => setPending((p) => p.slice(0, -1))}>{t.pmUndoPoint}</SecondaryButton>
                      <SecondaryButton disabled={pending.length === 0} onClick={() => setPending([])}>{t.pmClearPoints}</SecondaryButton>
                    </div>
                    {liveDistance !== null ? (
                      <div className="flex flex-wrap gap-1.5">
                        <DataReadout
                          label={tool === 'surface' ? t.pmSurfaceDistance : t.pmDistance}
                          value={fmt(liveDistance)}
                          unit={unitText(data.unitState, data.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}
                        />
                      </div>
                    ) : null}
                    {liveAngle !== null ? (
                      <div className="flex flex-wrap gap-1.5">
                        <DataReadout label={t.pmAngle} value={fmt(liveAngle, 2)} unit="°" />
                      </div>
                    ) : null}
                    {liveAngle === null && tool === 'angle' && pending.length >= 3 ? (
                      <p className="text-xs text-[var(--err)]">{t.pmAngleDegenerate}</p>
                    ) : null}

                    {tool === 'surface' ? (
                      <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5 text-xs">
                        {surfaceBusy ? <p className="st-mute">{t.loading}</p> : null}
                        {surfaceError ? <ErrorBox error={surfaceError} /> : null}
                        {surfacePath ? (
                          <div className="flex flex-col gap-1">
                            <DataReadout
                              label={t.pmSurfaceDistance}
                              value={fmt(surfacePath.length)}
                              unit={unitText(surfacePath.unitState, surfacePath.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}
                            />
                            <p className="text-[0.68rem] st-mute">{t.pmSurfacePathNotice}</p>
                            {surfacePath.startProjectedToNearestVertex || surfacePath.endProjectedToNearestVertex ? (
                              <p className="text-[0.68rem] text-[var(--warn)]">{t.pmSurfaceProjected}</p>
                            ) : null}
                          </div>
                        ) : null}
                      </div>
                    ) : null}

                    {tool === 'section' ? (
                      <div className="flex flex-col gap-2">
                        <div className="flex flex-wrap items-end gap-2">
                          <label className="text-xs font-semibold">
                            {t.pmSectionAxis}
                            <Select className="ms-2 inline-block w-20" value={sectionAxis}
                              onChange={(e) => setSectionAxis(e.target.value as 'x' | 'y' | 'z')}>
                              <option value="x">X</option>
                              <option value="y">Y</option>
                              <option value="z">Z</option>
                            </Select>
                          </label>
                          <Button disabled={sectionBusy} onClick={() => void computeAxisSection()}>
                            {sectionBusy ? t.saving : t.pmSectionAxisCompute}
                          </Button>
                        </div>
                        <p className="text-[0.68rem] st-faint">{t.pmSectionAxisNotice}</p>
                        <div className="flex flex-wrap items-center gap-2">
                          <Button disabled={pending.length < 3 || sectionBusy} onClick={() => void computeSection()}>
                            {sectionBusy ? t.saving : t.pmSectionCompute}
                          </Button>
                          {section ? <SecondaryButton onClick={() => setSection(null)}>{t.pmSectionClear}</SecondaryButton> : null}
                        </div>
                      </div>
                    ) : null}

                    {tool === 'distance' || tool === 'angle' || tool === 'surface' ? (
                      <div className="grid gap-2 sm:grid-cols-2">
                        <Field label={t.pmMeasurementName}>
                          <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                            maxLength={80} value={name} onChange={(e) => setName(e.target.value)} placeholder={t.pmMeasurementNamePlaceholder} />
                        </Field>
                        <Field label={t.pmFeatureKey}>
                          <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                            maxLength={80} value={featureKey} onChange={(e) => setFeatureKey(e.target.value)} />
                        </Field>
                        <Field label={t.pmTooth}>
                          <input className="tnum w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                            maxLength={8} dir="ltr" value={tooth} onChange={(e) => setTooth(e.target.value)} placeholder="11" />
                        </Field>
                        <Field label={t.pmNote}>
                          <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                            maxLength={2000} value={note} onChange={(e) => setNote(e.target.value)} placeholder={t.pmNotePlaceholder} />
                        </Field>
                      </div>
                    ) : null}

                    {tool === 'distance' || tool === 'angle' || tool === 'surface' ? (
                      <div className="flex flex-wrap items-center gap-2">
                        {tool === 'surface' ? (
                          <Button disabled={saving || !surfacePath || !data.canCreate}
                            onClick={() => void saveSurface()}>
                            {saving ? t.saving : t.pmSaveMeasurement}
                          </Button>
                        ) : (
                          <Button disabled={saving || pending.length < (tool === 'angle' ? 3 : 2) || !data.canCreate}
                            onClick={() => void saveMeasurement(tool === 'angle' ? 'angle' : 'distance')}>
                            {saving ? t.saving : t.pmSaveMeasurement}
                          </Button>
                        )}
                        {!data.canCreate ? <span className="text-xs st-mute">{t.pmNoCreate}</span> : null}
                      </div>
                    ) : null}
                  </div>
                ) : tool === 'bounds' ? (
                  <div className="flex flex-col gap-2">
                    <p className="text-xs st-mute">{t.pmBoundsHint}</p>
                    <Field label={t.pmMeasurementName}>
                      <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                        maxLength={80} value={name} onChange={(e) => setName(e.target.value)} placeholder={t.pmBoundsResult} />
                    </Field>
                    <Button disabled={saving || !data.canCreate} onClick={() => void saveBounds()}>
                      {saving ? t.saving : t.pmSaveMeasurement}
                    </Button>
                    {!data.canCreate ? <span className="text-xs st-mute">{t.pmNoCreate}</span> : null}
                  </div>
                ) : null}

                {actionError ? <div className="mt-2"><ErrorBox error={actionError} /></div> : null}
              </Section>
              </div>

              {section ? (
                <Section title={t.pmSectionResult} hint={t.pmSectionNotice}>
                  <div className="flex flex-wrap gap-1.5">
                    <DataReadout label={t.pmSectionSegments} value={section.segmentCount} />
                    <DataReadout
                      label={t.pmSectionLength}
                      value={fmt(section.totalLength)}
                      unit={unitText(data.unitState, data.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}
                    />
                  </div>
                  {section.truncated ? <p className="mt-1.5 text-xs text-[var(--warn)]">{t.pmSectionTruncated}</p> : null}
                  <p className="mt-2 text-[0.68rem] st-faint">{t.pmSectionProfileHint}</p>
                  <SectionProfile section={section} />
                </Section>
              ) : null}
              {sectionError ? <ErrorBox error={sectionError} /> : null}
            </div>
          </div>
        </div>

        <aside className="flex min-w-0 flex-col gap-4">
          <Section title={t.pmHistory} hint={`v${data.version}`}>
            {data.measurements.length === 0 ? <Empty>{t.pmNoMeasurement}</Empty> : (
              <ul className="flex max-h-[22rem] flex-col gap-1.5 overflow-y-auto pe-1">
                {data.measurements.map((m) => (
                  <li key={m.measurementId}>
                    <button type="button" onClick={() => setSelectedId(m.measurementId)}
                      aria-pressed={selectedId === m.measurementId}
                      className={`w-full rounded-[var(--r-sm)] border px-2.5 py-2 text-start text-xs transition-colors ${selectedId === m.measurementId ? 'border-[var(--accent)] bg-[var(--accent-soft)]' : 'border-[var(--border)] hover:bg-[var(--surface-tint)]'}`}>
                      <span className="flex items-center justify-between gap-2">
                        <span className="truncate font-semibold">{m.name}</span>
                        <span className="flex shrink-0 gap-1">
                          {m.archived ? <Pill tone="mute">{t.pmArchived}</Pill> : null}
                          {m.stale ? <Pill tone="err">{t.pmStale}</Pill> : null}
                          {m.superseded ? <Pill tone="warn">{t.pmSuperseded}</Pill> : null}
                        </span>
                      </span>
                      <span className="mt-1 flex flex-wrap items-center justify-between gap-1">
                        <DataReadout
                          value={m.type === 'angle'
                            ? fmt(m.resultValue, 2)
                            : fmt(m.resultValue)}
                          unit={m.type === 'angle'
                            ? '°'
                            : m.type === 'bounds'
                              ? `${t.pmDiagonalShort} ${unitText(m.unitState, m.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}`
                              : unitText(m.unitState, m.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}
                        />
                        <span className="font-mono text-[0.66rem] tabular-nums st-faint" dir="ltr">v{m.assetVersion ?? '—'}</span>
                      </span>
                      <span className="mt-0.5 block text-[0.65rem] st-faint">{formatDateTime(m.createdAtUtc, lang)}</span>
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </Section>

          {selected ? (
            <Section title={t.pmProvenance} hint={selected.type}>
              <dl className="grid grid-cols-2 gap-x-3 gap-y-1.5 text-xs">
                <dt className="st-faint">{t.pmMethod}</dt><dd className="tnum break-all" dir="ltr">{selected.method}</dd>
                <dt className="st-faint">{t.pmAlgorithm}</dt><dd className="tnum" dir="ltr">{selected.algorithmVersion ?? '—'}</dd>
                <dt className="st-faint">{t.pmCoordinateSpace}</dt><dd>{selected.coordinateSpace}</dd>
                <dt className="st-faint">{t.pmUnitState}</dt><dd>{unitText(selected.unitState, selected.unitLabel, t.pmRawUnits, t.pmDeclaredMillimetres)}</dd>
                <dt className="st-faint">{t.pmVersion}</dt><dd className="tnum" dir="ltr">v{selected.assetVersion ?? '—'}</dd>
                <dt className="st-faint">{t.pmCreatedAt}</dt><dd>{formatDateTime(selected.createdAtUtc, lang)}</dd>
                <dt className="st-faint">{t.pmCreatedBy}</dt><dd className="tnum break-all" dir="ltr">{selected.createdByMembershipId.slice(0, 8)}…</dd>
              </dl>
              <p className="tnum mt-2 break-all rounded-[3px] bg-[var(--bg)] px-2 py-1 text-[0.65rem] st-mute" dir="ltr">
                SHA-256 {selected.sourceSha256 ?? '—'}
              </p>
              {selected.stale ? <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--err-soft)] px-2.5 py-2 text-xs text-[var(--err)]">{t.pmStaleBody}</p> : null}
              {selected.superseded ? <p className="mt-2 rounded-[var(--r-sm)] bg-[var(--warn-soft)] px-2.5 py-2 text-xs text-[var(--warn)]">{t.pmSupersededBody}</p> : null}

              {selected.anchors.length > 0 ? (
                <div className="mt-2">
                  <p className="eyebrow">{t.pmAnchors}</p>
                  <ul className="mt-1 flex flex-col gap-1">
                    {selected.anchors.map((a, i) => (
                      <li key={i} dir="ltr">
                        <DataReadout
                          label={t.pmPoint.replace('{n}', String(i + 1))}
                          value={`${a.x.toFixed(6)}, ${a.y.toFixed(6)}, ${a.z.toFixed(6)}`}
                        />
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}

              {selected.type === 'bounds' && bounds ? (
                <div className="mt-2 flex flex-wrap gap-1.5">
                  {(['x', 'y', 'z'] as const).map((axis) => (
                    <DataReadout key={axis} label={axis.toUpperCase()} value={fmt(bounds[axis])} />
                  ))}
                </div>
              ) : null}

              {data.canCreate ? (
                <div className="mt-3 flex flex-col gap-2 border-t border-[var(--border)] pt-3">
                  <Field label={t.pmMeasurementName}>
                    <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                      maxLength={80} value={name} onChange={(e) => setName(e.target.value)} />
                  </Field>
                  <Field label={t.pmFeatureKey}>
                    <input className="w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                      maxLength={80} value={featureKey} onChange={(e) => setFeatureKey(e.target.value)} />
                    <p className="mt-1 text-[0.65rem] st-faint">{t.pmFeatureKeyHint}</p>
                  </Field>
                  <Field label={t.pmNote}>
                    <TextArea rows={2} maxLength={2000} value={note} onChange={(e) => setNote(e.target.value)} />
                  </Field>
                  <Field label={t.pmTooth}>
                    <input className="tnum w-24 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1.5 text-xs"
                      maxLength={8} dir="ltr" value={tooth} onChange={(e) => setTooth(e.target.value)} />
                  </Field>
                  <div className="flex flex-wrap gap-1.5">
                    <Button disabled={saving || selected.archived} onClick={() => void saveMetadata()}>{t.save}</Button>
                    <SecondaryButton disabled={saving || selected.archived} onClick={() => setArchiveOpen(true)}>{t.pmArchive}</SecondaryButton>
                  </div>
                </div>
              ) : null}
            </Section>
          ) : null}

          <Section title={t.pmCompare} hint={t.pmCompareNeedsKey}>
            {allMeasurements.length < 2 ? <p className="text-xs st-mute">{t.pmNoMeasurement}</p> : (
              <div className="flex flex-col gap-2">
                <label className="text-xs font-semibold">
                  {t.pmCompareBase}
                  <Select className="mt-1 w-full" value={compareA} onChange={(e) => { setCompareA(e.target.value); setComparison(null); }}>
                    {allMeasurements.map((m) => <option key={m.measurementId} value={m.measurementId}>{m.name} (v{m.assetVersion ?? '—'}){m.assetId !== data.assetId ? ` · ${m.assetFileName}` : ''}</option>)}
                  </Select>
                </label>
                <label className="text-xs font-semibold">
                  {t.pmCompareWith}
                  <Select className="mt-1 w-full" value={compareB} onChange={(e) => { setCompareB(e.target.value); setComparison(null); }}>
                    {allMeasurements.map((m) => <option key={m.measurementId} value={m.measurementId}>{m.name} (v{m.assetVersion ?? '—'}){m.assetId !== data.assetId ? ` · ${m.assetFileName}` : ''}</option>)}
                  </Select>
                </label>
                <Button disabled={compareBusy || compareA === compareB} onClick={() => void compare()}>
                  {t.pmCompareAction}
                </Button>
                {compareError ? <ErrorBox error={compareError} /> : null}
                {comparison ? (
                  <div className="rounded-[var(--r-sm)] border border-[var(--border)] p-2.5 text-xs">
                    <div className="grid grid-cols-3 gap-1.5 text-center">
                      <div><p className="st-faint">{t.pmEarlier}</p><p className="tnum font-semibold" dir="ltr">{fmt(comparison.earlierValue)}</p></div>
                      <div><p className="st-faint">{t.pmLater}</p><p className="tnum font-semibold" dir="ltr">{fmt(comparison.laterValue)}</p></div>
                      <div><p className="st-faint">{t.pmDifference}</p><p className="tnum font-semibold" dir="ltr">{comparison.difference >= 0 ? '+' : ''}{fmt(comparison.difference)}</p></div>
                    </div>
                    {comparison.relativeDifference !== null && comparison.relativeDifference !== undefined ? (
                      <p className="tnum mt-1.5" dir="ltr">{t.pmRelative}: {(comparison.relativeDifference * 100).toFixed(2)}%</p>
                    ) : null}
                    <p className="mt-1.5 text-[0.68rem] st-faint">{comparison.note} {t.pmComparisonProvenance}</p>
                  </div>
                ) : null}
              </div>
            )}
          </Section>
        </aside>
      </div>

      {unitOpen ? (
        <ConfirmDialog
          title={t.pmDeclareMillimetres}
          body={<p className="text-sm st-mute">{t.pmDeclareMillimetresBody}</p>}
          confirmLabel={t.pmDeclareMillimetres}
          cancelLabel={t.cancel}
          danger={false}
          busy={unitBusy}
          onConfirm={() => void declareUnit()}
          onCancel={() => setUnitOpen(false)}
        />
      ) : null}
      {archiveOpen ? (
        <ConfirmDialog
          title={t.pmArchiveConfirmTitle}
          body={<p className="text-sm st-mute">{t.pmArchiveConfirmBody}</p>}
          confirmLabel={t.pmArchiveConfirm}
          cancelLabel={t.cancel}
          busy={archiveBusy}
          onConfirm={() => void archiveMeasurement()}
          onCancel={() => setArchiveOpen(false)}
        />
      ) : null}
      {discardTarget ? (
        <ConfirmDialog
          title={t.pmUnsavedTitle}
          body={<p className="text-sm st-mute">{t.pmUnsavedBody}</p>}
          confirmLabel={t.discard}
          cancelLabel={t.cancel}
          onConfirm={() => {
            const target = discardTarget;
            setDiscardTarget(null);
            if ('navigateTo' in target) navigate(target.navigateTo);
            else applyTool(target.tool);
          }}
          onCancel={() => setDiscardTarget(null)}
        />
      ) : null}
    </Page>
  );
}
