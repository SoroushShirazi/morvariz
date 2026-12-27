// Shared studio setup for the Agent 07 specimens: renderer (sRGB), environment,
// three-point lighting, ground/shadow handling for paper / dark / alpha variants.

import * as THREE from 'three';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';

export const PAPER_HEX = 0xEFE5D4; // matches Case Room "bone" paper
export const DARK_HEX = 0x07121E;  // matches Case Room "dark" midnight desk

export function makeRenderer(canvas, { alpha, exposure }) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha });
  renderer.setPixelRatio(1); // exact 1080x1350 screenshot size
  renderer.setSize(window.innerWidth, window.innerHeight, false);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = exposure;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  if (alpha) renderer.setClearColor(0x000000, 0);
  return renderer;
}

export function makeStudioScene(renderer, { bg, alpha }) {
  const scene = new THREE.Scene();
  if (!alpha) {
    const color = bg === 'dark' ? DARK_HEX : PAPER_HEX;
    scene.background = new THREE.Color(color);
    scene.fog = new THREE.Fog(color, 26, 55);
  }
  const pmrem = new THREE.PMREMGenerator(renderer);
  // RoomEnvironment gives product reflections without any downloaded HDR.
  const envScene = new RoomEnvironment();
  const envTex = pmrem.fromScene(envScene, 0.04).texture;
  scene.environment = envTex;
  scene.environmentIntensity = 0.38;
  pmrem.dispose();
  return scene;
}

export function addStudioLights(scene, { dark }) {
  scene.add(new THREE.HemisphereLight(0xfff4e0, 0x35302a, dark ? 0.3 : 0.38));

  const key = new THREE.DirectionalLight(0xffe7c4, dark ? 3.4 : 3.2);
  key.position.set(6, 9, 5);
  key.castShadow = true;
  key.shadow.mapSize.set(2048, 2048);
  key.shadow.camera.left = -8; key.shadow.camera.right = 8;
  key.shadow.camera.top = 8; key.shadow.camera.bottom = -8;
  key.shadow.camera.near = 1; key.shadow.camera.far = 30;
  key.shadow.bias = -0.0002;
  key.shadow.normalBias = 0.03;
  key.shadow.radius = 4;
  scene.add(key);

  const rim = new THREE.DirectionalLight(0xbfd6ff, dark ? 2.2 : 1.5);
  rim.position.set(-7, 4.5, -6);
  scene.add(rim);

  const fill = new THREE.DirectionalLight(0xffffff, 0.55);
  fill.position.set(-5, 2.5, 7);
  scene.add(fill);
  return { key, rim, fill };
}

/** Seamless studio floor: opaque same-colour plane, or shadow-only catcher for alpha. */
export function addGround(scene, { bg, alpha, y }) {
  if (alpha) {
    const catcher = new THREE.Mesh(
      new THREE.PlaneGeometry(60, 60),
      new THREE.ShadowMaterial({ opacity: 0.20 }),
    );
    catcher.rotation.x = -Math.PI / 2;
    catcher.position.y = y;
    catcher.receiveShadow = true;
    scene.add(catcher);
    return;
  }
  const color = bg === 'dark' ? DARK_HEX : PAPER_HEX;
  const ground = new THREE.Mesh(
    new THREE.CircleGeometry(45, 48),
    new THREE.MeshStandardMaterial({ color, roughness: 1, metalness: 0 }),
  );
  ground.rotation.x = -Math.PI / 2;
  ground.position.y = y;
  ground.receiveShadow = true;
  scene.add(ground);
}

export function finishReady(renderer, scene, camera) {
  let ready = false;
  renderer.setAnimationLoop(() => {
    renderer.render(scene, camera);
    if (!ready) {
      ready = true;
      window.__threeReady = true;
    }
  });
}
