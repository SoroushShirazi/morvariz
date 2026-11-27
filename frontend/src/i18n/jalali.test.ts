import { describe, expect, it } from 'vitest';
import { fromJalali, isoToYmd, jalaliMonthLength, toJalali } from './jalali';

describe('jalali conversion', () => {
  it('maps 2026-11-26 to 1405-09-05', () => {
    expect(toJalali({ y: 2026, m: 11, d: 26 })).toEqual({ y: 1405, m: 9, d: 5 });
  });
  it('maps 1405-09-05 back to 2026-11-26', () => {
    expect(fromJalali({ y: 1405, m: 9, d: 5 })).toEqual({ y: 2026, m: 11, d: 26 });
  });
  it('knows Nowruz', () => {
    expect(fromJalali({ y: 1405, m: 1, d: 1 })).toEqual({ y: 2026, m: 3, d: 21 });
    expect(toJalali({ y: 2026, m: 3, d: 21 })).toEqual({ y: 1405, m: 1, d: 1 });
  });
  it('has the right month lengths for 1405', () => {
    expect(jalaliMonthLength(1405, 1)).toBe(31);
    expect(jalaliMonthLength(1405, 7)).toBe(30);
    expect([29, 30]).toContain(jalaliMonthLength(1405, 12));
  });
  it('parses iso dates', () => {
    expect(isoToYmd('2026-11-26')).toEqual({ y: 2026, m: 11, d: 26 });
  });
});
