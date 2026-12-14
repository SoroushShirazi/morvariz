# Batch81 — Accessibility & Localization Regression

Executed: new `batch80` mocked test `RTL locale renders translated
studio chrome` (fa): Model info heading renders `مشخصات مدل`,
Viewpoints heading `نماها`, `document.dir === 'rtl'`. Plus EN coverage
across all 6 mocked workflow tests.

Spot checks (source):
- All Batch80 strings exist ×4 locales (backToCase, localSessionNote,
  deepLinkMissing, defaultLayer, review*, sampledApprox).
- No hardcoded English in new JSX (one fixed: `Default` layer name).
- Units mm/cm are ISO symbols (intentionally untranslated, consistent
  with pre-existing `t.modelUnits` handling).
- `dir="ltr"` retained on tnum/SKU/hash/URL content in RTL (copied
  pattern, verified in new panels).
- Touch targets ≥36–44px on all new controls; drawers/menus unchanged.
- Reduced motion: viewport honors it; route-transition stall noted as
  P2 risk (shell-level, not changed).

Not claimed: full screen-reader audit, FA/AR/DE linguistic review,
physical-device checks.
