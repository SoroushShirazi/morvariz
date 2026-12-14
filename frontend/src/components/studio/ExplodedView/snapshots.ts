// Original-transform snapshots: exact capture and exact restore.
//
// Reversibility proof: `takeTransformSnapshots` deep-copies every field the
// viewport writes (position, yaw/pitch, full quaternion when present, uniform
// scale, locked, visible). `restoreTransforms` returns patches that put every
// field back bit-for-bit — quaternion and scale included. Offsets are always
// added to the snapshot base via `applyOffsetsToSnapshots`, never to the live
// position, so repeated enter/exit accumulates nothing.

import type { ExplodeVec3, TransformSnapshot } from './types';

/** Structural minimum the snapshot/restore helpers need per model. Matches
 *  Studio `LoadedModel` and viewport `ViewportModel` fields by name. */
export interface SnapshotSource {
  id: string;
  position: ExplodeVec3;
  rotationY: number;
  rotationX: number;
  /** Uniform scene scale (`scaleFactor` in Studio, `scale` in the viewport). */
  scale?: number;
  quaternion?: [number, number, number, number];
  locked?: boolean;
  visible: boolean;
}

function cleanNumber(v: number, fallback: number): number {
  return Number.isFinite(v) ? v : fallback;
}

function cleanQuaternion(
  q: [number, number, number, number] | undefined,
): [number, number, number, number] | null {
  if (!q) return null;
  if (q.length !== 4 || !q.every((c) => Number.isFinite(c))) return null;
  return [q[0], q[1], q[2], q[3]];
}

export function takeTransformSnapshots(models: SnapshotSource[]): Record<string, TransformSnapshot> {
  const out: Record<string, TransformSnapshot> = {};
  for (const m of models) {
    out[m.id] = {
      position: {
        x: cleanNumber(m.position.x, 0),
        y: cleanNumber(m.position.y, 0),
        z: cleanNumber(m.position.z, 0),
      },
      rotationY: cleanNumber(m.rotationY, 0),
      rotationX: cleanNumber(m.rotationX, 0),
      scale: m.scale === undefined ? 1 : cleanNumber(m.scale, 1),
      quaternion: cleanQuaternion(m.quaternion),
      locked: m.locked ?? false,
      visible: m.visible,
    };
  }
  return out;
}

/**
 * Exploded positions = snapshot base + absolute offset vector. Models missing
 * from the snapshot (added mid-session) are skipped — they stay assembled
 * rather than jumping from an unknown base.
 */
export function applyOffsetsToSnapshots(
  snapshots: Record<string, TransformSnapshot>,
  offsets: Record<string, ExplodeVec3>,
): Record<string, ExplodeVec3> {
  const out: Record<string, ExplodeVec3> = {};
  for (const [id, off] of Object.entries(offsets)) {
    const base = snapshots[id];
    if (!base) continue;
    const x = base.position.x + (Number.isFinite(off.x) ? off.x : 0);
    const y = base.position.y + (Number.isFinite(off.y) ? off.y : 0);
    const z = base.position.z + (Number.isFinite(off.z) ? off.z : 0);
    out[id] = { x, y, z };
  }
  return out;
}

/** Exact restore patch per model id: every snapshotted field, deep-copied. */
export interface RestorePatch {
  position: ExplodeVec3;
  rotationY: number;
  rotationX: number;
  scale: number;
  quaternion: [number, number, number, number] | null;
  locked: boolean;
  visible: boolean;
}

export function restoreTransforms(
  snapshots: Record<string, TransformSnapshot>,
): Record<string, RestorePatch> {
  const out: Record<string, RestorePatch> = {};
  for (const [id, s] of Object.entries(snapshots)) {
    out[id] = {
      position: { x: s.position.x, y: s.position.y, z: s.position.z },
      rotationY: s.rotationY,
      rotationX: s.rotationX,
      scale: s.scale,
      quaternion: s.quaternion ? [s.quaternion[0], s.quaternion[1], s.quaternion[2], s.quaternion[3]] : null,
      locked: s.locked,
      visible: s.visible,
    };
  }
  return out;
}
