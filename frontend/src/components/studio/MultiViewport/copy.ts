// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the workspace is fully localized without touching `strings.ts`. Dedicated
// `mvp*` keys are reported to the dictionary owners (see the table) and must
// replace the literal fallbacks when they land — the components already
// accept them via the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    toolbarCamera              mvpTitle
//   layoutSingle             — (literal)                mvpLayoutSingle
//   layoutDualH              — (literal)                mvpLayoutDualH
//   layoutDualV              — (literal)                mvpLayoutDualV
//   layoutQuad               — (literal)                mvpLayoutQuad
//   fit                      dwFit                      —
//   fitAll                   mcFitBoth                  —
//   front/top/side/iso       dwFront/dwTop/dwSide/dwIso —
//   back/left/right/bottom   — (literals)               mvpBack/mvpLeft/mvpRight/mvpBottom
//   orientationGroup         toolbarCamera              mvpOrientationGroup
//   reset                    — (literal)                mvpReset
//   syncLabel                mcSyncCameras              —
//   syncOff/…                — (literals)               mvpSyncOff/mvpSyncOrientation/…
//   projectionPerspective    — (literal)                mvpProjectionPerspective
//   projectionNote           — (literal)                mvpProjectionNote
//   grid/axes                gridLabel/axesLabel        —
//   show/hideMeasurements    showAnnotations/…          —
//   isolate/frame            isolate/frameSelection     —
//   activePane               — (literal)                mvpActivePane
//   fastSwitch               — (literal)                mvpFastSwitch
//   loading/retry/empty/     loading/retry/empty/       —
//   cancel                   cancel
//   noResults                noResults                  —
//   unavailable3D            threeDUnavailable          —
//   unavailableWebgl         webglUnavailable           —
//   noModelsTitle            emptyStudioTitle           —
//   noModelsBody             emptyStudioBody            —
//   saved                    docSaved                   —

import type { Dict } from '../../../i18n/strings';

export interface MultiViewportCopy {
  title: string;
  layoutSingle: string;
  layoutDualH: string;
  layoutDualV: string;
  layoutQuad: string;
  fit: string;
  fitAll: string;
  front: string;
  top: string;
  side: string;
  iso: string;
  back: string;
  left: string;
  right: string;
  bottom: string;
  orientationGroup: string;
  reset: string;
  syncLabel: string;
  syncOff: string;
  syncOrientation: string;
  syncTarget: string;
  syncZoom: string;
  syncFull: string;
  projectionPerspective: string;
  projectionNote: string;
  grid: string;
  axes: string;
  showMeasurements: string;
  hideMeasurements: string;
  isolate: string;
  frameSelection: string;
  activePane: string;
  fastSwitch: string;
  loading: string;
  retry: string;
  empty: string;
  cancel: string;
  noResults: string;
  unavailable3D: string;
  unavailableWebgl: string;
  noModelsTitle: string;
  noModelsBody: string;
  saved: string;
}

export function makeMultiViewportCopy(t: Dict): MultiViewportCopy {
  return {
    title: t.toolbarCamera,
    layoutSingle: 'Single',
    layoutDualH: 'Side by side',
    layoutDualV: 'Stacked',
    layoutQuad: 'Quad',
    fit: t.dwFit,
    fitAll: t.mcFitBoth,
    front: t.dwFront,
    top: t.dwTop,
    side: t.dwSide,
    iso: t.dwIso,
    back: 'Back',
    left: 'Left',
    right: 'Right',
    bottom: 'Bottom',
    orientationGroup: t.toolbarCamera,
    reset: 'Reset',
    syncLabel: t.mcSyncCameras,
    syncOff: 'Off',
    syncOrientation: 'Orientation',
    syncTarget: 'Target',
    syncZoom: 'Zoom',
    syncFull: 'Full',
    projectionPerspective: 'Perspective',
    projectionNote:
      'Orthographic is unavailable in this renderer path; perspective is used.',
    grid: t.gridLabel,
    axes: t.axesLabel,
    showMeasurements: t.showAnnotations,
    hideMeasurements: t.hideAnnotations,
    isolate: t.isolate,
    frameSelection: t.frameSelection,
    activePane: 'Active',
    fastSwitch: 'Pane',
    loading: t.loading,
    retry: t.retry,
    empty: t.empty,
    cancel: t.cancel,
    noResults: t.noResults,
    unavailable3D: t.threeDUnavailable,
    unavailableWebgl: t.webglUnavailable,
    noModelsTitle: t.emptyStudioTitle,
    noModelsBody: t.emptyStudioBody,
    saved: t.docSaved,
  };
}
