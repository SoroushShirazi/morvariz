// Stylized illustration of an upper molar crown — NOT a clinical model.
// Do not use for diagnosis, treatment planning, or patient communication.
// Procedural crown-only mesh (no roots; roots merge later downstream):
// boxy superellipsoid base with a flattened occlusal table, four main cusps
// plus a small distolingual bump, central fossa, cross + secondary fissures,
// raised marginal ridges, cervical pinch, and deterministic micro-noise.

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

/** Bell curve peaking at `center` with softness `width`. */
const bell = (d: number, width: number) => Math.exp(-Math.pow(d / width, 2));

// Crown superellipsoid: |x/rx|^n + |y/ry|^n + |z/rz|^n = 1, centered at (0, CY, 0).
const EXPONENT = 3.1;
const RX = 3.9;
const RY = 2.4;
const RZ = 2.9;
const CY = 3.4;

// Flatten the dome toward this plane so the chewing surface reads as a table.
const TABLE_Y = 5.35;

interface Cusp {
  x: number;
  z: number;
  height: number;
  radius: number;
}

/** Occlusal cusps: +x mesial, -x distal, +z buccal, -z palatal/lingual. */
const CUSPS: ReadonlyArray<Cusp> = [
  { x: 2.25, z: 1.7, height: 0.68, radius: 1.3 }, // mesiobuccal
  { x: -2.25, z: 1.65, height: 0.5, radius: 1.18 }, // distobuccal
  { x: 2.15, z: -1.75, height: 0.74, radius: 1.35 }, // mesiopalatal
  { x: -1.7, z: -1.85, height: 0.46, radius: 1.12 }, // distopalatal
  { x: -2.7, z: -0.35, height: 0.26, radius: 0.78 }, // small 5th distolingual bump
];

const FOSSA_DEPTH = 0.65;
const FOSSA_WIDTH = 1.0;
const GROOVE_DEPTH = 0.55;
const GROOVE_WIDTH = 0.36;
const SECONDARY_DEPTH = 0.35;
const SECONDARY_WIDTH = 0.28;
const SUPPLEMENTAL_DEPTH = 0.2;
const SUPPLEMENTAL_WIDTH = 0.18;
const RIDGE_HEIGHT = 0.42;

interface Supplemental {
  dx: number;
  dz: number;
  len: number;
}

/** Short grooves radiating outward from the fossa rim (unit-ish directions). */
const SUPPLEMENTALS: ReadonlyArray<Supplemental> = [
  { dx: 0.71, dz: 0.71, len: 2.0 }, // toward mesiobuccal
  { dx: -0.64, dz: 0.77, len: 1.8 }, // toward distobuccal
  { dx: 0.83, dz: -0.55, len: 1.9 }, // toward mesiopalatal
  { dx: -0.75, dz: -0.66, len: 1.7 }, // toward distopalatal / 5th bump
];

/** Groove depth for a short segment starting near the fossa rim along (dx, dz). */
function supplementalGroove(x: number, z: number, dir: Supplemental): number {
  const t = x * dir.dx + z * dir.dz;
  const along = smooth01((t - 0.5) / 0.3) * (1 - smooth01((t - (dir.len - 0.6)) / 0.6));
  if (along <= 0) return 0;
  const px = dir.dx * t;
  const pz = dir.dz * t;
  const dist = Math.hypot(x - px, z - pz);
  return SUPPLEMENTAL_DEPTH * bell(dist, SUPPLEMENTAL_WIDTH) * along;
}

/**
 * @param widthSegments  Sphere width segments. 128 is the authored detail
 *   mesh; pass a lower value for a display-wireframe proxy (the login stage
 *   draws triangle edges, so a dense mesh would rasterize to a solid blob).
 * @param heightSegments Sphere height segments.
 */
export function buildMolarCrown(widthSegments = 128, heightSegments = 96): THREE.BufferGeometry {
  const crown = new THREE.SphereGeometry(1, widthSegments, heightSegments);
  const pos = crown.attributes.position as THREE.BufferAttribute;
  for (let i = 0; i < pos.count; i++) {
    const dx = pos.getX(i);
    const dy = pos.getY(i);
    const dz = pos.getZ(i);
    // Radial map of the unit-sphere direction onto the superellipsoid surface.
    const denom = Math.pow(
      Math.pow(Math.abs(dx / RX), EXPONENT) +
        Math.pow(Math.abs(dy / RY), EXPONENT) +
        Math.pow(Math.abs(dz / RZ), EXPONENT),
      1 / EXPONENT,
    );
    const k = 1 / denom;
    let x = dx * k;
    let y = CY + dy * k;
    let z = dz * k;
    // Side-wall profile: height-of-contour bulge above, cervical waist at the
    // gumline, then a short root-trunk taper below. The waist minimum (~0.60
    // of the bulge width) sits at the mesh base so the crown visibly necks
    // in instead of ballooning outward.
    const bulge = 1 + 0.05 * Math.exp(-Math.pow((y - 2.8) / 1.3, 2));
    const pinch = 1 - 0.26 * Math.exp(-Math.pow((y - 1.0) / 0.9, 2));
    const trunk = 0.66 + 0.34 * smooth01((y - 0.3) / 1.5);
    x *= bulge * pinch * trunk;
    z *= bulge * pinch * trunk;
    // Occlusal table: ease the dome toward a flat chewing plane so the table
    // reads flatter than the steep side walls (no dome).
    const tableW = smooth01((y - 4.5) / 1.5);
    y += (TABLE_Y - y) * tableW * 0.62;
    // Occlusal sculpt, blended in over the top of the crown only.
    const w = smooth01((y - 4.4) / 1.4);
    if (w > 0) {
      let sculpt = 0;
      for (const cusp of CUSPS) {
        const cx = x - cusp.x;
        const cz = z - cusp.z;
        sculpt += cusp.height * Math.exp(-(cx * cx + cz * cz) / (cusp.radius * cusp.radius));
      }
      sculpt -= FOSSA_DEPTH * bell(Math.hypot(x, z), FOSSA_WIDTH);
      // Cross-shaped fissures: mesiodistal central groove + transverse
      // buccolingual groove. Envelopes stay partly open at the rim so each
      // arm notches the marginal ridge and reads as a valley in front and
      // three-quarter wireframe views (a fully fading envelope would leave
      // a continuous rim that hides the grooves in silhouette).
      const distCentral = Math.abs(z - 0.15 * x);
      const distTransverse = Math.abs(x + 0.2);
      const centralAlong = 1 - 0.6 * smooth01((Math.abs(x) - 2.2) / 1.2);
      const transverseAlong = 1 - 0.55 * smooth01((Math.abs(z) - 1.6) / 1.1);
      sculpt -= GROOVE_DEPTH * bell(distCentral, GROOVE_WIDTH) * centralAlong;
      sculpt -= GROOVE_DEPTH * bell(distTransverse, GROOVE_WIDTH) * transverseAlong;
      // Secondary buccal + lingual grooves (narrower, shallower): gentle
      // S-bend continuations of the transverse groove, masked to their half
      // of the table so the buccal notch (front silhouette valley between
      // the two buccal cusps) and the lingual notch stay distinct anatomy.
      const buccalMask = smooth01((z - 0.3) / 0.8);
      const lingualMask = smooth01((-z - 0.3) / 0.8);
      sculpt -= SECONDARY_DEPTH * bell(Math.abs(x - 0.0 - 0.12 * z), SECONDARY_WIDTH) * buccalMask;
      sculpt -= SECONDARY_DEPTH * bell(Math.abs(x + 0.4 + 0.1 * z), SECONDARY_WIDTH) * lingualMask;
      // Short supplemental grooves radiating from the fossa rim.
      for (const dir of SUPPLEMENTALS) {
        sculpt -= supplementalGroove(x, z, dir);
      }
      // Raised marginal ridges: a band following the occlusal perimeter,
      // approximated as an elliptical ring gated to occlusal heights. Notched
      // where the cross fissures meet the rim so the grooves break the
      // silhouette instead of hiding behind a continuous rim.
      const re = Math.hypot(x / 3.2, z / 2.8);
      const ridgeMask = smooth01((y - 5.0) / 1.0);
      const edgeOnly = smooth01((re - 0.55) / 0.3);
      const ridgeNotch =
        (1 - 0.7 * bell(distCentral, 0.5) * edgeOnly) *
        (1 - 0.7 * bell(distTransverse, 0.5) * edgeOnly);
      sculpt += RIDGE_HEIGHT * bell(re - 0.86, 0.18) * ridgeMask * ridgeNotch;
      // Deterministic micro-noise for an organic feel (amplitude ~0.02).
      sculpt += (hash(i * 3 + 1) - 0.5) * 0.04;
      y += w * sculpt;
    }
    pos.setXYZ(i, x, y, z);
  }
  // Strip everything but position so the output merges cleanly downstream
  // (normals are recomputed on the merged geometry via computeVertexNormals).
  crown.deleteAttribute('normal');
  crown.deleteAttribute('uv');
  return crown;
}
