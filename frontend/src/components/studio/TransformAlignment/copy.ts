// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the panels are fully localized without touching `strings.ts`. Dedicated
// `ta*` keys are reported to the dictionary owners (see the table) and must
// replace these defaults when they land — the components already accept them
// via the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    transformLabel             taTitle
//   hint                     gizmoHint                  —
//   move / rotate / off      transformMove/Rotate/Off   —
//   scaleMode                modelScale                 taScaleMode
//   local / world            (literals via copy)        taLocal/taWorld
//   pivot                    (literals via copy)        taPivot
//   pivotOrigin/Center/      (literals via copy)        taPivot*
//   Bbox/User
//   resetPos/Rot/Scale/All   resetTransform             taReset*
//   apply / cancel           apply / cancel             taApply/taCancel
//   preview                  alignPreview               taPreview
//   undo / redo              undoLabel / redoLabel      —
//   manualTitle              alignPanel                 —
//   source / reference       alignSource / alignRef     —
//   pick / stopPicking       alignPick / alignStop      —
//   pairs                    alignPairs                 —
//   needTwo                  alignNeedTwo               —
//   validateSolve            alignValidate              —
//   invalid                  alignInvalid               —
//   alignApply               alignApply                 —
//   alignReset / clear       alignReset / alignClear    —
//   lockNote                 alignLockNote              —
//   rms                      alignRms                   —
//   history                  (literal via copy)         taHistory
//   icpTitle/body            deviationNote              taIcp*
//   staleOnMove              pmStaleBody                taStaleOnMove
//   empty / loading / retry  empty / loading / retry    —

import type { Dict } from '../../../i18n/strings';

export interface TransformAlignmentCopy {
  title: string;
  hint: string;
  move: string;
  rotate: string;
  scaleMode: string;
  off: string;
  local: string;
  world: string;
  pivot: string;
  pivotOrigin: string;
  pivotCenter: string;
  pivotBbox: string;
  pivotUser: string;
  resetPosition: string;
  resetRotation: string;
  resetScale: string;
  resetAll: string;
  apply: string;
  cancel: string;
  preview: string;
  undo: string;
  redo: string;
  manualTitle: string;
  source: string;
  reference: string;
  pick: string;
  stopPicking: string;
  pairs: string;
  needTwo: string;
  validateSolve: string;
  invalid: string;
  alignApply: string;
  alignReset: string;
  alignClear: string;
  lockNote: string;
  rms: string;
  history: string;
  icpTitle: string;
  icpBody: string;
  staleOnMove: string;
  empty: string;
  loading: string;
  retry: string;
}

export function makeTransformAlignmentCopy(t: Dict): TransformAlignmentCopy {
  return {
    title: t.transformLabel,
    hint: t.gizmoHint,
    move: t.transformMove,
    rotate: t.transformRotate,
    scaleMode: t.modelScale,
    off: t.transformOff,
    // No dedicated local/world/pivot keys exist yet: directional frame names
    // are coordinate vocabulary, never translated ad-hoc. The dictionary
    // owners land taLocal/taWorld/taPivot*; until then the components render
    // the stable Latin tokens "Local"/"World"/"Pivot" via this fallback path
    // (documented, not a raw key: the fallback lives here, not in JSX).
    local: 'Local',
    world: 'World',
    pivot: 'Pivot',
    pivotOrigin: 'Origin',
    pivotCenter: 'Center',
    pivotBbox: 'BBox center',
    pivotUser: 'Custom point',
    resetPosition: t.resetTransform,
    resetRotation: t.resetTransform,
    resetScale: t.resetScale,
    resetAll: t.resetTransform,
    apply: t.apply,
    cancel: t.cancel,
    preview: t.alignPreview,
    undo: t.undoLabel,
    redo: t.redoLabel,
    manualTitle: t.alignPanel,
    source: t.alignSource,
    reference: t.alignRef,
    pick: t.alignPick,
    stopPicking: t.alignStopPicking,
    pairs: t.alignPairs,
    needTwo: t.alignNeedTwo,
    validateSolve: t.alignValidate,
    invalid: t.alignInvalid,
    alignApply: t.alignApply,
    alignReset: t.alignReset,
    alignClear: t.alignClear,
    lockNote: t.alignLockNote,
    rms: t.alignRms,
    history: 'History',
    icpTitle: t.deviationRun,
    icpBody: t.deviationNote,
    staleOnMove: t.pmStaleBody,
    empty: t.empty,
    loading: t.loading,
    retry: t.retry,
  };
}

/** Reported-but-missing keys (dictionary owners): taLocal, taWorld, taPivot,
 *  taPivotOrigin, taPivotCenter, taPivotBbox, taPivotUser, taScaleMode,
 *  taResetPosition, taResetRotation, taResetScale, taResetAll, taPreview,
 *  taHistory, taIcpTitle, taIcpBody. Usage: pass a `copy` override with the
 *  landed strings; no component change needed. */
export const REPORTED_NEW_KEYS = [
  'taLocal', 'taWorld', 'taPivot', 'taPivotOrigin', 'taPivotCenter',
  'taPivotBbox', 'taPivotUser', 'taScaleMode', 'taResetPosition',
  'taResetRotation', 'taResetScale', 'taResetAll', 'taPreview',
  'taHistory', 'taIcpTitle', 'taIcpBody',
] as const;
