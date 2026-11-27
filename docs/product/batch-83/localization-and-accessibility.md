# Batch83 — Localization & Accessibility (EN verified, FA structure)

- New keys ×4 locales: 14 `ops*` + 4 `wb*` (EN/FA/AR/DE). EN verified
  rendered (mocked + real runs, `dl.lang=en`).
- RTL: new sections reuse `Section`/anchor-nav/`Pill` primitives (Batch81
  RTL-verified); no new directional CSS. `dir="ltr"` retained on ids/
  hashes via existing components.
- Touch targets ≥36px on all new buttons/links/selects (copied classes).
- Status never color-only: stage pill + severity pill + text message +
  reason string always accompany tone.
- Keyboard: anchor nav + native select + buttons (no custom widgets).
- Not claimed: FA/AR/DE linguistic review, screen-reader audit,
  physical-device checks (recorded in risks).
