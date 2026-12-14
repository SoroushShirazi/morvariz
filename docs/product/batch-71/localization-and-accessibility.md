# Localization and Accessibility

## Locales (FA/EN/AR/DE, RTL/LTR)
- New keys ×4 verified present (4 occurrences each): governance, governanceHint,
  pendingApprovals, orgProfile, recentActivity, noPendingItems, colResource,
  roleCoverage, noUncoveredPermissions, compareRoles, compareFirst, compareSecond,
  onlyInFirst, onlyInSecond, inBoth.
- Unknown statuses/actions render raw (member status fallback, audit action verbatim) —
  never crash on new server-side values.
- RTL proven by mocked browser tests (fa overview heading `راهبری`, dir=rtl,
  Persian labels); LTR (en) across the new suites.

## Accessibility
- Overview cards are definition lists with labeled links; nav entry uses the standard
  link pattern with visible focus.
- Filters are labeled selects/inputs with a real submit + reset; pager keeps the
  Batch67 labeled pattern (prev/next + page/size).
- Compare view uses real `<select>`s with labels; results are definition lists (no
  color-only meaning — text diffs, not just colors).
- Confirm/Reason dialogs for remove/revoke/approve/reject (keyboard accessible, Escape,
  focus return per shared Dialog); 44px targets preserved.
- `role=alert` errors with retry; text empty states; `aria-expanded` on expandable rows;
  revoke button absent (not merely disabled) on non-pending invitations — honest affordance.
