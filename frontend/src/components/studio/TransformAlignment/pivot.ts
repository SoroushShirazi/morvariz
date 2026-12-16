// ITEM 09 — pivot resolution (pure, no DOM, no three.js).
//
// Pivots: 'origin' | 'center' | 'bbox' | 'user'.
//   * origin — mesh-local (0,0,0). Rotation/translate about the authored origin.
//   * center — centroid of the sampled point cloud (recalculated from state).
//   * bbox   — axis-aligned bounding-box center (recalculated from state).
//   * user   — explicit operator point (model space); never invented.
//
// No-jump guarantee: changing the pivot NEVER moves the rendered mesh.
// resolvePivot returns the pivot point; pivotPreservingOffset computes the
// position compensation Δt = p_new − p_old applied to the object position so
// the world appearance is bit-identical. No silent mesh rewrite: the geometry
// buffer is never touched — only the object position compensates.

import type { TA_Pivot, TA_Vec3 } from './types';
import { isFiniteVec } from './transformMath';

export interface TA_Bounds {
  min: TA_Vec3;
  max: TA_Vec3;
}

function centroidOf(points: TA_Vec3[]): TA_Vec3 | null {
  if (points.length === 0) return null;
  let x = 0, y = 0, z = 0;
  for (const p of points) {
    if (!isFiniteVec(p)) return null;
    x += p.x; y += p.y; z += p.z;
  }
  return { x: x / points.length, y: y / points.length, z: z / points.length };
}

/** Resolve a pivot to a model-space point. Null when unresolvable
 *  (empty cloud, bad user point, bad bounds) — the caller keeps the old
 *  pivot instead of jumping. */
export function resolvePivot(
  pivot: TA_Pivot,
  args: { bounds: TA_Bounds | null; sample: TA_Vec3[] },
): TA_Vec3 | null {
  switch (pivot.kind) {
    case 'origin':
      return { x: 0, y: 0, z: 0 };
    case 'center':
      return centroidOf(args.sample);
    case 'bbox': {
      const b = args.bounds;
      if (!b || !isFiniteVec(b.min) || !isFiniteVec(b.max)) return null;
      if (b.min.x > b.max.x || b.min.y > b.max.y || b.min.z > b.max.z) return null;
      return {
        x: (b.min.x + b.max.x) / 2,
        y: (b.min.y + b.max.y) / 2,
        z: (b.min.z + b.max.z) / 2,
      };
    }
    case 'user':
      return pivot.point && isFiniteVec(pivot.point) ? { ...pivot.point } : null;
  }
}

/** Position compensation so a pivot switch does not move the mesh:
 *  newPosition = oldPosition + (newPivot − oldPivot) in the same space.
 *  (Rotation about the pivot is applied by the renderer around the pivot
 *  point; the stored position shifts by exactly the pivot delta.) */
export function pivotPreservingOffset(oldPivot: TA_Vec3, newPivot: TA_Vec3): TA_Vec3 | null {
  if (!isFiniteVec(oldPivot) || !isFiniteVec(newPivot)) return null;
  return {
    x: newPivot.x - oldPivot.x,
    y: newPivot.y - oldPivot.y,
    z: newPivot.z - oldPivot.z,
  };
}
