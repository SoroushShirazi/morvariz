// MP07 unit tests: column registry resolution, versioned persistence, repair.
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  readWorkspaceLayout,
  resetWorkspaceLayout,
  resolveColumns,
  writeWorkspaceLayout,
  type WorkspaceColumnDef,
} from './dataWorkspace';

const DEFS: WorkspaceColumnDef[] = [
  { id: 'identity', labelKey: 'caseNumber', mandatory: true },
  { id: 'clinic', labelKey: 'clinic', defaultVisible: true },
  { id: 'schedule', labelKey: 'dueDate', defaultVisible: true },
  { id: 'status', labelKey: 'status', defaultVisible: true },
  { id: 'notes', labelKey: 'note', defaultVisible: false },
];

function installMemoryStorage(prefill: Record<string, string> = {}) {
  const store = new Map<string, string>(Object.entries(prefill));
  const ls = {
    getItem: (k: string) => (store.has(k) ? store.get(k)! : null),
    setItem: (k: string, v: string) => void store.set(k, String(v)),
    removeItem: (k: string) => void store.delete(k),
    clear: () => store.clear(),
    get length() { return store.size; },
    key: (i: number) => [...store.keys()][i] ?? null,
  };
  vi.unstubAllGlobals();
  vi.stubGlobal('localStorage', ls);
  return store;
}

beforeEach(() => {
  installMemoryStorage();
});

describe('column resolution', () => {
  it('returns defaults (skipping default-hidden) without a stored layout', () => {
    expect(resolveColumns(DEFS, null).map((d) => d.id)).toEqual(['identity', 'clinic', 'schedule', 'status']);
  });

  it('honors stored order and drops unknown ids and duplicates', () => {
    const stored = { v: 1, columns: ['status', 'identity', 'nope', 'status'] };
    expect(resolveColumns(DEFS, stored).map((d) => d.id)).toEqual(['status', 'identity']);
  });

  it('always restores mandatory columns even when hidden in storage', () => {
    const stored = { v: 1, columns: ['status'] };
    expect(resolveColumns(DEFS, stored).map((d) => d.id)).toEqual(['status', 'identity']);
  });

  it('never re-adds user-hidden columns from a current-version layout', () => {
    const stored = { v: 1, columns: ['identity'] };
    expect(resolveColumns(DEFS, stored).map((d) => d.id)).toEqual(['identity']);
  });

  it('appends registry additions only for outdated stored versions', () => {
    const stored = { v: 0, columns: ['identity'] };
    const ids = resolveColumns(DEFS, stored).map((d) => d.id);
    expect(ids).toContain('clinic');
    expect(ids).toContain('schedule');
    expect(ids).toContain('status');
    expect(ids).not.toContain('notes');
  });
});

describe('persistence', () => {
  it('round-trips a custom layout per workspace without leaking across workspaces', () => {
    writeWorkspaceLayout('cases', { v: 1, columns: ['status', 'identity'] });
    expect(readWorkspaceLayout('cases', DEFS)?.columns).toEqual(['status', 'identity']);
    expect(readWorkspaceLayout('queue-tasks', DEFS)).toBeNull();
  });

  it('resets to defaults and rejects malformed payloads', () => {
    writeWorkspaceLayout('cases', { v: 1, columns: ['status', 'identity'] });
    resetWorkspaceLayout('cases');
    expect(readWorkspaceLayout('cases', DEFS)).toBeNull();
    installMemoryStorage({ 'dl.workspace': 'broken' });
    expect(readWorkspaceLayout('cases', DEFS)).toBeNull();
    installMemoryStorage({ 'dl.workspace': JSON.stringify({ cases: { v: 1, columns: ['nope'] } }) });
    expect(readWorkspaceLayout('cases', DEFS)).toBeNull();
  });
});
