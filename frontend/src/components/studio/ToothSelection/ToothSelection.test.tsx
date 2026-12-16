// ITEM 02 — Tooth Selection unit tests (logic + static markup, no DOM/jsdom).
// Mirrors ToothNumbering.cs authority: 32 permanent + 20 deciduous, Universal/Palmer
// spot checks against the server formulas, store single-source rules, and the
// model-level-only 3D sync contract.
import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { createElement } from 'react';
import { strings } from '../../../i18n/strings';
import { LangProvider } from '../../../i18n/lang';
import {
  allTeeth,
  archDisplayRows,
  describeFdi,
  isFdi,
  resolveToothStatus,
  screenReaderLabel,
  teethOfDentition,
} from './fdi';
import { initialToothSelectionState, serializeSelection, toothSelectionReducer } from './store';
import type { ToothSelectionState } from './store';
import { FDI_SEGMENTATION_STATUS, isClinicalSegmentUsable, resolveViewportSync } from './sync';
import { ToothArchMap } from './ToothArchMap';
import { ToothInfoPanel } from './ToothInfoPanel';

const fa = strings.fa;

function mapMarkup(viewState: 'success' | 'empty') {
  return renderToStaticMarkup(
    createElement(LangProvider, {
      children: createElement(ToothArchMap, {
        dentition: 'permanent',
        onDentitionChange: () => {},
        selected: ['16'],
        focused: '16',
        onSelect: () => {},
        onFocusCode: () => {},
        onHoverCode: () => {},
        viewState,
      }),
    }),
  );
}

describe('FDI catalog (mirrors ToothNumbering.cs)', () => {
  it('holds 52 positions: 32 permanent + 20 deciduous', () => {
    expect(allTeeth()).toHaveLength(52);
    expect(teethOfDentition('permanent')).toHaveLength(32);
    expect(teethOfDentition('deciduous')).toHaveLength(20);
  });

  it('describes 16 as permanent upper-right first molar', () => {
    const t = describeFdi('16');
    expect(t).not.toBeNull();
    expect(t).toMatchObject({ code: '16', dentition: 'permanent', arch: 'maxilla', quadrant: 1, position: 6, kind: 'molar' });
  });

  it('describes 85 as deciduous lower-right molar', () => {
    const t = describeFdi('85');
    expect(t).not.toBeNull();
    expect(t).toMatchObject({ code: '85', dentition: 'deciduous', arch: 'mandible', quadrant: 8, position: 5 });
  });

  it('rejects anything outside the catalog', () => {
    expect(describeFdi('99')).toBeNull();
    expect(describeFdi('')).toBeNull();
    expect(describeFdi('1')).toBeNull();
    expect(isFdi('16')).toBe(true);
    expect(isFdi(' 16 ')).toBe(true);
    expect(isFdi('99')).toBe(false);
  });

  it('derives Universal notation per the server formulas', () => {
    expect(describeFdi('11')?.universal).toBe('8');
    expect(describeFdi('28')?.universal).toBe('16');
    expect(describeFdi('31')?.universal).toBe('24');
    expect(describeFdi('41')?.universal).toBe('32');
    expect(describeFdi('51')?.universal).toBe('E');
    expect(describeFdi('85')?.universal).toBe('T');
  });

  it('derives Palmer notation per the server formulas', () => {
    expect(describeFdi('11')?.palmer).toBe('1┘');
    expect(describeFdi('21')?.palmer).toBe('└1');
    expect(describeFdi('31')?.palmer).toBe('┌1');
    expect(describeFdi('41')?.palmer).toBe('1┐');
    expect(describeFdi('51')?.palmer).toBe('A┘');
  });
});

describe('arch display rows (anatomical LTR)', () => {
  it('puts patient-right first on the viewer’s left', () => {
    const rows = archDisplayRows('permanent');
    expect(rows.upperRight.map((t) => t.code)[0]).toBe('18');
    expect(rows.upperRight.map((t) => t.code).slice(-1)[0]).toBe('11');
    expect(rows.upperLeft.map((t) => t.code)[0]).toBe('21');
    expect(rows.lowerLeft.map((t) => t.code)[0]).toBe('31');
    expect(rows.lowerRight.map((t) => t.code)[0]).toBe('48');
  });

  it('covers deciduous geography too', () => {
    const rows = archDisplayRows('deciduous');
    expect(rows.upperRight.map((t) => t.code)[0]).toBe('55');
    expect(rows.upperLeft.map((t) => t.code)[0]).toBe('61');
  });
});

describe('case-aware status precedence', () => {
  const ctx = {
    inCase: new Set(['16']),
    restoration: new Set(['16', '21']),
    pendingDesign: new Set(['21']),
    blocked: new Set(['26']),
  };
  it('resolves invalid > blocked > pending > restoration > inCase > anatomical', () => {
    expect(resolveToothStatus('99', ctx)).toBe('invalid');
    expect(resolveToothStatus('26', ctx)).toBe('blocked');
    expect(resolveToothStatus('21', ctx)).toBe('pendingDesign');
    expect(resolveToothStatus('16', ctx)).toBe('restoration');
    expect(resolveToothStatus('11', { ...ctx, inCase: new Set(['11']) })).toBe('inCase');
    expect(resolveToothStatus('11', ctx)).toBe('anatomical');
  });
});

describe('selection store (single source of truth)', () => {
  const s0: ToothSelectionState = initialToothSelectionState;
  it('single mode replaces the selection and records origin', () => {
    const s1 = toothSelectionReducer(s0, { type: 'select', code: '16', origin: 'map' });
    const s2 = toothSelectionReducer(s1, { type: 'select', code: '21', origin: 'panel' });
    expect(s2.selected).toEqual(['21']);
    expect(s2.focused).toBe('21');
    expect(s2.origin).toBe('panel');
  });
  it('multiple mode accumulates; toggle removes', () => {
    const multi: ToothSelectionState = { ...s0, mode: 'multiple' };
    const s1 = toothSelectionReducer(multi, { type: 'select', code: '16', origin: 'map' });
    const s2 = toothSelectionReducer(s1, { type: 'toggle', code: '21', origin: 'map' });
    expect(s2.selected).toEqual(['16', '21']);
    const s3 = toothSelectionReducer(s2, { type: 'toggle', code: '16', origin: 'map' });
    expect(s3.selected).toEqual(['21']);
  });
  it('narrowing to single keeps the most recent code', () => {
    const multi: ToothSelectionState = { ...s0, mode: 'multiple', selected: ['16', '21'] };
    expect(toothSelectionReducer(multi, { type: 'mode/set', mode: 'single' }).selected).toEqual(['21']);
  });
  it('switching case clears selection; switching dentition clears cross-dentition focus', () => {
    const s1: ToothSelectionState = { ...s0, activeCaseId: 'c1', selected: ['16'], focused: '16' };
    expect(toothSelectionReducer(s1, { type: 'case/set', caseId: 'c2' }).selected).toEqual([]);
    const moved = toothSelectionReducer(s1, { type: 'dentition/set', dentition: 'deciduous' });
    expect(moved.focused).toBeNull();
    expect(moved.dentition).toBe('deciduous');
  });
  it('invalid codes are recorded as invalid and never selected', () => {
    const s1 = toothSelectionReducer(s0, { type: 'select', code: '99', origin: 'map' });
    expect(s1.selected).toEqual([]);
    expect(s1.validity['99']).toBe(false);
  });
  it('serialization strips hover and drops invalid codes', () => {
    const s1: ToothSelectionState = { ...s0, activeCaseId: 'c1', selected: ['16', '99'], hovered: '21', origin: 'map' };
    expect(serializeSelection(s1)).toEqual({ caseId: 'c1', dentition: 'permanent', selected: ['16'], mode: 'single', origin: 'map' });
  });
});

describe('2D↔3D sync rule (model-level only)', () => {
  it('stays model-level and never maps FDI to a mesh fragment', () => {
    expect(FDI_SEGMENTATION_STATUS).toBe('absent');
    expect(resolveViewportSync([], [{ id: 'm1' }])).toEqual({ kind: 'none', modelId: null });
    expect(resolveViewportSync(['16'], [])).toEqual({ kind: 'none', modelId: null });
    expect(resolveViewportSync(['99'], [{ id: 'm1' }])).toEqual({ kind: 'none', modelId: null });
    expect(resolveViewportSync(['16'], [{ id: 'm1' }, { id: 'm2' }])).toEqual({ kind: 'model', modelId: 'm1' });
  });
  it('rejects clinical segments while segmentation is absent', () => {
    expect(isClinicalSegmentUsable({ modelId: 'm1', fdi: '16' })).toBe(false);
  });
});

describe('screen-reader labels', () => {
  it('names quadrant, kind, position, and FDI from dictionary keys', () => {
    const t = describeFdi('16');
    expect(t).not.toBeNull();
    const label = screenReaderLabel(fa, t!);
    expect(label).toContain('FDI 16');
    expect(label).toContain(fa.chartUpperRight);
    expect(label).toContain(fa.kindMolar);
  });
});

describe('arch map markup', () => {
  it('renders an LTR grid with roving tabindex and pressed state', () => {
    const html = mapMarkup('success');
    expect(html).toContain('dir="ltr"');
    expect(html).toContain('data-tooth="16"');
    expect(html).toContain('aria-pressed="true"');
    expect(html).toContain('tabindex="0"');
    expect(html).toContain('min-h-[44px]');
  });
  it('renders the empty state without teeth', () => {
    const html = mapMarkup('empty');
    expect(html).toContain(fa.chartEmptyDentition);
  });
});

describe('info panel markup', () => {
  it('shows FDI identity for a selected tooth', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(ToothInfoPanel, { code: '16', selected: ['16'] }),
      }),
    );
    expect(html).toContain('FDI 16');
    expect(html).toContain(fa.chartDetails);
  });
  it('asks for a selection when empty', () => {
    const html = renderToStaticMarkup(
      createElement(LangProvider, {
        children: createElement(ToothInfoPanel, { code: null, selected: [] }),
      }),
    );
    expect(html).toContain(fa.chartSelectTooth);
  });
});
