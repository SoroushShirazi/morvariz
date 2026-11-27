# Test Results (MP07)

Isolated Test stack (`:5199/:5190`); `frontend/` workdir.
- `npx tsc --noEmit` — clean.
- `npm run check:i18n` — 2381 keys ×4, 0 problems.
- `npx vitest` (locale, academyLearn, navMeta, dashboardWidgets, dataWorkspace) — **41/41** (7 new: resolution, mandatory restore, unknown-drop, version-gated append, per-workspace persistence, reset, malformed rejection).
- Mocked `e2e-mock/mp07.spec.ts` — **6/6**: cases columns hide/reorder/persist/reset; inspector open/canonical-link/query-preserve/Escape; filtered CSV export (header + record present, raw IDs absent); saved-view default applies on clean entry + explicit URL wins; queue tasks columns/inspector/bulk-execute with per-record result + exact request body; FA RTL columns/inspector mirror.
- Mocked full suite — **128 passed** on final verification (125-file baseline + 3 new: queue cases export, task-view default, timing probe; one transient load-flake in an earlier full run — file green 3× in isolation and full suite green on re-run, documented as environment flake, not product behavior).
- Real (`academy+dashboard+command-search+app-shell+nav-scope+locale`) — **56 passed / 8 pre-existing skips** (includes MP06 nav-label fix; re-verified after MP07 shared-component changes).
- Measured on Test stack (seeded single-record org, desktop-1280): cases initial load ~660ms (auth + shell + first page), filter apply ~90ms (URL commit → re-query → paint). Bounded queries only (pageSize ≤200, exports capped); no invented targets.
- Backend suites — not run (shared-DB reset risk; zero backend changes).
