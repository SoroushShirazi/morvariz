// Procedural upper-first-molar mesh for the marketing hero. No external model,
// no download, no license surface: composes the v2 sculpted crown with three
// short tapered curved roots, so every render is identical (stable
// screenshots, no hydration-sensitive randomness).
//
// Anatomy encoded, honestly and abstractly — this is a stylized illustration,
// NOT a clinical model: do not use it for diagnosis, treatment planning, or
// patient communication:
//  - crown v2 occlusal detail (see molarCrown.ts): boxy superellipsoid base
//    with a flattened occlusal table, four main cusps plus a small
//    distolingual bump, central fossa, cross + secondary + supplemental
//    fissures, raised marginal ridges, cervical pinch, deterministic
//    micro-noise (bbox y ~0.9..8.44 before sculpt, cusp tips higher after),
//  - three shorter divergent roots (see molarRoots.ts): broad palatal,
//    mesiobuccal, distobuccal, apices ~y -8.5, longitudinal flutes, each
//    starting inside the crown so the union has no gaps.

import * as THREE from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { buildMolarCrown } from './molarCrown';
import { buildMolarRoots } from './molarRoots';

function composeMolar(crownSegmentsX: number, crownSegmentsY: number): THREE.BufferGeometry {
  const crown = buildMolarCrown(crownSegmentsX, crownSegmentsY);
  const roots = buildMolarRoots();
  const parts = [crown, ...roots];
  // Defensive: mergeGeometries requires identical attribute sets, and this
  // mesh is position-only downstream (normals are recomputed on the merged
  // geometry below). Strip anything a builder may have left behind.
  for (const part of parts) {
    for (const name of Object.keys(part.attributes)) {
      if (name !== 'position') part.deleteAttribute(name);
    }
  }
  const merged = mergeGeometries(parts, false) ?? parts[0];
  for (const part of parts) {
    if (part !== merged) part.dispose();
  }
  merged.computeVertexNormals();
  merged.computeBoundingSphere();
  return merged;
}

/** Authored-detail mesh (13.5k vertices). */
export function buildMolarGeometry(): THREE.BufferGeometry {
  return composeMolar(128, 96);
}

/**
 * Display proxy for the login stage, which renders `wireframe: true` (one
 * line per triangle edge). At the authored density those edges sit ~2 px
 * apart on screen and antialias into a solid white blob, hiding the tooth's
 * silhouette. 56x44 keeps a dense, reference-like lattice that still reads
 * strand-by-strand at stage scale (aided by the depth prepass and a slightly
 * lowered opacity), while the silhouette carries the same cusp/fossa/root
 * form.
 */
export function buildMolarWireGeometry(): THREE.BufferGeometry {
  return composeMolar(56, 44);
}
