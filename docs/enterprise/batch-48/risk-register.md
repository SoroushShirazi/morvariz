# Risk Register

Classification: VERIFIED | PROPOSED | DECISION REQUIRED | EXTERNAL

| # | Risk | Status | Mitigation / Owner |
|---|---|---|---|
| R1 | Cross-tenant read via unfiltered `DbSet` | FIXED (TaskComment filter) / VERIFIED (rest) | Filter + store predicates + blind-404 tests; owner: platform |
| R2 | Privilege carryover on org switch | VERIFIED absent | Re-login per org; JWT binds one org; test proves independence |
| R3 | Stale session after removal/role change | VERIFIED mitigated | `TokenVersion++` → 401; refresh-reuse revoke; tests assert bump + null lookup |
| R4 | Suspended org confusion (reads vs writes) | VERIFIED by design | `EnsureWritableAsync` 403 on writes, reads preserved; test |
| R5 | Queue/outbox cross-tenant dispatch | VERIFIED absent | Explicit `TenantId` pass-through; dead-letter on poison; tests |
| R6 | Portal clinic leakage | VERIFIED absent | Server-side clinic scope + blind 404; existing portal tests |
| R7 | Noisy neighbor (storage/queues/requests) | PROPOSED controls | Accounting exists; per-org quotas/scheduler need Product approval |
| R8 | Group billing / shared entitlements invented | DECISION REQUIRED | No SaaS model; Finance+Legal must approve before build |
| R9 | SSO/SCIM against invented contracts | DECISION REQUIRED | Do not implement; EXTERNAL IdP decision first |
| R10 | Data-residency guarantees | DECISION REQUIRED / EXTERNAL | Single deployment today; no per-org residency |
| R11 | Compliance claims from inspection | EXTERNAL | No ISO/SOC 2/HIPAA/GDPR claim; legal review required |
| R12 | Backup/restore unverified (phase 509) | VERIFIED `unverified` | Scratch-restore drill; never Dev/prod; owner: platform |
| R13 | Speculative hierarchies (parent org, enterprise account) | DECISION REQUIRED | Document-only until Product approves model |
| R14 | AI cross-tenant leakage (Batch 47 layer) | VERIFIED mitigated | Permission-aware retrieval + minimization + validator; tests |
