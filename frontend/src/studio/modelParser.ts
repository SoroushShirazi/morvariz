// MP13: shared in-browser mesh parsing for the design workspace.
// Mirrors the Studio loader semantics (geometry only; materials ignored; glTF
// external buffers are rejected by the loader). The caller owns disposal.
import * as THREE from 'three';
import { STLLoader } from 'three/examples/jsm/loaders/STLLoader.js';
import { OBJLoader } from 'three/examples/jsm/loaders/OBJLoader.js';
import { PLYLoader } from 'three/examples/jsm/loaders/PLYLoader.js';
import { GLTFLoader } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { ThreeMFLoader } from 'three/examples/jsm/loaders/3MFLoader.js';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { formatOf } from './formats';

export async function parseModelGeometry(name: string, buffer: ArrayBuffer): Promise<THREE.BufferGeometry> {
  const ext = formatOf(name)?.extension ?? name.split('.').pop()?.toLowerCase() ?? '';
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
    if (parts.length === 0) throw new Error('no-mesh');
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
    if (parts.length === 0) throw new Error('no-mesh');
    return mergeGeometries(parts, false) ?? parts[0];
  }
  if (ext === 'ply') {
    const parsed = new PLYLoader().parse(buffer);
    const color = parsed.getAttribute('color');
    if (color) {
      let peak = 0;
      const array = color.array as ArrayLike<number>;
      for (let i = 0; i < array.length; i++) peak = Math.max(peak, Math.abs(array[i]));
      // Same invariant as Studio/parseModelBuffer: normalize only when the data
      // proves it is not already unit-scale (raw 0-255 uchar from some exporters).
      if (peak > 1) {
        const normalized = new Float32Array(array.length);
        for (let i = 0; i < array.length; i++) normalized[i] = array[i] / 255;
        parsed.setAttribute('color', new THREE.BufferAttribute(normalized, 3));
      }
    }
    return parsed;
  }
  if (ext === '3mf') {
    // Mirrors parseModelBuffer/Studio: bake world transforms, de-index, merge.
    // An archive that yields no viewable triangle is a corrupt/empty model,
    // not a successful import.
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
    if (!merged || triCount === 0) throw new Error('no-mesh');
    return merged;
  }
  throw new Error('unsupported');
}
