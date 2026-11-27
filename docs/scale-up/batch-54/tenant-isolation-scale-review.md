# Tenant Isolation Scale Review (Concurrency Revalidation)

Classification: VERIFIED | MEASURED (lab) — no production concurrency exists

Revalidated Batch 48 boundaries under the new 5-org synthetic fixture (`ScaleMeasurementTests`, all green):

- Tenant-scoped query paths: VERIFIED — `Direct_DbSet_Reads_Stay_Tenant_Scoped_At_Fixture_Scale` (per-org counts 2/2/2/2 for cases/tasks/inspections/assets; no-scope reads empty). OrgId-led composite indexes (`UX_Case_Org_Number`, `IX_Case_Org_*`, `IX_CaseLine_Org_Case`, filtered UQs) keep tenant selectivity index-backed as totals grow.
- Concurrency: MEASURED — 5 parallel org sessions (search + cross-org probe each) complete in 42ms total with zero leaks (all cross reads `not-found`). Increased concurrency cannot create cross-tenant access: filters are ambient (`AsyncLocalTenantScope` per async flow), stores re-filter explicitly, workers pass `TenantId` explicitly, no shared caches exist (verified: no cache infrastructure in tree).
- Background execution context: VERIFIED (code review, unchanged) — `IX_Jobs_Due` + RowVersion claim protocol is race-safe; `UQ(TenantId,IdempotencyKey)` prevents cross-tenant key collision; relay `IX_Outbox_Pending` filtered poll.
- File access/exports/analytics/cached data/notifications/webhooks/admin ops: VERIFIED unchanged — tenant-prefixed keys + traversal guard, perm-gated truncated exports, per-org read models, no caches, no notification system, no webhooks, no platform admin.
- No new tenant model or auth subsystem created. Assumption documented: single-host lab measurements; 2-instance claim protocol is code-verified (RowVersion/EventId-dedupe) but live multi-instance validation needs staging (§14).
