# Permission-Aware Context Design

Classification: VERIFIED | IMPLEMENTED

## Principle

Authorization is enforced BEFORE context reaches any model. The model never enforces authorization. Client-supplied org/clinic IDs never override the trusted context.

## Enforcement chain (all VERIFIED in-repo, reused by AI)

1. Authenticate: `MembershipScopeMiddleware` (claims + fresh DB `Membership`/`Organization`, `Archived` reject, `Status==Active`, `TokenVersion` check). Memberless tokens only on `[AllowMemberless]`.
2. Resolve trusted org: `AsyncLocalTenantScope.BeginScope(OrgId)`; `Organization` IS tenant; global query filters fail-closed (`OperationsDbContext.cs:112-170`).
3. Resolve clinic scope: `DentistPortalScope` re-checked per request from store; `PortalService` forces server-side `clinicId` + blind 404; portal ceiling `{portal.read, portal.orders.create}` so clinic users lack `ai.*` by construction.
4. Check permissions (defense in depth):
   - Endpoint: `.RequireAuthorization("perm:ai.read")` (summaries) / `"perm:ai.execute"` (automation advice).
   - Service: `ctx.Has("ai.read")` / `ctx.Has("ai.execute")` + feature gate (`cases.read`, `quality.read`).
5. Retrieve minimal authorized records only: store calls scoped by `ctx.OrgId`; every entity re-checks `row.OrgId == ctx.OrgId` (and `CaseId` linkage); mismatch → `Errors.NotFound` (blind 404, no oracle).
6. Minimize: counts + truncated labels (filenames, versions, verdicts) via `AiRedaction`; `PatientRef` described, never echoed; contact PII never selected; asset bytes never opened; failure messages truncated to 300–500 chars.
7. Record: `IAuditWriter` + `IUnitOfWork.SaveChangesAsync` per request (metadata only).

## Evidence (integration tests, Test DB)

- IMPLEMENTED — `AiCopilotTests.Workload_Summary_Requires_AiRead_And_Is_Grounded`: non-owner empty-perms → `forbidden`.
- IMPLEMENTED — `AiCopilotTests.Case_Explanation_Is_Tenant_Isolated`: second org → `not-found` (not forbidden).
- IMPLEMENTED — Portal users hold no `ai.*` (ceiling) → denied before any store read (by construction; no portal test needed to prove absence).

## What AI does NOT do

- No `IgnoreQueryFilters` in AI code. No raw SQL. No cross-tenant cache (no shared memory; per-request scopes only). No tool execution. No mutation paths.
