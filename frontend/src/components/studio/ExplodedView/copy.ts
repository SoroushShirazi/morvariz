// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every string below reuses a key that already exists in all four locales, so
// the panel is fully localized without touching `strings.ts`. The mapping is
// deliberately generic-but-true; dedicated `explode*` keys are reported to
// the dictionary owners (see the table) and must replace these defaults when
// they land — the panel already accepts them via the `copy` prop.
//
//   panel default            existing key reused        reported new key
//   title                    toolbarDisplay             explodeTitle
//   enter                    apply                      explodeEnter
//   exit                     reset                      explodeExit
//   resetDefaults            resetTransform             explodeResetDefaults
//   amount                   scaleResult                explodeAmount
//   directionGroup           axesLabel                  explodeDirectionGroup
//   radial                   transformMove              explodeRadial
//   isolate                  isolate (exact)            —
//   guides                   lineTool                   explodeGuides
//   labels                   measurements               explodeLabels
//   show / hide              showModel / hideModel      —

import type { Dict } from '../../../i18n/strings';
import type { ExplodeCopy } from './types';

export function makeExplodedViewCopy(t: Dict): ExplodeCopy {
  return {
    title: t.toolbarDisplay,
    enter: t.apply,
    exit: t.reset,
    resetDefaults: t.resetTransform,
    amount: t.scaleResult,
    directionGroup: t.axesLabel,
    radial: t.transformMove,
    isolate: t.isolate,
    guides: t.lineTool,
    labels: t.measurements,
    show: t.showModel,
    hide: t.hideModel,
  };
}
