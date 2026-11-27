# Database Scale Review

Classification: VERIFIED (index design) | MEASURED NO ISSUE (fixture scale) | DECISION REQUIRED (volume proof)

- Shared tables with tenant IDs: all business reads lead with `OrgId`/`TenantId` and are index-backed: `UX_Case_Org_Number`, `IX_Case_Org_{Status,Clinic,Due}`, `IX_CaseLine_Org_Case` + filtered UQ (active tooth/item), `IX_Outbox_Pending` (filtered undispatched), `UQ(TenantId,IdempotencyKey)`, `IX_Jobs_Due`, per-entity `IX_*_Org_*` throughout configurations. Query parameterization: EF throughout (zero raw SQL — grep-verified Batch 49).
- Execution plans/locks/deadlocks/pool/long-tx contention: no evidence of problems at any measured volume (fixture: tens of rows; suite: 361 tests in 75s with serializable match + UQ races exercised deliberately and green). Lock behavior under real volume: UNMEASURED — plan review + `STATISTICS IO` profiling gated on staging volume (no production traffic exists to profile).
- Write contention/RowVersion conflicts: race tests green (payments, reservations, chart lines, refresh rotation, task start); conflicts surface as 409, never silent loss.
- Large-tenant behavior/analytics cost/pagination: caps everywhere (page ≤200, demand/supplier/finance caps with truncation flags); large result sets impossible by construction.
- Decision: NO new indexes (no measured bottleneck; OrgId-led coverage already matches every hot path). NO partitioning/sharding/split (explicitly forbidden without evidence + architecture decision). NO migration in-batch (none needed). Dev DB never migrated.
