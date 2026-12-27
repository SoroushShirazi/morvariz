// Crown / abutment still life — seated molar crown on a titanium abutment
// plus one loose crown and a blank shade-tab prop.
// ILLUSTRATIVE / CONCEPTUAL. No markings, measurements or claims in-scene.

import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { buildTooth, buildPlinth, buildAbutment } from './arch-geometry.mjs';
import { makeRenderer, makeStudioScene, addStudioLights, addGround, finishReady } from './studio.mjs';

const params = new URLSearchParams(location.search);
const bg = params.get('bg') || 'paper'; // paper | dark | alpha
const view = params.get('view') || 'hero'; // hero | front
const alpha = bg === 'alpha';
document.body.dataset.bg = bg;
document.documentElement.dataset.bg = bg;

const canvas = document.querySelector('#scene');
const renderer = makeRenderer(canvas, { alpha, exposure: bg === 'dark' ? 1.12 : 1.02 });
const scene = makeStudioScene(renderer, { bg, alpha });
addStudioLights(scene, { dark: bg === 'dark' });
addGround(scene, { bg, alpha, y: -0.32 });

const camera = new THREE.PerspectiveCamera(34, 1080 / 1350, 0.1, 120);
if (view === 'front') {
  camera.position.set(0.5, 2.4, 11.5);
  camera.lookAt(0, 0.9, 0);
} else {
  camera.position.set(5.5, 5.7, 8.0);
  camera.lookAt(0, 0.8, 0);
}

// ---- materials -------------------------------------------------------------
const ceramicMat = new THREE.MeshPhysicalMaterial({
  color: 0xEEDFC2, roughness: 0.28, clearcoat: 0.9, clearcoatRoughness: 0.22,
  sheen: 0.3, sheenColor: new THREE.Color(0xFFF4E0), envMapIntensity: 0.55,
});
const ceramicMat2 = ceramicMat.clone();
ceramicMat2.color = new THREE.Color(0xEAD9B8);
const titaniumMat = new THREE.MeshStandardMaterial({ color: 0xC7CCD1, metalness: 0.95, roughness: 0.36, envMapIntensity: 1.0 });
const darkSteelMat = new THREE.MeshStandardMaterial({ color: 0x6E747B, metalness: 0.9, roughness: 0.5, envMapIntensity: 0.8 });
const plinthMat = new THREE.MeshStandardMaterial({ color: 0x161A1E, roughness: 0.82, envMapIntensity: 0.3 });
const tabMat = new THREE.MeshStandardMaterial({ color: 0xEFE3CB, roughness: 0.5, envMapIntensity: 0.4 });

// ---- still life ------------------------------------------------------------
const still = new THREE.Group();
scene.add(still);

const plinth = buildPlinth(3.0, plinthMat);
still.add(plinth);

// Abutment with seated molar crown (hero piece, left of centre).
// Crown margin sits low over the abutment flare, as a seated restoration would.
const abutment = buildAbutment({ titanium: titaniumMat, darkSteel: darkSteelMat });
abutment.position.set(-0.95, 0, 0.1);
still.add(abutment);

const seatedCrown = buildTooth(
  { wMD: 1.55, wLL: 1.45, h: 1.18, kind: 'molar1', mesialSign: -1 },
  ceramicMat,
);
seatedCrown.position.set(-0.95, 0.52, 0.1);
seatedCrown.rotation.y = 0.45;
still.add(seatedCrown);

// Loose crown on its side, occlusal table tipped up toward the camera.
const looseCrown = buildTooth(
  { wMD: 1.32, wLL: 1.22, h: 1.05, kind: 'premolar1', mesialSign: -1 },
  ceramicMat2,
);
{
  const yAxis = new THREE.Vector3(0.25, 0.62, 0.72).normalize(); // crown axis: tip up toward camera
  const xAxis = new THREE.Vector3().crossVectors(yAxis, new THREE.Vector3(1, 0, 0)).normalize();
  const zAxis = new THREE.Vector3().crossVectors(xAxis, yAxis).normalize();
  looseCrown.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(xAxis, yAxis, zAxis));
  looseCrown.rotateY(0.5); // roll so the cusp groove runs diagonally
}
looseCrown.position.set(1.35, 0.36, 0.9);
still.add(looseCrown);

// Blank shade-tab prop lying flat on the plinth, front-left (no text/markings).
const tab = new THREE.Mesh(new RoundedBoxGeometry(0.8, 0.09, 1.3, 4, 0.04), tabMat);
tab.position.set(-1.85, 0.055, 0.55);
tab.rotation.y = -0.2;
tab.castShadow = true;
tab.receiveShadow = true;
still.add(tab);

finishReady(renderer, scene, camera);
