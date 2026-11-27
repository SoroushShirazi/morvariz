// Unit tests for the procedural upper-first-molar mesh (marketing hero).
// Node-safe: pure geometry math, no renderer, no DOM.
import { describe, expect, it } from 'vitest';
import {
  DoubleSide,
  Mesh,
  MeshBasicMaterial,
  Raycaster,
  Vector3,
} from 'three';
import type { BufferAttribute } from 'three';
import { buildMolarGeometry } from './molarGeometry';

function positionAttr() {
  const geo = buildMolarGeometry();
  const pos = geo.getAttribute('position') as BufferAttribute;
  return { geo, pos };
}

describe('buildMolarGeometry', () => {
  it('returns an indexed BufferGeometry with position+normal attributes and a sane vertex count', () => {
    const { geo, pos } = positionAttr();
    expect(geo.index).not.toBeNull();
    expect(geo.getAttribute('position')).toBeDefined();
    expect(geo.getAttribute('normal')).toBeDefined();
    expect(pos.count).toBeGreaterThanOrEqual(1000);
    expect(pos.count).toBeLessThanOrEqual(16000);
    geo.dispose();
  });

  it('spans roots to crown in y and has sane x/z extents (crown wider than roots)', () => {
    const { geo, pos } = positionAttr();
    geo.computeBoundingBox();
    const bb = geo.boundingBox;
    expect(bb).not.toBeNull();

    // Shorter divergent roots (apices ~y -6.0) to crown v2 (cusp tips ~y 6-7).
    expect(bb!.min.y).toBeGreaterThanOrEqual(-6.6);
    expect(bb!.min.y).toBeLessThanOrEqual(-5.4);
    expect(bb!.max.y).toBeGreaterThanOrEqual(5.5);
    expect(bb!.max.y).toBeLessThanOrEqual(7);

    // x/z extents positive and sane for a molar ~7 units wide.
    const sizeX = bb!.max.x - bb!.min.x;
    const sizeZ = bb!.max.z - bb!.min.z;
    expect(sizeX).toBeGreaterThan(7);
    expect(sizeX).toBeLessThan(9);
    expect(sizeZ).toBeGreaterThan(5.5);
    expect(sizeZ).toBeLessThan(8);

    // Crown slice (|x| above y=2) wider than root slice (|x|,|z| below y=-8).
    let crownMaxX = 0;
    let rootMaxX = 0;
    let crownMaxZ = 0;
    let rootMaxZ = 0;
    for (let i = 0; i < pos.count; i++) {
      const x = Math.abs(pos.getX(i));
      const y = pos.getY(i);
      const z = Math.abs(pos.getZ(i));
      if (y > 2) {
        crownMaxX = Math.max(crownMaxX, x);
        crownMaxZ = Math.max(crownMaxZ, z);
      } else if (y < -5.5) {
        rootMaxX = Math.max(rootMaxX, x);
        rootMaxZ = Math.max(rootMaxZ, z);
      }
    }
    expect(crownMaxX).toBeGreaterThan(0);
    expect(rootMaxX).toBeGreaterThan(0);
    expect(crownMaxX).toBeGreaterThan(rootMaxX);
    // Divergent roots may splay a touch beyond the crown silhouette in z,
    // but never wildly: bounded splay instead of strict containment.
    expect(rootMaxZ).toBeLessThan(crownMaxZ + 0.5);
    geo.dispose();
  });

  it('contains no NaN or Infinity in the position array', () => {
    const { geo, pos } = positionAttr();
    const arr = pos.array as Float32Array;
    for (let i = 0; i < arr.length; i++) {
      expect(Number.isFinite(arr[i])).toBe(true);
    }
    geo.dispose();
  });

  it('is deterministic: two builds produce byte-identical position arrays', () => {
    const a = buildMolarGeometry();
    const b = buildMolarGeometry();
    const arrA = a.getAttribute('position').array as Float32Array;
    const arrB = b.getAttribute('position').array as Float32Array;
    expect(arrB.length).toBe(arrA.length);
    for (let i = 0; i < arrA.length; i++) {
      expect(arrB[i]).toBe(arrA[i]);
    }
    a.dispose();
    b.dispose();
  });

  it('has a triangle index buffer and a precomputed bounding sphere', () => {
    const { geo } = positionAttr();
    expect(geo.index).not.toBeNull();
    expect(geo.index!.count % 3).toBe(0);
    // buildMolarGeometry applies computeBoundingSphere before returning.
    expect(geo.boundingSphere).not.toBeNull();
    expect(Number.isFinite(geo.boundingSphere!.radius)).toBe(true);
    expect(geo.boundingSphere!.radius).toBeGreaterThan(0);
    geo.dispose();
  });

  it('uses outward winding: a headless ray from outside hits a front face first', () => {
    // Node-safe: Raycaster is pure math, no renderer or DOM needed.
    // DoubleSide disables backface culling so the nearest surface is returned
    // regardless of winding; the face normal itself still comes from the index
    // winding, so dot(normal, rayDir) < 0 holds iff the winding is outward.
    // (With the default FrontSide material this check would be vacuous: an
    // inverted mesh would simply cull its outer wall and report the far wall.)
    const { geo } = positionAttr();
    const origin = new Vector3(30, 4, 0);
    const target = new Vector3(0, 4, 0);
    const dir = target.clone().sub(origin).normalize();
    const raycaster = new Raycaster(origin, dir);
    const mesh = new Mesh(geo, new MeshBasicMaterial({ side: DoubleSide }));
    // Identity transform, so the object-space face normal equals world space.
    const hits = raycaster.intersectObject(mesh, false);
    expect(hits.length).toBeGreaterThan(0);
    const first = hits[0];
    expect(first.face).not.toBeNull();
    expect(first.face!.normal.dot(dir)).toBeLessThan(0);
    geo.dispose();
  });
});
