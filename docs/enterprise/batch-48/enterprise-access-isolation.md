# Enterprise Access Isolation

Classification: VERIFIED | IMPLEMENTED | FIXED

## Layer-by-layer enforcement (all VERIFIED)

AuthN → `MembershipScopeMiddleware` (fresh-row membership/org, `Archived` reject, `Suspended` passes for reads, `Status/TokenVersion` mismatch → generic 401, portal scope re-read). Endpoints → `RequireAuthorization("perm:*")` + org-anchor `ctx.OrgId != orgId → Forbidden`. Services → `ctx.Has(perm)` + `row.OrgId != ctx.OrgId → NotFound` (blind 404) + clinic check for portal paths. Repos → `IgnoreQueryFilters()+Where(OrgId==orgId)` with fail-closed ambient filter as backstop. Files → tenant-prefixed `StorageKey` + `TryResolve` traversal guard + `assets.download` gate. Jobs/outbox → explicit `TenantId` pass-through, no ambient scope reliance. Analytics/exports → org-scoped reads + perm gates + truncation.

## Negative-path matrix (IMPLEMENTED tests)

- Org A → Org B record: blind 404 (`MultiOrg_Memberships_Are_Independent`, `AiCopilotTests.Case_Explanation_Is_Tenant_Isolated`, `ClinicIsolationTests`, `ProductionTests` tenant tests).
- Clinic A → Clinic B (portal): forced server-side `clinicId` + 404 (`DentistPortalScopeTests`, `DentistPortalTests`, `PortalService` checks).
- Forged `orgId` in payload/route: route anchor rejects before service touch (`OpsEndpoints`, `CaseEndpoints`, `AiEndpoints` pattern).
- Membership removal mid-session: `TokenVersion++` → next request 401 (`M04ApiTests.Suspended_Member_Token_Rejected_Over_Wire`).
- Role change mid-session: grantee `TokenVersion++` → re-login required (Batch 48 test asserts bump).
- Role change during background processing: jobs carry `TenantId`, not live perms; handlers re-check at execution (no `IJobHandler` impls to drift).
- Suspended org: writes 403, reads preserved (Batch 48 test).
- Cross-org admin requests: no capability exists (`platform.admin` unenforced; owner bypass is per-org only).
- Direct `DbSet` reads: filtered (Batch 48 FIX: `TaskComment` filter added; `TaskComment_Direct_DbSet_Reads_Are_Tenant_Filtered` proves org-B/no-scope invisibility; `EfMigrationTests.Tenant_filter_isolates_and_fails_closed` proves fail-closed).

## FIX record

- FIXED — `OperationsDbContext`: added `HasQueryFilter(TaskComment: OrgId == CurrentTenantId)`. Code-only (no migration; filters don't shape schema). Only OrgId-bearing table that lacked it. `DentistPortalScope` intentionally remains unfiltered (middleware needs it pre-scope; keyed by `MembershipId`).
