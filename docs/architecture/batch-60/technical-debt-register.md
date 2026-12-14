# Technical Debt Register (Evidence-Linked, No Beautification Refactors)

Classification: POTENTIAL (P3) sauf noted; nothing here blocks release or correctness.

1. `ProductionService` breadth (15 ctor deps) — P3. Evidence: `ProductionService.cs:87`. Impact: onboarding cost only; cohesion intact (single production bounded area). Fix only by extracting query-side read models if it grows; NOT recommended now (risk: churn without benefit).
2. Concrete service→service deps (`PortalService`→3 services, `ImportService`→`CatalogService`, `ExceptionService`→`FeedbackService`, `AuthService`→`OtpService`) — INFORMATIONAL. All Scoped→Scoped (no lifetime violation); ports would add indirection without a second implementation. Leave as is.
3. `UserAccounts` does not forward `CancellationToken` to `UserManager` — P3. No hang evidence. Fix on next touch of that file.
4. `OutboxWriter` header comment ("callers SaveChanges once") vs immediate-save behavior — INFORMATIONAL/docs-only. Behavior correct + tested; fix the comment or leave it.
5. Missing covering indexes on `MembershipRoleGrant`/`RolePermission`/`PriceListItem` — INFORMATIONAL. Fine at measured volume; revisit only with profiler evidence.
6. `UX_Organization_Name` global uniqueness — INFORMATIONAL. Display-name collisions return 409; identity is keyed by `OrgId`. Product decision if ever painful.
7. Read-model duplication risk (Chart/Preflight/Portal/Intel re-derive from same rows) — INFORMATIONAL. Single-writer invariant holds (all reads); no divergence observed.
8. Batch 52/57 suspension-guard pattern repeated per method (~30 insertions) — INFORMATIONAL. A guard helper already centralizes the check (`EnsureWritableAsync` per service); a shared static helper could deduplicate further — deferred (touching 6 files for cosmetics violates no-refactor rule).

No P0/P1/P2 debt found. No dead code found (all services endpoint-resolved; no unused projects).
