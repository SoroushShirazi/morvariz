// Batch79: deterministic geometry/alignment tests on synthetic data.
// No rendering, no three.js runtime (meshAnalysis is duck-typed).
import { describe, expect, it } from 'vitest';
import {
  analyzeMesh,
  angleAt,
  BOUNDARY_EDGE_VERTEX_CAP,
  chainLength,
  closedVolume,
  connectedComponents,
  faceArea,
  shellCount,
  totalArea,
} from './meshAnalysis';
import { applyRigid, circumcircle, kabsch, sampledDeviation } from './alignment';

function fakeGeometry(positions: number[], index?: number[]) {
  const pos = {
    count: positions.length / 3,
    getX: (i: number) => positions[i * 3],
    getY: (i: number) => positions[i * 3 + 1],
    getZ: (i: number) => positions[i * 3 + 2],
  };
  return {
    getAttribute: (name: string) => (name === 'position' ? pos : undefined),
    getIndex: () => (index ? { array: index } : null),
  } as never;
}

describe('angleAt', () => {
  it('measures a right angle', () => {
    expect(angleAt({ x: 1, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 0, y: 1, z: 0 })).toBeCloseTo(90, 9);
  });
  it('measures an equilateral angle', () => {
    expect(angleAt({ x: 1, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 0.5, y: Math.sqrt(3) / 2, z: 0 })).toBeCloseTo(60, 9);
  });
  it('returns 0 for zero-length arms', () => {
    expect(angleAt({ x: 0, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 })).toBe(0);
  });
});

describe('chainLength', () => {
  it('sums segments', () => {
    expect(chainLength([
      { x: 0, y: 0, z: 0 }, { x: 3, y: 4, z: 0 }, { x: 3, y: 4, z: 12 },
    ])).toBeCloseTo(17, 9);
  });
  it('is 0 for fewer than two points', () => {
    expect(chainLength([])).toBe(0);
    expect(chainLength([{ x: 1, y: 2, z: 3 }])).toBe(0);
  });
});

describe('faceArea', () => {
  it('is 0.5 for a unit right triangle', () => {
    const pos = {
      getX: (i: number) => [0, 1, 0][i],
      getY: (i: number) => [0, 0, 1][i],
      getZ: () => 0,
    };
    expect(faceArea(pos, 0, 1, 2)).toBeCloseTo(0.5, 12);
  });
});

describe('analyzeMesh', () => {
  it('welds duplicated non-indexed vertices (STL-style) for boundary/shell analysis', () => {
    // Unit tetrahedron expanded to 4 non-indexed triangles: every corner has a
    // unique vertex index but shared positions must weld into a closed surface.
    const tetra = [
      [0, 0, 0], [1, 0, 0], [0, 1, 0], [0, 0, 1],
    ];
    const faces = [[0, 2, 1], [0, 1, 3], [0, 3, 2], [1, 2, 3]];
    const positions: number[] = [];
    for (const face of faces) for (const idx of face) positions.push(...tetra[idx]);
    const g = fakeGeometry(positions);
    const d = analyzeMesh(g);
    expect(d.triangles).toBe(4);
    expect(d.vertices).toBe(12);
    expect(d.boundaryEdges).toBe(0);
    expect(d.boundaryEdgeList).toEqual([]);
  });
  it('counts a closed tetrahedron with no boundary', () => {
    const g = fakeGeometry(
      [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1],
      [0, 2, 1, 0, 1, 3, 0, 3, 2, 1, 2, 3],
    );
    const d = analyzeMesh(g);
    expect(d.triangles).toBe(4);
    expect(d.vertices).toBe(4);
    expect(d.degenerate).toBe(0);
    expect(d.boundaryEdges).toBe(0);
  });
  it('flags a collapsed face and an open edge', () => {
    const g = fakeGeometry(
      [0, 0, 0, 1, 0, 0, 0, 1, 0, 5, 5, 5, 6, 6, 6],
      [0, 1, 2, 3, 3, 4],
    );
    const d = analyzeMesh(g);
    expect(d.degenerate).toBe(1);
    expect(d.degenerateFaces).toEqual([1]);
    // Open triangle: 3 boundary edges (the collapsed face's surviving edge
    // is used twice, so it is not a boundary).
    expect(d.boundaryEdges).toBe(3);
    expect(d.boundaryEdgeList).toHaveLength(3);
  });
});

describe('connectedComponents', () => {
  it('splits two disjoint triangles', () => {
    const r = connectedComponents(2, (f) => (f === 0 ? [0, 1, 2] : [3, 4, 5]));
    expect(r.count).toBe(2);
    expect(r.sizes).toEqual([1, 1]);
  });
  it('joins faces sharing a vertex', () => {
    const r = connectedComponents(2, () => [0, 1, 2]);
    expect(r.count).toBe(1);
    expect(r.sizes).toEqual([2]);
  });
});

describe('totalArea / closedVolume / shellCount', () => {
  // Unit cube, corner at origin: 8 vertices, 12 faces (outward winding).
  const cube: number[] = [0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0, 0, 0, 1, 1, 0, 1, 1, 1, 1, 0, 1, 1];
  const cubeFaces: [number, number, number][] = [
    [0, 1, 2], [0, 2, 3], // z=0
    [4, 6, 5], [4, 7, 6], // z=1
    [0, 4, 5], [0, 5, 1], // y=0
    [3, 2, 6], [3, 6, 7], // y=1
    [0, 3, 7], [0, 7, 4], // x=0
    [1, 5, 6], [1, 6, 2], // x=1
  ];
  const posOf = (p: number[]) => ({
    count: p.length / 3,
    getX: (i: number) => p[i * 3],
    getY: (i: number) => p[i * 3 + 1],
    getZ: (i: number) => p[i * 3 + 2],
  });
  const at = (f: number): [number, number, number] => cubeFaces[f];

  it('measures a unit cube: area 6, volume 1, one shell, watertight', () => {
    expect(totalArea(posOf(cube), cubeFaces.length, at)).toBeCloseTo(6, 9);
    expect(closedVolume(posOf(cube), cubeFaces.length, at)).toBeCloseTo(1, 9);
    expect(shellCount(cubeFaces.length, at)).toBe(1);
    const d = analyzeMesh(fakeGeometry(cube, cubeFaces.flat()));
    expect(d.boundaryEdges).toBe(0);
    expect(d.degenerate).toBe(0);
  });

  it('counts two disjoint cubes as two shells with doubled area/volume', () => {
    const shifted = cube.map((v, i) => (i % 3 === 0 ? v + 10 : v));
    const both = [...cube, ...shifted];
    const faces2 = [...cubeFaces, ...cubeFaces.map(([a, b, c]): [number, number, number] => [a + 8, b + 8, c + 8])];
    const pos = posOf(both);
    const at2 = (f: number): [number, number, number] => faces2[f];
    expect(shellCount(faces2.length, at2)).toBe(2);
    expect(totalArea(pos, faces2.length, at2)).toBeCloseTo(12, 9);
    expect(closedVolume(pos, faces2.length, at2)).toBeCloseTo(2, 9);
  });

  it('flags an open triangle as boundary (volume not meaningful)', () => {
    const tri = [0, 0, 0, 1, 0, 0, 0, 1, 0];
    const d = analyzeMesh(fakeGeometry(tri));
    expect(d.triangles).toBe(1);
    expect(d.boundaryEdges).toBe(3);
    expect(totalArea(posOf(tri), 1, () => [0, 1, 2])).toBeCloseTo(0.5, 9);
  });
});

describe('kabsch', () => {
  const src = [
    { x: 1, y: 2, z: 3 }, { x: -1, y: 0, z: 2 }, { x: 0, y: -2, z: 1 }, { x: 2, y: 1, z: -1 },
  ];
  it('recovers identity with zero residual', () => {
    const t = kabsch(src, src.map((p) => ({ ...p })));
    expect(t).not.toBeNull();
    expect(t!.rms).toBeCloseTo(0, 9);
    expect(t!.rotation[0]).toBeCloseTo(1, 9);
    expect(t!.translation.x).toBeCloseTo(0, 9);
  });
  it('recovers a 90° Z rotation plus translation', () => {
    const dst = src.map((p) => ({ x: -p.y + 5, y: p.x - 2, z: p.z + 1 }));
    const t = kabsch(src, dst);
    expect(t).not.toBeNull();
    expect(t!.rms).toBeCloseTo(0, 6);
    for (const p of src) {
      const r = applyRigid(t!, p);
      const want = { x: -p.y + 5, y: p.x - 2, z: p.z + 1 };
      expect(r.x).toBeCloseTo(want.x, 6);
      expect(r.y).toBeCloseTo(want.y, 6);
      expect(r.z).toBeCloseTo(want.z, 6);
    }
  });
  it('rejects collinear and tiny inputs', () => {
    const line = [{ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, { x: 2, y: 0, z: 0 }];
    expect(kabsch(line, line)).toBeNull();
    expect(kabsch(src.slice(0, 2), src.slice(0, 2))).toBeNull();
  });
});

describe('circumcircle', () => {
  it('finds the unit circle', () => {
    const c = circumcircle({ x: 1, y: 0, z: 0 }, { x: 0, y: 1, z: 0 }, { x: -1, y: 0, z: 0 });
    expect(c).not.toBeNull();
    expect(c!.center.x).toBeCloseTo(0, 9);
    expect(c!.center.y).toBeCloseTo(0, 9);
    expect(c!.radius).toBeCloseTo(1, 9);
  });
  it('rejects collinear points', () => {
    expect(circumcircle({ x: 0, y: 0, z: 0 }, { x: 1, y: 0, z: 0 }, { x: 2, y: 0, z: 0 })).toBeNull();
  });
  it('rejects duplicated points', () => {
    expect(circumcircle({ x: 1, y: 1, z: 1 }, { x: 1, y: 1, z: 1 }, { x: 0, y: 1, z: 0 })).toBeNull();
  });
});

describe('faceArea edge cases', () => {
  it('is 0 for a collinear triple', () => {
    const pos = {
      getX: (i: number) => [0, 1, 2][i],
      getY: () => 0,
      getZ: () => 0,
    };
    expect(faceArea(pos, 0, 1, 2)).toBe(0);
  });
});

describe('analyzeMesh edge cases', () => {
  it('handles missing position attribute', () => {
    const g = { getAttribute: () => undefined, getIndex: () => null } as never;
    const d = analyzeMesh(g);
    expect(d.triangles).toBe(0);
    expect(d.vertices).toBe(0);
    expect(d.degenerate).toBe(0);
    expect(d.boundaryEdges).toBeNull();
  });
});

describe('connectedComponents edge cases', () => {
  it('is empty for zero faces', () => {
    const r = connectedComponents(0, () => [0, 0, 0]);
    expect(r.count).toBe(0);
    expect(r.sizes).toEqual([]);
  });
});

describe('sampledDeviation edge cases', () => {
  it('is empty for empty clouds', () => {
    const r = sampledDeviation([], []);
    expect(r.mean).toBe(0);
    expect(r.max).toBe(0);
    expect(r.sampled).toBe(0);
    expect(r.capped).toBe(false);
  });
  it('reports capped when striding kicks in', () => {
    const big = new Array(4000 * 3).fill(0);
    const r = sampledDeviation(big, [0, 0, 0, 1, 1, 1], 1500);
    expect(r.capped).toBe(true);
    expect(r.sampled).toBeLessThanOrEqual(2000);
  });
  it('strides dense targets to bound pairs', () => {
    const src = new Array(100 * 3).fill(0);
    const dense = new Array(100000 * 3).fill(5);
    const r = sampledDeviation(src, dense, 1500);
    expect(r.capped).toBe(true);
    expect(r.distances).toHaveLength(100);
    expect(r.mean).toBeGreaterThan(0);
  });
});

describe('kabsch large coordinates', () => {
  it('recovers translation at 1e6 scale', () => {
    const src = [
      { x: 1e6 + 1, y: 2, z: 3 }, { x: 1e6 - 1, y: 0, z: 2 },
      { x: 1e6, y: -2, z: 1 }, { x: 1e6 + 2, y: 1, z: -1 },
    ];
    const dst = src.map((p) => ({ x: p.x + 10, y: p.y - 5, z: p.z + 2 }));
    const t = kabsch(src, dst);
    expect(t).not.toBeNull();
    expect(t!.translation.x).toBeCloseTo(10, 3);
    expect(t!.translation.y).toBeCloseTo(-5, 3);
    expect(t!.translation.z).toBeCloseTo(2, 3);
  });
});

describe('angleAt obtuse', () => {
  it('measures 120 degrees', () => {
    // b at origin, arms to (1,0) and (cos120, sin120).
    expect(angleAt({ x: 1, y: 0, z: 0 }, { x: 0, y: 0, z: 0 }, { x: -0.5, y: Math.sqrt(3) / 2, z: 0 })).toBeCloseTo(120, 9);
  });
});

describe('sampledDeviation', () => {
  it('is zero for identical clouds', () => {
    const a = [0, 0, 0, 1, 0, 0, 0, 1, 0];
    const r = sampledDeviation(a, a);
    expect(r.mean).toBeCloseTo(0, 12);
    expect(r.max).toBeCloseTo(0, 12);
  });
  it('measures a uniform shift', () => {
    const a = [0, 0, 0, 1, 0, 0];
    const b = [0, 0, 2, 1, 0, 2];
    const r = sampledDeviation(a, b);
    expect(r.mean).toBeCloseTo(2, 9);
  });
});

describe('boundary cap', () => {
  it('is a positive safety bound', () => {
    expect(BOUNDARY_EDGE_VERTEX_CAP).toBeGreaterThan(0);
  });
});
