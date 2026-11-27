# Accessibility (MP02)

Recent list: plain `<ul>` + real links (no roving needed — Tab order natural); section labelled by `aria-label` + visible heading; clear button named. Landing select: native `<select>` with `<label>` (Field). Org list: list with current pill vs Switch buttons (named). Focus/Escape/scroll-lock inherited from drawer shell. Reduced motion: no new animation (one synchronous re-render, no transition). Keyboard-only flows verified in E2E (all interactions are buttons/links/selects; no drag-and-drop introduced).
