// Temporary explode guides + labels (three.js artefacts, fully disposable).
//
// Ownership contract (ModelViewport scene ownership):
//   * Built objects are returned to the caller, which adds them as CHILDREN of
//     the exploded model's mesh (local space) — never reparented, never moved
//     to the scene root — so measure/pin anchoring is untouched.
//   * Per-model materials are never touched; guide/label materials are created
//     here and released via `dispose()` (idempotent). No shared module-level
//     materials, no leaks, no second renderer.
//   * Camera is never touched.
//
// Local-space geometry: a guide is the trail from the assembled origin to the
// exploded position. Because the guide is a child of the mesh, the trail is
// static in local space: from `-offset` (where the origin was) to `(0,0,0)`.

import * as THREE from 'three';
import type { ExplodeVec3 } from './types';

export const EXPLODE_GUIDE_TAG = 'explodeGuide';

export interface ExplodeGuideSpec {
  /** Absolute offset vector applied to this model (scene units). */
  offset: ExplodeVec3;
}

export interface ExplodeGuideObjects {
  object: THREE.Group;
  dispose: () => void;
}

const GUIDE_COLOR = 0x59d0ff;
const LABEL_BG = 'rgba(12, 18, 24, 0.88)';
const LABEL_FG = '#eef3fa';

function tag<T extends THREE.Object3D>(o: T): T {
  o.userData[EXPLODE_GUIDE_TAG] = true;
  return o;
}

/**
 * Trail line for one exploded model. Empty (no objects) when the offset is
 * ~zero — nothing to trail. The caller adds `object` to the model mesh.
 */
export function buildExplodeGuide(spec: ExplodeGuideSpec): ExplodeGuideObjects {
  const group = tag(new THREE.Group());
  const disposables: { dispose: () => void }[] = [];
  const dispose = () => {
    group.clear();
    for (const d of disposables.splice(0)) {
      try {
        d.dispose();
      } catch {
        /* already released */
      }
    }
  };

  const len = Math.hypot(spec.offset.x, spec.offset.y, spec.offset.z);
  if (!Number.isFinite(len) || len < 1e-9) return { object: group, dispose };

  const geometry = new THREE.BufferGeometry().setFromPoints([
    new THREE.Vector3(-spec.offset.x, -spec.offset.y, -spec.offset.z),
    new THREE.Vector3(0, 0, 0),
  ]);
  const material = new THREE.LineBasicMaterial({
    color: GUIDE_COLOR,
    transparent: true,
    opacity: 0.85,
    depthTest: true,
    depthWrite: false,
  });
  disposables.push(geometry, material);
  const line = tag(new THREE.Line(geometry, material));
  group.add(line);

  const dotGeometry = new THREE.SphereGeometry(1, 8, 8);
  const dotMaterial = new THREE.MeshBasicMaterial({
    color: GUIDE_COLOR,
    transparent: true,
    opacity: 0.9,
    depthTest: true,
    depthWrite: false,
  });
  disposables.push(dotGeometry, dotMaterial);
  const dot = tag(new THREE.Mesh(dotGeometry, dotMaterial));
  // Radius relative to the trail so the marker reads at any model scale.
  dot.scale.setScalar(Math.max(len * 0.012, 1e-4));
  dot.position.set(-spec.offset.x, -spec.offset.y, -spec.offset.z);
  group.add(dot);

  return { object: group, dispose };
}

export interface ExplodeLabelSpec {
  /** Offset length in model units (honest unit; never claimed as mm). */
  distance: number;
  /** Localized unit caption (e.g. `t.modelUnits`), rendered LTR. */
  unit: string;
  /** World size of the model, used to scale the sprite legibly. */
  worldSize: number;
}

/**
 * Distance sprite for one exploded model. Canvas texture + sprite material
 * are owned by the returned handle and released via `dispose()`. Numbers
 * render LTR (`direction: ltr`, tabular figures); the unit caption is passed
 * in localized by the caller.
 */
export function buildExplodeLabel(spec: ExplodeLabelSpec): ExplodeGuideObjects {
  const group = tag(new THREE.Group());
  const disposables: { dispose: () => void }[] = [];
  const dispose = () => {
    group.clear();
    for (const d of disposables.splice(0)) {
      try {
        d.dispose();
      } catch {
        /* already released */
      }
    }
  };

  if (!Number.isFinite(spec.distance) || spec.distance < 1e-9) return { object: group, dispose };

  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 72;
  const ctx = canvas.getContext('2d');
  if (!ctx) return { object: group, dispose };
  ctx.direction = 'ltr';
  ctx.fillStyle = LABEL_BG;
  ctx.beginPath();
  ctx.roundRect(0, 0, canvas.width, canvas.height, 14);
  ctx.fill();
  ctx.strokeStyle = 'rgba(89, 208, 255, 0.65)';
  ctx.lineWidth = 2;
  ctx.stroke();
  ctx.fillStyle = LABEL_FG;
  ctx.font = '600 30px "Cascadia Mono", Consolas, monospace';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(`${spec.distance.toFixed(2)} ${spec.unit}`, canvas.width / 2, canvas.height / 2 + 1);

  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  const material = new THREE.SpriteMaterial({ map: texture, depthTest: false, depthWrite: false });
  disposables.push(texture, material);
  const sprite = tag(new THREE.Sprite(material));
  const h = Math.max(spec.worldSize * 0.09, 1e-3);
  sprite.scale.set(h * (canvas.width / canvas.height), h, 1);
  // Float above the exploded model so it never z-fights the surface.
  sprite.position.set(0, Math.max(spec.worldSize * 0.08, 1e-3), 0);
  sprite.renderOrder = 30;
  group.add(sprite);

  return { object: group, dispose };
}

/** Remove only explode artefacts from a mesh (measure/pin overlays untouched). */
export function clearExplodeGuides(mesh: THREE.Object3D): void {
  const doomed: THREE.Object3D[] = [];
  mesh.traverse((o) => {
    if (o !== mesh && o.userData?.[EXPLODE_GUIDE_TAG] === true) doomed.push(o);
  });
  for (const o of doomed) {
    const parent = o.parent;
    if (parent) parent.remove(o);
    o.traverse((n) => {
      const g = (n as THREE.Mesh).geometry as THREE.BufferGeometry | undefined;
      g?.dispose?.();
      const m = (n as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
      if (Array.isArray(m)) m.forEach((x) => x.dispose());
      else m?.dispose();
    });
  }
}
