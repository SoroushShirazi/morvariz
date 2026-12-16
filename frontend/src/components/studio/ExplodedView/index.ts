// ITEM 03 — Exploded View public surface (owner-only writes).
export type {
  ExplodeAxis,
  ExplodeMode,
  ExplodeStrategy,
  ExplodeVec3,
  ExplodeCopy,
  ExplodedViewState,
  ModelBounds,
  TransformSnapshot,
} from './types';
export {
  EXPLODE_AMOUNT_DEFAULT,
  EXPLODE_AMOUNT_MAX,
  EXPLODE_AMOUNT_MIN,
  boundsCacheKey,
  coincidentFallbackDir,
  computeAssemblyCenter,
  computeExplodeOffsets,
  explodeBaseDistance,
  offsetLengths,
  sanitizeVec,
} from './layout';
export type { ExplodeLayoutOptions } from './layout';
export {
  applyOffsetsToSnapshots,
  restoreTransforms,
  takeTransformSnapshots,
} from './snapshots';
export type { RestorePatch, SnapshotSource } from './snapshots';
export { explodedViewReducer, initialExplodedViewState } from './store';
export type { ExplodedViewAction } from './store';
export { useExplodedView } from './useExplodedView';
export type { UseExplodedView } from './useExplodedView';
export { buildExplodeGuide, buildExplodeLabel, clearExplodeGuides, EXPLODE_GUIDE_TAG } from './guides';
export type { ExplodeGuideObjects, ExplodeGuideSpec, ExplodeLabelSpec } from './guides';
export {
  boundsFromBoxes,
  explodeScopeKey,
  mergeExplodePositions,
  mergeExplodeVisibility,
  selectEligibleIds,
} from './integration';
export type { EligibleModel, PositionedModel } from './integration';
export { makeExplodedViewCopy } from './copy';
export { ExplodedViewPanel } from './ExplodedViewPanel';
export type { ExplodedViewPanelModel, ExplodedViewPanelProps } from './ExplodedViewPanel';
