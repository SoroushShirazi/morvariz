// Batch79: manual rigid alignment (Kabsch) + circle-from-3-points.
// Pure point math, no rendering, no state. Units are whatever the caller
// passes through (model units); the UI labels scale context honestly.
// Kabsch solves the optimal rigid transform (rotation + translation, never
// scale) for corresponding point pairs via Horn's quaternion method with a
// compact Jacobi eigen-solver for the symmetric 4x4 matrix.

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export interface RigidTransform {
  /** Row-major 3x3 rotation. */
  rotation: [number, number, number, number, number, number, number, number, number];
  translation: Vec3;
  /** RMS residual after alignment (same units as inputs). */
  rms: number;
}

function sub(a: Vec3, b: Vec3): Vec3 {
  return { x: a.x - b.x, y: a.y - b.y, z: a.z - b.z };
}

function centroid(points: Vec3[]): Vec3 {
  const c = { x: 0, y: 0, z: 0 };
  for (const p of points) {
    c.x += p.x;
    c.y += p.y;
    c.z += p.z;
  }
  const n = Math.max(points.length, 1);
  return { x: c.x / n, y: c.y / n, z: c.z / n };
}

/** Jacobi eigen-decomposition for a symmetric 4x4 (row-major, length 16).
 *  Returns eigenvalues and row-major eigenvectors. */
function jacobiEigen4(m: number[]): { values: number[]; vectors: number[][] } {
  const a = [...m];
  const v = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
  for (let sweep = 0; sweep < 64; sweep++) {
    let off = 0;
    for (let p = 0; p < 3; p++) {
      for (let q = p + 1; q < 4; q++) off += a[p * 4 + q] * a[p * 4 + q];
    }
    if (off < 1e-24) break;
    for (let p = 0; p < 3; p++) {
      for (let q = p + 1; q < 4; q++) {
        const app = a[p * 4 + p];
        const aqq = a[q * 4 + q];
        const apq = a[p * 4 + q];
        if (Math.abs(apq) < 1e-300) continue;
        const tau = (aqq - app) / (2 * apq);
        const t = Math.sign(tau || 1) / (Math.abs(tau) + Math.sqrt(1 + tau * tau));
        const c = 1 / Math.sqrt(t * t + 1);
        const s = t * c;
        for (let k = 0; k < 4; k++) {
          const akp = a[k * 4 + p];
          const akq = a[k * 4 + q];
          a[k * 4 + p] = c * akp - s * akq;
          a[k * 4 + q] = s * akp + c * akq;
        }
        for (let k = 0; k < 4; k++) {
          const apk = a[p * 4 + k];
          const aqk = a[q * 4 + k];
          a[p * 4 + k] = c * apk - s * aqk;
          a[q * 4 + k] = s * apk + c * aqk;
        }
        for (let k = 0; k < 4; k++) {
          const vkp = v[k * 4 + p];
          const vkq = v[k * 4 + q];
          v[k * 4 + p] = c * vkp - s * vkq;
          v[k * 4 + q] = s * vkp + c * vkq;
        }
      }
    }
  }
  return {
    values: [a[0], a[5], a[10], a[15]],
    vectors: [
      [v[0], v[4], v[8], v[12]],
      [v[1], v[5], v[9], v[13]],
      [v[2], v[6], v[10], v[14]],
      [v[3], v[7], v[11], v[15]],
    ],
  };
}

/** Optimal rigid transform mapping `source` onto `target` (same length ≥ 3).
 *  Returns null when the point set is degenerate (collinear/coincident —
 *  rotation underdetermined). Never scales. */
export function kabsch(source: Vec3[], target: Vec3[]): RigidTransform | null {
  if (source.length !== target.length || source.length < 3) return null;
  // Degeneracy guard: need 3 non-collinear points somewhere in the set.
  let nonCollinear = false;
  outer: for (let i = 0; i < source.length && !nonCollinear; i++) {
    for (let j = i + 1; j < source.length && !nonCollinear; j++) {
      for (let k = j + 1; k < source.length && !nonCollinear; k++) {
        const u = sub(source[j], source[i]);
        const w = sub(source[k], source[i]);
        const cx = u.y * w.z - u.z * w.y;
        const cy = u.z * w.x - u.x * w.z;
        const cz = u.x * w.y - u.y * w.x;
        const area2 = cx * cx + cy * cy + cz * cz;
        const scale = (u.x * u.x + u.y * u.y + u.z * u.z + w.x * w.x + w.y * w.y + w.z * w.z) / 2 || 1;
        if (area2 > 1e-12 * scale * scale) nonCollinear = true;
      }
      if (nonCollinear) break outer;
    }
  }
  if (!nonCollinear) return null;

  const cs = centroid(source);
  const ct = centroid(target);
  // Covariance H = Σ (s-cs)(t-ct)ᵀ.
  let hxx = 0, hxy = 0, hxz = 0, hyx = 0, hyy = 0, hyz = 0, hzx = 0, hzy = 0, hzz = 0;
  for (let i = 0; i < source.length; i++) {
    const s = sub(source[i], cs);
    const d = sub(target[i], ct);
    hxx += s.x * d.x; hxy += s.x * d.y; hxz += s.x * d.z;
    hyx += s.y * d.x; hyy += s.y * d.y; hyz += s.y * d.z;
    hzx += s.z * d.x; hzy += s.z * d.y; hzz += s.z * d.z;
  }
  // Horn's symmetric 4x4 from H.
  const tr = hxx + hyy + hzz;
  const n = [
    tr, hyz - hzy, hzx - hxz, hxy - hyx,
    hyz - hzy, hxx - hyy - hzz, hxy + hyx, hxz + hzx,
    hzx - hxz, hxy + hyx, -hxx + hyy - hzz, hyz + hzy,
    hxy - hyx, hxz + hzx, hyz + hzy, -hxx - hyy + hzz,
  ];
  const { values, vectors } = jacobiEigen4(n);
  let best = 0;
  for (let i = 1; i < 4; i++) if (values[i] > values[best]) best = i;
  const [w, x, y, z] = vectors[best];
  const norm = Math.sqrt(w * w + x * x + y * y + z * z) || 1;
  const qw = w / norm, qx = x / norm, qy = y / norm, qz = z / norm;
  const rotation: RigidTransform['rotation'] = [
    1 - 2 * (qy * qy + qz * qz), 2 * (qx * qy - qz * qw), 2 * (qx * qz + qy * qw),
    2 * (qx * qy + qz * qw), 1 - 2 * (qx * qx + qz * qz), 2 * (qy * qz - qx * qw),
    2 * (qx * qz - qy * qw), 2 * (qy * qz + qx * qw), 1 - 2 * (qx * qx + qy * qy),
  ];
  const applyRot = (p: Vec3): Vec3 => ({
    x: rotation[0] * p.x + rotation[1] * p.y + rotation[2] * p.z,
    y: rotation[3] * p.x + rotation[4] * p.y + rotation[5] * p.z,
    z: rotation[6] * p.x + rotation[7] * p.y + rotation[8] * p.z,
  });
  const rcs = applyRot(cs);
  const translation = { x: ct.x - rcs.x, y: ct.y - rcs.y, z: ct.z - rcs.z };
  let se = 0;
  for (let i = 0; i < source.length; i++) {
    const r = applyRot(source[i]);
    const dx = r.x + translation.x - target[i].x;
    const dy = r.y + translation.y - target[i].y;
    const dz = r.z + translation.z - target[i].z;
    se += dx * dx + dy * dy + dz * dz;
  }
  return { rotation, translation, rms: Math.sqrt(se / source.length) };
}

export function applyRigid(t: RigidTransform, p: Vec3): Vec3 {
  return {
    x: t.rotation[0] * p.x + t.rotation[1] * p.y + t.rotation[2] * p.z + t.translation.x,
    y: t.rotation[3] * p.x + t.rotation[4] * p.y + t.rotation[5] * p.z + t.translation.y,
    z: t.rotation[6] * p.x + t.rotation[7] * p.y + t.rotation[8] * p.z + t.translation.z,
  };
}

export interface Circle3 {
  center: Vec3;
  radius: number;
  /** Unit normal of the circle plane (zero vector when degenerate). */
  normal: Vec3;
}

/** Circumcircle of three points. Returns null for collinear/coincident
 *  inputs (no silent fallback radius). */
export function circumcircle(a: Vec3, b: Vec3, c: Vec3): Circle3 | null {
  const abx = b.x - a.x, aby = b.y - a.y, abz = b.z - a.z;
  const acx = c.x - a.x, acy = c.y - a.y, acz = c.z - a.z;
  const nx = aby * acz - abz * acy;
  const ny = abz * acx - abx * acz;
  const nz = abx * acy - aby * acx;
  const n2 = nx * nx + ny * ny + nz * nz;
  const lab2 = abx * abx + aby * aby + abz * abz;
  const lac2 = acx * acx + acy * acy + acz * acz;
  const scale = (lab2 + lac2) / 2 || 1;
  if (n2 <= 1e-12 * scale * scale) return null;
  const bcx = c.x - b.x, bcy = c.y - b.y, bcz = c.z - b.z;
  const lbc2 = bcx * bcx + bcy * bcy + bcz * bcz;
  const alpha = lbc2 * (lab2 + lac2 - lbc2);
  const beta = lac2 * (lab2 + lbc2 - lac2);
  const gamma = lab2 * (lac2 + lbc2 - lab2);
  const denom = alpha + beta + gamma || 1;
  const center = {
    x: (alpha * a.x + beta * b.x + gamma * c.x) / denom,
    y: (alpha * a.y + beta * b.y + gamma * c.y) / denom,
    z: (alpha * a.z + beta * b.z + gamma * c.z) / denom,
  };
  const dx = a.x - center.x, dy = a.y - center.y, dz = a.z - center.z;
  const nLen = Math.sqrt(n2) || 1;
  return {
    center,
    radius: Math.sqrt(dx * dx + dy * dy + dz * dz),
    normal: { x: nx / nLen, y: ny / nLen, z: nz / nLen },
  };
}

/** Vertex-sampled deviation (documented approximation, NOT true
 *  surface distance): for up to `cap` source vertices, nearest
 *  target-vertex Euclidean distance. Both clouds are strided so the total
 *  pair count stays bounded (no main-thread hang on dense targets);
 *  `capped` reports when sampling kicked in. Requires caller-side
 *  explicit alignment. */
export function sampledDeviation(
  source: ArrayLike<number>,
  target: ArrayLike<number>,
  cap = 1500,
): { distances: number[]; mean: number; max: number; sampled: number; capped: boolean } {
  const sCount = Math.floor(source.length / 3);
  const tCount = Math.floor(target.length / 3);
  // Pair budget keeps worst-case work bounded regardless of mesh density.
  const pairBudget = 2_000_000;
  const sStep = Math.max(1, Math.floor(sCount / Math.max(cap, 1)));
  const sampled = Math.ceil(sCount / sStep);
  const tStep = Math.max(1, Math.ceil((sampled * tCount) / pairBudget));
  const distances: number[] = [];
  let sum = 0;
  let max = 0;
  let n = 0;
  for (let i = 0; i < sCount; i += sStep) {
    const sx = source[i * 3], sy = source[i * 3 + 1], sz = source[i * 3 + 2];
    let best = Infinity;
    for (let j = 0; j < tCount; j += tStep) {
      const dx = sx - target[j * 3];
      const dy = sy - target[j * 3 + 1];
      const dz = sz - target[j * 3 + 2];
      const d2 = dx * dx + dy * dy + dz * dz;
      if (d2 < best) best = d2;
    }
    const d = Math.sqrt(best);
    distances.push(d);
    sum += d;
    if (d > max) max = d;
    n++;
  }
  return { distances, mean: n ? sum / n : 0, max, sampled: n, capped: sStep > 1 || tStep > 1 };
}
