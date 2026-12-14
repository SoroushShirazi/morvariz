# RTL/LTR Directionality Implementation (Batch107)

Source of truth: `dirOf(lang)` in `frontend/src/i18n/lang.tsx` (fa/ar → `rtl`, en/de → `ltr`), applied to `<html dir>` + `lang`.

- Sidebar: DOM-first in flex row + `border-e`/`inset-inline-start`/`start-0` — LTR left, RTL right, no mirrored layouts.
- Drawer: `start-0` dock + motion `x: dir === 'rtl' ? '100%' : '-100%'` — enters from the correct edge; verified EN-left / FA-right on mobile + tablet.
- Active indicator: `absolute inset-y-1.5 start-0` — mirrors automatically.
- Chevron/collapse icons: wrapped in `rtl:rotate-180`; non-directional icons (home, user, database, chart, tooth) never flipped.
- Search input: `ps-10`/`pe-3` logical padding; search icon `absolute end-3`.
- Group toggle chevron: `-rotate-90 rtl:rotate-90` when collapsed.
- Typography: `font-display` stack per locale; no uppercase transforms or Latin letter-spacing on Persian labels; `tnum` for numerals.
- Mixed-content: `truncate` + `dir`-aware alignment; long FA/EN labels verified in screenshots.
