// ITEM 05 — Mesh Modes shared types (state only; no rendering, no three.js).
//
// The Studio renderer (ModelViewport) owns exactly five base modes; this module
// never invents a sixth. Everything beyond those five is an *extension spec*
// (transparent compositing, overlay/second-pass ideas, shading flags,
// sampled markers, culling review) with an explicit supported flag so the UI
// can show an honest disabled state instead of faking a render path.

import type { RenderMode } from '../../../studio/ModelViewport';

/** Renderer-backed base modes — 1:1 with ModelViewport `RenderMode`. */
export type MeshModeId = RenderMode;

export const MESH_MODE_IDS: readonly MeshModeId[] = [
  'solid',
  'wireframe',
  'points',
  'normals',
  'density',
];

/** Scope follows the existing Studio architecture: Studio stores `renderMode`
 *  per model, so per-model is native and global is a fan-out to every model. */
export type MeshModeScope = 'per-model' | 'global';

/** Diagnostic overlays that map to existing ModelViewport props. */
export type MeshOverlayId = 'boundary' | 'degenerate';

/**
 * Extended affordances beyond the five base modes. `supported: false` means
 * the current renderer has no such path and the UI must present the entry
 * disabled with its reason — never render something else and label it as this.
 */
export type MeshExtensionId =
  | 'transparent'
  | 'wireframe-overlay'
  | 'flat-shading'
  | 'smooth-shading'
  | 'normal-arrows'
  | 'vertex-markers'
  | 'face-orientation';

/** Minimal model shape the adapter patches (subset of Studio's LoadedModel). */
export interface MeshModeModel {
  id: string;
  renderMode: RenderMode;
  opacity: number;
}

export interface MeshModeVisuals {
  renderMode: RenderMode;
  opacity: number;
}

export interface MeshModeState {
  mode: MeshModeId;
  scope: MeshModeScope;
  /** Active model for per-model scope (null = none selected yet). */
  activeModelId: string | null;
  /** Transparent compositing switch; opacity slider applies only when on. */
  transparent: boolean;
  /** 0.1..1 while transparent is on (Studio slider parity: 10..100%). */
  opacity: number;
  overlays: Record<MeshOverlayId, boolean>;
}

export const INITIAL_MESH_MODE_STATE: MeshModeState = {
  mode: 'solid',
  scope: 'per-model',
  activeModelId: null,
  transparent: false,
  opacity: 1,
  overlays: { boundary: false, degenerate: false },
};
