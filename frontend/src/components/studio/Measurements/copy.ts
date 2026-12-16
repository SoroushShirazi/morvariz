// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the panels are fully localized without touching `strings.ts`. Dedicated
// `msr*` keys are reported to the dictionary owners (see the table) and must
// replace these defaults when they land — the components already accept them
// via the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    measurements               msrTitle
//   distance                 pmDistance                 —
//   angle                    pmAngle                    —
//   polyline                 measureChain               msrPolyline
//   bounds                   pmBounds                   —
//   area                     pmBoundsResult             msrArea
//   section                  pmSection                  —
//   surfacePath              pmSurfaceDistance          —
//   distanceHint             pmDistanceHint             —
//   angleHint                pmAngleHint                —
//   polylineHint             pmSurfacePathNotice        msrPolylineHint
//   boundsHint               pmBoundsHint               —
//   areaHint                 pmSectionNotice            msrAreaHint
//   sectionHint              pmSectionHint              —
//   surfaceHint              pmSurfacePathNotice        —
//   unavailableTitle         pmUnavailableTitle         —
//   unavailableBody          pmUnavailableBody          —
//   history                  pmHistory                  —
//   rename                   renameMeasurement          —
//   delete                   deleteMeasurement          —
//   save                     pmSaveMeasurement          —
//   cancel                   cancel                     msrCancel
//   undoPoint                pmUndoPoint                —
//   clearPoints              pmClearPoints              —
//   liveResult               pmLiveResult               —
//   provenance               pmProvenance               —
//   stale                    pmStale                    —
//   staleBody                pmStaleBody                —
//   superseded               pmSuperseded               —
//   rawUnits                 pmRawUnits                 —
//   declaredMm               pmDeclaredMillimetres      —
//   empty                    empty / pmNoMeasurement    —
//   loading / retry          loading / retry            —

import type { Dict } from '../../../i18n/strings';

export interface MeasurementsCopy {
  title: string;
  distance: string;
  angle: string;
  polyline: string;
  bounds: string;
  area: string;
  section: string;
  surfacePath: string;
  distanceHint: string;
  angleHint: string;
  polylineHint: string;
  boundsHint: string;
  areaHint: string;
  sectionHint: string;
  surfaceHint: string;
  unavailableTitle: string;
  unavailableBody: string;
  history: string;
  rename: string;
  delete: string;
  save: string;
  cancel: string;
  undoPoint: string;
  clearPoints: string;
  liveResult: string;
  provenance: string;
  stale: string;
  staleBody: string;
  superseded: string;
  rawUnits: string;
  declaredMm: string;
  empty: string;
  loading: string;
  retry: string;
}

export function makeMeasurementsCopy(t: Dict): MeasurementsCopy {
  return {
    title: t.measurements,
    distance: t.pmDistance,
    angle: t.pmAngle,
    polyline: t.measureChain,
    bounds: t.pmBounds,
    area: t.pmBoundsResult,
    section: t.pmSection,
    surfacePath: t.pmSurfaceDistance,
    distanceHint: t.pmDistanceHint,
    angleHint: t.pmAngleHint,
    polylineHint: t.pmSurfacePathNotice,
    boundsHint: t.pmBoundsHint,
    areaHint: t.pmSectionNotice,
    sectionHint: t.pmSectionHint,
    surfaceHint: t.pmSurfacePathNotice,
    unavailableTitle: t.pmUnavailableTitle,
    unavailableBody: t.pmUnavailableBody,
    history: t.pmHistory,
    rename: t.renameMeasurement,
    delete: t.deleteMeasurement,
    save: t.pmSaveMeasurement,
    cancel: t.cancel,
    undoPoint: t.pmUndoPoint,
    clearPoints: t.pmClearPoints,
    liveResult: t.pmLiveResult,
    provenance: t.pmProvenance,
    stale: t.pmStale,
    staleBody: t.pmStaleBody,
    superseded: t.pmSuperseded,
    rawUnits: t.pmRawUnits,
    declaredMm: t.pmDeclaredMillimetres,
    empty: t.empty,
    loading: t.loading,
    retry: t.retry,
  };
}
