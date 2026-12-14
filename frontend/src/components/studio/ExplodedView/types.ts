// ITEM 03 — Exploded View (STEP B/C+D frontend). Owner-only writes.
//
// Temporary, non-destructive visualization: whole loaded files (upper / lower /
// die / wax-up, one single whole-arch mesh per file) are offset apart so the
// operator can inspect them. STEP A evidence rules enforced here:
//   * Eligible components are whole loaded files only — never clinical
//     segmentation (no tooth is ever split out of its mesh; see
//     `selectEligibleIds` in integration.ts).
//   * Source geometry is never written. Offsets apply to scene positions only,
//     computed from an original-transform snapshot (never +=), so repeated
//     enter/exit accumulates nothing and exit restores exactly
//     (position / quaternion / scale / locked / visible).
//   * Marketing mapping references are illustrative only and are never imported.
//   * Camera is never touched; overlays stay children of their meshes.

/** Minimal 3-component vector. Plain data so the layout engine, snapshots and
 *  tests never import three.js. Coordinates are scene/model units and are
 *  never mirrored for RTL (rendered LTR via `dir="ltr"` + `.tnum`). */
export interface ExplodeVec3 {
  x: number;
  y: number;
  z: number;
}

/** Separation strategy. `radial` pushes every model away from the assembly
 *  center; `axis` stacks models along one world axis. */
export type ExplodeStrategy = 'radial' | 'axis';

/** World axis used when strategy is `axis`. */
export type ExplodeAxis = 'x' | 'y' | 'z';

/** `off` = assembled (original transforms), `on` = separated. */
export type ExplodeMode = 'off' | 'on';

/** Bounding summary of one whole loaded file. The caller (Studio wiring) owns
 *  the geometry; this module only caches these summaries and invalidates them
 *  when the model list changes. */
export interface ModelBounds {
  /** Loaded-model id (e.g. `case:<assetId>`, `local:<name>`, `sample`). */
  id: string;
  /** World-space center of the model's bounding box at assembled rest. */
  center: ExplodeVec3;
  /** Full extents (size, not half-size) of the bounding box, model units. */
  size: ExplodeVec3;
}

/** Exact original transform of one model, taken at enter. */
export interface TransformSnapshot {
  position: ExplodeVec3;
  rotationY: number;
  rotationX: number;
  /** Uniform scene scale (Studio `scaleFactor ?? 1`). */
  scale: number;
  /** Full orientation when present (manual alignment); null = yaw/pitch pair. */
  quaternion: [number, number, number, number] | null;
  locked: boolean;
  visible: boolean;
}

/**
 * The one Exploded View store. Single source of truth for the feature:
 * entry/exit mode, separation amount, strategy, per-model originals,
 * Item02 selection mirror, temporary isolate/hide sets, guide/label toggles
 * and the enter/exit animation flag.
 *
 * Undo policy (documented, no second undo system): explode offsets are
 * temporary visualization only — like camera poses and compare slots, which
 * Studio intentionally keeps outside its undo stack. Exact reversibility comes
 * from `snapshots` (exit restores bit-for-bit), never from history entries.
 */
export interface ExplodedViewState {
  /** Model (or scope anchor) that was active when the current session started. */
  activeModelId: string | null;
  mode: ExplodeMode;
  /** Separation multiplier, 0..3 (1 = one base distance). */
  amount: number;
  strategy: ExplodeStrategy;
  direction: ExplodeAxis;
  /** Original transforms keyed by model id, captured at enter. */
  snapshots: Record<string, TransformSnapshot>;
  /** Mirror of the Studio (Item02) selection. Deselect (null) never corrupts
   *  transforms — it only clears the mirror. */
  selected: string | null;
  /** Temporarily soloed model id (visibility restored from snapshots on exit). */
  isolated: string | null;
  /** Ids hidden by the temporary isolate (restored on exit). */
  hidden: string[];
  /** Distance-sprite labels on exploded models. */
  labels: boolean;
  /** Connector trails from assembled origin to exploded position. */
  guides: boolean;
  /** True while the enter/exit ease is running (false under reduced motion). */
  animating: boolean;
}

/** Every user-facing string in the panel. Defaults come from existing
 *  dictionary keys (see `makeExplodedViewCopy`); dedicated `explode*` keys
 *  are reported to the dictionary owners and NOT added here. */
export interface ExplodeCopy {
  title: string;
  enter: string;
  exit: string;
  resetDefaults: string;
  amount: string;
  directionGroup: string;
  radial: string;
  isolate: string;
  guides: string;
  labels: string;
  show: string;
  hide: string;
}
