// ITEM 09 — session store: pure reducer + initial state (no React, no three).
//
// Undo policy (matches Studio's existing SceneSnapshot pattern; see
// integration.ts for the host merge):
//   * Push ONE history entry per COMMIT (apply / reset-part / align-apply).
//     Gizmo drags are grouped: DRAG_TICK mutates the draft without pushing;
//     DRAG_END commits once. Per-tick pushes would flood the capped stack and
//     are forbidden here.
//   * CANCEL restores the pre-preview base EXACTLY (bit-identical transform,
//     no recompute drift) and pushes nothing.
//   * Alignment failures never overwrite: SOLVE_FAIL keeps the previous valid
//     record; APPLY requires a fresh valid solution.
//   * Transform state itself is temporary visualization unless the host
//     commits it into its own SceneSnapshot — this store documents the merge
//     but owns no second undo system: entries carry before/after so the host
//     can replay them through its single stack.
// Dirty tracking: `dirty` = draft differs from base (epsilon compare).
// Scope wipe: WIPE clears drafts, history, pairs and solutions on
// case/model change (the host calls it inside its existing wipe effect).

import type {
  TA_AlignmentRecord,
  TA_GizmoMode,
  TA_LandmarkPair,
  TA_Pivot,
  TA_RegistrationStatus,
  TA_Space,
  TA_Transform,
  TA_Vec3,
} from './types';
import { transformsEqual } from './transformMath';

export interface TA_SessionState {
  modelId: string | null;
  /** Last committed transform (preview base / cancel restore target). */
  base: TA_Transform | null;
  /** Working draft (gizmo + numeric edits land here). */
  draft: TA_Transform | null;
  previewing: boolean;
  dirty: boolean;
  pivot: TA_Pivot;
  space: TA_Space;
  gizmo: TA_GizmoMode;
  locked: boolean;
  history: { id: string; label: string; modelId: string; before: TA_Transform; after: TA_Transform; atUtc: string }[];
  future: { id: string; label: string; modelId: string; before: TA_Transform; after: TA_Transform; atUtc: string }[];
  /** Manual alignment workflow. */
  alignSourceId: string | null;
  alignRefId: string | null;
  pairs: TA_LandmarkPair[];
  stagedSource: TA_Vec3 | null;
  solution: Omit<TA_AlignmentRecord, 'preAlign' | 'provenance' | 'appliedAtUtc'> | null;
  solutionError: string | null;
  applied: TA_AlignmentRecord | null;
  registration: TA_RegistrationStatus;
}

export const initialTAState: TA_SessionState = {
  modelId: null,
  base: null,
  draft: null,
  previewing: false,
  dirty: false,
  pivot: { kind: 'origin' },
  space: 'local',
  gizmo: 'off',
  locked: false,
  history: [],
  future: [],
  alignSourceId: null,
  alignRefId: null,
  pairs: [],
  stagedSource: null,
  solution: null,
  solutionError: null,
  applied: null,
  registration: { kind: 'manual-rigid', state: 'idle' },
};

const HISTORY_CAP = 50;

function stamp(): string {
  return new Date().toISOString();
}

function entryId(): string {
  return `ta-${Date.now().toString(36)}-${Math.floor(Math.random() * 0xffff).toString(36)}`;
}

function withDraft(state: TA_SessionState, draft: TA_Transform | null): TA_SessionState {
  const dirty = !!state.base && !!draft && !transformsEqual(state.base, draft);
  return { ...state, draft, dirty: dirty ?? false, previewing: dirty ?? false };
}

export type TA_Action =
  | { type: 'BEGIN'; modelId: string; base: TA_Transform; locked: boolean }
  | { type: 'DRAG_TICK'; draft: TA_Transform }
  | { type: 'SET_DRAFT'; draft: TA_Transform }
  | { type: 'DRAG_END'; label: string }
  | { type: 'COMMIT'; label: string }
  | { type: 'RESET_PART'; part: 'position' | 'rotation' | 'scale' | 'all'; label: string }
  | { type: 'APPLY'; label: string }
  | { type: 'CANCEL' }
  | { type: 'SET_PIVOT'; pivot: TA_Pivot }
  | { type: 'SET_SPACE'; space: TA_Space }
  | { type: 'SET_GIZMO'; gizmo: TA_GizmoMode }
  | { type: 'UNDO' }
  | { type: 'REDO' }
  | { type: 'ALIGN_SELECT'; sourceId: string | null; refId: string | null }
  | { type: 'ALIGN_STAGE'; point: TA_Vec3 | null }
  | { type: 'ALIGN_ADD_PAIR'; pair: TA_LandmarkPair }
  | { type: 'ALIGN_REMOVE_PAIR'; id: string }
  | { type: 'ALIGN_CLEAR' }
  | { type: 'SOLVE_OK'; solution: TA_SessionState['solution'] }
  | { type: 'SOLVE_FAIL'; reason: string }
  | { type: 'ALIGN_APPLY'; record: TA_AlignmentRecord }
  | { type: 'ALIGN_RESET' }
  | { type: 'WIPE' };

function pushHistory(
  state: TA_SessionState,
  label: string,
  before: TA_Transform,
  after: TA_Transform,
): TA_SessionState {
  if (transformsEqual(before, after)) return state;
  const entry = { id: entryId(), label, modelId: state.modelId ?? '', before, after, atUtc: stamp() };
  return {
    ...state,
    base: after,
    draft: after,
    dirty: false,
    previewing: false,
    history: [...state.history.slice(-(HISTORY_CAP - 1)), entry],
    future: [],
  };
}

const IDENTITY_POS: TA_Vec3 = { x: 0, y: 0, z: 0 };

export function taReducer(state: TA_SessionState, action: TA_Action): TA_SessionState {
  switch (action.type) {
    case 'BEGIN':
      return {
        ...initialTAState,
        pivot: state.pivot,
        space: state.space,
        modelId: action.modelId,
        base: action.base,
        draft: action.base,
        locked: action.locked,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'DRAG_TICK':
      if (!state.base || state.locked) return state;
      return withDraft(state, action.draft);
    case 'SET_DRAFT':
      if (!state.base || state.locked) return state;
      return withDraft(state, action.draft);
    case 'DRAG_END':
      if (!state.base || !state.draft || state.locked) return state;
      return pushHistory(state, action.label, state.base, state.draft);
    case 'COMMIT':
      if (!state.base || !state.draft || state.locked) return state;
      return pushHistory(state, action.label, state.base, state.draft);
    case 'RESET_PART': {
      if (!state.base || !state.draft || state.locked) return state;
      const draft = state.draft;
      const identityQ: TA_Transform = {
        position: { ...IDENTITY_POS },
        scale: 1,
      };
      let after: TA_Transform = identityQ;
      switch (action.part) {
        case 'position':
          after = { ...draft, position: { ...IDENTITY_POS } };
          break;
        case 'rotation':
          after = { ...draft, quaternion: undefined, yaw: 0, pitch: 0 };
          break;
        case 'scale':
          after = { ...draft, scale: 1 };
          break;
        case 'all':
          after = { ...identityQ, yaw: 0, pitch: 0 };
          break;
      }
      return pushHistory(state, action.label, state.base, after);
    }
    case 'APPLY':
      if (!state.base || !state.draft || state.locked) return state;
      return pushHistory(state, action.label, state.base, state.draft);
    case 'CANCEL':
      if (!state.base) return state;
      // Exact restore: the SAME base object reference, no recompute.
      return { ...state, draft: state.base, dirty: false, previewing: false };
    case 'SET_PIVOT':
      return { ...state, pivot: action.pivot };
    case 'SET_SPACE':
      return { ...state, space: action.space };
    case 'SET_GIZMO':
      return { ...state, gizmo: action.gizmo };
    case 'UNDO': {
      if (state.history.length === 0) return state;
      const prev = state.history[state.history.length - 1];
      return {
        ...state,
        base: prev.before,
        draft: prev.before,
        dirty: false,
        previewing: false,
        history: state.history.slice(0, -1),
        future: [...state.future.slice(-(HISTORY_CAP - 1)), prev],
      };
    }
    case 'REDO': {
      if (state.future.length === 0) return state;
      const next = state.future[state.future.length - 1];
      return {
        ...state,
        base: next.after,
        draft: next.after,
        dirty: false,
        previewing: false,
        history: [...state.history.slice(-(HISTORY_CAP - 1)), next],
        future: state.future.slice(0, -1),
      };
    }
    case 'ALIGN_SELECT':
      // Switching parties invalidates the staged point + solution (never
      // silently re-solves); the previous APPLIED record is kept as
      // provenance until explicitly reset.
      return {
        ...state,
        alignSourceId: action.sourceId,
        alignRefId: action.refId,
        stagedSource: null,
        solution: null,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'ALIGN_STAGE':
      return { ...state, stagedSource: action.point };
    case 'ALIGN_ADD_PAIR':
      return {
        ...state,
        pairs: [...state.pairs, action.pair],
        stagedSource: null,
        solution: null,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'ALIGN_REMOVE_PAIR':
      return {
        ...state,
        pairs: state.pairs.filter((p) => p.id !== action.id),
        solution: null,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'ALIGN_CLEAR':
      return {
        ...state,
        pairs: [],
        stagedSource: null,
        solution: null,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'SOLVE_OK':
      return {
        ...state,
        solution: action.solution,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'ready', detail: `rms ${action.solution?.rms.toFixed(4) ?? '–'}` },
      };
    case 'SOLVE_FAIL':
      // Failed runs NEVER overwrite: solution stays null, applied untouched.
      return {
        ...state,
        solution: null,
        solutionError: action.reason,
        registration: { kind: 'manual-rigid', state: 'failed', detail: action.reason },
      };
    case 'ALIGN_APPLY':
      return {
        ...state,
        applied: action.record,
        solution: null,
        solutionError: null,
        registration: { kind: 'manual-rigid', state: 'applied' },
      };
    case 'ALIGN_RESET':
      return {
        ...state,
        pairs: [],
        stagedSource: null,
        solution: null,
        solutionError: null,
        applied: null,
        registration: { kind: 'manual-rigid', state: 'idle' },
      };
    case 'WIPE':
      // Scope wipe: drafts, history, pairs, solutions are session-local and
      // must not leak across cases/models. Pivot/space prefs survive.
      return { ...initialTAState, pivot: state.pivot, space: state.space };
  }
}
