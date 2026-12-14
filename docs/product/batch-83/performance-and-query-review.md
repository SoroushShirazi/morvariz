# Batch83 — Performance & Query Review (observed, isolated stack)

Environment: `:5299/:5290`, E2E DB, headless Chrome, seeded single-case org.

- `GET operations/overview` (full seed: asset+task+fail+handoff+ticket+
  invoice): single-digit service calls, all indexed case-scoped reads or
  `pageSize=1` counts — well under 1s in the real E2E (page assertions at
  15–30s budgets passed in ~4s total including auth + seed).
- `GET operations/metrics`: ~20 indexed count queries, no collection
  loads. Same order as existing dashboard endpoints (`case-flow`,
  `quality/summary`).
- Workbench new buckets: incoming caps 100 rows in-store; rework-team
  uses native paging. No N+1 (case numbers intentionally null per the
  established `WorkItem` convention; names resolve via the existing
  case link).
- No `Include()` entity-graph loads, no unbounded lists, no tenant-cache.
- Frontend: two extra `useApi` calls on CaseDetail (overview + handoffs),
  one per workbench bucket view — same pattern as existing sections.

No benchmark tables invented; no optimization performed (no bottleneck
demonstrated). The one measurable statement: suite timings in
`test-strategy-and-evidence.md`.
