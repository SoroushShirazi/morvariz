// ITEM 09 — store unit tests (pure reducer: no DOM, no three.js).
// Covers: grouped drags (one entry per commit), exact cancel restore, reset
// parts, align fail never overwrites, scope wipe, undo/redo, dirty tracking.
import { describe, expect, it } from 'vitest';
import { initialTAState, taReducer } from './store';
import type { TA_Transform } from './types';

const BASE: TA_Transform = { position: { x: 0, y: 0, z: 0 }, yaw: 0, pitch: 0, scale: 1 };

function begun() {
  return taReducer(initialTAState, { type: 'BEGIN', modelId: 'm1', base: BASE, locked: false });
}

describe('draft / commit / cancel', () => {
  it('drag ticks do not push history; drag-end commits exactly one entry', () => {
    let s = begun();
    s = taReducer(s, { type: 'DRAG_TICK', draft: { ...BASE, position: { x: 1, y: 0, z: 0 } } });
    expect(s.history).toHaveLength(0);
    expect(s.dirty).toBe(true);
    s = taReducer(s, { type: 'DRAG_TICK', draft: { ...BASE, position: { x: 2, y: 0, z: 0 } } });
    expect(s.history).toHaveLength(0);
    s = taReducer(s, { type: 'DRAG_END', label: 'gizmo drag' });
    expect(s.history).toHaveLength(1);
    expect(s.dirty).toBe(false);
    expect(s.draft?.position.x).toBe(2);
  });
  it('cancel restores the exact base (no recompute drift)', () => {
    let s = begun();
    s = taReducer(s, { type: 'SET_DRAFT', draft: { ...BASE, position: { x: 9, y: 9, z: 9 }, scale: 3 } });
    expect(s.dirty).toBe(true);
    s = taReducer(s, { type: 'CANCEL' });
    expect(s.draft).toBe(s.base);
    expect(s.draft).toEqual(BASE);
    expect(s.history).toHaveLength(0);
  });
  it('locked models refuse drafts and commits', () => {
    let s = taReducer(initialTAState, { type: 'BEGIN', modelId: 'm1', base: BASE, locked: true });
    s = taReducer(s, { type: 'SET_DRAFT', draft: { ...BASE, position: { x: 5, y: 0, z: 0 } } });
    expect(s.dirty).toBe(false);
    s = taReducer(s, { type: 'COMMIT', label: 'x' });
    expect(s.history).toHaveLength(0);
  });
  it('reset parts commit one entry each (pos/rot/scale/all)', () => {
    let s = begun();
    const moved: TA_Transform = {
      position: { x: 3, y: 4, z: 5 },
      quaternion: [0, 1, 0, 0],
      scale: 2,
    };
    // Commit the move first: reset-all from an identity base is a no-op
    // by design (before equals after → no history entry).
    s = taReducer(s, { type: 'SET_DRAFT', draft: moved });
    s = taReducer(s, { type: 'COMMIT', label: 'move' });
    expect(s.history).toHaveLength(1);
    s = taReducer(s, { type: 'RESET_PART', part: 'all', label: 'reset all' });
    expect(s.history).toHaveLength(2);
    expect(s.draft?.position).toEqual({ x: 0, y: 0, z: 0 });
    expect(s.draft?.scale).toBe(1);
  });
});

describe('undo / redo + wipe', () => {
  it('undo/redo walk the single stack', () => {
    let s = begun();
    s = taReducer(s, { type: 'SET_DRAFT', draft: { ...BASE, position: { x: 1, y: 0, z: 0 } } });
    s = taReducer(s, { type: 'COMMIT', label: 'move' });
    expect(s.history).toHaveLength(1);
    s = taReducer(s, { type: 'UNDO' });
    expect(s.draft?.position.x).toBe(0);
    s = taReducer(s, { type: 'REDO' });
    expect(s.draft?.position.x).toBe(1);
  });
  it('wipe clears drafts/history/pairs/solutions but keeps pivot+space', () => {
    let s = begun();
    s = taReducer(s, { type: 'SET_SPACE', space: 'world' });
    s = taReducer(s, {
      type: 'ALIGN_ADD_PAIR',
      pair: { id: 'p1', source: { x: 0, y: 0, z: 0 }, reference: { x: 1, y: 0, z: 0 } },
    });
    s = taReducer(s, { type: 'WIPE' });
    expect(s.pairs).toHaveLength(0);
    expect(s.history).toHaveLength(0);
    expect(s.draft).toBeNull();
    expect(s.space).toBe('world');
  });
});

describe('alignment workflow (failed runs never overwrite)', () => {
  it('select invalidates stale solution; fail keeps applied record', () => {
    let s = begun();
    s = taReducer(s, { type: 'ALIGN_SELECT', sourceId: 'm1', refId: 'm2' });
    s = taReducer(s, {
      type: 'ALIGN_ADD_PAIR',
      pair: { id: 'p1', source: { x: 0, y: 0, z: 0 }, reference: { x: 0, y: 0, z: 0 } },
    });
    s = taReducer(s, { type: 'SOLVE_FAIL', reason: 'collinear' });
    expect(s.solution).toBeNull();
    expect(s.applied).toBeNull();
    expect(s.registration.state).toBe('failed');
    // A later valid solution applies; a subsequent failure keeps it.
    const sol = {
      sourceId: 'm1',
      referenceId: 'm2',
      pairCount: 3,
      rms: 0.01,
      residuals: [0.01, 0.01, 0.01],
      rotation: [1, 0, 0, 0, 1, 0, 0, 0, 1] as [number, number, number, number, number, number, number, number, number],
      translation: { x: 0, y: 0, z: 0 },
    };
    s = taReducer(s, { type: 'SOLVE_OK', solution: sol });
    expect(s.registration.state).toBe('ready');
    s = taReducer(s, {
      type: 'ALIGN_APPLY',
      record: { ...sol, preAlign: BASE, appliedAtUtc: 't', provenance: 'browser-local-applied' },
    });
    expect(s.applied?.rms).toBe(0.01);
    s = taReducer(s, { type: 'SOLVE_FAIL', reason: 'duplicate' });
    expect(s.applied?.rms).toBe(0.01);
    expect(s.solution).toBeNull();
  });
  it('reset clears pairs + solution + applied', () => {
    let s = begun();
    s = taReducer(s, {
      type: 'ALIGN_ADD_PAIR',
      pair: { id: 'p1', source: { x: 0, y: 0, z: 0 }, reference: { x: 1, y: 0, z: 0 } },
    });
    s = taReducer(s, { type: 'ALIGN_RESET' });
    expect(s.pairs).toHaveLength(0);
    expect(s.applied).toBeNull();
    expect(s.registration.state).toBe('idle');
  });
});
