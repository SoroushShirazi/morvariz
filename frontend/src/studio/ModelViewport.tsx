// ModelViewport: three.js scene with strict lifecycle ownership.
// Owns: renderer, cameras, controls, lights, meshes, overlays, RAF loop, resize observer, listeners.
// Cleanup on unmount disposes everything (geometries owned by meshes created here are NOT
// disposed — parsed buffers belong to the caller/Studio state; only materials, helpers,
// overlay artefacts, renderer and controls are disposed).
// No WebGL → the parent renders ViewerFallback instead (the app keeps working).
//
// Two input paths (Studio uses the multi path; the legacy single path is preserved):
//   * legacy: `geometry` + measure/segment props (single implicit model id "main").
//   * multi: `models` array — each model keeps independent visibility, transform,
//     material, opacity and render mode. Measurement overlays attach to ONE overlay
//     model (overlayModelId, defaulting to the stats model) as CHILDREN of its mesh,
//     so transforms never detach annotations.
// Measurement: in measure mode a click (not a drag) raycasts the real mesh and reports
// the hit in MODEL space (mesh-local). Keyboard: when the canvas is focused and measuring,
// Enter/Space raycasts through the viewport centre (same surface logic, no pointer needed).

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { TransformControls } from 'three/examples/jsm/controls/TransformControls.js';
import { analyzeMesh } from './meshAnalysis';
import { useTheme } from '../theme/theme';
import { useLang } from '../i18n/lang';
import { SecondaryButton } from '../components/ui';

export type ViewPreset = 'iso' | 'front' | 'back' | 'side' | 'left' | 'right' | 'top' | 'bottom';

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export interface MeasurementSegment {
  id: string;
  a: Vec3;
  b: Vec3;
}

export type RenderMode = 'solid' | 'wireframe' | 'points' | 'normals' | 'density';
export type LightPreset = 'neutral' | 'soft' | 'contrast';

/** Batch79: navigation tuning profile (persisted via Studio prefs). */
export interface NavProfile {
  rotateSpeed: number;
  panSpeed: number;
  zoomSpeed: number;
  damping: boolean;
}

export interface ViewportModel {
  id: string;
  geometry: THREE.BufferGeometry;
  visible: boolean;
  /** sRGB hex, e.g. 0xd8dee6. */
  color: number;
  /** 0..1 (values < 1 enable transparency; the stored asset never changes). */
  opacity: number;
  renderMode: RenderMode;
  position: Vec3;
  rotationY: number;
  rotationX: number;
  /** Batch79: uniform scene scale (calibration/alignment only; source untouched). */
  scale?: number;
  /** Batch79: full orientation from manual alignment (overrides yaw/pitch). */
  quaternion?: [number, number, number, number];
}

export interface ViewportHandle {
  setPreset: (preset: ViewPreset) => void;
  fit: () => void;
  /** Frame one model (scene-tree "frame selection"). */
  frameModel: (modelId: string) => void;
  setWireframe: (on: boolean) => void;
  /** Visual-only clipping plane (world space): shows a section without touching geometry. */
  setClip: (enabled: boolean, offsetY: number) => void;
  /** Full section control: axis, flip, offset (world units along the axis). */
  setClipEx: (enabled: boolean, offset: number, axis: 'x' | 'y' | 'z', flip: boolean) => void;
  /** Frame the camera on two model-space points (measurement focus). */
  focusPoints: (a: Vec3, b: Vec3) => void;
  /** Batch79: frame a single model-space point (probe/hover focus). */
  focusPoint: (point: Vec3) => void;
  /** Batch79: read current camera pose (viewpoints/snapshots). */
  getCameraState: () => { position: Vec3; target: Vec3 } | null;
  /** Batch79: restore a saved camera pose. */
  setCameraState: (position: Vec3, target: Vec3) => void;
  /** Batch79: apply a navigation tuning profile. */
  setNavProfile: (profile: NavProfile | null) => void;
  /** Batch79: multiple independent clipping planes (world space). */
  setClipPlanes: (planes: { offset: number; axis: 'x' | 'y' | 'z'; flip: boolean }[] | null) => void;
  setGridVisible: (on: boolean) => void;
  setAxesVisible: (on: boolean) => void;
  setLighting: (preset: LightPreset) => void;
  setGizmo: (gizmo: { modelId: string; mode: 'translate' | 'rotate' } | null) => void;
  /** Synchronous render + PNG data URL (same task, so the buffer is valid). */
  capture: () => string | null;
}

interface Props {
  geometry: THREE.BufferGeometry | null;
  models?: ViewportModel[] | null;
  /** Model whose stats are reported via onStats (default: selected, else first visible). */
  statsModelId?: string | null;
  /** Model that owns the measurement overlays (default: stats model). */
  overlayModelId?: string | null;
  viewportLabel: string;
  onHandle?: (handle: ViewportHandle | null) => void;
  onStats?: (stats: { triangles: number; vertices: number; box: THREE.Box3 | null }) => void;
  measureMode?: boolean;
  onSurfacePoint?: (point: Vec3) => void;
  /** Model-space endpoints to draw (saved measurements + the in-progress pair). */
  segments?: MeasurementSegment[];
  /** Model-space point markers (the in-progress first/second point). */
  markers?: Vec3[];
  /** MP17: per-marker open state (true = open/attention, false = resolved). */
  markerStates?: boolean[];
  /** MP17: selected review anchor rendered with the selected marker style. */
  selectedMarker?: Vec3 | null;
  /** Segment drawn highlighted (user-selected measurement). */
  selectedId?: string | null;
  /** MP15: render reference lines/markers on top of the mesh (measurement overlay). */
  overlayOnTop?: boolean;
  gridVisible?: boolean;
  axesVisible?: boolean;
  /** Model ids showing a bounding-box helper (legacy single path uses "main"). */
  boxIds?: string[] | null;
  lighting?: LightPreset;
  gizmo?: { modelId: string; mode: 'translate' | 'rotate' } | null;
  onGizmoChange?: (modelId: string, position: Vec3, rotationY: number, rotationX: number) => void;
  /** MP16: camera pose changes for an explicit synchronized comparison. */
  onCameraChange?: (state: { position: Vec3; target: Vec3 }) => void;
  /** Click (not drag) selection when not measuring; null = empty-space click. */
  onPickModel?: (modelId: string | null) => void;
  /** Batch79: navigation tuning (rotate/pan/zoom speeds + damping). */
  navProfile?: NavProfile | null;
  /** Batch79: hover surface inspection (marker + info callback). */
  hoverEnabled?: boolean;
  onHover?: (info: { modelId: string; point: Vec3; faceIndex: number | null; normal: Vec3 | null } | null) => void;
  /** Batch79: triangle picking for area selection (overlay model only). */
  faceSelectMode?: boolean;
  onFaceSelect?: (modelId: string, faceIndex: number, point: Vec3) => void;
  /** Batch79: mesh-diagnostic overlays on the stats model (local space). */
  showBoundary?: boolean;
  showDegenerate?: boolean;
}

// Batch79: relative triangle-density colors (blue = sparse, red = dense).
// Per-vertex incident-face counts normalized to [0,1]; strictly relative to
// the single mesh, never a quality score. Cached per geometry.
const densityColorCache = new WeakMap<THREE.BufferGeometry, THREE.BufferAttribute>();
function densityColors(geometry: THREE.BufferGeometry): THREE.BufferAttribute {
  const cached = densityColorCache.get(geometry);
  if (cached) return cached;
  const position = geometry.getAttribute('position') as THREE.BufferAttribute | undefined;
  const count = position?.count ?? 0;
  const attr = new THREE.BufferAttribute(new Float32Array(count * 3), 3);
  if (position && count > 0) {
    const index = geometry.getIndex();
    const arr = index?.array as ArrayLike<number> | undefined;
    const faces = arr ? Math.floor(arr.length / 3) : Math.floor(count / 3);
    const touch = new Float32Array(count);
    for (let f = 0; f < faces; f++) {
      for (let k = 0; k < 3; k++) {
        const vi = arr ? arr[f * 3 + k] : f * 3 + k;
        if (vi >= 0 && vi < count) touch[vi] += 1;
      }
    }
    let peak = 0;
    for (let i = 0; i < count; i++) peak = Math.max(peak, touch[i]);
    const color = new THREE.Color();
    for (let i = 0; i < count; i++) {
      const t = peak > 0 ? touch[i] / peak : 0;
      color.setHSL(0.66 * (1 - t), 0.85, 0.5);
      attr.setXYZ(i, color.r, color.g, color.b);
    }
  }
  densityColorCache.set(geometry, attr);
  return attr;
}

let cachedWebgl: boolean | null = null;
export function webglAvailable(): boolean {
  // Batch79: probe once per page load. Every probe allocates a real GL
  // context that the browser only reclaims on GC; calling this per render
  // exhausted the context budget and killed the live viewport.
  if (cachedWebgl !== null) return cachedWebgl;
  try {
    const canvas = document.createElement('canvas');
    const gl =
      canvas.getContext('webgl2') ?? (canvas.getContext('webgl') as unknown);
    cachedWebgl = gl !== null && gl !== undefined;
    return cachedWebgl;
  } catch {
    cachedWebgl = false;
    return false;
  }
}

const MARKER_RADIUS = 0.012;

/** Release an overlay group's per-redraw buffers (line geometries; marker
 * sphere/materials are recreated per redraw — dispose is idempotent, so
 * sharing a redraw's items across the clear + effect-cleanup paths is safe). */
function disposeOverlayGroup(group: THREE.Group) {
  for (const child of [...group.children]) {
    group.remove(child);
    child.traverse((o) => {
      const g = (o as THREE.Mesh).geometry as THREE.BufferGeometry | undefined;
      g?.dispose?.();
      const m = (o as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
      if (Array.isArray(m)) m.forEach((x) => x.dispose());
      else m?.dispose();
    });
  }
}

/** Single source of truth for the viewport backdrop: the workspace --bg token. */
function cssWorkspaceBg(): string {
  if (typeof document === 'undefined') return '#101316';
  return getComputedStyle(document.documentElement).getPropertyValue('--bg').trim() || '#101316';
}

const LIGHT_LEVELS: Record<LightPreset, { key: number; fill: number; ambient: number }> = {
  neutral: { key: 1.6, fill: 0.5, ambient: 0.35 },
  soft: { key: 1.1, fill: 0.9, ambient: 0.55 },
  contrast: { key: 2.2, fill: 0.25, ambient: 0.15 },
};

const PRESET_DIRS: Record<ViewPreset, [number, number, number]> = {
  iso: [1, 0.7, 1.15],
  front: [0, 0.1, 1.4],
  back: [0, 0.1, -1.4],
  side: [1.4, 0.1, 0],
  left: [-1.4, 0.1, 0],
  right: [1.4, 0.1, 0],
  top: [0, 1.5, 0.001],
  bottom: [0, -1.5, -0.001],
};

export function ModelViewport({
  geometry,
  models = null,
  statsModelId = null,
  overlayModelId = null,
  viewportLabel,
  onHandle,
  onStats,
  measureMode = false,
  onSurfacePoint,
  segments = [],
  markers = [],
  markerStates = [],
  selectedMarker = null,
  selectedId = null,
  overlayOnTop = false,
  gridVisible = true,
  axesVisible = false,
  boxIds = null,
  lighting = 'neutral',
  gizmo = null,
  onGizmoChange,
  onCameraChange,
  onPickModel,
  navProfile = null,
  hoverEnabled = false,
  onHover,
  faceSelectMode = false,
  onFaceSelect,
  showBoundary = false,
  showDegenerate = false,
}: Props) {
  const mountRef = useRef<HTMLDivElement>(null);
  // Callbacks live in refs so changing them never rebuilds the scene or swaps meshes.
  const statsRef = useRef(onStats);
  const pointRef = useRef(onSurfacePoint);
  const measureRef = useRef(measureMode);
  const selectedRef = useRef(selectedId);
  const pickRef = useRef(onPickModel);
  const gizmoChangeRef = useRef(onGizmoChange);
  const hoverRef = useRef(onHover);
  const hoverEnabledRef = useRef(hoverEnabled);
  const faceSelectRef = useRef(faceSelectMode);
  const faceSelectCbRef = useRef(onFaceSelect);
  const cameraChangeRef = useRef(onCameraChange);
  statsRef.current = onStats;
  pointRef.current = onSurfacePoint;
  hoverRef.current = onHover;
  hoverEnabledRef.current = hoverEnabled;
  faceSelectRef.current = faceSelectMode;
  faceSelectCbRef.current = onFaceSelect;
  cameraChangeRef.current = onCameraChange;
  measureRef.current = measureMode;
  selectedRef.current = selectedId;
  pickRef.current = onPickModel;
  gizmoChangeRef.current = onGizmoChange;

  const { resolved } = useTheme();
  const { t } = useLang();
  const [glLost, setGlLost] = useState(false);
  const stateRef = useRef<{
    renderer: THREE.WebGLRenderer;
    scene: THREE.Scene;
    camera: THREE.PerspectiveCamera;
    controls: OrbitControls;
    meshes: Map<string, THREE.Mesh | THREE.Points>;
    overlayGroups: Map<string, THREE.Group>;
    frame: number;
    observer: ResizeObserver;
    renderOnce: () => void;
    reducedMotion: boolean;
    keyLight: THREE.DirectionalLight;
    fillLight: THREE.DirectionalLight;
    ambient: THREE.AmbientLight;
    grid: THREE.GridHelper;
    axes: THREE.AxesHelper;
    gizmoCtl: TransformControls | null;
    gizmoModelId: string | null;
    boxHelpers: Map<string, THREE.BoxHelper>;
    lighting: LightPreset;
  } | null>(null);
  // Clip intent survives geometry swaps: new materials re-apply it.
  // Batch79: N independent planes (world space, visual only).
  const clipPlanesRef = useRef<{ enabled: boolean; offset: number; axis: 'x' | 'y' | 'z'; flip: boolean }[]>([]);
  // Stable plane pool shared by every material (mutated in place so programs
  // are not recompiled on every offset drag).
  const clipPoolRef = useRef<THREE.Plane[]>([]);
  const gridRef = useRef(gridVisible);
  const axesRef = useRef(axesVisible);
  const lightRef = useRef<LightPreset>(lighting);
  const boxRef = useRef<string[] | null>(boxIds);
  gridRef.current = gridVisible;
  axesRef.current = axesVisible;
  lightRef.current = lighting;
  boxRef.current = boxIds;
  // boxIds arrives as a fresh array literal from some callers; depend on its
  // joined value so identity churn cannot retrigger the sync-stats effect loop.
  const boxIdsKey = (boxIds ?? []).join(',');

  // Active model list: multi path wins when provided (even when empty); otherwise
  // the legacy single geometry behaves as an implicit model id "main".
  const activeModels: (ViewportModel & { key: string })[] =
    models !== null && models !== undefined
      ? models.map((m) => ({ ...m, key: `${m.id}|${m.visible ? 1 : 0}` }))
      : geometry
        ? [{
            id: 'main', geometry, visible: true, color: 0xffffff, opacity: 1,
            renderMode: 'solid' as RenderMode, position: { x: 0, y: 0, z: 0 }, rotationY: 0, rotationX: 0,
            key: 'main|1',
          }]
        : [];

  const resolveTargetId = (meshes: Map<string, THREE.Mesh | THREE.Points>): string | null => {
    if (statsModelId && meshes.has(statsModelId)) return statsModelId;
    if (selectedRef.current && meshes.has(selectedRef.current)) return selectedRef.current;
    for (const [id, mesh] of meshes) {
      if (mesh.visible) return id;
    }
    const first = meshes.keys().next();
    return first.done ? null : first.value;
  };

  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    const bg = state.scene.background;
    if (bg instanceof THREE.Color) bg.set(cssWorkspaceBg());
    if (state.reducedMotion) state.renderOnce();
  }, [resolved]);

  // Scene lifecycle: init once.
  useEffect(() => {
    const mount = mountRef.current;
    if (!mount) return;

    const renderer = new THREE.WebGLRenderer({ antialias: true });
    const coarsePointer =
      typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(pointer: coarse)').matches;
    const applyPixelRatio = () => {
      // Cap DPR (3x+ displays at 2x, coarse pointers at 1.5x): inspection
      // detail preserved, fill-rate bounded on mobile GPUs. Re-evaluated on
      // every resize so moving windows across monitors never strands a ratio.
      renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, coarsePointer ? 1.5 : 2));
    };
    applyPixelRatio();
    renderer.localClippingEnabled = true;
    // CSS-driven display size (same overflow rationale as the landing hero).
    renderer.domElement.style.display = 'block';
    renderer.domElement.style.width = '100%';
    renderer.domElement.style.height = '100%';
    // Batch76: gesture ownership stays on the canvas only (never the page):
    // one-finger orbit/pinch need touch-action:none here; the app chrome keeps
    // its default manipulation behavior (no global zoom/UX breakage).
    renderer.domElement.style.touchAction = 'none';
    renderer.domElement.tabIndex = 0;
    // The focusable element itself carries the accessible name: a keyboard user
    // used to land on an unnamed canvas (only the wrapper was labelled).
    renderer.domElement.setAttribute('role', 'img');
    renderer.domElement.setAttribute('aria-label', `${viewportLabel} — ${t.studioViewportHint}`);
    renderer.domElement.setAttribute('aria-keyshortcuts', 'Escape');
    renderer.domElement.classList.add('studio-canvas');
    mount.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    scene.background = new THREE.Color(cssWorkspaceBg());

    const camera = new THREE.PerspectiveCamera(45, 1, 0.01, 1000);
    camera.position.set(3, 2.2, 3.5);

    const controls = new OrbitControls(camera, renderer.domElement);
    const prefersReducedMotion =
      typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    // Batch76: explicit touch mapping (documents the gesture contract):
    // one finger orbits, two fingers dolly+pan. Single-finger pan is
    // intentionally NOT bound — pan stays a two-finger gesture so orbit never
    // fights the scroll intent on touch layouts.
    controls.touches.ONE = THREE.TOUCH.ROTATE;
    controls.touches.TWO = THREE.TOUCH.DOLLY_PAN;
    // Reduced-motion: no damping inertia and no continuous RAF loop — the scene
    // renders on demand (controls change, geometry swap, overlay update) so the
    // viewport stays static unless the user acts.
    controls.enableDamping = !prefersReducedMotion;
    controls.dampingFactor = 0.08;
    controls.minDistance = 0.05;
    controls.maxDistance = 60;
    controls.zoomToCursor = !prefersReducedMotion;
    const emitCamera = () => cameraChangeRef.current?.({
      position: { x: camera.position.x, y: camera.position.y, z: camera.position.z },
      target: { x: controls.target.x, y: controls.target.y, z: controls.target.z },
    });
    controls.addEventListener('change', emitCamera);

    // Wheel capture is opt-in: scrolling over a 68dvh canvas must move the page
    // unless the user gave the viewport focus (click, tap or Tab). Escape
    // releases it again (handler below). OrbitControls itself no longer
    // preventDefaults the wheel while `enableZoom` is false.
    controls.enableZoom = false;
    const onCanvasFocus = () => { controls.enableZoom = true; };
    const onCanvasBlur = () => { controls.enableZoom = false; };
    const onCanvasPointerFocus = () => {
      if (document.activeElement !== renderer.domElement) {
        renderer.domElement.focus({ preventScroll: true });
      }
    };
    renderer.domElement.addEventListener('focus', onCanvasFocus);
    renderer.domElement.addEventListener('blur', onCanvasBlur);
    renderer.domElement.addEventListener('pointerdown', onCanvasPointerFocus);

    const keyLight = new THREE.DirectionalLight(0xffffff, LIGHT_LEVELS[lightRef.current].key);
    keyLight.position.set(4, 6, 5);
    scene.add(keyLight);
    const fillLight = new THREE.DirectionalLight(0xbfd0ff, LIGHT_LEVELS[lightRef.current].fill);
    fillLight.position.set(-5, 2, -4);
    scene.add(fillLight);
    const ambient = new THREE.AmbientLight(0xffffff, LIGHT_LEVELS[lightRef.current].ambient);
    scene.add(ambient);

    const grid = new THREE.GridHelper(10, 20, 0x3a4552, 0x232b34);
    grid.position.y = -1.2;
    grid.visible = gridRef.current;
    scene.add(grid);
    const axes = new THREE.AxesHelper(2.5);
    axes.visible = axesRef.current;
    scene.add(axes);

    const resize = () => {
      const width = mount.clientWidth || 1;
      const height = mount.clientHeight || 1;
      applyPixelRatio();
      renderer.setSize(width, height, false);
      camera.aspect = width / height;
      camera.updateProjectionMatrix();
      if (prefersReducedMotion) renderOnce();
    };

    let frame = 0;
    let suspended = false;
    const renderOnce = () => {
      controls.update();
      renderer.render(scene, camera);
    };
    const loop = () => {
      if (suspended) {
        frame = 0;
        return;
      }
      frame = requestAnimationFrame(loop);
      controls.update();
      renderer.render(scene, camera);
    };
    // Batch76: stop rendering while the tab is hidden or the viewer is
    // off-screen (mobile battery/CPU). Route unmount was previously the only
    // stop; the loop now idles without tearing anything down, and resumes on
    // visibility. Reduced-motion keeps its on-demand path untouched.
    const setSuspended = (on: boolean) => {
      if (on === suspended) return;
      suspended = on;
      if (suspended) {
        if (frame) cancelAnimationFrame(frame);
        frame = 0;
      } else if (!prefersReducedMotion) {
        frame = requestAnimationFrame(loop);
      }
    };
    const onVisibility = () => setSuspended(document.hidden);
    document.addEventListener('visibilitychange', onVisibility);
    const inView = new IntersectionObserver(
      (entries) => setSuspended(!entries.some((e) => e.isIntersecting)),
      { threshold: 0 },
    );
    inView.observe(mount);
    resize();
    const observer = new ResizeObserver(resize);
    observer.observe(mount);

    if (prefersReducedMotion) {
      renderOnce();
      controls.addEventListener('change', renderOnce);
    } else {
      loop();
    }

    const frameAll = () => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const box = new THREE.Box3();
      let empty = true;
      for (const mesh of stateNow.meshes.values()) {
        if (!mesh.visible) continue;
        box.expandByObject(mesh);
        empty = false;
      }
      if (empty) return;
      const center = box.getCenter(new THREE.Vector3());
      const sphere = box.getBoundingSphere(new THREE.Sphere());
      const distance = (Math.max(sphere.radius, 0.001) / Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.35;
      const direction = camera.position.clone().sub(controls.target);
      if (direction.lengthSq() < 1e-8) direction.set(1, 0.7, 1.15);
      direction.normalize();
      camera.position.copy(center).addScaledVector(direction, distance);
      controls.target.copy(center);
      camera.near = Math.max(sphere.radius / 1000, 0.001);
      camera.far = Math.max(sphere.radius * 1000, 100);
      camera.updateProjectionMatrix();
      controls.update();
      if (prefersReducedMotion) renderOnce();
    };

    const frameOne = (modelId: string) => {
      const stateNow = stateRef.current;
      const mesh = stateNow?.meshes.get(modelId);
      if (!stateNow || !mesh) return;
      const box = new THREE.Box3().setFromObject(mesh);
      if (box.isEmpty()) return;
      const center = box.getCenter(new THREE.Vector3());
      const sphere = box.getBoundingSphere(new THREE.Sphere());
      const distance = (Math.max(sphere.radius, 0.001) / Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.35;
      const direction = camera.position.clone().sub(controls.target);
      if (direction.lengthSq() < 1e-8) direction.set(1, 0.7, 1.15);
      direction.normalize();
      camera.position.copy(center).addScaledVector(direction, distance);
      controls.target.copy(center);
      controls.update();
      if (prefersReducedMotion) renderOnce();
    };

    const fit = () => frameAll();

    const setPreset = (preset: ViewPreset) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const box = new THREE.Box3();
      let empty = true;
      for (const mesh of stateNow.meshes.values()) {
        if (!mesh.visible) continue;
        box.expandByObject(mesh);
        empty = false;
      }
      const center = empty ? new THREE.Vector3() : box.getCenter(new THREE.Vector3());
      const radius = empty ? 1.5 : Math.max(box.getBoundingSphere(new THREE.Sphere()).radius, 0.001);
      const distance = (radius / Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.35;
      const dir = new THREE.Vector3(...PRESET_DIRS[preset]).normalize();
      camera.position.copy(center).addScaledVector(dir, distance);
      controls.target.copy(center);
      controls.update();
      if (prefersReducedMotion) renderOnce();
    };

    const setWireframe = (on: boolean) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      for (const mesh of stateNow.meshes.values()) {
        if (mesh instanceof THREE.Mesh) {
          const material = mesh.material as THREE.MeshStandardMaterial;
          material.wireframe = on && !material.userData.pointsMode;
        }
      }
      if (prefersReducedMotion) renderOnce();
    };

    // Axis-aware clip planes (world space). The pool is stable across calls;
    // only normal/constant move, so no material recompile is needed after the
    // first enable (needsUpdate on toggle handles the program switch).
    // Intent lives in clipPlanesRef so geometry swaps re-apply it.
    // Batch79: N independent planes (the legacy single-plane setters map to
    // a one-element list).
    const rebuildPool = () => {
      const pool = clipPoolRef.current;
      pool.length = 0;
      for (const p of clipPlanesRef.current) {
        if (!p.enabled) continue;
        const plane = new THREE.Plane();
        const sign = p.flip ? 1 : -1;
        plane.normal.set(
          p.axis === 'x' ? sign : 0,
          p.axis === 'y' ? sign : 0,
          p.axis === 'z' ? sign : 0,
        );
        plane.constant = p.flip ? -p.offset : p.offset;
        pool.push(plane);
      }
      return pool;
    };
    const applyClipToAll = () => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const pool = rebuildPool();
      for (const mesh of stateNow.meshes.values()) {
        if (!(mesh instanceof THREE.Mesh)) continue;
        const material = mesh.material as THREE.MeshStandardMaterial;
        const next = pool.length > 0 ? pool : null;
        const current = material.clippingPlanes;
        if ((current === null) !== (next === null)) {
          material.clippingPlanes = next;
          material.needsUpdate = true;
        } else {
          material.clippingPlanes = next;
        }
      }
    };
    const setClip = (enabled: boolean, offsetY: number) => {
      clipPlanesRef.current = [{ enabled, offset: offsetY, axis: 'y', flip: false }];
      applyClipToAll();
      if (prefersReducedMotion) renderOnce();
    };

    const setClipEx = (enabled: boolean, offset: number, axis: 'x' | 'y' | 'z', flip: boolean) => {
      clipPlanesRef.current = [{ enabled, offset, axis, flip }];
      applyClipToAll();
      if (prefersReducedMotion) renderOnce();
    };

    const setClipPlanes = (planes: { offset: number; axis: 'x' | 'y' | 'z'; flip: boolean }[] | null) => {
      clipPlanesRef.current = (planes ?? []).map((p) => ({ ...p, enabled: true }));
      applyClipToAll();
      if (prefersReducedMotion) renderOnce();
    };

    const focusPoint = (point: Vec3) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const v = new THREE.Vector3(point.x, point.y, point.z);
      const sphere = new THREE.Sphere();
      new THREE.Box3().setFromObject(stateNow.scene).getBoundingSphere(sphere);
      const radius = Math.max(sphere.radius, 0.001);
      const distance = (radius / Math.tan(THREE.MathUtils.degToRad(stateNow.camera.fov / 2))) * 0.6;
      const direction = stateNow.camera.position.clone().sub(stateNow.controls.target);
      if (direction.lengthSq() < 1e-8) direction.set(1, 0.7, 1.15);
      direction.normalize();
      stateNow.camera.position.copy(v).addScaledVector(direction, distance);
      stateNow.controls.target.copy(v);
      stateNow.controls.update();
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const getCameraState = () => {
      const stateNow = stateRef.current;
      if (!stateNow) return null;
      return {
        position: { x: stateNow.camera.position.x, y: stateNow.camera.position.y, z: stateNow.camera.position.z },
        target: { x: stateNow.controls.target.x, y: stateNow.controls.target.y, z: stateNow.controls.target.z },
      };
    };

    const setCameraState = (position: Vec3, target: Vec3) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      stateNow.camera.position.set(position.x, position.y, position.z);
      stateNow.controls.target.set(target.x, target.y, target.z);
      stateNow.controls.update();
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const setNavProfile = (profile: NavProfile | null) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const c = stateNow.controls;
      if (profile) {
        c.rotateSpeed = profile.rotateSpeed;
        c.panSpeed = profile.panSpeed;
        c.zoomSpeed = profile.zoomSpeed;
        c.enableDamping = profile.damping && !prefersReducedMotion;
      } else {
        c.rotateSpeed = 1;
        c.panSpeed = 1;
        c.zoomSpeed = 1;
        c.enableDamping = !prefersReducedMotion;
      }
      if (prefersReducedMotion) stateNow.renderOnce();
    };
    const focusPoints = (a: Vec3, b: Vec3) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const targetId = (() => {
        if (statsModelId && stateNow.meshes.has(statsModelId)) return statsModelId;
        const first = stateNow.meshes.keys().next();
        return first.done ? null : first.value;
      })();
      const mesh = targetId ? stateNow.meshes.get(targetId) : undefined;
      const toWorld = (p: Vec3) => {
        const v = new THREE.Vector3(p.x, p.y, p.z);
        if (mesh) {
          mesh.updateWorldMatrix(true, false);
          v.applyMatrix4(mesh.matrixWorld);
        }
        return v;
      };
      const pa = toWorld(a);
      const pb = toWorld(b);
      const center = pa.clone().add(pb).multiplyScalar(0.5);
      const length = Math.max(pa.distanceTo(pb), 0.001);
      const distance = (length / Math.tan(THREE.MathUtils.degToRad(stateNow.camera.fov / 2))) * 2.2;
      const direction = stateNow.camera.position.clone().sub(stateNow.controls.target);
      if (direction.lengthSq() < 1e-8) direction.set(1, 0.7, 1.15);
      direction.normalize();
      stateNow.camera.position.copy(center).addScaledVector(direction, distance);
      stateNow.controls.target.copy(center);
      stateNow.controls.update();
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const setGridVisible = (on: boolean) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      stateNow.grid.visible = on;
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const setAxesVisible = (on: boolean) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      stateNow.axes.visible = on;
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const setLighting = (preset: LightPreset) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      stateNow.lighting = preset;
      const levels = LIGHT_LEVELS[preset];
      stateNow.keyLight.intensity = levels.key;
      stateNow.fillLight.intensity = levels.fill;
      stateNow.ambient.intensity = levels.ambient;
      if (prefersReducedMotion) stateNow.renderOnce();
    };

    const detachGizmo = () => {
      const stateNow = stateRef.current;
      if (!stateNow?.gizmoCtl) return;
      stateNow.gizmoCtl.detach();
      stateNow.scene.remove(stateNow.gizmoCtl.getHelper());
      stateNow.gizmoCtl.dispose();
      stateNow.gizmoCtl = null;
      stateNow.gizmoModelId = null;
      stateNow.controls.enabled = true;
    };

    const setGizmo = (next: { modelId: string; mode: 'translate' | 'rotate' } | null) => {
      const stateNow = stateRef.current;
      if (!stateNow) return;
      detachGizmo();
      if (!next) {
        if (prefersReducedMotion) stateNow.renderOnce();
        return;
      }
      const mesh = stateNow.meshes.get(next.modelId);
      // The gizmo needs a real mesh (points clouds expose no surface to drag).
      if (!mesh || !(mesh instanceof THREE.Mesh)) return;
      const gizmoCtl = new TransformControls(stateNow.camera, renderer.domElement);
      gizmoCtl.setMode(next.mode);
      gizmoCtl.attach(mesh);
      gizmoCtl.addEventListener('dragging-changed', (event: { value: unknown }) => {
        const s = stateRef.current;
        if (!s) return;
        const dragging = event.value === true;
        s.controls.enabled = !dragging;
        // Commit on release: report the mesh transform back to the workspace.
        if (!dragging && s.gizmoModelId) {
          gizmoChangeRef.current?.(
            s.gizmoModelId,
            { x: mesh.position.x, y: mesh.position.y, z: mesh.position.z },
            mesh.rotation.y,
            mesh.rotation.x,
          );
        }
        if (prefersReducedMotion) s.renderOnce();
      });
      gizmoCtl.addEventListener('objectChange', () => {
        const s = stateRef.current;
        if (s?.reducedMotion) s.renderOnce();
      });
      stateNow.scene.add(gizmoCtl.getHelper());
      stateNow.gizmoCtl = gizmoCtl;
      stateNow.gizmoModelId = next.modelId;
    };

    const capture = (): string | null => {
      const stateNow = stateRef.current;
      if (!stateNow) return null;
      try {
        stateNow.renderOnce();
        return renderer.domElement.toDataURL('image/png');
      } catch {
        return null;
      }
    };

    // Click (not a drag) → raycast the real surface, report a model-space point
    // (measure mode), otherwise report the picked model for selection.
    const raycaster = new THREE.Raycaster();
    const pointer = new THREE.Vector2();
    let downX = 0;
    let downY = 0;
    const pickables = () => {
      const stateNow = stateRef.current;
      if (!stateNow) return [];
      return [...stateNow.meshes.values()].filter((m) => m.visible);
    };
    const onPointerDown = (event: PointerEvent) => {
      downX = event.clientX;
      downY = event.clientY;
    };
    const castAt = (event: PointerEvent) => {
      const stateNow = stateRef.current;
      if (!stateNow) return null;
      const list = pickables();
      if (list.length === 0) return null;
      const rect = renderer.domElement.getBoundingClientRect();
      pointer.x = ((event.clientX - rect.left) / rect.width) * 2 - 1;
      pointer.y = -((event.clientY - rect.top) / rect.height) * 2 + 1;
      raycaster.setFromCamera(pointer, camera);
      const withPoints = list.some((m) => !(m instanceof THREE.Mesh));
      if (withPoints) raycaster.params.Points = { threshold: 0.02 };
      const hits = raycaster.intersectObjects(list, false);
      if (hits.length === 0) return null;
      const hit = hits[0];
      let modelId: string | null = null;
      for (const [id, mesh] of stateNow.meshes) {
        if (mesh === hit.object) {
          modelId = id;
          break;
        }
      }
      return { modelId, hit };
    };
    const onPointerUp = (event: PointerEvent) => {
      if (Math.abs(event.clientX - downX) > 4 || Math.abs(event.clientY - downY) > 4) return;
      const found = castAt(event);
      if (faceSelectRef.current) {
        // Batch79: triangle picking for area selection (overlay model only).
        if (!found || !found.modelId) return;
        const stateNow = stateRef.current;
        const mesh = stateNow?.meshes.get(found.modelId);
        if (!mesh || !(mesh instanceof THREE.Mesh)) return;
        const overlayId = (() => {
          if (overlayModelId && stateNow?.meshes.has(overlayModelId)) return overlayModelId;
          return resolveTargetId(stateNow?.meshes ?? new Map());
        })();
        if (found.modelId !== overlayId) return;
        const faceIndex = found.hit.faceIndex ?? -1;
        if (faceIndex < 0) return;
        mesh.updateWorldMatrix(true, false);
        faceSelectCbRef.current?.(found.modelId, faceIndex, hitPointToModel(mesh, found.hit.point));
        return;
      }
      if (measureRef.current) {
        if (!found || !found.modelId) return;
        const stateNow = stateRef.current;
        const mesh = stateNow?.meshes.get(found.modelId);
        if (!mesh) return;
        // Measurements attach to the overlay model; clicks elsewhere are ignored
        // so points never land on the wrong model.
        const overlayId = (() => {
          if (overlayModelId && stateNow?.meshes.has(overlayModelId)) return overlayModelId;
          return resolveTargetId(stateNow?.meshes ?? new Map());
        })();
        if (found.modelId !== overlayId) return;
        mesh.updateWorldMatrix(true, false);
        const model = hitPointToModel(mesh, found.hit.point);
        pointRef.current?.(model);
        return;
      }
      pickRef.current?.(found?.modelId ?? null);
    };
    const hitPointToModel = (mesh: THREE.Object3D, world: THREE.Vector3): Vec3 => {
      mesh.updateWorldMatrix(true, false);
      const local = world.clone();
      mesh.worldToLocal(local);
      return { x: local.x, y: local.y, z: local.z };
    };
    renderer.domElement.addEventListener('pointerdown', onPointerDown);
    renderer.domElement.addEventListener('pointerup', onPointerUp);
    // Batch76: interrupted gestures (touch cancel, alert takeover) must not
    // leave a stale press anchor that a later tap would misread as a drag.
    const onPointerCancel = () => {
      downX = 0;
      downY = 0;
    };
    renderer.domElement.addEventListener('pointercancel', onPointerCancel);
    // Batch79: hover surface preview — a small marker follows the surface
    // plus model-space point / face / normal reported for the probe readout.
    // Throttled to one raycast per frame; hidden while dragging or when the
    // pointer leaves. Normals are geometry-space (= model space here).
    const hoverMarker = new THREE.Mesh(
      new THREE.SphereGeometry(1, 12, 12),
      new THREE.MeshBasicMaterial({ color: 0x59d0ff, transparent: true, opacity: 0.55, depthTest: false }),
    );
    hoverMarker.visible = false;
    hoverMarker.renderOrder = 999;
    scene.add(hoverMarker);
    let hoverQueued = false;
    const onPointerMove = (event: PointerEvent) => {
      if (!hoverEnabledRef.current || event.buttons !== 0 || hoverQueued) return;
      hoverQueued = true;
      requestAnimationFrame(() => {
        hoverQueued = false;
        const stateNow = stateRef.current;
        if (!stateNow) return;
        const found = castAt(event);
        if (!found || !found.modelId) {
          if (hoverMarker.visible) {
            hoverMarker.visible = false;
            hoverRef.current?.(null);
            if (stateNow.reducedMotion) stateNow.renderOnce();
          }
          return;
        }
        const mesh = stateNow.meshes.get(found.modelId);
        if (!mesh) return;
        mesh.updateWorldMatrix(true, false);
        const radius = Math.max(
          (mesh.geometry as THREE.BufferGeometry).boundingSphere?.radius ?? 1, 0.001,
        );
        hoverMarker.scale.setScalar(radius * 0.014);
        hoverMarker.position.copy(found.hit.point);
        hoverMarker.visible = true;
        const face = found.hit.face ?? null;
        hoverRef.current?.({
          modelId: found.modelId,
          point: hitPointToModel(mesh, found.hit.point),
          faceIndex: found.hit.faceIndex ?? null,
          normal: face ? { x: face.normal.x, y: face.normal.y, z: face.normal.z } : null,
        });
        if (stateNow.reducedMotion) stateNow.renderOnce();
      });
    };
    const onPointerLeave = () => {
      hoverMarker.visible = false;
      hoverRef.current?.(null);
    };
    renderer.domElement.addEventListener('pointermove', onPointerMove);
    renderer.domElement.addEventListener('pointerleave', onPointerLeave);
    // Batch76: an unhandled context loss used to freeze the viewer with no
    // feedback. Prevent the default (which would leave a dead canvas) and
    // surface the existing unavailable UI so the operator can reload or pick
    // another model instead of staring at a stale frame.
    const onGlLost = (event: Event) => {
      event.preventDefault();
      setGlLost(true);
    };
    renderer.domElement.addEventListener('webglcontextlost', onGlLost as EventListener);
    // Batch76: double-tap / double-click fits the workspace (same math as the
    // Fit button). Skipped while measuring so a rapid second point never
    // reframes the camera mid-measurement.
    const onDoubleClick = () => {
      if (measureRef.current) return;
      frameAll();
    };
    renderer.domElement.addEventListener('dblclick', onDoubleClick);

    // Keyboard measurement path: when the canvas is focused and measuring,
    // Enter/Space raycasts through the viewport centre (same surface logic as a
    // click) so keyboard-only operators can place points without a pointer.
    const onKeyDown = (event: KeyboardEvent) => {
      // Escape is the documented way out of the viewport's wheel/zoom capture:
      // the canvas drops focus, so the next wheel gesture scrolls the page.
      if (event.key === 'Escape') {
        controls.enableZoom = false;
        renderer.domElement.blur();
        return;
      }
      if (!measureRef.current) return;
      if (event.key !== 'Enter' && event.key !== ' ') return;
      const stateNow = stateRef.current;
      if (!stateNow) return;
      const overlayId = overlayModelId && stateNow.meshes.has(overlayModelId)
        ? overlayModelId
        : resolveTargetId(stateNow.meshes);
      const mesh = overlayId ? stateNow.meshes.get(overlayId) : undefined;
      if (!mesh || !overlayId) return;
      event.preventDefault();
      pointer.set(0, 0);
      raycaster.setFromCamera(pointer, camera);
      if (!(mesh instanceof THREE.Mesh)) raycaster.params.Points = { threshold: 0.02 };
      const hit = raycaster.intersectObject(mesh, false)[0];
      if (!hit) return;
      const model = hitPointToModel(mesh, hit.point);
      pointRef.current?.(model);
      if (prefersReducedMotion) renderOnce();
    };
    renderer.domElement.addEventListener('keydown', onKeyDown);

    stateRef.current = {
      renderer, scene, camera, controls, meshes: new Map(), overlayGroups: new Map(),
      frame, observer, renderOnce, reducedMotion: prefersReducedMotion,
      keyLight, fillLight, ambient, grid, axes, gizmoCtl: null, gizmoModelId: null,
      boxHelpers: new Map(), lighting: lightRef.current,
    };
    onHandle?.({
      setPreset, fit, frameModel: frameOne, setWireframe, setClip, setClipEx, setClipPlanes,
      focusPoints, focusPoint, getCameraState, setCameraState, setNavProfile,
      setGridVisible, setAxesVisible, setLighting, setGizmo, capture,
    });

    return () => {
      cancelAnimationFrame(frame);
      if (prefersReducedMotion) controls.removeEventListener('change', renderOnce);
      observer.disconnect();
      inView.disconnect();
      document.removeEventListener('visibilitychange', onVisibility);
      renderer.domElement.removeEventListener('pointerdown', onPointerDown);
      renderer.domElement.removeEventListener('pointermove', onPointerMove);
      renderer.domElement.removeEventListener('pointerleave', onPointerLeave);
      renderer.domElement.removeEventListener('pointerup', onPointerUp);
      renderer.domElement.removeEventListener('pointercancel', onPointerCancel);
      renderer.domElement.removeEventListener('webglcontextlost', onGlLost as EventListener);
      renderer.domElement.removeEventListener('dblclick', onDoubleClick);
      renderer.domElement.removeEventListener('keydown', onKeyDown);
      renderer.domElement.removeEventListener('focus', onCanvasFocus);
      renderer.domElement.removeEventListener('blur', onCanvasBlur);
      renderer.domElement.removeEventListener('pointerdown', onCanvasPointerFocus);
      detachGizmo();
      scene.remove(hoverMarker);
      hoverMarker.geometry.dispose();
      (hoverMarker.material as THREE.Material).dispose();
      // Batch79: release the GL context promptly on unmount so repeated
      // Studio visits in one browser session cannot exhaust the context
      // budget (dispose() alone only frees three.js objects, not the
      // context). Guarded: a dead context is fine on a removed canvas.
      try {
        renderer.forceContextLoss();
      } catch {
        /* already lost */
      }
      for (const helper of stateRef.current?.boxHelpers.values() ?? []) {
        scene.remove(helper);
        helper.dispose();
      }
      controls.dispose();
      scene.traverse((object: THREE.Object3D) => {
        const asPoints = object as THREE.Points;
        if (asPoints.isPoints) {
          // Points clouds own a cloned position buffer (see sync); release it.
          (asPoints.geometry as THREE.BufferGeometry).dispose?.();
        }
        const mesh = object as THREE.Mesh;
        if (mesh.isMesh) {
          // Parsed mesh buffers belong to the caller and outlive the viewport.
          // Batch79: density clones are viewport-owned and released here.
          const ownedRoot = (mesh as THREE.Mesh).userData?.ownedGeometry as THREE.BufferGeometry | undefined;
          if (ownedRoot && ownedRoot !== (mesh as THREE.Mesh).userData?.geometry) ownedRoot.dispose?.();
          const material = mesh.material as THREE.Material | THREE.Material[] | undefined;
          if (Array.isArray(material)) material.forEach((m) => m.dispose());
          else material?.dispose();
        }
        // Batch76: overlay lines, grid and axes are Line objects the old
        // traversal skipped (isMesh/isPoints only) — their geometries and
        // materials leaked on every unmount.
        const line = object as THREE.Line;
        if (line.isLine) {
          (line.geometry as THREE.BufferGeometry).dispose?.();
          const lineMaterial = line.material as THREE.Material | THREE.Material[] | undefined;
          if (Array.isArray(lineMaterial)) lineMaterial.forEach((m) => m.dispose());
          else lineMaterial?.dispose();
        }
      });
      controls.removeEventListener('change', emitCamera);
      renderer.dispose();
      mount.removeChild(renderer.domElement);
      stateRef.current = null;
      onHandle?.(null);
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Model reconciliation: incremental sync keyed by model id (add/remove/replace),
  // then in-place visual updates so parent re-renders never rebuild the scene.
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    const wanted = new Map(activeModels.map((m) => [m.id, m]));

    // Remove models that left the workspace.
    for (const [id, mesh] of [...state.meshes]) {
      if (!wanted.has(id)) {
        if (state.gizmoModelId === id) {
          state.gizmoCtl?.detach();
          if (state.gizmoCtl) {
            state.scene.remove(state.gizmoCtl.getHelper());
            state.gizmoCtl.dispose();
            state.gizmoCtl = null;
          }
          state.gizmoModelId = null;
          state.controls.enabled = true;
        }
        state.scene.remove(mesh);
        const doomed = state.overlayGroups.get(id);
        if (doomed) disposeOverlayGroup(doomed);
        state.overlayGroups.delete(id);
        const box = state.boxHelpers.get(id);
        if (box) {
          state.scene.remove(box);
          box.dispose();
          state.boxHelpers.delete(id);
        }
        const material = (mesh as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
        if (Array.isArray(material)) material.forEach((m) => m.dispose());
        else material?.dispose();
        if (mesh instanceof THREE.Points) {
          (mesh.geometry as THREE.BufferGeometry).dispose?.();
        }
        // Batch79: density mode owns a colorized clone (source buffer untouched).
        const owned = (mesh as THREE.Mesh).userData?.ownedGeometry as THREE.BufferGeometry | undefined;
        if (owned && owned !== (mesh as THREE.Mesh).userData?.geometry) owned.dispose?.();
        state.meshes.delete(id);
      }
    }

    // Add or refresh models.
    for (const model of activeModels) {
      let mesh = state.meshes.get(model.id);
      const needsPoints = model.renderMode === 'points';
      const isPoints = mesh instanceof THREE.Points;
      // Batch79: normals/density need their own material (or a cloned,
      // colorized geometry for density), so material kind joins the
      // recreate condition alongside the points switch and geometry swap.
      const wantKind = needsPoints ? 'points' : model.renderMode;
      const geometryChanged = mesh?.userData.geometry !== model.geometry;
      if (!mesh || isPoints !== needsPoints || mesh.userData.matKind !== wantKind || geometryChanged) {
        if (mesh) {
          state.scene.remove(mesh);
          const doomed = state.overlayGroups.get(model.id);
          if (doomed) disposeOverlayGroup(doomed);
          const material = (mesh as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
          if (Array.isArray(material)) material.forEach((m) => m.dispose());
          else material?.dispose();
          if (mesh instanceof THREE.Points) {
            (mesh.geometry as THREE.BufferGeometry).dispose?.();
          }
          const ownedSwap = (mesh as THREE.Mesh).userData?.ownedGeometry as THREE.BufferGeometry | undefined;
          if (ownedSwap && ownedSwap !== (mesh as THREE.Mesh).userData?.geometry) ownedSwap.dispose?.();
          state.meshes.delete(model.id);
          if (state.gizmoModelId === model.id) {
            state.gizmoCtl?.detach();
            state.gizmoModelId = null;
            state.controls.enabled = true;
          }
        }
        if (needsPoints) {
          // Points clouds own a cloned position-only buffer (the parsed mesh
          // buffer stays with the caller); colours follow the model colour.
          const clone = model.geometry.clone();
          const pointMaterial = new THREE.PointsMaterial({
            color: model.color,
            size: 0.015,
            sizeAttenuation: true,
            vertexColors: clone.hasAttribute('color'),
            transparent: model.opacity < 1,
            opacity: model.opacity,
          });
          const points = new THREE.Points(clone, pointMaterial);
          points.userData.geometry = model.geometry;
          points.userData.ownedGeometry = clone;
          points.userData.matKind = 'points';
          mesh = points;
        } else if (model.renderMode === 'normals') {
          // Batch79: normal visualization (no geometry rewrite; normals come
          // straight from the parsed buffer).
          const material = new THREE.MeshNormalMaterial({
            transparent: model.opacity < 1,
            opacity: model.opacity,
          });
          const created = new THREE.Mesh(model.geometry, material);
          created.userData.geometry = model.geometry;
          created.userData.matKind = 'normals';
          mesh = created;
        } else if (model.renderMode === 'density') {
          // Batch79: relative triangle-density heat (blue = sparse, red =
          // dense; strictly relative, never a quality score). Colors live on
          // a viewport-owned clone so the source buffer is never rewritten.
          const clone = model.geometry.clone() as THREE.BufferGeometry;
          clone.setAttribute('color', densityColors(model.geometry));
          const material = new THREE.MeshStandardMaterial({
            color: 0xffffff,
            metalness: 0.15,
            roughness: 0.55,
            vertexColors: true,
            transparent: model.opacity < 1,
            opacity: model.opacity,
          });
          const created = new THREE.Mesh(clone, material);
          created.userData.geometry = model.geometry;
          created.userData.ownedGeometry = clone;
          created.userData.vertexColors = true;
          created.userData.matKind = 'density';
          mesh = created;
        } else {
          const hasColor = model.geometry.getAttribute('color') !== undefined;
          const material = new THREE.MeshStandardMaterial({
            color: hasColor ? 0xffffff : model.color,
            metalness: 0.15,
            roughness: 0.55,
            vertexColors: hasColor,
            transparent: model.opacity < 1,
            opacity: model.opacity,
          });
          const created = new THREE.Mesh(model.geometry, material);
          created.userData.geometry = model.geometry;
          created.userData.vertexColors = hasColor;
          mesh = created;
        }
        // Fresh meshes honour enabled section planes immediately (rebuilt
        // from intent; see the per-model sync below which assigns them).
        state.scene.add(mesh);
        state.meshes.set(model.id, mesh);
        let overlay = state.overlayGroups.get(model.id);
        if (!overlay) {
          overlay = new THREE.Group();
          state.overlayGroups.set(model.id, overlay);
          mesh.add(overlay);
        }
      }
      const target = state.meshes.get(model.id)!;
      target.visible = model.visible;
      target.position.set(model.position.x, model.position.y, model.position.z);
      if (model.quaternion) {
        target.quaternion.set(model.quaternion[0], model.quaternion[1], model.quaternion[2], model.quaternion[3]);
      } else {
        target.rotation.set(model.rotationX, model.rotationY, 0);
      }
      target.scale.setScalar(model.scale ?? 1);
      if (target instanceof THREE.Mesh) {
        const material = target.material as THREE.MeshStandardMaterial;
        const vertexColors = !!target.userData.vertexColors;
        material.color.set(vertexColors ? 0xffffff : model.color);
        material.transparent = model.opacity < 1;
        material.opacity = model.opacity;
        material.wireframe = model.renderMode === 'wireframe';
        const pool = clipPoolRef.current;
        pool.length = 0;
        for (const p of clipPlanesRef.current) {
          if (!p.enabled) continue;
          const plane = new THREE.Plane();
          const sign = p.flip ? 1 : -1;
          plane.normal.set(p.axis === 'x' ? sign : 0, p.axis === 'y' ? sign : 0, p.axis === 'z' ? sign : 0);
          plane.constant = p.flip ? -p.offset : p.offset;
          pool.push(plane);
        }
        if (pool.length > 0) {
          material.clippingPlanes = pool;
        } else if (material.clippingPlanes !== null) {
          material.clippingPlanes = null;
          material.needsUpdate = true;
        }
      } else {
        const material = target.material as THREE.PointsMaterial;
        material.color.set(model.color);
        material.transparent = model.opacity < 1;
        material.opacity = model.opacity;
      }
    }

    // Visibility helpers.
    state.grid.visible = gridRef.current;
    state.axes.visible = axesRef.current;
    const levels = LIGHT_LEVELS[state.lighting];
    // Lighting may have changed via handle before this effect ran.
    state.keyLight.intensity = levels.key;
    state.fillLight.intensity = levels.fill;
    state.ambient.intensity = levels.ambient;
    const boxed = new Set(boxRef.current ?? []);
    for (const [id, mesh] of state.meshes) {
      const want = boxed.has(id) && mesh.visible;
      const existing = state.boxHelpers.get(id);
      if (want && !existing) {
        const helper = new THREE.BoxHelper(mesh, 0x59d0ff);
        state.scene.add(helper);
        state.boxHelpers.set(id, helper);
      } else if (!want && existing) {
        state.scene.remove(existing);
        existing.dispose();
        state.boxHelpers.delete(id);
      } else if (want && existing) {
        existing.update();
      }
    }

    // Report stats for the resolved model.
    const targetId = resolveTargetId(state.meshes);
    const targetMesh = targetId ? state.meshes.get(targetId) : undefined;
    const targetModel = activeModels.find((m) => m.id === targetId);
    if (targetMesh && targetModel) {
      const g = targetModel.geometry;
      g.computeBoundingSphere();
      statsRef.current?.({
        triangles: Math.round((g.index?.count ?? g.attributes.position.count) / 3),
        vertices: g.attributes.position.count,
        box: new THREE.Box3().setFromObject(targetMesh),
      });
    } else {
      statsRef.current?.({ triangles: 0, vertices: 0, box: null });
    }

    if (state.reducedMotion) state.renderOnce();
    // Deps are the workspace inputs; reconciliation is incremental so frequent
    // parent renders stay cheap. Visual maps flow through Studio-memoized arrays.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [models, geometry, gridVisible, axesVisible, boxIdsKey, lighting, selectedId, gizmo]);

  // Theme toggle never rebuilds meshes: neutral base colours are owned by the
  // workspace model state; only the stage backdrop follows the theme (see the
  // resolved effect above). This effect only re-renders in reduced-motion mode
  // so the backdrop swap becomes visible without a continuous loop.
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    if (state.reducedMotion) state.renderOnce();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [resolved]);

  // Overlay redraw: markers + measurement segments as children of the overlay
  // model (local space, so transforms can never detach them).
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    for (const group of state.overlayGroups.values()) {
      const kept: THREE.Object3D[] = [];
      group.traverse((o) => {
        if (o.userData?.diag) return;
        const m = o as THREE.Mesh;
        if (m.isMesh || (o as THREE.Line).isLine) {
          if (o !== group) kept.push(o);
        }
      });
      for (const o of kept) group.remove(o);
    }
    const overlayId = overlayModelId && state.meshes.has(overlayModelId)
      ? overlayModelId
      : resolveTargetId(state.meshes);
    const mesh = overlayId ? state.meshes.get(overlayId) : undefined;
    const group = overlayId ? state.overlayGroups.get(overlayId) : undefined;
    if (!mesh || !group || !mesh.visible) {
      if (state.reducedMotion) state.renderOnce();
      return;
    }
    const created: Array<THREE.BufferGeometry | THREE.Material> = [];
    const radius = Math.max(
      (mesh.geometry as THREE.BufferGeometry).boundingSphere?.radius ?? 1, 0.001,
    );
    const sphere = new THREE.SphereGeometry(radius * MARKER_RADIUS, 12, 12);
    const markerMaterial = new THREE.MeshBasicMaterial({
      color: 0x59d0ff, depthTest: !overlayOnTop, depthWrite: false,
    });
    const lineMaterial = new THREE.LineBasicMaterial({
      color: 0xffd166, depthTest: !overlayOnTop, depthWrite: false,
    });
    const selectedLineMaterial = new THREE.LineBasicMaterial({
      color: 0x59d0ff, depthTest: !overlayOnTop, depthWrite: false,
    });
    const selectedMarkerMaterial = new THREE.MeshBasicMaterial({
      color: 0xffd166, depthTest: !overlayOnTop, depthWrite: false,
    });
    const resolvedMarkerMaterial = new THREE.MeshBasicMaterial({
      color: 0x94a3b8, depthTest: !overlayOnTop, depthWrite: false,
    });
    created.push(sphere, markerMaterial, lineMaterial, selectedLineMaterial, selectedMarkerMaterial, resolvedMarkerMaterial);

    const addMarker = (point: Vec3, selected: boolean, open = true) => {
      const marker = new THREE.Mesh(sphere,
        selected ? selectedMarkerMaterial : open ? markerMaterial : resolvedMarkerMaterial);
      marker.position.set(point.x, point.y, point.z);
      if (selected) marker.scale.setScalar(1.6);
      marker.renderOrder = overlayOnTop ? 21 : 0;
      group.add(marker);
    };

    markers.forEach((point, index) => addMarker(point, false, markerStates[index] !== false));
    if (selectedMarker) addMarker(selectedMarker, true);
    for (const segment of segments) {
      const selected = selectedRef.current !== null && segment.id === selectedRef.current;
      const a = new THREE.Vector3(segment.a.x, segment.a.y, segment.a.z);
      const b = new THREE.Vector3(segment.b.x, segment.b.y, segment.b.z);
      const lineGeometry = new THREE.BufferGeometry().setFromPoints([a, b]);
      created.push(lineGeometry);
      const line = new THREE.Line(lineGeometry, selected ? selectedLineMaterial : lineMaterial);
      line.renderOrder = overlayOnTop ? 20 : 0;
      group.add(line);
      addMarker(segment.a, selected);
      addMarker(segment.b, selected);
    }
    // Overlay-local disposables are shared per group; the sphere/materials are
    // recreated per redraw and released here (meshes keep no reference after clear).
    const disposables = created;
    const cleanup = () => {
      for (const g of state.overlayGroups.values()) {
        const doomed: THREE.Object3D[] = [];
        g.traverse((o) => {
          if (o !== g && (o as THREE.Object3D).userData?.diag) doomed.push(o);
        });
        for (const o of doomed) g.remove(o);
      }
      for (const item of disposables) item.dispose();
    };
    if (state.reducedMotion) state.renderOnce();
    return cleanup;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [segments, markers, markerStates, selectedMarker, selectedId, models, geometry, overlayModelId, overlayOnTop]);

  // Batch79: mesh-diagnostic overlays on the stats model (local space, so
  // transforms never detach them). Boundary edges as line segments from the
  // analyzed edge list; degenerate faces as centroid points. Rebuilt only
  // when toggles/models change; all artefacts disposed on cleanup/rebuild.
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    const overlayId = overlayModelId && state.meshes.has(overlayModelId)
      ? overlayModelId
      : resolveTargetId(state.meshes);
    const mesh = overlayId ? state.meshes.get(overlayId) : undefined;
    const group = overlayId ? state.overlayGroups.get(overlayId) : undefined;
    if (!mesh || !(mesh instanceof THREE.Mesh) || !group || !mesh.visible) return;
    if (!showBoundary && !showDegenerate) return;
    const geometry = mesh.geometry as THREE.BufferGeometry;
    const position = geometry.getAttribute('position') as THREE.BufferAttribute | undefined;
    if (!position) return;
    const created: Array<THREE.BufferGeometry | THREE.Material> = [];
    const put = (o: THREE.Object3D) => group.add(o);
    if (showBoundary) {
      // Welded boundary edges (STL/OBJ/GLB/3MF are non-indexed: raw index
      // counting would flag every triangle edge as open).
      const boundary = analyzeMesh(geometry).boundaryEdgeList ?? [];
      const pts: number[] = [];
      for (const [a, b] of boundary) {
        pts.push(position.getX(a), position.getY(a), position.getZ(a));
        pts.push(position.getX(b), position.getY(b), position.getZ(b));
      }
      if (pts.length > 0) {
        const lg = new THREE.BufferGeometry();
        lg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(pts), 3));
        const lm = new THREE.LineBasicMaterial({ color: 0xff5d5d });
        created.push(lg, lm);
        const lines = new THREE.LineSegments(lg, lm);
        lines.userData.diag = true;
        put(lines);
      }
    }
    if (showDegenerate) {
      const diag = analyzeMesh(geometry).degenerateFaces ?? [];
      if (diag.length > 0) {
        const pts: number[] = [];
        const index = geometry.getIndex();
        const arr = index?.array as ArrayLike<number> | undefined;
        const at = (f: number) => (arr ? arr[f] : f);
        for (const f of diag) {
          const cx = (position.getX(at(f * 3)) + position.getX(at(f * 3 + 1)) + position.getX(at(f * 3 + 2))) / 3;
          const cy = (position.getY(at(f * 3)) + position.getY(at(f * 3 + 1)) + position.getY(at(f * 3 + 2))) / 3;
          const cz = (position.getZ(at(f * 3)) + position.getZ(at(f * 3 + 1)) + position.getZ(at(f * 3 + 2))) / 3;
          pts.push(cx, cy, cz);
        }
        const pg = new THREE.BufferGeometry();
        pg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(pts), 3));
        const pm = new THREE.PointsMaterial({ color: 0xffd166, size: 0.02, sizeAttenuation: true });
        created.push(pg, pm);
        const dots = new THREE.Points(pg, pm);
        dots.userData.diag = true;
        put(dots);
      }
    }
    if (state.reducedMotion) state.renderOnce();
    return () => {
      for (const group of state.overlayGroups.values()) {
        const kept: THREE.Object3D[] = [];
        group.traverse((o) => {
          if (o !== group && ((o as THREE.Mesh).isMesh || (o as THREE.Line).isLine || (o as THREE.Points).isPoints)) kept.push(o);
        });
        for (const o of kept) {
          // Only remove diagnostics artefacts (measurement overlays are owned
          // by the sibling effect and untouched here).
          if ((o as THREE.LineSegments).isLineSegments || (o as THREE.Points).isPoints) group.remove(o);
        }
      }
      for (const item of created) item.dispose();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [showBoundary, showDegenerate, models, geometry, overlayModelId]);

  // Box helpers track their meshes every frame-relevant change.
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    for (const helper of state.boxHelpers.values()) helper.update();
    if (state.reducedMotion) state.renderOnce();
  });

  // Batch79: navigation tuning profile (speeds + damping on live controls).
  useEffect(() => {
    const state = stateRef.current;
    if (!state) return;
    const c = state.controls;
    if (navProfile) {
      c.rotateSpeed = navProfile.rotateSpeed;
      c.panSpeed = navProfile.panSpeed;
      c.zoomSpeed = navProfile.zoomSpeed;
      c.enableDamping = navProfile.damping && !state.reducedMotion;
    } else {
      c.rotateSpeed = 1;
      c.panSpeed = 1;
      c.zoomSpeed = 1;
      c.enableDamping = !state.reducedMotion;
    }
  }, [navProfile]);

  // Keep the canvas name in sync when the loaded file or the locale changes.
  useEffect(() => {
    const canvas = stateRef.current?.renderer.domElement;
    canvas?.setAttribute('aria-label', `${viewportLabel} — ${t.studioViewportHint}`);
  }, [viewportLabel, t]);

  return (
    <div ref={mountRef} className="relative h-full w-full">
      {glLost ? (
        <div role="alert" className="absolute inset-0 z-10 flex flex-col items-center justify-center gap-2 bg-black/70 p-6 text-center">
          <p className="text-sm font-semibold text-white">{t.threeDUnavailable}</p>
          <p className="max-w-sm text-xs text-white/70">{t.webglUnavailable}</p>
          <SecondaryButton type="button" onClick={() => window.location.reload()}>
            {t.retry}
          </SecondaryButton>
        </div>
      ) : null}
    </div>
  );
}

export function ViewerFallback({
  title,
  body,
  reason,
  dark = false,
  onRetry,
  retryLabel,
}: {
  title: string;
  body: string;
  reason: string;
  dark?: boolean;
  onRetry?: () => void;
  retryLabel?: string;
}) {
  return (
    <div className="flex h-full w-full flex-col items-center justify-center gap-2 p-6 text-center">
      <p className={`text-sm font-medium ${dark ? 'text-white' : ''}`}>{title}</p>
      <p className={`max-w-sm text-xs ${dark ? 'text-[var(--m-night-body)]' : 'st-mute'}`}>{reason}</p>
      <p className={`max-w-sm text-xs ${dark ? 'text-[var(--m-night-body)]' : 'st-mute'}`}>{body}</p>
      {onRetry ? (
        <button
          type="button"
          onClick={onRetry}
          className={`mt-1 inline-flex min-h-[44px] items-center justify-center rounded-[var(--r-sm)] border px-3 text-xs font-semibold transition-colors ${
            dark
              ? 'border-[var(--m-night-line)] text-white hover:border-white'
              : 'border-[var(--border-strong)] text-[var(--ink)] hover:border-[var(--accent)]'
          }`}
        >
          {retryLabel}
        </button>
      ) : null}
    </div>
  );
}
