# Icon System Review (Batch107)

One family: the existing `Icon` stroke set (`frontend/src/components/layout.tsx` `icons` map) reused for all 39 dests — no new library, no emoji, no mixed styles.

- Consistent 16–20px stroke icons, `st-faint` inactive / full-ink active, optical alignment via fixed `gap-2.5` rows.
- Directional icons (chevrons, collapse arrows, back/forward) mirrored via `rtl:rotate-180`; all module icons direction-neutral.
- Star (pin) icon: single inline SVG, filled vs outline state, not part of the module set.
- No decorative per-group colors; active color = accent token only.
- Finding: a few modules share generic glyphs (e.g. records/ops) — acceptable neutral fallbacks; no misleading metaphors introduced.
