// Procedural dental geometry — Agent 07 (3D Artist), MORVARIZ Case Room redesign.
// ILLUSTRATIVE / CONCEPTUAL only: stylised proportions, NOT clinical measurements.
// No Blender available; geometry is generated in code (lofted rings + cusp domes).

import * as THREE from 'three';

/** Deterministic PRNG so every render is reproducible. */
export function mulberry32(seed) {
  let a = seed >>> 0;
  return function next() {
    a |= 0; a = (a + 0x6D2B79F5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Point on a superellipse perimeter. n=2 ellipse, n>2 boxier (molars). */
function superellipse(a, n) {
  const c = Math.cos(a);
  const s = Math.sin(a);
  const p = 2 / n;
  return [
    Math.sign(c) * Math.pow(Math.abs(c), p),
    Math.sign(s) * Math.pow(Math.abs(s), p),
  ];
}

const ANTERIOR_RINGS = [ // [yFrac, scaleMD, scaleLL] — top rings pinch thin (incisal ridge)
  [0.00, 0.76, 0.76], [0.15, 0.89, 0.87], [0.30, 0.96, 0.94],
  [0.45, 1.00, 1.00], [0.60, 1.00, 0.99], [0.72, 0.97, 0.95],
  [0.82, 0.94, 0.88], [0.90, 0.92, 0.80], [0.96, 0.90, 0.66],
  [1.00, 0.88, 0.52],
];

const POSTERIOR_RINGS = [ // widest low at the neck third, tapering to the occlusal table
  [0.00, 0.94, 0.94], [0.18, 1.00, 1.00], [0.40, 0.99, 0.98],
  [0.60, 0.94, 0.93], [0.78, 0.88, 0.87], [0.90, 0.82, 0.81],
  [1.00, 0.76, 0.75],
];

/**
 * One stylised tooth crown. Local axes: origin at neck centre, +Y toward the
 * incisal/occlusal end, +X mesial->distal, +Z labial/buccal.
 * spec: { wMD, wLL, h, kind, mesialSign }  kind in
 * central|lateral|canine|premolar1|premolar2|molar1|molar2
 */
export function buildTooth(spec, material) {
  const { wMD, wLL, h, kind } = spec;
  const isAnterior = kind === 'central' || kind === 'lateral' || kind === 'canine';
  const rx = wMD / 2;
  const rz = wLL / 2;
  const exponent = kind.startsWith('molar') ? 3.1 : kind.startsWith('premolar') ? 2.6 : kind === 'canine' ? 2.3 : 2.5;
  const rings = isAnterior ? ANTERIOR_RINGS : POSTERIOR_RINGS;
  const SEG = 44;

  // Incisal-edge droop as a function of mesiodistal position u in [-1,1].
  const droop = (u) => {
    if (kind === 'central') return 0.04 * u * u;
    if (kind === 'lateral') return 0.085 * u * u + 0.03 * Math.pow(Math.abs(u), 3);
    if (kind === 'canine') return 0.20 * Math.pow(Math.abs(u), 1.5);
    return 0;
  };
  const labialBulge = kind === 'canine' ? 0.10 : isAnterior ? 0.045 : 0.05;

  const positions = [];
  const indices = [];
  for (let ri = 0; ri < rings.length; ri += 1) {
    const [yFrac, sMD, sLL] = rings[ri];
    const topWeight = isAnterior
      ? (ri === rings.length - 1 ? 1 : ri === rings.length - 2 ? 0.55 : 0)
      : 0;
    for (let si = 0; si < SEG; si += 1) {
      const a = (si / SEG) * Math.PI * 2;
      const [px, pz] = superellipse(a, exponent);
      let x = px * rx * sMD;
      let z = pz * rz * sLL;
      if (pz > 0) z += labialBulge * wLL * pz * Math.sin(Math.PI * Math.min(1, yFrac + 0.08));
      let y = yFrac * h;
      if (topWeight > 0) y -= droop(px) * h * topWeight;
      if (ri === 0) y += 0.035 * h * (1 - px * px); // slight CEJ scallop at neck
      positions.push(x, y, z);
    }
  }
  for (let ri = 0; ri < rings.length - 1; ri += 1) {
    for (let si = 0; si < SEG; si += 1) {
      const a0 = ri * SEG + si;
      const a1 = ri * SEG + ((si + 1) % SEG);
      const b0 = (ri + 1) * SEG + si;
      const b1 = (ri + 1) * SEG + ((si + 1) % SEG);
      indices.push(a0, b0, a1, a1, b0, b1);
    }
  }
  // Cap fan to a centre point (incisal ridge for anteriors, shallow fossa for posteriors).
  const capY = isAnterior ? h * (kind === 'canine' ? 1.0 : 0.99) : h * 0.995;
  const capIndex = positions.length / 3;
  positions.push(0, capY, 0);
  const topStart = (rings.length - 1) * SEG;
  for (let si = 0; si < SEG; si += 1) {
    indices.push(topStart + si, capIndex, topStart + ((si + 1) % SEG));
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setIndex(indices);
  geo.computeVertexNormals();

  const group = new THREE.Group();
  const body = new THREE.Mesh(geo, material);
  body.castShadow = true;
  body.receiveShadow = true;
  group.add(body);

  const addCusp = (x, z, rX, rZ, cuspH) => {
    const cuspGeo = new THREE.SphereGeometry(1, 20, 14);
    const cusp = new THREE.Mesh(cuspGeo, material);
    cusp.scale.set(rX, cuspH, rZ);
    cusp.position.set(x, h * 0.995 - cuspH * 0.30, z);
    cusp.castShadow = true;
    cusp.receiveShadow = true;
    group.add(cusp);
  };

  if (kind === 'canine') {
    // Pointed tip cone, slightly mesial/labial, sunk deep into the crown shoulder.
    const tip = new THREE.Mesh(new THREE.ConeGeometry(0.27 * wMD, 0.20 * h, 28), material);
    tip.position.set(-0.06 * wMD, h * 0.97, rz * 0.10);
    tip.rotation.z = 0.10;
    tip.rotation.x = 0.06;
    tip.castShadow = true;
    tip.receiveShadow = true;
    group.add(tip);
  } else if (kind.startsWith('premolar')) {
    // Wide flat domes (bigger footprint, shallower slope) blend into the table.
    addCusp(0, 0.11 * wLL, 0.29 * wMD, 0.21 * wLL, 0.12 * h); // buccal cusp
    addCusp(0, -0.11 * wLL, 0.25 * wMD, 0.19 * wLL, kind === 'premolar1' ? 0.095 * h : 0.105 * h); // lingual cusp
  } else if (kind.startsWith('molar')) {
    // Centres/radii kept inside the top-ring footprint (half-width 0.38 * w).
    addCusp(-0.18 * wMD, 0.15 * wLL, 0.20 * wMD, 0.18 * wLL, 0.115 * h);  // mesiobuccal
    addCusp(0.18 * wMD, 0.15 * wLL, 0.19 * wMD, 0.17 * wLL, 0.105 * h);    // distobuccal
    addCusp(-0.18 * wMD, -0.15 * wLL, 0.19 * wMD, 0.17 * wLL, 0.10 * h);   // mesiolingual
    addCusp(0.18 * wMD, -0.15 * wLL, 0.18 * wMD, 0.16 * wLL, 0.095 * h);   // distolingual
  }
  return group;
}

/** Arch centreline point + outward normal on an ellipse. phi=0 is front centre (+Z). */
export function archPoint(rx, rz, phi) {
  const p = new THREE.Vector3(rx * Math.sin(phi), 0, rz * Math.cos(phi));
  const n = new THREE.Vector3(Math.sin(phi) / rx, 0, Math.cos(phi) / rz).normalize();
  const t = new THREE.Vector3(rx * Math.cos(phi), 0, -rz * Math.sin(phi)).normalize();
  return { p, n, t };
}

/**
 * Horseshoe gum ridge swept along the arch ellipse.
 * Cross-section loop: [radialOffset, y] from outer-bottom over the crest to inner-bottom.
 */
export function buildGumRidge({ rx, rz, baseY, phiMax, material }) {
  const loop = [
    [0.64, 0.00], [0.70, 0.22], [0.63, 0.40], [0.42, 0.52], [0.15, 0.57],
    [-0.15, 0.57], [-0.42, 0.52], [-0.63, 0.40], [-0.70, 0.22], [-0.64, 0.00],
  ];
  const N = 180;
  const M = loop.length;
  const positions = [];
  const indices = [];
  for (let i = 0; i <= N; i += 1) {
    const phi = -phiMax + (i / N) * 2 * phiMax;
    const { p, n } = archPoint(rx, rz, phi);
    for (let j = 0; j < M; j += 1) {
      const [off, y] = loop[j];
      positions.push(p.x + n.x * off, baseY + y, p.z + n.z * off);
    }
  }
  for (let i = 0; i < N; i += 1) {
    for (let j = 0; j < M; j += 1) {
      const a0 = i * M + j;
      const a1 = i * M + ((j + 1) % M);
      const b0 = (i + 1) * M + j;
      const b1 = (i + 1) * M + ((j + 1) % M);
      indices.push(a0, b0, a1, a1, b0, b1);
    }
  }
  // End caps (fan to loop centroid).
  for (const endI of [0, N]) {
    const start = endI * M;
    let cx = 0; let cy = 0; let cz = 0;
    for (let j = 0; j < M; j += 1) {
      cx += positions[(start + j) * 3]; cy += positions[(start + j) * 3 + 1]; cz += positions[(start + j) * 3 + 2];
    }
    const ci = positions.length / 3;
    positions.push(cx / M, cy / M, cz / M);
    for (let j = 0; j < M; j += 1) {
      const a = start + j;
      const b = start + ((j + 1) % M);
      if (endI === 0) indices.push(ci, a, b); else indices.push(ci, b, a);
    }
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3));
  geo.setIndex(indices);
  geo.computeVertexNormals();
  const mesh = new THREE.Mesh(geo, material);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  return mesh;
}

/**
 * Solid plaster model-base slab trimmed to the arch outline (outer arc plus a
 * convex curved back). Its flat top is the floor the gum ridge sits on, inside
 * and outside the horseshoe. Shape drawn in (x, -z) so rotateX(-90deg) lays it flat.
 */
export function buildPlasterBase({ rx, rz, phiMax, outer, thickness, y, material }) {
  const phiSteps = 72;
  const outerPts = [];
  for (let i = 0; i <= phiSteps; i += 1) {
    const phi = -phiMax + (i / phiSteps) * 2 * phiMax;
    const { p, n } = archPoint(rx, rz, phi);
    outerPts.push(new THREE.Vector2(p.x + n.x * outer, -(p.z + n.z * outer)));
  }
  const shape = new THREE.Shape();
  shape.moveTo(outerPts[0].x, outerPts[0].y);
  for (const pt of outerPts.slice(1)) shape.lineTo(pt.x, pt.y);
  const first = outerPts[0];
  const last = outerPts[outerPts.length - 1];
  shape.quadraticCurveTo(0, (first.y + last.y) / 2 + 1.7, first.x, first.y);
  shape.closePath();
  const geo = new THREE.ExtrudeGeometry(shape, { depth: thickness, bevelEnabled: true, bevelThickness: 0.03, bevelSize: 0.04, bevelSegments: 2 });
  geo.rotateX(-Math.PI / 2);
  const mesh = new THREE.Mesh(geo, material);
  mesh.position.y = y;
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  return mesh;
}

/** Dark studio plinth (cylinder + subtle top rim). Top surface at y=0. */
export function buildPlinth(radius, material) {
  const group = new THREE.Group();
  const body = new THREE.Mesh(new THREE.CylinderGeometry(radius, radius * 1.03, 0.35, 72), material);
  body.position.y = -0.175;
  body.castShadow = true;
  body.receiveShadow = true;
  group.add(body);
  const rim = new THREE.Mesh(new THREE.TorusGeometry(radius - 0.015, 0.028, 12, 96), material);
  rim.rotation.x = Math.PI / 2;
  rim.position.y = -0.01;
  rim.castShadow = true;
  rim.receiveShadow = true;
  group.add(rim);
  return group;
}

/** Lathe-turned titanium abutment: flange, tapered post, chamfered top. Base at y=0 of the lathe part. */
export function buildAbutment({ titanium, darkSteel }) {
  const group = new THREE.Group();
  const hex = new THREE.Mesh(new THREE.CylinderGeometry(0.64, 0.68, 0.20, 6), titanium);
  hex.position.y = 0.10;
  hex.castShadow = true;
  hex.receiveShadow = true;
  group.add(hex);

  const pts = [
    [0.0, 0.18], [0.56, 0.18], [0.60, 0.28], [0.52, 0.40], [0.48, 0.72],
    [0.46, 1.02], [0.49, 1.24], [0.43, 1.38], [0.33, 1.46], [0.0, 1.46],
  ].map(([r, y]) => new THREE.Vector2(r, y));
  const post = new THREE.Mesh(new THREE.LatheGeometry(pts, 64), titanium);
  post.castShadow = true;
  post.receiveShadow = true;
  group.add(post);

  // Screw channel hint: dark recessed disc + cross slot on the top face.
  const screw = new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.13, 0.03, 24), darkSteel);
  screw.position.y = 1.465;
  screw.castShadow = true;
  screw.receiveShadow = true;
  group.add(screw);
  for (const rot of [0, Math.PI / 2]) {
    const slot = new THREE.Mesh(new THREE.BoxGeometry(0.21, 0.012, 0.045), new THREE.MeshStandardMaterial({ color: 0x1c1f22, roughness: 0.7, metalness: 0.4 }));
    slot.position.y = 1.481;
    slot.rotation.y = rot;
    group.add(slot);
  }
  return group;
}
