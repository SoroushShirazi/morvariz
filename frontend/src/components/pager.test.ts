// MP09 unit tests: shared Pager contract (single prev/next + page/size).
import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { createElement } from 'react';
import { PAGE_SIZES, Pager, parsePageSize } from './ui';
import { LangProvider } from '../i18n/lang';

function pager(page: number, pages: number, size = 25) {
  return renderToStaticMarkup(
    createElement(LangProvider, { children:
      createElement(Pager, {
        page, pages, size,
        prevLabel: 'Previous', nextLabel: 'Next', sizeLabel: 'Page size',
        onPrev: () => {}, onNext: () => {}, onSizeChange: () => {},
      }),
    }),
  );
}

describe('parsePageSize', () => {
  it('accepts known sizes, defaults to 25 otherwise', () => {
    expect(parsePageSize('10')).toBe(10);
    expect(parsePageSize('100')).toBe(100);
    expect(parsePageSize(null)).toBe(25);
    expect(parsePageSize('999')).toBe(25);
    expect(parsePageSize('abc')).toBe(25);
  });

  it('exposes the shared size contract', () => {
    expect(PAGE_SIZES).toEqual([10, 25, 50, 100]);
  });
});

describe('Pager', () => {
  it('renders the page counter and both navigation labels', () => {
    const html = pager(2, 5);
    expect(html).toContain('/');
    expect(html).toContain('aria-label="Previous"');
    expect(html).toContain('aria-label="Next"');
  });

  it('disables prev on the first page and next on the last page', () => {
    const first = pager(1, 3);
    const last = pager(3, 3);
    // Exactly one disabled button per edge case.
    expect((first.match(/disabled=""/g) ?? []).length).toBe(1);
    expect((last.match(/disabled=""/g) ?? []).length).toBe(1);
    expect(first).toContain('aria-label="Previous"');
    expect(last).toContain('aria-label="Next"');
  });

  it('marks the active page size option as selected', () => {
    const html = pager(1, 4, 50);
    expect(html).toContain('value="50"');
    expect(html).toContain('selected');
  });
});
