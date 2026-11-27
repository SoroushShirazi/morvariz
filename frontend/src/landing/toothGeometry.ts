// Procedural upper-central-incisor mesh for the marketing hero. No external model,
// no download, no license surface: lofted anatomical cross-sections (root apex →
// cervix → crown → incisal edge) with a deterministic organic perturbation, so every
// render is identical (stable screenshots, no hydration-sensitive randomness).
//
// Anatomy encoded, honestly and abstractly:
//  - mesiodistal width > labiolingual depth (a blade, not a lathe peg),
//  - CEJ cervical pinch + labial cervical bulge,
//  - palatal fossa + cingulum (flattened palatal half, not a cylinder),
//  - incisal edge with subtle mamelons and the classic corner drop,
//  - slight distal taper so the silhouette reads anatomical.

import * as THREE from 'three';

/** Deterministic pseudo-random in [0, 1) — stable across renders and machines. */
function hash(n: number): number {
  const s = Math.sin(n * 127.1 + 311.7) * 43758.5453;
  return s - Math.floor(s);
}

const clamp01 = (v: number) => Math.min(1, Math.max(0, v));
const smooth01 = (v: number) => {
  const t = clamp01(v);
  return t * t * (3 - 2 * t);
};

/**
 * Cross-section keyframes: [height, rx (half mesiodistal width), rz (half
 * labiolingual depth), cz (labial +z center shift)] from root apex to incisal
 * edge. The +z center shift carries the crown bulk labially, which is what
 * makes the palatal side read as a sloped fossa instead of a mirrored face.
 */
const KEYFRAMES: ReadonlyArray<readonly [number, number, number, number]> = [
  [-13.0, 0.0, 0.0, 0.0], // root apex
  [-12.1, 0.62, 0.5, 0.0],
  [-11.2, 1.0, 0.82, 0.0],
  [-9.8, 1.5, 1.2, 0.0],
  [-8.4, 1.86, 1.46, 0.0],
  [-7.0, 2.08, 1.6, 0.0],
  [-5.8, 2.18, 1.66, 0.0],
  [-4.6, 2.2, 1.66, 0.02],
  [-3.6, 2.02, 1.5, 0.06], // cervical pinch (CEJ)
  [-2.8, 2.0, 1.55, 0.14],
  [-1.6, 2.3, 1.75, 0.24], // labial cervical bulge
  [-0.4, 2.62, 1.92, 0.34],
  [0.8, 2.9, 2.02, 0.42],
  [2.2, 3.12, 2.08, 0.48],
  [3.8, 3.3, 2.08, 0.5],
  [5.4, 3.42, 2.0, 0.48],
  [7.0, 3.44, 1.9, 0.42],
  [8.4, 3.32, 1.72, 0.34],
  [9.5, 3.0, 1.5, 0.26],
  [10.05, 2.5, 1.22, 0.18], // incisal convergence
  [10.3, 2.05, 0.98, 0.12], // incisal edge
];

interface Section {
  rx: number;
  rz: number;
  cz: number;
}

function sampleSection(y: number): Section {
  const first = KEYFRAMES[0];
  const last = KEYFRAMES[KEYFRAMES.length - 1];
  if (y <= first[0]) return { rx: first[1], rz: first[2], cz: first[3] };
  if (y >= last[0]) return { rx: last[1], rz: last[2], cz: last[3] };
  let i = 0;
  while (i < KEYFRAMES.length - 1 && KEYFRAMES[i + 1][0] < y) i++;
  const a = KEYFRAMES[i];
  const b = KEYFRAMES[i + 1];
  const t = clamp01((y - a[0]) / (b[0] - a[0]));
  const mix = (p: number, q: number) => p + (q - p) * t;
  return { rx: mix(a[1], b[1]), rz: mix(a[2], b[2]), cz: mix(a[3], b[3]) };
}

/** Bell curve peaking at `center` with softness `width`. */
const bell = (y: number, center: number, width: number) =>
  Math.exp(-Math.pow((y - center) / width, 2));

const APEX_Y = -13;
const EDGE_Y = 10.3;
const RINGS = 44;
const SEGMENTS = 64;

export function buildToothGeometry(): THREE.BufferGeometry {
  const geometry = new THREE.BufferGeometry();
  // vertex 0 = root apex, then RINGS × SEGMENTS loft vertices, then the incisal cap.
  const positions = new Float32Array((1 + RINGS * SEGMENTS + 1) * 3);
  positions[0] = 0;
  positions[1] = APEX_Y;
  positions[2] = 0;

  const crownWeight = (y: number) => smooth01((y + 3.4) / 1.8);
  const taperWeight = (y: number) => smooth01((y - 7.4) / 2.4);
  const edgeWeight = (y: number) => smooth01((y - 9.3) / 0.8);
  const cingulum = (y: number) => 0.34 * bell(y, 2.5, 1.5);
  const fossa = (y: number) => 0.11 * bell(y, 6.3, 1.4);
  const palatalFlatten = (y: number) => 0.06 + 0.18 * crownWeight(y);

  for (let ring = 0; ring < RINGS; ring++) {
    const y = APEX_Y + 1.15 + ((EDGE_Y - (APEX_Y + 1.15)) * ring) / (RINGS - 1);
    const section = sampleSection(y);
    const ringNoise = (hash(ring * 7 + 3) - 0.5) * 0.018;
    for (let seg = 0; seg < SEGMENTS; seg++) {
      const theta = (seg / SEGMENTS) * Math.PI * 2;
      const cosT = Math.cos(theta);
      const sinT = Math.sin(theta);
      // Palatal half (sinT < 0): flattened by the fossa/cingulum morphology so
      // the crown reads as a labial blade + palatal fossa, not a turned peg.
      const palatal = Math.pow(clamp01(-sinT), 1.2);
      const zProfile =
        1 - palatalFlatten(y) * palatal + (cingulum(y) - fossa(y)) * palatal * palatal;
      let x = section.rx * cosT;
      let z = section.cz + section.rz * sinT * zProfile;
      // Subtle distal taper toward the incisal edge (+x side only).
      x *= 1 - 0.032 * taperWeight(y) * clamp01(cosT);
      // Deterministic low-frequency wobble keeps the silhouette organic.
      const wobble = 1 + ringNoise + (hash(ring * SEGMENTS + seg + 1) - 0.5) * 0.016;
      x *= wobble;
      z *= wobble;
      // Incisal edge anatomy: mamelon bumps across the labial midline and the
      // classic mesial/distal corner drop.
      const edge = edgeWeight(y);
      const mamelon = 0.12 * Math.max(0, Math.cos(3.6 * theta));
      const cornerDrop = -0.3 * sinT * sinT;
      const yy = y + edge * (mamelon + cornerDrop);
      const index = (1 + ring * SEGMENTS + seg) * 3;
      positions[index] = x;
      positions[index + 1] = yy;
      positions[index + 2] = z;
    }
  }
  // Incisal-edge cap vertex (labial midline).
  const capIndex = (1 + RINGS * SEGMENTS) * 3;
  positions[capIndex] = 0;
  positions[capIndex + 1] = EDGE_Y + 0.1;
  positions[capIndex + 2] = sampleSection(EDGE_Y).cz + 0.05;

  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));

  const indices: number[] = [];
  // Apex fan.
  for (let seg = 0; seg < SEGMENTS; seg++) {
    indices.push(0, 1 + seg, 1 + ((seg + 1) % SEGMENTS));
  }
  // Loft quads (outward winding).
  for (let ring = 0; ring < RINGS - 1; ring++) {
    const a = 1 + ring * SEGMENTS;
    const b = a + SEGMENTS;
    for (let seg = 0; seg < SEGMENTS; seg++) {
      const a0 = a + seg;
      const a1 = a + ((seg + 1) % SEGMENTS);
      const b0 = b + seg;
      const b1 = b + ((seg + 1) % SEGMENTS);
      indices.push(a0, b1, a1, a0, b0, b1);
    }
  }
  // Incisal cap fan.
  const topBase = 1 + (RINGS - 1) * SEGMENTS;
  const cap = 1 + RINGS * SEGMENTS;
  for (let seg = 0; seg < SEGMENTS; seg++) {
    indices.push(topBase + seg, cap, topBase + ((seg + 1) % SEGMENTS));
  }

  geometry.setIndex(indices);
  geometry.computeVertexNormals();
  geometry.computeBoundingSphere();
  return geometry;
}
