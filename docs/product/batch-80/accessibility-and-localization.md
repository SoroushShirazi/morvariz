# Batch80 — Accessibility & Localization

## Accessibility (verified by inspection + interaction tests)

- All Batch80 controls are native inputs/buttons with accessible names:
  queue actions, collection forms, lock toggles (with `lockedModel`
  explanation text, not color alone), multi-select checkboxes with
  bulk-action labels, nav-profile select, plane controls, probe/focus,
  alignment form controls, layer controls, viewpoint/snapshot/session
  forms, export buttons, review-note form + reply buttons.
- Status is never color-only: per-file status text, lock text marker,
  preflight warning text, validation error text, readiness-style pills
  pair tone with text.
- Keyboard: Enter/Space place points on focused canvas (pre-existing);
  all new dialogs are inline panels (no focus traps to manage); Escape
  cancels pin editing (pre-existing); canvas itself remains
  keyboard-limited — textual alternatives (stats, diagnostics, review
  manifest) carry the same information.
- Reduced motion: viewport honors `prefers-reduced-motion` (on-demand
  rendering, no damping); route transition audits flagged a headless-only
  stall (see risk register) — no product change made.

## Localization (FA/EN/AR/DE)

- ~120 new Studio keys added ×4 locales in one batch (import, scene,
  camera, section, diagnostics, measure, align, layers, viewpoints,
  sessions, export, review notes, back-nav, local-session, deep-link).
- Verified: RTL/LTR (logical properties `text-start`, `ms-` used in new
  UI), numeric formatting via existing `tnum` conventions, no hardcoded
  English strings in new JSX (one fixed: default layer name → `t.defaultLayer`;
  unit options mm/cm are ISO symbols, intentionally untranslated).
- Mocked suites run `dl.lang=en`; FA/AR/DE parity is structural (same
  keys), full linguistic review remains human work (stated).
