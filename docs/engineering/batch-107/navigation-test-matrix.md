# Navigation Test Matrix (Batch107)

Mocked (`playwright.mock.config.ts`, `e2e-mock/batch107.spec.ts`): 4/4 — groups render + collapse keeps active visible; search filters + pins persist across reload; drawer docks inline-start; active link `aria-current`. Full mocked suite: 102/102.

Real Test stack (`:5199/:5190`, `playwright.config.ts`): app-shell (moved-pin 39 + scroll-aware hover gate) + nav-scope (desktop admin links, mobile technician scope) + command-search — 18 passed, 8 skipped (pre-existing viewport-gated skips). Real batch106 scan-role: unaffected (no Studio diff) — re-run noted in master report.

Adjusted pre-existing pins (documented, intent-preserving): app-shell 24→39 (registry now exposes all permitted routes incl. previously orphaned Subscription); hover-geometry scrolls into view first + uses `mouse.move` (measures twitch, not scroll); assets/batch85 page buttons scoped to `main` (new sidebar pin buttons collide on substring match).

Manual matrix: EN/FA × expanded/collapsed × desktop/tablet/mobile viewports listed in responsive-visual-verification; direct-URL refresh + back/forward preserved (no router change); permission filtering verified via nav-scope (technician sees no admin tools).
