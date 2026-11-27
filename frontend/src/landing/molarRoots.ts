// Stylized illustration of three upper-first-molar roots for the marketing
// hero. NOT a clinical model: do not use for diagnosis, treatment planning,
// or patient communication. Short, sturdy tapered roots (apices ~y -6.0)
// meant to merge into the crown volume without gaps.

import * as THREE from 'three';

/** Deterministic pseudo-random in [0, 1) — stable across renders and machines. */
function hash(n: number): number {
  const s = Math.sin(n * 127.1 + 311.7) * 43758.5453;
  return s - Math.floor(s);
}

interface RootSpec {
  p0: readonly [number, number, number];
  /** Trunk/furcation control: kept clustered so all three stay fused. */
  c1: readonly [number, number, number];
  /** Mid-root control: divergent, carries the anatomical bow. */
  c2: readonly [number, number, number];
  /** Apex end of the spine (~y -6.0). */
  p3: readonly [number, number, number];
  rStart: number;
  rEnd: number;
  seed: number;
}

// Short common trunk: every base sits inside the crown (p0 y = +2.8) and the
// three bases + trunk controls overlap heavily, so the union reads as one
// trunk down to a furcation near y ~0 before splitting into 3 divergent
// roots. Apices sit at ~y -6.0: short, full, and blunt, never spiky.
// Orientation: +x mesial, -x distal, +z buccal, -z palatal/lingual.
const ROOT_SPECS: ReadonlyArray<RootSpec> = [
  {
    // Palatal: thickest, gentle palatal bow with a slight distal hook at apex
    // (spine drifts from x +0.25 mid-root to x -0.7 at the apex).
    p0: [0.1, 2.8, -0.5],
    c1: [0.15, 0.4, -0.9],
    c2: [0.25, -3.0, -2.4],
    p3: [-0.7, -6.0, -2.8],
    rStart: 2.0,
    rEnd: 0.45,
    seed: 101,
  },
  {
    // Mesiobuccal: S-curve in the frontal plane — flares buccally to x 3.2
    // mid-root, then sweeps back toward center (x 1.9) at the apex.
    p0: [0.8, 2.8, 0.5],
    c1: [1.1, 0.4, 0.7],
    c2: [3.2, -2.8, 2.1],
    p3: [1.9, -6.0, 1.7],
    rStart: 1.55,
    rEnd: 0.4,
    seed: 202,
  },
  {
    // Distobuccal: mild divergence with a small distal line to the tip.
    p0: [-0.7, 2.8, 0.5],
    c1: [-0.9, 0.4, 0.7],
    c2: [-2.8, -2.8, 1.9],
    p3: [-3.2, -6.0, 1.6],
    rStart: 1.4,
    rEnd: 0.4,
    seed: 303,
  },
];

const RINGS = 28;
const RADIAL_SEGMENTS = 24;

/**
 * Loft an elliptical-cross-section tube (z-radius 0.85x x-radius) along a
 * cubic bezier spine, with a buried base cap and a small domed (blunt)
 * apex cap. Position-only indexed output.
 */
function loftTube(spec: RootSpec): THREE.BufferGeometry {
  const curve = new THREE.CubicBezierCurve3(
    new THREE.Vector3(...spec.p0),
    new THREE.Vector3(...spec.c1),
    new THREE.Vector3(...spec.c2),
    new THREE.Vector3(...spec.p3),
  );
  const positions: number[] = [];
  const indices: number[] = [];
  const center = new THREE.Vector3();
  const tangent = new THREE.Vector3();
  const n = new THREE.Vector3();
  const b = new THREE.Vector3();
  const up = new THREE.Vector3(0, 1, 0);
  const alt = new THREE.Vector3(1, 0, 0);

  for (let ring = 0; ring < RINGS; ring++) {
    const t = ring / (RINGS - 1);
    curve.getPoint(t, center);
    curve.getTangent(t, tangent);
    // Roots run nearly vertical, so fall back to a +x reference when the
    // tangent is almost parallel to +y to keep the frame stable.
    const ref = Math.abs(tangent.y) > 0.94 ? alt : up;
    n.crossVectors(tangent, ref).normalize();
    b.crossVectors(tangent, n).normalize();
    const radius = spec.rEnd + (spec.rStart - spec.rEnd) * Math.pow(1 - t, 0.85);
    for (let seg = 0; seg < RADIAL_SEGMENTS; seg++) {
      const theta = (seg / RADIAL_SEGMENTS) * Math.PI * 2;
      // Deterministic micro-noise, ±0.02 absolute.
      const noise = (hash(spec.seed + ring * 131 + seg * 17) - 0.5) * 0.04;
      // Two longitudinal flutes: amplitude ~0.10 mid-root, fading to 0 at
      // both ends via sin(pi * t).
      const flute = 1 - 0.1 * Math.pow(Math.abs(Math.cos(theta)), 2) * Math.sin(Math.PI * t);
      const cn = Math.cos(theta) * radius * flute + Math.cos(theta) * noise;
      const cb = Math.sin(theta) * radius * 0.85 * flute + Math.sin(theta) * noise;
      positions.push(
        center.x + n.x * cn + b.x * cb,
        center.y + n.y * cn + b.y * cb,
        center.z + n.z * cn + b.z * cb,
      );
    }
  }
  // Side quads (outward winding for the (n, b) frame order above).
  for (let ring = 0; ring < RINGS - 1; ring++) {
    for (let seg = 0; seg < RADIAL_SEGMENTS; seg++) {
      const a0 = ring * RADIAL_SEGMENTS + seg;
      const a1 = ring * RADIAL_SEGMENTS + ((seg + 1) % RADIAL_SEGMENTS);
      const b0 = (ring + 1) * RADIAL_SEGMENTS + seg;
      const b1 = (ring + 1) * RADIAL_SEGMENTS + ((seg + 1) % RADIAL_SEGMENTS);
      indices.push(a0, b1, b0, a0, a1, b1);
    }
  }
  // Base cap (buried inside the crown) and apex cap.
  const baseCenter = positions.length / 3;
  const basePoint = curve.getPoint(0);
  positions.push(basePoint.x, basePoint.y, basePoint.z);
  for (let seg = 0; seg < RADIAL_SEGMENTS; seg++) {
    indices.push(baseCenter, (seg + 1) % RADIAL_SEGMENTS, seg);
  }
  const apexCenter = positions.length / 3;
  const apexPoint = curve.getPoint(1);
  const apexTangent = curve.getTangent(1).normalize();
  // Small dome (~0.45x end radius) so the tip reads rounded and blunt
  // instead of flat-cut or needle-sharp. Tip sits ~0.18 below the spine
  // end, still ~y -6.0.
  const apexDome = apexPoint.clone().addScaledVector(apexTangent, spec.rEnd * 0.45);
  positions.push(apexDome.x, apexDome.y, apexDome.z);
  const lastRing = (RINGS - 1) * RADIAL_SEGMENTS;
  for (let seg = 0; seg < RADIAL_SEGMENTS; seg++) {
    indices.push(apexCenter, lastRing + seg, lastRing + ((seg + 1) % RADIAL_SEGMENTS));
  }

  const tube = new THREE.BufferGeometry();
  tube.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  tube.setIndex(indices);
  return tube;
}

/** Exactly three tapered curved roots: palatal, mesiobuccal, distobuccal. */
export function buildMolarRoots(): THREE.BufferGeometry[] {
  return ROOT_SPECS.map(loftTube);
}
