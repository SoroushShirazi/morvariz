// Dental arch specimen — procedural upper-arch form with 14 individual crowns.
// ILLUSTRATIVE / CONCEPTUAL. Teeth-up bench presentation (as on a study model),
// stylised proportions, NOT to scale, no clinical claims.

import * as THREE from 'three';
import {
  buildTooth, buildGumRidge, buildPlasterBase, buildPlinth, archPoint, mulberry32,
} from './arch-geometry.mjs';
import { makeRenderer, makeStudioScene, addStudioLights, addGround, finishReady } from './studio.mjs';

const params = new URLSearchParams(location.search);
const bg = params.get('bg') || 'paper'; // paper | dark | alpha
const view = params.get('view') || 'hero'; // hero | front
const alpha = bg === 'alpha';
document.body.dataset.bg = bg;
document.documentElement.dataset.bg = bg;

const canvas = document.querySelector('#scene');
const renderer = makeRenderer(canvas, { alpha, exposure: bg === 'dark' ? 1.12 : 1.0 });
const scene = makeStudioScene(renderer, { bg, alpha });
addStudioLights(scene, { dark: bg === 'dark' });
addGround(scene, { bg, alpha, y: -0.35 });

const camera = new THREE.PerspectiveCamera(34, 1080 / 1350, 0.1, 120);
if (view === 'front') {
  camera.position.set(0, 4.2, 16.5);
  camera.lookAt(0, 0.9, 0.3);
} else {
  camera.position.set(8.5, 12.3, 11.3);
  camera.lookAt(0, 0.5, 0.4);
}

// ---- materials -------------------------------------------------------------
const enamelMat = (jitter) => new THREE.MeshPhysicalMaterial({
  color: new THREE.Color(0xF1E7CF).offsetHSL(0, jitter * 0.02, jitter * 0.018),
  roughness: 0.38,
  clearcoat: 0.5,
  clearcoatRoughness: 0.45,
  sheen: 0.25,
  sheenColor: new THREE.Color(0xFFF1D8),
  envMapIntensity: 0.55,
});
const gumMat = new THREE.MeshPhysicalMaterial({
  color: 0xB26B5C, roughness: 0.58, clearcoat: 0.15, clearcoatRoughness: 0.65,
  sheen: 0.3, sheenColor: new THREE.Color(0xE0A08E), envMapIntensity: 0.3,
});
const plasterMat = new THREE.MeshStandardMaterial({ color: 0xE7DCC4, roughness: 0.95, envMapIntensity: 0.25 });
const plinthMat = new THREE.MeshStandardMaterial({ color: 0x161A1E, roughness: 0.82, envMapIntensity: 0.3 });

// ---- specimen --------------------------------------------------------------
const specimen = new THREE.Group();
scene.add(specimen);

const RX = 2.9;
const RZ = 3.9;
const PHI_MAX = THREE.MathUtils.degToRad(108);
const GUM_BASE_Y = 0.24;
const GUM_TOP_Y = GUM_BASE_Y + 0.57;
const NECK_Y = 0.55;
const TOOTH_OUT = 0.10; // teeth sit slightly labial on the ridge crest

const plinth = buildPlinth(5.7, plinthMat);
plinth.scale.set(0.76, 1, 0.90); // ellipse footprint hugs the plaster base
plinth.position.z = 0.55;
specimen.add(plinth);

specimen.add(buildPlasterBase({
  rx: RX, rz: RZ, phiMax: PHI_MAX, outer: 1.04,
  thickness: 0.24, y: 0.0, material: plasterMat,
}));

specimen.add(buildGumRidge({ rx: RX, rz: RZ, baseY: GUM_BASE_Y, phiMax: PHI_MAX, material: gumMat }));

// Teeth: authored positions (degrees from midline) and relative proportions.
// Wisdom teeth omitted for a cleaner editorial specimen — noted in 3d-notes.md.
const TOOTH_PLAN = [
  { kind: 'central',   phi: 10, wMD: 1.02, wLL: 0.47, h: 1.20, flare: 0.05 },
  { kind: 'lateral',   phi: 27, wMD: 0.80, wLL: 0.44, h: 1.04, flare: 0.08 },
  { kind: 'canine',    phi: 42, wMD: 0.84, wLL: 0.58, h: 1.32, flare: 0.13 },
  { kind: 'premolar1', phi: 54, wMD: 0.76, wLL: 0.66, h: 1.04, flare: 0.07 },
  { kind: 'premolar2', phi: 65, wMD: 0.73, wLL: 0.62, h: 0.98, flare: 0.05 },
  { kind: 'molar1',    phi: 78.5, wMD: 1.08, wLL: 1.00, h: 0.94, flare: 0.03 },
  { kind: 'molar2',    phi: 96, wMD: 0.96, wLL: 0.92, h: 0.88, flare: 0.02 },
];

const rand = mulberry32(20261227);
const papillaSpots = [];
for (const sideSign of [1, -1]) {
  TOOTH_PLAN.forEach((plan, idx) => {
    const phi = sideSign * THREE.MathUtils.degToRad(plan.phi);
    const { p, n, t } = archPoint(RX, RZ, phi);
    const distal = t.clone().multiplyScalar(sideSign); // mesial -> distal direction
    const upDesired = new THREE.Vector3(0, 1, 0)
      .addScaledVector(n, plan.flare)
      .addScaledVector(distal, -0.035) // slight distal tip
      .normalize();
    const zAxis = new THREE.Vector3().crossVectors(distal, upDesired).normalize();
    const xAxis = new THREE.Vector3().crossVectors(upDesired, zAxis).normalize();
    const yAxis = new THREE.Vector3().crossVectors(zAxis, xAxis).normalize();

    const tooth = buildTooth(
      { wMD: plan.wMD, wLL: plan.wLL, h: plan.h, kind: plan.kind, mesialSign: -1 },
      enamelMat(rand() - 0.5),
    );
    const basis = new THREE.Matrix4().makeBasis(xAxis, yAxis, zAxis);
    tooth.quaternion.setFromRotationMatrix(basis);
    // Tiny authored irregularities keep the row from looking stamped-out.
    tooth.rotateX((rand() - 0.5) * 0.02);
    tooth.rotateZ((rand() - 0.5) * 0.02);
    const neckY = NECK_Y + (rand() - 0.5) * 0.035;
    tooth.position.set(p.x + n.x * TOOTH_OUT, neckY, p.z + n.z * TOOTH_OUT);
    specimen.add(tooth);

    if (idx < TOOTH_PLAN.length - 1) {
      papillaSpots.push((plan.phi + TOOTH_PLAN[idx + 1].phi) / 2 * sideSign);
    }
  });
}
papillaSpots.push(0); // between the centrals

// Interdental papillae: small gum mounds peeking between crowns.
const papillaGeo = new THREE.SphereGeometry(1, 18, 12);
for (const deg of papillaSpots) {
  const { p, n } = archPoint(RX, RZ, THREE.MathUtils.degToRad(deg));
  const papilla = new THREE.Mesh(papillaGeo, gumMat);
  papilla.scale.set(0.15, 0.10, 0.18);
  papilla.position.set(p.x + n.x * TOOTH_OUT, GUM_TOP_Y - 0.04, p.z + n.z * TOOTH_OUT);
  papilla.castShadow = true;
  papilla.receiveShadow = true;
  specimen.add(papilla);
}

// Arch stays front-on; the hero camera azimuth provides the diagonal.

finishReady(renderer, scene, camera);
