// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every label below reuses a key that already exists in all four locales, so
// the panel is fully localized without touching `strings.ts`. Genuinely new
// concepts (layer-title beyond the annotation-layers key, role names beyond
// the link vocabulary, ICP stance, before/after order words, numeric axis
// labels) fall back to documented English defaults and MUST be replaced when
// the reported keys land — the panel already accepts them via the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    layerPanel                 multiLayerTitle
//   subtitle                 sectionNote                multiLayerSubtitle
//   show / hide              showModel / hideModel      —
//   isolate                  isolate                    —
//   showAll                  compareOff                 multiLayerShowAll
//   opacity                  opacityLabel               —
//   renderMode               renderMode                 —
//   rename                   renameCollection           multiLayerRename
//   reference                alignRef                   —
//   moving                   alignSource                —
//   pickPairs                alignPick                  —
//   stopPicking              alignStopPicking           —
//   pairs                    alignPairs                 —
//   needTwo                  alignNeedTwo               multiLayerNeedTwo
//   validate                 alignValidate              —
//   invalid                  alignInvalid               —
//   preview                  alignPreview               —
//   apply                    alignApply                 —
//   resetAlign               alignReset                 —
//   clearPairs               alignClear                 —
//   lockNote                 alignLockNote              —
//   rms                      alignRms                   —
//   lock / unlock            lockModel / unlockModel    —
//   resetTransform           resetTransform             —
//   compare                  compareLabel               —
//   overlay                  compareOverlay             —
//   beforeAfter              compareVersions            multiLayerBeforeAfter
//   sideBySide               compareSplit               —
//   manualNote               overlayManualNote          —
//   deviation                deviationRun               —
//   deviationNote            deviationNote              —
//   sampled                  sampledApprox              —
//   icpAbsent                — (English default)        multiLayerIcpAbsent
//   browserLocal             — (English default)        multiLayerBrowserLocal
//   roleUnassigned           — (English default)        multiLayerRoleUnassigned
//   undated                  — (English default)        multiLayerUndated
//   units                    modelUnits                 —
//   empty                    noLoadedModels             —
//   permission               unavailable                multiLayerPermission
//   loading / retry          loading / retry            —

import type { Dict } from '../../../i18n/strings';

export interface MultiLayerCopy {
  title: string;
  subtitle: string;
  show: string;
  hide: string;
  isolate: string;
  showAll: string;
  opacity: string;
  renderMode: string;
  rename: string;
  reference: string;
  moving: string;
  pickPairs: string;
  stopPicking: string;
  pairs: string;
  needTwo: string;
  validate: string;
  invalid: string;
  preview: string;
  apply: string;
  resetAlign: string;
  clearPairs: string;
  lockNote: string;
  rms: string;
  lock: string;
  unlock: string;
  resetTransform: string;
  compare: string;
  overlay: string;
  beforeAfter: string;
  sideBySide: string;
  manualNote: string;
  deviation: string;
  deviationNote: string;
  sampled: string;
  icpAbsent: string;
  browserLocal: string;
  roleUnassigned: string;
  undated: string;
  units: string;
  empty: string;
  permissionNote: string;
  loading: string;
  retry: string;
}

export function makeMultiLayerCopy(t: Dict): MultiLayerCopy {
  return {
    title: t.layerPanel,
    subtitle: t.sectionNote,
    show: t.showModel,
    hide: t.hideModel,
    isolate: t.isolate,
    showAll: t.compareOff,
    opacity: t.opacityLabel,
    renderMode: t.renderMode,
    rename: t.renameCollection,
    reference: t.alignRef,
    moving: t.alignSource,
    pickPairs: t.alignPick,
    stopPicking: t.alignStopPicking,
    pairs: t.alignPairs,
    needTwo: t.alignNeedTwo,
    validate: t.alignValidate,
    invalid: t.alignInvalid,
    preview: t.alignPreview,
    apply: t.alignApply,
    resetAlign: t.alignReset,
    clearPairs: t.alignClear,
    lockNote: t.alignLockNote,
    rms: t.alignRms,
    lock: t.lockModel,
    unlock: t.unlockModel,
    resetTransform: t.resetTransform,
    compare: t.compareLabel,
    overlay: t.compareOverlay,
    beforeAfter: t.compareVersions,
    sideBySide: t.compareSplit,
    manualNote: t.overlayManualNote,
    deviation: t.deviationRun,
    deviationNote: t.deviationNote,
    sampled: t.sampledApprox,
    icpAbsent: 'Automatic (ICP) registration is not available — manual alignment only.',
    browserLocal: 'Alignment is browser-local only; nothing is saved to the server.',
    roleUnassigned: 'unassigned',
    undated: 'undated — metadata dates missing',
    units: t.modelUnits,
    empty: t.noLoadedModels,
    permissionNote: t.unavailable,
    loading: t.loading,
    retry: t.retry,
  };
}
