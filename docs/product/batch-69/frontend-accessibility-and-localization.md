# Frontend Accessibility and Localization (Batch 69)

## Locales (FA/EN/AR/DE, RTL/LTR)
- 25 new keys ×4 verified present (4 occurrences each): workbench titles/hints, 5 section
  names, team hints, empty/customize/start/back strings, 6 reason labels, 5 kind labels.
- Unknown bucket/kind/reason values fall back to the raw value (never crash, never raw HTML).
- Timestamps via `formatDateTime` (locale-aware); due dates render ISO (server shape).
- RTL proven by mocked browser test (fa heading `میز کار`, `dir=rtl`, Persian empty state).

## Accessibility
- Nav entry uses the standard link pattern with visible focus; bell-style badges not used
  here — counts are text (`label · n`), never color-only.
- Bucket view buttons expose view names; pager has `aria-label`s + sr-only page-size label
  (Batch67 pattern); rows use `aria-expanded`; errors use `role=alert` with retry; empty
  states are text; expired/unavailable case renders `role=status`.
- Start buttons are native buttons with busy-disabled state; 409 feedback is text, not color.
- Keyboard: all actions are native controls; 44px targets preserved.

## Preferences honesty
Module visibility persists per-user device-local (`workbench` base in `theme/prefs.ts`,
suffixed per account like all display prefs). Labeled local-only in docs; permissions always
win server-side. No business data stored locally.
