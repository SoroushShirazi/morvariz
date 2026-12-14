# Responsive Visual Verification (Batch107)

All from the real app on the isolated Test stack (`:5199/:5190`), light theme, seeded orgs. Under `docs/engineering/batch-107/evidence/`:

Desktop 1440×900: `desktop-en-expanded.png`, `desktop-fa-expanded.png` (sidebar mirrors L→R), `desktop-en-collapsed.png`, `desktop-fa-collapsed.png` (76px rail), `desktop-en-studio-active.png`, `desktop-fa-studio-active.png` (Studio active state), `desktop-en-search.png` (query `case`).
Mobile 390×844: `mobile-en-home.png`, `mobile-fa-home.png` (bottom nav + active), `mobile-en-drawer.png`, `mobile-fa-drawer.png` (inline-start dock both dirs), `mobile-en-drawer-search.png`.
Tablet 834×1112: `tablet-en-rail.png` (rail + hamburger topbar, no bottom nav), `tablet-fa-drawer.png` (drawer from right).

Findings fixed during verification: stray unpositioned search icon; unmirrored collapse chevron; dead rail buttons on breakpoint-forced rail; tablet had no drawer trigger (added hamburger + `lg:hidden` drawer).
