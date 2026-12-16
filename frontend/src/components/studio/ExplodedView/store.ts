// The one Exploded View store: pure reducer + initial state (no React).
//
// The hook (`useExplodedView.ts`) owns animation frames, the bounds cache and
// scope wipes; every state transition goes through this reducer so the full
// transition table is unit-testable without a DOM.
//
// Undo policy: explode state is temporary visualization only. Like camera
// poses and compare slots — which Studio intentionally keeps outside its undo
// stack — explode entries are never pushed to history. Reversibility is
// guaranteed by `snapshots` (exit restores bit-for-bit); see snapshots.ts.

import type { ExplodeAxis, ExplodedViewState, ExplodeStrategy, TransformSnapshot } from './types';
import { clampAmount, EXPLODE_AMOUNT_DEFAULT } from './layout';

export const initialExplodedViewState: ExplodedViewState = {
  activeModelId: null,
  mode: 'off',
  amount: EXPLODE_AMOUNT_DEFAULT,
  strategy: 'radial',
  direction: 'y',
  snapshots: {},
  selected: null,
  isolated: null,
  hidden: [],
  labels: true,
  guides: true,
  animating: false,
};

export type ExplodedViewAction =
  | { type: 'ENTER'; activeModelId: string | null; snapshots: Record<string, TransformSnapshot> }
  | { type: 'EXIT' }
  | { type: 'RESET_DEFAULTS' }
  | { type: 'SET_AMOUNT'; amount: number }
  | { type: 'SET_STRATEGY'; strategy: ExplodeStrategy }
  | { type: 'SET_DIRECTION'; direction: ExplodeAxis }
  | { type: 'SYNC_SELECTION'; selected: string | null }
  | { type: 'TOGGLE_ISOLATE'; id: string; eligibleIds: string[] }
  | { type: 'SET_ISOLATED'; isolated: string | null; hidden: string[] }
  | { type: 'SET_LABELS'; labels: boolean }
  | { type: 'SET_GUIDES'; guides: boolean }
  | { type: 'SET_ANIMATING'; animating: boolean }
  | { type: 'WIPE' };

export function explodedViewReducer(
  state: ExplodedViewState,
  action: ExplodedViewAction,
): ExplodedViewState {
  switch (action.type) {
    case 'ENTER':
      // Fresh snapshot capture every entry: offsets always derive from these
      // bases, so re-entry can never accumulate on top of a previous session.
      return {
        ...state,
        activeModelId: action.activeModelId,
        mode: 'on',
        snapshots: { ...action.snapshots },
        isolated: null,
        hidden: [],
        animating: false,
      };
    case 'EXIT':
      // Snapshots are kept (audit trail for the session); visibility and
      // isolation return to the exact snapshotted values via restoreTransforms.
      return { ...state, mode: 'off', isolated: null, hidden: [], animating: false };
    case 'RESET_DEFAULTS':
      return {
        ...state,
        amount: EXPLODE_AMOUNT_DEFAULT,
        strategy: 'radial',
        direction: 'y',
        isolated: null,
        hidden: [],
      };
    case 'SET_AMOUNT':
      return { ...state, amount: clampAmount(action.amount) };
    case 'SET_STRATEGY':
      return { ...state, strategy: action.strategy };
    case 'SET_DIRECTION':
      return { ...state, direction: action.direction };
    case 'SYNC_SELECTION':
      // Item02 sync: the selection mirror moves, transforms never do.
      // Deselect (null) keeps mode, snapshots, offsets and isolation intact.
      return { ...state, selected: action.selected };
    case 'TOGGLE_ISOLATE': {
      // Locked (ineligible) models can never be soloed; toggling the soloed
      // model releases it. Hidden set is derived so exit can restore exactly.
      if (!action.eligibleIds.includes(action.id)) return state;
      if (state.isolated === action.id) return { ...state, isolated: null, hidden: [] };
      return {
        ...state,
        isolated: action.id,
        hidden: action.eligibleIds.filter((id) => id !== action.id),
      };
    }
    case 'SET_ISOLATED':
      return { ...state, isolated: action.isolated, hidden: [...action.hidden] };
    case 'SET_LABELS':
      return { ...state, labels: action.labels };
    case 'SET_GUIDES':
      return { ...state, guides: action.guides };
    case 'SET_ANIMATING':
      return { ...state, animating: action.animating };
    case 'WIPE':
      // Case/model switch (Studio §3.1 wipe rule): no previous-case state may
      // survive — fresh object, every field back to default.
      return {
        activeModelId: null,
        mode: 'off',
        amount: EXPLODE_AMOUNT_DEFAULT,
        strategy: 'radial',
        direction: 'y',
        snapshots: {},
        selected: null,
        isolated: null,
        hidden: [],
        labels: true,
        guides: true,
        animating: false,
      };
  }
}
