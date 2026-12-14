// Real anatomical sample dentition (BodyParts3D, CC-BY-SA-2.1-jp, DBCLS).
// 28 scan-derived tooth shells (FDI 11-17 / 21-27 / 31-37 / 41-47, no third
// molars), roots included. The source contains no gingiva, so none is
// generated: teeth render exactly as published, on a shadow-catcher floor.
// Triangles are byte-identical to the published file, reordered by tooth;
// the shell -> FDI mapping is a documented positional derivation for this
// illustrative sample (see docs/3d-assets/asset-manifest.md) — never patient
// data and never a clinical segmentation.
// Units are millimetres as published; the whole-body coordinate offset is
// removed (recentering only, no scaling, no deformation).

import * as THREE from 'three';
import { STLLoader } from 'three/examples/jsm/loaders/STLLoader.js';

export type ToothKind = 'incisor' | 'canine' | 'premolar' | 'molar';
export type Jaw = 'upper' | 'lower';

export interface RealTooth {
  mesh: THREE.Mesh;
  fdi: string;
  jaw: Jaw;
  kind: ToothKind;
  /** Viewer-space anchor above the tooth, for labels and markers. */
  top: THREE.Vector3;
}

export interface RealArch {
  /** Turntable root (idle rotation applies here). */
  group: THREE.Group;
  upper: THREE.Group;
  lower: THREE.Group;
  teeth: RealTooth[];
  /** Ordered upper-arch centers for the journey marker. */
  curve: THREE.Vector3[];
  triangles: number;
}

interface MappingEntry {
  fdi: string;
  jaw: Jaw;
  startTri: number;
  triCount: number;
}

export function kindOfFdi(fdi: string): ToothKind {
  const pos = Number(fdi[1]);
  if (pos <= 2) return 'incisor';
  if (pos === 3) return 'canine';
  if (pos <= 5) return 'premolar';
  return 'molar';
}

export async function loadRealArch(signal?: AbortSignal): Promise<RealArch> {
  const [stlRes, mapRes] = await Promise.all([
    fetch('/models/bodyParts3D-teeth.stl', { signal }),
    fetch('/models/bodyParts3D-teeth.mapping.json', { signal }),
  ]);
  if (!stlRes.ok) throw new Error(`sample teeth STL unavailable (${stlRes.status})`);
  if (!mapRes.ok) throw new Error(`sample teeth mapping unavailable (${mapRes.status})`);
  const [buffer, mapping] = await Promise.all([
    stlRes.arrayBuffer(),
    mapRes.json().catch(() => {
      throw new Error('sample teeth mapping is not valid JSON');
    }) as Promise<{ teeth: MappingEntry[] }>,
  ]);
  if (signal?.aborted) throw new DOMException('aborted', 'AbortError');

  let full: THREE.BufferGeometry;
  try {
    full = new STLLoader().parse(buffer) as THREE.BufferGeometry;
  } catch (cause) {
    throw new Error(`sample teeth STL failed to parse: ${cause instanceof Error ? cause.message : String(cause)}`);
  }
  const srcPosRaw = full.attributes.position;
  if (!srcPosRaw) throw new Error('sample teeth STL has no position data');
  const srcPos = srcPosRaw as THREE.BufferAttribute;
  full.computeBoundingBox();
  if (!full.boundingBox) throw new Error('sample teeth STL has empty bounds');
  const srcBox = full.boundingBox;
  // Validate the mapping BEFORE slicing: a corrupt manifest must fail loudly
  // with an honest message instead of silently producing a broken dentition.
  const totalTris = Math.floor(srcPos.count / 3);
  if (!Array.isArray(mapping.teeth)) throw new Error('sample teeth mapping has no teeth list');
  if (mapping.teeth.length === 0) throw new Error('sample teeth mapping is empty');
  for (const entry of mapping.teeth) {
    if (
      !Number.isInteger(entry.startTri) ||
      !Number.isInteger(entry.triCount) ||
      entry.startTri < 0 ||
      entry.triCount < 0 ||
      entry.startTri + entry.triCount > totalTris
    ) {
      throw new Error(
        `invalid sample teeth mapping for FDI ${entry.fdi}: start ${entry.startTri}, count ${entry.triCount}, mesh ${totalTris} triangles`,
      );
    }
  }
  const cx = (srcBox.min.x + srcBox.max.x) / 2;
  const cy = (srcBox.min.y + srcBox.max.y) / 2;
  const cz = (srcBox.min.z + srcBox.max.z) / 2;

  // Viewer space: x = src.x (screen-right = patient-left), y = src.z (up),
  // z = -(src.y) so the anterior teeth (src -y) face the default camera (+z).
  // Axis map (x,y,z) -> (x,z,-y) is a proper rotation, so triangle winding
  // (and hence face orientation) is preserved.
  const place = (x: number, y: number, z: number): [number, number, number] => [x - cx, z - cz, -(y - cy)];

  // Enamel PBR for the marketing stage: near-white porcelain with a wet
  // clearcoat so the RoomEnvironment paints long soft reflections instead of
  // a chalky diffuse. Geometry is untouched (real sliced scan surfaces);
  // per-tooth clone so selection highlighting never bleeds across teeth.
  const enamel = new THREE.MeshPhysicalMaterial({
    color: 0xf3ecdd,
    roughness: 0.22,
    metalness: 0,
    clearcoat: 0.85,
    clearcoatRoughness: 0.16,
    sheen: 0.4,
    sheenColor: new THREE.Color(0xfff6e6),
    envMapIntensity: 1.1,
  });

  const group = new THREE.Group();
  const upper = new THREE.Group();
  const lower = new THREE.Group();
  upper.name = 'upper';
  lower.name = 'lower';
  group.add(upper, lower);

  const teeth: RealTooth[] = [];
  let triangles = 0;
  for (const entry of mapping.teeth) {
    const count = entry.triCount * 9;
    const positions = new Float32Array(count);
    for (let i = 0; i < entry.triCount * 3; i++) {
      const vi = entry.startTri * 3 + i;
      const [vx, vy, vz] = place(srcPos.getX(vi), srcPos.getY(vi), srcPos.getZ(vi));
      positions.set([vx, vy, vz], i * 3);
    }
    const geometry = new THREE.BufferGeometry();
    // Weld the STL triangle soup (shared corners are bitwise near-identical)
    // and derive smooth normals from the REAL surface: facet edges in a scan
    // export are tessellation artifacts, not anatomy. Positions untouched.
    const slotOf = new Map<string, number>();
    const slots: number[] = new Array(entry.triCount * 3);
    const compact: number[] = [];
    for (let i = 0; i < entry.triCount * 3; i++) {
      const k = `${Math.round(positions[i * 3] * 1e3)}_${Math.round(positions[i * 3 + 1] * 1e3)}_${Math.round(positions[i * 3 + 2] * 1e3)}`;
      let s = slotOf.get(k);
      if (s === undefined) {
        s = compact.length / 3;
        slotOf.set(k, s);
        compact.push(positions[i * 3], positions[i * 3 + 1], positions[i * 3 + 2]);
      }
      slots[i] = s;
    }
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(compact, 3));
    geometry.setIndex(slots);
    geometry.computeVertexNormals();
    geometry.computeBoundingBox();
    geometry.computeBoundingSphere();
    // Per-tooth material clone so selection highlighting never bleeds across teeth.
    const mesh = new THREE.Mesh(geometry, enamel.clone());
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    (entry.jaw === 'upper' ? upper : lower).add(mesh);
    const box = geometry.boundingBox!;
    teeth.push({
      mesh,
      fdi: entry.fdi,
      jaw: entry.jaw,
      kind: kindOfFdi(entry.fdi),
      top: new THREE.Vector3((box.min.x + box.max.x) / 2, box.max.y, (box.min.z + box.max.z) / 2),
    });
    triangles += entry.triCount;
  }
  full.dispose();

  // Journey curve: upper arch from one posterior end to the other.
  const upperTeeth = teeth.filter((t) => t.jaw === 'upper');
  const ucx = upperTeeth.reduce((a, t) => a + t.top.x, 0) / upperTeeth.length;
  const ucz = upperTeeth.reduce((a, t) => a + t.top.z, 0) / upperTeeth.length;
  const curve = [...upperTeeth]
    .sort((a, b) => Math.atan2(a.top.z - ucz, a.top.x - ucx) - Math.atan2(b.top.z - ucz, b.top.x - ucx))
    .map((t) => t.top.clone());

  return { group, upper, lower, teeth, curve, triangles };
}

export function disposeRealArch(arch: RealArch): void {
  arch.group.traverse((o) => {
    if (o instanceof THREE.Mesh) {
      o.geometry.dispose();
      const material = o.material as THREE.Material | THREE.Material[];
      if (Array.isArray(material)) material.forEach((m) => m.dispose());
      else material.dispose();
    }
  });
}
