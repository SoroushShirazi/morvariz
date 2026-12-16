// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the panel is fully localized without touching `strings.ts`. Dedicated
// `clip*` keys are reported to the dictionary owners (see the table) and must
// replace these defaults when they land — the panel already accepts them via
// the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    sectionView                clipTitle
//   activate                 apply                      clipActivate
//   deactivate               deactivate                 clipDeactivate
//   reset                    reset                      clipReset
//   exit                     resetTransform             clipExit
//   axisGroup                sectionAxis                —
//   invert                   sectionFlip                clipInvert
//   position                 sectionPosition             clipPosition
//   reviewOnly               sectionNote                clipReviewOnly
//   presets                  sectionPresets             —
//   presetFront              sectionPreset_front        —
//   presetSide               sectionPreset_side         —
//   presetHorizontal         sectionPreset_horizontal   —
//   extra                    extraPlanes                clipExtra
//   show / hide              showModel / hideModel      clipShow/Hide
//   units                    modelUnits                 —
//   empty                    noLoadedModels             —
//   loading / retry          loading / retry            —

import type { Dict } from '../../../i18n/strings';

export interface ClipCopy {
  title: string;
  activate: string;
  deactivate: string;
  reset: string;
  exit: string;
  axisGroup: string;
  invert: string;
  position: string;
  reviewOnly: string;
  presets: string;
  presetFront: string;
  presetSide: string;
  presetHorizontal: string;
  extra: string;
  show: string;
  hide: string;
  units: string;
  empty: string;
  loading: string;
  retry: string;
}

export function makeClippingCopy(t: Dict): ClipCopy {
  return {
    title: t.sectionView,
    activate: t.apply,
    deactivate: t.deactivate,
    reset: t.reset,
    exit: t.resetTransform,
    axisGroup: t.sectionAxis,
    invert: t.sectionFlip,
    position: t.sectionPosition,
    reviewOnly: t.sectionNote,
    presets: t.sectionPresets,
    presetFront: t.sectionPreset_front,
    presetSide: t.sectionPreset_side,
    presetHorizontal: t.sectionPreset_horizontal,
    extra: t.extraPlanes,
    show: t.showModel,
    hide: t.hideModel,
    units: t.modelUnits,
    empty: t.noLoadedModels,
    loading: t.loading,
    retry: t.retry,
  };
}
