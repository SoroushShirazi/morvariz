// MP05 unit tests: journey registry integrity + versioned progress lifecycle.
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Lang } from '../i18n/strings';
import {
  JOURNEYS,
  LEARN_CONTENT_VERSION,
  LESSONS,
  completeLesson,
  dismissJourney,
  isLessonComplete,
  isLessonStale,
  journeyProgress,
  readLearnProgress,
  resetLearnProgress,
  setActiveJourney,
} from './academyLearn';

const LANGS: Lang[] = ['fa', 'en', 'ar', 'de', 'ru'];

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
  vi.stubGlobal('localStorage', ls);
  return store;
}

beforeEach(() => {
  vi.unstubAllGlobals();
  installMemoryStorage();
});

describe('registry', () => {
  it('has 12 journeys of 2-3 lessons with unique ids and valid references', () => {
    expect(JOURNEYS).toHaveLength(12);
    const lessonIds = new Set(LESSONS.map((l) => l.id));
    expect(lessonIds.size).toBe(LESSONS.length);
    for (const j of JOURNEYS) {
      expect(j.lessonIds.length).toBeGreaterThanOrEqual(2);
      expect(j.lessonIds.length).toBeLessThanOrEqual(3);
      for (const id of j.lessonIds) expect(lessonIds.has(id)).toBe(true);
    }
  });

  it('every lesson carries localized objective, body, steps and mistakes', () => {
    for (const l of LESSONS) {
      expect(l.titleKey.length).toBeGreaterThan(0);
      expect(l.objectiveKey.length).toBeGreaterThan(0);
      for (const lang of LANGS) {
        expect(l.body[lang].length, `${l.id} body[${lang}]`).toBeGreaterThanOrEqual(1);
        expect(l.steps[lang].length, `${l.id} steps[${lang}]`).toBeGreaterThanOrEqual(1);
        expect(l.mistakes[lang].length, `${l.id} mistakes[${lang}]`).toBeGreaterThanOrEqual(1);
        for (const p of [...l.body[lang], ...l.steps[lang], ...l.mistakes[lang]]) {
          expect(p.trim().length, `${l.id} paragraph[${lang}]`).toBeGreaterThan(0);
        }
      }
      if (l.warning) for (const lang of LANGS) expect(l.warning[lang].trim().length).toBeGreaterThan(0);
    }
  });

  it('check exercises have localized content and a valid answer index', () => {
    for (const l of LESSONS) {
      if (l.exercise?.kind === 'check') {
        for (const lang of LANGS) {
          expect(l.exercise.question[lang].trim().length).toBeGreaterThan(0);
          expect(l.exercise.explanation[lang].trim().length).toBeGreaterThan(0);
          expect(l.exercise.options[lang].length).toBeGreaterThanOrEqual(2);
        }
        expect(l.exercise.answer).toBeGreaterThanOrEqual(0);
        const optionCount = l.exercise.options.en.length;
        for (const lang of LANGS) expect(l.exercise.options[lang].length).toBe(optionCount);
        expect(l.exercise.answer).toBeLessThan(optionCount);
      } else if (l.exercise?.kind === 'visit') {
        for (const lang of LANGS) expect(l.exercise.verifyLabel[lang].trim().length).toBeGreaterThan(0);
      }
    }
  });
});

describe('progress', () => {
  it('completes lessons pinned to the content version and tracks journeys', () => {
    expect(isLessonComplete(readLearnProgress(), 'welcome-tour')).toBe(false);
    completeLesson('welcome-tour');
    const p = readLearnProgress();
    expect(isLessonComplete(p, 'welcome-tour')).toBe(true);
    expect(p.activeJourney).toBe('start');
    expect(journeyProgress(p, 'start')).toEqual({ done: 1, total: 3 });
  });

  it('flags older-version completions as stale without resetting them', () => {
    installMemoryStorage({ 'dl.academy': JSON.stringify({ v: 2, completed: { 'welcome-tour': { v: 1, at: 1 } }, activeJourney: null, lastLesson: {}, dismissed: [] }) });
    const p = readLearnProgress();
    expect(isLessonComplete(p, 'welcome-tour')).toBe(false);
    expect(isLessonStale(p, 'welcome-tour')).toBe(true);
  });

  it('dismisses and resets without touching other state', () => {
    completeLesson('your-queue');
    dismissJourney('cases');
    expect(readLearnProgress().dismissed).toContain('cases');
    setActiveJourney('cases');
    expect(readLearnProgress().activeJourney).toBe('cases');
    resetLearnProgress();
    expect(readLearnProgress().completed).toEqual({});
  });

  it('rejects malformed payloads instead of repairing them', () => {
    installMemoryStorage({ 'dl.academy': 'broken' });
    expect(readLearnProgress().completed).toEqual({});
    expect(LEARN_CONTENT_VERSION).toBe(2);
  });

  it('tour steps are localized in every language', async () => {
    const mod = await import('./academyLearn');
    expect(mod.FIRST_STEPS_TOUR.length).toBeGreaterThanOrEqual(1);
    for (const s of mod.FIRST_STEPS_TOUR) {
      for (const lang of LANGS) expect(s.body[lang].trim().length).toBeGreaterThan(0);
    }
  });
});

describe('tour + visits', () => {
  it('starts, advances and ends a tour with persistence', async () => {
    const mod = await import('./academyLearn');
    expect(mod.readTour()).toBeNull();
    mod.startTour('first-steps');
    expect(mod.readTour()).toEqual({ tourId: 'first-steps', ix: 0 });
    mod.tourGoto(2);
    expect(mod.readTour()?.ix).toBe(2);
    mod.endTour();
    expect(mod.readTour()).toBeNull();
  });

  it('records shell module visits per org and verifies exercises', async () => {
    const mod = await import('./academyLearn');
    expect(mod.hasVisitedModule('org-1', '/cases')).toBe(false);
    mod.recordLearnRouteVisit('org-1', '/org/org-1/cases');
    mod.recordLearnRouteVisit('org-1', '/org/org-1/cases/abc123');
    expect(mod.hasVisitedModule('org-1', '/cases')).toBe(true);
    expect(mod.hasVisitedModule('org-2', '/cases')).toBe(false);
    expect(mod.hasVisitedModule('org-1', '/queue')).toBe(false);
  });

  it('ignores non-module and unknown paths', async () => {
    const mod = await import('./academyLearn');
    mod.recordLearnRouteVisit('org-1', '/login');
    mod.recordLearnRouteVisit('org-1', '/org/org-1/no-such-module');
    expect(mod.hasVisitedModule('org-1', '/no-such-module')).toBe(false);
    expect(mod.hasVisitedModule('org-1', '/login')).toBe(false);
  });
});
