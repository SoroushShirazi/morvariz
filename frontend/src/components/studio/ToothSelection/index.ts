// ITEM 02 — Tooth Selection (Studio, frontend-only, owner-writes).
// STEP B (state) + STEP C/D (2D map + info panel).
//
// Wiring contract for the future Studio host (no edits made to Studio.tsx here):
//   const [selection, selectionApi] = useToothSelection({ activeCaseId: caseId ?? null });
//   <ToothArchMap dentition={selection.dentition} onDentitionChange={selectionApi.setDentition}
//     caseContext={...from case lines/revisions...} selected={selection.selected}
//     focused={selection.focused} onSelect={(c) => selectionApi.select(c, 'map')}
//     onFocusCode={selectionApi.setFocus} onHoverCode={selectionApi.setHover} viewState="success" />
//   <ToothInfoPanel code={activeFdi(selection)} selected={selection.selected}
//     caseContext={...} viewState="success" onClear={selectionApi.clear} />
// 3D: resolveViewportSync(selection.selected, loadedModels) → model-level frame only.

export { allTeeth, archDisplayRows, describeFdi, isFdi, resolveToothStatus, screenReaderLabel, teethOfDentition } from './fdi';
export type { ArchDisplayRows, Dentition, ToothArch, ToothCaseContext, ToothDescriptor, ToothKind, ToothStatus } from './fdi';
export { EMPTY_CASE_CONTEXT } from './fdi';
export { activeFdi, initialToothSelectionState, serializeSelection, toothSelectionReducer, useToothSelection } from './store';
export type { SelectionMode, SelectionOrigin, SerializedToothSelection, ToothSelectionAction, ToothSelectionState } from './store';
export { FDI_SEGMENTATION_STATUS, isClinicalSegmentUsable, resolveViewportSync } from './sync';
export type { ClinicalSegment, FdiSegmentationStatus, ViewportModelRef, ViewportSync } from './sync';
export { DEFAULT_SELECTION_STRINGS, archLabel, kindLabel, statusLabel } from './labels';
export type { ToothSelectionStrings } from './labels';
export { ToothButton } from './ToothButton';
export { ToothArchMap } from './ToothArchMap';
export type { MapViewState } from './ToothArchMap';
export { ToothInfoPanel } from './ToothInfoPanel';
