// JourneyScenes: one shared WebGL renderer, eight genuinely different step-driven
// 3D scenes. The landing Journey previously showed the same dental arch for every
// workflow step; each step now maps to its own procedural composition built from
// Three.js primitives in a consistent studio style (night stage, porcelain + teal
// materials, soft shadows). No external assets, no licensing burden, no network
// fetch — so rapid step switching can never show a stale scene.
//
// Step changes never remount the renderer: the mount effect runs once and every
// swap rebuilds only the step's scene group inside the same context, masked by a
// night dip and a short camera glide into the new scene's home angle. On first
// intersection the stage "assembles" (lights rise, camera settles). An optional
// scrollProgress prop (0 → section start, 1 → fully scrolled) drifts the camera
// visually toward the NEXT step's home as the visitor scrolls — bounded to 45%
// of the way so the scene never leaves its own composition, frozen while the
// visitor hovers or orbits, transform-only, never touching the active step,
// focus, or React state. Under
// prefers-reduced-motion the swap is instant, the entrance is static and the
// canvas only re-renders on demand (step change, resize, orbit).
//
// Honesty contract: every scene carries a "Demo preview" marker and only
// illustrative sample tokens (FDI numbers, format names); nothing here claims a
// patient case, a saved measurement, an assignment, or a completed delivery.
// The prescription spec-band micro-label repeats the exact sample token the
// scene badge shows ("A2 · FDI 11–22") — never invented micro-text.

import { useEffect, useRef, useState } from 'react';
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { ViewerFallback, webglAvailable, type Vec3 } from '../studio/ModelViewport';
import { Loading } from '../components/ui';
import { useLang } from '../i18n/lang';

export type JourneyStepKey =
  | 'intake'
  | 'prescription'
  | 'preflight'
  | 'file'
  | 'queue'
  | 'chart'
  | 'measure'
  | 'deliver';

export const JOURNEY_SCENE_KEYS: JourneyStepKey[] = [
  'intake',
  'prescription',
  'preflight',
  'file',
  'queue',
  'chart',
  'measure',
  'deliver',
];

interface StepDef {
  home: { pos: Vec3; tgt: Vec3 };
  build: (ctx: SceneCtx) => THREE.Group;
}

interface SceneCtx {
  porcelain: THREE.MeshStandardMaterial;
  porcelainSoft: THREE.MeshStandardMaterial;
  teal: THREE.MeshStandardMaterial;
  tealGlow: THREE.MeshBasicMaterial;
  paper: THREE.MeshStandardMaterial;
  tray: THREE.MeshStandardMaterial;
  amber: THREE.MeshStandardMaterial;
  slate: THREE.MeshStandardMaterial;
}

// ── Shared geometry pool ─────────────────────────────────────────────────────
// Every step rebuild reuses these unit primitives (scaled per use), so rapid
// step switching allocates almost nothing. Pool members are never disposed;
// three.js re-uploads them automatically after a context loss.
const sharedGeo = new WeakSet<THREE.BufferGeometry>();
function pooled<T extends THREE.BufferGeometry>(geometry: T): T {
  sharedGeo.add(geometry);
  return geometry;
}
const UNIT_BOX = pooled(new THREE.BoxGeometry(1, 1, 1));
const UNIT_BALL = pooled(new THREE.SphereGeometry(1, 20, 20));
const UNIT_CONE = pooled(new THREE.ConeGeometry(1, 1, 12));
const UNIT_CYLINDER = pooled(new THREE.CylinderGeometry(1, 1, 1, 12));

function std(color: number, roughness = 0.55, extra: Partial<THREE.MeshStandardMaterialParameters> = {}) {
  return new THREE.MeshStandardMaterial({ color, roughness, metalness: 0.08, ...extra });
}

function box(w: number, h: number, d: number, material: THREE.Material) {
  const mesh = new THREE.Mesh(UNIT_BOX, material);
  mesh.scale.set(w, h, d);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  return mesh;
}

function ball(r: number, material: THREE.Material) {
  const mesh = new THREE.Mesh(UNIT_BALL, material);
  mesh.scale.setScalar(r);
  mesh.castShadow = true;
  return mesh;
}

function toothMesh(material: THREE.Material, scale = 1) {
  // Stylized single tooth: crown box + tapered root cone, grouped for placement.
  const group = new THREE.Group();
  const crown = box(1.5 * scale, 1.1 * scale, 1.2 * scale, material);
  crown.position.y = 0.55 * scale;
  const root = new THREE.Mesh(UNIT_CONE, material);
  root.scale.set(0.55 * scale, 1.4 * scale, 0.55 * scale);
  root.rotation.x = Math.PI;
  root.position.y = -0.7 * scale;
  root.castShadow = true;
  group.add(crown, root);
  return group;
}

/** A credible sample crown silhouette (lathe-turned, faceted): root taper,
 * neck, bulb crown and occlusal dish. Illustrative sample, never a scan. */
function crownGeometry() {
  const profile: Array<[number, number]> = [
    [0.02, -2.3],
    [0.34, -2.05],
    [0.52, -1.3],
    [0.62, -0.4],
    [0.82, 0.15],
    [1.12, 0.7],
    [1.18, 1.15],
    [0.95, 1.5],
    [0.45, 1.62],
    [0.02, 1.58],
  ];
  const points = profile.map(([x, y]) => new THREE.Vector2(x, y));
  return new THREE.LatheGeometry(points, 14);
}
const CROWN_GEOMETRY = pooled(crownGeometry());
const PREFLIGHT_EDGES = pooled(new THREE.EdgesGeometry(new THREE.BoxGeometry(5.4, 5.4, 5.4)));

/** Spec-band micro-label: a small canvas texture carrying the SAME sample
 * token the scene badge shows (shade A2, FDI range). Locale-independent, so
 * it is cached at module level and disposed on unmount. */
let specTagTexture: THREE.CanvasTexture | null = null;
function specTag(): THREE.CanvasTexture {
  if (!specTagTexture) {
    const canvas = document.createElement('canvas');
    canvas.width = 640;
    canvas.height = 128;
    const g2d = canvas.getContext('2d');
    if (g2d) {
      g2d.fillStyle = '#12263c';
      g2d.fillRect(0, 0, 640, 128);
      g2d.fillStyle = '#5eead4';
      g2d.fillRect(0, 0, 14, 128);
      g2d.textBaseline = 'middle';
      g2d.fillStyle = '#eaf6f4';
      g2d.font = '700 58px ui-sans-serif, system-ui, sans-serif';
      g2d.fillText('A2', 48, 64);
      g2d.fillStyle = '#a8c2d4';
      g2d.font = '400 40px ui-sans-serif, system-ui, sans-serif';
      g2d.fillText('FDI 11–22', 204, 66);
      g2d.fillStyle = '#5eead4';
      g2d.fillRect(204, 102, 380, 6);
    }
    specTagTexture = new THREE.CanvasTexture(canvas);
    specTagTexture.colorSpace = THREE.SRGBColorSpace;
    specTagTexture.anisotropy = 8;
  }
  return specTagTexture;
}

/** Measure readout micro-label: a bare "?" — the span between the pins is a
 * real distance being measured, but the scene never invents a number (the
 * badge carries the unit honesty: unknown scale). Locale-independent, cached
 * at module level and disposed on unmount, same lifecycle as specTag. */
let measureTagTexture: THREE.CanvasTexture | null = null;
function measureTag(): THREE.CanvasTexture {
  if (!measureTagTexture) {
    const canvas = document.createElement('canvas');
    canvas.width = 256;
    canvas.height = 128;
    const g2d = canvas.getContext('2d');
    if (g2d) {
      g2d.fillStyle = '#12263c';
      g2d.fillRect(0, 0, 256, 128);
      g2d.textBaseline = 'middle';
      g2d.textAlign = 'center';
      g2d.fillStyle = '#5eead4';
      g2d.font = '700 84px ui-sans-serif, system-ui, sans-serif';
      g2d.fillText('?', 128, 62);
      g2d.fillRect(84, 112, 88, 5);
    }
    measureTagTexture = new THREE.CanvasTexture(canvas);
    measureTagTexture.colorSpace = THREE.SRGBColorSpace;
    measureTagTexture.anisotropy = 8;
  }
  return measureTagTexture;
}

/** Step 1: an open intake tray receiving a stack of case cards. */
function buildIntake(ctx: SceneCtx) {
  const g = new THREE.Group();
  const base = box(11, 0.6, 8, ctx.tray);
  base.position.y = -0.3;
  g.add(base);
  const wallGeoH = new THREE.BoxGeometry(11, 2.2, 0.4);
  const wallGeoV = new THREE.BoxGeometry(0.4, 2.2, 8);
  for (const [geo, x, z] of [
    [wallGeoH, 0, 3.8],
    [wallGeoH, 0, -3.8],
    [wallGeoV, 5.3, 0],
    [wallGeoV, -5.3, 0],
  ] as const) {
    const wall = new THREE.Mesh(geo, ctx.tray);
    wall.position.set(x, 1.1, z);
    wall.castShadow = true;
    wall.receiveShadow = true;
    g.add(wall);
  }
  // Three incoming case cards, fanned, with spine bands on the top file.
  for (let i = 0; i < 3; i++) {
    const card = box(6.4, 0.28, 4.4, i === 2 ? ctx.paper : ctx.porcelainSoft);
    card.position.set(-0.6 + i * 0.6, 1.6 + i * 0.55, 0.3 - i * 0.3);
    card.rotation.y = -0.16 + i * 0.14;
    g.add(card);
  }
  for (const dz of [-1.2, -0.4]) {
    const spine = box(6.5, 0.3, 0.5, ctx.slate);
    spine.position.set(0.6, 2.78, dz);
    spine.rotation.y = 0.12;
    g.add(spine);
  }
  // Fresh-arrival marker on the top card.
  const pip = ball(0.42, ctx.tealGlow);
  pip.position.set(2.4, 3.1, 0.4);
  g.add(pip);
  return g;
}

/** Step 2: prescription board — a spec sheet with tooth tokens and a pencil. */
function buildPrescription(ctx: SceneCtx) {
  const g = new THREE.Group();
  const board = box(9.5, 0.5, 7, ctx.tray);
  board.position.y = -0.25;
  g.add(board);
  const sheet = box(7.6, 0.16, 5.4, ctx.paper);
  sheet.position.y = 0.25;
  g.add(sheet);
  const clip = box(2.2, 0.5, 0.9, ctx.slate);
  clip.position.set(0, 0.6, -2.4);
  g.add(clip);
  // Three recorded tooth tokens, sized differently so they read as items.
  const tokenSpecs: Array<[number, number, THREE.Material]> = [
    [-2, 0.8, ctx.porcelain],
    [0, 0.98, ctx.teal],
    [2, 0.72, ctx.porcelain],
  ];
  for (const [x, scale, material] of tokenSpecs) {
    const tooth = toothMesh(material, scale);
    tooth.position.set(x, 0.6, 0.7);
    tooth.rotation.y = x * 0.1;
    g.add(tooth);
  }
  // Spec header band: document structure without fake micro-text. The tag on
  // its left end repeats the scene badge's sample token (A2 · FDI 11–22).
  const band = box(7.6, 0.34, 0.9, ctx.slate);
  band.position.set(0, 0.42, -1.7);
  g.add(band);
  const tagMaterial = new THREE.MeshBasicMaterial({ map: specTag(), depthWrite: false });
  const tag = new THREE.Mesh(new THREE.PlaneGeometry(2.3, 0.46), tagMaterial);
  tag.rotation.x = -0.55;
  tag.position.set(-2.7, 0.74, -1.72);
  tag.renderOrder = 2;
  g.add(tag);
  // Pencil resting across the sheet corner.
  const pencil = new THREE.Mesh(UNIT_CYLINDER, ctx.amber);
  pencil.scale.set(0.22, 6.4, 0.22);
  pencil.rotation.z = Math.PI / 2;
  pencil.rotation.y = 0.5;
  pencil.position.set(1.2, 0.6, 2.2);
  pencil.castShadow = true;
  g.add(pencil);
  return g;
}

/** Step 3: a faceted mesh asset under a validation scan ring with check pips. */
function buildPreflight(ctx: SceneCtx) {
  const g = new THREE.Group();
  // The asset under review reads as a mesh (faceted, flat-shaded), not a box.
  const asset = new THREE.Mesh(
    new THREE.IcosahedronGeometry(2.7, 1),
    std(0xd8dee6, 0.5, { flatShading: true }),
  );
  asset.position.y = 2.4;
  asset.rotation.y = 0.5;
  asset.castShadow = true;
  asset.receiveShadow = true;
  g.add(asset);
  const edges = new THREE.LineSegments(
    PREFLIGHT_EDGES,
    new THREE.LineBasicMaterial({ color: 0x5eead4, transparent: true, opacity: 0.65 }),
  );
  edges.position.y = 2.4;
  g.add(edges);
  const ring = new THREE.Mesh(new THREE.TorusGeometry(4.6, 0.12, 12, 64), ctx.tealGlow);
  ring.rotation.x = Math.PI / 2.35;
  ring.position.y = 2.4;
  ring.name = 'scan-ring';
  g.add(ring);
  // Two passing checks + one warning pip.
  const pips: Array<[number, THREE.Material]> = [
    [-2.6, ctx.tealGlow],
    [0, ctx.tealGlow],
    [2.6, ctx.amber],
  ];
  for (const [x, material] of pips) {
    const pip = ball(0.5, material);
    pip.position.set(x, 0.5, 3.4);
    g.add(pip);
  }
  return g;
}

/** Step 4: a file card feeding a wireframe mesh — ingestion, not an upload. */
function buildFile(ctx: SceneCtx) {
  const g = new THREE.Group();
  // File card with a folded corner, standing upright.
  const shape = new THREE.Shape();
  shape.moveTo(-2.4, -3);
  shape.lineTo(1.4, -3);
  shape.lineTo(2.4, -2);
  shape.lineTo(2.4, 3);
  shape.lineTo(-2.4, 3);
  shape.closePath();
  const card = new THREE.Mesh(
    new THREE.ExtrudeGeometry(shape, { depth: 0.35, bevelEnabled: false }),
    ctx.paper,
  );
  card.castShadow = true;
  card.receiveShadow = true;
  card.position.set(-5.2, 3.2, -0.2);
  card.rotation.y = 0.35;
  g.add(card);
  // Transfer arrow toward the mesh.
  const shaft = new THREE.Mesh(UNIT_CYLINDER, ctx.tealGlow);
  shaft.scale.set(0.22, 3.4, 0.22);
  shaft.rotation.z = Math.PI / 2;
  shaft.position.set(-0.9, 2.6, 0);
  const head = new THREE.Mesh(UNIT_CONE, ctx.tealGlow);
  head.scale.set(0.62, 1.3, 0.62);
  head.rotation.z = -Math.PI / 2;
  head.position.set(1.4, 2.6, 0);
  g.add(shaft, head);
  // The parsed sample: a faceted crown silhouette (flat-shaded so the
  // triangulation reads), staged on a viewer pad.
  const mesh = new THREE.Mesh(
    CROWN_GEOMETRY,
    new THREE.MeshStandardMaterial({ color: 0xe9dfc9, roughness: 0.5, metalness: 0.05, flatShading: true }),
  );
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  mesh.position.set(4.6, 2.6, 0);
  mesh.rotation.y = -0.4;
  g.add(mesh);
  const pad = box(6.4, 0.4, 6.4, ctx.tray);
  pad.position.set(4.6, -0.4, 0);
  g.add(pad);
  return g;
}

/** Step 5: three queue lanes; one case chip lifted into the assigned lane. */
function buildQueue(ctx: SceneCtx) {
  const g = new THREE.Group();
  for (let lane = 0; lane < 3; lane++) {
    const rail = box(12, 0.35, 1.9, ctx.tray);
    rail.position.set(0, 0, (lane - 1) * 2.6);
    g.add(rail);
    // End stops give each lane a finished, intentional boundary.
    for (const x of [-6.2, 6.2]) {
      const stop = box(0.4, 1.1, 1.9, ctx.slate);
      stop.position.set(x, 0.55, (lane - 1) * 2.6);
      g.add(stop);
    }
  }
  const chips: Array<[number, number, boolean]> = [
    [-3.6, -2.6, false],
    [-0.6, -2.6, false],
    [2.6, -2.6, false],
    [-2.2, 0, false],
    [0.8, 0, false],
    [3.4, 0, true],
    [-1, 2.6, false],
  ];
  for (const [x, z, hot] of chips) {
    const chip = box(2.2, 0.8, 1.4, hot ? ctx.teal : ctx.porcelainSoft);
    chip.position.set(x, hot ? 1.6 : 0.75, z);
    chip.rotation.y = hot ? -0.3 : 0;
    g.add(chip);
    if (hot) {
      // Assignment status rides on the chip itself.
      const dot = ball(0.26, ctx.tealGlow);
      dot.position.set(x - 0.7, 2.35, z + 0.4);
      g.add(dot);
    }
  }
  // Assignment path for the lifted chip.
  const path = new THREE.Mesh(new THREE.TorusGeometry(2.2, 0.09, 8, 40, Math.PI * 1.2), ctx.tealGlow);
  path.position.set(3.4, 1.1, 1.3);
  path.rotation.x = Math.PI / 2;
  path.rotation.z = 0.6;
  g.add(path);
  return g;
}

/** Step 6: chart context — a gum arc with one highlighted, labeled tooth. */
function buildChart(ctx: SceneCtx) {
  const g = new THREE.Group();
  const gum = new THREE.Mesh(
    new THREE.TorusGeometry(5.2, 1.15, 14, 48, Math.PI * 0.95),
    std(0xc9a6a0, 0.7),
  );
  gum.rotation.x = Math.PI / 2;
  gum.rotation.z = Math.PI * 0.025;
  gum.position.y = 0.4;
  gum.castShadow = true;
  gum.receiveShadow = true;
  g.add(gum);
  const count = 9;
  for (let i = 0; i < count; i++) {
    const t = i / (count - 1);
    const angle = Math.PI * (0.03 + t * 0.94);
    const x = Math.cos(angle) * 5.2;
    const z = Math.sin(angle) * 5.2;
    const hot = i === 4;
    // Molars read larger toward the arch ends, incisors smaller mid-arc.
    const scale = hot ? 1.02 : 0.82 + (0.22 * Math.abs(i - 4)) / 4;
    const tooth = toothMesh(hot ? ctx.teal : ctx.porcelain, scale);
    tooth.position.set(x, 1.1, z);
    tooth.rotation.y = -angle + Math.PI / 2;
    g.add(tooth);
    if (hot) {
      // Selection halo anchored under the tooth, not floating over it.
      const halo = new THREE.Mesh(new THREE.TorusGeometry(1.15, 0.09, 10, 40), ctx.tealGlow);
      halo.rotation.x = Math.PI / 2;
      halo.position.set(x, 0.15, z);
      g.add(halo);
    }
  }
  return g;
}

/** Step 7: measurement context — model row plus two pinned point markers
 * joined by a solid span bar, so the measurement reads as a distance and
 * not a hairline. The unit honesty lives in the scene badge (unknown scale). */
function buildMeasure(ctx: SceneCtx) {
  const g = new THREE.Group();
  // A broad strip behind the row keeps it reading as a model, not a fence.
  const strip = box(12.4, 0.8, 2.6, ctx.porcelainSoft);
  strip.position.set(0, 0.3, -0.4);
  g.add(strip);
  const count = 7;
  for (let i = 0; i < count; i++) {
    const t = i / (count - 1);
    const x = (t - 0.5) * 10.5;
    const tooth = toothMesh(ctx.porcelain, 0.92);
    tooth.position.set(x, 0.5, Math.sin(t * Math.PI) * 0.9);
    tooth.rotation.y = (t - 0.5) * 0.5;
    g.add(tooth);
  }
  const a = new THREE.Vector3(-2.6, 3.0, 0.55);
  const b = new THREE.Vector3(2.6, 3.0, 0.55);
  // Solid span bar between the markers (a 1px line would read as a scratch).
  const bar = new THREE.Mesh(UNIT_CYLINDER, ctx.tealGlow);
  bar.scale.set(0.06, a.distanceTo(b), 0.06);
  bar.position.copy(a).add(b).multiplyScalar(0.5);
  bar.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), b.clone().sub(a).normalize());
  g.add(bar);
  for (const point of [a, b]) {
    const marker = ball(0.38, ctx.tealGlow);
    marker.position.copy(point);
    g.add(marker);
    const stem = new THREE.Mesh(UNIT_CYLINDER, ctx.tealGlow);
    stem.scale.set(0.05, 0.9, 0.05);
    stem.position.set(point.x, point.y - 0.45, point.z);
    g.add(stem);
    // Base plate where the pin meets the specimen — anchored, not floating.
    const base = new THREE.Mesh(UNIT_CYLINDER, ctx.tealGlow);
    base.scale.set(0.3, 0.05, 0.3);
    base.position.set(point.x, point.y - 0.9, point.z);
    g.add(base);
  }
  // Readout plate between the pins: an unset "?" value. The scene shows a
  // distance being measured but never invents a number (the badge carries
  // the unit honesty: unknown scale).
  const plate = box(2.2, 0.4, 0.6, ctx.slate);
  plate.position.set(0, 2.3, 0.75);
  g.add(plate);
  const qMaterial = new THREE.MeshBasicMaterial({ map: measureTag(), depthWrite: false });
  const q = new THREE.Mesh(new THREE.PlaneGeometry(0.6, 0.3), qMaterial);
  q.position.set(0, 2.3, 1.08);
  q.renderOrder = 2;
  g.add(q);
  return g;
}

/** Step 8: outbound handoff — sealed case box with a checklist. */
function buildDeliver(ctx: SceneCtx) {
  const g = new THREE.Group();
  const parcel = box(6.4, 3.4, 4.6, ctx.porcelainSoft);
  parcel.position.y = 1.7;
  g.add(parcel);
  // Sealing wrap: slightly proud on every face so the package reads closed.
  const band = box(6.56, 3.5, 4.66, ctx.paper);
  band.position.y = 1.7;
  g.add(band);
  const lid = box(6.6, 0.5, 4.8, ctx.paper);
  lid.position.set(0.5, 4.1, -0.4);
  lid.rotation.z = 0.1;
  g.add(lid);
  const seal = ball(0.5, ctx.tealGlow);
  seal.position.set(0, 3.7, 2.35);
  g.add(seal);
  // Dispatch checklist leaning on the parcel.
  const board = box(3.2, 4.2, 0.3, ctx.tray);
  board.position.set(5.2, 2.1, 0.6);
  board.rotation.y = -0.45;
  g.add(board);
  const sheet = box(2.5, 3.4, 0.1, ctx.paper);
  sheet.position.set(5.05, 2.15, 0.85);
  sheet.rotation.y = -0.45;
  g.add(sheet);
  for (let i = 0; i < 3; i++) {
    const tick = box(1.6, 0.28, 0.12, i < 2 ? ctx.teal : ctx.slate);
    tick.position.set(4.6 - i * 0.12, 3 - i * 0.9, 1.35 - i * 0.12);
    tick.rotation.y = -0.45;
    g.add(tick);
  }
  return g;
}

// Per-step camera homes: each scene gets its own angle (low three-quarter for
// the tray, near-document for the prescription sheet, eye-level for the
// measurement span, …). All positions respect the orbit limits below.
const STEPS: Record<JourneyStepKey, StepDef> = {
  intake: { home: { pos: { x: -10, y: 6.5, z: 13 }, tgt: { x: 0, y: 1.2, z: 0 } }, build: buildIntake },
  prescription: { home: { pos: { x: 0, y: 15.5, z: 8 }, tgt: { x: 0, y: 0.5, z: 0 } }, build: buildPrescription },
  preflight: { home: { pos: { x: 11, y: 7.5, z: 13 }, tgt: { x: 0, y: 2.2, z: 0 } }, build: buildPreflight },
  file: { home: { pos: { x: -7, y: 6, z: 13 }, tgt: { x: 0.5, y: 2, z: 0 } }, build: buildFile },
  queue: { home: { pos: { x: 5, y: 10, z: 14 }, tgt: { x: 0, y: 0, z: 0 } }, build: buildQueue },
  chart: { home: { pos: { x: 7, y: 5.5, z: 13 }, tgt: { x: 0, y: 1, z: 0 } }, build: buildChart },
  measure: { home: { pos: { x: 0, y: 4.5, z: 13.5 }, tgt: { x: 0, y: 1.8, z: 0 } }, build: buildMeasure },
  deliver: { home: { pos: { x: 8, y: 5.5, z: 13 }, tgt: { x: 0.5, y: 1.8, z: 0 } }, build: buildDeliver },
};

// One tiny page-level stylesheet for the journey canvas chrome: badge/token
// reveal synced to the swap dip, and the drag-to-orbit cue. Injected once and
// never removed — the single-mount contract applies to the WebGL context, not
// to four static CSS rules the page keeps for its lifetime.
let journeyStylesInjected = false;
function ensureJourneyStyles() {
  if (journeyStylesInjected || typeof document === 'undefined') return;
  journeyStylesInjected = true;
  const style = document.createElement('style');
  style.textContent = [
    // Badge/token reveal: holds invisible while the dip masks the swap, then
    // fades in as the mask clears — the badge can never flash stale content.
    '.jb-token { animation: jb-token-in 300ms ease-out both; }',
    '@keyframes jb-token-in { 0% { opacity: 0; } 55% { opacity: 0; } 100% { opacity: 1; } }',
    // Drag-to-orbit cue: fades out after the first direct interaction.
    '.jb-hint { transition: opacity 360ms ease; }',
    '.jb-hint-gone { opacity: 0; }',
    // Reduced motion: badges swap instantly (the scene does too) and the
    // hint dismisses without a fade.
    '@media (prefers-reduced-motion: reduce) { .jb-token { animation: none; } .jb-hint { transition: none; } }',
  ].join('\n');
  document.head.appendChild(style);
}

interface Props {
  /** Index into JOURNEY_SCENE_KEYS; drives the whole scene. */
  step: number;
  /** Fill the parent height instead of fixed stage heights (expanded mode). */
  fill?: boolean;
  /** Optional scroll-linked progress through the journey section: 0 when the
   *  section first enters the viewport, 1 when it has fully scrolled through.
   *  When present, the camera visually drifts from the active step's home
   *  toward the NEXT step's home as the visitor scrolls — bounded to 45% of
   *  the inter-step distance, transform-only, never changing the active step,
   *  focus, or React state. Absent → classic behavior. Ignored under
   *  prefers-reduced-motion (fully static). */
  scrollProgress?: number;
}

export function StepScene({ step, fill = false, scrollProgress }: Props) {
  const { t } = useLang();
  const mountRef = useRef<HTMLDivElement>(null);
  const resetRef = useRef<(() => void) | null>(null);
  const hintRef = useRef<HTMLDivElement>(null);
  const [failed, setFailed] = useState(false);
  const [ready, setReady] = useState(false);

  const key = JOURNEY_SCENE_KEYS[Math.max(0, Math.min(JOURNEY_SCENE_KEYS.length - 1, step))];

  // stepRef is read inside the mount effect so scene swaps never rebuild the
  // renderer; the mount effect below only runs once.
  const stepRef = useRef(step);
  stepRef.current = step;
  // Latest scroll progress, mirrored into a ref so the render loop can read it
  // without effect re-runs or any React state per scroll tick. The drift below
  // is purely visual (camera pose only); it never touches step, focus or state.
  const scrollRef = useRef<number | undefined>(scrollProgress);
  scrollRef.current = scrollProgress;
  const mountedRef = useRef(false);

  useEffect(() => {
    const mount = mountRef.current;
    if (!mount || !webglAvailable()) {
      setFailed(true);
      return;
    }
    ensureJourneyStyles();
    let disposed = false;
    let renderer: THREE.WebGLRenderer | null = null;
    let canvasEl: HTMLCanvasElement | null = null;
    let observer: ResizeObserver | null = null;
    let visibility: IntersectionObserver | null = null;
    let controls: OrbitControls | null = null;
    let scene: THREE.Scene | null = null;
    let floor: THREE.Mesh | null = null;
    let dip: HTMLDivElement | null = null;
    let onVisibility: (() => void) | null = null;
    let onControlsStart: (() => void) | null = null;
    let onControlsEnd: (() => void) | null = null;
    let onControlsChange: (() => void) | null = null;
    let onHintDismiss: (() => void) | null = null;
    let onPointerEnter: (() => void) | null = null;
    let onPointerLeave: (() => void) | null = null;
    let frame = 0;
    let current: THREE.Group | null = null;
    let scanRing: THREE.Object3D | null = null;
    const disposables = new Set<{ dispose: () => void }>();

    // Scene-built materials that must survive step swaps (they live in ctx).
    const ctxMaterials = new WeakSet<THREE.Material>();
    const disposeGroup = (group: THREE.Group) => {
      group.traverse((o) => {
        const mesh = o as THREE.Mesh;
        if (mesh.isMesh) {
          if (!sharedGeo.has(mesh.geometry as THREE.BufferGeometry)) mesh.geometry.dispose();
          const material = mesh.material as THREE.Material | THREE.Material[];
          if (Array.isArray(material)) material.forEach((m) => {
            if (!ctxMaterials.has(m)) m.dispose();
          });
          else if (material && !ctxMaterials.has(material)) material.dispose();
        } else if ((o as THREE.Line).isLine) {
          const line = o as THREE.Line;
          if (!sharedGeo.has(line.geometry as THREE.BufferGeometry)) line.geometry.dispose();
          const material = line.material as THREE.Material;
          if (material && !ctxMaterials.has(material)) material.dispose();
        }
      });
    };

    const teardown = () => {
      if (disposed) return;
      disposed = true;
      if (frame) cancelAnimationFrame(frame);
      if (onControlsStart) controls?.removeEventListener('start', onControlsStart);
      if (onControlsEnd) controls?.removeEventListener('end', onControlsEnd);
      if (onControlsChange) controls?.removeEventListener('change', onControlsChange);
      if (canvasEl) {
        if (onHintDismiss) {
          canvasEl.removeEventListener('pointerdown', onHintDismiss);
          canvasEl.removeEventListener('wheel', onHintDismiss);
        }
        if (onPointerEnter) canvasEl.removeEventListener('pointerenter', onPointerEnter);
        if (onPointerLeave) canvasEl.removeEventListener('pointerleave', onPointerLeave);
      }
      controls?.dispose();
      observer?.disconnect();
      visibility?.disconnect();
      if (onVisibility) document.removeEventListener('visibilitychange', onVisibility);
      if (current) {
        scene?.remove(current);
        disposeGroup(current);
      }
      if (floor) {
        floor.geometry.dispose();
        (floor.material as THREE.Material).dispose();
      }
      for (const item of disposables) item.dispose();
      renderer?.dispose();
      if (renderer && mount.contains(renderer.domElement)) mount.removeChild(renderer.domElement);
      renderer = null;
      if (dip && mount.contains(dip)) mount.removeChild(dip);
      resetRef.current = null;
      if (measureTagTexture) {
        measureTagTexture.dispose();
        measureTagTexture = null;
      }
      if (specTagTexture) {
        specTagTexture.dispose();
        specTagTexture = null;
      }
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
      canvasEl = renderer.domElement;
      // Decorative preview layer: the step list/panel carries the meaning,
      // so the canvas stays out of the accessibility tree (badges remain).
      renderer.domElement.setAttribute('aria-hidden', 'true');
      mount.appendChild(renderer.domElement);

      // Scene-swap mask: a night-colored overlay that covers the content
      // swap (canvas AND the badge/token chrome) and fades out. Driven
      // imperatively — no React state churn.
      dip = document.createElement('div');
      dip.className = 'pointer-events-none absolute inset-0 z-20';
      dip.style.background = 'var(--m-night)';
      dip.style.opacity = '0';
      dip.setAttribute('aria-hidden', 'true');
      mount.appendChild(dip);
      let dipLevel = 0;

      const sc = new THREE.Scene();
      scene = sc;
      const camera = new THREE.PerspectiveCamera(36, 1, 0.5, 300);

      const sun = new THREE.DirectionalLight(0xffffff, 1.5);
      sun.position.set(10, 16, 12);
      sun.castShadow = true;
      sun.shadow.mapSize.set(1024, 1024);
      sun.shadow.camera.left = -16;
      sun.shadow.camera.right = 16;
      sun.shadow.camera.top = 16;
      sun.shadow.camera.bottom = -16;
      sc.add(sun);
      const rim = new THREE.DirectionalLight(0x7dd3fc, 0.55);
      rim.position.set(-12, 6, -10);
      sc.add(rim);
      const ambient = new THREE.AmbientLight(0xdbe4ee, 0.35);
      sc.add(ambient);

      floor = new THREE.Mesh(
        new THREE.PlaneGeometry(90, 90),
        new THREE.ShadowMaterial({ opacity: 0.22 }),
      );
      floor.geometry.rotateX(-Math.PI / 2);
      floor.position.y = -0.75;
      floor.receiveShadow = true;
      sc.add(floor);

      controls = new OrbitControls(camera, renderer.domElement);
      // Damping off under reduced motion: no inertia to decay without a loop.
      controls.enableDamping = !reduced;
      controls.dampingFactor = 0.07;
      controls.enablePan = false;
      controls.rotateSpeed = 0.7;
      controls.zoomSpeed = 0.85;
      controls.minDistance = 9;
      controls.maxDistance = 40;
      controls.minPolarAngle = Math.PI * 0.1;
      controls.maxPolarAngle = Math.PI * 0.55;
      // Grab affordance: the canvas mirrors the pointer interaction with the
      // conventional hand cursors (ignored by touch pointers).
      if (canvasEl) canvasEl.style.cursor = 'grab';

      // Scroll-linked drift state. `drift` is the eased fraction of the way
      // from the active step's home to the NEXT step's home (0 = at home);
      // `appliedDrift` is the fraction last written to the camera, so the
      // pose moves by deltas and can never snap. The drift freezes while the
      // visitor orbits, resumes smoothly afterwards, and is skipped entirely
      // during a swap tween and under prefers-reduced-motion.
      let drift = 0;
      let appliedDrift = 0;
      let driftCooldown = 0;
      let interacting = false;
      let hovered = false;
      const DRIFT_LAMBDA = 6.5;
      // Drift amplitude is capped well below the full inter-step distance so
      // the active scene never leaves its own composition while the panel is
      // being read.
      const DRIFT_AMP = 0.45;
      const DRIFT_EPS = 0.0008;
      onControlsStart = () => {
        interacting = true;
        if (canvasEl) canvasEl.style.cursor = 'grabbing';
      };
      onControlsEnd = () => {
        interacting = false;
        driftCooldown = 0.5;
        if (canvasEl) canvasEl.style.cursor = 'grab';
      };
      controls.addEventListener('start', onControlsStart);
      controls.addEventListener('end', onControlsEnd);
      // A hovering fine pointer freezes the drift too: reading the panel with
      // the cursor over the stage must never pull the camera. Touch has no
      // hover, so there the drift only pauses during an actual orbit.
      if (!coarsePointer && canvasEl) {
        onPointerEnter = () => {
          hovered = true;
        };
        onPointerLeave = () => {
          hovered = false;
          driftCooldown = Math.max(driftCooldown, 0.35);
        };
        canvasEl.addEventListener('pointerenter', onPointerEnter);
        canvasEl.addEventListener('pointerleave', onPointerLeave);
      }
      // First direct interaction dismisses the "drag to orbit" cue.
      onHintDismiss = () => {
        if (disposed) return;
        hintRef.current?.classList.add('jb-hint-gone');
      };
      canvasEl?.addEventListener('pointerdown', onHintDismiss);
      canvasEl?.addEventListener('wheel', onHintDismiss, { passive: true });

      // Entrance assemble: on first intersection the lights rise from black
      // and the camera settles from a slightly pulled-back pose into the
      // step's home angle. Cancelled by any real step change; never runs
      // under reduced motion (static first paint instead).
      let enteredOnce = false;
      let assemble: {
        fromPos: THREE.Vector3;
        toPos: THREE.Vector3;
        fromTgt: THREE.Vector3;
        toTgt: THREE.Vector3;
        t: number;
      } | null = null;
      const ASSEMBLE_MS = 950;
      const SUN_BASE = sun.intensity;
      const RIM_BASE = rim.intensity;
      const AMBIENT_BASE = ambient.intensity;

      const ctx: SceneCtx = {
        porcelain: std(0xf3ede1, 0.42),
        porcelainSoft: std(0xd8dee6, 0.55),
        teal: std(0x0ea5a4, 0.4, { emissive: new THREE.Color(0x0b3f3c), emissiveIntensity: 0.35 }),
        tealGlow: new THREE.MeshBasicMaterial({ color: 0x5eead4 }),
        paper: std(0xffffff, 0.65),
        tray: std(0x1d3a52, 0.6),
        amber: std(0xd9a441, 0.5),
        slate: std(0x8a94a3, 0.55),
      };
      for (const material of Object.values(ctx)) {
        disposables.add(material);
        ctxMaterials.add(material);
      }

      // Render budget: frames render only while something moves (orbit
      // inertia, the scan ring, a swap glide/dip, a resize). Idle scenes
      // cost nothing but the rAF check.
      let dirty = true;
      const TWEEN_MS = 520;
      let tween: {
        fromPos: THREE.Vector3;
        fromTgt: THREE.Vector3;
        toPos: THREE.Vector3;
        toTgt: THREE.Vector3;
        t: number;
      } | null = null;

      // `controls.update()` dispatches `change`, and under reduced motion that
      // event is wired straight back to `renderOnce` — without this guard a step
      // swap re-entered itself until the stack blew and the landing crashed.
      let rendering = false;
      const renderOnce = () => {
        if (disposed || !renderer || rendering) return;
        rendering = true;
        try {
          controls?.update();
          renderer.render(sc, camera);
        } finally {
          rendering = false;
        }
      };

      const applyStep = (index: number) => {
        const hadScene = current !== null;
        if (current) {
          sc.remove(current);
          disposeGroup(current);
        }
        const def = STEPS[JOURNEY_SCENE_KEYS[Math.max(0, Math.min(JOURNEY_SCENE_KEYS.length - 1, index))]];
        const toPos = new THREE.Vector3(def.home.pos.x, def.home.pos.y, def.home.pos.z);
        const toTgt = new THREE.Vector3(def.home.tgt.x, def.home.tgt.y, def.home.tgt.z);
        // A real step change re-anchors the entrance assemble and the scroll
        // drift to the new step, so no stale camera pose can leak across the
        // swap (the tween below carries the visible camera motion instead).
        if (assemble) {
          assemble = null;
          sun.intensity = SUN_BASE;
          rim.intensity = RIM_BASE;
          ambient.intensity = AMBIENT_BASE;
        }
        drift = 0;
        appliedDrift = 0;
        if (!reduced && hadScene) {
          // Mask the swap with the dip, then glide the camera to the new home.
          // Starting slightly above 1 gives a brief full hold so the mask
          // reads as deliberate, not as a blink.
          dipLevel = 1.15;
          if (dip) dip.style.opacity = '1';
          tween = {
            fromPos: camera.position.clone(),
            fromTgt: controls?.target.clone() ?? toTgt,
            toPos,
            toTgt,
            t: 0,
          };
        }
        current = def.build(ctx);
        sc.add(current);
        // Cache the preflight scan ring once per swap instead of walking the
        // scene graph every frame.
        scanRing = current.getObjectByName('scan-ring') ?? null;
        if (!tween) {
          camera.position.copy(toPos);
          controls?.target.copy(toTgt);
        }
        dirty = true;
        if (reduced) renderOnce();
      };

      resetRef.current = () => {
        if (disposed) return;
        applyStep(stepRef.current);
      };

      applyStep(stepRef.current);
      if (!disposed) setReady(true);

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
            if (reduced) renderOnce();
          }
          if (next && !enteredOnce) {
            // First light: lights rise from black and the camera settles into
            // the step's home angle (static under reduced motion).
            enteredOnce = true;
            if (!reduced) {
              const def =
                STEPS[JOURNEY_SCENE_KEYS[Math.max(0, Math.min(JOURNEY_SCENE_KEYS.length - 1, stepRef.current))]];
              const homePos = new THREE.Vector3(def.home.pos.x, def.home.pos.y, def.home.pos.z);
              const homeTgt = new THREE.Vector3(def.home.tgt.x, def.home.tgt.y, def.home.tgt.z);
              assemble = {
                fromPos: homePos.clone().multiplyScalar(1.22).add(new THREE.Vector3(0, 2.2, 0)),
                toPos: homePos,
                fromTgt: homeTgt,
                toTgt: homeTgt,
                t: 0,
              };
              sun.intensity = 0;
              rim.intensity = 0;
              ambient.intensity = 0.06;
              if (dip) {
                dip.style.opacity = '1';
                dipLevel = 1.15;
              }
              dirty = true;
            }
          }
          visible = next;
        },
        { threshold: 0.05 },
      );
      visibility.observe(mount);
      // A hidden tab can strand a stale frame (or a restored GL context):
      // force one redraw whenever the page becomes visible again.
      onVisibility = () => {
        if (!document.hidden) {
          dirty = true;
          if (reduced) renderOnce();
        }
      };
      document.addEventListener('visibilitychange', onVisibility);

      if (reduced) {
        // Reduced motion: static scenes render on demand only.
        onControlsChange = () => {
          if (!disposed) renderOnce();
        };
        controls.addEventListener('change', onControlsChange);
      } else {
        const clock = new THREE.Clock();
        // Scratch vectors for the drift pose deltas (no per-frame allocation).
        const posDelta = new THREE.Vector3();
        const tgtDelta = new THREE.Vector3();
        const loop = () => {
          if (disposed) return;
          frame = requestAnimationFrame(loop);
          if (!visible || document.hidden || !renderer) return;
          const dt = Math.min(clock.getDelta(), 0.05);
          if (assemble) {
            // Entrance: lights rise and the camera settles into the home
            // angle (cubic-out, ~950ms; transform + intensity only).
            assemble.t += dt;
            const k = Math.min(1, assemble.t / ASSEMBLE_MS);
            const ease = 1 - Math.pow(1 - k, 3);
            camera.position.lerpVectors(assemble.fromPos, assemble.toPos, ease);
            controls?.target.lerpVectors(assemble.fromTgt, assemble.toTgt, ease);
            sun.intensity = SUN_BASE * ease;
            rim.intensity = RIM_BASE * ease;
            ambient.intensity = AMBIENT_BASE * ease;
            dirty = true;
            if (k >= 1) {
              camera.position.copy(assemble.toPos);
              controls?.target.copy(assemble.toTgt);
              sun.intensity = SUN_BASE;
              rim.intensity = RIM_BASE;
              ambient.intensity = AMBIENT_BASE;
              assemble = null;
            }
          }
          if (tween) {
            tween.t += dt;
            const k = Math.min(1, tween.t / TWEEN_MS);
            const ease = 1 - Math.pow(1 - k, 3);
            camera.position.lerpVectors(tween.fromPos, tween.toPos, ease);
            controls?.target.lerpVectors(tween.fromTgt, tween.toTgt, ease);
            dirty = true;
            if (k >= 1) {
              camera.position.copy(tween.toPos);
              controls?.target.copy(tween.toTgt);
              tween = null;
            }
          }
          if (dipLevel > 0) {
            dipLevel = Math.max(0, dipLevel - dt * 2.2);
            if (dip) dip.style.opacity = String(Math.min(1, dipLevel));
            dirty = true;
          }
          // Only the preflight scan ring animates; every other scene is a
          // composed still that the visitor orbits themselves.
          if (scanRing) {
            scanRing.rotation.z += dt * 0.9;
            dirty = true;
          }
          if (controls?.update()) dirty = true;
          // Scroll-linked drift (visual only): ease the camera from the active
          // step's home toward the NEXT home as the journey scrolls. Poses are
          // applied as deltas from the last applied drift, so resuming after an
          // orbit (or a swap) can never snap the camera. Frozen while the
          // visitor hovers or orbits, and shortly after release, so
          // OrbitControls inertia always plays out untouched.
          driftCooldown = Math.max(0, driftCooldown - dt);
          const raw = scrollRef.current;
          const driftFree =
            typeof raw === 'number' &&
            Number.isFinite(raw) &&
            driftCooldown <= 0 &&
            !interacting &&
            !hovered &&
            !tween &&
            !assemble;
          if (driftFree) {
            const visual = Math.max(0, Math.min(1, raw)) * (JOURNEY_SCENE_KEYS.length - 1);
            const target = Math.max(0, Math.min(1, visual - stepRef.current)) * DRIFT_AMP;
            drift += (target - drift) * (1 - Math.exp(-dt * DRIFT_LAMBDA));
            if (Math.abs(target - drift) > DRIFT_EPS) dirty = true;
            if (Math.abs(drift - appliedDrift) > DRIFT_EPS) {
              const stepIndex = Math.max(
                0,
                Math.min(JOURNEY_SCENE_KEYS.length - 1, Math.round(stepRef.current)),
              );
              const nextIndex = Math.min(JOURNEY_SCENE_KEYS.length - 1, stepIndex + 1);
              const homeA = STEPS[JOURNEY_SCENE_KEYS[stepIndex]].home;
              const homeB = STEPS[JOURNEY_SCENE_KEYS[nextIndex]].home;
              const delta = drift - appliedDrift;
              posDelta
                .set(homeB.pos.x - homeA.pos.x, homeB.pos.y - homeA.pos.y, homeB.pos.z - homeA.pos.z)
                .multiplyScalar(delta);
              tgtDelta
                .set(homeB.tgt.x - homeA.tgt.x, homeB.tgt.y - homeA.tgt.y, homeB.tgt.z - homeA.tgt.z)
                .multiplyScalar(delta);
              camera.position.add(posDelta);
              controls?.target.add(tgtDelta);
              appliedDrift = drift;
              dirty = true;
            }
          }
          if (dirty && renderer) {
            renderer.render(sc, camera);
            dirty = false;
          }
        };
        loop();
      }

      return teardown;
    } catch {
      if (!disposed) {
        teardown();
        setFailed(true);
      }
      return undefined;
    }
    // step is read via stepRef so scene swaps never rebuild the renderer.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // Step changes swap the composed scene inside the SAME renderer/context.
  // The mount effect already applied the initial step, so skip the first run.
  useEffect(() => {
    if (!mountedRef.current) {
      mountedRef.current = true;
      return;
    }
    resetRef.current?.();
  }, [step]);

  if (failed) {
    return (
      <div className={fill ? 'h-full min-h-[300px]' : 'h-64 sm:h-[340px]'} data-scene={`${key}-fallback`}>
        <ViewerFallback dark title={t.viewportLabel} reason={t.viewerCrashed} body={t.viewerKeepsWorking} />
      </div>
    );
  }

  return (
    <div className={fill ? 'flex h-full min-h-0 flex-col' : undefined}>
      <div
        ref={mountRef}
        data-scene={key}
        className={`relative min-w-0 overflow-hidden rounded-[var(--m-radius)] border border-[var(--m-night-line)] bg-[var(--m-night)] ${fill ? 'min-h-[280px] flex-1' : 'h-64 sm:h-[340px]'}`}
      >
        {!ready ? (
          <div className="absolute inset-0 flex items-center justify-center">
            <Loading size="lg" />
          </div>
        ) : null}
        <span
          className="tnum pointer-events-none absolute start-2 top-2 z-10 max-w-[45%] truncate rounded-full border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)] px-2.5 py-1 text-[0.65rem] font-bold text-white"
        >
          {t.demoBadge}
        </span>
        <SceneToken key={key} stepKey={key} />
        {ready ? (
          <div
            ref={hintRef}
            aria-hidden
            className="jb-hint pointer-events-none absolute inset-x-0 bottom-2 z-10 flex justify-center"
          >
            <span className="flex items-center gap-1.5 rounded-full border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.72)] px-2.5 py-1 text-[var(--m-cyan)]">
              <svg aria-hidden viewBox="0 0 24 24" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
                <path d="M21 12a9 9 0 1 1-2.62-6.38" />
                <path d="M21 3v6h-6" />
              </svg>
              <svg aria-hidden viewBox="0 0 24 24" className="h-3 w-3" fill="none" stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
                <path d="m7 15 5 5 5-5" />
                <path d="m7 9 5-5 5 5" />
              </svg>
            </span>
          </div>
        ) : null}
      </div>
      <div className={`mt-3 flex flex-wrap items-center gap-1.5 ${fill ? 'shrink-0' : ''}`}>
        <button
          type="button"
          onClick={() => resetRef.current?.()}
          className="inline-flex min-h-[44px] items-center rounded-full border border-[var(--m-line)] bg-white px-4 text-xs font-bold transition-colors hover:border-[var(--m-teal)]"
        >
          {t.fit}
        </button>
      </div>
    </div>
  );
}

/** One honest sample token per scene: format names, FDI numbers, unit honesty. */
function SceneToken({ stepKey }: { stepKey: JourneyStepKey }) {
  const { t } = useLang();
  const cls =
    'jb-token tnum pointer-events-none absolute end-2 top-2 z-10 max-w-[45%] truncate rounded-full border border-[var(--m-night-line)] bg-[rgb(8_18_38/0.82)] px-2.5 py-1 text-[0.65rem] font-bold text-white';
  switch (stepKey) {
    case 'intake':
      return <span className={cls}>{t.demoCase}</span>;
    case 'prescription':
      return <span className={cls} dir="ltr">A2 · FDI 11–22</span>;
    case 'preflight':
      return <span className={cls}>{t.preflight}</span>;
    case 'file':
      return <span className={cls} dir="ltr">STL · OBJ · PLY</span>;
    case 'queue':
      return <span className={cls}>{t.assignedToMe}</span>;
    case 'chart':
      return <span className={cls}>11 · {t.kindIncisor}</span>;
    case 'measure':
      return <span className={cls}>{t.scaleUnknown}</span>;
    case 'deliver':
      // The whole delivery stage is PARTIAL, so the scene token mirrors the
      // step badge instead of claiming overall completion.
      return <span className={cls}>{t.partialBadge}</span>;
  }
}
