# Frontend & Accessibility (Batch 66)

- i18n: 2 new keys × 4 locales (`createdOn`, `newerVersionAvailable`), all other copy reuses existing dictionary entries (verified by `tsc` type-enforced dictionaries, exit 0). fa/en/ar/de parity preserved; RTL layouts untouched (no new directional CSS; logical properties used throughout).
- Accessibility: stepper uses `ol` + `aria-current="step"`; view-all links are real anchors with `aria-label`s where icon-only; timeline dots are `aria-hidden` with full text labels adjacent (tone never the sole signal); 44px touch targets kept on all new buttons (`min-h-[44px]` or inherited section styles); dialog/confirm flows reused unchanged; focus order follows DOM (new elements are inline in existing lists).
- Responsive: new rows reuse existing `flex-wrap`/grid section patterns; no new breakpoints; mobile `hiddenOnMobile` board behavior untouched.
- Themes: new pills/buttons reuse `t.*` tone tokens and CSS variables only — no hardcoded colors.
- What was NOT verified: visual rendering in a real browser (no browser tooling; :5173 foreign, E2E blocked per Batch63/64). All layout claims rest on class reuse from adjacent verified patterns, stated honestly.
