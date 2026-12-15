# 01 — H1: retention.manage Security Correction

## Root cause (confirmed)

`retention.manage` existed in `PermissionCatalog.All` but had **zero** enforcement:
no `ctx.Has("retention.manage")` and no `RequireAuthorization("perm:retention.manage")`
anywhere in `src/`. Three governance write paths were protected by the unrelated
`users.manage` grant (user administration), and the canonical `Administrator`
role did not even hold `retention.manage`, so no role could delegate it.

Evidence (before):

* `GovernanceRecordsEndpoints.cs:249,273,297` → `perm:users.manage`
* `GovernanceInsights.cs:257` (`PrivacyService.SetPolicyAsync`), `:315`
  (`IntakeRequestAsync`), `:376` (`ReviewService.OpenAsync`) → `users.manage`
* `OrganizationService.cs:22-33` `AdministratorPermissions` lacked the grant
* no backfill migration existed; tests only used the owner bypass

## Files changed

| File | Change |
|---|---|
| `src/DentalLab.Application/Identity/OrganizationService.cs` | `AdministratorPermissions` += `retention.manage` (new orgs) |
| `src/DentalLab.Application/Governance/GovernanceInsights.cs` | 3 service gates → `retention.manage` |
| `src/DentalLab.Api/Endpoints/GovernanceRecordsEndpoints.cs` | SetRetentionPolicy / IntakeDataRequest / OpenReview → `perm:retention.manage` |
| `src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs` | additive, idempotent backfill for canonical `Administrator` roles |

Ordering respected: role seed + backfill are in place **before** the gates flip,
so existing administrators cannot unexpectedly receive 403.

## Migration

* Name: `20261214120000_M138_RetentionAndReportsManageBackfill`
* Type: data-only (no schema change), no Designer file — same convention as M127.
* `Up`: inserts `retention.manage` (and the H3 grants) only into roles named
  `Administrator`, guarded by `NOT EXISTS` per `(RoleId, Permission)`.
* `Down`: deliberately no-op (deleting grants would strip legitimate later ones).
* Re-run safety: the `NOT EXISTS` guard makes a manual re-run a no-op; EF records
  the migration once in `__EFMigrationsHistory`.
* Applied to isolated `DentalLabOs_Test` by `TestDatabaseSetup.EnsureReadyAsync`
  (`MigrateAsync`). Verified: latest history row is
  `20261214120000_M138_RetentionAndReportsManageBackfill`. No Dev/E2E/production
  database was migrated by hand.

## Tests added / updated

New `tests/DentalLab.IntegrationTests/GovernanceRetentionPermTests.cs`:

1. `Retention_Paths_Require_Retention_Manage_Not_Users_Manage` — owner bypass
   keeps access; `users.manage`-only is `forbidden` on policy/intake/review;
   `retention.manage` authorizes all three; `users.read` viewer keeps list
   access and is refused on mutation.
2. `Retention_Is_Tenant_Scoped` — org B sees none of org A's policies/requests.
3. `Administrator_Seed_Includes_Retention_And_Reports_Manage` — new orgs match
   the catalog; portal ceiling excludes both new grants.
4. `Retention_Endpoint_Returns_403_Without_Retention_Manage_And_200_With_It` —
   direct HTTP calls (no UI): 403 with `users.manage`, 200 after the dedicated
   grant, read stays 200, foreign org id → 403. Includes the known token-version
   pitfall: a stale bearer is removed before re-login (membership middleware
   rejects it before the anonymous handler).

Each operation uses its own DI scope in the service test, mirroring one HTTP
request per operation (a shared scope would keep a tracked `RetentionPolicy`
across two upserts).

## Actual result

```
dotnet test tests/DentalLab.IntegrationTests \
  --filter "FullyQualifiedName~GovernanceRetentionPermTests"
Passed!  - Failed: 0, Passed: 4, Skipped: 0, Total: 4
```

Combined with the updated `AnalyticsExecutionTests`:

```
Passed!  - Failed: 0, Passed: 18, Skipped: 0, Total: 18
```

## Remaining limitations

* `PrivacyService.RecordItemAsync` still uses `users.manage`. It records the
  privacy inventory, not legal hold/intake/review, and was outside the audited
  H1 scope; changing it without a product decision would widen this fix.
* No endpoint test yet asserts `/governance/data-requests` and `/governance/reviews`
  over HTTP (service-level tests cover them). The metadata for those routes is
  identical (`perm:retention.manage`) and was changed in the same edit.
