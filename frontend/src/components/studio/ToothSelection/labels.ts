// ITEM 02 — Tooth Selection, STEP C: localized labels with dictionary-safe fallbacks.
//
// Every string the dictionary already carries (quadrants, arches, kinds, recorded/
// empty/selected legend, loading, retry, permission) is read from `t` directly.
// Concepts the dictionary does NOT carry yet (restoration / pending-design / blocked /
// all-anatomical status, the model-level 3D limitation, the "selection ≠ treatment"
// disclaimer, provenance copy) arrive via the optional `strings` override prop with
// English source defaults. Nothing here invents dictionary keys; the missing ones are
// reported in the handoff as NEW-KEY needs (fa/en/ar/de) instead of being edited in.

import type { Dict } from '../../../i18n/strings';
import type { ToothKind, ToothStatus } from './fdi';

export interface ToothSelectionStrings {
  anatomical: string;
  restoration: string;
  pendingDesign: string;
  blocked: string;
  syncModelOnly: string;
  noTreatment: string;
  provenance: string;
  selectHint: string;
  clearSelection: string;
  selectedCount: string;
}

export const DEFAULT_SELECTION_STRINGS: ToothSelectionStrings = {
  anatomical: 'Anatomical — no case item',
  restoration: 'Assigned restoration',
  pendingDesign: 'Pending design',
  blocked: 'Blocked — read only',
  syncModelOnly: '3D selection is model-level: the viewport holds a whole-arch mesh with no clinical segmentation, so a selected tooth never highlights a mesh fragment.',
  noTreatment: 'Selection is not treatment. Selecting a tooth creates no case line, measurement, or revision request.',
  provenance: 'Saved tooth labels reuse existing fields only (CaseLine.Tooth, DesignRevisionRequest.Tooth, CaseMeasurement.Tooth). No new clinical entity is created here.',
  selectHint: 'Select a tooth on the map to see its details. Hover is temporary and is never saved.',
  clearSelection: 'Clear selection',
  selectedCount: '{count} selected',
};

export function kindLabel(t: Dict, kind: ToothKind): string {
  if (kind === 'incisor') return t.kindIncisor;
  if (kind === 'canine') return t.kindCanine;
  if (kind === 'premolar') return t.kindPremolar;
  return t.kindMolar;
}

export function archLabel(t: Dict, arch: 'maxilla' | 'mandible'): string {
  return arch === 'maxilla' ? t.chartUpperArch : t.chartLowerArch;
}

export function statusLabel(t: Dict, status: ToothStatus, s: ToothSelectionStrings = DEFAULT_SELECTION_STRINGS): string {
  switch (status) {
    case 'inCase':
      return t.chartLegendRecorded;
    case 'restoration':
      return s.restoration;
    case 'pendingDesign':
      return s.pendingDesign;
    case 'blocked':
      return s.blocked;
    case 'invalid':
      return t.pfInvalidTooth;
    case 'anatomical':
    default:
      return s.anatomical;
  }
}
