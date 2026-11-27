# Implementation Changelog

Classification: IMPLEMENTED | VERIFIED | FIXED

## Code changes (Batch 48 only; Batch 47 preserved intact)

- FIXED — `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`: added fail-closed `HasQueryFilter(TaskComment: OrgId == CurrentTenantId)` + comment. Code-only (no schema change, no migration). Only OrgId-bearing table that lacked it. `DentistPortalScope` intentionally remains unfiltered (pre-scope middleware need; keyed by `MembershipId`).
- ADDED — `tests/DentalLab.IntegrationTests/EnterpriseTenantIsolationTests.cs` (5 tests): direct-DbSet filter proof, multi-org independence, removal + TokenVersion bump, suspended-org write-block/read-preserved, empty-tenant enqueue rejection.
- Batch 47 files untouched in content (still green): `Application/AI/` ×7, `Infrastructure/AI/` ×2, `Api/Endpoints/AiEndpoints.cs`, `Program.cs` (`MapAi`), DI AI registrations, `AiCopilotTests`, `AiOutputValidatorTests`.

## Docs added

`docs/enterprise/batch-48/`: baseline + 15 audit/governance/review docs + risk-register + test-evidence + decisions-required + implementation-changelog + final-report (21 files).

## Not changed

- VERIFIED — No migrations, no schema deltas, no second org/identity/authz models, no hierarchies, no quotas, no SSO/SCIM, no frontend changes, no deletions, no commits/pushes, no destructive Git. Dev DB untouched.
