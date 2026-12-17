// Digital Studio: case-linked 3D workspace (viewer + toolbar + case assets + measurements).
// Honest states only:
//   * CASE ASSET — a real file from the case's M07 attachments, downloaded through the authorized
//     API and parsed in-browser; geometry stats are computed from that mesh.
//   * SAMPLE — bundled geometry for viewer verification, never a patient case.
//   * LOCAL — in-browser preview of a local file, never uploaded.
// Measurements are only saved for a case asset (they need a case + asset identity) and the server
// recomputes the distance; the unit is shown as "unit" unless the operator asserts millimetres.
// Angles and pins are browser-local annotations (never case data); view preferences are
// browser-local too. Transforms are visual-only: the stored asset never changes.

import { Component, Fragment, Suspense, useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { ErrorInfo, ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import * as THREE from 'three';
import { STLLoader } from 'three/examples/jsm/loaders/STLLoader.js';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { PLYLoader } from 'three/examples/jsm/loaders/PLYLoader.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { ThreeMFLoader } from 'three/examples/jsm/loaders/3MFLoader.js';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { useLang, tx, type Lang } from '../i18n/lang';
import { formatCount, formatDateTime } from '../i18n/format';
import { auditActionLabel } from '../i18n/eventLabels';
import { ErrorBox, Loading, Page, Pill, SecondaryButton, Skeleton, StatusText } from '../components/ui';
import { useApi } from '../components/useApi';
import { useTheme } from '../theme/theme';
import { ModelViewport, ViewerFallback, webglAvailable } from '../studio/ModelViewport';
import type { MeasurementSegment, Vec3, ViewportHandle, ViewPreset, ViewportModel, RenderMode, LightPreset } from '../studio/ModelViewport';
import { FORMATS, formatOf, isParsableModel } from '../studio/formats';
import { analyzeMesh, angleAt, BOUNDARY_EDGE_VERTEX_CAP, chainLength, closedVolume, connectedComponents, faceArea, shellCount, totalArea, weldedTopology } from '../studio/meshAnalysis';
import { circumcircle, kabsch, sampledDeviation } from '../studio/alignment';
import type { RigidTransform } from '../studio/alignment';
import { formatExtents, largestExtent, normalizeExtents } from '../studio/dimensions';
import { api, apiDownload } from '../api/client';
import {
  ArrowDown, ArrowLeft, ArrowRight, ArrowUp, Box, Camera, Circle, Crosshair, Eye, EyeOff,
  MapPin, Maximize2, Minimize2, Power, RotateCcw, Ruler, Square, SquareDashed, Triangle, Upload, Waypoints,
  type LucideIcon,
} from 'lucide-react';
import {
  DataReadout, VIEWER_ICONS, ViewerAction, ViewerEmpty, ViewerReadout, ViewerTool, ViewerToolGroup,
  ViewerToolLight, ViewerToolStrip, ViewerToolStripGroup,
} from '../studio/ViewerChrome';

class StudioErrorBoundary extends Component<
  { children: ReactNode; fallback: string; title: string; body: string; retryLabel: string },
  { failed: unknown; attempt: number }
> {
  state = { failed: null as unknown, attempt: 0 };
  static getDerivedStateFromError(error: unknown) {
    return { failed: error };
  }
  componentDidCatch(error: unknown, info: ErrorInfo) {
    // The viewer is the only surface that can lose the WebGL context or a mesh
    // parse mid-session. Log the component stack once, with no case or token
    // data, so an operator can tell a driver problem from a data problem.
    console.error('[studio] 3D viewport crashed', error, info.componentStack);
  }
  retry = () => {
    // Remount the subtree: a fresh WebGL context and a fresh data load, instead
    // of asking the user to reload the whole page and lose the case context.
    this.setState((s) => ({ failed: null, attempt: s.attempt + 1 }));
  };
  render() {
    if (this.state.failed) {
      return (
        <ViewerFallback
          title={this.props.title}
          body={this.props.body}
          reason={this.state.failed instanceof Error ? this.state.failed.message : this.props.fallback}
          onRetry={this.retry}
          retryLabel={this.props.retryLabel}
        />
      );
    }
    return <Fragment key={this.state.attempt}>{this.props.children}</Fragment>;
  }
}

interface CaseNote {
  caseNoteId: string;
  authorMembershipId: string;
  body: string;
  createdAtUtc: string;
  kind: string;
  replyToNoteId?: string | null;
  attachmentAssetId?: string | null;
}

interface Attachment {
  assetId: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  createdAtUtc: string;
  version?: number | null;
  supersedesAssetId?: string | null;
  /** Batch106: scan role assigned to this case↔asset link (null = unassigned). */
  role?: string | null;
}

interface CaseContext {
  caseId: string;
  caseNumber: string;
  patientRef: string;
  status: string;
}

interface Measurement {
  measurementId: string;
  caseId: string;
  assetId: string;
  label: string;
  tooth?: string | null;
  a: Vec3;
  b: Vec3;
  distanceModelUnits: number;
  scaleIsMillimetres: boolean;
  createdAtUtc: string;
}

type ModelKind = 'sample' | 'local' | 'case';

interface LoadedModel {
  id: string;
  name: string;
  kind: ModelKind;
  assetId?: string;
  assetVersion?: number | null;
  sizeBytes: number;
  geometry: THREE.BufferGeometry;
  visible: boolean;
  color: number;
  opacity: number;
  renderMode: RenderMode;
  position: Vec3;
  rotationY: number;
  rotationX: number;
  /** Batch79: import metadata (provenance + duplicate detection). */
  importedAtUtc: string;
  sha256?: string | null;
  preflight?: ModelPreflight | null;
  /** Batch79: scene organization. */
  collectionId?: string | null;
  locked?: boolean;
  /** Batch106: scan role from the case↔asset link (null = unassigned). Local models never have one. */
  role?: string | null;
  scaleFactor?: number;
  scaleUnit?: string | null;
  scaleConfirmed?: boolean;
  /** Batch79 3D-31: full orientation from manual alignment (viewport). */
  quaternion?: [number, number, number, number];
}

interface ModelPreflight {
  format: string;
  triangles: number;
  vertices: number;
  dims: [number, number, number];
  degenerate: number;
  boundaryEdges: number | null;
  /** warnings vs fatal: parse failures never reach here (fatal = load error). */
  warnings: string[];
}

interface ModelCollection {
  id: string;
  name: string;
}

interface ImportJob {
  id: string;
  file: File;
  status: 'queued' | 'active' | 'done' | 'error';
  error?: string | null;
}

interface LocalAngle {
  id: string;
  label: string;
  a: Vec3;
  b: Vec3;
  c: Vec3;
  degrees: number;
  /** Batch79: annotation layer id. */
  layerId?: string | null;
}

interface LocalPin {
  id: string;
  note: string;
  point: Vec3;
  /** Batch79: annotation layer id (defaults to 'default' for legacy pins). */
  layerId?: string | null;
}

interface SceneSnapshot {
  visuals: Record<string, { visible: boolean; color: number; opacity: number; renderMode: RenderMode; position: Vec3; rotationY: number; rotationX: number; quaternion?: [number, number, number, number]; scaleFactor?: number; locked?: boolean; collectionId?: string | null }>;
  section: { on: boolean; at: number; axis: 'x' | 'y' | 'z'; flip: boolean };
  pins: LocalPin[];
  angles: LocalAngle[];
}

/** In-browser preview cap: a parsed mesh bigger than this is refused with a message. */
const LOCAL_PREVIEW_MAX_BYTES = 100 * 1024 * 1024;
const MAX_CHAIN_POINTS = 24;
const HISTORY_CAP = 50;
const PREFS_KEY = 'dl.studio.prefs.v1';
const ANNOTATIONS_KEY = 'dl.studio.annotations.v1';
/** Batch79: all review-workspace stores are browser-local (labeled in UI). */
const VIEWPOINTS_KEY = 'dl.studio.viewpoints.v1';
const SNAPSHOTS_KEY = 'dl.studio.snapshots.v1';
const SESSIONS_KEY = 'dl.studio.sessions.v1';
const LAYERS_KEY = 'dl.studio.layers.v1';

const MAT_PRESETS: { id: string; labelKey: 'matNeutral' | 'matInspection' | 'matModelBlue' | 'matWax'; hex: number }[] = [
  { id: 'neutral', labelKey: 'matNeutral', hex: 0xe8e4dc },
  { id: 'inspection', labelKey: 'matInspection', hex: 0x7e8a99 },
  { id: 'blue', labelKey: 'matModelBlue', hex: 0x4a7fb5 },
  { id: 'wax', labelKey: 'matWax', hex: 0xa63d40 },
];

function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

/** Batch106: scan-role vocabulary mirrors the server allowlist
 * (`AssetScanRole.All`); the server re-validates every value. */
const SCAN_ROLES = [
  'upper-arch', 'lower-arch', 'antagonist', 'bite-registration',
  'prepared-tooth', 'pre-operative', 'implant-scan-body', 'gingival',
  'die', 'model-scan', 'wax-up', 'existing-restoration', 'reference',
] as const;

type ScanRole = (typeof SCAN_ROLES)[number];

const SCAN_ROLE_LABEL_KEY: Record<ScanRole, string> = {
  'upper-arch': 'scanRoleUpperArch',
  'lower-arch': 'scanRoleLowerArch',
  'antagonist': 'scanRoleAntagonist',
  'bite-registration': 'scanRoleBiteRegistration',
  'prepared-tooth': 'scanRolePreparedTooth',
  'pre-operative': 'scanRolePreOperative',
  'implant-scan-body': 'scanRoleImplantScanBody',
  'gingival': 'scanRoleGingival',
  'die': 'scanRoleDie',
  'model-scan': 'scanRoleModelScan',
  'wax-up': 'scanRoleWaxUp',
  'existing-restoration': 'scanRoleExistingRestoration',
  'reference': 'scanRoleReference',
};

function scanRoleLabel(t: Record<string, string>, role: string | null | undefined): string {
  if (!role) return t.scanRoleUnassigned;
  const key = (SCAN_ROLE_LABEL_KEY as Record<string, string>)[role];
  return (key && t[key]) || role;
}

function unitLabel(mm: boolean, modelUnits: string): string {
  return mm ? 'mm' : modelUnits;
}

function readJson<T>(key: string): T | null {
  try {
    const raw = window.localStorage.getItem(key);
    if (!raw) return null;
    return JSON.parse(raw) as T;
  } catch {
    return null;
  }
}

function writeJson(key: string, value: unknown): void {
  try {
    window.localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Storage full or unavailable: preferences simply do not persist.
  }
}

function newId(prefix: string): string {
  return `${prefix}-${Date.now().toString(36)}-${Math.floor(Math.random() * 0xffff).toString(36)}`;
}

function matrixOf(m: LoadedModel): string[] {
  const obj = new THREE.Object3D();
  obj.position.set(m.position.x, m.position.y, m.position.z);
  if (m.quaternion) obj.quaternion.set(m.quaternion[0], m.quaternion[1], m.quaternion[2], m.quaternion[3]);
  else obj.rotation.set(m.rotationX, m.rotationY, 0);
  obj.scale.setScalar(m.scaleFactor ?? 1);
  obj.updateMatrix();
  return [...obj.matrix.elements].map((v) => (Math.abs(v) < 1e-12 ? 0 : v).toFixed(3));
}

function ComparePane({ model, label, preset, onHandle, fill = false }: {
  model: ViewportModel;
  label: string;
  preset?: ViewPreset;
  onHandle?: (handle: ViewportHandle | null) => void;
  /** Split/three-view panes fill their grid cell instead of forcing a fixed dvh height. */
  fill?: boolean;
}) {
  const handleRef = useRef<ViewportHandle | null>(null);
  useEffect(() => {
    handleRef.current?.fit();
    if (preset) handleRef.current?.setPreset(preset);
  }, [model.id, model.geometry, preset]);
  return (
    <div className={`flex min-w-0 flex-col overflow-hidden rounded-[var(--r-md)] border border-[var(--border-strong)] bg-[#0c0f12] ${
      fill ? 'h-full min-h-0' : 'min-h-[280px]'
    }`}>
      <p className="truncate border-b border-white/10 px-3 py-1.5 text-xs font-semibold text-white">{label}</p>
      <div className={fill ? 'min-h-0 w-full flex-1' : 'h-[52dvh] w-full lg:h-[60dvh]'}>
        <ModelViewport
          geometry={null}
          models={[model]}
          viewportLabel={label}
          onHandle={(h) => {
            handleRef.current = h;
            onHandle?.(h);
          }}
        />
      </div>
    </div>
  );
}

/** Batch79 3D-06/07/08/09/10: hierarchical model card — collection
 *  assignment, multi-select checkbox, transform lock, per-model scale
 *  (uniform scene scale; source geometry untouched), mesh-part note. */
/** Batch80: asset-anchored review notes. Reuses case notes (Message /
 *  Decision kinds) with AttachmentAssetId preset to the loaded model:
 *  no new domain, append-only, same authorization as CaseDetail notes.
 *  Replies thread one level via replyToNoteId. */
function ReviewNotesPanel({ caseId, assetId, orgId }: { caseId: string; assetId: string; orgId: string }) {
  const { t, lang } = useLang();
  const notes = useApi<CaseNote[]>(`/cases/${caseId}/notes`);
  const roster = useApi<{ membershipId: string; userName: string }[]>(`/orgs/${orgId}/members`);
  const [body, setBody] = useState('');
  const [kind, setKind] = useState<'Message' | 'Decision'>('Message');
  const [replyTo, setReplyTo] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<unknown>(null);
  const memberName = (id: string) =>
    (roster.data ?? []).find((m) => m.membershipId === id)?.userName ?? id.slice(0, 8);
  const mine = (notes.data ?? []).filter((n) => n.attachmentAssetId === assetId);

  async function post() {
    const text = body.trim();
    if (!text || text.length > 2000 || busy) return;
    setBusy(true);
    setSubmitError(null);
    try {
      await api(`/cases/${caseId}/notes`, {
        method: 'POST',
        body: JSON.stringify({ body: text, kind, replyToNoteId: replyTo, attachmentAssetId: assetId }),
      });
      setBody('');
      setReplyTo(null);
      notes.refresh();
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
      <h2 className="mb-2 text-sm font-semibold">{t.reviewNotes}</h2>      {notes.loading ? (
        <Skeleton lines={2} />
      ) : notes.error ? (
        <ErrorBox error={notes.error} onRetry={notes.refresh} />
      ) : mine.length === 0 ? (
        <p className="text-xs st-mute">{t.noReviewNotes}</p>
      ) : (
        <>
          {mine.length > 100 ? (
            <p className="tnum mb-1 text-xs st-mute">{t.reviewCappedNote}</p>
          ) : null}
          <ul tabIndex={0} className="mb-2 flex max-h-64 flex-col gap-1.5 overflow-auto overscroll-contain pe-1">
          {mine.slice(-100).map((n) => (
            <li key={n.caseNoteId} className="rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
              <p className="tnum st-faint break-words">
                <bdi title={n.authorMembershipId}>{memberName(n.authorMembershipId)}</bdi> · {n.kind} · {formatDateTime(n.createdAtUtc, lang)}
              </p>
              <p className="mt-0.5 whitespace-pre-wrap break-words">{n.body}</p>
              <div className="mt-1 flex gap-1.5">
                <SecondaryButton
                  type="button"
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                  onClick={() => setReplyTo(n.caseNoteId)}
                >
                  {t.reply}
                </SecondaryButton>
              </div>
            </li>
          ))}
        </ul>
        </>
      )}
      {replyTo ? (
        <p className="tnum mb-1.5 text-xs st-mute">
          {t.replyingTo}: <span dir="ltr" title={replyTo}>{replyTo.slice(0, 8)}…</span>
          <button type="button" className="ms-2 underline" onClick={() => setReplyTo(null)}>{t.cancel}</button>
        </p>
      ) : null}
      <div className="flex flex-col gap-1.5">
        <label className="flex items-center gap-1.5 text-xs">
          <span className="w-20 shrink-0 st-mute">{t.reviewKind}</span>
          <select
            value={kind}
            onChange={(e) => setKind(e.target.value as 'Message' | 'Decision')}
            aria-label={t.reviewKind}
            className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
          >
            <option value="Message">{t.reviewMessage}</option>
            <option value="Decision">{t.reviewDecision}</option>
          </select>
        </label>
        <textarea
          value={body}
          onChange={(e) => setBody(e.target.value)}
          maxLength={2000}
          rows={2}
          placeholder={t.reviewBodyPh}
          aria-label={t.reviewBodyPh}
          className="tnum w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
        />
        {submitError ? <ErrorBox error={submitError} /> : null}
        <div>
          <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" disabled={busy || !body.trim()} onClick={() => void post()}>
            {t.postNote}
          </SecondaryButton>
        </div>
      </div>
      <p className="mt-1.5 text-xs st-faint">{t.reviewNotesHint}</p>
    </div>
  );
}

/** Batch82: durable design→production handoff. Pins the exact loaded asset
 *  version for the case and optionally links the receiving production task.
 *  Preflight shows the real server checks; confirm is enabled only when the
 *  server reports ready. Never a clinical or manufacturing approval. */
/** Handoff preflight codes → localized labels. Unknown codes fall back to the
 *  shared audit label map (dots, not hyphens), then to the raw code, so the
 *  panel never renders `case-accepted:` in any locale. */
function handoffCheckLabel(t: ReturnType<typeof useLang>['t'], code: string, lang: Lang): string {
  switch (code) {
    case 'case-accepted': return t.studioHcCaseAccepted;
    case 'asset-available': return t.studioHcAssetAvailable;
    case 'asset-linked': return t.studioHcAssetLinked;
    case 'version-exact': return t.studioHcVersionExact;
    case 'org-writable': return t.studioHcOrgWritable;
    case 'no-duplicate': return t.studioHcNoDuplicate;
    case 'task-ready': return t.studioHcTaskReady;
    default: return auditActionLabel(code.replace(/-/g, '.'), lang);
  }
}

/** The server detail sentence is English-only today; non-English surfaces get
 *  the localized check label plus this neutral explanation instead. */
function handoffCheckDetail(t: ReturnType<typeof useLang>['t'], check: { name: string; passed: boolean; detail: string }, lang: Lang): string | null {
  if (check.passed) return null;
  return lang === 'en' ? check.detail : t.studioHcFailed;
}

function HandoffPanel({ caseId, assetId, assetVersion, orgId }: {
  caseId: string; assetId: string; assetVersion: number | null; orgId: string;
}) {
  const { t, lang } = useLang();
  const handoffs = useApi<{ handoffId: string; assetVersion: number; taskId: string | null; supersedesHandoffId: string | null; note: string | null; status: string; createdByMembershipId: string; createdAtUtc: string }[]>(`/cases/${caseId}/handoffs`);
  // ListCaseTasks returns a {items,total} page (mocked tests return a bare
  // array): normalize so a shape change can never crash the panel.
  const tasks = useApi<unknown>(`/cases/${caseId}/tasks`);
  const taskRows = useMemo(() => {
    const d = tasks.data as {
      items?: { taskId: string; title: string; status: string }[];
    } | { taskId: string; title: string; status: string }[] | null;
    if (Array.isArray(d)) return d;
    return d?.items ?? [];
  }, [tasks.data]);
  const [taskId, setTaskId] = useState('');
  const [note, setNote] = useState('');
  const [preflight, setPreflight] = useState<{ ready: boolean; checks: { name: string; passed: boolean; detail: string }[]; existingActive: { handoffId: string } | null; latestApproval: string | null; openReviews: number; revisionCount: number } | null>(null);
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState<unknown>(null);
  const [doneId, setDoneId] = useState<string | null>(null);
  // Batch84: optional accepted-revision pin (validated server-side against the
  // case's revision history; omitted = current prescription context).
  const [revision, setRevision] = useState('');

  async function runPreflight(tid: string) {
    if (assetVersion == null) return;
    setBusy(true);
    setSubmitError(null);
    try {
      const qs = new URLSearchParams({ assetId, assetVersion: String(assetVersion) });
      if (tid) qs.set('taskId', tid);
      const res = await api(`/cases/${caseId}/handoffs/preflight?${qs.toString()}`);
      setPreflight(res as typeof preflight);
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  // Mount-only initial check (explicit re-runs on task change + after writes;
  // never derived from callback identity).
  useEffect(() => { void runPreflight(''); }, [caseId, assetId, assetVersion]);
  useEffect(() => { setDoneId(null); }, [caseId, assetId, assetVersion]);

  async function confirm() {
    if (!preflight?.ready || busy || assetVersion == null) return;
    const rev = revision.trim() === '' ? undefined : Number(revision.trim());
    if (rev !== undefined && (!Number.isInteger(rev) || rev < 1)) {
      setSubmitError(new Error(t.handoffRevisionInvalid));
      return;
    }
    setBusy(true);
    setSubmitError(null);
    try {
      const res = await api(`/cases/${caseId}/handoffs`, {
        method: 'POST',
        body: JSON.stringify({
          assetId,
          assetVersion,
          taskId: taskId || undefined,
          note: note.trim() || undefined,
          sourceRevisionNumber: rev,
        }),
      }) as { handoffId: string };
      setDoneId(res.handoffId);
      setNote('');
      handoffs.refresh();
      void runPreflight(taskId);
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  async function cancel(handoffId: string) {
    if (busy) return;
    setBusy(true);
    setSubmitError(null);
    try {
      await api(`/cases/${caseId}/handoffs/${handoffId}/cancel`, { method: 'POST' });
      handoffs.refresh();
      void runPreflight(taskId);
    } catch (err) {
      setSubmitError(err);
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
      <h2 className="mb-2 text-sm font-semibold">{t.handoffPanel}</h2>
      <p className="tnum mb-2 text-xs st-mute">
        {t.handoffExactVersion}: v{assetVersion ?? '–'}
      </p>
      {handoffs.loading || tasks.loading ? (
        <Skeleton lines={2} />
      ) : handoffs.error ? (
        <ErrorBox error={handoffs.error} onRetry={handoffs.refresh} />
      ) : (
        <>
          <label className="flex items-center gap-1.5 text-xs">
            <span className="w-20 shrink-0 st-mute">{t.handoffTask}</span>
            <select
              value={taskId}
              onChange={(e) => { const v = e.target.value; setTaskId(v); void runPreflight(v); }}
              aria-label={t.handoffTask}
              className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
            >
              <option value="">{t.handoffIncoming}</option>
              {taskRows.filter((x) => x.status === 'Open' || x.status === 'InProgress' || x.status === 'Blocked').map((x) => (
                <option key={x.taskId} value={x.taskId}>{x.title} · {x.status}</option>
              ))}
            </select>
          </label>
          <textarea
            value={note}
            onChange={(e) => setNote(e.target.value)}
            maxLength={2000}
            rows={2}
            placeholder={t.handoffNotePh}
            aria-label={t.handoffNotePh}
            className="tnum mt-1.5 w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
          />
          {preflight ? (
            <ul className="mt-1.5 flex flex-col gap-1 text-xs">
              {preflight.checks.map((c) => {
                const detail = handoffCheckDetail(t, c, lang);
                return (
                  <li key={c.name} className="flex items-start gap-1.5">
                    <span aria-hidden="true">{c.passed ? '✓' : '✗'}</span>
                    <span className={c.passed ? 'st-mute' : 'font-semibold text-[var(--err)]'}>
                      {handoffCheckLabel(t, c.name, lang)}
                      {detail ? `: ${detail}` : ''}
                    </span>
                  </li>
                );
              })}
              {preflight.latestApproval ? (
                <li className="tnum text-xs st-faint">{t.handoffReviewCtx}: {preflight.latestApproval} · {t.handoffOpenReviews}: {preflight.openReviews}</li>
              ) : null}
              {preflight.revisionCount > 0 ? (
                <li>
                  <label className="flex items-center gap-1.5 text-xs">
                    <span className="shrink-0 st-mute">{t.handoffRevision} ({preflight.revisionCount})</span>
                    <input
                      className="tnum w-20 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1"
                      placeholder="—"
                      inputMode="numeric"
                      dir="ltr"
                      value={revision}
                      onChange={(e) => setRevision(e.target.value)}
                      aria-label={t.handoffRevision}
                    />
                  </label>
                </li>
              ) : null}
            </ul>
          ) : null}
          {submitError ? <ErrorBox error={submitError} /> : null}
          {doneId ? <p className="tnum mt-1.5 text-xs st-mute">{t.handoffDone}: <span dir="ltr" title={doneId}>{doneId.slice(0, 8)}…</span></p> : null}
          <div className="mt-1.5">
            <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" disabled={busy || !preflight?.ready} onClick={() => void confirm()}>
              {t.handoffConfirm}
            </SecondaryButton>
          </div>
          <ul className="mt-2 flex flex-col gap-1.5">
            {(handoffs.data ?? []).map((h) => (
              <li key={h.handoffId} className="tnum rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs">
                <p className="st-faint">
                  v{h.assetVersion} · {h.status} · {formatDateTime(h.createdAtUtc, lang)}
                </p>
                {h.note ? <p className="mt-0.5 whitespace-pre-wrap break-words">{h.note}</p> : null}
                <div className="mt-1 flex flex-wrap items-center gap-1.5">
                  {h.taskId ? (
                    <Link
                      className="inline-flex min-h-[36px] items-center text-xs font-semibold text-[var(--accent-ink)] underline underline-offset-4"
                      to={`/org/${orgId}/cases/${caseId}#task-${h.taskId}`}
                    >
                      {t.handoffOpenTask}
                    </Link>
                  ) : (
                    <span className="text-xs st-faint">{t.handoffIncoming}</span>
                  )}
                  {h.status === 'Active' ? (
                    <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" disabled={busy} onClick={() => void cancel(h.handoffId)}>
                      {t.handoffCancel}
                    </SecondaryButton>
                  ) : null}
                </div>
              </li>
            ))}
          </ul>
          {(handoffs.data ?? []).length === 0 ? (
            <p className="mt-1 text-xs st-mute">{t.handoffEmpty}</p>
          ) : null}
        </>
      )}
      <p className="mt-1.5 text-xs st-faint">{t.handoffHint}</p>
    </div>
  );
}

function ModelCard({ m, active, collections, multiChecked, formatLabel, onToggleMulti, onSelect, onPatch, onHistory, onIsolate, onFrame, onDiscard, onRoleChange, t, lang }: {
  m: LoadedModel;
  active: boolean;
  collections: ModelCollection[];
  multiChecked: boolean;
  formatLabel: string;
  onToggleMulti: () => void;
  onSelect: () => void;
  onPatch: (patch: Partial<LoadedModel>, record: boolean) => void;
  onHistory: () => void;
  onIsolate: () => void;
  onFrame: () => void;
  onDiscard: () => void;
  /** Batch106: persist a scan role on the case↔asset link (case models only). */
  onRoleChange?: (assetId: string, role: string | null) => void;
  t: Record<string, string>;
  lang: Lang;
}) {
  const meshCount = m.geometry.groups.length > 0 ? m.geometry.groups.length : 1;
  return (
    <li>
      <div
        className={`rounded-[var(--r-sm)] border px-2 py-1.5 text-xs ${
          active ? 'border-[var(--accent)] bg-[var(--surface-2)]' : 'border-[var(--border)]'
        }`}
      >
        <div className="flex items-start gap-0.5">
          <label className="-ms-2 -mt-2 inline-flex h-11 w-11 shrink-0 cursor-pointer items-center justify-center">
            <input
              type="checkbox"
              checked={multiChecked}
              onChange={onToggleMulti}
              aria-label={`${t.bulkActions}: ${m.name}`}
              className="h-4 w-4 shrink-0 accent-[var(--accent)]"
            />
          </label>
          <button
            type="button"
            onClick={onSelect}
            aria-pressed={active}
            aria-label={`${t.selectModel}: ${m.name}`}
            className="block min-w-0 flex-1 text-start"
          >
            <span className="block truncate font-medium" title={m.name}>{m.name}</span>
            <span className="st-mute tnum block">
              {m.kind === 'sample' ? t.sourceSample : m.kind === 'local' ? t.sourceLocal : t.sourceCase}
              {' · '}{formatLabel} · {formatBytes(m.sizeBytes)}
              {m.scaleFactor && m.scaleFactor !== 1 ? ` · ×${m.scaleFactor}` : ''}
              {m.locked ? ` · ${t.locked}` : ''}
              {m.kind === 'case' && m.role ? ` · ${scanRoleLabel(t, m.role)}` : ''}
            </span>
            <span className="st-faint block text-[0.68rem]">
              {meshCount === 1 ? t.singleMeshNote : t.meshPartsNote.replace('{n}', formatCount(meshCount, lang))}
              {m.preflight ? ` · ${m.preflight.triangles.toLocaleString('en-US')} ${t.triangles}` : ''}
            </span>
          </button>
        </div>
        <div className="mt-1 flex flex-wrap items-center gap-1.5">
          <SecondaryButton
            title={m.visible ? t.hideModel : t.showModel}
            aria-pressed={m.visible}
            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
            onClick={() => onPatch({ visible: !m.visible }, true)}
          >
            {m.visible ? t.hideModel : t.showModel}
          </SecondaryButton>
          <SecondaryButton title={t.isolate} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={onIsolate}>
            {t.isolate}
          </SecondaryButton>
          <SecondaryButton title={t.frameSelection} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={onFrame}>
            {t.frameSelection}
          </SecondaryButton>
          <SecondaryButton
            title={m.locked ? t.unlockModel : t.lockModel}
            aria-pressed={!!m.locked}
            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
            onClick={() => onPatch({ locked: !m.locked }, true)}
          >
            {m.locked ? t.unlockModel : t.lockModel}
          </SecondaryButton>
          {m.kind !== 'case' ? (
            <button
              type="button"
              onClick={onDiscard}
              aria-label={`${t.discard}: ${m.name}`}
              className="inline-flex min-h-[36px] shrink-0 items-center px-1 text-xs text-[var(--err)]"
            >
              {t.discard}
            </button>
          ) : (
            <button
              type="button"
              onClick={onDiscard}
              aria-label={`${t.hideModel}: ${m.name}`}
              className="inline-flex min-h-[36px] shrink-0 items-center px-1 text-xs text-[var(--ink-2)]"
            >
              {t.hideModel}
            </button>
          )}
        </div>
        {active ? (
          <div className="mt-1.5 flex flex-col gap-1.5 border-t border-[var(--border)] pt-1.5">
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{t.renderMode}</span>
              <select
                value={m.renderMode}
                onChange={(e) => onPatch({ renderMode: e.target.value as RenderMode }, true)}
                aria-label={t.renderMode}
                className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              >
                <option value="solid">{t.renderSolid}</option>
                <option value="wireframe">{t.renderWireframe}</option>
                <option value="points">{t.renderPoints}</option>
                <option value="normals">{t.renderNormals}</option>
                <option value="density">{t.renderDensity}</option>
              </select>
            </label>
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{t.materialPreset}</span>
              <select
                value={MAT_PRESETS.some((p) => p.hex === m.color) ? String(m.color) : 'custom'}
                onChange={(e) => {
                  if (e.target.value === 'custom') return;
                  onPatch({ color: Number(e.target.value) }, true);
                }}
                aria-label={t.materialPreset}
                className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              >
                {MAT_PRESETS.map((p) => (
                  <option key={p.id} value={String(p.hex)}>{t[p.labelKey]}</option>
                ))}
                {!MAT_PRESETS.some((p) => p.hex === m.color) ? (
                  <option value="custom">{t.customColor}</option>
                ) : null}
              </select>
              <input
                type="color"
                value={`#${m.color.toString(16).padStart(6, '0')}`}
                onChange={(e) => onPatch({ color: parseInt(e.target.value.slice(1), 16) }, false)}
                onFocus={onHistory}
                aria-label={t.customColor}
                className="h-11 w-11 shrink-0 cursor-pointer rounded-[var(--r-sm)] border border-[var(--border)] bg-transparent p-0.5"
              />
            </label>
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{t.opacityLabel}</span>
              <input
                type="range"
                min={10}
                max={100}
                value={Math.round(m.opacity * 100)}
                onChange={(e) => onPatch({ opacity: Number(e.target.value) / 100 }, false)}
                onFocus={onHistory}
                aria-label={t.opacityLabel}
                className="min-w-0 flex-1 accent-[var(--accent)]"
              />
              <span className="tnum w-9 shrink-0 text-end">{Math.round(m.opacity * 100)}%</span>
            </label>
            <label className="flex items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{t.collection}</span>
              <select
                value={m.collectionId ?? ''}
                onChange={(e) => onPatch({ collectionId: e.target.value || null }, true)}
                aria-label={t.collection}
                className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              >
                <option value="">{t.uncategorized}</option>
                {collections.map((c) => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
            </label>
            {m.kind === 'case' && m.assetId && onRoleChange ? (
              <label className="flex items-center gap-1.5 text-xs">
                <span className="w-20 shrink-0 st-mute">{t.scanRole}</span>
                <select
                  value={m.role ?? ''}
                  onChange={(e) => onRoleChange(m.assetId!, e.target.value || null)}
                  aria-label={`${t.scanRole}: ${m.name}`}
                  className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  <option value="">{t.scanRoleUnassigned}</option>
                  {SCAN_ROLES.map((role) => (
                    <option key={role} value={role}>{scanRoleLabel(t, role)}</option>
                  ))}
                </select>
              </label>
            ) : null}
            <div className="flex flex-wrap items-center gap-1.5 text-xs">
              <span className="w-20 shrink-0 st-mute">{t.modelScale}</span>
              <input
                type="number"
                min={0.001}
                step={0.01}
                value={m.scaleFactor ?? 1}
                disabled={!!m.locked}
                title={m.locked ? t.lockedModel : undefined}
                onChange={(e) => {
                  const v = Number(e.target.value);
                  if (Number.isFinite(v) && v > 0) onPatch({ scaleFactor: v }, false);
                }}
                onBlur={() => onPatch({ scaleConfirmed: true }, true)}
                aria-label={t.modelScale}
                className="tnum min-h-[36px] w-24 min-w-0 shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton
                type="button"
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs"
                disabled={!!m.locked}
                title={m.locked ? t.lockedModel : undefined}
                onClick={() => onPatch({ scaleFactor: 1, scaleConfirmed: false }, true)}
              >
                {t.resetScale}
              </SecondaryButton>
            </div>
            {m.locked ? <p className="text-xs st-mute">{t.lockedModel}</p> : null}
          </div>
        ) : null}
      </div>
    </li>
  );
}

/** Batch79: named camera viewpoint (browser-local). */
interface NamedView {
  id: string;
  name: string;
  position: Vec3;
  target: Vec3;
  createdAtUtc: string;
}

/** Batch79: review snapshot = viewpoint + visibility context (browser-local). */
interface ReviewSnapshot {
  id: string;
  name: string;
  camera: { position: Vec3; target: Vec3 };
  visibleIds: string[];
  sectionOn: boolean;
  annotationsVisible: boolean;
  createdAtUtc: string;
}

/** Batch79: session preset = rendering + navigation bundle (browser-local). */
interface SessionPreset {
  id: string;
  name: string;
  lighting: LightPreset;
  navProfile: NavProfileId;
  grid: boolean;
  axes: boolean;
  annotationsVisible: boolean;
}

/** Batch79: annotation layer (pins + angles carry layerId; browser-local). */
interface AnnotationLayer {
  id: string;
  name: string;
  visible: boolean;
}

/** Batch79: two-point line markup (model space, local-only). */
interface MarkupLine {
  id: string;
  label: string;
  a: Vec3;
  b: Vec3;
}

type NavProfileId = 'mouse' | 'trackpad' | 'touch';

const NAV_PROFILES: Record<NavProfileId, { rotateSpeed: number; panSpeed: number; zoomSpeed: number; damping: boolean; labelKey: string }> = {
  mouse: { rotateSpeed: 1, panSpeed: 1, zoomSpeed: 1, damping: true, labelKey: 'navMouse' },
  trackpad: { rotateSpeed: 0.7, panSpeed: 0.7, zoomSpeed: 0.6, damping: true, labelKey: 'navTrackpad' },
  touch: { rotateSpeed: 1.2, panSpeed: 1.1, zoomSpeed: 1.1, damping: false, labelKey: 'navTouch' },
};

export function StudioPage() {
  const { t, lang } = useLang();
  const { resolved } = useTheme();
  const [params] = useSearchParams();
  const { orgId } = useParams();
  const caseId = params.get('caseId');
  const deepLinkAssetId = params.get('assetId');
  // Batch80: optional second asset for version comparison (?compareId=).
  const compareAssetId = params.get('compareId');

  const [loadedModels, setLoadedModels] = useState<LoadedModel[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const [measureMode, setMeasureMode] = useState<'off' | 'distance' | 'chain' | 'angle' | 'circle'>('off');
  const [alignArmed, setAlignArmed] = useState(false);
  const [alignStage, setAlignStage] = useState<Vec3 | null>(null);
  const [pinMode, setPinMode] = useState(false);
  const [sectionOn, setSectionOn] = useState(false);
  const [sectionAt, setSectionAt] = useState(50);
  const [sectionAxis, setSectionAxis] = useState<'x' | 'y' | 'z'>('y');
  const [sectionFlip, setSectionFlip] = useState(false);
  const [gridVisible, setGridVisible] = useState(() => readJson<{ grid?: boolean }>(PREFS_KEY)?.grid ?? true);
  const [axesVisible, setAxesVisible] = useState(() => readJson<{ axes?: boolean }>(PREFS_KEY)?.axes ?? false);
  const [lighting, setLighting] = useState<LightPreset>(() => readJson<{ lighting?: LightPreset }>(PREFS_KEY)?.lighting ?? 'neutral');
  const [showBox, setShowBox] = useState(false);
  const [gizmo, setGizmo] = useState<{ modelId: string; mode: 'translate' | 'rotate' } | null>(null);
  const [pending, setPending] = useState<Vec3[]>([]);
  const [label, setLabel] = useState('');
  // Batch84: optional FDI tooth the operator associates with the measurement.
  // Display/provenance only; never inferred, validated server-side when present.
  const [measureTooth, setMeasureTooth] = useState('');
  const [assumeMm, setAssumeMm] = useState(() => readJson<{ assumeMm?: boolean }>(PREFS_KEY)?.assumeMm ?? false);
  const [saving, setSaving] = useState(false);
  const [selectedMeasureId, setSelectedMeasureId] = useState<string | null>(null);
  const [annotationsVisible, setAnnotationsVisible] = useState(true);
  const [renamingId, setRenamingId] = useState<string | null>(null);
  const [renameText, setRenameText] = useState('');
  const [confirmingDeleteId, setConfirmingDeleteId] = useState<string | null>(null);
  const [angles, setAngles] = useState<LocalAngle[]>([]);
  const [pins, setPins] = useState<LocalPin[]>([]);
  const [editingPinId, setEditingPinId] = useState<string | null>(null);
  const [pinDraft, setPinDraft] = useState('');
  const [compare, setCompare] = useState<'off' | 'split' | 'overlay'>('off');
  const [splitA, setSplitA] = useState<string | null>(null);
  const [splitB, setSplitB] = useState<string | null>(null);
  const [overlayPick, setOverlayPick] = useState<string | null>(null);
  const [undoStack, setUndoStack] = useState<SceneSnapshot[]>([]);
  const [redoStack, setRedoStack] = useState<SceneSnapshot[]>([]);
  const [posDraft, setPosDraft] = useState({ x: '', y: '', z: '' });
  const [rotDraft, setRotDraft] = useState({ x: '', y: '' });
  // Batch76: mobile tool drawer (tools below viewport, collapsible on phones),
  // last-applied camera preset (aria-pressed + dot), fullscreen target.
  const [toolsOpen, setToolsOpen] = useState(true);
  const [activePreset, setActivePreset] = useState<ViewPreset | null>(null);
  const [isFullscreen, setIsFullscreen] = useState(false);
  // In-page fullscreen fallback for phones without Element.requestFullscreen
  // (iPhone Safari) or when native fullscreen is denied by an embedding frame.
  const [stageFullscreen, setStageFullscreen] = useState(false);
  const [fsBlocked, setFsBlocked] = useState(false);
  const viewportWrapRef = useRef<HTMLDivElement | null>(null);

  // Keep the button icon/label in sync when fullscreen is left with Esc/back.
  useEffect(() => {
    const onChange = () => setIsFullscreen(Boolean(document.fullscreenElement));
    document.addEventListener('fullscreenchange', onChange);
    return () => document.removeEventListener('fullscreenchange', onChange);
  }, []);

  // In-page fullscreen fallback: lock page scroll and close on Escape.
  useEffect(() => {
    if (!stageFullscreen) return;
    const previousOverflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setStageFullscreen(false);
    };
    window.addEventListener('keydown', onKey);
    return () => {
      document.body.style.overflow = previousOverflow;
      window.removeEventListener('keydown', onKey);
    };
  }, [stageFullscreen]);

  async function toggleFullscreen() {
    const target = viewportWrapRef.current;
    if (!target) return;
    if (stageFullscreen) {
      setStageFullscreen(false);
      return;
    }
    if (document.fullscreenElement) {
      try {
        await document.exitFullscreen();
      } catch {
        setFsBlocked(true);
        setTimeout(() => setFsBlocked(false), 3000);
      }
      return;
    }
    try {
      if (typeof target.requestFullscreen === 'function') {
        await target.requestFullscreen();
        return;
      }
    } catch {
      // Native denial (iframe permissions, kiosk): use the in-page fallback below.
    }
    setStageFullscreen(true);
  }

  const [attachments, setAttachments] = useState<Attachment[] | null>(null);
  // A failed attachments read stays "unknown" (never an empty case list); the
  // Case models panel renders this error with its own retry.
  const [attachmentsError, setAttachmentsError] = useState<unknown>(null);
  const [measurements, setMeasurements] = useState<Measurement[]>([]);
  // Case context comes from the same authorized case endpoint the workspace is
  // scoped to; a failure surfaces through the shared error box, never silently.
  const caseContext = useApi<CaseContext>(caseId ? `/cases/${caseId}` : null);
  useEffect(() => {
    if (caseContext.error) setError(caseContext.error);
  }, [caseContext.error]);

  const handleRef = useRef<ViewportHandle | null>(null);
  const fileRef = useRef<HTMLInputElement>(null);
  const dragCount = useRef(0);
  // Batch79: ref mirror for duplicate checks inside import callbacks.
  const loadedModelsRef = useRef<LoadedModel[]>([]);
  useEffect(() => {
    loadedModelsRef.current = loadedModels;
  }, [loadedModels]);
  // Batch79 3D-06/07/09: collections, collapsed groups, multi-select.
  const [collections, setCollections] = useState<ModelCollection[]>([]);
  const [collapsedCols, setCollapsedCols] = useState<string[]>([]);
  const [colName, setColName] = useState('');
  const [renamingColId, setRenamingColId] = useState<string | null>(null);
  const [renamingColName, setRenamingColName] = useState('');
  const [multiSel, setMultiSel] = useState<string[]>([]);
  const [bulkColId, setBulkColId] = useState('');

  function bulkApply(patch: Partial<LoadedModel>) {
    if (multiSel.length === 0) return;
    pushHistory();
    for (const id of multiSel) updateModel(id, patch, false);
  }
  // Batch79 3D-01: sequential import queue (one parse at a time; a failure
  // never aborts the remaining files and never corrupts the scene).
  const [importJobs, setImportJobs] = useState<ImportJob[]>([]);
  const queueBusyRef = useRef(false);
  const cancelledJobsRef = useRef<Set<string>>(new Set());
  // Batch79 3D-03: explicit scale calibration (non-destructive scene scale).
  const [scaleOpen, setScaleOpen] = useState(false);
  const [scaleUnit, setScaleUnit] = useState<'unknown' | 'mm' | 'cm' | 'custom'>('unknown');
  const [scaleRef, setScaleRef] = useState('');
  const [scaleFactor, setScaleFactor] = useState('1');
  // Batch79 3D-11/38/39: viewpoints, review snapshots, session presets (all
  // browser-local unless stated; honest scope labels in the UI).
  const [viewpoints, setViewpoints] = useState<NamedView[]>(() => readJson<NamedView[]>(VIEWPOINTS_KEY) ?? []);
  const [vpName, setVpName] = useState('');
  const [snapshots, setSnapshots] = useState<ReviewSnapshot[]>(() => readJson<ReviewSnapshot[]>(SNAPSHOTS_KEY) ?? []);
  const [snapName, setSnapName] = useState('');
  const [sessions, setSessions] = useState<SessionPreset[]>(() => readJson<SessionPreset[]>(SESSIONS_KEY) ?? []);
  const [sessionName, setSessionName] = useState('');
  // Batch79 3D-12/13/34: three-view inspection + synchronized compare.
  const [multiView, setMultiView] = useState(false);
  const [syncViews, setSyncViews] = useState(false);
  const paneHandles = useRef<(ViewportHandle | null)[]>([]);
  // Batch79 3D-14: navigation tuning (persisted in prefs).
  const [navProfileId, setNavProfileId] = useState<NavProfileId>(() => readJson<{ nav?: NavProfileId }>(PREFS_KEY)?.nav ?? 'mouse');
  // Batch79 3D-15/19: hover readout + surface probe.
  const [hoverInfo, setHoverInfo] = useState<{ modelId: string; point: Vec3; faceIndex: number | null; normal: Vec3 | null } | null>(null);
  const [probe, setProbe] = useState<{ modelId: string; point: Vec3; faceIndex: number | null; normal: Vec3 | null } | null>(null);
  const [probeMode, setProbeMode] = useState(false);
  // Batch79 3D-16/17: extra clipping planes + section presets.
  const [extraPlanes, setExtraPlanes] = useState<{ axis: 'x' | 'y' | 'z'; at: number; flip: boolean }[]>([]);
  // Batch79 3D-21/22/23/24/25: diagnostic overlays + render modes.
  const [showBoundary, setShowBoundary] = useState(false);
  const [showDegenerate, setShowDegenerate] = useState(false);
  const [components, setComponents] = useState<{ count: number; sizes: number[] } | null>(null);
  // Batch79 3D-26/27/28 pending-point editing.
  // Batch79 3D-29/30: circle (memo) + area-select modes and results.
  const [areaMode, setAreaMode] = useState(false);
  const [areaFaces, setAreaFaces] = useState<number[]>([]);
  const [areaTotal, setAreaTotal] = useState(0);
  // Batch79 3D-31/32/33/35: alignment pairs, result, lock, deviation.
  const [alignSourceId, setAlignSourceId] = useState('');
  const [alignRefId, setAlignRefId] = useState('');
  const [alignPairs, setAlignPairs] = useState<{ s: Vec3; r: Vec3 }[]>([]);
  const [alignResult, setAlignResult] = useState<RigidTransform | null>(null);
  const [alignPre, setAlignPre] = useState<{ position: Vec3; quaternion?: [number, number, number, number] } | null>(null);
  const [deviation, setDeviation] = useState<{ mean: number; max: number; sampled: number; capped: boolean } | null>(null);
  // Batch79 3D-36/37: annotation layers + line markup.
  const [layers, setLayers] = useState<AnnotationLayer[]>(() => readJson<AnnotationLayer[]>(LAYERS_KEY) ?? [{ id: 'default', name: t.defaultLayer, visible: true }]);
  const [layerName, setLayerName] = useState('');
  const [lineMode, setLineMode] = useState(false);
  const [linePending, setLinePending] = useState<Vec3[]>([]);
  const [lines, setLines] = useState<MarkupLine[]>([]);
  const persistLayers = useCallback((next: AnnotationLayer[]) => {
    writeJson(LAYERS_KEY, next);
  }, []);

  // Batch79 3D-40: review export status.
  const [exporting, setExporting] = useState(false);
  // Refs mirror toggle states inside the stable surface-point callback
  // (declared after the states they mirror).
  const alignArmedRef = useRef(false);
  const alignStageRef = useRef<Vec3 | null>(null);
  const lineModeRef = useRef(false);
  const layersRef = useRef<AnnotationLayer[]>([{ id: 'default', name: t.defaultLayer, visible: true }]);
  useEffect(() => { alignArmedRef.current = alignArmed; }, [alignArmed]);
  useEffect(() => { alignStageRef.current = alignStage; }, [alignStage]);
  useEffect(() => { lineModeRef.current = lineMode; }, [lineMode]);
  useEffect(() => { layersRef.current = layers; }, [layers]);
  const [dragOver, setDragOver] = useState(false);
  const webgl = webglAvailable();

  const selected = loadedModels.find((m) => m.id === selectedId) ?? loadedModels.find((m) => m.visible) ?? null;
  // Scale calibration must read the same geometry Model info reports. Local
  // imports carry `preflight.dims`; case-file assets only have the parsed mesh,
  // which previously left the panel on fabricated zeros. Null = not measured
  // yet, rendered as an explicit unavailable state (never `0.00 × 0.00`).
  const selectedDims = useMemo(() => {
    if (!selected) return null;
    const known = normalizeExtents(selected.preflight?.dims);
    if (known && largestExtent(known) !== null) return known;
    const geometry = selected.geometry;
    geometry.computeBoundingBox();
    const box = geometry.boundingBox;
    if (!box || box.isEmpty()) return null;
    return normalizeExtents([box.max.x - box.min.x, box.max.y - box.min.y, box.max.z - box.min.z]);
  }, [selected]);
  const selectedLargestExtent = largestExtent(selectedDims);
  const activeCaseModel = selected?.kind === 'case' && selected.assetId
    ? selected
    : loadedModels.find((m) => m.kind === 'case' && m.assetId) ?? null;
  const measuringAssetId = activeCaseModel?.assetId ?? null;

  const scopeKey = caseId && measuringAssetId ? `${caseId}:${measuringAssetId}` : 'local';

  // Browser-local annotations: loaded per case-asset scope, persisted on change.
  useEffect(() => {
    const all = readJson<Record<string, { pins?: LocalPin[]; angles?: LocalAngle[] }>>(ANNOTATIONS_KEY);
    const scoped = all?.[scopeKey];
    setPins(scoped?.pins ?? []);
    setAngles(scoped?.angles ?? []);
    setPending([]);
    setEditingPinId(null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [scopeKey]);
  useEffect(() => {
    const all = readJson<Record<string, { pins?: LocalPin[]; angles?: LocalAngle[] }>>(ANNOTATIONS_KEY) ?? {};
    all[scopeKey] = { pins, angles };
    writeJson(ANNOTATIONS_KEY, all);
  }, [pins, angles, scopeKey]);

  // Browser-local view preferences (declared local-only in the UI).
  useEffect(() => {
    writeJson(PREFS_KEY, { grid: gridVisible, axes: axesVisible, lighting, assumeMm });
  }, [gridVisible, axesVisible, lighting, assumeMm]);

  // Batch79 3D-40: review package from visible authorized state only.
  // Declared after selected/diagnostics so the manifest can reference them.
  const exportReview = useCallback(async (kind: 'json' | 'csv' | 'png') => {
    setExporting(true);
    try {
      const stamp = new Date().toISOString().replace(/[:.]/g, '-');
      const download = (name: string, text: string, type: string) => {
        const blob = new Blob([text], { type });
        const url = URL.createObjectURL(blob);
        try {
          const a = document.createElement('a');
          a.href = url;
          a.download = name;
          document.body.appendChild(a);
          a.click();
          a.remove();
        } finally {
          window.setTimeout(() => URL.revokeObjectURL(url), 5000);
        }
      };
      if (kind === 'png') {
        const url = handleRef.current?.capture();
        if (url) {
          const a = document.createElement('a');
          a.href = url;
          a.download = `studio-review-${stamp}.png`;
          document.body.appendChild(a);
          a.click();
          a.remove();
        }
        return;
      }
      if (kind === 'csv') {
        const esc = (v: string | number) => {
          const s = String(v);
          const guarded = /^[=+\-@\t\r]/.test(s) ? `'${s}` : s;
          return /[",\n]/.test(guarded) ? `"${guarded.replace(/"/g, '""')}"` : guarded;
        };
        const rows: string[][] = [['type', 'label', 'a', 'b', 'value', 'unit']];
        for (const m of measurements) {
          rows.push(['distance', m.label, `${m.a.x},${m.a.y},${m.a.z}`, `${m.b.x},${m.b.y},${m.b.z}`, String(m.distanceModelUnits), m.scaleIsMillimetres ? 'mm' : 'model']);
        }
        for (const l of lines) {
          const len = Math.hypot(l.b.x - l.a.x, l.b.y - l.a.y, l.b.z - l.a.z);
          rows.push(['line', l.label, `${l.a.x},${l.a.y},${l.a.z}`, `${l.b.x},${l.b.y},${l.b.z}`, String(len), 'model']);
        }
        download(`studio-measurements-${stamp}.csv`, '﻿' + rows.map((r) => r.map(esc).join(',')).join('\n'), 'text/csv;charset=utf-8');
        return;
      }
      const manifest = {
        exportedAtUtc: new Date().toISOString(),
        scope: 'visible authorized scene state (no original geometry)',
        orgId: orgId ?? null,
        caseId: caseId ?? null,
        caseNumber: caseContext.data?.caseNumber ?? null,
        scaleContext: { assumeMm, confirmed: selected?.scaleConfirmed ?? false, factor: selected?.scaleFactor ?? 1 },
        models: loadedModels.filter((m) => m.visible).map((m) => ({
          id: m.id, name: m.name, kind: m.kind, assetId: m.assetId ?? null, assetVersion: m.assetVersion ?? null,
          role: m.role ?? null,
          format: formatOf(m.name)?.extension ?? null, sizeBytes: m.sizeBytes,
          importedAtUtc: m.importedAtUtc, sha256: m.sha256 ?? null,
          preflight: m.preflight ?? null, collectionId: m.collectionId ?? null, locked: !!m.locked,
        })),
        measurements: measurements.map((m) => ({ label: m.label, a: m.a, b: m.b, distanceModelUnits: m.distanceModelUnits, scaleIsMillimetres: m.scaleIsMillimetres })),
        localAngles: angles, pins, lines, viewpoints, snapshots: snapshots.map((s) => ({ ...s })),
        alignment: alignResult ? { rms: alignResult.rms, sourceId: alignSourceId, refId: alignRefId, pairs: alignPairs.length } : null,
        deviation,
        limitations: ['vertex-sampled deviation is an approximation', 'units are model units unless scale confirmed', 'overlays are visual only'],
      };
      download(`studio-review-${stamp}.json`, JSON.stringify(manifest, null, 2), 'application/json');
    } finally {
      setExporting(false);
    }
  }, [measurements, lines, angles, pins, viewpoints, snapshots, alignResult, alignPairs.length, alignSourceId, alignRefId, deviation, assumeMm, selected, loadedModels]);

  const loadCaseAttachments = useCallback(async () => {
    if (!caseId) return;
    setAttachmentsError(null);
    setAttachments(null);
    try {
      setAttachments(await api<Attachment[]>(`/cases/${caseId}/attachments`));
    } catch (err) {
      setAttachmentsError(err);
      setAttachments(null);
    }
  }, [caseId]);

  // Batch106: scan-role assignment. The role lives on the case↔asset link
  // (server-validated against AssetScanRole.All); the row is refreshed after
  // every change so the UI never shows a stale role.
  const setAttachmentRole = useCallback(async (assetId: string, role: string | null) => {
    if (!caseId) return;
    try {
      await api(`/cases/${caseId}/attachments/${assetId}/role`, {
        method: 'POST',
        body: JSON.stringify({ role }),
      });
      await loadCaseAttachments();
      setLoadedModels((prev) => prev.map((m) => (m.id === `case:${assetId}` ? { ...m, role: role ?? null } : m)));
    } catch (err) {
      setError(err);
    }
  }, [caseId, loadCaseAttachments]);

  useEffect(() => {
    void loadCaseAttachments();
  }, [loadCaseAttachments]);

  // A new case is a new workspace: never show the previous case's models, points,
  // measurements, or scale assertion (stale-case leak guard, §3.1).
  useEffect(() => {
    setLoadedModels([]);
    setSelectedId(null);
    setMeasurements([]);
    setPending([]);
    setLabel('');
    setMeasureTooth('');
    setAssumeMm(false);
    setSelectedMeasureId(null);
    setRenamingId(null);
    setConfirmingDeleteId(null);
    setMeasureMode('off');
    setPinMode(false);
    setSectionOn(false);
    setGizmo(null);
    setCompare('off');
    setUndoStack([]);
    setRedoStack([]);
    setError(null);
    deepLoadedFor.current = null;
  }, [caseId]);

  // Deep link from a case file ("Open in Studio"): load the referenced assets
  // once their rows arrive. Unknown ids produce an explicit error (never a
  // silent empty state); non-model files are refused with the reason.
  // ?compareId= loads a second asset straight into the split view for
  // version comparison (same case, both authorized through the case).
  const deepLoadedFor = useRef<string | null>(null);
  // A new deep-link scope behaves like a fresh mount for case models:
  // without the per-query remount, loaded case files, compare/split slots,
  // selection and gizmo would otherwise leak across ?assetId=&compareId=
  // navigations (stale compare view, notes anchored to the wrong asset).
  // Local (unlinked) files are session work and are kept.
  const lastDeepScopeRef = useRef<string | null>(null);
  useEffect(() => {
    const scopeKey = `${caseId ?? ''}:${deepLinkAssetId ?? ''}:${compareAssetId ?? ''}`;
    if (lastDeepScopeRef.current === scopeKey) return;
    lastDeepScopeRef.current = scopeKey;
    const wanted = new Set<string>();
    if (deepLinkAssetId) wanted.add(`case:${deepLinkAssetId}`);
    if (compareAssetId) wanted.add(`case:${compareAssetId}`);
    setLoadedModels((prev) => prev.filter((m) => m.kind !== 'case' || wanted.has(m.id)));
    setSelectedId(null);
    setSplitA(null);
    setSplitB(null);
    if (!compareAssetId) setCompare('off');
    setGizmo(null);
    setError(null);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [caseId, deepLinkAssetId, compareAssetId]);
  useEffect(() => {
    if (!deepLinkAssetId || !attachments || deepLoadedFor.current === `${caseId}:${deepLinkAssetId}:${compareAssetId ?? ''}`) return;
    deepLoadedFor.current = `${caseId}:${deepLinkAssetId}:${compareAssetId ?? ''}`;
    const match = (attachments ?? []).find((a) => a.assetId === deepLinkAssetId);
    (async () => {
      if (!match) {
        setError(new Error(t.deepLinkMissing));
        return;
      }
      if (!isParsableModel(match.fileName)) {
        setError(new Error(`${match.fileName} ${t.notAModel}`));
        return;
      }
      await loadCaseAsset(match);
      if (compareAssetId && compareAssetId !== deepLinkAssetId) {
        const other = (attachments ?? []).find((a) => a.assetId === compareAssetId);
        if (!other) {
          setError(new Error(t.deepLinkMissing));
          return;
        }
        if (!isParsableModel(other.fileName)) {
          setError(new Error(`${other.fileName} ${t.notAModel}`));
          return;
        }
        await loadCaseAsset(other);
        setSplitA(`case:${deepLinkAssetId}`);
        setSplitB(`case:${compareAssetId}`);
        setCompare('split');
      }
    })();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [deepLinkAssetId, compareAssetId, attachments, caseId]);

  const loadMeasurements = useCallback(async (assetId: string) => {
    if (!caseId) return;
    try {
      const rows = await api<Measurement[]>(`/cases/${caseId}/measurements?assetId=${assetId}`);
      setMeasurements(rows);
    } catch (err) {
      setMeasurements([]);
      setError(err);
    }
  }, [caseId]);

  // Measurement rows belong to the active case asset. Reload whenever the
  // active asset changes (selection, deep link, removal) so saved overlays and
  // actions never mix two assets' measurement lists.
  useEffect(() => {
    setSelectedMeasureId(null);
    setRenamingId(null);
    setConfirmingDeleteId(null);
    if (!caseId || !measuringAssetId) {
      setMeasurements([]);
      return;
    }
    let cancelled = false;
    api<Measurement[]>(`/cases/${caseId}/measurements?assetId=${measuringAssetId}`)
      .then((rows) => { if (!cancelled) setMeasurements(rows); })
      .catch((err: unknown) => {
        if (cancelled) return;
        setMeasurements([]);
        setError(err);
      });
    return () => { cancelled = true; };
  }, [caseId, measuringAssetId]);

  const upsertLoaded = useCallback((model: LoadedModel) => {
    setLoadedModels((prev) => {
      const next = prev.some((m) => m.id === model.id)
        ? prev.map((m) => (m.id === model.id ? { ...model, visible: m.visible || model.visible } : m))
        : [...prev, model];
      return next;
    });
    setSelectedId(model.id);
    setError(null);
  }, []);

  // Parse a downloaded/local buffer with the real loader for its extension.
  const parseModel = useCallback(async (name: string, buffer: ArrayBuffer) => {
    const info = formatOf(name);
    const ext = info?.extension ?? name.split('.').pop()?.toLowerCase() ?? '';
    if (ext === 'stl') return new STLLoader().parse(buffer);
    if (ext === 'obj') {
      const group = new OBJLoader().parse(new TextDecoder().decode(buffer));
      group.updateMatrixWorld(true);
      const parts: THREE.BufferGeometry[] = [];
      group.traverse((node: THREE.Object3D) => {
        const mesh = node as THREE.Mesh;
        if (mesh.isMesh) {
          const baked = (mesh.geometry as THREE.BufferGeometry).clone().applyMatrix4(mesh.matrixWorld);
          parts.push(baked.index ? baked.toNonIndexed() : baked);
        }
      });
      if (parts.length === 0) throw new Error(t.noMeshInObj);
      return mergeGeometries(parts, false) ?? parts[0];
    }
    if (ext === 'glb' || ext === 'gltf') {
      // Self-contained binary glTF or JSON glTF only: node transforms are baked
      // exactly like the OBJ path (geometry-only viewer; materials/textures ignored).
      // Files referencing external buffers fail here with a loader error —
      // shown honestly, never silently half-loaded.
      const gltf = ext === 'gltf'
        ? await new GLTFLoader().parseAsync(new TextDecoder().decode(buffer), '')
        : await new GLTFLoader().parseAsync(buffer, '');
      gltf.scene.updateMatrixWorld(true);
      const parts: THREE.BufferGeometry[] = [];
      gltf.scene.traverse((node: THREE.Object3D) => {
        const mesh = node as THREE.Mesh;
        if (mesh.isMesh) {
          const baked = (mesh.geometry as THREE.BufferGeometry).clone().applyMatrix4(mesh.matrixWorld);
          parts.push(baked.index ? baked.toNonIndexed() : baked);
        }
      });
      if (parts.length === 0) throw new Error(t.noMeshInGlb);
      return mergeGeometries(parts, false) ?? parts[0];
    }
    if (ext === '3mf') {
      // 3MF archives must yield at least one viewable triangle: OPC entry
      // names were already sniffed server-side, but a well-formed archive can
      // still carry no geometry — that is a corrupt/empty model, never a
      // silent empty import (mirrors the OBJ/GLB no-mesh errors).
      const group = new ThreeMFLoader().parse(buffer);
      group.updateMatrixWorld(true);
      const parts: THREE.BufferGeometry[] = [];
      group.traverse((node: THREE.Object3D) => {
        const mesh = node as THREE.Mesh;
        if (mesh.isMesh) {
          const baked = (mesh.geometry as THREE.BufferGeometry).clone().applyMatrix4(mesh.matrixWorld);
          parts.push(baked.index ? baked.toNonIndexed() : baked);
        }
      });
      const merged = parts.length > 0 ? (mergeGeometries(parts, false) ?? parts[0]) : null;
      const triCount = merged
        ? (merged.index ? merged.index.count / 3 : (merged.getAttribute('position')?.count ?? 0) / 3)
        : 0;
      if (!merged || triCount === 0) throw new Error(t.noMeshInGlb);
      return merged;
    }
    // PLY vertex colors may arrive as raw 0-255 integers (uchar) or normalized
    // 0-1 floats depending on exporter and loader path: normalize only when
    // the data proves it is not already unit-scale, and always rewrite as a
    // float attribute so the shader can never double-normalize integers.
    // Without this, uchar colors blow out to white under vertexColors rendering.
    const parsed = new PLYLoader().parse(buffer);
    const color = parsed.getAttribute('color');
    if (color) {
      let peak = 0;
      const array = color.array as ArrayLike<number>;
      for (let i = 0; i < array.length; i++) peak = Math.max(peak, Math.abs(array[i]));
      if (peak > 1) {
        const normalized = new Float32Array(array.length);
        for (let i = 0; i < array.length; i++) normalized[i] = (array[i] as number) / 255;
        parsed.setAttribute('color', new THREE.BufferAttribute(normalized, 3));
      }
    }
    return parsed;
  }, [t]);

  const defaultColor = (resolved === 'dark' ? 0xd8dee6 : 0x7e8a99);

  // Illustrative dental sample for viewer verification: the same licensed
  // BodyParts3D dentition the landing showcases (CC-BY-SA-2.1-jp, DBCLS),
  // fetched binary-safe. Never a patient case; failures surface honestly.
  const loadSample = useCallback(async () => {
    setBusy(true);
    setError(null);
    try {
      const response = await fetch('/models/bodyParts3D-teeth.stl');
      if (!response.ok) throw new Error(`${t.sampleFetchFailed} ${response.status}`);
      const buffer = await response.arrayBuffer();
      const geometry = new STLLoader().parse(buffer);
      upsertLoaded({
        id: 'sample', name: 'BodyParts3D teeth (sample)', kind: 'sample',
        sizeBytes: buffer.byteLength, geometry, visible: true,
        color: defaultColor, opacity: 1, renderMode: 'solid',
        position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
        importedAtUtc: new Date().toISOString(),
      });
      setPending([]);
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }, [t, upsertLoaded, defaultColor]);

  // Batch79 3D-01/02/05: import core shared by single-file loads and the
  // sequential queue. Throws honest errors (never progress percentages);
  // returns parsed data so the caller decides upsert vs discard (cancel).
  const importFileData = useCallback(async (file: File) => {
    const info = formatOf(file.name);
    if (!isParsableModel(file.name)) {
      throw new Error(tx(t.unsupportedPreview, { name: file.name }) + (info ? '' : ` ${t.unknownFormat}`));
    }
    if (file.size === 0) throw new Error(t.modelEmpty);
    if (file.size > LOCAL_PREVIEW_MAX_BYTES) throw new Error(t.modelTooLarge);
    const buffer = await file.arrayBuffer();
    const geometry = await parseModel(file.name, buffer);
    let sha: string | null = null;
    try {
      const digest = await crypto.subtle.digest('SHA-256', buffer);
      sha = [...new Uint8Array(digest)].map((b) => b.toString(16).padStart(2, '0')).join('');
    } catch {
      sha = null; // hashing unavailable: duplicate detection degrades to metadata
    }
    const diag = analyzeMesh(geometry);
    geometry.computeBoundingBox();
    const bb = geometry.boundingBox;
    const dims: [number, number, number] = bb
      ? [bb.max.x - bb.min.x, bb.max.y - bb.min.y, bb.max.z - bb.min.z]
      : [0, 0, 0];
    const ext = info?.extension ?? file.name.split('.').pop()?.toLowerCase() ?? '';
    const warnings: string[] = [];
    if (diag.triangles === 0) warnings.push('empty');
    if (diag.degenerate > 0) warnings.push(`degenerate:${diag.degenerate}`);
    if ((diag.boundaryEdges ?? 0) > 0) warnings.push(`open:${diag.boundaryEdges}`);
    // Multi-shell detection at import time (same cap as the boundary pass):
    // a single-part scan that arrives as several islands is flagged, never healed.
    const topology = diag.vertices > 0 && diag.vertices <= BOUNDARY_EDGE_VERTEX_CAP
      ? weldedTopology(geometry)
      : null;
    const preShells = topology ? shellCount(topology.faceCount, topology.indexOf) : 1;
    if (preShells > 1) warnings.push(`shells:${preShells}`);
    return {
      geometry,
      sha256: sha,
      preflight: {
        format: info?.label ?? ext,
        triangles: diag.triangles,
        vertices: diag.vertices,
        dims,
        degenerate: diag.degenerate,
        boundaryEdges: diag.boundaryEdges,
        warnings,
      } as ModelPreflight,
    };
  }, [parseModel, t]);

  const finishLocalImport = useCallback((file: File, data: Awaited<ReturnType<typeof importFileData>>) => {
    const dup = data.sha256
      ? loadedModelsRef.current.find((m) => m.sha256 && m.sha256 === data.sha256)
      : undefined;
    const sameName = loadedModelsRef.current.find((m) => m.kind === 'local' && m.name === file.name && m.sha256 !== data.sha256);
    const warnings = [...data.preflight.warnings];
    if (dup) warnings.push(`exact-duplicate:${dup.name}`);
    else if (sameName) warnings.push('same-filename');
    upsertLoaded({
      id: `local:${file.name}`, name: file.name, kind: 'local',
      sizeBytes: file.size, geometry: data.geometry, visible: true,
      color: defaultColor, opacity: 1, renderMode: 'solid',
      position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
      importedAtUtc: new Date().toISOString(),
      sha256: data.sha256,
      preflight: { ...data.preflight, warnings },
    });
    setPending([]);
  }, [importFileData, upsertLoaded, defaultColor]);

  const loadCaseAsset = useCallback(async (asset: Attachment) => {
    if (!isParsableModel(asset.fileName)) {
      setError(new Error(`${asset.fileName} ${t.notAModel}`));
      return;
    }
    setBusy(true);
    setError(null);
    setPending([]);
    try {
      const blob = await apiDownload(`/files/${asset.assetId}/content`);
      const buffer = await blob.arrayBuffer();
      const geometry = await parseModel(asset.fileName, buffer);
      upsertLoaded({
        id: `case:${asset.assetId}`, name: asset.fileName, kind: 'case', assetId: asset.assetId,
        assetVersion: asset.version ?? null,
        role: asset.role ?? null,
        sizeBytes: asset.sizeBytes, geometry, visible: true,
        color: defaultColor, opacity: 1, renderMode: 'solid',
        position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
        importedAtUtc: new Date().toISOString(),
      });
      handleRef.current?.fit();
    } catch (err) {
      setError(err);
    } finally {
      setBusy(false);
    }
  }, [parseModel, t, upsertLoaded, defaultColor]);

  // Unlinked asset deep link ("Open in Studio" from the asset library):
  // load the model through the org-scoped file endpoints without inventing a case.
  const standaloneLoadedFor = useRef<string | null>(null);
  useEffect(() => {
    if (caseId || !deepLinkAssetId || standaloneLoadedFor.current === deepLinkAssetId) return;
    standaloneLoadedFor.current = deepLinkAssetId;
    void (async () => {
      try {
        const details = await api<{
          assetId: string; fileName: string; contentType: string; sizeBytes: number;
          createdAtUtc: string; version?: number | null; supersedesAssetId?: string | null;
        }>(`/files/${deepLinkAssetId}`);
        await loadCaseAsset({
          assetId: details.assetId, fileName: details.fileName, contentType: details.contentType,
          sizeBytes: details.sizeBytes, createdAtUtc: details.createdAtUtc,
          version: details.version ?? null, supersedesAssetId: details.supersedesAssetId ?? null, role: null,
        });
      } catch (err) {
        setError(err);
      }
    })();
  }, [caseId, deepLinkAssetId, loadCaseAsset]);


  const dropFiles = useCallback((files: File[]) => {
    const models = files.filter((f) => isParsableModel(f.name));
    if (models.length === 0 && files.length > 0) {
      setError(new Error(tx(t.unsupportedPreview, { name: files[0].name }) + ` ${t.unknownFormat}`));
      return;
    }
    // Dedupe synchronously (updaters must stay pure): same name+size already
    // queued, active, or loaded is refused with an explanation, never silently.
    const known = new Set([
      ...importJobs.filter((j) => j.status === 'queued' || j.status === 'active').map((j) => `${j.file.name}:${j.file.size}`),
      ...loadedModels.filter((m) => m.kind === 'local').map((m) => `${m.name}:${m.sizeBytes}`),
    ]);
    const fresh = models.filter((f) => !known.has(`${f.name}:${f.size}`));
    if (fresh.length < models.length) setError(new Error(t.duplicateQueued));
    if (fresh.length === 0) return;
    setImportJobs((prev) => [...prev, ...fresh.map((file) => ({ id: `${file.name}:${file.size}:${Date.now()}`, file, status: 'queued' as const }))]);
  }, [t, importJobs, loadedModels]);

  // Sequential queue processor: exactly one active parse; per-file results;
  // cancellation discards the in-flight result (parse itself is synchronous
  // in three.js loaders, so it runs to completion but is never applied).
  useEffect(() => {
    if (queueBusyRef.current) return;
    const next = importJobs.find((j) => j.status === 'queued');
    if (!next) return;
    queueBusyRef.current = true;
    setBusy(true);
    setImportJobs((prev) => prev.map((j) => (j.id === next.id ? { ...j, status: 'active' as const } : j)));
    void (async () => {
      try {
        const data = await importFileData(next.file);
        if (!cancelledJobsRef.current.has(next.id)) finishLocalImport(next.file, data);
      } catch (err) {
        const message = err instanceof Error && /external|buffer|uri/i.test(err.message)
          ? `${next.file.name}: ${t.modelExternalRefs}`
          : err instanceof Error ? err.message : String(err);
        if (!cancelledJobsRef.current.has(next.id)) {
          setImportJobs((prev) => prev.map((j) => (j.id === next.id ? { ...j, status: 'error' as const, error: message } : j)));
        }
      } finally {
        cancelledJobsRef.current.delete(next.id);
        setImportJobs((prev) => prev.map((j) => (j.id === next.id && j.status === 'active' ? { ...j, status: 'done' as const } : j)));
        queueBusyRef.current = false;
        setBusy(false);
      }
    })();
  }, [importJobs, importFileData, finishLocalImport, t]);

  // History: visual scene state only (transforms, visibility, material, opacity,
  // section, pins, angles). Camera, measurements (server), model add/remove and
  // compare slots are intentionally outside the stack — stated in the UI note.
  const captureSnapshot = useCallback((): SceneSnapshot => {
    const visuals: SceneSnapshot['visuals'] = {};
    for (const m of loadedModels) {
      visuals[m.id] = {
        visible: m.visible, color: m.color, opacity: m.opacity, renderMode: m.renderMode,
        position: { ...m.position }, rotationY: m.rotationY, rotationX: m.rotationX,
        quaternion: m.quaternion,
        scaleFactor: m.scaleFactor ?? 1, locked: !!m.locked, collectionId: m.collectionId ?? null,
      };
    }
    return {
      visuals,
      section: { on: sectionOn, at: sectionAt, axis: sectionAxis, flip: sectionFlip },
      pins: pins.map((p) => ({ ...p, point: { ...p.point } })),
      angles: angles.map((a) => ({ ...a, a: { ...a.a }, b: { ...a.b }, c: { ...a.c } })),
    };
  }, [loadedModels, sectionOn, sectionAt, sectionAxis, sectionFlip, pins, angles]);

  const applySnapshot = useCallback((snap: SceneSnapshot) => {
    setLoadedModels((prev) => prev.map((m) => {
      const v = snap.visuals[m.id];
      return v ? { ...m, ...v, position: { ...v.position } } : m;
    }));
    setSectionOn(snap.section.on);
    setSectionAt(snap.section.at);
    setSectionAxis(snap.section.axis);
    setSectionFlip(snap.section.flip);
    setPins(snap.pins);
    setAngles(snap.angles);
    setGizmo(null);
  }, []);

  const pushHistory = useCallback(() => {
    setUndoStack((prev) => [...prev.slice(-(HISTORY_CAP - 1)), captureSnapshot()]);
    setRedoStack([]);
  }, [captureSnapshot]);

  const undo = useCallback(() => {
    if (undoStack.length === 0) return;
    const snap = undoStack[undoStack.length - 1];
    setRedoStack((r) => [...r.slice(-(HISTORY_CAP - 1)), captureSnapshot()]);
    applySnapshot(snap);
    setUndoStack((u) => u.slice(0, -1));
  }, [applySnapshot, captureSnapshot, undoStack]);

  const redo = useCallback(() => {
    if (redoStack.length === 0) return;
    const snap = redoStack[redoStack.length - 1];
    setUndoStack((u) => [...u.slice(-(HISTORY_CAP - 1)), captureSnapshot()]);
    applySnapshot(snap);
    setRedoStack((r) => r.slice(0, -1));
  }, [applySnapshot, captureSnapshot, redoStack]);

  const updateModel = useCallback((id: string, patch: Partial<LoadedModel>, recordHistory = false) => {
    if (recordHistory) {
      setUndoStack((prev) => [...prev.slice(-(HISTORY_CAP - 1)), captureSnapshot()]);
      setRedoStack([]);
    }
    setLoadedModels((prev) => prev.map((m) => (m.id === id ? { ...m, ...patch } : m)));
  }, [captureSnapshot]);

  // Real geometry stats (never estimated): dimensions straight from the parsed mesh bounds.
  // Guarded: ModelViewport re-reports on every workspace sync (boxIds etc.),
  // so identical values must not trigger a new state object (infinite loop).
  const onStats = useCallback((next: { triangles: number; vertices: number; box: THREE.Box3 | null }) => {
    const dims = next.box
      ? { x: next.box.max.x - next.box.min.x, y: next.box.max.y - next.box.min.y, z: next.box.max.z - next.box.min.z }
      : null;
    setStats((prev) => {
      const sameDims = (prev.dims === null && dims === null) || (
        prev.dims !== null && dims !== null
        && Math.abs(prev.dims.x - dims.x) < 1e-9
        && Math.abs(prev.dims.y - dims.y) < 1e-9
        && Math.abs(prev.dims.z - dims.z) < 1e-9
      );
      if (prev.triangles === next.triangles && prev.vertices === next.vertices && sameDims) return prev;
      return { triangles: next.triangles, vertices: next.vertices, dims };
    });
  }, []);
  const [stats, setStats] = useState<{ triangles: number; vertices: number; dims: Vec3 | null }>({ triangles: 0, vertices: 0, dims: null });

  // Two surface clicks make one measurement; chain mode accumulates a polyline.
  const onSurfacePoint = useCallback((point: Vec3) => {
    if (pinMode) {
      const pin: LocalPin = { id: newId('pin'), note: '', point, layerId: layersRef.current[0]?.id ?? 'default' };
      pushHistory();
      setPins((prev) => [...prev, pin]);
      setEditingPinId(pin.id);
      setPinDraft('');
      return;
    }
    // Batch79 3D-31: guided pair picking (click source point, then the
    // corresponding reference point; pairs accumulate in order).
    if (alignArmedRef.current) {
      const stage = alignStageRef.current;
      if (!stage) {
        setAlignStage(point);
      } else {
        setAlignPairs((prev) => [...prev, { s: stage, r: point }]);
        setAlignStage(null);
        // A new pair invalidates the previously validated rigid transform.
        setAlignResult(null);
        setDeviation(null);
      }
      return;
    }
    if (lineModeRef.current) {
      setLinePending((current) => (current.length >= 2 ? [point] : [...current, point]));
      return;
    }
    setPending((current) => {
      if (measureMode === 'angle' || measureMode === 'circle') {
        if (current.length >= 3) return [point];
        return [...current, point];
      }
      if (measureMode === 'chain') {
        if (current.length >= MAX_CHAIN_POINTS) return current;
        return [...current, point];
      }
      return current.length >= 2 ? [point] : [...current, point];
    });
  }, [pinMode, measureMode, captureSnapshot]);

  const pendingSegments = useMemo<MeasurementSegment[]>(() => {
    if (measureMode === 'angle' || measureMode === 'circle') {
      const out: MeasurementSegment[] = [];
      if (pending.length >= 2) out.push({ id: 'angle-ab', a: pending[0], b: pending[1] });
      if (pending.length >= 3) out.push({ id: 'angle-bc', a: pending[1], b: pending[2] });
      return out;
    }
    if (pending.length < 2) return [];
    if (measureMode === 'chain') {
      return pending.slice(1).map((p, i) => ({ id: `chain-${i}`, a: pending[i], b: p }));
    }
    return [{ id: 'pending', a: pending[0], b: pending[1] }];
  }, [pending, measureMode]);

  const segments = useMemo<MeasurementSegment[]>(
    () => [
      ...(annotationsVisible ? measurements.map((m) => ({ id: m.measurementId, a: m.a, b: m.b })) : []),
      // Batch79 3D-37: markup lines live in the same overlay space (model
      // space of the overlay model, picked through the measure path).
      ...(annotationsVisible ? lines.map((l) => ({ id: l.id, a: l.a, b: l.b })) : []),
      ...pendingSegments,
    ],
    [annotationsVisible, measurements, lines, pendingSegments],
  );

  const pendingDistance = useMemo(() => {
    if (pending.length < 2 || measureMode === 'angle') return null;
    if (measureMode === 'chain') return chainLength(pending);
    const [a, b] = pending;
    return Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);
  }, [pending, measureMode]);

  const pendingAngle = useMemo(() => {
    if (measureMode !== 'angle' || pending.length < 3) return null;
    return angleAt(pending[0], pending[1], pending[2]);
  }, [pending, measureMode]);

  // Batch79 3D-29: circle from three points (local-only, validated).
  const pendingCircle = useMemo(() => {
    if (measureMode !== 'circle' || pending.length < 3) return null;
    return circumcircle(pending[0], pending[1], pending[2]);
  }, [pending, measureMode]);

  // Batch79 3D-36: layer visibility gates annotation lists (geometry kept).
  const visibleLayerIds = useMemo(
    () => new Set(layers.filter((l) => l.visible).map((l) => l.id)),
    [layers],
  );

  // Batch79 3D-30: selected-triangle area from the stats model geometry.
  useEffect(() => {
    if (areaFaces.length === 0) {
      setAreaTotal(0);
      return;
    }
    const model = selected ?? loadedModels.find((m) => m.visible) ?? null;
    if (!model) {
      setAreaTotal(0);
      return;
    }
    const geometry = model.geometry;
    const position = geometry.getAttribute('position') as unknown as {
      getX(i: number): number; getY(i: number): number; getZ(i: number): number;
    } | undefined;
    if (!position) {
      setAreaTotal(0);
      return;
    }
    const index = geometry.getIndex();
    const arr = index?.array as ArrayLike<number> | undefined;
    let total = 0;
    for (const f of areaFaces) {
      const i0 = arr ? arr[f * 3] : f * 3;
      const i1 = arr ? arr[f * 3 + 1] : f * 3 + 1;
      const i2 = arr ? arr[f * 3 + 2] : f * 3 + 2;
      total += faceArea(position, i0, i1, i2);
    }
    setAreaTotal(total);
  }, [areaFaces, selected, loadedModels]);

  const saveMeasurement = useCallback(async () => {
    if (!caseId || !measuringAssetId || pending.length < 2 || measureMode === 'angle' || measureMode === 'circle') return;
    const base = label.trim() || t.measureChain;
    const pairs: [Vec3, Vec3][] = measureMode === 'chain'
      ? pending.slice(1).map((p, i) => [pending[i], p])
      : [[pending[0], pending[1]]];
    // Batch79: the i/N suffix disambiguates chain fan-out only; a single
    // distance keeps the plain label (matches server + history display).
    const labelOf = (i: number) => (pairs.length > 1 ? `${base} ${i + 1}/${pairs.length}` : base);
    setSaving(true);
    setError(null);
    try {
      let firstError: unknown = null;
      for (let i = 0; i < pairs.length; i++) {
        const [a, b] = pairs[i];
        try {
          await api<Measurement>(`/cases/${caseId}/measurements`, {
            method: 'POST',
            body: JSON.stringify({
              assetId: measuringAssetId,
              label: labelOf(i),
              tooth: measureTooth.trim() || undefined,
              ax: a.x, ay: a.y, az: a.z,
              bx: b.x, by: b.y, bz: b.z,
              scaleIsMillimetres: assumeMm,
            }),
          });
        } catch (err) {
          if (!firstError) firstError = err;
        }
      }
      setLabel('');
      setMeasureTooth('');
      setPending([]);
      if (measuringAssetId) await loadMeasurements(measuringAssetId);
      if (firstError) setError(firstError);
    } catch (err) {
      setError(err);
    } finally {
      setSaving(false);
    }
  }, [assumeMm, caseId, label, measureTooth, loadMeasurements, measuringAssetId, pending, measureMode, t]);

  const saveAngle = useCallback(() => {
    if (pending.length < 3) return;
    const [a, b, c] = pending;
    const entry: LocalAngle = {
      id: newId('angle'), label: label.trim() || `∠${angles.length + 1}`,
      a: { ...a }, b: { ...b }, c: { ...c }, degrees: angleAt(a, b, c),
    };
    setUndoStack((u) => [...u.slice(-(HISTORY_CAP - 1)), captureSnapshot()]);
    setRedoStack([]);
    setAngles((prev) => [...prev, entry]);
    setLabel('');
    setPending([]);
  }, [pending, label, angles.length, captureSnapshot]);

  const deleteMeasurement = useCallback(async (measurementId: string) => {
    if (!caseId || !measuringAssetId) return;
    setError(null);
    try {
      await api(`/cases/${caseId}/measurements/${measurementId}`, { method: 'DELETE' });
      setSelectedMeasureId((current) => (current === measurementId ? null : current));
      setConfirmingDeleteId(null);
      await loadMeasurements(measuringAssetId);
    } catch (err) {
      setError(err);
    }
  }, [caseId, loadMeasurements, measuringAssetId]);

  const renameMeasurement = useCallback(async (measurementId: string, nextLabel: string) => {
    if (!caseId || !measuringAssetId) return;
    setError(null);
    try {
      await api(`/cases/${caseId}/measurements/${measurementId}`, {
        method: 'PATCH',
        body: JSON.stringify({ label: nextLabel }),
      });
      setRenamingId(null);
      await loadMeasurements(measuringAssetId);
    } catch (err) {
      setError(err);
    }
  }, [caseId, loadMeasurements, measuringAssetId]);

  const focusMeasurement = useCallback((m: Measurement) => {
    setSelectedMeasureId((current) => {
      const next = current === m.measurementId ? null : m.measurementId;
      if (next !== null) handleRef.current?.focusPoints(m.a, m.b);
      return next;
    });
  }, []);

  // Visual-only section: the primary plane plus any extra planes. Range maps
  // 0..100 across the model extent along each plane's axis; nothing is written
  // back. Batch79: N independent world-space planes via setClipPlanes.
  useEffect(() => {
    if (!stats.dims) {
      handleRef.current?.setClipPlanes(null);
      return;
    }
    const sizeOf = (axis: 'x' | 'y' | 'z') => (axis === 'x' ? stats.dims!.x : axis === 'y' ? stats.dims!.y : stats.dims!.z);
    const primary = sectionOn
      ? [{
          offset: sizeOf(sectionAxis) / 2 - (sectionAt / 100) * sizeOf(sectionAxis),
          axis: sectionAxis,
          flip: sectionFlip,
        }]
      : [];
    const extras = extraPlanes.map((p) => ({
      offset: sizeOf(p.axis) / 2 - (p.at / 100) * sizeOf(p.axis),
      axis: p.axis,
      flip: p.flip,
    }));
    const all = [...primary, ...extras];
    handleRef.current?.setClipPlanes(all.length > 0 ? all : null);
  }, [sectionOn, sectionAt, sectionAxis, sectionFlip, extraPlanes, stats.dims]);

  // Fit the workspace when models arrive (a fresh model must never sit outside
  // the camera frustum).
  const loadedCount = loadedModels.length;
  const fittedCount = useRef(0);
  useEffect(() => {
    if (loadedCount > fittedCount.current) {
      fittedCount.current = loadedCount;
      handleRef.current?.fit();
    }
    if (loadedCount === 0) fittedCount.current = 0;
  }, [loadedCount]);

  // Numeric transform drafts belong to the selected model; reset on switch.
  useEffect(() => {
    setPosDraft({ x: '', y: '', z: '' });
    setRotDraft({ x: '', y: '' });
    setComponents(null);
  }, [selectedId]);

  const presets: { id: ViewPreset; label: string }[] = [
    { id: 'iso', label: t.viewIso },
    { id: 'front', label: t.viewFront },
    { id: 'left', label: t.viewLeft },
    { id: 'right', label: t.viewRight },
    { id: 'back', label: t.viewBack },
    { id: 'top', label: t.viewTop },
    { id: 'bottom', label: t.viewBottom },
  ];
  const modelAttachments = (attachments ?? []).filter((a) => isParsableModel(a.fileName));
  // Technical format tokens need no translation; they mirror the registry.
  const supportedFormats = FORMATS.filter((f) => f.support === 'parse').map((f) => f.label).join(' · ');
  const latestVersion = modelAttachments.reduce<number | null>(
    (peak, a) => Math.max(peak ?? 0, a.version ?? 1), null,
  );

  const viewportModels = useMemo<ViewportModel[]>(() => {
    const pick = overlayPick && overlayPick !== selected?.id ? overlayPick : null;
    const list = compare === 'overlay' && selected
      ? loadedModels.filter((m) => m.id === selected.id || m.id === pick)
      : loadedModels;
    return list.map((m) => ({
      id: m.id, geometry: m.geometry, visible: compare === 'overlay' ? true : m.visible,
      color: m.color, opacity: m.opacity, renderMode: m.renderMode,
      position: m.position, rotationY: m.rotationY, rotationX: m.rotationX,
      quaternion: m.quaternion,
      scale: m.scaleFactor ?? 1,
    }));
  }, [loadedModels, compare, selected?.id, overlayPick]);

  const overlayTargetId = measuringAssetId ? `case:${measuringAssetId}` : selected?.id ?? null;
  // Stable box-helper ids: an inline array literal would give ModelViewport a
  // new `boxIds` identity on every render and retrigger its sync effect loop.
  const boxIds = useMemo<string[]>(() => (showBox && selected ? [selected.id] : []), [showBox, selected?.id]);
  const markers = useMemo<Vec3[]>(() => [...pending], [pending]);

  const diagnostics = useMemo(
    () => (selected ? analyzeMesh(selected.geometry) : null),
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [selected?.id, selected?.geometry],
  );

  // Phase 15 inspection: area / shells / closed-only volume from the same
  // pure geometry math (unit-tested, no three.js). Skipped past the boundary
  // vertex cap like the boundary pass — a gigantic mesh reports '—' instead
  // of hanging the tab. Volume renders only for watertight meshes.
  const inspection = useMemo(() => {
    if (!selected || diagnostics === null) return null;
    const g = selected.geometry as unknown as {
      getAttribute(name: string): { count: number; getX(i: number): number; getY(i: number): number; getZ(i: number): number } | undefined;
      getIndex(): { array: ArrayLike<number> } | null;
    };
    const pos = g.getAttribute('position');
    if (!pos || pos.count > BOUNDARY_EDGE_VERTEX_CAP) return null;
    const raw = g.getIndex()?.array;
    const index: ArrayLike<number> | null = raw ?? null;
    const faceCount = index ? Math.floor(index.length / 3) : Math.floor(pos.count / 3);
    const at = (f: number): [number, number, number] =>
      index ? [index[f * 3], index[f * 3 + 1], index[f * 3 + 2]] : [f * 3, f * 3 + 1, f * 3 + 2];
    const topology = weldedTopology(selected.geometry);
    const closed = (diagnostics.boundaryEdges ?? 1) === 0;
    return {
      area: totalArea(pos, faceCount, at),
      shells: topology ? shellCount(topology.faceCount, topology.indexOf) : shellCount(faceCount, at),
      volume: closed ? closedVolume(pos, faceCount, at) : null,
    };
  },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [selected?.id, selected?.geometry, diagnostics?.boundaryEdges],
  );

  const modelFormatLabel = (name: string) => formatOf(name)?.label ?? t.unknownFormat;

  async function captureScreenshot() {
    const url = handleRef.current?.capture();
    if (!url) return;
    const anchor = document.createElement('a');
    anchor.href = url;
    anchor.download = `studio-${caseId ?? 'local'}-${Date.now()}.png`;
    anchor.click();
  }

  function removeModel(id: string) {
    setLoadedModels((prev) => prev.filter((m) => m.id !== id));
    setSelectedId((current) => {
      if (current !== id) return current;
      const rest = loadedModels.filter((m) => m.id !== id);
      return rest[0]?.id ?? null;
    });
    if (gizmo?.modelId === id) setGizmo(null);
    if (splitA === id) setSplitA(null);
    if (splitB === id) setSplitB(null);
    if (overlayPick === id) setOverlayPick(null);
  }

  function isolateModel(id: string) {
    pushHistory();
    const solo = loadedModels.find((m) => m.id === id);
    const allHidden = solo && loadedModels.every((m) => (m.id === id ? m.visible : !m.visible));
    setLoadedModels((prev) => prev.map((m) => ({
      ...m,
      visible: allHidden ? true : m.id === id,
    })));
  }

  const splitModelA = splitA ? (loadedModels.find((m) => m.id === splitA) ?? null) : null;
  const splitModelB = splitB ? (loadedModels.find((m) => m.id === splitB) ?? null) : null;
  const fullscreenActive = isFullscreen || stageFullscreen;
  const stageFrameClass = 'overflow-hidden bg-[#0b0f14] shadow-[0_18px_40px_-28px_rgb(4_8_14/0.9),inset_0_1px_0_0_rgb(255_255_255/0.06)] before:pointer-events-none before:absolute before:inset-0 before:z-[15] before:rounded-[inherit] before:ring-1 before:ring-inset before:ring-white/[0.06]';
  const stageClass = stageFullscreen
    ? `fixed inset-0 z-[70] h-[100dvh] w-full rounded-none ${stageFrameClass}`
    : `group/stage relative h-[52dvh] w-full rounded-[var(--r-lg)] border lg:h-[68dvh] lg:flex-1 ${stageFrameClass} ${
        measureMode !== 'off' || pinMode ? 'cursor-crosshair border-[var(--accent)]' : 'border-[#24313f]'
      }`;

  return (
    <Page
      title={t.studio}
      eyebrow={t.navGroupDigital}
      description={t.studioHint ?? t.digital}
      actions={
        <div className="flex w-full min-w-0 max-w-full flex-col gap-1.5">
          <ViewerToolStrip label={t.toolbarCamera} scrollable className="justify-start lg:justify-end">
            <ViewerToolStripGroup noWrap>
              {presets.map((preset) => {
                const icon: Record<ViewPreset, LucideIcon> = {
                  iso: Box, front: Square, left: ArrowLeft, right: ArrowRight,
                  back: RotateCcw, top: ArrowUp, bottom: ArrowDown, side: ArrowRight,
                };
                const PresetIcon = icon[preset.id];
                return (
                  <ViewerToolLight
                    key={preset.id}
                    icon={PresetIcon}
                    title={preset.label}
                    label={preset.label}
                    active={activePreset === preset.id}
                    onClick={() => {
                      setActivePreset(preset.id);
                      handleRef.current?.setPreset(preset.id);
                      // Batch79 3D-13/34: synchronized navigation propagates the
                      // preset to every visible pane (split + three-view).
                      if (syncViews) for (const h of paneHandles.current) h?.setPreset(preset.id);
                    }}
                  />
                );
              })}
            </ViewerToolStripGroup>
            <ViewerToolStripGroup noWrap>
              <ViewerToolLight
                icon={VIEWER_ICONS.fit}
                title={t.fit}
                label={t.fit}
                onClick={() => {
                  handleRef.current?.fit();
                  if (syncViews) for (const h of paneHandles.current) h?.fit();
                }}
              />
              <ViewerToolLight
                icon={VIEWER_ICONS.frame}
                title={t.frameSelection}
                label={t.frameSelection}
                disabled={!selected}
                onClick={() => { if (selected) handleRef.current?.frameModel(selected.id); }}
              />
              <ViewerToolLight
                icon={Camera}
                title={t.screenshotLabel}
                label={t.screenshotLabel}
                onClick={() => void captureScreenshot()}
              />
            </ViewerToolStripGroup>
            {caseId && measuringAssetId ? (
              <ViewerToolStripGroup noWrap>
                <Link
                  to={`/org/${orgId}/assets/${measuringAssetId}/compare`}
                  className="inline-flex min-h-[44px] shrink-0 items-center whitespace-nowrap rounded-[var(--r-pill)] px-2.5 text-[0.72rem] font-semibold text-[var(--ink-2)] transition-colors outline-none hover:bg-[var(--surface)] hover:text-[var(--ink)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
                >
                  {t.mcTitle}
                </Link>
                <Link
                  to={`/org/${orgId}/reviews/new?caseId=${caseId}&assetId=${measuringAssetId}`}
                  className="inline-flex min-h-[44px] shrink-0 items-center whitespace-nowrap rounded-[var(--r-pill)] px-2.5 text-[0.72rem] font-semibold text-[var(--ink-2)] transition-colors outline-none hover:bg-[var(--surface)] hover:text-[var(--ink)] focus-visible:ring-2 focus-visible:ring-[var(--accent)] focus-visible:ring-offset-2 focus-visible:ring-offset-[var(--bg)]"
                >
                  {t.rvTitle}
                </Link>
              </ViewerToolStripGroup>
            ) : null}
            {!stageFullscreen ? (
              <ViewerToolStripGroup noWrap>
                <ViewerToolLight
                  icon={fullscreenActive ? Minimize2 : Maximize2}
                  title={fullscreenActive ? t.exitFullscreen : t.fullscreen}
                  label={fullscreenActive ? t.exitFullscreen : t.fullscreen}
                  active={fullscreenActive}
                  onClick={() => void toggleFullscreen()}
                />
              </ViewerToolStripGroup>
            ) : null}
          </ViewerToolStrip>
          {fsBlocked ? <p className="tnum w-full text-end text-xs st-mute" role="status">{t.unavailable}</p> : null}
        </div>
      }
    >
      {caseId && (caseContext.loading || caseContext.data) ? (
        <div
          data-testid="studio-case-context"
          className="mb-3 flex min-h-[44px] flex-wrap items-center gap-x-3 gap-y-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm"
        >
          {caseContext.loading ? (
            <Loading compact />
          ) : caseContext.data ? (
            <>
              <span className="tnum font-bold">{caseContext.data.caseNumber}</span>
              <Pill tone="mute">
                <StatusText code={caseContext.data.status} />
              </Pill>
              <span className="tnum st-mute">{caseContext.data.patientRef}</span>
              {orgId ? (
                <Link
                  to={`/org/${orgId}/cases/${caseId}`}
                  className="ms-auto min-h-[44px] text-xs font-semibold underline underline-offset-4 hover:text-[var(--accent-ink)]"
                >
                  {t.backToCase}
                </Link>
              ) : null}
            </>
          ) : null}
        </div>
      ) : null}
      {!caseId && orgId ? (
        <div className="mb-3 flex min-h-[44px] flex-wrap items-center gap-x-3 gap-y-1 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2 text-sm">
          <span className="text-xs st-mute">{t.localSessionNote}</span>
          <Link
            to={`/org/${orgId}/assets`}
            className="ms-auto min-h-[44px] text-xs font-semibold underline underline-offset-4 hover:text-[var(--accent-ink)]"
          >
            {t.assets}
          </Link>
        </div>
      ) : null}
      <div className="flex flex-col gap-3 lg:flex-row">
        {/* Viewport gets the space (mobile: full-width first). Precision dark stage. */}
        <div
          ref={viewportWrapRef}
          className={stageClass}
          onDragEnter={(e) => {
            if (![...(e.dataTransfer.types ?? [])].includes('Files')) return;
            e.preventDefault();
            dragCount.current += 1;
            setDragOver(true);
          }}
          onDragOver={(e) => {
            if (![...(e.dataTransfer.types ?? [])].includes('Files')) return;
            e.preventDefault();
          }}
          onDragLeave={(e) => {
            e.preventDefault();
            dragCount.current = Math.max(0, dragCount.current - 1);
            if (dragCount.current === 0) setDragOver(false);
          }}
          onDrop={(e) => {
            e.preventDefault();
            dragCount.current = 0;
            setDragOver(false);
            const picked = Array.from(e.dataTransfer.files ?? []);
            if (picked.length > 0) dropFiles(picked);
          }}
        >
          {stageFullscreen ? (
            <div
              className="absolute end-2 top-2 z-30"
              style={{ top: 'max(0.5rem, env(safe-area-inset-top, 0px))' }}
            >
              <ViewerToolGroup>
                <ViewerTool icon={Minimize2} label={t.exitFullscreen} onClick={() => setStageFullscreen(false)} />
              </ViewerToolGroup>
            </div>
          ) : null}
          {!webgl ? (
            <ViewerFallback title={t.threeDUnavailable} body={t.viewerKeepsWorking} reason={t.webglUnavailable} />
          ) : compare === 'split' ? (
            <div className="grid h-full min-h-0 w-full grid-cols-1 grid-rows-2 gap-px overflow-hidden bg-white/10 md:grid-cols-2 md:grid-rows-1">
                {[
                { model: splitModelA, slotLabel: t.compareSlotA, pick: setSplitA, current: splitA, pane: 0 },
                { model: splitModelB, slotLabel: t.compareSlotB, pick: setSplitB, current: splitB, pane: 1 },
              ].map(({ model, slotLabel, pick, current, pane }) => (
                <div key={slotLabel} className="flex min-h-0 min-w-0 flex-col bg-[#0c0f12]">
                  <label className="flex items-center gap-2 px-3 py-1.5 text-xs text-white/80">
                    <span className="shrink-0 font-semibold">{slotLabel}</span>
                    <select
                      value={current ?? ''}
                      onChange={(e) => pick(e.target.value || null)}
                      aria-label={`${t.compareLabel}: ${slotLabel}`}
                      className="min-h-[44px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-white/20 bg-[#141a20] px-2 text-xs text-white"
                    >
                      <option value="">—</option>
                      {loadedModels.map((m) => (
                        <option key={m.id} value={m.id}>{m.name}</option>
                      ))}
                    </select>
                  </label>
                  <div className="min-h-0 flex-1">
                    {model ? (
                      <ComparePane
                        fill
                        label={model.name}
                        onHandle={(h) => {
                          paneHandles.current[pane] = h;
                        }}
                        model={{
                          id: model.id, geometry: model.geometry, visible: true,
                          color: model.color, opacity: model.opacity, renderMode: model.renderMode,
                          position: model.position, rotationY: model.rotationY, rotationX: model.rotationX,
                          scale: model.scaleFactor ?? 1,
                          quaternion: model.quaternion,
                        }}
                      />
                    ) : (
                      <p className="p-4 text-xs text-white/70">{t.noLoadedModels}</p>
                    )}
                  </div>
                </div>
              ))}
            </div>
          ) : multiView && selected ? (
            // Batch79 3D-12: synchronized three-view inspection (front/side/top
            // preset panes + main perspective). Same models, same selection;
            // panes share the scene state and re-fit together when synced.
            <div className="grid h-full min-h-0 w-full auto-rows-fr grid-cols-1 gap-px overflow-hidden bg-white/10 md:grid-cols-2 xl:grid-cols-3">
              {(['front', 'side', 'top'] as const).map((preset, i) => (
                <ComparePane
                  key={preset}
                  fill
                  label={`${t.threeView} · ${preset}`}
                  preset={preset}
                  onHandle={(h) => {
                    paneHandles.current[i] = h;
                  }}
                  model={{
                    id: selected.id, geometry: selected.geometry, visible: true,
                    color: selected.color, opacity: selected.opacity, renderMode: selected.renderMode,
                    position: selected.position, rotationY: selected.rotationY, rotationX: selected.rotationX,
                    scale: selected.scaleFactor ?? 1,
                    quaternion: selected.quaternion,
                  }}
                />
              ))}
            </div>
          ) : loadedModels.length === 0 && !busy ? (
            <div data-testid="studio-empty" className="relative h-full w-full">
              <ViewerEmpty
                icon={Box}
                title={t.emptyStudioTitle}
                body={t.emptyStudioBody}
                detail={supportedFormats}
                actions={(
                  <>
                    {caseId && modelAttachments.length > 0 ? (
                      <ViewerAction
                        primary
                        icon={VIEWER_ICONS.frame}
                        label={t.pickCaseFile}
                        onClick={() => void loadCaseAsset(modelAttachments[0])}
                      />
                    ) : null}
                    <ViewerAction icon={Box} label={t.loadSample} onClick={() => void loadSample()} />
                    <ViewerAction icon={Upload} label={t.localFile} onClick={() => fileRef.current?.click()} />
                  </>
                )}
              />
            </div>
          ) : (
            <StudioErrorBoundary
              fallback={t.viewerCrashed}
              title={t.threeDUnavailable}
              body={t.viewerKeepsWorking}
              retryLabel={t.viewerRetry}
            >
              <Suspense fallback={<Loading />}>
                <div className="relative h-full w-full">
                  <ModelViewport
                    geometry={null}
                    models={viewportModels}
                    statsModelId={selected?.id ?? null}
                    overlayModelId={overlayTargetId}
                    viewportLabel={t.viewportLabel}
                    onHandle={(h) => {
                      handleRef.current = h;
                    }}
                    onStats={onStats}
                    measureMode={measureMode !== 'off' || pinMode || lineMode || alignArmed}
                    hoverEnabled
                    navProfile={NAV_PROFILES[navProfileId]}
                    showBoundary={showBoundary}
                    showDegenerate={showDegenerate}
                    faceSelectMode={areaMode}
                    onFaceSelect={(_modelId, faceIndex) => {
                      setAreaFaces((prev) => (prev.includes(faceIndex) ? prev : [...prev, faceIndex]));
                    }}
                    onHover={(info) => {
                      setHoverInfo(info);
                      if (info && probeMode) {
                        setProbe({ modelId: info.modelId, point: info.point, faceIndex: info.faceIndex, normal: info.normal });
                      }
                    }}
                    onSurfacePoint={onSurfacePoint}
                    segments={segments}
                    markers={markers}
                    selectedId={selectedMeasureId}
                    gridVisible={gridVisible}
                    axesVisible={axesVisible}
                    boxIds={boxIds}
                    lighting={lighting}
                    gizmo={gizmo}
                    onGizmoChange={(modelId, position, rotationY, rotationX) => {
                      const locked = loadedModelsRef.current.find((m) => m.id === modelId)?.locked;
                      if (locked) {
                        setGizmo(null);
                        return;
                      }
                      pushHistory();
                      setLoadedModels((prev) => prev.map((m) =>
                        m.id === modelId ? { ...m, position: { ...position }, rotationY, rotationX, quaternion: undefined } : m));
                    }}
                    onPickModel={(modelId) => {
                      if (modelId) {
                        setSelectedId(modelId);
                        // Locked models never receive the transform handle.
                        const locked = loadedModelsRef.current.find((m) => m.id === modelId)?.locked;
                        setGizmo((g) => (g && !locked ? { modelId, mode: g.mode } : g));
                      }
                    }}
                  />
                  {dragOver ? (
                    <div className="pointer-events-none absolute inset-0 flex items-center justify-center rounded-[var(--r-lg)] border-2 border-dashed border-[var(--accent)] bg-black/50">
                      <p className="rounded-[var(--r-md)] bg-black/70 px-4 py-2 text-sm font-semibold text-white">{t.dropHere}</p>
                    </div>
                  ) : null}
                </div>
              </Suspense>
            </StudioErrorBoundary>
          )}
          {busy ? (
            <div className="pointer-events-none absolute inset-x-0 top-2 flex justify-center">
              <Loading compact />
            </div>
          ) : null}
          {loadedModels.length > 0 && !busy ? (
            <div
              className="pointer-events-none absolute inset-x-2 bottom-2 z-20 flex max-w-full flex-wrap items-end gap-1.5"
              style={stageFullscreen ? { bottom: 'max(0.5rem, env(safe-area-inset-bottom, 0px))' } : undefined}
            >
              <ViewerReadout label={t.models} value={loadedModels.length} />
              <ViewerReadout label={t.triangles} value={stats.triangles.toLocaleString('en-US')} />
              {stats.dims ? (
                <ViewerReadout
                  label={t.dwDimensions}
                  value={`${stats.dims.x.toFixed(1)} × ${stats.dims.y.toFixed(1)} × ${stats.dims.z.toFixed(1)}`}
                  unit={unitLabel(assumeMm, t.modelUnits)}
                />
              ) : null}
            </div>
          ) : null}
        </div>

        {/* Sources + info panel (mobile: below viewport, collapsible; desktop: side). */}
        <div className="lg:hidden">
          <SecondaryButton
            type="button"
            className="w-full"
            onClick={() => setToolsOpen((v) => !v)}
            aria-expanded={toolsOpen}
            aria-controls="studio-tools"
          >
            {toolsOpen ? t.hideTools : t.showTools}
          </SecondaryButton>
        </div>
        <aside id="studio-tools" className={`${toolsOpen ? 'flex' : 'hidden'} w-full flex-col gap-3 lg:flex lg:w-80`}>
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.models}</h2>
            <form
              className="mb-2 flex gap-1.5"
              onSubmit={(e) => {
                e.preventDefault();
                const name = colName.trim();
                if (!name) return;
                setCollections((prev) => [...prev, { id: `col-${Date.now()}`, name }]);
                setColName('');
              }}
            >
              <input
                value={colName}
                onChange={(e) => setColName(e.target.value)}
                maxLength={60}
                placeholder={t.newCollection}
                aria-label={t.newCollection}
                className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton type="submit" disabled={!colName.trim()} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">
                {t.addCollection}
              </SecondaryButton>
            </form>
            {multiSel.length > 0 ? (
              <div className="mb-2 flex flex-wrap items-center gap-1.5 rounded-[var(--r-sm)] border border-[var(--accent)] px-2 py-1.5 text-xs" role="group" aria-label={t.bulkActions}>
                <span className="tnum font-semibold">{multiSel.length} ✓</span>
                <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={() => bulkApply({ visible: true })}>{t.showAll}</SecondaryButton>
                <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={() => bulkApply({ visible: false })}>{t.hideAll}</SecondaryButton>
                <SecondaryButton
                  type="button"
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                  onClick={() => {
                    pushHistory();
                    setLoadedModels((prev) => prev.map((m) => ({ ...m, visible: multiSel.includes(m.id) })));
                  }}
                >
                  {t.isolateSelected}
                </SecondaryButton>
                <SecondaryButton
                  type="button"
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                  onClick={() => {
                    pushHistory();
                    setLoadedModels((prev) => prev.map((m) => ({ ...m, visible: true })));
                  }}
                >
                  {t.restoreVisibility}
                </SecondaryButton>
                <select
                  value={bulkColId}
                  onChange={(e) => {
                    const id = e.target.value || null;
                    setBulkColId(e.target.value);
                    bulkApply({ collectionId: id });
                  }}
                  aria-label={t.moveToCollection}
                  className="min-h-[36px] rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  <option value="">{t.moveToCollection}</option>
                  {collections.map((c) => (
                    <option key={c.id} value={c.id}>{c.name}</option>
                  ))}
                </select>
                <SecondaryButton type="button" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs" onClick={() => setMultiSel([])}>{t.clearSelection}</SecondaryButton>
              </div>
            ) : null}
            {loadedModels.length === 0 ? (
              <p className="text-xs st-mute">{t.noLoadedModels}</p>
            ) : (
              <>
                {[{ id: null as string | null, name: t.uncategorized }, ...collections].map((group) => {
                  const members = loadedModels.filter((m) => (m.collectionId ?? null) === group.id);
                  const collapsed = group.id !== null && collapsedCols.includes(group.id);
                  // Empty collections stay visible (count 0) so they can be
                  // renamed, filled, or deleted — never orphaned.
                  return (
                    <div key={group.id ?? 'none'} className="mb-1.5">
                      {group.id === null ? (
                        members.length > 0 && collections.length > 0 ? (
                          <p className="mb-1 text-xs font-semibold st-mute">{group.name} ({members.length})</p>
                        ) : null
                      ) : (
                        <div className="mb-1 flex flex-wrap items-center gap-1.5">
                          <button
                            type="button"
                            onClick={() => setCollapsedCols((prev) => (prev.includes(group.id!) ? prev.filter((x) => x !== group.id) : [...prev, group.id!]))}
                            aria-expanded={!collapsed}
                            className="tnum min-h-[36px] min-w-0 flex-1 truncate text-start text-xs font-semibold hover:text-[var(--accent-ink)]"
                          >
                            {collapsed ? '▸' : '▾'} {group.name} ({members.length})
                          </button>
                          {renamingColId === group.id ? (
                            <form
                              className="flex gap-1"
                              onSubmit={(e) => {
                                e.preventDefault();
                                const name = renamingColName.trim();
                                if (name) setCollections((prev) => prev.map((c) => (c.id === group.id ? { ...c, name } : c)));
                                setRenamingColId(null);
                              }}
                            >
                              <input
                                value={renamingColName}
                                onChange={(e) => setRenamingColName(e.target.value)}
                                maxLength={60}
                                autoFocus
                                aria-label={t.renameCollection}
                                className="tnum min-h-[36px] w-24 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                              />
                              <SecondaryButton type="submit" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs">{t.save}</SecondaryButton>
                            </form>
                          ) : (
                            <SecondaryButton
                              type="button"
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                              onClick={() => { setRenamingColId(group.id!); setRenamingColName(group.name); }}
                            >
                              {t.rename}
                            </SecondaryButton>
                          )}
                          <SecondaryButton
                            type="button"
                            title={t.deleteCollection}
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                            onClick={() => {
                              pushHistory();
                              setLoadedModels((prev) => prev.map((m) => (m.collectionId === group.id ? { ...m, collectionId: null } : m)));
                              setCollections((prev) => prev.filter((c) => c.id !== group.id));
                            }}
                          >
                            {t.delete}
                          </SecondaryButton>
                        </div>
                      )}
                      {collapsed ? null : (
                        <ul className="flex flex-col gap-1">
                          {members.map((m) => (
                            <ModelCard
                              key={m.id}
                              m={m}
                              active={selected?.id === m.id}
                              collections={collections}
                              formatLabel={modelFormatLabel(m.name)}
                              multiChecked={multiSel.includes(m.id)}
                              onToggleMulti={() => setMultiSel((prev) => (prev.includes(m.id) ? prev.filter((x) => x !== m.id) : [...prev, m.id]))}
                              onSelect={() => setSelectedId(m.id)}
                              onPatch={(patch, record) => updateModel(m.id, patch, record)}
                              onRoleChange={(assetId, role) => void setAttachmentRole(assetId, role)}
                              onHistory={pushHistory}
                              onIsolate={() => isolateModel(m.id)}
                              onFrame={() => { setSelectedId(m.id); handleRef.current?.frameModel(m.id); }}
                              onDiscard={() => removeModel(m.id)}
                              t={t}
                              lang={lang}
                            />
                          ))}
                        </ul>
                      )}
                    </div>
                  );
                })}
              </>
            )}
            <p className="mt-2 text-xs st-faint">{t.prefsNote}</p>
          </div>

          {caseId ? (
            <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
              <h2 className="mb-2 text-sm font-semibold">{t.caseModels}</h2>
              {attachmentsError ? (
                <ErrorBox error={attachmentsError} onRetry={() => void loadCaseAttachments()} />
              ) : attachments === null ? (
                <Loading compact />
              ) : modelAttachments.length === 0 ? (
                <p className="text-xs st-mute">{t.noCaseModels}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  {[
                    ...SCAN_ROLES.map((role) => ({ role, items: modelAttachments.filter((a) => (a.role ?? null) === role) })),
                    { role: null as string | null, items: modelAttachments.filter((a) => !(a.role ?? null) || !(SCAN_ROLES as readonly string[]).includes(a.role!)) },
                  ].filter((group) => group.items.length > 0).map((group) => (
                    <li key={group.role ?? 'unassigned'}>
                      <p className="mb-1 text-xs font-semibold st-mute">
                        {scanRoleLabel(t, group.role)} ({group.items.length})
                      </p>
                      <ul className="flex flex-col gap-1">
                        {group.items.map((asset) => {
                          const loaded = loadedModels.some((m) => m.id === `case:${asset.assetId}`);
                          const isLatest = latestVersion !== null && (asset.version ?? 1) >= latestVersion;
                          const superseded = asset.supersedesAssetId
                            ? modelAttachments.find((a) => a.assetId === asset.supersedesAssetId)
                            : undefined;
                          return (
                            <li key={asset.assetId}>
                              <button
                                type="button"
                                disabled={busy}
                                onClick={() => void loadCaseAsset(asset)}
                                className={`min-h-[44px] w-full rounded-[var(--r-sm)] border px-2 py-1.5 text-start text-xs ${
                                  loaded ? 'border-[var(--accent)] bg-[var(--surface-2)]' : 'border-[var(--border)]'
                                }`}
                              >
                                <span className="flex min-w-0 items-center gap-1.5">
                                  <span className="block min-w-0 flex-1 truncate font-medium" title={asset.fileName}>{asset.fileName}</span>
                                  {(asset.version ?? 1) > 1 ? (
                                    <span className="tnum shrink-0 rounded-full border border-[var(--border)] px-1.5 text-[0.65rem] st-mute">
                                      v{asset.version}
                                    </span>
                                  ) : null}
                                  {isLatest ? (
                                    <span className="shrink-0 rounded-full border border-[var(--ok)] bg-[var(--ok-soft)] px-1.5 text-[0.65rem] st-ok">
                                      {t.latestBadge}
                                    </span>
                                  ) : null}
                                </span>
                                <span className="st-mute tnum block break-words">
                                  {formatBytes(asset.sizeBytes)} · {modelFormatLabel(asset.fileName).toUpperCase()} · {formatDateTime(asset.createdAtUtc, lang)}
                                </span>
                                {superseded ? (
                                  <span className="st-faint tnum block text-[0.68rem]">
                                    v{superseded.version ?? 1} → v{asset.version ?? 1}
                                  </span>
                                ) : null}
                              </button>
                              <label className="mt-1 flex items-center gap-1.5 text-xs">
                                <span className="w-20 shrink-0 st-mute">{t.scanRole}</span>
                                <select
                                  value={asset.role ?? ''}
                                  disabled={busy}
                                  onChange={(e) => void setAttachmentRole(asset.assetId, e.target.value || null)}
                                  aria-label={`${t.scanRole}: ${asset.fileName}`}
                                  className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                                >
                                  <option value="">{t.scanRoleUnassigned}</option>
                                  {SCAN_ROLES.map((role) => (
                                    <option key={role} value={role}>{scanRoleLabel(t, role)}</option>
                                  ))}
                                </select>
                              </label>
                            </li>
                          );
                        })}
                      </ul>
                    </li>
                  ))}
                </ul>
              )}
              <p className="mt-2 break-words text-xs st-mute">
                {selected?.kind === 'case' ? `${t.loadedFromCase} ${selected.name}` : t.noCaseModelLoaded}
              </p>
            </div>
          ) : null}

          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.sources}</h2>
            <div className="flex flex-wrap gap-2">
              <SecondaryButton disabled={busy} onClick={() => void loadSample()}>
                {t.loadSample}
              </SecondaryButton>
              <SecondaryButton onClick={() => fileRef.current?.click()}>
                {t.localFile}
              </SecondaryButton>
              <input
                ref={fileRef}
                type="file"
                accept=".stl,.obj,.ply,.glb,.gltf"
                multiple
                className="hidden"
                aria-label={t.localModelFile}
                onChange={(e) => {
                  const files = [...(e.target.files ?? [])];
                  e.target.value = '';
                  if (files.length > 0) dropFiles(files);
                }}
              />
            </div>
            {importJobs.length > 0 ? (
              <ul className="mt-2 flex flex-col gap-1.5" aria-label={t.importQueue}>
                {importJobs.map((j) => (
                  <li key={j.id} className="tnum flex flex-wrap items-center justify-between gap-2 rounded-[var(--r-sm)] border border-[var(--border)] px-2.5 py-2 text-xs">
                    <span className="min-w-0">
                      <span className="block truncate font-medium" dir="ltr">{j.file.name}</span>
                      <span className="block break-words st-faint">
                        {j.status === 'queued' ? t.queued : j.status === 'active' ? t.importing : j.status === 'done' ? t.imported : t.importFailed}
                        {j.error ? `: ${j.error}` : ''}
                      </span>
                    </span>
                    <span className="flex shrink-0 items-center gap-1.5">
                      {j.status === 'error' ? (
                        <SecondaryButton
                          type="button"
                          className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                          onClick={() => setImportJobs((prev) => prev.map((x) => (x.id === j.id ? { ...x, status: 'queued' as const, error: null } : x)))}
                        >
                          {t.retry}
                        </SecondaryButton>
                      ) : null}
                      {j.status === 'queued' || j.status === 'active' ? (
                        <SecondaryButton
                          type="button"
                          className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                          onClick={() => {
                            cancelledJobsRef.current.add(j.id);
                            setImportJobs((prev) => prev.filter((x) => x.id !== j.id));
                          }}
                        >
                          {t.cancel}
                        </SecondaryButton>
                      ) : (
                        <SecondaryButton
                          type="button"
                          className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                          onClick={() => setImportJobs((prev) => prev.filter((x) => x.id !== j.id))}
                        >
                          {t.dismiss}
                        </SecondaryButton>
                      )}
                    </span>
                  </li>
                ))}
              </ul>
            ) : null}
            <p className="mt-2 text-xs st-mute">
              {selected
                ? selected.kind === 'sample'
                  ? t.sampleNote
                  : selected.kind === 'local'
                    ? `${t.localNote} ${selected.name}`
                    : `${t.caseNote} ${selected.name}`
                : t.noModel}
            </p>
            {!caseId && loadedModels.some((m) => m.kind === 'local') ? (
              <p className="mt-1 text-xs st-warn" role="note">{t.localSessionNote}</p>
            ) : null}
            {selected?.kind === 'sample' ? (
              <p className="mt-1 text-xs st-faint">
                <a
                  className="underline decoration-dotted underline-offset-2"
                  href="https://creativecommons.org/licenses/by-sa/2.1/jp/"
                  target="_blank"
                  rel="noreferrer"
                >
                  {t.sampleCredit}
                </a>
              </p>
            ) : null}
          </div>

          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.toolbarDisplay}</h2>
            <div className="flex flex-col gap-2 text-xs">
              <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 font-semibold">
                <input
                  type="checkbox"
                  checked={gridVisible}
                  onChange={(e) => setGridVisible(e.target.checked)}
                  className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{t.gridLabel}</span>
              </label>
              <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 font-semibold">
                <input
                  type="checkbox"
                  checked={axesVisible}
                  onChange={(e) => setAxesVisible(e.target.checked)}
                  className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{t.axesLabel}</span>
              </label>
              <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 font-semibold">
                <input
                  type="checkbox"
                  checked={showBox}
                  disabled={!selected}
                  onChange={(e) => setShowBox(e.target.checked)}
                  className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{t.bboxLabel}</span>
              </label>
              <label className="flex items-center gap-1.5">
                <span className="w-20 shrink-0 st-mute">{t.lightingLabel}</span>
                <select
                  value={lighting}
                  onChange={(e) => setLighting(e.target.value as LightPreset)}
                  aria-label={t.lightingLabel}
                  className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  <option value="neutral">{t.lightNeutral}</option>
                  <option value="soft">{t.lightSoft}</option>
                  <option value="contrast">{t.lightContrast}</option>
                </select>
              </label>
              <div role="group" aria-label={t.compareLabel} className="flex flex-wrap gap-1.5">
                {(['off', 'split', 'overlay'] as const).map((mode) => (
                  <SecondaryButton
                    key={mode}
                    title={mode === 'off' ? t.compareOff : mode === 'split' ? t.compareSplit : t.compareOverlay}
                    aria-pressed={compare === mode}
                    onClick={() => {
                      setCompare(mode);
                      if (mode === 'split' && loadedModels.length >= 2) {
                        setSplitA((a) => a ?? loadedModels[0].id);
                        setSplitB((b) => b ?? loadedModels[1].id);
                      }
                      if (mode === 'overlay' && selected) {
                        const other = loadedModels.find((m) => m.id !== selected.id && m.visible);
                        setOverlayPick((o) => o ?? other?.id ?? null);
                      }
                    }}
                  >
                    {mode === 'off' ? t.compareOff : mode === 'split' ? t.compareSplit : t.compareOverlay}
                  </SecondaryButton>
                ))}
              </div>
              {compare === 'overlay' ? (
                <>
                  <label className="flex items-center gap-1.5">
                    <span className="w-20 shrink-0 st-mute">{t.compareSlotB}</span>
                    <select
                      value={overlayPick ?? ''}
                      onChange={(e) => setOverlayPick(e.target.value || null)}
                      aria-label={`${t.compareLabel}: ${t.compareSlotB}`}
                      className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                    >
                      <option value="">—</option>
                      {loadedModels.filter((m) => m.id !== selected?.id).map((m) => (
                        <option key={m.id} value={m.id}>{m.name}</option>
                      ))}
                    </select>
                  </label>
                  <p className="text-xs st-faint">{t.overlayManualNote}</p>
                </>
              ) : null}
              <label className="flex items-center gap-1.5">
                <span className="w-20 shrink-0 st-mute">{t.navProfile}</span>
                <select
                  value={navProfileId}
                  onChange={(e) => {
                    const next = e.target.value as NavProfileId;
                    setNavProfileId(next);
                    writeJson(PREFS_KEY, { grid: gridVisible, axes: axesVisible, lighting, assumeMm, nav: next });
                    handleRef.current?.setNavProfile(NAV_PROFILES[next]);
                  }}
                  aria-label={t.navProfile}
                  className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                >
                  {(Object.keys(NAV_PROFILES) as NavProfileId[]).map((id) => (
                    <option key={id} value={id}>{t[NAV_PROFILES[id].labelKey as 'navMouse']}</option>
                  ))}
                </select>
              </label>
              <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 text-xs font-semibold">
                <input
                  type="checkbox"
                  checked={multiView}
                  onChange={(e) => setMultiView(e.target.checked)}
                  className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{t.threeView}</span>
              </label>
              {multiView ? (
                <p className="text-xs st-faint">{t.threeViewNote}</p>
              ) : null}
              {(compare === 'split' || multiView) ? (
                <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 text-xs font-semibold">
                  <input
                    type="checkbox"
                    checked={syncViews}
                    onChange={(e) => setSyncViews(e.target.checked)}
                    className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                  />
                  <span className="min-w-0 break-words">{t.syncCameras}</span>
                </label>
              ) : null}
            </div>
          </div>

          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.modelInfo}</h2>
            {!selected ? (
              <p className="text-xs st-mute">{t.noLoadedModels}</p>
            ) : (
              <dl className="grid grid-cols-2 gap-x-3 gap-y-1 break-words text-xs">
                <dt className="st-mute">{t.modelFormat}</dt>
                <dd className="tnum text-end">{modelFormatLabel(selected.name)}</dd>
                <dt className="st-mute">{t.modelSource}</dt>
                <dd className="text-end">{selected.kind === 'sample' ? t.sourceSample : selected.kind === 'local' ? t.sourceLocal : t.sourceCase}</dd>
                <dt className="st-mute">{t.geometry}</dt>
                <dd className="tnum text-end">{formatBytes(selected.sizeBytes)}</dd>
                <dt className="st-mute">{t.triangles}</dt>
                <dd className="tnum text-end">{diagnostics ? diagnostics.triangles.toLocaleString('en-US') : stats.triangles.toLocaleString('en-US')}</dd>
                <dt className="st-mute">{t.vertices}</dt>
                <dd className="tnum text-end">{diagnostics ? diagnostics.vertices.toLocaleString('en-US') : stats.vertices.toLocaleString('en-US')}</dd>
                {stats.dims ? (
                  <>
                    <dt className="st-mute">{t.extentX}</dt>
                    <dd className="tnum text-end">{stats.dims.x.toFixed(3)}</dd>
                    <dt className="st-mute">{t.extentY}</dt>
                    <dd className="tnum text-end">{stats.dims.y.toFixed(3)}</dd>
                    <dt className="st-mute">{t.extentZ}</dt>
                    <dd className="tnum text-end">{stats.dims.z.toFixed(3)}</dd>
                  </>
                ) : null}
              </dl>
            )}
            <p className="mt-2 text-xs st-mute">{t.unitNote}</p>
            {selected ? (
              <div className="mt-2 border-t border-[var(--border)] pt-2">
                <h3 className="mb-1 text-xs font-semibold">{t.provenance}</h3>
                <dl className="grid grid-cols-2 gap-x-3 gap-y-1 break-words text-xs">
                  <dt className="st-mute">{t.importedAt}</dt>
                  <dd className="tnum text-end">{formatDateTime(selected.importedAtUtc, lang)}</dd>
                  {selected.assetId ? (
                    <>
                      <dt className="st-mute">{t.assetId}</dt>
                      <dd className="tnum truncate text-end" dir="ltr" title={selected.assetId}>{selected.assetId.slice(0, 8)}</dd>
                      <dt className="st-mute">{t.assetVersion}</dt>
                      <dd className="tnum text-end">v{selected.assetVersion ?? 1}</dd>
                    </>
                  ) : null}
                  {caseId ? (
                    <>
                      <dt className="st-mute">{t.caseId}</dt>
                      <dd className="tnum truncate text-end" dir="ltr" title={caseId}>{caseId.slice(0, 8)}</dd>
                    </>
                  ) : null}
                  <dt className="st-mute">{t.contentHash}</dt>
                  <dd className="tnum truncate text-end" dir="ltr" title={selected.sha256 ?? undefined}>
                    {selected.sha256 ? `${selected.sha256.slice(0, 12)}…` : t.hashUnavailable}
                  </dd>
                </dl>
                {(selected.preflight?.warnings ?? []).length > 0 ? (
                  <ul className="mt-1.5 flex flex-col gap-1">
                    {(selected.preflight?.warnings ?? []).map((w) => (
                      <li key={w} className="tnum break-words rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--surface-tint)] px-2 py-1 text-xs">
                        {w.startsWith('exact-duplicate:') ? (
                          <span className="font-semibold text-[var(--accent-ink)]">{t.exactDuplicate}: {(w.split(':')[1] ?? '').slice(0, 40)}</span>
                        ) : w === 'same-filename' ? (
                          <span>{t.sameFilename}</span>
                        ) : w === 'empty' ? (
                          <span className="font-semibold">{t.preflightEmpty}</span>
                        ) : w.startsWith('degenerate:') ? (
                          <span>{t.preflightDegenerate}: {w.split(':')[1]}</span>
                        ) : w.startsWith('open:') ? (
                          <span>{t.preflightOpen}: {w.split(':')[1]}</span>
                        ) : w.startsWith('shells:') ? (
                          <span className="font-semibold">{t.shellCount}: {w.split(':')[1]}</span>
                        ) : (
                          <span>{w}</span>
                        )}
                      </li>
                    ))}
                  </ul>
                ) : null}
              </div>
            ) : null}
            {diagnostics ? (
              <div className="mt-2 border-t border-[var(--border)] pt-2">
                <h3 className="mb-1 text-xs font-semibold">{t.diagnostics}</h3>
                <dl className="grid grid-cols-2 gap-x-3 gap-y-1 break-words text-xs">
                  <dt className="st-mute">{t.degenerateFaces}</dt>
                  <dd className={`tnum text-end ${diagnostics.degenerate > 0 ? 'st-err font-semibold' : ''}`}>{diagnostics.degenerate}</dd>
                  <dt className="st-mute">{t.boundaryEdges}</dt>
                  <dd className="tnum text-end">{diagnostics.boundaryEdges ?? '—'}</dd>
                  <dt className="st-mute">{t.normalsPresent}</dt>
                  <dd className="text-end">{diagnostics.hasNormals ? t.yes : t.no}</dd>
                  <dt className="st-mute">{t.uvsPresent}</dt>
                  <dd className="text-end">{diagnostics.hasUV ? t.yes : t.no}</dd>
                  <dt className="st-mute">{t.colorsPresent}</dt>
                  <dd className="text-end">{diagnostics.hasColor ? t.yes : t.no}</dd>
                  <dt className="st-mute">{t.surfaceArea}</dt>
                  <dd className="tnum text-end">{inspection ? inspection.area.toFixed(3) : '—'}</dd>
                  <dt className="st-mute">{t.meshVolume}</dt>
                  <dd className="tnum text-end">{inspection?.volume != null ? inspection.volume.toFixed(3) : '—'}</dd>
                  <dt className="st-mute">{t.shellCount}</dt>
                  <dd className={`tnum text-end ${(inspection?.shells ?? 1) > 1 ? 'st-err font-semibold' : ''}`}>{inspection ? inspection.shells : '—'}</dd>
                </dl>
                <div className="mt-1.5 flex flex-wrap gap-x-3 gap-y-1 text-xs">
                  <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-1.5 py-0.5">
                    <input type="checkbox" checked={showBoundary} onChange={(e) => setShowBoundary(e.target.checked)} className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
                    <span className="min-w-0 break-words">{t.showBoundary}</span>
                  </label>
                  <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-1.5 py-0.5">
                    <input type="checkbox" checked={showDegenerate} onChange={(e) => setShowDegenerate(e.target.checked)} className="h-4 w-4 shrink-0 accent-[var(--accent)]" disabled={diagnostics.degenerate === 0} />
                    <span className="min-w-0 break-words">{t.showDegenerate}</span>
                  </label>
                </div>
                {showBoundary || showDegenerate ? (
                  <p className="mt-1 text-xs st-faint">{t.diagOverlayNote}</p>
                ) : null}
                <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-xs">
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    onClick={() => {
                      if (!selected) return;
                      const topology = weldedTopology(selected.geometry);
                      if (!topology) return;
                      setComponents(connectedComponents(topology.faceCount, topology.indexOf));
                    }}
                  >
                    {t.analyzeComponents}
                  </SecondaryButton>
                  {components ? (
                    <span className="tnum min-w-0 break-words st-mute">{t.componentCount}: {formatCount(components.count, lang)}{components.sizes.length > 0 ? ` (${components.sizes.slice(0, 5).join(' / ')})` : ''}</span>
                  ) : null}
                </div>
              </div>
            ) : null}
            <div className="mt-2 border-t border-[var(--border)] pt-2">
              <label className="flex min-h-[36px] max-[1279px]:min-h-[44px] cursor-pointer items-center gap-2 py-0.5 text-xs font-semibold">
                <input
                  type="checkbox"
                  checked={sectionOn}
                  disabled={stats.triangles === 0}
                  onChange={(e) => { pushHistory(); setSectionOn(e.target.checked); }}
                  className="h-4 w-4 shrink-0 accent-[var(--accent)]"
                />
                <span className="min-w-0 break-words">{t.sectionView}</span>
              </label>
              {sectionOn ? (
                <>
                  <div className="mt-1 flex flex-wrap items-center gap-1.5" role="group" aria-label={t.sectionAxis}>
                    {(['x', 'y', 'z'] as const).map((axis) => (
                      <SecondaryButton
                        key={axis}
                        title={`${t.sectionAxis}: ${axis.toUpperCase()}`}
                        aria-pressed={sectionAxis === axis}
                        onClick={() => { pushHistory(); setSectionAxis(axis); }}
                      >
                        {axis.toUpperCase()}
                      </SecondaryButton>
                    ))}
                    <SecondaryButton
                      title={t.sectionFlip}
                      aria-pressed={sectionFlip}
                      onClick={() => { pushHistory(); setSectionFlip((f) => !f); }}
                    >
                      {t.sectionFlip}
                    </SecondaryButton>
                  </div>
                  <label className="mt-1 flex items-center gap-2 text-xs st-mute">
                    <span className="shrink-0">{t.sectionPosition}</span>
                    <input
                      type="range"
                      min={0}
                      max={100}
                      value={sectionAt}
                      disabled={stats.triangles === 0}
                      onChange={(e) => setSectionAt(Number(e.target.value))}
                      onFocus={() => pushHistory()}
                      className="min-w-0 flex-1 accent-[var(--accent)]"
                      aria-label={t.sectionPosition}
                    />
                  </label>
                  <p className="mt-1 text-xs st-faint">{t.sectionNote}</p>
                  <div className="mt-1.5 flex flex-wrap gap-1.5" role="group" aria-label={t.sectionPresets}>
                    {([
                      { id: 'front', axis: 'z' as const, at: 50 },
                      { id: 'side', axis: 'x' as const, at: 50 },
                      { id: 'horizontal', axis: 'y' as const, at: 50 },
                    ]).map((p) => (
                      <SecondaryButton
                        key={p.id}
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        title={t.sectionPresets}
                        onClick={() => {
                          pushHistory();
                          setSectionOn(true);
                          setSectionAxis(p.axis);
                          setSectionAt(p.at);
                        }}
                      >
                        {t[`sectionPreset_${p.id}` as 'sectionPreset_front']}
                      </SecondaryButton>
                    ))}
                  </div>
                  <div className="mt-1.5 border-t border-[var(--border)] pt-1.5">
                    <div className="mb-1 flex flex-wrap items-center justify-between gap-1.5">
                      <span className="text-xs font-semibold">{t.extraPlanes} ({extraPlanes.length})</span>
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        disabled={stats.triangles === 0}
                        onClick={() => {
                          pushHistory();
                          setExtraPlanes((prev) => [...prev, { axis: sectionAxis === 'x' ? 'y' : 'x', at: 50, flip: false }]);
                        }}
                      >
                        {t.addPlane}
                      </SecondaryButton>
                    </div>
                    {extraPlanes.map((p, i) => (
                      <div key={i} className="mb-1 flex flex-wrap items-center gap-1.5 text-xs">
                        <select
                          value={p.axis}
                          onChange={(e) => {
                            const axis = e.target.value as 'x' | 'y' | 'z';
                            setExtraPlanes((prev) => prev.map((x, k) => (k === i ? { ...x, axis } : x)));
                          }}
                          aria-label={`${t.sectionAxis} ${i + 2}`}
                          className="min-h-[36px] shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-1 text-xs"
                        >
                          {(['x', 'y', 'z'] as const).map((a) => (
                            <option key={a} value={a}>{a.toUpperCase()}</option>
                          ))}
                        </select>
                        <input
                          type="range"
                          min={0}
                          max={100}
                          value={p.at}
                          onChange={(e) => setExtraPlanes((prev) => prev.map((x, k) => (k === i ? { ...x, at: Number(e.target.value) } : x)))}
                          onFocus={() => pushHistory()}
                          aria-label={`${t.sectionPosition} ${i + 2}`}
                          className="min-w-24 flex-1 accent-[var(--accent)]"
                        />
                        <SecondaryButton
                          type="button"
                          className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                          aria-pressed={p.flip}
                          onClick={() => setExtraPlanes((prev) => prev.map((x, k) => (k === i ? { ...x, flip: !x.flip } : x)))}
                        >
                          {t.sectionFlip}
                        </SecondaryButton>
                        <SecondaryButton
                          type="button"
                          className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                          aria-label={`${t.delete}: ${t.extraPlanes} ${i + 2}`}
                          onClick={() => {
                            pushHistory();
                            setExtraPlanes((prev) => prev.filter((_, k) => k !== i));
                          }}
                        >
                          ×
                        </SecondaryButton>
                      </div>
                    ))}
                  </div>
                </>
              ) : null}
            </div>
          </div>

          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-sm font-semibold">{t.measurements}</h2>
              {caseId && measuringAssetId ? (
                <Link to={`/org/${orgId}/cases/${caseId}/measure/${measuringAssetId}`}
                  className="inline-flex min-h-[44px] items-center text-xs font-semibold text-[var(--accent-ink)] underline decoration-dotted underline-offset-2">
                  {t.pmTitle} →
                </Link>
              ) : null}
            </div>
            <ViewerToolStrip label={t.measurements} scrollable className="mb-2">
              <ViewerToolStripGroup noWrap>
                {(['off', 'distance', 'chain', 'angle', 'circle'] as const).map((mode) => (
                  <ViewerToolLight
                    key={mode}
                    icon={{ off: Power, distance: Ruler, chain: Waypoints, angle: Triangle, circle: Circle }[mode]}
                    title={mode === 'off' ? t.transformOff : mode === 'distance' ? t.measure : mode === 'chain' ? t.measureChain : mode === 'angle' ? t.angleTool : t.circleTool}
                    label={mode === 'off' ? t.transformOff : mode === 'distance' ? t.measure : mode === 'chain' ? t.measureChain : mode === 'angle' ? t.angleTool : t.circleTool}
                    active={measureMode === mode}
                    onClick={() => {
                      setMeasureMode(mode);
                      setPinMode(false);
                      setAreaMode(false);
                      setProbeMode(false);
                      setLineMode(false);
                      setLinePending([]);
                      setAlignArmed(false);
                      setAlignStage(null);
                      setProbe(null);
                      setPending([]);
                      if (mode !== 'off') setGizmo(null);
                    }}
                  />
                ))}
              </ViewerToolStripGroup>
              <ViewerToolStripGroup noWrap>
                <ViewerToolLight
                  icon={MapPin}
                  title={t.addPinMode}
                  label={t.addPinMode}
                  active={pinMode}
                  onClick={() => {
                    setPinMode((v) => !v);
                    setMeasureMode('off');
                    setAreaMode(false);
                    setProbeMode(false);
                    setLineMode(false);
                    setLinePending([]);
                    setAlignArmed(false);
                    setAlignStage(null);
                    setProbe(null);
                    setPending([]);
                    if (!pinMode) setGizmo(null);
                  }}
                />
                <ViewerToolLight
                  icon={SquareDashed}
                  title={t.areaTool}
                  label={t.areaTool}
                  active={areaMode}
                  onClick={() => {
                    setAreaMode((v) => !v);
                    setMeasureMode('off');
                    setPinMode(false);
                    setProbeMode(false);
                    setLineMode(false);
                    setLinePending([]);
                    setAlignArmed(false);
                    setAlignStage(null);
                    setProbe(null);
                    setPending([]);
                    setAreaFaces([]);
                    if (!areaMode) setGizmo(null);
                  }}
                />
                <ViewerToolLight
                  icon={Crosshair}
                  title={t.probeTool}
                  label={t.probeTool}
                  active={probeMode}
                  onClick={() => {
                    setProbeMode((v) => !v);
                    if (probeMode) setProbe(null);
                    else {
                      setMeasureMode('off');
                      setPinMode(false);
                      setAreaMode(false);
                      setLineMode(false);
                      setLinePending([]);
                      setAlignArmed(false);
                      setAlignStage(null);
                      setPending([]);
                      setGizmo(null);
                    }
                  }}
                />
                <ViewerToolLight
                  icon={annotationsVisible ? EyeOff : Eye}
                  title={annotationsVisible ? t.hideAnnotations : t.showAnnotations}
                  label={annotationsVisible ? t.hideAnnotations : t.showAnnotations}
                  active={!annotationsVisible}
                  onClick={() => setAnnotationsVisible((v) => !v)}
                />
              </ViewerToolStripGroup>
            </ViewerToolStrip>
            {measureMode !== 'off' || pinMode || areaMode || probeMode ? (
              <p className="mb-2 text-xs st-mute">
                {pinMode
                  ? t.pinPlaceHint
                  : measureMode === 'angle'
                    ? t.angleHint
                    : measureMode === 'circle'
                      ? t.circleHint
                      : areaMode
                        ? t.areaHint
                        : probeMode
                          ? t.probeHint
                          : pending.length === 0
                            ? t.clickFirst
                            : measureMode === 'distance' && pending.length === 1
                              ? t.clickSecond
                              : t.readyToSave}
              </p>
            ) : null}
            {probe ? (
              <div className="mb-2 flex flex-col gap-1.5 rounded-[var(--r-md)] border border-[var(--accent)] bg-[var(--accent-soft)]/40 p-2" role="status">
                <p className="text-xs font-semibold">{t.probeTitle}</p>
                <div className="flex flex-wrap gap-1.5">
                  <DataReadout
                    label={t.probeWorld}
                    value={`${probe.point.x.toFixed(3)}, ${probe.point.y.toFixed(3)}, ${probe.point.z.toFixed(3)}`}
                  />
                  <DataReadout label={t.probeFace} value={probe.faceIndex ?? '—'} />
                  <DataReadout
                    label={t.probeNormal}
                    value={probe.normal
                      ? `${probe.normal.x.toFixed(3)}, ${probe.normal.y.toFixed(3)}, ${probe.normal.z.toFixed(3)}`
                      : '—'}
                  />
                </div>
                <div className="mt-1.5 flex flex-wrap gap-1.5">
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    onClick={() => selected && handleRef.current?.focusPoint(probe.point)}
                  >
                    {t.focusProbe}
                  </SecondaryButton>
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    onClick={() => setProbe(null)}
                  >
                    {t.dismiss}
                  </SecondaryButton>
                </div>
                <p className="mt-1 text-xs st-faint">{t.probeUnitsNote}</p>
              </div>
            ) : hoverInfo ? (
              <p className="tnum mb-2 text-xs st-faint" role="status">
                {hoverInfo.faceIndex ?? '—'} · {hoverInfo.point.x.toFixed(2)}, {hoverInfo.point.y.toFixed(2)}, {hoverInfo.point.z.toFixed(2)}
              </p>
            ) : null}
            {areaMode ? (
              <div className="mb-2 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                <p className="tnum break-words text-sm font-semibold">
                  {t.areaSelected}: {areaFaces.length} {t.areaFaces} · {areaTotal.toFixed(3)} {unitLabel(assumeMm, t.modelUnits)}²
                </p>
                <p className="mt-1 text-xs st-faint">{t.areaHonestNote}</p>
                <div className="mt-1.5 flex flex-wrap gap-1.5">
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    disabled={areaFaces.length === 0}
                    onClick={() => setAreaFaces((prev) => prev.slice(0, -1))}
                  >
                    {t.removeLast}
                  </SecondaryButton>
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    disabled={areaFaces.length === 0}
                    onClick={() => { setAreaFaces([]); setAreaTotal(0); }}
                  >
                    {t.discard}
                  </SecondaryButton>
                </div>
              </div>
            ) : null}

            {pendingDistance !== null || pendingAngle !== null || pendingCircle !== null ? (
              <div className="mb-2 rounded-[var(--r-md)] border border-[var(--border)] bg-[var(--surface-tint)] p-2">
                <div className="flex flex-wrap items-center gap-1.5">
                  {pendingAngle !== null ? (
                    <DataReadout label={t.angleTool} value={pendingAngle.toFixed(1)} unit={t.angleUnit} />
                  ) : pendingCircle !== null ? (
                    <>
                      <DataReadout label={`r · ${t.circleTool}`} value={pendingCircle.radius.toFixed(3)} unit={unitLabel(assumeMm, t.modelUnits)} />
                      <DataReadout label="d" value={(pendingCircle.radius * 2).toFixed(3)} unit={unitLabel(assumeMm, t.modelUnits)} />
                    </>
                  ) : (
                    <DataReadout
                      label={measureMode === 'chain' ? t.measureChain : t.measure}
                      value={pendingDistance!.toFixed(3)}
                      unit={unitLabel(assumeMm, t.modelUnits)}
                    />
                  )}
                </div>
                {measureMode === 'chain' ? (
                  <>
                    <p className="tnum mt-1 text-xs st-mute">{pending.length - 1} / {MAX_CHAIN_POINTS}</p>
                    <ul tabIndex={0} className="mt-1 flex max-h-24 flex-col gap-1 overflow-auto overscroll-contain pe-1">
                      {pending.slice(1).map((p, i) => (
                        <li key={i} className="flex flex-wrap items-center justify-between gap-1">
                          <DataReadout
                            label={`${i + 1} →`}
                            value={Math.hypot(p.x - pending[i].x, p.y - pending[i].y, p.z - pending[i].z).toFixed(3)}
                            unit={unitLabel(assumeMm, t.modelUnits)}
                          />
                          <button
                            type="button"
                            aria-label={`${t.removePoint} ${i + 2}`}
                            className="inline-flex min-h-[36px] shrink-0 items-center justify-center px-2 text-[var(--err)]"
                            onClick={() => setPending((prev) => prev.filter((_, k) => k !== i + 1))}
                          >
                            ×
                          </button>
                        </li>
                      ))}
                    </ul>
                  </>
                ) : null}
                {measureMode === 'angle' && pending.length === 3 ? (
                  <p className="tnum mt-1 text-xs st-mute">
                    {t.angleVertex}: ({pending[1].x.toFixed(2)}, {pending[1].y.toFixed(2)}, {pending[1].z.toFixed(2)})
                  </p>
                ) : null}
                {pendingCircle === null && measureMode === 'circle' && pending.length === 3 ? (
                  <p className="mt-1 text-xs st-err">{t.circleInvalid}</p>
                ) : null}
                {pending.length > 0 && measureMode !== 'circle' ? (
                  <div className="mt-1 flex flex-wrap gap-1.5">
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                      onClick={() => setPending((prev) => prev.slice(0, -1))}
                    >
                      {t.removeLast}
                    </SecondaryButton>
                  </div>
                ) : null}
                {measureMode === 'angle' || measureMode === 'circle' ? null : (
                  <fieldset className="mt-1.5 flex flex-col gap-0.5 text-xs">
                    <legend className="sr-only">{t.scaleUnknown}</legend>
                    <label className="flex min-h-[44px] cursor-pointer items-center gap-1.5 py-0.5">
                      <input type="radio" name="studio-scale" checked={!assumeMm} onChange={() => setAssumeMm(false)} className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
                      <span className="min-w-0 break-words">{t.scaleUnknown}</span>
                    </label>
                    <label className="flex min-h-[44px] cursor-pointer items-center gap-1.5 py-0.5">
                      <input type="radio" name="studio-scale" checked={assumeMm} onChange={() => setAssumeMm(true)} className="h-4 w-4 shrink-0 accent-[var(--accent)]" />
                      <span className="min-w-0 break-words">{t.scaleVerifiedMm}</span>
                    </label>
                  </fieldset>
                )}
                <p className="mt-1.5 text-xs st-faint">{t.calibrationHint}</p>
                <input
                  className="mt-1 w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
                  placeholder={t.labelPh}
                  maxLength={80}
                  value={label}
                  onChange={(e) => setLabel(e.target.value)}
                />
                <input
                  className="tnum mt-1 w-28 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
                  placeholder={t.tooth}
                  maxLength={8}
                  dir="ltr"
                  value={measureTooth}
                  onChange={(e) => setMeasureTooth(e.target.value)}
                  aria-label={t.tooth}
                />
                <div className="mt-1.5 flex flex-wrap gap-1.5">
                  {measureMode === 'angle' ? (
                    <SecondaryButton disabled={saving || pending.length < 3} onClick={() => void saveAngle()}>
                      {t.saveMeasurement}
                    </SecondaryButton>
                  ) : measureMode === 'circle' ? (
                    <SecondaryButton onClick={() => setPending([])}>
                      {t.discard}
                    </SecondaryButton>
                  ) : (
                    <SecondaryButton disabled={saving || pending.length < 2 || !measuringAssetId} onClick={() => void saveMeasurement()}>
                      {saving ? t.saving : t.saveMeasurement}
                    </SecondaryButton>
                  )}
                  {measureMode === 'circle' ? null : (
                    <SecondaryButton disabled={saving} onClick={() => setPending([])}>{t.discard}</SecondaryButton>
                  )}
                </div>
                {!measuringAssetId && measureMode !== 'angle' && measureMode !== 'circle' ? (
                  <p className="mt-1.5 text-xs st-faint">{t.saveAgainstCase}</p>
                ) : null}
              </div>
            ) : null}

            {measuringAssetId ? (
              measurements.length === 0 ? (
                <p className="rounded-[var(--r-sm)] border border-dashed border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs st-mute">{t.noSaved}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  {measurements.map((m) => {
                    const seld = selectedMeasureId === m.measurementId;
                    const renaming = renamingId === m.measurementId;
                    const confirming = confirmingDeleteId === m.measurementId;
                    return (
                      <li
                        key={m.measurementId}
                        className={`rounded-[var(--r-sm)] border px-2 py-1 text-xs ${
                          seld ? 'border-[var(--accent)] bg-[var(--surface-2)]' : 'border-[var(--border)]'
                        }`}
                      >
                        <button
                          type="button"
                          className="block min-h-[44px] w-full py-0.5 text-start"
                          aria-pressed={seld}
                          aria-label={`${m.label} (${m.distanceModelUnits.toFixed(3)} ${unitLabel(m.scaleIsMillimetres, t.modelUnits)})`}
                          onClick={() => focusMeasurement(m)}
                        >
                          <span className="block break-words font-medium">{m.label}{m.tooth ? ` · ${m.tooth}` : ''}</span>
                          <span className="tnum st-mute block break-words">
                            {m.distanceModelUnits.toFixed(3)} {unitLabel(m.scaleIsMillimetres, t.modelUnits)}
                            {m.scaleIsMillimetres ? '' : ` · ${t.scaleUnknown}`}
                          </span>
                        </button>
                        {renaming ? (
                          <div className="mt-1 flex flex-wrap items-center gap-1.5">
                            <input
                              className="min-h-[36px] min-w-0 grow basis-32 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
                              value={renameText}
                              maxLength={80}
                              onChange={(e) => setRenameText(e.target.value)}
                              onKeyDown={(e) => {
                                if (e.key === 'Escape') setRenamingId(null);
                              }}
                              aria-label={t.renameMeasurement}
                              autoFocus
                            />
                            <SecondaryButton
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs"
                              disabled={!renameText.trim()}
                              onClick={() => void renameMeasurement(m.measurementId, renameText)}
                            >
                              {t.save}
                            </SecondaryButton>
                            <SecondaryButton
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs"
                              onClick={() => setRenamingId(null)}
                            >
                              {t.cancel}
                            </SecondaryButton>
                          </div>
                        ) : confirming ? (
                          <div className="mt-1 flex flex-wrap items-center gap-1.5">
                            <SecondaryButton
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                              onClick={() => void deleteMeasurement(m.measurementId)}
                            >
                              {t.confirmDelete}
                            </SecondaryButton>
                            <SecondaryButton
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                              onClick={() => setConfirmingDeleteId(null)}
                            >
                              {t.cancel}
                            </SecondaryButton>
                          </div>
                        ) : (
                          <div className="mt-1 flex flex-wrap items-center gap-1.5">
                            <SecondaryButton
                              className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                              onClick={() => {
                                setRenameText(m.label);
                                setRenamingId(m.measurementId);
                                setConfirmingDeleteId(null);
                              }}
                            >
                              {t.renameMeasurement}
                            </SecondaryButton>
                            <button
                              type="button"
                              className="inline-flex min-h-[36px] shrink-0 items-center px-1 text-[var(--err)]"
                              onClick={() => {
                                setConfirmingDeleteId(m.measurementId);
                                setRenamingId(null);
                              }}
                              aria-label={`${t.deleteMeasurement} ${m.label}`}
                            >
                              {t.deleteMeasurement}
                            </button>
                          </div>
                        )}
                      </li>
                    );
                  })}
                </ul>
              )
            ) : (
              <p className="rounded-[var(--r-sm)] border border-dashed border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs st-mute">{t.saveAgainstCase}</p>
            )}

            {angles.filter((a) => visibleLayerIds.has(a.layerId ?? 'default')).length > 0 ? (
              <div className="mt-2 border-t border-[var(--border)] pt-2">
                <h3 className="mb-1 text-xs font-semibold">{t.angleTool} · {t.localOnlyNote}</h3>
                <ul className="flex flex-col gap-1">
                  {angles.filter((a) => visibleLayerIds.has(a.layerId ?? 'default')).map((a) => (
                    <li key={a.id} className="flex flex-wrap items-center justify-between gap-x-2 gap-y-1 rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                      <button
                        type="button"
                        className="flex min-h-[44px] min-w-0 flex-1 basis-28 flex-col justify-center py-0.5 text-start"
                        onClick={() => handleRef.current?.focusPoints(a.a, a.c)}
                      >
                        <span className="block break-words font-medium">{a.label}</span>
                        <span className="tnum st-mute">{a.degrees.toFixed(1)} {t.angleUnit}</span>
                      </button>
                      <select
                        value={a.layerId ?? 'default'}
                        onChange={(e) => {
                          pushHistory();
                          const layerId = e.target.value || null;
                          setAngles((prev) => prev.map((x) => (x.id === a.id ? { ...x, layerId } : x)));
                        }}
                        aria-label={t.moveToLayer}
                        className="min-h-[36px] max-w-24 min-w-0 shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-1 text-xs"
                      >
                        {layers.map((l) => (
                          <option key={l.id} value={l.id}>{l.name}</option>
                        ))}
                      </select>
                      <button
                        type="button"
                        className="inline-flex min-h-[36px] shrink-0 items-center px-1 text-[var(--err)]"
                        onClick={() => {
                          pushHistory();
                          setAngles((prev) => prev.filter((x) => x.id !== a.id));
                        }}
                        aria-label={`${t.deleteMeasurement} ${a.label}`}
                      >
                        {t.deleteMeasurement}
                      </button>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}

            <div className="mt-2 border-t border-[var(--border)] pt-2">
              <h3 className="mb-1 text-xs font-semibold">{t.pinsLabel} · {t.localOnlyNote}</h3>
              {pins.filter((p) => visibleLayerIds.has(p.layerId ?? 'default')).length === 0 ? (
                <p className="rounded-[var(--r-sm)] border border-dashed border-[var(--border)] bg-[var(--surface-tint)] px-2.5 py-2 text-xs st-mute">{pinMode ? t.pinPlaceHint : t.addPinMode}</p>
              ) : (
                <ul className="flex flex-col gap-1">
                  {pins.filter((p) => visibleLayerIds.has(p.layerId ?? 'default')).map((p) => (
                    <li key={p.id} className="rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1 text-xs">
                      <button
                        type="button"
                        className="block min-h-[44px] w-full py-0.5 text-start"
                        onClick={() => { if (selected) handleRef.current?.frameModel(selected.id); }}
                      >
                        <span className="tnum block break-words st-mute">◈ {p.point.x.toFixed(2)}, {p.point.y.toFixed(2)}, {p.point.z.toFixed(2)}</span>
                      </button>
                      {editingPinId === p.id ? (
                        <div className="mt-1 flex flex-wrap items-center gap-1.5">
                          <input
                            className="min-h-[36px] min-w-0 grow basis-32 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs"
                            value={pinDraft}
                            maxLength={200}
                            onChange={(e) => setPinDraft(e.target.value)}
                            onKeyDown={(e) => {
                              if (e.key === 'Escape') setEditingPinId(null);
                            }}
                            placeholder={t.pinNotePh}
                            aria-label={t.pinNotePh}
                            autoFocus
                          />
                          <select
                            value={p.layerId ?? 'default'}
                            onChange={(e) => {
                              pushHistory();
                              const layerId = e.target.value || null;
                              setPins((prev) => prev.map((x) => (x.id === p.id ? { ...x, layerId } : x)));
                            }}
                            aria-label={t.moveToLayer}
                            className="min-h-[36px] max-w-24 min-w-0 shrink-0 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-1 text-xs"
                          >
                            {layers.map((l) => (
                              <option key={l.id} value={l.id}>{l.name}</option>
                            ))}
                          </select>
                          <SecondaryButton
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs"
                            onClick={() => {
                              pushHistory();
                              setPins((prev) => prev.map((x) => (x.id === p.id ? { ...x, note: pinDraft } : x)));
                              setEditingPinId(null);
                            }}
                          >
                            {t.save}
                          </SecondaryButton>
                          <SecondaryButton className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs" onClick={() => setEditingPinId(null)}>{t.cancel}</SecondaryButton>
                        </div>
                      ) : (
                        <div className="mt-1 flex flex-wrap items-center gap-1.5">
                          <span className="min-w-0 flex-1 basis-24 break-words">{p.note || '—'}</span>
                          <SecondaryButton
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] shrink-0 !py-1 text-xs"
                            onClick={() => { setEditingPinId(p.id); setPinDraft(p.note); }}
                          >
                            {t.renameMeasurement}
                          </SecondaryButton>
                          <button
                            type="button"
                            className="inline-flex min-h-[36px] shrink-0 items-center px-1 text-[var(--err)]"
                            onClick={() => {
                              pushHistory();
                              setPins((prev) => prev.filter((x) => x.id !== p.id));
                              if (editingPinId === p.id) setEditingPinId(null);
                            }}
                            aria-label={`${t.deleteMeasurement} ${p.id}`}
                          >
                            {t.deleteMeasurement}
                          </button>
                        </div>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </div>

          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.transformLabel}</h2>
            <p className="mb-2 text-xs st-faint">{t.gizmoHint}</p>
            {selected ? (
              <>
                {selected.locked ? <p className="mb-2 text-xs st-mute">{t.lockedModel}</p> : null}
                <div role="group" aria-label={t.transformLabel} className="mb-2 flex flex-wrap gap-1.5">
                  {(['off', 'translate', 'rotate'] as const).map((mode) => (
                    <SecondaryButton
                      key={mode}
                      title={mode === 'off' ? t.transformOff : mode === 'translate' ? t.transformMove : t.transformRotate}
                      aria-pressed={mode === 'off' ? gizmo === null : gizmo?.modelId === selected.id && gizmo?.mode === mode}
                      disabled={(mode !== 'off' && selected.renderMode === 'points') || (mode !== 'off' && !!selected.locked)}
                      onClick={() => {
                        if (mode === 'off') setGizmo(null);
                        else {
                          setSelectedId(selected.id);
                          setGizmo({ modelId: selected.id, mode });
                        }
                      }}
                    >
                      {mode === 'off' ? t.transformOff : mode === 'translate' ? t.transformMove : t.transformRotate}
                    </SecondaryButton>
                  ))}
                  <SecondaryButton
                    title={t.resetTransform}
                    disabled={!!selected.locked}
                    onClick={() => {
                      pushHistory();
                      setLoadedModels((prev) => prev.map((m) =>
                        m.id === selected.id
                          ? { ...m, position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0, quaternion: undefined }
                          : m));
                    }}
                  >
                    {t.resetTransform}
                  </SecondaryButton>
                </div>
                <div className="grid grid-cols-3 gap-1.5">
                  {(['x', 'y', 'z'] as const).map((axis) => (
                    <label key={`pos-${axis}`} className="block text-xs st-mute">
                      {axis.toUpperCase()}
                      <input
                        type="number"
                        step="0.1"
                        disabled={!!selected.locked}
                        value={posDraft[axis] === '' ? selected.position[axis].toFixed(2) : posDraft[axis]}
                        onChange={(e) => setPosDraft((d) => ({ ...d, [axis]: e.target.value }))}
                        onBlur={() => {
                          const v = Number(posDraft[axis]);
                          setPosDraft((d) => ({ ...d, [axis]: '' }));
                          if (!Number.isFinite(v)) return;
                          pushHistory();
                          setLoadedModels((prev) => prev.map((m) =>
                            m.id === selected.id ? { ...m, position: { ...m.position, [axis]: v } } : m));
                        }}
                        aria-label={`position ${axis}`}
                        dir="ltr"
                        className="tnum mt-0.5 min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-2 text-xs"
                      />
                    </label>
                  ))}
                </div>
                <div className="mt-1.5 grid grid-cols-2 gap-1.5">
                  {(['y', 'x'] as const).map((axis) => (
                    <label key={`rot-${axis}`} className="block text-xs st-mute">
                      {axis === 'y' ? 'Yaw°' : 'Pitch°'}
                      <input
                        type="number"
                        step="5"
                        disabled={!!selected.locked}
                        value={rotDraft[axis] === '' ? ((axis === 'y' ? selected.rotationY : selected.rotationX) * 180 / Math.PI).toFixed(0) : rotDraft[axis]}
                        onChange={(e) => setRotDraft((d) => ({ ...d, [axis]: e.target.value }))}
                        onBlur={() => {
                          const v = Number(rotDraft[axis]);
                          setRotDraft((d) => ({ ...d, [axis]: '' }));
                          if (!Number.isFinite(v)) return;
                          pushHistory();
                          const rad = (v * Math.PI) / 180;
                          setLoadedModels((prev) => prev.map((m) =>
                            m.id === selected.id
                              ? { ...m, quaternion: undefined, ...(axis === 'y' ? { rotationY: rad } : { rotationX: rad }) }
                              : m));
                        }}
                        aria-label={`rotation ${axis}`}
                        dir="ltr"
                        className="tnum mt-0.5 min-h-[44px] w-full rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 py-2 text-xs"
                      />
                    </label>
                  ))}
                </div>
                {/* Batch79 3D-32: technical transform matrix (position + orientation + scale). */}
                <div className="mt-1.5 rounded-[var(--r-sm)] border border-[var(--border)] p-2">
                  <p className="mb-1 text-xs font-semibold">{t.matrixInspector}</p>
                  <p className="tnum grid grid-cols-4 gap-0.5 text-center text-[0.7rem] leading-5" dir="ltr">
                    {matrixOf(selected).map((v, i) => (
                      <span key={i} className="min-w-0 break-all rounded bg-[var(--surface-tint)] px-0.5">{v}</span>
                    ))}
                  </p>
                </div>
              </>
            ) : (
              <p className="text-xs st-mute">{t.selectModel}</p>
            )}
            <div className="mt-2 flex flex-wrap gap-1.5 border-t border-[var(--border)] pt-2">
              <SecondaryButton disabled={undoStack.length === 0} onClick={undo} title={t.undoLabel}>
                {t.undoLabel}
              </SecondaryButton>
              <SecondaryButton disabled={redoStack.length === 0} onClick={redo} title={t.redoLabel}>
                {t.redoLabel}
              </SecondaryButton>
            </div>
          </div>

          {/* Batch80 DS-WF: asset-anchored review notes (case notes with the
              loaded asset attached; append-only per domain rules). */}
          {caseId && measuringAssetId ? (
            <>
              <ReviewNotesPanel caseId={caseId} assetId={measuringAssetId} orgId={orgId ?? ''} />
              {/* Batch82: durable design→production handoff (exact version +
                  optional receiving task; preflight-gated, never clinical). */}
              <HandoffPanel
                caseId={caseId}
                assetId={measuringAssetId}
                assetVersion={(attachments ?? []).find((a) => a.assetId === measuringAssetId)?.version ?? null}
                orgId={orgId ?? ''}
              />
            </>
          ) : null}

          {/* Batch79 3D-03: explicit scale calibration (non-destructive). */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.scaleWizard}</h2>
            {!selected ? (
              <p className="text-xs st-mute">{t.noLoadedModels}</p>
            ) : (
              <>
                <p className="tnum mb-2 break-words text-xs st-mute">
                  {t.scaleOriginal}: {selectedDims ? formatExtents(selectedDims, 2) : t.studioScaleUnavailable} · {t.scaleDisplayed}: ×{selected.scaleFactor ?? 1}
                </p>
                {!scaleOpen ? (
                  <SecondaryButton
                    type="button"
                    className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                    onClick={() => {
                      setScaleOpen(true);
                      setScaleFactor(String(selected.scaleFactor ?? 1));
                      setScaleUnit(selected.scaleUnit === 'mm' ? 'mm' : selected.scaleUnit === 'cm' ? 'cm' : selected.scaleUnit === 'custom' ? 'custom' : 'unknown');
                    }}
                  >
                    {t.scaleWizard}
                  </SecondaryButton>
                ) : (
                  <div className="flex flex-col gap-1.5 text-xs">
                    <label className="flex items-center gap-1.5">
                      <span className="w-20 shrink-0 st-mute">{t.scaleUnit}</span>
                      <select
                        value={scaleUnit}
                        onChange={(e) => setScaleUnit(e.target.value as 'unknown' | 'mm' | 'cm' | 'custom')}
                        aria-label={t.scaleUnit}
                        className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                      >
                        <option value="unknown">{t.scaleUnknownUnit}</option>
                        <option value="mm">mm</option>
                        <option value="cm">cm</option>
                        <option value="custom">{t.scaleReference}</option>
                      </select>
                    </label>
                    {scaleUnit === 'custom' ? (
                      <>
                        <label className="flex items-center gap-1.5">
                          <span className="w-20 shrink-0 st-mute">{t.scaleReference}</span>
                          <input
                            type="number"
                            min={0.0001}
                            step="any"
                            value={scaleRef}
                            onChange={(e) => setScaleRef(e.target.value)}
                            aria-label={t.scaleReference}
                            className="tnum min-h-[36px] w-full min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                          />
                        </label>
                        <p className="break-words text-xs st-faint">
                          {t.scaleMeasured}: {selectedLargestExtent !== null ? selectedLargestExtent.toFixed(3) : '—'} → ×
                          {selectedLargestExtent !== null && Number.isFinite(Number(scaleRef)) && Number(scaleRef) > 0
                            ? (Number(scaleRef) / selectedLargestExtent).toFixed(4)
                            : '—'}
                        </p>
                      </>
                    ) : null}
                    <label className="flex items-center gap-1.5">
                      <span className="w-20 shrink-0 st-mute">{t.scaleResult}</span>
                      <input
                        type="number"
                        min={0.0001}
                        step="any"
                        value={scaleFactor}
                        disabled={scaleUnit === 'custom'}
                        onChange={(e) => setScaleFactor(e.target.value)}
                        aria-label={t.scaleResult}
                        className="tnum min-h-[36px] w-full min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                      />
                    </label>
                    <div className="flex flex-wrap gap-1.5">
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        disabled={selected.locked || (scaleUnit === 'custom' && selectedLargestExtent === null)}
                        title={selected.locked ? t.lockedModel : undefined}
                        onClick={() => {
                          // Custom reference: factor = known length / largest
                          // measured extent (explicit, shown above).
                          const measured = selectedLargestExtent;
                          const factor = scaleUnit === 'custom'
                            ? (measured !== null && measured > 0 && Number.isFinite(Number(scaleRef))
                              ? Number(scaleRef) / measured
                              : NaN)
                            : Number(scaleFactor);
                          const unit: string | null = scaleUnit === 'unknown' ? null : scaleUnit;
                          pushHistory();
                          setLoadedModels((prev) => prev.map((m) =>
                            m.id === selected.id
                              ? { ...m, scaleFactor: Number.isFinite(factor) && factor > 0 ? factor : 1, scaleUnit: unit, scaleConfirmed: scaleUnit !== 'unknown' }
                              : m));
                          setScaleOpen(false);
                        }}
                      >
                        {t.scaleApply}
                      </SecondaryButton>
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        onClick={() => setScaleOpen(false)}
                      >
                        {t.cancel}
                      </SecondaryButton>
                    </div>
                    <p className="text-xs st-faint">
                      {selected.scaleConfirmed ? t.scaleConfirmedNote : t.scaleUnconfirmedNote}
                    </p>
                  </div>
                )}
              </>
            )}
          </div>

          {/* Batch79 3D-31/32/33/35: manual rigid alignment + deviation. */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.alignPanel}</h2>
            {loadedModels.length < 2 ? (
              <p className="text-xs st-mute">{t.alignNeedTwo}</p>
            ) : (
              <div className="flex flex-col gap-1.5 text-xs">
                <label className="flex items-center gap-1.5">
                  <span className="w-20 shrink-0 st-mute">{t.alignSource}</span>
                  <select
                    value={alignSourceId}
                    onChange={(e) => { setAlignSourceId(e.target.value); setAlignPairs([]); setAlignResult(null); setDeviation(null); setAlignPre(null); }}
                    aria-label={t.alignSource}
                    className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                  >
                    <option value="">—</option>
                    {loadedModels.map((m) => (
                      <option key={m.id} value={m.id}>{m.name}</option>
                    ))}
                  </select>
                </label>
                <label className="flex items-center gap-1.5">
                  <span className="w-20 shrink-0 st-mute">{t.alignRef}</span>
                  <select
                    value={alignRefId}
                    onChange={(e) => { setAlignRefId(e.target.value); setAlignPairs([]); setAlignResult(null); setDeviation(null); setAlignPre(null); }}
                    aria-label={t.alignRef}
                    className="min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                  >
                    <option value="">—</option>
                    {loadedModels.filter((m) => m.id !== alignSourceId).map((m) => (
                      <option key={m.id} value={m.id}>{m.name}</option>
                    ))}
                  </select>
                </label>
                {alignSourceId && alignRefId ? (
                  <>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                      aria-pressed={alignArmed}
                      onClick={() => {
                        setAlignArmed((v) => {
                          const next = !v;
                          if (next) {
                            setAlignStage(null);
                            setMeasureMode('off');
                            setPinMode(false);
                            setAreaMode(false);
                            setProbeMode(false);
                            setLineMode(false);
                            setLinePending([]);
                            setPending([]);
                            setGizmo(null);
                          }
                          return next;
                        });
                      }}
                    >
                      {alignArmed ? t.alignStopPicking : t.alignPick}
                    </SecondaryButton>
                    <p className="tnum st-mute">{t.alignPairs}: {alignPairs.length}{alignStage ? ' + 1…' : ''}</p>
                    <div className="flex flex-wrap gap-1.5">
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        disabled={alignPairs.length < 3}
                        onClick={() => {
                          const src = alignPairs.map((p) => p.s);
                          const ref = alignPairs.map((p) => p.r);
                          setAlignResult(kabsch(src, ref));
                        }}
                      >
                        {t.alignValidate}
                      </SecondaryButton>
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                        disabled={alignPairs.length === 0}
                        onClick={() => { setAlignPairs([]); setAlignStage(null); setAlignResult(null); setDeviation(null); }}
                      >
                        {t.alignClear}
                      </SecondaryButton>
                    </div>
                    {alignResult === null && alignPairs.length >= 3 ? (
                      <p className="text-xs st-err">{t.alignInvalid}</p>
                    ) : null}
                    {alignResult ? (
                      <>
                        <p className="tnum st-mute">{t.alignRms}: {alignResult.rms.toFixed(4)}</p>
                        <div className="flex flex-wrap gap-1.5">
                          <SecondaryButton
                            type="button"
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                            onClick={() => {
                              const m = loadedModels.find((x) => x.id === alignSourceId);
                              if (m && !alignPre) setAlignPre({ position: { ...m.position }, quaternion: m.quaternion });
                              const q = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().set(
                                alignResult.rotation[0], alignResult.rotation[1], alignResult.rotation[2], 0,
                                alignResult.rotation[3], alignResult.rotation[4], alignResult.rotation[5], 0,
                                alignResult.rotation[6], alignResult.rotation[7], alignResult.rotation[8], 0,
                                0, 0, 0, 1,
                              ));
                              pushHistory();
                              setLoadedModels((prev) => prev.map((x) => x.id === alignSourceId
                                ? {
                                    ...x,
                                    position: { x: alignResult.translation.x, y: alignResult.translation.y, z: alignResult.translation.z },
                                    quaternion: [q.x, q.y, q.z, q.w] as [number, number, number, number],
                                    rotationY: 0, rotationX: 0,
                                  }
                                : x));
                            }}
                          >
                            {t.alignApply}
                          </SecondaryButton>
                          <SecondaryButton
                            type="button"
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                            onClick={() => {
                              pushHistory();
                              const lock = loadedModels.find((x) => x.id === alignSourceId)?.locked ?? false;
                              updateModel(alignSourceId, { locked: !lock }, false);
                            }}
                          >
                            {(loadedModels.find((x) => x.id === alignSourceId)?.locked) ? t.unlockModel : t.lockModel}
                          </SecondaryButton>
                          <SecondaryButton
                            type="button"
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                            disabled={!alignPre}
                            onClick={() => {
                              if (!alignPre) return;
                              pushHistory();
                              setLoadedModels((prev) => prev.map((x) => x.id === alignSourceId
                                ? { ...x, position: { ...alignPre.position }, quaternion: alignPre.quaternion, rotationY: 0, rotationX: 0 }
                                : x));
                              setAlignPre(null);
                              setAlignResult(null);
                              setDeviation(null);
                            }}
                          >
                            {t.alignReset}
                          </SecondaryButton>
                        </div>
                        <p className="text-xs st-faint">{t.alignLockNote}</p>
                        <div className="flex flex-wrap gap-1.5">
                          <SecondaryButton
                            type="button"
                            className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                            onClick={() => {
                              const s = loadedModels.find((x) => x.id === alignSourceId);
                              const r = loadedModels.find((x) => x.id === alignRefId);
                              if (!s || !r) return;
                              const sp = s.geometry.getAttribute('position') as THREE.BufferAttribute | undefined;
                              const rp = r.geometry.getAttribute('position') as THREE.BufferAttribute | undefined;
                              if (!sp || !rp) return;
                              // Deviation compares world-space geometry, applying each
                              // model's current position/rotation/scale transform.
                              const toWorld = (arr: ArrayLike<number>, m: LoadedModel) => {
                                const q = m.quaternion
                                  ? new THREE.Quaternion(m.quaternion[0], m.quaternion[1], m.quaternion[2], m.quaternion[3])
                                  : new THREE.Quaternion().setFromEuler(new THREE.Euler(m.rotationX, m.rotationY, 0));
                                const sc = m.scaleFactor ?? 1;
                                const mat = new THREE.Matrix4().compose(
                                  new THREE.Vector3(m.position.x, m.position.y, m.position.z),
                                  q,
                                  new THREE.Vector3(sc, sc, sc),
                                );
                                const out = new Float32Array(arr.length);
                                const v = new THREE.Vector3();
                                for (let i = 0; i + 2 < arr.length; i += 3) {
                                  v.set(Number(arr[i]), Number(arr[i + 1]), Number(arr[i + 2])).applyMatrix4(mat);
                                  out[i] = v.x; out[i + 1] = v.y; out[i + 2] = v.z;
                                }
                                return out;
                              };
                              const d = sampledDeviation(
                                toWorld(sp.array as unknown as ArrayLike<number>, s),
                                toWorld(rp.array as unknown as ArrayLike<number>, r),
                                1500,
                              );
                              setDeviation({ mean: d.mean, max: d.max, sampled: d.sampled, capped: d.capped });
                            }}
                          >
                            {t.deviationRun}
                          </SecondaryButton>
                          {deviation ? (
                            <span className="tnum min-w-0 break-words st-mute">μ {deviation.mean.toFixed(3)} · max {deviation.max.toFixed(3)} · n {deviation.sampled}{deviation.capped ? ` · ${t.sampledApprox}` : ''}</span>
                          ) : null}
                        </div>
                        <p className="text-xs st-faint">{t.deviationNote}</p>
                      </>
                    ) : null}
                  </>
                ) : null}
              </div>
            )}
          </div>

          {/* Batch79 3D-36/37: annotation layers + line markup. */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.layerPanel}</h2>
            <ul className="mb-2 flex flex-col gap-1">
              {layers.map((l) => {
                const count = pins.filter((p) => (p.layerId ?? 'default') === l.id).length
                  + angles.filter((a) => (a.layerId ?? 'default') === l.id).length;
                return (
                  <li key={l.id} className="flex flex-wrap items-center gap-1.5 text-xs">
                    {renamingColId === `layer:${l.id}` ? (
                      <form
                        className="flex min-w-0 flex-1 gap-1"
                        onSubmit={(e) => {
                          e.preventDefault();
                          const name = renamingColName.trim();
                          if (name) {
                            setLayers((prev) => prev.map((x) => (x.id === l.id ? { ...x, name } : x)));
                            persistLayers(layers.map((x) => (x.id === l.id ? { ...x, name } : x)));
                          }
                          setRenamingColId(null);
                        }}
                      >
                        <input
                          value={renamingColName}
                          onChange={(e) => setRenamingColName(e.target.value)}
                          maxLength={60}
                          autoFocus
                          aria-label={t.renameCollection}
                          className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                        />
                        <SecondaryButton type="submit" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs">{t.save}</SecondaryButton>
                      </form>
                    ) : (
                      <button
                        type="button"
                        onClick={() => {
                          const next = layers.map((x) => (x.id === l.id ? { ...x, visible: !x.visible } : x));
                          setLayers(next);
                          persistLayers(next);
                        }}
                        aria-pressed={l.visible}
                        title={t.layerPanel}
                        className="tnum min-h-[36px] min-w-0 flex-1 truncate text-start hover:text-[var(--accent-ink)]"
                      >
                        {l.visible ? '▾' : '▸'} {l.name} ({count})
                      </button>
                    )}
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                      onClick={() => { setRenamingColId(`layer:${l.id}`); setRenamingColName(l.name); }}
                    >
                      {t.rename}
                    </SecondaryButton>
                    {layers.length > 1 ? (
                      <SecondaryButton
                        type="button"
                        className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                        aria-label={`${t.delete}: ${l.name}`}
                        onClick={() => {
                          const next = layers.filter((x) => x.id !== l.id);
                          setLayers(next);
                          persistLayers(next);
                          setPins((prev) => prev.map((p) => ((p.layerId ?? 'default') === l.id ? { ...p, layerId: 'default' } : p)));
                          setAngles((prev) => prev.map((a) => ((a.layerId ?? 'default') === l.id ? { ...a, layerId: 'default' } : a)));
                        }}
                      >
                        {t.delete}
                      </SecondaryButton>
                    ) : null}
                  </li>
                );
              })}
            </ul>
            <form
              className="mb-2 flex gap-1.5"
              onSubmit={(e) => {
                e.preventDefault();
                const name = layerName.trim();
                if (!name) return;
                const next = [...layers, { id: newId('layer'), name, visible: true }];
                setLayers(next);
                persistLayers(next);
                setLayerName('');
              }}
            >
              <input
                value={layerName}
                onChange={(e) => setLayerName(e.target.value)}
                maxLength={60}
                placeholder={t.newLayer}
                aria-label={t.newLayer}
                className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton type="submit" disabled={!layerName.trim()} className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">
                {t.addLayer}
              </SecondaryButton>
            </form>
            <div className="flex flex-wrap gap-1.5">
              <SecondaryButton
                type="button"
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                aria-pressed={lineMode}
                onClick={() => {
                  setLineMode((v) => !v);
                  setLinePending([]);
                  setMeasureMode('off');
                  setPinMode(false);
                  setAreaMode(false);
                  setProbeMode(false);
                  setAlignArmed(false);
                  setAlignStage(null);
                  setPending([]);
                }}
              >
                {t.lineTool}
              </SecondaryButton>
              {lineMode ? <span className="min-w-0 self-center break-words text-xs st-mute">{t.lineHint}</span> : null}
            </div>
            {linePending.length > 0 ? (
              <div className="mt-1.5 flex flex-wrap items-center gap-1.5 text-xs">
                <span className="tnum st-mute">{linePending.length} / 2</span>
                {linePending.length === 2 ? (
                  <>
                    <input
                      value={label}
                      onChange={(e) => setLabel(e.target.value)}
                      maxLength={80}
                      placeholder={t.labelPh}
                      aria-label={t.labelPh}
                      className="tnum min-h-[36px] min-w-0 grow basis-32 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
                    />
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                      onClick={() => {
                        const [a, b] = linePending;
                        setLines((prev) => [...prev, { id: newId('line'), label: label.trim() || `line ${prev.length + 1}`, a: { ...a }, b: { ...b } }]);
                        setLinePending([]);
                        setLabel('');
                      }}
                    >
                      {t.save}
                    </SecondaryButton>
                  </>
                ) : null}
                <SecondaryButton
                  type="button"
                  className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                  onClick={() => setLinePending([])}
                >
                  {t.discard}
                </SecondaryButton>
              </div>
            ) : null}
            {lines.length > 0 ? (
              <ul className="tnum mt-1.5 flex flex-col gap-1 text-xs">
                {lines.map((l) => (
                  <li key={l.id} className="flex items-center justify-between gap-1.5 rounded-[var(--r-sm)] border border-[var(--border)] px-2 py-1.5">
                    <span className="min-w-0 break-words">{l.label} · {Math.hypot(l.b.x - l.a.x, l.b.y - l.a.y, l.b.z - l.a.z).toFixed(3)}</span>
                    <button
                      type="button"
                      aria-label={`${t.delete}: ${l.label}`}
                      className="inline-flex min-h-[36px] shrink-0 items-center justify-center px-2 text-[var(--err)]"
                      onClick={() => setLines((prev) => prev.filter((x) => x.id !== l.id))}
                    >
                      ×
                    </button>
                  </li>
                ))}
              </ul>
            ) : null}
          </div>

          {/* Batch79 3D-38/39: viewpoints, snapshots, session presets (browser-local). */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.viewpointPanel}</h2>
            <form
              className="mb-2 flex gap-1.5"
              onSubmit={(e) => {
                e.preventDefault();
                const cam = handleRef.current?.getCameraState();
                if (!cam) return;
                const name = vpName.trim() || `view ${viewpoints.length + 1}`;
                const next = [...viewpoints, { id: newId('vp'), name, position: cam.position, target: cam.target, createdAtUtc: new Date().toISOString() }];
                setViewpoints(next);
                writeJson(VIEWPOINTS_KEY, next);
                setVpName('');
              }}
            >
              <input
                value={vpName}
                onChange={(e) => setVpName(e.target.value)}
                maxLength={60}
                placeholder={t.viewpointName}
                aria-label={t.viewpointName}
                className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton type="submit" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">{t.saveViewpoint}</SecondaryButton>
            </form>
            {viewpoints.length > 0 ? (
              <ul className="mb-2 flex flex-col gap-1">
                {viewpoints.map((v) => (
                  <li key={v.id} className="flex items-center gap-1.5 text-xs">
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] min-w-0 flex-1 !py-1 text-start text-xs"
                      onClick={() => handleRef.current?.setCameraState(v.position, v.target)}
                    >
                      <span className="block truncate">{v.name}</span>
                    </SecondaryButton>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                      aria-label={`${t.delete}: ${v.name}`}
                      onClick={() => {
                        const next = viewpoints.filter((x) => x.id !== v.id);
                        setViewpoints(next);
                        writeJson(VIEWPOINTS_KEY, next);
                      }}
                    >
                      {t.delete}
                    </SecondaryButton>
                  </li>
                ))}
              </ul>
            ) : null}
            <h2 className="mb-2 text-sm font-semibold">{t.snapshotPanel}</h2>
            <form
              className="mb-2 flex gap-1.5"
              onSubmit={(e) => {
                e.preventDefault();
                const cam = handleRef.current?.getCameraState();
                if (!cam) return;
                const name = snapName.trim() || `snapshot ${snapshots.length + 1}`;
                const next = [...snapshots, {
                  id: newId('snap'), name,
                  camera: { position: cam.position, target: cam.target },
                  visibleIds: loadedModels.filter((m) => m.visible).map((m) => m.id),
                  sectionOn, annotationsVisible,
                  createdAtUtc: new Date().toISOString(),
                }];
                setSnapshots(next);
                writeJson(SNAPSHOTS_KEY, next);
                setSnapName('');
              }}
            >
              <input
                value={snapName}
                onChange={(e) => setSnapName(e.target.value)}
                maxLength={60}
                placeholder={t.snapshotName}
                aria-label={t.snapshotName}
                className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton type="submit" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">{t.saveSnapshot}</SecondaryButton>
            </form>
            {snapshots.length > 0 ? (
              <ul className="mb-2 flex flex-col gap-1">
                {snapshots.map((s) => (
                  <li key={s.id} className="flex items-center gap-1.5 text-xs">
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] min-w-0 flex-1 !py-1 text-start text-xs"
                      onClick={() => {
                        handleRef.current?.setCameraState(s.camera.position, s.camera.target);
                        pushHistory();
                        setLoadedModels((prev) => prev.map((m) => ({ ...m, visible: s.visibleIds.includes(m.id) })));
                        setSectionOn(s.sectionOn);
                        setAnnotationsVisible(s.annotationsVisible);
                      }}
                    >
                      <span className="block truncate">{s.name}</span>
                    </SecondaryButton>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                      aria-label={`${t.delete}: ${s.name}`}
                      onClick={() => {
                        const next = snapshots.filter((x) => x.id !== s.id);
                        setSnapshots(next);
                        writeJson(SNAPSHOTS_KEY, next);
                      }}
                    >
                      {t.delete}
                    </SecondaryButton>
                  </li>
                ))}
              </ul>
            ) : null}
            <h2 className="mb-2 text-sm font-semibold">{t.sessionPanel}</h2>
            <form
              className="mb-2 flex gap-1.5"
              onSubmit={(e) => {
                e.preventDefault();
                const name = sessionName.trim() || `session ${sessions.length + 1}`;
                const next = [...sessions, { id: newId('sess'), name, lighting, navProfile: navProfileId, grid: gridVisible, axes: axesVisible, annotationsVisible }];
                setSessions(next);
                writeJson(SESSIONS_KEY, next);
                setSessionName('');
              }}
            >
              <input
                value={sessionName}
                onChange={(e) => setSessionName(e.target.value)}
                maxLength={60}
                placeholder={t.sessionName}
                aria-label={t.sessionName}
                className="tnum min-h-[36px] min-w-0 flex-1 rounded-[var(--r-sm)] border border-[var(--border)] bg-[var(--bg)] px-2 text-xs"
              />
              <SecondaryButton type="submit" className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs">{t.saveSession}</SecondaryButton>
            </form>
            {sessions.length > 0 ? (
              <ul className="mb-2 flex flex-col gap-1">
                {sessions.map((s) => (
                  <li key={s.id} className="flex items-center gap-1.5 text-xs">
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] min-w-0 flex-1 !py-1 text-start text-xs"
                      onClick={() => {
                        setLighting(s.lighting);
                        setNavProfileId(s.navProfile);
                        handleRef.current?.setNavProfile(NAV_PROFILES[s.navProfile]);
                        setGridVisible(s.grid);
                        setAxesVisible(s.axes);
                        setAnnotationsVisible(s.annotationsVisible);
                        writeJson(PREFS_KEY, { grid: s.grid, axes: s.axes, lighting: s.lighting, assumeMm, nav: s.navProfile });
                      }}
                    >
                      <span className="block truncate">{s.name}</span>
                    </SecondaryButton>
                    <SecondaryButton
                      type="button"
                      className="!min-h-[36px] max-[1279px]:!min-h-[44px] !px-2 !py-1 text-xs"
                      aria-label={`${t.delete}: ${s.name}`}
                      onClick={() => {
                        const next = sessions.filter((x) => x.id !== s.id);
                        setSessions(next);
                        writeJson(SESSIONS_KEY, next);
                      }}
                    >
                      {t.delete}
                    </SecondaryButton>
                  </li>
                ))}
              </ul>
            ) : null}
            <p className="text-xs st-faint">{t.localOnlyNote}</p>
          </div>

          {/* Batch79 3D-40: review package export (visible authorized state only). */}
          <div className="rounded-[var(--r-lg)] border border-[var(--border)] bg-[var(--surface)] p-3.5 shadow-[var(--shadow-1)]">
            <h2 className="mb-2 text-sm font-semibold">{t.exportPanel}</h2>
            <div className="flex flex-wrap gap-1.5">
              <SecondaryButton
                type="button"
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                disabled={exporting}
                onClick={() => void exportReview('json')}
              >
                {t.exportJson}
              </SecondaryButton>
              <SecondaryButton
                type="button"
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                disabled={exporting || (measurements.length === 0 && lines.length === 0 && pending.length === 0)}
                onClick={() => void exportReview('csv')}
              >
                {t.exportMeasurements}
              </SecondaryButton>
              <SecondaryButton
                type="button"
                className="!min-h-[36px] max-[1279px]:!min-h-[44px] !py-1 text-xs"
                disabled={exporting}
                onClick={() => void exportReview('png')}
              >
                {t.exportPng}
              </SecondaryButton>
            </div>
            <p className="mt-1.5 text-xs st-faint">{t.exportScopeNote}</p>
          </div>

          {busy ? <Loading compact /> : null}
          {error ? <ErrorBox error={error} /> : null}
        </aside>
      </div>
    </Page>
  );
}
