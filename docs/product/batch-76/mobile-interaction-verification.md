# Batch76 — Mobile Interaction Verification

All mocked (own-tree vite + Test-API auth). Assertions are behavioral, not visual.

| # | Interaction | Proof |
|---|---|---|
| 1 | Drawer opens/closes + Escape restores focus | responsive76 drawer test (mobile viewport) |
| 2 | Bottom nav visible on phones | same test (`Home` link visible) |
| 3 | Palette opens via Ctrl+K, groups results, Escape closes | responsive76 palette test (mobile viewport) |
| 4 | Inventory cards render on phones; desktop table hidden | responsive76 inventory test (`toBeHidden` table) |
| 5 | Equipment filters/queue usable at 390; no overflow | responsive76 equipment test (`scrollWidth-clientWidth ≤ 1`) |
| 6 | Tools drawer show/hide on phones | studio76 drawer test |
| 7 | Fullscreen control present | same test |
| 8 | Canvas `touch-action: none`, focusable | studio76 canvas test (computed style + tabindex) |
| 9 | Active preset indicated | same test (`aria-pressed=true`) |
| 10 | Sample loads with real stats | studio76 sample test |
| 11 | 20k-tri synthetic STL parses, stats paint | studio76 large-model test + PERF76 log |
| 12 | Equipment registry filters end-to-end (real API) | equipment.spec.ts additions (Batch75 file) |
| 13 | Document link/unlink end-to-end (real API) | equipment.spec.ts asset test (Batch75 file) |
| 14 | Equipment 390px no-overflow (real API) | equipment-responsive.spec.ts (isolated E2E DB) |
| 15 | No console pageerrors | every new spec asserts `errors` empty |

Desktop behavior preserved: full mocked suite (45/45) + backend (503/503) +
`tsc` + `vite build` green; no desktop-only assertion was weakened (mobile
coverage is additive: new spec files + one real 390px file).
