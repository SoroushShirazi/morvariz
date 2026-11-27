// Shared browser-side geometry parsing for manufacturing previews.
// Uses the same Three.js loaders as Studio; the caller owns and disposes the
// returned BufferGeometry. Only self-contained, already-authorized buffers are
// accepted — this module never fetches or uploads anything.

import * as THREE from 'three';
import { STLLoader } from 'three/examples/jsm/loaders/STLLoader.js';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { PLYLoader } from 'three/examples/jsm/loaders/PLYLoader.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { ThreeMFLoader } from 'three/examples/jsm/loaders/3MFLoader.js';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { formatOf } from './formats';

const ERR_NO_MESH_OBJ = 'no-mesh-in-obj';
const ERR_NO_MESH_GLB = 'no-mesh-in-glb';
const ERR_UNSUPPORTED = 'unsupported-model-format';

export async function parseModelBuffer(name: string, buffer: ArrayBuffer): Promise<THREE.BufferGeometry> {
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
    if (parts.length === 0) throw new Error(ERR_NO_MESH_OBJ);
    return mergeGeometries(parts, false) ?? parts[0];
  }
  if (ext === 'glb' || ext === 'gltf') {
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
    if (parts.length === 0) throw new Error(ERR_NO_MESH_GLB);
    return mergeGeometries(parts, false) ?? parts[0];
  }
  if (ext === 'ply') {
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
  }
  if (ext === '3mf') {
    // 3MFLoader yields a scene group like OBJ/GLB: bake world transforms,
    // de-index, merge — one shared code path, no special cases downstream.
    // An archive that yields no viewable triangle is a corrupt/empty model,
    // not a successful import (mirrors the OBJ/GLB no-mesh errors).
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
    if (!merged || triCount === 0) throw new Error(ERR_NO_MESH_OBJ);
    return merged;
  }
  throw new Error(ERR_UNSUPPORTED);
}
