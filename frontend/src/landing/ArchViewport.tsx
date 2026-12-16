// ArchViewport: self-contained marketing viewer for a REAL anatomical sample
// dentition (BodyParts3D, CC-BY-SA-2.1-jp, DBCLS — 28 scan-derived teeth).
// Landing owns its scenes (HeroTooth precedent); the clinical Studio viewer is
// untouched and never imports this module. Features: orbit/zoom with limits,
// smooth preset tweens, per-tooth hover + selection with verified illustrative
// FDI labels, upper/lower jaw visibility, optional journey stage marker, idle
// rotation that pauses on interaction, off-screen or while a tooth is selected,
// reduced-motion single-frame rendering, CSS-driven canvas sizing (never wider
// than its mount), full disposal on unmount. Source has no gingiva, so none is
// rendered: teeth only, on a shadow-catcher floor. Fetch/parse failure shows an
// honest fallback panel; no WebGL shows the same fallback.
// Optional scroll life: an rAF-throttled progress ref tilts the stage a few
// degrees as the studio section transits the viewport (≤6°, zero at the
// center-of-view sweet spot), and the first-view entrance fades/rises the arch
// with the showcase badge and stats chip following a beat later. Reduced
// motion keeps everything static; no progress prop → the stage never tilts.

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import { ViewerFallback, webglAvailable, type ViewPreset } from '../studio/ModelViewport';
import { disposeRealArch, loadRealArch, type Jaw, type RealArch, type ToothKind } from './bodyPartsArch';
import { Loading, SecondaryButton } from '../components/ui';
import { useLang } from '../i18n/lang';

const PRESETS: ViewPreset[] = ['iso', 'front', 'left', 'right', 'side', 'top'];

type JawFilter = 'both' | Jaw;

/** Selection highlight: a deeper teal than the hover wash so the active tooth
 * always reads as "pinned". */
const SELECT_HEX = 0x134e4a;
/** Hover wash: lighter, so a grazed tooth warms without committing. */
const HOVER_HEX = 0x0f766e;

/** Max parallax pitch of the scroll-linked stage tilt: 5° in radians (inside
 * the ≤6° budget). Reached at the viewport-transit extremes, zero at the
 * section's center-of-view sweet spot. */
const TILT_PITCH = 0.0873;
/** Max parallax roll: 1.5° in radians, counter-phase to the pitch. */
const TILT_ROLL = 0.0262;
/** Entrance settle: the arch rises this many viewer units into its rest pose
 * the first time the stage is in view after load (the canvas fades in via
 * CSS in step). */
const ENTRANCE_DROP = 6;
/** Entrance settle duration in milliseconds; matches the CSS mount fade
 * (700ms) so the 3D rise and the opacity fade land together. */
const ENTRANCE_MS = 700;
/** First-view choreography. Pure CSS so prefers-reduced-motion can fall back
 * to a fully static stage without any JS branch: the mount fades/rises, the
 * demo badge and stats chip follow with a slight stagger. The chip/badge
 * animation runs whenever their "in" class is first applied, so both the
 * "section already loaded" and the "just finished loading" first views
 * choreograph the same way. */
const ENTRANCE_CSS = `
@keyframes arch-follow-in {
  from { opacity: 0; transform: translateY(6px); }
  to { opacity: 1; transform: translateY(0); }
}
.arch-rise {
  opacity: 0;
  transform: translateY(12px);
  transition: opacity 700ms ease-out, transform 700ms ease-out;
}
.arch-rise.arch-rise-in {
  opacity: 1;
  transform: translateY(0);
}
.arch-follow {
  opacity: 0;
}
.arch-follow.arch-follow-in {
  animation: arch-follow-in 550ms ease-out both;
}
.arch-follow.arch-follow-1 {
  animation-delay: 160ms;
}
.arch-follow.arch-follow-2 {
  animation-delay: 320ms;
}
@media (prefers-reduced-motion: reduce) {
  .arch-rise,
  .arch-rise.arch-rise-in {
    opacity: 1;
    transform: none;
    transition: none;
  }
  .arch-follow,
  .arch-follow.arch-follow-in {
    opacity: 1;
    animation: none;
  }
}
`;

interface SelectedInfo {
  fdi: string;
  kind: ToothKind;
  x: number;
  y: number;
  /** Label renders below the anchor when the tooth sits near the top edge. */
  flip: boolean;
}

/** Live scroll-progress channel for the studio section: a mutable ref that an
 * rAF-throttled scroll handler writes into, in [0, 1]. Passing a ref never
 * re-renders this component — the render loop reads `current` every frame.
 * Use a plain number instead for a declarative snapshot (same pattern as
 * markerT); the owner must not switch between the two forms after mount. */
export interface ScrollProgressRef {
  readonly current: number;
}

interface Props {
  /** Curve parameter [0, 1] for the journey stage marker; null hides it. */
  markerT?: number | null;
  /** Compact chrome for embedded (journey) use: smaller stage, no stats line. */
  compact?: boolean;
  /** Control subset for embedded use; defaults to the full preset row. */
  controls?: ViewPreset[];
  /**
   * 'tour' strips the guided viewer down to its job (follow the marker):
   * no jaw toggles, no wireframe. The full Studio showcase keeps everything.
   */
  chrome?: 'full' | 'tour';
  /** Fill the parent height instead of using fixed stage heights (expanded mode). */
  fill?: boolean;
  /** Signature stage: taller framing for the full Studio showcase. */
  showcase?: boolean;
  /**
   * Scroll progress through the studio section [0, 1]: 0 = the section top
   * enters the viewport bottom, 1 = the section bottom leaves the viewport
   * top, 0.5 = section centered. Drives a subtle stage tilt (≤6°). Pass a
   * {@link ScrollProgressRef} for the zero-re-render live path (what
   * StudioShowcase uses) or a number snapshot. Absent → no scroll parallax.
   */
  scrollProgress?: number | ScrollProgressRef;
}

export function ArchViewport({ markerT = null, compact = false, controls = PRESETS, chrome = 'full', fill = false, showcase = false, scrollProgress }: Props) {
  const { t } = useLang();
  const mountRef = useRef<HTMLDivElement>(null);
  const tRef = useRef(t);
  tRef.current = t;
  const markerTRef = useRef<number | null>(markerT);
  markerTRef.current = markerT;
  // Scroll parallax source: either a live ref (StudioShowcase writes it from
  // an rAF-throttled scroll handler — zero re-renders per tick) or a plain
  // number snapshot mirrored like markerT. Absent → the stage never tilts.
  const scrollLiveRef = typeof scrollProgress === 'object' && scrollProgress !== null ? scrollProgress : null;
  const scrollProgressRef = useRef(0);
  if (typeof scrollProgress === 'number') scrollProgressRef.current = scrollProgress;
  const hasScrollProgress = typeof scrollProgress === 'number' || scrollLiveRef !== null;
  const [failed, setFailed] = useState(false);
  const [loading, setLoading] = useState(true);
  const [entered, setEntered] = useState(false);
  const [selected, setSelected] = useState<SelectedInfo | null>(null);
  const [stats, setStats] = useState<{ teeth: number; triangles: number } | null>(null);
  const [wireframe, setWireframe] = useState(false);
  /** Currently claimed camera preset, for a visible pressed state. Cleared on
   * reset (fit), jaw refits and any manual orbit — the claim is only as
   * sticky as the camera it produced. */
  const [activePreset, setActivePreset] = useState<ViewPreset | null>(null);
  const presetClearRef = useRef<() => void>(() => undefined);
  presetClearRef.current = () => setActivePreset(null);
  const [jaw, setJaw] = useState<JawFilter>('both');
  const jawRef = useRef<JawFilter>('both');
  jawRef.current = jaw;
  const wireframeRef = useRef(false);
  wireframeRef.current = wireframe;
  const apiRef = useRef<{
    setPreset: (p: ViewPreset) => void;
    setWireframe: (on: boolean) => void;
    setJaw: (j: JawFilter) => void;
    reset: () => void;
    deselect: () => void;
    refresh: () => void;
  } | null>(null);
  const [, force] = useState(0);

  const kindLabel = (kind: ToothKind): string => {
    const d = tRef.current;
    return kind === 'incisor' ? d.kindIncisor : kind === 'canine' ? d.kindCanine : kind === 'premolar' ? d.kindPremolar : d.kindMolar;
  };

  // Journey marker + jaw filter re-render explicitly (matters when the rAF
  // loop is off under prefers-reduced-motion); the scene effect owns objects.
  useEffect(() => {
    apiRef.current?.refresh();
  }, [markerT]);
  useEffect(() => {
    apiRef.current?.setJaw(jaw);
  }, [jaw]);

  // Keep the canvas accessible name in sync with the active locale.
  useEffect(() => {
    mountRef.current?.querySelector('canvas')?.setAttribute('aria-label', t.viewportLabel);
    mountRef.current?.querySelector('canvas')?.setAttribute('role', 'img');
  }, [t]);

  // One-shot entrance: the stage fades/rises the first time it scrolls into
  // view. Reduced-motion users skip the choreography entirely (the CSS media
  // query keeps the stage static); the flag still records "seen" for parity.
  useEffect(() => {
    const mount = mountRef.current;
    if (!mount) return;
    const io = new IntersectionObserver(
      (entries) => {
        if (entries[0]?.isIntersecting) {
          setEntered(true);
          io.disconnect();
        }
      },
      { threshold: 0.12 },
    );
    io.observe(mount);
    return () => io.disconnect();
  }, []);

  useEffect(() => {
    const mount = mountRef.current;
    if (!mount || !webglAvailable()) {
      setFailed(true);
      return;
    }
    let disposed = false;
    let renderer: THREE.WebGLRenderer | null = null;
    let observer: ResizeObserver | null = null;
    let visibility: IntersectionObserver | null = null;
    let controls: OrbitControls | null = null;
    let frame = 0;
    let arch: RealArch | null = null;
    let floor: THREE.Mesh | null = null;
    let marker: THREE.Mesh | null = null;
    const controller = new AbortController();
    const disposables: Array<{ dispose: () => void }> = [];
    const listeners: Array<[EventTarget, string, EventListener]> = [];

    const on = (target: EventTarget, type: string, listener: EventListener) => {
      target.addEventListener(type, listener);
      listeners.push([target, type, listener]);
    };

    // Single teardown path for both unmount and mid-init failure, so a
    // half-built scene can never strand a canvas or a context.
    const teardown = () => {
      if (disposed) return;
      disposed = true;
      controller.abort();
      for (const [target, type, listener] of listeners) target.removeEventListener(type, listener);
      if (frame) cancelAnimationFrame(frame);
      controls?.dispose();
      observer?.disconnect();
      visibility?.disconnect();
      for (const item of disposables) item.dispose();
      if (arch) disposeRealArch(arch);
      if (floor) {
        floor.geometry.dispose();
        (floor.material as THREE.Material).dispose();
      }
      if (marker) {
        marker.geometry.dispose();
        (marker.material as THREE.Material).dispose();
      }
      renderer?.dispose();
      if (renderer && mount.contains(renderer.domElement)) mount.removeChild(renderer.domElement);
      renderer = null;
      apiRef.current = null;
    };

    try {
      const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      const coarsePointer = window.matchMedia('(pointer: coarse)').matches;
      const applyPixelRatio = () => {
        renderer?.setPixelRatio(Math.min(window.devicePixelRatio || 1, coarsePointer ? 1.5 : 2));
      };
      renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
      applyPixelRatio();
      renderer.shadowMap.enabled = true;
      renderer.shadowMap.type = THREE.PCFSoftShadowMap;
      renderer.domElement.style.display = 'block';
      renderer.domElement.style.width = '100%';
      renderer.domElement.style.height = '100%';
      renderer.domElement.setAttribute('aria-label', tRef.current.viewportLabel);
      renderer.domElement.setAttribute('role', 'img');
      renderer.domElement.style.cursor = 'grab';
      renderer.toneMapping = THREE.ACESFilmicToneMapping;
      renderer.toneMappingExposure = 1.0;
      mount.appendChild(renderer.domElement);

      const scene = new THREE.Scene();
      // Scroll-parallax stage: a tilt-only parent for the arch. Idle rotation,
      // tooth picking and the journey marker all live on arch.group itself;
      // this wrapper only ever tilts (identity unless the owner wires
      // scrollProgress), so framing, marker anchoring and pick math are
      // untouched. Not disposed separately: it owns no geometry or materials.
      const stage = new THREE.Group();
      stage.name = 'scroll-stage';
      scene.add(stage);
      const camera = new THREE.PerspectiveCamera(34, 1, 0.5, 400);
      const HOME_POS = new THREE.Vector3(6, 22, 80);
      const HOME_TGT = new THREE.Vector3(0, 2.5, 4);
      // Portrait/narrow mounts frame the arch with margin instead of clipping
      // the molars (same angle, larger distance).
      if ((mount.clientWidth || 1280) < 520) HOME_POS.multiplyScalar(1.22);
      camera.position.copy(HOME_POS);

      const pmrem = new THREE.PMREMGenerator(renderer);
      const env = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
      scene.environment = env;
      scene.environmentIntensity = 0.65;
      disposables.push(pmrem, { dispose: () => env.dispose() });

      const key = new THREE.DirectionalLight(0xffffff, 1.2);
      key.position.set(18, 30, 24);
      key.castShadow = true;
      key.shadow.mapSize.set(1024, 1024);
      key.shadow.camera.left = -45;
      key.shadow.camera.right = 45;
      key.shadow.camera.top = 45;
      key.shadow.camera.bottom = -45;
      scene.add(key);
      const rim = new THREE.DirectionalLight(0x7dd3fc, 0.6);
      rim.position.set(-22, 10, -20);
      scene.add(rim);
      // Soft frontal fill so crown faces toward the default camera keep form.
      const fillLight = new THREE.DirectionalLight(0xfff2df, 0.45);
      fillLight.position.set(5, 12, 70);
      scene.add(fillLight);
      scene.add(new THREE.AmbientLight(0xdbe4ee, 0.3));

      // Soft studio floor: shadow catcher only, no wireframe grid. Repositioned
      // under the real bounds once the model loads.
      const floorMesh = new THREE.Mesh(new THREE.PlaneGeometry(220, 220), new THREE.ShadowMaterial({ opacity: 0.2 }));
      floor = floorMesh;
      floorMesh.geometry.rotateX(-Math.PI / 2);
      floorMesh.position.y = -40;
      floorMesh.receiveShadow = true;
      scene.add(floorMesh);

      // Journey stage marker riding the upper-arch curve.
      const markerMesh = new THREE.Mesh(
        new THREE.TorusGeometry(3.4, 0.22, 10, 48),
        new THREE.MeshBasicMaterial({ color: 0x5eead4, transparent: true, opacity: 0.9 }),
      );
      marker = markerMesh;
      markerMesh.visible = false;
      scene.add(markerMesh);
      let appliedMarker: number | null = null;
      let presetDist = 66;
      let presetTopDist = 105;

      controls = new OrbitControls(camera, renderer.domElement);
      controls.target.copy(HOME_TGT);
      // Damping off under reduced motion: no inertia to decay without a loop.
      controls.enableDamping = !reduced;
      controls.dampingFactor = 0.08;
      controls.enablePan = false;
      controls.minDistance = 30;
      controls.maxDistance = 220;
      controls.maxPolarAngle = Math.PI * 0.62;

      const raycaster = new THREE.Raycaster();
      const pointer = new THREE.Vector2();
      let selectedMesh: THREE.Mesh | null = null;
      let hoveredMesh: THREE.Mesh | null = null;
      // Consecutive hover-miss frames: tiny gaps between teeth read as one or
      // two miss frames; hold the wash across them so sweeps never flicker.
      let hoverMiss = 0;
      let tween: { pos: THREE.Vector3; tgt: THREE.Vector3 } | null = null;
      let userHold = false;
      let downPos: { x: number; y: number } | null = null;
      // Wall-clock deadline for the first-load entrance settle (0 = settled).
      let entranceUntil = 0;
      // Load finished while the stage was off-screen: start the rise on the
      // first visibility transition instead of spending it unseen.
      let entrancePending = false;
      // Render budget: draw only while something changes (tween, idle spin,
      // orbit inertia, hover/selection highlight, resize).
      let dirty = true;

      const renderOnce = () => {
        if (disposed || !renderer) return;
        controls?.update();
        renderer.render(scene, camera);
      };

      const setEmissive = (mesh: THREE.Mesh, hex: number | null) => {
        const material = mesh.material as THREE.MeshPhysicalMaterial;
        material.emissive?.setHex(hex ?? 0x000000);
        // The hover wash stays light so grazing a tooth warms without reading
        // as a commit; the selection tint keeps full intensity to stay pinned.
        material.emissiveIntensity = hex === null || hex === SELECT_HEX ? 1 : 0.6;
        dirty = true;
        if (reduced) renderOnce();
      };

      const setCursor = (cursor: string) => {
        renderer?.domElement.style.setProperty('cursor', cursor);
      };

      // Single reusable target list: the hover raycast runs once per frame
      // and must not allocate fresh arrays on every pass.
      const hitTargets: THREE.Mesh[] = [];
      const collectHitTargets = (): THREE.Mesh[] => {
        hitTargets.length = 0;
        if (!arch) return hitTargets;
        for (const tooth of arch.teeth) {
          let o: THREE.Object3D | null = tooth.mesh;
          let toothVisible = true;
          while (o) {
            if (!o.visible) {
              toothVisible = false;
              break;
            }
            o = o.parent;
          }
          if (toothVisible) hitTargets.push(tooth.mesh);
        }
        return hitTargets;
      };

      // Re-project the FDI pill onto its tooth. Called on pick, on mount
      // resize, when the scroll tilt moves a pinned arch, and when the
      // first-load rise settles — so the label never drifts off its anchor.
      const projectLabel = () => {
        if (!selectedMesh || !arch || !renderer) return;
        const tooth = arch.teeth.find((tt) => tt.mesh === selectedMesh);
        if (!tooth) return;
        stage.updateMatrixWorld(true);
        camera.updateMatrixWorld();
        const rect = renderer.domElement.getBoundingClientRect();
        const world = tooth.top.clone().applyMatrix4(arch.group.matrixWorld).project(camera);
        const rectW = rect.width || 1;
        const rectH = rect.height || 1;
        setSelected({
          fdi: tooth.fdi,
          kind: tooth.kind,
          x: Math.min(Math.max((world.x * 0.5 + 0.5) * rectW, 60), Math.max(60, rectW - 60)),
          y: Math.min(Math.max((-world.y * 0.5 + 0.5) * rectH, 26), Math.max(26, rectH - 14)),
          flip: world.y > 0.72,
        });
      };

      const clearHover = () => {
        if (hoveredMesh && hoveredMesh !== selectedMesh) setEmissive(hoveredMesh, null);
        hoveredMesh = null;
        hoverMiss = 0;
        if (!userHold) setCursor('grab');
      };

      const focusPoint = (target: THREE.Vector3, dist: number, dir: THREE.Vector3) => {
        const pos = target.clone().addScaledVector(dir.clone().normalize(), dist);
        const tgt = target.clone();
        if (reduced) {
          tween = null;
          camera.position.copy(pos);
          controls?.target.copy(tgt);
          renderOnce();
          return;
        }
        tween = { pos, tgt };
      };
      const setPreset = (preset: ViewPreset) => {
        if (!arch) return;
        clearHover();
        const base = markerMesh.visible ? markerMesh.position.clone() : HOME_TGT.clone();
        const dist = preset === 'top' ? presetTopDist : presetDist;
        // Screen-right (+x) is the patient's LEFT: 'left' parks the camera on
        // the patient's left (Q2/Q3 side), 'right' on the patient's right
        // (Q1/Q4 side); 'side' stays as a right-lateral alias.
        const dir =
          preset === 'front'
            ? new THREE.Vector3(0, 0.32, 1)
            : preset === 'back'
              ? new THREE.Vector3(0, 0.32, -1)
              : preset === 'top'
                ? new THREE.Vector3(0, 1, 0.12)
                : preset === 'left'
                  ? new THREE.Vector3(1, 0.3, 0.2)
                  : preset === 'right' || preset === 'side'
                    ? new THREE.Vector3(-1, 0.3, 0.2)
                    : new THREE.Vector3(0.55, 0.5, 0.85);
        focusPoint(base, dist, dir);
      };
      const reset = () => {
        clearHover();
        if (selectedMesh) setEmissive(selectedMesh, null);
        selectedMesh = null;
        setSelected(null);
        if (reduced) {
          tween = null;
          camera.position.copy(HOME_POS);
          controls?.target.copy(HOME_TGT);
          renderOnce();
          return;
        }
        tween = { pos: HOME_POS.clone(), tgt: HOME_TGT.clone() };
      };
      /** Drop any selection: shared by Escape and the pill's close affordance. */
      const deselect = () => {
        if (selectedMesh) setEmissive(selectedMesh, null);
        selectedMesh = null;
        setSelected(null);
        if (reduced) renderOnce();
      };
      const setWireframe = (on: boolean) => {
        arch?.group.traverse((o) => {
          if (o instanceof THREE.Mesh) {
            const material = o.material as THREE.MeshStandardMaterial;
            material.wireframe = on;
          }
        });
        dirty = true;
        if (reduced) renderOnce();
      };
      const setJawFilter = (filter: JawFilter, refit = true) => {
        if (!arch) return;
        arch.upper.visible = filter !== 'lower';
        arch.lower.visible = filter !== 'upper';
        if (hoveredMesh && (filter === 'upper' ? !arch.upper.children.includes(hoveredMesh) : filter === 'lower' ? !arch.lower.children.includes(hoveredMesh) : false)) {
          clearHover();
        }
        if (selectedMesh) {
          let visible = true;
          if (filter === 'upper' && !arch.upper.children.includes(selectedMesh)) visible = false;
          if (filter === 'lower' && !arch.lower.children.includes(selectedMesh)) visible = false;
          if (!visible) {
            setEmissive(selectedMesh, null);
            selectedMesh = null;
            setSelected(null);
          }
        }
        // Refit the camera to the visible jaw(s) so an isolated arch fills
        // the stage instead of rattling in both-jaws framing. Reduced motion
        // jump-cuts (the loop that resolves tweens is off). Skipped for
        // marker-only refreshes so the journey camera-ease keeps its target.
        if (!refit) return;
        const visibleBox = new THREE.Box3();
        if (arch.upper.visible) visibleBox.expandByObject(arch.upper);
        if (arch.lower.visible) visibleBox.expandByObject(arch.lower);
        if (!visibleBox.isEmpty()) {
          const center = visibleBox.getCenter(new THREE.Vector3());
          const sphere = visibleBox.getBoundingSphere(new THREE.Sphere());
          const dir = camera.position.clone().sub(controls?.target ?? new THREE.Vector3());
          if (dir.lengthSq() < 1e-8) dir.set(0.55, 0.5, 0.85);
          dir.normalize();
          const dist = Math.max(
            30,
            (sphere.radius / Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.05,
          );
          if (reduced) {
            tween = null;
            camera.position.copy(center).addScaledVector(dir, dist);
            if (controls) controls.target.copy(center);
            renderOnce();
          } else {
            tween = { pos: center.clone().addScaledVector(dir, dist), tgt: center.clone() };
          }
        }
      };
      apiRef.current = { setPreset, setWireframe, setJaw: setJawFilter, reset, deselect, refresh: () => undefined };
      force((n) => n + 1);

      const pick = (clientX: number, clientY: number) => {
        if (!renderer || !arch) return;
        const rect = renderer.domElement.getBoundingClientRect();
        pointer.set(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1);
        raycaster.setFromCamera(pointer, camera);
        clearHover();
        const hits = raycaster.intersectObjects(collectHitTargets(), false);
        if (selectedMesh) setEmissive(selectedMesh, null);
        selectedMesh = null;
        const hit = hits[0]?.object as THREE.Mesh | undefined;
        const tooth = hit ? arch.teeth.find((tt) => tt.mesh === hit) : undefined;
        if (!tooth) {
          setSelected(null);
          setCursor('grab');
          if (reduced) renderOnce();
          return;
        }
        selectedMesh = tooth.mesh;
        setEmissive(tooth.mesh, SELECT_HEX);
        setCursor('pointer');
        arch.group.updateMatrixWorld(true);
        const world = tooth.top.clone().applyMatrix4(arch.group.matrixWorld).project(camera);
        const rectW = rect.width || 1;
        const rectH = rect.height || 1;
        setSelected({
          fdi: tooth.fdi,
          kind: tooth.kind,
          x: Math.min(Math.max((world.x * 0.5 + 0.5) * rectW, 60), Math.max(60, rectW - 60)),
          y: Math.min(Math.max((-world.y * 0.5 + 0.5) * rectH, 26), Math.max(26, rectH - 14)),
          flip: world.y > 0.72,
        });
      };

      const onPointerDown = (event: PointerEvent) => {
        downPos = { x: event.clientX, y: event.clientY };
        userHold = true;
        tween = null;
        setCursor('grabbing');
      };
      const onPointerUp = (event: PointerEvent) => {
        userHold = false;
        setCursor('grab');
        if (!downPos) return;
        const moved = Math.hypot(event.clientX - downPos.x, event.clientY - downPos.y);
        downPos = null;
        if (moved < 6) pick(event.clientX, event.clientY);
      };
      const onKey = (event: KeyboardEvent) => {
        if (event.key === 'Escape') deselect();
      };
      // Hover: one raycast per frame, never while dragging — the pointer
      // preview stays glitch-free and the main loop stays on budget.
      let hoverQueued = false;
      const onPointerMove = (event: PointerEvent) => {
        if (hoverQueued) return;
        hoverQueued = true;
        requestAnimationFrame(() => {
          hoverQueued = false;
          if (disposed || !renderer || !arch || userHold) return;
          if (event.buttons !== 0) {
            clearHover();
            return;
          }
          const rect = renderer.domElement.getBoundingClientRect();
          pointer.set(((event.clientX - rect.left) / rect.width) * 2 - 1, -((event.clientY - rect.top) / rect.height) * 2 + 1);
          raycaster.setFromCamera(pointer, camera);
          const hits = raycaster.intersectObjects(collectHitTargets(), false);
          const hit = hits[0]?.object as THREE.Mesh | undefined;
          const tooth = hit ? arch.teeth.find((tt) => tt.mesh === hit) : undefined;
          if (!tooth) {
            // Inter-tooth gaps are one or two miss frames wide: hold the wash
            // and drop to the orbit cursor, then release after a couple of
            // frames so leaving the arch entirely still clears promptly.
            hoverMiss += 1;
            if (!userHold) setCursor('grab');
            if (hoverMiss >= 3) clearHover();
            return;
          }
          hoverMiss = 0;
          if (hoveredMesh !== tooth.mesh) {
            clearHover();
            hoveredMesh = tooth.mesh;
            if (hoveredMesh !== selectedMesh) setEmissive(hoveredMesh, HOVER_HEX);
            setCursor('pointer');
          }
        });
      };
      const onPointerLeave = () => {
        clearHover();
        setCursor('grab');
      };
      // A lost GPU context (memory pressure, driver reset, a session that has
      // already carried several WebGL scenes) leaves the canvas frozen and
      // dead. Fall back to the same honest panel the no-WebGL path shows
      // instead of a stage that silently stops responding.
      on(renderer.domElement, 'webglcontextlost', ((event: Event) => {
        event.preventDefault();
        if (!disposed) setFailed(true);
      }) as EventListener);
      on(renderer.domElement, 'pointerdown', onPointerDown as EventListener);
      on(window, 'pointerup', onPointerUp as EventListener);
      on(document, 'keydown', onKey as EventListener);
      on(renderer.domElement, 'pointermove', onPointerMove as EventListener);
      on(renderer.domElement, 'pointerleave', onPointerLeave as EventListener);
      controls.addEventListener('start', () => {
        tween = null;
        userHold = true;
        // A manual orbit invalidates any claimed preset: the camera it
        // produced is gone, so the pressed state must go too.
        presetClearRef.current();
        setCursor('grabbing');
      });
      controls.addEventListener('end', () => {
        userHold = false;
        setCursor('grab');
      });

      const fitCamera = () => {
        const width = mount.clientWidth || 1;
        const height = mount.clientHeight || 1;
        if (renderer) {
          applyPixelRatio();
          renderer.setSize(width, height, false);
          camera.aspect = width / height;
          camera.updateProjectionMatrix();
        }
        dirty = true;
        projectLabel();
        if (reduced) renderOnce();
      };
      fitCamera();
      observer = new ResizeObserver(fitCamera);
      observer.observe(mount);

      let visible = true;
      visibility = new IntersectionObserver(
        (entries) => {
          const next = entries[0]?.isIntersecting ?? true;
          if (next && !visible) {
            dirty = true;
            if (entrancePending) {
              entrancePending = false;
              entranceUntil = performance.now() + ENTRANCE_MS;
            }
            if (reduced) renderOnce();
          }
          visible = next;
        },
        { threshold: 0.05 },
      );
      visibility.observe(mount);
      // A hidden tab can strand a stale frame (or a restored GL context):
      // force one redraw whenever the page becomes visible again.
      on(document, 'visibilitychange', (() => {
        if (!document.hidden) {
          dirty = true;
          if (reduced) renderOnce();
        }
      }) as EventListener);

      // Journey marker follows its prop. Under reduced motion the camera
      // jump-cuts to the marker and callers re-render explicitly via refresh();
      // otherwise the camera eases through the tween path.
      const applyMarker = (snap: boolean) => {
        if (!arch) return;
        const want = markerTRef.current;
        // The turntable rotates in world space while the marker lives on the
        // scene root: re-anchor it to its tooth whenever the arch has moved,
        // so the marker never drifts off the curve.
        if (want === appliedMarker) {
          if (markerMesh.visible && want !== null) {
            arch.group.updateMatrixWorld(true);
            const idx = Math.max(0, Math.min(arch.curve.length - 1, Math.round(want * (arch.curve.length - 1))));
            markerMesh.position.copy(arch.curve[idx]).applyMatrix4(arch.group.matrixWorld);
          }
          return;
        }
        appliedMarker = want;
        if (want === null) {
          markerMesh.visible = false;
          return;
        }
        arch.group.updateMatrixWorld(true);
        const idx = Math.max(0, Math.min(arch.curve.length - 1, Math.round(want * (arch.curve.length - 1))));
        markerMesh.position.copy(arch.curve[idx]).applyMatrix4(arch.group.matrixWorld);
        markerMesh.rotation.x = Math.PI / 2.4;
        markerMesh.visible = true;
        const dir = new THREE.Vector3(0.3, 0.55, 1);
        const pos = markerMesh.position.clone().addScaledVector(dir.normalize(), presetDist * 0.9);
        const tgt = markerMesh.position.clone();
        if (reduced && snap) {
          tween = null;
          camera.position.copy(pos);
          controls?.target.copy(tgt);
          renderOnce();
        } else {
          tween = { pos, tgt };
        }
      };
      const clock = new THREE.Clock();
      const loop = () => {
        if (disposed) return;
        frame = requestAnimationFrame(loop);
        if (!visible || document.hidden || !renderer) return;
        const dt = Math.min(clock.getDelta(), 0.05);
        applyMarker(false);
        // Scroll-linked tilt: pitch/roll the stage across the section's
        // viewport transit, zero at the center-of-view sweet spot. Reads the
        // live ref only — no React state per scroll tick, one render on change.
        if (hasScrollProgress && !reduced) {
          const raw = scrollLiveRef ? scrollLiveRef.current : scrollProgressRef.current;
          const p = Number.isFinite(raw) ? Math.min(1, Math.max(0, raw)) : 0;
          const rel = p * 2 - 1;
          const pitch = rel * -TILT_PITCH;
          const roll = rel * TILT_ROLL;
          if (stage.rotation.x !== pitch || stage.rotation.z !== roll) {
            stage.rotation.x = pitch;
            stage.rotation.z = roll;
            dirty = true;
          }
        }
        // Entrance settle: ease the arch up into its rest pose on first load.
        // Wall-clock based (frame-rate independent) and skipped under reduced
        // motion, which keeps a static first frame instead.
        if (entranceUntil && arch) {
          const t = Math.min(1, 1 - Math.max(0, entranceUntil - performance.now()) / ENTRANCE_MS);
          const eased = 1 - Math.pow(1 - t, 3);
          arch.group.position.y = -ENTRANCE_DROP * (1 - eased);
          dirty = true;
          if (t >= 1) {
            arch.group.position.y = 0;
            entranceUntil = 0;
            projectLabel();
          }
        }
        if (tween) {
          // Frame-rate-independent ease: the same feel at 60 Hz and 120 Hz.
          const k = 1 - Math.exp(-dt * 6.5);
          camera.position.lerp(tween.pos, k);
          controls?.target.lerp(tween.tgt, k);
          dirty = true;
          if (camera.position.distanceTo(tween.pos) < 0.5) {
            camera.position.copy(tween.pos);
            controls?.target.copy(tween.tgt);
            tween = null;
          }
        } else if (arch && !reduced && !userHold && !selectedMesh && !markerMesh.visible) {
          // Pause idle rotation while a tooth is selected so the FDI label
          // stays glued to its tooth, and while the journey marker is shown
          // so the stage camera keeps its tooth centered; rotation resumes
          // on deselect/reset or when the marker leaves.
          arch.group.rotation.y += dt * 0.08;
          dirty = true;
        }
        if (controls?.update()) dirty = true;
        if (dirty && renderer) {
          renderer.render(scene, camera);
          dirty = false;
        }
      };
      apiRef.current.refresh = () => {
        if (!renderer) return;
        applyMarker(true);
        // Marker-only refresh: reapply visibility without stealing the camera.
        setJawFilter(jawRef.current, false);
        controls?.update();
        renderer.render(scene, camera);
      };

      // Real geometry loads asynchronously; every consumer above guards null.
      void loadRealArch(controller.signal)
        .then((loaded) => {
          if (disposed) {
            disposeRealArch(loaded);
            return;
          }
          arch = loaded;
          // Rest pose: a slight three-quarter turn so the first frame already
          // shows the arch curve; idle rotation continues from here.
          arch.group.rotation.y = 0.2;
          stage.add(arch.group);
          // Bounds-driven home framing: the fitted distance comes from the
          // real dentition bounds, so molars never clip on desktop or mobile.
          const bounds = new THREE.Box3().setFromObject(arch.group);
          const center = bounds.getCenter(new THREE.Vector3());
          const sphere = bounds.getBoundingSphere(new THREE.Sphere());
          HOME_TGT.copy(center);
          const homeDir = HOME_POS.clone().sub(HOME_TGT).normalize();
          let fitDist = (sphere.radius / Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.05;
          // Portrait viewports are fov-limited horizontally: widen the distance
          // so molars never clip on narrow stages (replaces the old 1.22 guess).
          const aspectNow = (mount.clientWidth || 1) / (mount.clientHeight || 1);
          if (aspectNow < 1) fitDist *= Math.min(1.6, 1 / Math.max(aspectNow, 0.5));
          HOME_POS.copy(center).addScaledVector(homeDir, fitDist);
          presetDist = fitDist;
          presetTopDist = fitDist * 1.55;
          camera.position.copy(HOME_POS);
          controls?.target.copy(HOME_TGT);
          floorMesh.position.y = bounds.min.y - 8;
          setJawFilter(jawRef.current);
          // A wireframe toggled during loading must survive the late load.
          setWireframe(wireframeRef.current);
          // Entrance: AFTER the rest-pose fit above, sink the arch a few
          // units and fade the canvas in. If the stage is off-screen right
          // now, hold the drop and start the rise on the first visibility
          // transition so the entrance is always seen. Reduced motion skips
          // both and keeps a static first frame.
          if (!reduced && renderer) {
            arch.group.position.y = -ENTRANCE_DROP;
            if (visible) entranceUntil = performance.now() + ENTRANCE_MS;
            else entrancePending = true;
            renderer.domElement.style.transition = 'opacity 700ms ease-out';
            renderer.domElement.style.opacity = '0';
            requestAnimationFrame(() => {
              if (!disposed && renderer) renderer.domElement.style.opacity = '1';
            });
          }
          setStats({ teeth: arch.teeth.length, triangles: arch.triangles });
          setLoading(false);
          dirty = true;
          if (reduced) {
            applyMarker(true);
            controls?.update();
            if (renderer) renderer.render(scene, camera);
          }
        })
        .catch(() => {
          if (!disposed) {
            setLoading(false);
            setFailed(true);
          }
        });
      if (!reduced) loop();
      // Reduced motion: the loop never starts; frames render on load and on
      // every explicit action (marker/jaw/wireframe/preset/pick/resize).

      return teardown;
    } catch {
      if (!disposed) {
        teardown();
        setFailed(true);
      }
      return undefined;
    }
    // markerTRef/jawRef/wireframeRef/scrollProgressRef/scrollLiveRef/
    // hasScrollProgress (declared above) are written by React on every render
    // or are stable refs; the loop reads them. The mount-scoped effect must
    // never re-run.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Shared toolbar chips: same 44px target, resting elevation on the light
  // control row, and a soft inset ring for the pressed option. Transitions are
  // colour/shadow only and gated by motion-safe.
  const controlChip =
    'inline-flex max-w-full min-h-[44px] touch-manipulation select-none items-center rounded-full border px-3.5 text-xs font-bold transition-[background-color,border-color,color,box-shadow] motion-safe:duration-200 disabled:cursor-not-allowed disabled:opacity-50';
  const controlOn =
    'border-[var(--m-teal)] bg-[var(--m-teal-soft)] text-[var(--m-teal-deep)] shadow-[inset_0_0_0_1px_rgb(0_116_119/0.14)]';
  const controlOff =
    'border-[var(--m-line)] bg-white text-[var(--m-body)] shadow-[0_1px_2px_rgb(10_10_10/0.03)] hover:border-[var(--m-teal-mid)] hover:text-[var(--m-teal-deep)]';

  if (failed) {
    return (
      <div className={fill ? 'h-full min-h-[300px]' : showcase ? 'h-[420px] sm:h-[560px] lg:h-[620px]' : compact ? 'h-64 sm:h-[340px]' : 'h-[320px] sm:h-[440px]'}>
        <div className="flex h-full flex-col">
          <div className="min-h-0 flex-1">
            <ViewerFallback dark title={t.viewportLabel} reason={t.viewerCrashed} body={t.viewerKeepsWorking} />
          </div>
          <div className="flex justify-center pb-4">
            <SecondaryButton type="button" onClick={() => window.location.reload()}>
              {t.retry}
            </SecondaryButton>
          </div>
          <p className="px-6 pb-4 text-center text-xs text-[var(--m-night-body)]">{t.sampleNote}</p>
          <p className="px-6 pb-6 text-center text-xs text-[var(--m-night-body)]">
            <a
              className="inline-flex min-h-[44px] items-center underline decoration-dotted underline-offset-2 hover:text-[var(--m-teal-deep)]"
              href="https://creativecommons.org/licenses/by-sa/2.1/jp/"
              target="_blank"
              rel="noreferrer"
            >
              {t.sampleCredit}
            </a>
          </p>
        </div>
      </div>
    );
  }

  return (
    <>
      <style>{ENTRANCE_CSS}</style>
      <div className={fill ? 'flex h-full min-h-0 flex-col' : undefined}>
        <div
          ref={mountRef}
          aria-busy={loading}
          className={`arch-rise ${entered || loading ? 'arch-rise-in' : ''} relative min-w-0 overflow-hidden rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-[var(--m-night)] ${fill ? 'min-h-0 flex-1' : showcase ? 'h-[420px] sm:h-[560px] lg:h-[620px]' : compact ? 'h-64 sm:h-[340px]' : 'h-[320px] sm:h-[440px]'}`}
        >
          {loading ? (
            <div className="absolute inset-0 flex items-center justify-center">
              <div className="w-full max-w-[16rem]">
                <Loading size="lg" />
              </div>
            </div>
          ) : null}
          {showcase && !loading ? (
            <span className={`arch-follow arch-follow-1 ${entered ? 'arch-follow-in' : ''} tnum pointer-events-none absolute start-2 top-2 z-10 rounded-full border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)] px-2.5 py-1 text-[0.65rem] font-bold text-white`}>
              {t.demoBadge}
            </span>
          ) : null}
          {showcase && stats ? (
            <span className={`arch-follow arch-follow-2 ${entered ? 'arch-follow-in' : ''} tnum pointer-events-none absolute bottom-2 start-2 z-10 rounded-full border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)] px-2.5 py-1 text-[0.65rem] font-bold text-white`}>
              {stats.teeth} · {stats.triangles} {t.triangles}
            </span>
          ) : null}
          {selected ? (
            <div
              // Stable hook: the FDI label is the visual receipt of a tooth pick
              // (tests target it directly instead of a class-name guess).
              data-testid="tooth-pill"
              className={`tnum pointer-events-none absolute z-10 flex -translate-x-1/2 items-center gap-1 whitespace-nowrap rounded-full border border-[var(--m-line)] bg-white px-2.5 py-1 text-xs font-bold shadow ${selected.flip ? 'translate-y-2' : '-translate-y-full'}`}
              style={{ left: selected.x, top: selected.y }}
            >
              <span aria-live="polite" aria-atomic="true" className="flex items-center gap-1">
                <span dir="ltr">{selected.fdi}</span>
                <span aria-hidden>·</span>
                <span>{kindLabel(selected.kind)}</span>
              </span>
              <button
                type="button"
                aria-label={t.dismiss}
                title={t.dismiss}
                onClick={() => apiRef.current?.deselect()}
                className="pointer-events-auto -my-2 -me-2 ms-0.5 inline-flex min-h-[44px] min-w-[44px] items-center justify-center rounded-full leading-none text-[var(--m-mute)] transition-colors hover:bg-[var(--m-teal-soft)] hover:text-[var(--m-teal-deep)] focus-visible:outline focus-visible:outline-2 focus-visible:outline-[var(--m-teal)]"
              >
                ×
              </button>
            </div>
          ) : null}
        </div>
        <div className={`mt-3 flex flex-wrap items-center gap-1.5 ${fill ? 'shrink-0' : ''}`}>
          {controls.map((preset) => (
            <button
              key={preset}
              type="button"
              aria-pressed={activePreset === preset}
              disabled={loading}
              onClick={() => {
                setActivePreset(preset);
                apiRef.current?.setPreset(preset);
              }}
              className={`${controlChip} ${activePreset === preset ? controlOn : controlOff}`}
            >
              <span className="truncate">
                {preset === 'iso'
                  ? t.presetIso
                  : preset === 'front'
                    ? t.presetFront
                    : preset === 'left'
                      ? t.presetLeft
                      : preset === 'right'
                        ? t.presetRight
                        : preset === 'side'
                          ? t.presetSide
                          : t.presetTop}
              </span>
            </button>
          ))}
          <button
            type="button"
            disabled={loading}
            onClick={() => {
              setActivePreset(null);
              apiRef.current?.reset();
            }}
            className={`${controlChip} ${controlOff}`}
          >
            <span className="truncate">{t.fit}</span>
          </button>
          {chrome === 'full' ? (
            <span aria-hidden className="hidden h-5 w-px self-stretch bg-[var(--m-line)] sm:inline-block" />
          ) : null}
          {chrome === 'full'
            ? (['both', 'upper', 'lower'] as const).map((filter) => (
            <button
              key={filter}
              type="button"
              aria-pressed={jaw === filter}
              disabled={loading}
              onClick={() => {
                // A jaw refit moves the camera, so a claimed preset no longer
                // describes what the visitor is looking at.
                setActivePreset(null);
                setJaw(filter);
              }}
              className={`${controlChip} ${jaw === filter ? controlOn : controlOff}`}
            >
              <span className="truncate">{filter === 'both' ? t.jawBoth : filter === 'upper' ? t.jawUpper : t.jawLower}</span>
            </button>
          )) : null}
          {chrome === 'full' ? (
            <button
              type="button"
              aria-pressed={wireframe}
              disabled={loading}
              onClick={() => {
                const next = !wireframe;
                setWireframe(next);
                apiRef.current?.setWireframe(next);
              }}
              className={`${controlChip} ${wireframe ? controlOn : controlOff}`}
            >
              <span className="truncate">{t.wire}</span>
            </button>
          ) : null}
          {!compact && !showcase && stats ? (
            <span className="tnum ms-auto text-xs text-[var(--m-night-body)]">
              {stats.teeth} · {stats.triangles} {t.triangles}
            </span>
          ) : null}
        </div>
        {!compact ? (
          <>
            <p className="mt-2 text-xs text-[var(--m-night-body)]">{t.sampleNote}</p>
            <p className="mt-1 text-xs text-[var(--m-night-body)]">
              <a
                className="inline-flex min-h-[44px] items-center underline decoration-dotted underline-offset-2 hover:text-[var(--m-teal-deep)]"
                href="https://creativecommons.org/licenses/by-sa/2.1/jp/"
                target="_blank"
                rel="noreferrer"
              >
                {t.sampleCredit}
              </a>
            </p>
          </>
        ) : null}
      </div>
    </>
  );
}
