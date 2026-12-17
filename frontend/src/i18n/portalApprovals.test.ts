// Portal approvals canApprove + denied states: fa/ar snapshots (dir=rtl,
// Jalali), permission-gating fallback, honest empty/denied copy parity.
import { describe, expect, it } from 'vitest';
import { formatDateTime } from './format';
import { dirOf } from './lang';
import { portalCollaborationStrings } from './portalCollaborationStrings';
import { resolvePortalCanApprove } from '../pages/portalApprovalAccess';

const NOON = '2026-11-05T12:00:00.000Z';

describe('portal approvals denied copy', () => {
  it('exists in all four locales with no placeholders', () => {
    for (const lang of ['fa', 'en', 'ar', 'de', 'ru'] as const) {
      const copy = portalCollaborationStrings[lang].collabNoApprovePermission;
      expect(copy.trim().length).toBeGreaterThan(0);
      expect(copy).not.toMatch(/\{.+\}/);
    }
  });

  it('fa snapshot: record-decision form title + denied copy (rtl)', () => {
    expect(dirOf('fa')).toBe('rtl');
    expect(portalCollaborationStrings.fa.collabApprovalNew).toBe('ثبت تصمیم');
    expect(portalCollaborationStrings.fa.collabNoApprovePermission).toContain('مجاز نیست');
  });

  it('ar snapshot: record-decision form title + denied copy (rtl)', () => {
    expect(dirOf('ar')).toBe('rtl');
    expect(portalCollaborationStrings.ar.collabApprovalNew).toBe('تسجيل القرار');
    expect(portalCollaborationStrings.ar.collabNoApprovePermission).toContain('غير مسموح');
  });

  it('renders Jalali for fa and Gregorian for ar on approval timestamps', () => {
    expect(formatDateTime(NOON, 'fa')).toContain('۱۴۰۵');
    expect(formatDateTime(NOON, 'ar')).toContain('٢٠٢٦');
  });
});

describe('resolvePortalCanApprove', () => {
  it('hides the form while the projection is loading', () => {
    expect(resolvePortalCanApprove(null, true)).toBe(false);
    expect(resolvePortalCanApprove(undefined, true)).toBe(false);
  });

  it('exposes the server canApprove flag ANDed with the case-level write gate', () => {
    expect(resolvePortalCanApprove({ canApprove: true, permissions: ['portal.approve'] }, true)).toBe(true);
    expect(resolvePortalCanApprove({ canApprove: true, permissions: ['portal.approve'] }, false)).toBe(false);
    expect(resolvePortalCanApprove({ canApprove: false, permissions: [] }, true)).toBe(false);
  });

  it('falls back to the permissions array, then to the legacy write gate', () => {
    expect(resolvePortalCanApprove({ permissions: ['portal.read', 'portal.approve'] }, true)).toBe(true);
    expect(resolvePortalCanApprove({ permissions: ['portal.read'] }, true)).toBe(false);
    expect(resolvePortalCanApprove({}, true)).toBe(true);
    expect(resolvePortalCanApprove({}, false)).toBe(false);
  });
});
