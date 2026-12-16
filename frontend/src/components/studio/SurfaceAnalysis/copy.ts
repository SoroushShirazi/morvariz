// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the panels are fully localized without touching `strings.ts`. Dedicated
// `sa*` keys are reported to the dictionary owners (see REPORTED_KEYS in
// metricConfigs.ts) and must replace these defaults when they land — the
// components already accept them via the `copy` prop. Metric rows render
// stable algorithm codes verbatim (same precedent as MeshIntelligence check
// codes), so no per-metric label keys are needed.
//
//   panel default            existing key reused        reported new key
//   title                    miMetrics                  saTitle
//   integrity                miChecks                   saCategoryIntegrity
//   normals                  dwDimensions               saCategoryNormals
//   areaVolume               miSurfaceArea              saCategoryAreaVolume
//   unsupportedTitle         pmUnavailableTitle         —
//   unsupportedBody          pmUnavailableBody          —
//   run                      miRun                      saRun
//   rerun                    miRerun                    —
//   running                  miRunning                  —
//   cancel                   cancel                     —
//   retry                    retry                      —
//   loading                  loading                    —
//   empty                    empty                      —
//   source                   pmSource                   —
//   asset                    pmAsset                    —
//   version                  miVersion                  —
//   provenance               pmProvenance               —
//   stale                    pmStale                    —
//   staleBody                pmStaleBody                —
//   superseded               pmSuperseded               —
//   rawUnits                 pmRawUnits                 —
//   rawUnitsBody             pmRawUnitsBody             —
//   liveResult               pmLiveResult               —
//   history                  pmHistory                  —
//   noData                   pmNoMeasurement            —
//   viewerHint               miViewerHint               —
//   limits                   miLimits                   —
//   unitsUnknown             miUnitsUnknown             —
//   selfIntersection         miSelfIntersectionUnsupported —
//   show / hide              showModel / hideModel      —
//   noModels                 noLoadedModels             —
//   units                    modelUnits                 —
//   apply                    apply                      —
//   reset                    reset                      —
//   reviewOnly               sectionNote                —
//   heatRestore              resetTransform             —
//   thresholdInvalid         pmStaleBody                saThresholdInvalid

import type { Dict } from '../../../i18n/strings';

export interface SurfaceAnalysisCopy {
  title: string;
  integrity: string;
  normals: string;
  areaVolume: string;
  unsupportedTitle: string;
  unsupportedBody: string;
  run: string;
  rerun: string;
  running: string;
  cancel: string;
  retry: string;
  loading: string;
  empty: string;
  source: string;
  asset: string;
  version: string;
  provenance: string;
  stale: string;
  staleBody: string;
  superseded: string;
  rawUnits: string;
  rawUnitsBody: string;
  liveResult: string;
  history: string;
  noData: string;
  viewerHint: string;
  limits: string;
  unitsUnknown: string;
  selfIntersection: string;
  show: string;
  hide: string;
  noModels: string;
  units: string;
  apply: string;
  reset: string;
  reviewOnly: string;
  heatRestore: string;
}

export function makeSurfaceAnalysisCopy(t: Dict): SurfaceAnalysisCopy {
  return {
    title: t.miMetrics,
    integrity: t.miChecks,
    normals: t.dwDimensions,
    areaVolume: t.miSurfaceArea,
    unsupportedTitle: t.pmUnavailableTitle,
    unsupportedBody: t.pmUnavailableBody,
    run: t.miRun,
    rerun: t.miRerun,
    running: t.miRunning,
    cancel: t.cancel,
    retry: t.retry,
    loading: t.loading,
    empty: t.empty,
    source: t.pmSource,
    asset: t.pmAsset,
    version: t.miVersion,
    provenance: t.pmProvenance,
    stale: t.pmStale,
    staleBody: t.pmStaleBody,
    superseded: t.pmSuperseded,
    rawUnits: t.pmRawUnits,
    rawUnitsBody: t.pmRawUnitsBody,
    liveResult: t.pmLiveResult,
    history: t.history,
    noData: t.pmNoMeasurement,
    viewerHint: t.miViewerHint,
    limits: t.miLimits,
    unitsUnknown: t.miUnitsUnknown,
    selfIntersection: t.miSelfIntersectionUnsupported,
    show: t.showModel,
    hide: t.hideModel,
    noModels: t.noLoadedModels,
    units: t.modelUnits,
    apply: t.apply,
    reset: t.reset,
    reviewOnly: t.sectionNote,
    heatRestore: t.resetTransform,
  };
}
