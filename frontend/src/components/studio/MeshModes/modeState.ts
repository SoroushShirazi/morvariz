// ITEM 05 — Mesh Modes state machine, compatibility matrix, per-mode method table.
//
// Backing evidence (three 0.186.1, ModelViewport source):
//   * solid — MeshStandardMaterial({ metalness: 0.15, roughness: 0.55 }),
//     color follows the model (or white when vertex colors exist). Default.
//   * wireframe — the SAME material with `wireframe = true`, set in place on
//     every sync. No geometry copy, no second mesh, no z-fight possible.
//   * points — a viewport-owned CLONE of the position buffer rendered as
//     THREE.Points (PointsMaterial size 0.015, sizeAttenuation, vertexColors
//     when present). The parsed source buffer is never rewritten; the clone
//     is disposed on mode switch / model removal / unmount.
//   * normals — MeshNormalMaterial on the parsed normals (no geometry rewrite).
//   * density — viewport-owned colorized clone: per-vertex incident-face counts
//     normalized to [0,1], setHSL(0.66*(1-t)) blue→red. Strictly relative to
//     the single mesh, cached per geometry, disposed like the points clone.
//
// What the renderer does NOT have (so these stay config-only, never faked):
//   * solid+wireframe overlay — one material per mesh; a second pass would need
//     polygonOffset (Material.polygonOffset* exists in three, but the renderer
//     never enables it). Without the offset the overlay z-fights.
//   * flat/smooth switch — MeshStandardMaterial.flatShading exists in three,
//     but ModelViewport never sets it (always smooth) and this adapter must not
//     mutate viewport-owned materials. No geometry rewrite is ever a substitute.
//   * sampled normal arrows — no arrow helpers exist; whole-surface
//     MeshNormalMaterial is the supported normals path.
//   * sampled vertex markers — Points mode already shows actual positions; a
//     labelled sampled overlay needs renderer work (deterministic sampler lives
//     in metadata.ts for that future).
//   * face-orientation switch — materials never set `side` (three default
//     FrontSide, counter-clockwise front). Review-only facts; never a manifold
//     or watertightness proof.
//   * transparent — SUPPORTED via the existing per-model opacity field (every
//     material branch applies transparent/opacity). depthWrite/depthTest are
//     untouched by the renderer (defaults hold); the transparent pass is sorted
//     by the renderer. Hidden surfaces stay occluded — never an X-ray.

import type { RenderMode } from '../../../studio/ModelViewport';
import {
  INITIAL_MESH_MODE_STATE,
  MESH_MODE_IDS,
  type MeshExtensionId,
  type MeshModeId,
  type MeshModeModel,
  type MeshModeScope,
  type MeshModeState,
  type MeshModeVisuals,
  type MeshOverlayId,
} from './types';

export type MeshModeAction =
  | { type: 'SET_MODE'; mode: MeshModeId }
  | { type: 'SET_SCOPE'; scope: MeshModeScope }
  | { type: 'SET_ACTIVE_MODEL'; id: string | null }
  | { type: 'SET_TRANSPARENT'; on: boolean }
  | { type: 'SET_OPACITY'; opacity: number }
  | { type: 'TOGGLE_OVERLAY'; overlay: MeshOverlayId }
  | { type: 'RESET' }
  | { type: 'WIPE' };

/** Opacity floor mirrors the Studio slider (10%). Values outside 0.1..1 clamp;
 *  non-finite input falls back to opaque instead of poisoning state. */
export function clampOpacity(value: number): number {
  if (!Number.isFinite(value)) return 1;
  return Math.min(1, Math.max(0.1, value));
}

export function meshModeReducer(state: MeshModeState, action: MeshModeAction): MeshModeState {
  switch (action.type) {
    case 'SET_MODE':
      return { ...state, mode: action.mode };
    case 'SET_SCOPE':
      return { ...state, scope: action.scope };
    case 'SET_ACTIVE_MODEL':
      return { ...state, activeModelId: action.id };
    case 'SET_TRANSPARENT':
      return { ...state, transparent: action.on };
    case 'SET_OPACITY':
      return { ...state, opacity: clampOpacity(action.opacity) };
    case 'TOGGLE_OVERLAY':
      return {
        ...state,
        overlays: { ...state.overlays, [action.overlay]: !state.overlays[action.overlay] },
      };
    case 'RESET':
      // Keep the active model + scope (workspace context), drop visual choices.
      return { ...INITIAL_MESH_MODE_STATE, scope: state.scope, activeModelId: state.activeModelId };
    case 'WIPE':
      return { ...INITIAL_MESH_MODE_STATE };
  }
}

/**
 * Temporary-only scope key: any case or model-set change wipes mode state, so a
 * review choice can never leak into another case or persist into a record.
 * Order-independent (sorted ids), like the clipping scope key.
 */
export function meshModeScopeKey(caseId: string | null, modelIds: string[]): string {
  return `${caseId ?? 'local'}::${[...modelIds].sort().join(',')}`;
}

/** Per-mode method + limits (rendered as tooltips and the limits disclosure). */
export interface MeshModeMethod {
  method: string;
  limits: string;
}

export const MODE_METHOD: Record<MeshModeId, MeshModeMethod> = {
  solid: {
    method: 'Per-mesh MeshStandardMaterial (metalness 0.15, roughness 0.55). Restores the recorded visuals bit-for-bit.',
    limits: 'None — the default review surface.',
  },
  wireframe: {
    method: 'The same solid material with wireframe=true, set in place. No geometry copy, no second mesh.',
    limits: 'Depth cue only; hidden-line behavior is the renderer’s, not a section or a proof of structure.',
  },
  points: {
    method: 'Viewport-owned clone of the position buffer as THREE.Points (size 0.015, vertex colors when present). Source buffer untouched; clone disposed on switch.',
    limits: 'Fixed point size; sparse regions read as gaps, never as holes. Diagnostic overlays do not apply to point clouds.',
  },
  normals: {
    method: 'MeshNormalMaterial on the parsed normals. No geometry rewrite.',
    limits: 'Color encodes normal direction, not quality. Meaningless where the file carries no (or uncomputed) normals.',
  },
  density: {
    method: 'Viewport-owned colorized clone: per-vertex incident-face counts normalized to [0,1]; blue = sparse, red = dense.',
    limits: 'Strictly relative to this mesh — never a quality score, never comparable across models.',
  },
};

export interface MeshExtensionSpec {
  supported: boolean;
  method: string;
  limits: string;
  /** True when selecting it must clear every other extension (review-only lens). */
  exclusive: boolean;
}

export const EXTENSION_SPEC: Record<MeshExtensionId, MeshExtensionSpec> = {
  transparent: {
    supported: true,
    method: 'Existing per-model opacity field on the current base mode. depthWrite/depthTest untouched (three defaults); sorted transparent pass.',
    limits: 'Controlled opacity only. Hidden surfaces stay occluded — never an X-ray, never a depth peel.',
    exclusive: false,
  },
  'wireframe-overlay': {
    supported: false,
    method: 'Would need a second pass with polygonOffset (factor/units) over solid; the renderer owns one material per mesh.',
    limits: 'Unsupported today — without the offset the overlay z-fights. Shown disabled; never faked with a single wireframe flag.',
    exclusive: false,
  },
  'flat-shading': {
    supported: false,
    method: 'MeshStandardMaterial.flatShading exists in three 0.186.1, but the renderer never sets it and this adapter must not mutate viewport-owned materials.',
    limits: 'Unsupported wiring — not a missing flag. No geometry rewrite is ever an alternative.',
    exclusive: false,
  },
  'smooth-shading': {
    supported: true,
    method: 'Already the renderer default (flatShading=false on every solid material). Identical to Solid.',
    limits: 'None — descriptive entry so the matrix is explicit.',
    exclusive: false,
  },
  'normal-arrows': {
    supported: false,
    method: 'No sampled arrow helpers exist in the renderer; whole-surface MeshNormalMaterial is the supported normals path.',
    limits: 'Sampled arrows only if implemented and tested — they are neither. Shown disabled.',
    exclusive: false,
  },
  'vertex-markers': {
    supported: false,
    method: 'Points mode already shows actual positions. A labelled sampled-marker overlay needs renderer work (deterministic sampler ships in metadata.ts).',
    limits: 'No marker overlay today. When built, sampling must be deterministic and labelled as sampled.',
    exclusive: false,
  },
  'face-orientation': {
    supported: false,
    method: 'Review-only facts: materials never set side (three default FrontSide, counter-clockwise front). No culling control exists.',
    limits: 'Exclusive lens: shows winding/culling facts only, changes nothing rendered. Never a manifold or watertightness proof.',
    exclusive: true,
  },
};

/**
 * Compatibility matrix (explicit):
 *   solid+wireframe overlay — NOT composable (single material; see limits).
 *   transparent+wireframe — composable (opacity field is universal).
 *   normals/vertices overlays — boundary/degenerate compose with every
 *     Mesh-backed mode (solid, wireframe, normals, density); NOT with points
 *     (the renderer diagnostic effect requires THREE.Mesh; Points excluded).
 *   face-orientation — exclusive (changes nothing, pairs with nothing).
 */
export function canComposeOverlay(mode: MeshModeId, overlay: MeshOverlayId): boolean {
  void overlay;
  return mode !== 'points';
}

export function canComposeTransparent(mode: MeshModeId): boolean {
  void mode;
  return true;
}

export function isModeId(value: string): value is MeshModeId {
  return (MESH_MODE_IDS as readonly string[]).includes(value);
}

/**
 * Resolve the viewport patch for one model. Opacity is only overridden while
 * transparent is on; otherwise the model's own recorded opacity passes through
 * untouched (so a deliberate 50% onion-skin is never stomped by mode clicks).
 */
export function modePatchFor(
  state: MeshModeState,
  original: MeshModeVisuals,
): MeshModeVisuals {
  return {
    renderMode: state.mode,
    opacity: state.transparent ? clampOpacity(state.opacity) : original.opacity,
  };
}

/** Models in scope for a commit: per-model = the active model only (when it is
 *  listed); global = every listed model. Mirrors the existing Studio arch where
 *  renderMode/opacity already live per model. */
export function inScopeIds(
  state: MeshModeState,
  models: Pick<MeshModeModel, 'id'>[],
): string[] {
  if (state.scope === 'global') return models.map((m) => m.id);
  if (!state.activeModelId) return [];
  return models.some((m) => m.id === state.activeModelId) ? [state.activeModelId] : [];
}

/** Record originals once per model id (first patch wins; re-renders never
 *  overwrite the restore point). Returns a NEW map — no shared mutation. */
export function recordOriginals(
  models: MeshModeModel[],
  existing: ReadonlyMap<string, MeshModeVisuals> = new Map(),
): Map<string, MeshModeVisuals> {
  const next = new Map(existing);
  for (const m of models) {
    if (!next.has(m.id)) next.set(m.id, { renderMode: m.renderMode, opacity: m.opacity });
  }
  return next;
}

/**
 * Restore bit-for-bit from the record. Unknown ids pass through unchanged;
 * recorded ids return to EXACTLY the recorded renderMode + opacity.
 */
export function restoreOriginals(
  models: MeshModeModel[],
  originals: ReadonlyMap<string, MeshModeVisuals>,
): MeshModeModel[] {
  return models.map((m) => {
    const at = originals.get(m.id);
    if (!at) return m;
    if (m.renderMode === at.renderMode && m.opacity === at.opacity) return m;
    return { ...m, renderMode: at.renderMode as RenderMode, opacity: at.opacity };
  });
}

/**
 * Apply the mode commit to in-scope models. Out-of-scope models pass through
 * untouched (same reference). Repeated switching allocates fresh patch objects
 * but retains no buffers — leak-free by construction (no three.js here).
 */
export function applyModeCommit(
  models: MeshModeModel[],
  state: MeshModeState,
): MeshModeModel[] {
  const scope = new Set(inScopeIds(state, models));
  if (scope.size === 0) return models;
  return models.map((m) => {
    if (!scope.has(m.id)) return m;
    const patch = modePatchFor(state, m);
    if (m.renderMode === patch.renderMode && m.opacity === patch.opacity) return m;
    return { ...m, renderMode: patch.renderMode, opacity: patch.opacity };
  });
}
