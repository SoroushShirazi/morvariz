// Hero 3D tooth: a procedural upper first molar (crown + three roots) in a dark studio environment. Lazy-loaded
// so the three.js chunk never blocks the landing document. A one-shot "specimen
// reveal" (camera settle + tooth emergence + ring pulse) plays on first visibility,
// then a slow pendulum float + pointer parallax on fine-pointer desktops; a single
// static settled frame under prefers-reduced-motion; the RAF loop pauses off-screen
// or when the tab hides. WebGL/parse failure → honest fallback panel.
//
// Engagement layer (layered on top of the reveal; transform-equivalent, zero
// per-frame allocations — every vector and spring is preallocated/closure state):
//  - magnetic tilt: a near-critically damped spring eases the specimen toward
//    the raw cursor (±2.2° yaw, ±1.7° pitch, ~3% overshoot — lively, but no
//    visible ringing on micro-movements), gated inversely by scroll so pointer
//    tilt + scroll yaw stay within ≈8° combined (±10° budget);
//  - cursor spotlight: a cool-white lamp + additive glow disc lerp to the cursor
//    projected through the frustum onto a virtual enamel plane (no raycast);
//    energy wakes only while the pointer is on (or hugging) the specimen stage,
//    so the lamp never points at empty space beside the tooth;
//  - press pulse: primary pointerdown kicks a one-shot spring (scale 1→1.03→1)
//    plus a ring/floor-glow flash, ≈0.5s; a second impulse inside the
//    double-click window (and any pulse during the celebration spin) is
//    suppressed so a dblclick reads as one pulse + one spin, never two pulses;
//  - idle micro-life: incommensurate compound sinusoids (yaw ±3° @ 33.4s,
//    pitch ±1.5° @ 21.6s, scale ±0.5% @ 19.2s) + particles drifting upward;
//  - double-click: a 360° celebration spin (2π yaw, 1.2s easeInOut, camera holds).
//
// Scroll-linked attitude: the landing page may pass `progress` (0 = hero fully in
// view, 1 = scrolled away). The prop is synced into a ref (never state), and the
// existing RAF loop eases toward it: a ≈8° yaw, a ≈6% camera dolly back, and a
// gentle scene dim. Absent prop → behavior is exactly the pre-scroll choreography;
// reduced motion never reads it (the loop that would apply it doesn't run).
//
// Material honesty: porcelain is faked with clearcoat glaze + sheen + an additive
// inverted hull (warm luminous rim where enamel thins) — no transmission pass, so
// no noise/banding and no extra scene render per frame.

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import { useLang } from '../i18n/lang';
import { webglAvailable } from '../studio/ModelViewport';
import { buildMolarGeometry } from './molarGeometry';

const clamp01 = (v: number) => Math.min(1, Math.max(0, v));
const easeOutCubic = (t: number) => 1 - Math.pow(1 - clamp01(t), 3);
const easeOutBack = (t: number) => {
  const u = clamp01(t);
  const c1 = 1.70158;
  const c3 = c1 + 1;
  return 1 + c3 * Math.pow(u - 1, 3) + c1 * Math.pow(u - 1, 2);
};
/** Frame-rate-independent exponential approach factor. */
const expK = (dt: number, rate: number) => 1 - Math.exp(-dt * rate);
const easeInOutQuad = (t: number) => {
  const u = clamp01(t);
  return u < 0.5 ? 2 * u * u : 1 - Math.pow(-2 * u + 2, 2) / 2;
};
const TWO_PI = Math.PI * 2;

// Magnetic tilt spring: ω ≈ 11 rad/s, ζ ≈ 0.75 → ~3% overshoot on a step,
// settled in ≈0.5s. Lightly under-damped so fast flicks still land with a
// hint of life, but heavy enough that normal micro-movements never read as
// ringing. Stable for the loop's dt ≤ 0.05 clamp.
const TILT_STIFFNESS = 121;
const TILT_DAMPING = 16.5;
// Press pulse spring: ω ≈ 13 rad/s, ζ ≈ 0.6; an impulse of 26 peaks at ~1
// (scale 1.03), dips ~-0.1, and settles in ≈0.5s.
const PRESS_STIFFNESS = 169;
const PRESS_DAMPING = 15.6;
const PRESS_IMPULSE = 26;
// Idle micro-life: three incommensurate sinusoid periods, slightly detuned
// from 33/21/19s so the combined pose never visibly repeats (the triple cycle
// is on the order of days, not the 73-minute LCM of the round values).
const IDLE_YAW_FREQ = TWO_PI / 33.4;
const IDLE_PITCH_FREQ = TWO_PI / 21.6;
const IDLE_SCALE_FREQ = TWO_PI / 19.2;
const SPIN_DURATION = 1.2;
// Soft boundary around the stage (px): the lamp stays awake a little past the
// canvas edge so entering/leaving never flickers, then decays off-stage.
const STAGE_MARGIN = 24;
// A second press impulse inside this window is swallowed: it is the second
// click of a double-click, whose answer is the celebration spin, not a
// second pulse.
const PRESS_REFIRE_MS = 400;

/**
 * Soft radial glow, painted per-pixel with a power falloff and a tiny
 * deterministic dither so additive compositing never shows radial-gradient
 * banding on the dark stage.
 */
function makeGlowTexture(r: number, g: number, b: number, coreAlpha: number): THREE.CanvasTexture {
  const size = 256;
  const canvas = document.createElement('canvas');
  canvas.width = size;
  canvas.height = size;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const image = ctx.createImageData(size, size);
    const data = image.data;
    for (let y = 0; y < size; y++) {
      for (let x = 0; x < size; x++) {
        const dx = (x + 0.5) / size - 0.5;
        const dy = (y + 0.5) / size - 0.5;
        const d = Math.min(1, Math.hypot(dx, dy) * 2);
        const falloff = Math.pow(1 - d, 2.4);
        const dither = (((x * 17 + y * 31) % 7) - 3) / 700;
        const i = (y * size + x) * 4;
        data[i] = r;
        data[i + 1] = g;
        data[i + 2] = b;
        data[i + 3] = Math.round(clamp01(coreAlpha * falloff + dither) * 255);
      }
    }
    ctx.putImageData(image, 0, 0);
  }
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

export function HeroTooth({ label, progress }: { label: string; progress?: number }) {
  const mountRef = useRef<HTMLDivElement>(null);
  // Latest scroll attitude from the landing page. Ref, not state: the RAF loop
  // reads it every frame and the scene effect never restarts, so scroll ticks
  // cost one passive ref assignment and no re-render inside this component.
  const scrollTargetRef = useRef(0);
  const { t } = useLang();
  const [failed, setFailed] = useState<'webgl' | 'scene' | null>(null);

  useEffect(() => {
    scrollTargetRef.current = clamp01(progress ?? 0);
  });

  useEffect(() => {
    const mount = mountRef.current;
    if (!mount || !webglAvailable()) {
      setFailed('webgl');
      return;
    }
    let disposed = false;
    let renderer: THREE.WebGLRenderer | null = null;
    let frame = 0;
    let observer: ResizeObserver | null = null;
    let visibility: IntersectionObserver | null = null;
    let onPointerMove: ((event: PointerEvent) => void) | null = null;
    let onPress: ((event: PointerEvent) => void) | null = null;
    let onDoubleClick: ((event: MouseEvent) => void) | null = null;
    let onContextLost: ((event: Event) => void) | null = null;
    let contextLost = false;
    const disposables: Array<{ dispose: () => void }> = [];

    try {
      const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      const finePointer = window.matchMedia('(pointer: fine)').matches;
      // MSAA only below DPR 2: at retina scale the supersampled buffer already
      // carries the anti-aliasing, so we skip the 4x resolve cost.
      const pixelRatio = Math.min(window.devicePixelRatio || 1, 2);

      renderer = new THREE.WebGLRenderer({
        antialias: pixelRatio < 2,
        alpha: true,
        powerPreference: 'high-performance',
      });
      renderer.setPixelRatio(pixelRatio);
      renderer.shadowMap.enabled = true;
      renderer.shadowMap.type = THREE.PCFSoftShadowMap;
      renderer.domElement.dataset.testid = 'hero-tooth-canvas';
      renderer.domElement.setAttribute('aria-hidden', 'true');
      // Display size is CSS-driven (never wider than the mount): the drawing
      // buffer follows the mount via reframe. Inline px styles would let an
      // early wide measurement stretch the grid track and clip the headline.
      renderer.domElement.style.display = 'block';
      renderer.domElement.style.width = '100%';
      renderer.domElement.style.height = '100%';
      mount.appendChild(renderer.domElement);
      // Context loss (GPU reset, driver hiccup, too many tabs) is unrecoverable
      // for this one-shot scene. Fail over to the honest static fallback instead
      // of leaving a frozen canvas; unmount runs the full dispose.
      onContextLost = (event: Event) => {
        event.preventDefault();
        if (contextLost) return;
        contextLost = true;
        cancelAnimationFrame(frame);
        setFailed('scene');
      };
      renderer.domElement.addEventListener('webglcontextlost', onContextLost, false);

      const scene = new THREE.Scene();
      const camera = new THREE.PerspectiveCamera(34, 1, 0.5, 240);

      const pmrem = new THREE.PMREMGenerator(renderer);
      const env = pmrem.fromScene(new RoomEnvironment(), 0.05).texture;
      scene.environment = env;
      disposables.push(pmrem, { dispose: () => env.dispose() });

      // Exposure discipline: the stage is near-black, so every light reads
      // stronger than its number. Key/rim/ambient are balanced so the crown
      // keeps form (no blown-out white) from the default camera on all DPRs;
      // ACES rolls the porcelain specular off gracefully.
      renderer.toneMapping = THREE.ACESFilmicToneMapping;
      renderer.toneMappingExposure = 0.88;

      const key = new THREE.DirectionalLight(0xffffff, 1.6);
      key.position.set(10, 14, 12);
      key.castShadow = true;
      key.shadow.mapSize.set(1024, 1024);
      key.shadow.camera.near = 1;
      key.shadow.camera.far = 90;
      const shadowSpan = 16;
      key.shadow.camera.left = -shadowSpan;
      key.shadow.camera.right = shadowSpan;
      key.shadow.camera.top = shadowSpan;
      key.shadow.camera.bottom = -shadowSpan;
      key.shadow.bias = -0.0004;
      key.shadow.normalBias = 0.4;
      key.shadow.radius = 2.5;
      key.target.position.set(0, -1, 0);
      scene.add(key, key.target);

      const fill = new THREE.DirectionalLight(0xfff1e2, 0.4);
      fill.position.set(-6, 3, 16);
      scene.add(fill);
      const rim = new THREE.DirectionalLight(0x7dd3fc, 0.9);
      rim.position.set(-12, 5, -10);
      scene.add(rim);
      // Kicker from below: a delicate teal lift along the incisal edge.
      const kicker = new THREE.DirectionalLight(0x5eead4, 0.5);
      kicker.position.set(0, -9, -4);
      scene.add(kicker);
      scene.add(new THREE.AmbientLight(0xdbeafe, 0.2));

      const group = new THREE.Group();
      scene.add(group);

      const geometry = buildMolarGeometry();
      disposables.push(geometry);
      // Enamel PBR: near-white porcelain, wet clearcoat, low base roughness so
      // the RoomEnvironment paints long soft window reflections instead of a
      // chalky diffuse — the glossy molar look. Crown authored upright
      // (occlusal table up, roots down), so no presentation flip is applied.
      const toothMaterial = new THREE.MeshPhysicalMaterial({
        color: 0xf7f3e8,
        roughness: 0.15,
        metalness: 0,
        ior: 1.5,
        clearcoat: 1.0,
        clearcoatRoughness: 0.1,
        sheen: 0.6,
        sheenColor: 0xfff6e2,
        sheenRoughness: 0.35,
        envMapIntensity: 1.3,
      });
      disposables.push(toothMaterial);
      const tooth = new THREE.Mesh(geometry, toothMaterial);
      tooth.castShadow = true;
      group.add(tooth);

      // Porcelain edge translucency: an additive inverted hull, slightly larger
      // than the tooth. Its back faces peek out only around the silhouette — a
      // warm luminous rim where enamel is thin — with none of the
      // transmission-pass noise or cost. Same height, radially enlarged.
      const shellGeometry = geometry.clone();
      shellGeometry.computeBoundingSphere();
      const shellCenter = shellGeometry.boundingSphere?.center ?? new THREE.Vector3();
      shellGeometry.translate(-shellCenter.x, -shellCenter.y, -shellCenter.z);
      shellGeometry.scale(1.025, 1, 1.025);
      shellGeometry.translate(shellCenter.x, shellCenter.y, shellCenter.z);
      shellGeometry.computeVertexNormals();
      disposables.push(shellGeometry);
      const shellMaterial = new THREE.MeshBasicMaterial({
        color: 0xffe0b0,
        transparent: true,
        opacity: 0.28,
        side: THREE.BackSide,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
      });
      disposables.push(shellMaterial);
      const shell = new THREE.Mesh(shellGeometry, shellMaterial);
      shell.renderOrder = 1;
      group.add(shell);

      // Measurement ring around the crown: a crisp cyan line + a soft halo.
      // Seated at the crown's cervical third so it reads as a dimension line,
      // not a floating orbit.
      const ringMaterial = new THREE.MeshBasicMaterial({
        color: 0x67e8f9,
        transparent: true,
        opacity: 0.55,
      });
      const ring = new THREE.Mesh(new THREE.TorusGeometry(5.4, 0.032, 12, 180), ringMaterial);
      ring.geometry.rotateX(Math.PI / 2);
      ring.position.y = 2.6;
      ring.castShadow = true;
      ring.renderOrder = 2;
      disposables.push(ring.geometry, ringMaterial);
      group.add(ring);

      const ringHaloMaterial = new THREE.MeshBasicMaterial({
        color: 0x22d3ee,
        transparent: true,
        opacity: 0.1,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
      });
      const ringHalo = new THREE.Mesh(
        new THREE.TorusGeometry(5.4, 0.22, 12, 180),
        ringHaloMaterial,
      );
      ringHalo.geometry.rotateX(Math.PI / 2);
      ringHalo.position.y = 2.6;
      ringHalo.renderOrder = 2;
      disposables.push(ringHalo.geometry, ringHaloMaterial);
      group.add(ringHalo);

      // Floor glow under the crown + a faint backdrop halo for depth separation.
      const glowTexture = makeGlowTexture(103, 232, 249, 0.55);
      disposables.push(glowTexture);
      const glowMaterial = new THREE.MeshBasicMaterial({
        map: glowTexture,
        transparent: true,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
      });
      const glow = new THREE.Mesh(new THREE.PlaneGeometry(26, 26), glowMaterial);
      glow.geometry.rotateX(-Math.PI / 2);
      glow.position.y = -11.8;
      glow.renderOrder = 2;
      disposables.push(glow.geometry, glowMaterial);
      scene.add(glow);

      const backdropTexture = makeGlowTexture(125, 180, 255, 0.32);
      disposables.push(backdropTexture);
      const backdropMaterial = new THREE.MeshBasicMaterial({
        map: backdropTexture,
        transparent: true,
        opacity: 0.5,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
      });
      const backdrop = new THREE.Mesh(new THREE.PlaneGeometry(70, 46), backdropMaterial);
      backdrop.position.set(0, 1.5, -18);
      backdrop.renderOrder = 1;
      disposables.push(backdrop.geometry, backdropMaterial);
      scene.add(backdrop);

      // Soft contact shadow that grounds the tooth inside the floor glow.
      const shadowCatcherMaterial = new THREE.ShadowMaterial({ opacity: 0.34 });
      const shadowCatcher = new THREE.Mesh(
        new THREE.PlaneGeometry(30, 30),
        shadowCatcherMaterial,
      );
      shadowCatcher.geometry.rotateX(-Math.PI / 2);
      shadowCatcher.position.y = -11.96;
      shadowCatcher.receiveShadow = true;
      shadowCatcher.renderOrder = 3;
      disposables.push(shadowCatcher.geometry, shadowCatcherMaterial);
      scene.add(shadowCatcher);

      // Restrained particle field: a sparse dust shell around the specimen.
      // Each mote carries a seed pose, a personal drift speed and a sway phase
      // so the idle drift (slow upward conveyor + faint lateral sway) is a
      // pure function of elapsed time — no integration state, no popping.
      const particleCount = 54;
      const PARTICLE_MIN_Y = -11;
      const PARTICLE_RANGE_Y = 26;
      const positions = new Float32Array(particleCount * 3);
      const seedPositions = new Float32Array(particleCount * 3);
      const particleSpeed = new Float32Array(particleCount);
      const particlePhase = new Float32Array(particleCount);
      for (let i = 0; i < particleCount; i++) {
        const angle = (i / particleCount) * Math.PI * 2;
        const radius = 8 + ((i * 37) % 11);
        const y = PARTICLE_MIN_Y + ((i * 53) % 26);
        seedPositions[i * 3] = positions[i * 3] = Math.cos(angle) * radius;
        seedPositions[i * 3 + 1] = positions[i * 3 + 1] = y;
        seedPositions[i * 3 + 2] = positions[i * 3 + 2] = Math.sin(angle) * radius;
        // 0.16–0.58 u/s: a full 26-unit column takes 45–160s to traverse.
        particleSpeed[i] = 0.16 + ((i * 31) % 47) * 0.009;
        particlePhase[i] = i * 1.7;
      }
      const particleGeometry = new THREE.BufferGeometry();
      particleGeometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
      const particleAttr = particleGeometry.getAttribute('position') as THREE.BufferAttribute;
      const particleMaterial = new THREE.PointsMaterial({
        color: 0x7dd3fc,
        // Slightly larger than pure-physical so the dust still reads at DPR 1
        // (≈2px motes) without bloating on retina.
        size: 0.16,
        transparent: true,
        opacity: 0.5,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
      });
      disposables.push(particleGeometry, particleMaterial);
      const particles = new THREE.Points(particleGeometry, particleMaterial);
      particles.renderOrder = 4;
      scene.add(particles);

      // Cursor spotlight: a cool-white exam lamp hanging in front of the crown.
      // Only its target moves — the cursor is projected through the frustum onto
      // a virtual enamel plane each frame (no raycast) and both the lamp target
      // and a small additive glow disc lerp to that point. Fine pointers only:
      // coarse-pointer devices never move it, and it stays out of the shader.
      const spot = new THREE.SpotLight(0xdfefff, 0, 22, 0.43, 0.75, 1);
      spot.visible = finePointer;
      scene.add(spot, spot.target);
      const spotGlowTexture = makeGlowTexture(228, 242, 255, 0.65);
      disposables.push(spotGlowTexture);
      const spotGlowMaterial = new THREE.MeshBasicMaterial({
        map: spotGlowTexture,
        transparent: true,
        opacity: 0,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
      });
      disposables.push(spotGlowMaterial);
      const spotGlow = new THREE.Mesh(new THREE.CircleGeometry(1.7, 32), spotGlowMaterial);
      spotGlow.visible = finePointer;
      spotGlow.renderOrder = 5;
      scene.add(spotGlow);
      disposables.push(spotGlow.geometry);

      // Framing: fit tooth + ring with breathing room (bounding-sphere fit that
      // respects the tighter of the horizontal/vertical half-fields, so narrow
      // portrait containers never clip). Slight 3/4 camera for labial + mesial.
      const toothBounds = geometry.boundingSphere?.radius ?? 12;
      const baseTarget = new THREE.Vector3(0, 0.5, 0);
      const baseDirection = new THREE.Vector3(0.3, 0.12, 1).normalize();
      const basePosition = new THREE.Vector3();
      const desiredCamera = new THREE.Vector3();
      const introOffset = new THREE.Vector3();
      const parallaxOffset = new THREE.Vector3();
      const scrollOffset = new THREE.Vector3();
      let fitDistance = 44;
      // Cursor-projection plane + lamp anchor (recomputed on reframe) and the
      // preallocated scratch vectors the spotlight math reuses every frame.
      const spotAnchor = new THREE.Vector3();
      const spotPlanePoint = new THREE.Vector3();
      const tmpCamDir = new THREE.Vector3();
      const tmpCamRight = new THREE.Vector3();
      const tmpCamUp = new THREE.Vector3();
      const tmpRay = new THREE.Vector3();
      const spotTargetPoint = new THREE.Vector3();
      let tanHalfFovV = 0.5;
      let tanHalfFovH = 0.5;

      // One-shot reveal choreography (≈2.7s, plays once on first visibility).
      // Reduced-motion renders the fully settled frame instead — settleFrame
      // sets every intro-driven value to its final state.
      let animTime = 0;
      let elapsed = 0;
      let pointerX = 0;
      let pointerY = 0;
      let targetPointerX = 0;
      let targetPointerY = 0;
      // Smoothed scroll attitude (0 = hero in view). Seeded from the ref so a
      // mid-scroll mount (deep link / reload with history scroll) starts
      // settled, then eased each frame so fast scrolls glide and off-screen
      // pauses never jump on return.
      let scrollProgress = scrollTargetRef.current;

      // Engagement state (all scalars — the per-frame path allocates nothing).
      let tiltX = 0;
      let tiltY = 0;
      let tiltVelX = 0;
      let tiltVelY = 0;
      let spotEnergyTarget = 0;
      let spotEnergy = 0;
      let pressPos = 0;
      let pressVel = 0;
      let ringFlash = 0;
      let spinT = 1; // 1 = celebration complete
      let spinYaw = 0;
      const raycaster = new THREE.Raycaster();
      const pointerNdc = new THREE.Vector2();

      const settleFrame = () => {
        group.rotation.set(0, 0, 0);
        group.position.set(0, 0, 0);
        group.scale.setScalar(1);
        tooth.scale.setScalar(1);
        ring.scale.setScalar(1);
        ringHalo.scale.setScalar(1);
        ringMaterial.opacity = 0.55;
        ringHaloMaterial.opacity = 0.1;
        glowMaterial.opacity = 1;
        backdropMaterial.opacity = 0.5;
        particleMaterial.opacity = 0.5;
        key.intensity = 1.6;
        rim.intensity = 0.9;
        kicker.intensity = 0.5;
        fill.intensity = 0.4;
        spot.intensity = 0;
        spot.position.copy(spotAnchor);
        spot.target.position.copy(spotPlanePoint);
        spotGlowMaterial.opacity = 0;
        camera.position.copy(basePosition);
        camera.lookAt(baseTarget);
      };

      const reframe = () => {
        const width = mount.clientWidth || 1;
        const height = mount.clientHeight || 1;
        renderer?.setSize(width, height, false);
        if (!renderer) return;
        camera.aspect = width / height;
        camera.updateProjectionMatrix();
        const halfFovV = THREE.MathUtils.degToRad(camera.fov / 2);
        const halfFov = Math.min(halfFovV, Math.atan(Math.tan(halfFovV) * camera.aspect));
        const contentRadius = Math.max(toothBounds * 1.04, 6.9);
        fitDistance = (contentRadius / Math.tan(halfFov)) * 1.12;
        basePosition.copy(baseTarget).addScaledVector(baseDirection, fitDistance);
        // Spotlight anchor hangs 9 units out from the crown; the projection
        // plane sits ~2.6 units out, just in front of the labial surface.
        spotAnchor.copy(baseTarget).addScaledVector(baseDirection, 9);
        spotPlanePoint.copy(baseTarget).addScaledVector(baseDirection, 2.6);
        spot.position.copy(spotAnchor);
        spot.target.position.copy(spotPlanePoint);
        spotGlow.position.copy(spotPlanePoint);
        tanHalfFovV = Math.tan(halfFovV);
        tanHalfFovH = tanHalfFovV * camera.aspect;
        if (reduced) {
          settleFrame();
          renderer.render(scene, camera);
        }
      };
      reframe();
      if (import.meta.env.DEV) {
        (window as unknown as Record<string, unknown>).__heroDebug = {
          scene,
          camera,
          renderer,
          tooth,
          group,
          toothBounds,
          reduced,
        };
      }
      if (!reduced) {
        // Start the reveal from its first pose so the opening frame is composed,
        // not an accidental close-up from the origin.
        introOffset.set(0, -2.8, 6);
        camera.position.copy(basePosition).add(introOffset);
        camera.lookAt(baseTarget);
        // Fresh matrixWorld so the spotlight projection and the dblclick
        // raycast read a valid camera basis before the first render.
        camera.updateMatrixWorld();
      }
      observer = new ResizeObserver(reframe);
      observer.observe(mount);

      const cleanup = () => {
        disposed = true;
        cancelAnimationFrame(frame);
        if (finePointer && onPointerMove) window.removeEventListener('pointermove', onPointerMove);
        if (onPress) mount.removeEventListener('pointerdown', onPress);
        if (onDoubleClick) mount.removeEventListener('dblclick', onDoubleClick);
        if (onContextLost && renderer) renderer.domElement.removeEventListener('webglcontextlost', onContextLost);
        observer?.disconnect();
        visibility?.disconnect();
        for (const item of disposables) item.dispose();
        renderer?.dispose();
        if (renderer && mount.contains(renderer.domElement)) mount.removeChild(renderer.domElement);
        renderer = null;
      };

      // Reduced motion: the single fitted settled frame above is the whole experience.
      if (reduced) return cleanup;

      let visible = true;
      onPointerMove = (event: PointerEvent) => {
        const rect = mount.getBoundingClientRect();
        if (rect.width <= 0 || rect.height <= 0) return;
        targetPointerX = ((event.clientX - rect.left) / rect.width) * 2 - 1;
        targetPointerY = ((event.clientY - rect.top) / rect.height) * 2 - 1;
        // Wake the lamp only while the pointer is on (or hugging) the stage.
        // Over the copy column it fades instead: a lamp aimed at empty space
        // beside the tooth reads as a glitch, and one that chases the cursor
        // across the whole window is noise. Magnetic tilt and the subtle
        // camera parallax still follow the pointer everywhere.
        spotEnergyTarget =
          event.clientX >= rect.left - STAGE_MARGIN &&
          event.clientX <= rect.right + STAGE_MARGIN &&
          event.clientY >= rect.top - STAGE_MARGIN &&
          event.clientY <= rect.bottom + STAGE_MARGIN
            ? 1
            : 0;
      };
      if (finePointer) window.addEventListener('pointermove', onPointerMove);

      // Press pulse: a primary-button tap kicks a one-shot spring impulse
      // (specimen scale 1 → 1.03 → 1) plus a quick ring/floor-glow flash.
      // A dblclick fires two pointerdowns ~100–400ms apart: the second one
      // (and any press while the celebration spin is in flight) is swallowed,
      // so a double-click reads as one pulse + one spin, never a double pulse.
      let lastPressAt = -1;
      onPress = (event: PointerEvent) => {
        if (event.button !== 0) return;
        const now = performance.now();
        if (spinT < 1 || now - lastPressAt < PRESS_REFIRE_MS) return;
        lastPressAt = now;
        pressVel += PRESS_IMPULSE;
        ringFlash = 1;
      };
      mount.addEventListener('pointerdown', onPress);

      // Double-click the tooth → one 360° celebration spin (yaw 2π over 1.2s,
      // easeInOut; the camera holds). Event-driven raycast only — never per
      // frame. A spin in flight is never interrupted: re-triggers are ignored
      // until it lands, and the whole thing is skippable (scroll/pause rules
      // still apply, nothing is locked).
      onDoubleClick = (event: MouseEvent) => {
        if (spinT < 1) return;
        const rect = mount.getBoundingClientRect();
        if (rect.width <= 0 || rect.height <= 0) return;
        pointerNdc.set(
          ((event.clientX - rect.left) / rect.width) * 2 - 1,
          -((event.clientY - rect.top) / rect.height) * 2 + 1,
        );
        raycaster.setFromCamera(pointerNdc, camera);
        if (raycaster.intersectObject(tooth, false).length > 0) spinT = 0;
      };
      mount.addEventListener('dblclick', onDoubleClick);

      visibility = new IntersectionObserver(
        (entries) => {
          visible = entries[0]?.isIntersecting ?? true;
        },
        { threshold: 0.05 },
      );
      visibility.observe(mount);

      const progress = (start: number, dur: number) => clamp01((animTime - start) / dur);

      const applyFrame = (dt: number) => {
        animTime += dt;
        elapsed += dt;
        const pCamera = easeOutCubic(progress(0.05, 2.0));
        const pTooth = easeOutCubic(progress(0.2, 1.6));
        const pRing = easeOutBack(progress(0.45, 1.5));
        const pGlow = easeOutCubic(progress(0.1, 2.2));
        const pParticles = easeOutCubic(progress(0.3, 2.6));

        pointerX += (targetPointerX - pointerX) * expK(dt, 3.4);
        pointerY += (targetPointerY - pointerY) * expK(dt, 3.4);

        // Scroll attitude: frame-rate-independent ease toward the latest prop
        // value (ref read only — no allocations, no state). A zero target
        // (prop absent) leaves every scroll term exactly at its baseline.
        scrollProgress += (scrollTargetRef.current - scrollProgress) * expK(dt, 4.5);

        // Magnetic tilt: near-critically damped spring toward the raw cursor
        // (~3% overshoot, no visible ringing). Scaled by pTooth and
        // (1 - scrollProgress) so the combined pointer + scroll yaw is a
        // convex blend that never exceeds ≈8° — inside the ±10° budget.
        tiltVelX += ((targetPointerX - tiltX) * TILT_STIFFNESS - tiltVelX * TILT_DAMPING) * dt;
        tiltX += tiltVelX * dt;
        tiltVelY += ((targetPointerY - tiltY) * TILT_STIFFNESS - tiltVelY * TILT_DAMPING) * dt;
        tiltY += tiltVelY * dt;
        const magneticYaw = tiltX * 0.038 * pTooth * (1 - scrollProgress);
        const magneticPitch = -tiltY * 0.03 * pTooth * (1 - scrollProgress);

        // Idle micro-life: compound sinusoid with incommensurate periods —
        // the pose never visibly repeats within a session. During the
        // celebration spin the slow sinusoids hand over, so the 360° reads
        // crisp rather than wobbling.
        const spinFocus = spinT < 1 ? Math.sin(spinT * Math.PI) : 0;
        const idleYaw = Math.sin(elapsed * IDLE_YAW_FREQ + 0.8) * 0.0524 * (1 - spinFocus); // ±3° @ 33.4s
        const idlePitch = Math.sin(elapsed * IDLE_PITCH_FREQ + 2.4) * 0.0262 * (1 - spinFocus); // ±1.5° @ 21.6s
        const idleScale = Math.sin(elapsed * IDLE_SCALE_FREQ + 4.1) * 0.005; // ±0.5% @ 19.2s
        const introYaw = -0.55 * (1 - pTooth);
        // ≈8° max: the specimen turns as the hero leaves view.
        const scrollYaw = scrollProgress * 0.14;

        // Press pulse: one-shot spring impulse (scale 1 → 1.03 → 1, ≈0.5s)
        // plus a ring/floor flash that decays exponentially.
        pressVel += (-PRESS_STIFFNESS * pressPos - PRESS_DAMPING * pressVel) * dt;
        pressPos += pressVel * dt;
        ringFlash += (0 - ringFlash) * expK(dt, 5.5);

        // Double-click celebration: yaw sweeps a full 2π over 1.2s easeInOut;
        // the camera holds. At completion the extra 2π is folded back to 0
        // (equivalent rotation) so the euler stays small and drift-free.
        if (spinT < 1) {
          spinT = Math.min(1, spinT + dt / SPIN_DURATION);
          spinYaw = easeInOutQuad(spinT) * TWO_PI;
          if (spinT >= 1) spinYaw = 0;
        }

        group.rotation.y = idleYaw * pTooth + introYaw + magneticYaw + scrollYaw + spinYaw;
        group.rotation.x = idlePitch * pTooth + magneticPitch;
        group.position.y = Math.sin(elapsed * 0.55) * 0.3 * pTooth;
        group.scale.setScalar(1 + (idleScale + pressPos * 0.03) * pTooth);
        tooth.scale.setScalar(0.86 + 0.14 * pTooth);

        const ringScale = 1 + (1 - pRing) * 0.35;
        ring.scale.setScalar(ringScale);
        ringHalo.scale.setScalar(ringScale);
        ringMaterial.opacity = 0.55 * pRing * (1 + 0.1 * Math.sin(elapsed * 0.7) * pRing + 0.55 * ringFlash);
        ringHaloMaterial.opacity = 0.1 * pRing * (1 + 1.3 * ringFlash);
        // The stage dims with the scroll: floor glow and backdrop fall first,
        // so the departing specimen reads against a quieter field.
        glowMaterial.opacity = pGlow * (1 - 0.2 * scrollProgress) * (1 + 0.18 * ringFlash);
        backdropMaterial.opacity = 0.5 * pGlow * (1 - 0.28 * scrollProgress);
        particleMaterial.opacity = 0.5 * pParticles;

        // Particles drift upward on a slow per-mote conveyor (wrapped in
        // place, so nothing pops) with a faint lateral sway. A pure function
        // of elapsed time — it pauses with the loop, off-screen and hidden.
        for (let i = 0; i < particleCount; i++) {
          const j = i * 3;
          positions[j] = seedPositions[j] + Math.sin(elapsed * 0.11 + particlePhase[i]) * 0.5;
          positions[j + 1] =
            PARTICLE_MIN_Y + ((seedPositions[j + 1] - PARTICLE_MIN_Y + elapsed * particleSpeed[i]) % PARTICLE_RANGE_Y);
          positions[j + 2] = seedPositions[j + 2] + Math.cos(elapsed * 0.08 + particlePhase[i] * 1.3) * 0.5;
        }
        particleAttr.needsUpdate = true;
        particles.rotation.y = -elapsed * 0.03;

        // Cursor spotlight: project the eased cursor through the frustum onto
        // the virtual enamel plane (camera-basis math, no raycast, no
        // allocation; ray·dir == 1 by construction), then lerp the lamp target
        // and the emissive glow disc to that point. Energy wakes while the
        // pointer moves over the stage and decays quickly once it rests or
        // leaves, so the lamp never just hangs there.
        spotEnergyTarget *= Math.exp(-dt * 1.1);
        spotEnergy += (spotEnergyTarget - spotEnergy) * expK(dt, 2.2);
        camera.getWorldDirection(tmpCamDir);
        tmpCamRight.set(1, 0, 0).applyQuaternion(camera.quaternion);
        tmpCamUp.set(0, 1, 0).applyQuaternion(camera.quaternion);
        tmpRay.copy(spotPlanePoint).sub(camera.position);
        const depth = tmpRay.dot(tmpCamDir);
        tmpRay
          .copy(tmpCamDir)
          .addScaledVector(tmpCamRight, pointerX * 0.85 * tanHalfFovH)
          .addScaledVector(tmpCamUp, pointerY * 0.85 * tanHalfFovV);
        const denom = tmpRay.dot(tmpCamDir);
        spotTargetPoint.copy(camera.position).addScaledVector(tmpRay, depth / denom);
        spot.target.position.lerp(spotTargetPoint, expK(dt, 7));
        spotGlow.position.lerp(spotTargetPoint, expK(dt, 5.5));
        spotGlow.quaternion.copy(camera.quaternion);
        spot.intensity = 1.0 * spotEnergy * pGlow * (1 - 0.65 * scrollProgress);
        spotGlowMaterial.opacity = 0.5 * spotEnergy * pGlow * (1 - 0.65 * scrollProgress);
        spotGlow.scale.setScalar(0.92 + 0.22 * spotEnergy);

        // The reveal starts from a readable frame, not near-black: the light
        // floor (0.45) keeps the specimen visible on the very first painted
        // frame while the choreography still ramps to full exposure.
        key.intensity = 1.6 * (0.45 + 0.55 * easeOutCubic(progress(0, 1.4))) * (1 - 0.18 * scrollProgress);
        rim.intensity = 0.9 * (0.45 + 0.55 * easeOutCubic(progress(0.15, 1.5))) * (1 - 0.18 * scrollProgress);
        kicker.intensity = 0.5 * (0.45 + 0.55 * easeOutCubic(progress(0.3, 1.7))) * (1 - 0.18 * scrollProgress);
        fill.intensity = 0.4 * (0.6 + 0.4 * easeOutCubic(progress(0.1, 1.8))) * (1 - 0.18 * scrollProgress);

        introOffset.set(0, -2.8, 6).multiplyScalar(1 - pCamera);
        parallaxOffset.set(pointerX * 5, pointerY * 1.7, 0);
        // ≈6% dolly back along the framing direction as the hero scrolls out —
        // a transform-only retreat, no re-fit, no allocation.
        scrollOffset.set(0, 0, 0).addScaledVector(baseDirection, fitDistance * 0.06 * scrollProgress);
        desiredCamera.copy(basePosition).add(introOffset).add(parallaxOffset).add(scrollOffset);
        camera.position.lerp(desiredCamera, expK(dt, 5.5));
        camera.lookAt(baseTarget);
      };

      const clock = new THREE.Clock();
      const loop = () => {
        if (disposed) return;
        frame = requestAnimationFrame(loop);
        if (!visible || document.hidden || !renderer) return;
        const dt = Math.min(clock.getDelta(), 0.05);
        applyFrame(dt);
        renderer.render(scene, camera);
      };
      loop();

      return cleanup;
    } catch {
      if (!disposed) setFailed('scene');
      try {
        if (renderer && mount.contains(renderer.domElement)) mount.removeChild(renderer.domElement);
        renderer?.dispose();
      } catch {
        /* fallback already covers the failure */
      }
      return undefined;
    }
  }, []);

  if (failed) {
    return (
      <div
        data-testid="hero-tooth-fallback"
        className="flex h-full w-full flex-col items-center justify-center gap-3 rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-white/5 p-6 text-center shadow-[inset_0_1px_0_rgb(255_255_255/0.06)]"
        role="img"
        aria-label={`${label}. ${failed === 'webgl' ? t.webglUnavailable : t.threeDUnavailable}`}
      >
        <svg aria-hidden viewBox="0 0 120 160" className="h-36 w-28 text-[var(--m-cyan)]">
          <path
            d="M38 22c0-8 8-13 17-11 5 1 7 5 9 5h5c2 0 4-4 9-5 9-2 17 3 17 11 0 18-7 25-10 43-2 12-4 26-10 26-7 0-5-19-10-19s-2 19-10 19c-6 0-8-14-10-26-3-18-7-25-7-43Z"
            fill="none"
            stroke="currentColor"
            strokeWidth="3"
            strokeLinejoin="round"
          />
          <circle cx="74" cy="60" r="3" fill="currentColor" />
          <circle cx="88" cy="82" r="3" fill="currentColor" />
          <line x1="74" y1="60" x2="88" y2="82" stroke="currentColor" strokeWidth="1.5" strokeDasharray="4 3" />
        </svg>
        <p className="text-sm font-semibold text-white">{label}</p>
        {/* Honest failure state: the specimen name plus the real reason, not a
            fake-interactive stand-in. Same framed panel chrome as the lazy-load
            skeleton, so the failure never reads as a hole in the layout. */}
        <p className="max-w-[26ch] text-xs leading-5 text-[var(--m-night-body)]">
          {failed === 'webgl' ? t.webglUnavailable : t.threeDUnavailable}
        </p>
      </div>
    );
  }

  return <div ref={mountRef} role="img" aria-label={label} className="h-full w-full" />;
}
