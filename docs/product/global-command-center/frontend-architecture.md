# Frontend Architecture (MP03)

All inside `frontend/src/components/layout.tsx` `CommandPalette` (+ `Dialog wide` prop in `ui.tsx`, +6 i18n keys ×4). State: `query`, `scope`, `searching`, `partial`, per-entity arrays (local `useState`, no global store). AppShell builds permission-gated `commands` via existing `hasPerm` and passes `dests/labels/orgId/onClose/commands`. No new routes, no URL changes for the palette itself (destinations use existing deep links incl. `#case-new` wizard anchor). Bundle impact: zero new dependencies; palette code grows ~120 lines; no 3D imports (Studio stays lazy).
