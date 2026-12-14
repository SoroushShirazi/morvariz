# Existing Capability Audit (MP03 Wave A)

| Capability | Implementation | Verified behavior | Gap | Action |
|---|---|---|---|---|
| Palette invocation (Ctrl+K, buttons, mobile drawer, tablet) | `layout.tsx` keydown + `onCommand` props | Opens everywhere incl. drawer; focus into input; Escape closes via Dialog; focus returns | none | reused |
| Navigation search | `hits` over `visibleDests` | Permission-filtered, instant | no scope filter | Wave B |
| Entity search (12 providers) | per-endpoint `get()` + abort + debounce 250ms | Real paged endpoints; 403/401 hide group | no exact boost; silent partial | Wave B |
| Keyboard nav | `data-palette-option` roving focus, Home/End, Enter-to-first | verified by specs | Enter ignored scope | Wave B (scope-aware goFirst) |
| Recent/favorites | MP02 navMeta (recents, pins, fav records) | persisted, org-scoped | not surfaced in palette | Wave B suggestions |
| Commands | none existed | — | no registry | Wave B (5 navigational commands) |
| Partial failure | swallowed (`catch → []`) | honest groups, dishonest totals | no partial signal | Wave B `partial` flag + notice |
| Scope filter | none | — | — | Wave B chips |
| Exact match | none | first-hit chain only | weak identifiers lose | Wave B section + priority |
| Mobile/RTL | Dialog bottom-sheet + logical CSS | evidenced | — | reused, re-verified |

No duplicate palette, no second search service, no invented endpoints. Backend: zero changes required.
