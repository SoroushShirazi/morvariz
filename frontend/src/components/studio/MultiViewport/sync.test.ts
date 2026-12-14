// ITEM 10 — sync engine tests: explicit modes, source-of-truth, loop guards.
import { describe, expect, it } from 'vitest';
import { SyncGuard, applySyncMode, propagateToFollowers } from './sync';
import type { CameraState } from './types';

const source: CameraState = { position: { x: 5, y: 5, z: 5 }, target: { x: 1, y: 1, z: 1 } };
const follower: CameraState = { position: { x: 0, y: 0, z: 10 }, target: { x: 0, y: 0, z: 0 } };

describe('sync modes', () => {
  it('off leaves the follower untouched (same reference)', () => {
    expect(applySyncMode(source, follower, 'off')).toBe(follower);
  });
  it('full adopts the source pose without mutating the source', () => {
    const out = applySyncMode(source, follower, 'full');
    expect(out).toEqual(source);
    expect(out).not.toBe(source);
    expect(source).toEqual({ position: { x: 5, y: 5, z: 5 }, target: { x: 1, y: 1, z: 1 } });
  });
  it('target translates the follower, preserving orientation + zoom', () => {
    const before = Math.hypot(
      follower.position.x - follower.target.x,
      follower.position.y - follower.target.y,
      follower.position.z - follower.target.z,
    );
    const out = applySyncMode(source, follower, 'target');
    expect(out.target).toEqual(source.target);
    const after = Math.hypot(out.position.x - out.target.x, out.position.y - out.target.y, out.position.z - out.target.z);
    expect(after).toBeCloseTo(before, 12);
  });
  it('orientation keeps follower target + distance, adopts source direction', () => {
    const out = applySyncMode(source, follower, 'orientation');
    expect(out.target).toEqual(follower.target);
    const dist = Math.hypot(out.position.x - out.target.x, out.position.y - out.target.y, out.position.z - out.target.z);
    expect(dist).toBeCloseTo(10, 12);
    // Same direction as the source (both normalized).
    const dir = (s: CameraState) => {
      const dx = s.position.x - s.target.x;
      const dy = s.position.y - s.target.y;
      const dz = s.position.z - s.target.z;
      const l = Math.hypot(dx, dy, dz);
      return [dx / l, dy / l, dz / l];
    };
    const a = dir(out);
    const b = dir(source);
    expect(a[0]).toBeCloseTo(b[0], 12);
    expect(a[1]).toBeCloseTo(b[1], 12);
    expect(a[2]).toBeCloseTo(b[2], 12);
  });
  it('zoom keeps follower target + direction, adopts source distance', () => {
    const out = applySyncMode(source, follower, 'zoom');
    expect(out.target).toEqual(follower.target);
    const srcDist = Math.hypot(
      source.position.x - source.target.x,
      source.position.y - source.target.y,
      source.position.z - source.target.z,
    );
    const got = Math.hypot(out.position.x - out.target.x, out.position.y - out.target.y, out.position.z - out.target.z);
    expect(got).toBeCloseTo(srcDist, 12);
  });
});

describe('source-of-truth + loop guard', () => {
  it('propagate keeps the source reference and maps followers', () => {
    const states = { a: source, b: follower };
    const next = propagateToFollowers({ states, sourceId: 'a', mode: 'full' });
    expect(next.a).toBe(source);
    expect(next.b).toEqual(source);
    expect(next.b).not.toBe(follower);
  });
  it('off and unknown sources return the input untouched', () => {
    const states = { a: source, b: follower };
    expect(propagateToFollowers({ states, sourceId: 'a', mode: 'off' })).toBe(states);
    expect(propagateToFollowers({ states, sourceId: 'zzz', mode: 'full' })).toBe(states);
  });
  it('SyncGuard refuses re-entry (follower echo dropped), releases on end', () => {
    const guard = new SyncGuard();
    expect(guard.begin('vp-1')).toBe(true);
    expect(guard.syncing).toBe(true);
    // Echo from a follower while propagation is open: refused.
    expect(guard.begin('vp-2')).toBe(false);
    guard.end('vp-1');
    expect(guard.syncing).toBe(false);
    expect(guard.begin('vp-2')).toBe(true);
    guard.end('vp-2');
  });
});
