// ITEM 02 — Tooth Selection, STEP B: single source of truth for the active Studio context.
//
// One store owns: activeCaseId, activeDentition, the selected FDI set, selection mode,
// focused + hovered codes, the origin that produced the selection, and per-code validity.
// The 2D arch map and the info panel both read this store — they can never disagree.
//
// Rules enforced here:
//   * Selection ≠ treatment: selecting a tooth creates no case line, no measurement,
//     no revision request. Persistence reuses existing server fields only
//     (CaseLine.Tooth strings, DesignRevisionRequest.Tooth?, CaseMeasurement.Tooth?
//     manual labels) and happens outside this store, explicitly, by the caller.
//   * Temporary hover is never persisted: `serializeSelection` strips `hovered` and
//     drops invalid codes, so hover state cannot leak into a save payload.
//   * Dentition is explicit: switching dentition keeps the selection set intact but
//     clears focus when the focused code is not in the new dentition.

import { useMemo, useReducer } from 'react';
import { isValidFdiTooth } from '../../../utils/tooth';
import type { Dentition } from './fdi';

export type SelectionMode = 'single' | 'multiple';
export type SelectionOrigin = 'map' | 'panel' | 'measurement' | 'restored';

export interface ToothSelectionState {
  activeCaseId: string | null;
  dentition: Dentition;
  /** Canonical FDI codes, insertion-ordered, validity-gated at write time. */
  selected: string[];
  mode: SelectionMode;
  focused: string | null;
  /** Ephemeral pointer hover. Memory-only by contract — never serialized. */
  hovered: string | null;
  origin: SelectionOrigin | null;
  /** Validity snapshot for every code ever selected in this session. */
  validity: Record<string, boolean>;
}

export const initialToothSelectionState: ToothSelectionState = {
  activeCaseId: null,
  dentition: 'permanent',
  selected: [],
  mode: 'single',
  focused: null,
  hovered: null,
  origin: null,
  validity: {},
};

export type ToothSelectionAction =
  | { type: 'case/set'; caseId: string | null }
  | { type: 'dentition/set'; dentition: Dentition }
  | { type: 'mode/set'; mode: SelectionMode }
  | { type: 'select'; code: string; origin: SelectionOrigin }
  | { type: 'toggle'; code: string; origin: SelectionOrigin }
  | { type: 'remove'; code: string }
  | { type: 'clear' }
  | { type: 'focus/set'; code: string | null }
  | { type: 'hover/set'; code: string | null };

function dentitionOf(code: string): Dentition | null {
  const q = code.charAt(0);
  if (q >= '1' && q <= '4') return 'permanent';
  if (q >= '5' && q <= '8') return 'deciduous';
  return null;
}

function withValidity(validity: Record<string, boolean>, code: string): Record<string, boolean> {
  if (Object.prototype.hasOwnProperty.call(validity, code)) return validity;
  return { ...validity, [code]: isValidFdiTooth(code) };
}

export function toothSelectionReducer(state: ToothSelectionState, action: ToothSelectionAction): ToothSelectionState {
  switch (action.type) {
    case 'case/set': {
      if (state.activeCaseId === action.caseId) return state;
      return { ...state, activeCaseId: action.caseId, selected: [], focused: null, hovered: null, origin: null };
    }
    case 'dentition/set': {
      if (state.dentition === action.dentition) return state;
      const focusKept = state.focused !== null && dentitionOf(state.focused) === action.dentition;
      return { ...state, dentition: action.dentition, focused: focusKept ? state.focused : null, hovered: null };
    }
    case 'mode/set': {
      if (state.mode === action.mode) return state;
      // Narrowing to single keeps the most recent selection (last in insertion order).
      const selected = action.mode === 'single' ? state.selected.slice(-1) : state.selected;
      return { ...state, mode: action.mode, selected };
    }
    case 'select': {
      const code = action.code.trim();
      if (!isValidFdiTooth(code)) {
        return { ...state, validity: withValidity(state.validity, code), origin: action.origin };
      }
      if (state.mode === 'single') {
        if (state.selected.length === 1 && state.selected[0] === code) {
          return { ...state, focused: code, origin: action.origin, validity: withValidity(state.validity, code) };
        }
        return {
          ...state,
          selected: [code],
          focused: code,
          origin: action.origin,
          validity: withValidity(state.validity, code),
        };
      }
      if (state.selected.includes(code)) {
        return { ...state, focused: code, origin: action.origin, validity: withValidity(state.validity, code) };
      }
      return {
        ...state,
        selected: [...state.selected, code],
        focused: code,
        origin: action.origin,
        validity: withValidity(state.validity, code),
      };
    }
    case 'toggle': {
      const code = action.code.trim();
      if (!isValidFdiTooth(code)) {
        return { ...state, validity: withValidity(state.validity, code), origin: action.origin };
      }
      if (state.selected.includes(code)) {
        const selected = state.selected.filter((c) => c !== code);
        return {
          ...state,
          selected,
          focused: state.focused === code ? (selected[selected.length - 1] ?? null) : state.focused,
          origin: action.origin,
          validity: withValidity(state.validity, code),
        };
      }
      return toothSelectionReducer(state, { type: 'select', code, origin: action.origin });
    }
    case 'remove': {
      const code = action.code.trim();
      if (!state.selected.includes(code)) return state;
      const selected = state.selected.filter((c) => c !== code);
      return {
        ...state,
        selected,
        focused: state.focused === code ? (selected[selected.length - 1] ?? null) : state.focused,
      };
    }
    case 'clear':
      if (state.selected.length === 0 && state.focused === null) return state;
      return { ...state, selected: [], focused: null, origin: null };
    case 'focus/set':
      return { ...state, focused: action.code };
    case 'hover/set':
      return { ...state, hovered: action.code };
    default:
      return state;
  }
}

export interface SerializedToothSelection {
  caseId: string | null;
  dentition: Dentition;
  /** Valid FDI codes only. Hover is stripped; invalid codes are dropped. */
  selected: string[];
  mode: SelectionMode;
  origin: SelectionOrigin | null;
}

/**
 * The only sanctioned path from store → save payload. Callers map `selected`
 * onto existing server fields (CaseLine.Tooth strings, DesignRevisionRequest.Tooth?,
 * CaseMeasurement.Tooth? manual labels). No new backend entity is introduced.
 */
export function serializeSelection(state: ToothSelectionState): SerializedToothSelection {
  return {
    caseId: state.activeCaseId,
    dentition: state.dentition,
    selected: state.selected.filter((c) => isValidFdiTooth(c)),
    mode: state.mode,
    origin: state.origin,
  };
}

/** Primary hook for the Studio context. Map + panel share one instance. */
export function useToothSelection(initial?: Partial<ToothSelectionState>) {
  const [state, dispatch] = useReducer(toothSelectionReducer, { ...initialToothSelectionState, ...initial });
  const api = useMemo(
    () => ({
      setCase: (caseId: string | null) => dispatch({ type: 'case/set', caseId }),
      setDentition: (dentition: Dentition) => dispatch({ type: 'dentition/set', dentition }),
      setMode: (mode: SelectionMode) => dispatch({ type: 'mode/set', mode }),
      select: (code: string, origin: SelectionOrigin) => dispatch({ type: 'select', code, origin }),
      toggle: (code: string, origin: SelectionOrigin) => dispatch({ type: 'toggle', code, origin }),
      remove: (code: string) => dispatch({ type: 'remove', code }),
      clear: () => dispatch({ type: 'clear' }),
      setFocus: (code: string | null) => dispatch({ type: 'focus/set', code }),
      setHover: (code: string | null) => dispatch({ type: 'hover/set', code }),
    }),
    [],
  );
  return [state, api] as const;
}

/** Convenience: the single active FDI in `single` mode (null when empty/multiple). */
export function activeFdi(state: ToothSelectionState): string | null {
  return state.selected.length === 1 ? state.selected[0] : null;
}
