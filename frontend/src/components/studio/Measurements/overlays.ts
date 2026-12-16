// ITEM 07 — overlays config (pure; no DOM, no three.js).
//
// Which decorations exist, where they attach, and how they behave under the
// other studio systems. The renderer owns the scene; this file is the config
// the host passes through to ModelViewport props + label styling.

import type { MeasureVec3, ReferenceFrame } from './types';

export type OverlayKind = 'segment' | 'pending-segment' | 'marker' | 'pending-marker' | 'label';

export interface OverlayStyle {
  kind: OverlayKind;
  /** Saved overlays are solid; pending previews are dashed/smaller. */
  preview: boolean;
  selected: boolean;
  stale: boolean;
}

export interface OverlaySpec {
  /** Stable overlay id (measurement id + segment index, or `pending-*`). */
  id: string;
  kind: OverlayKind;
  a: MeasureVec3;
  b: MeasureVec3 | null;
  frame: ReferenceFrame;
  style: OverlayStyle;
}

/** Build overlay specs from saved measurements + pending points. Pure. */
export function buildOverlays(
  saved: { id: string; anchors: { local: MeasureVec3 }[]; visible: boolean; stale: boolean }[],
  pending: MeasureVec3[],
  selectedId: string | null,
): OverlaySpec[] {
  const out: OverlaySpec[] = [];
  for (const m of saved) {
    if (!m.visible) continue;
    const pts = m.anchors.map((a) => a.local);
    for (let i = 0; i + 1 < pts.length; i++) {
      out.push({
        id: `${m.id}-s${i}`,
        kind: 'segment',
        a: pts[i],
        b: pts[i + 1],
        frame: 'mesh-local',
        style: { kind: 'segment', preview: false, selected: m.id === selectedId, stale: m.stale },
      });
    }
    if (pts.length === 1) {
      out.push({
        id: `${m.id}-m0`, kind: 'marker', a: pts[0], b: null, frame: 'mesh-local',
        style: { kind: 'marker', preview: false, selected: m.id === selectedId, stale: m.stale },
      });
    }
  }
  pending.forEach((p, i) => {
    out.push({
      id: `pending-m${i}`, kind: 'pending-marker', a: p, b: null, frame: 'mesh-local',
      style: { kind: 'pending-marker', preview: true, selected: false, stale: false },
    });
    if (i > 0) {
      out.push({
        id: `pending-s${i - 1}`, kind: 'pending-segment', a: pending[i - 1], b: p, frame: 'mesh-local',
        style: { kind: 'pending-segment', preview: true, selected: false, stale: false },
      });
    }
  });
  return out;
}

/** Overlay placement rules (declared, renderer-enforced by the host):
 *  segments + markers render as children of the overlay-model mesh, so
 *  explode offsets and model transforms move them along; they are never
 *  raycastable and never selectable as teeth (Item02); clipping hides them
 *  visually with the mesh but never rewrites anchors (Item04). */
export const OVERLAY_PLACEMENT = 'children-of-overlay-mesh' as const;

/** Maximum pending points for the polyline tool (STEP A: bounded chain). */
export const MAX_CHAIN_POINTS = 24;
