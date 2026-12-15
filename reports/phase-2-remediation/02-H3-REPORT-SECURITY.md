# 02 — H3: Report Mutation Authorization

## Root cause (confirmed)

Four report lifecycle mutations were protected only by `reports.view`, and
`reports.manage` did not exist in the catalog. Any viewer could create, delete,
execute and share saved reports; the UI rendered every mutation button for
view-only users. The canonical `Administrator` role held **no** `reports.*`
grant at all, so report access was effectively owner-only — a second, related
gap found while implementing the fix.

Evidence (before):

* `AnalyticsEndpoints.cs:183` CreateReport, `:194` DeleteReport,
  `:205` ExecuteReport, `:252` ShareReport → `perm:reports.view`
* `ReportQualityService.cs:97` SetSharedAsync, `:120` CreateAsync,
  `:159` DeleteAsync → `reports.view`
* `ReportRunService.cs:60` ExecuteNowAsync → `reports.view`
* `frontend/src/pages/Analytics.tsx` ReportCard/ReportsTab rendered
  create/run/export/share/delete/schedule without a permission check

## Files changed

| File | Change |
|---|---|
| `src/DentalLab.Application/Identity/PermissionCatalog.cs` | added `reports.manage` |
| `src/DentalLab.Application/Identity/OrganizationService.cs` | `AdministratorPermissions` += `reports.view`, `reports.manage` |
| `src/DentalLab.Api/Endpoints/AnalyticsEndpoints.cs` | 4 mutation routes → `perm:reports.manage` |
| `src/DentalLab.Application/Analytics/ReportQualityService.cs` | 3 service gates → `reports.manage` |
| `src/DentalLab.Application/Analytics/ReportRunService.cs` | `ExecuteNowAsync` gate → `reports.manage`; shared `ExecuteCoreAsync` keeps CSV export on its own `reports.export` contract |
| `src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs` | backfills `reports.view` + `reports.manage` into existing `Administrator` roles |
| `frontend/src/pages/Analytics.tsx` | `useReportPerms`; create form, run/retry, share, delete and schedule controls gated; export gated on `reports.export` |

## Product decision — does export imply execute?

**Documented, not invented.** `ExportCsvAsync` (gated on `reports.export`)
internally mints a `ReportRun` row, which used to call `ExecuteNowAsync`. If the
export path simply inherited the new `reports.manage` gate, every existing
`reports.export` holder would start receiving 403 — a regression. The safer
existing behavior is preserved by extracting `ExecuteCoreAsync` (no permission
gate) and keeping the explicit execute route on `reports.manage`. Scheduled runs
already use their own liveness gates.

This remains an open product decision: whether export should require both
`reports.export` and `reports.manage`. Until the owner decides, export keeps its
single, audited `reports.export` requirement.

`reports.schedule` was not widened: scheduling keeps its own grant, unchanged.

## Frontend gating

* `useReportPerms(orgId)` reads `/memberships/{id}/effective-permissions`
  (owner bypass included) and returns `canManage` / `canExport` / `canSchedule`.
* Until permissions resolve, mutation controls stay hidden (fail-closed, no
  flash of unauthorized actions).
* Read-only viewers keep the report list, history and run artifacts.
* The server remains the authority; the UI gate only removes dead buttons.

## Tests added / updated

* `AnalyticsExecutionTests.Delete_Requires_Reports_Manage` (renamed from
  `Delete_Requires_Reports_View`): viewer and `users.manage` are refused;
  `reports.manage` succeeds.
* `AnalyticsExecutionTests.Mutations_Require_Reports_Manage_Viewers_Keep_Read`:
  viewer keeps list access but is refused on create/share/delete/execute; the
  dedicated grant performs all four.
* `Sharing_Controls_Visibility_And_Execution`: sharing still controls
  visibility; execution now needs `reports.manage`; cross-org is blind —
  view-only gets `forbidden` (gate before existence lookup, no tenant oracle)
  and an authorized manager gets `not-found`.
* `Branch-scoped execution` test updated to `["reports.view", "reports.manage"]`,
  preserving its branch-scope intent.

## Actual result

```
Passed!  - Failed: 0, Passed: 18, Skipped: 0, Total: 18
  (GovernanceRetentionPermTests + AnalyticsExecutionTests)
```

Backend build: 0 errors.

## Remaining limitations

* No HTTP-level test yet for the four report routes (service-level tests cover
  the same gates; route metadata was verified by inspection). Adding an
  `ApiFactory` test for report mutations is the next hardening step.
* `reports.export` / `reports.schedule` are still not granted to the
  Administrator seed; an organization can grant them via a custom role. This is
  a documented gap, not a silent 403 introduced by this change.
* Existing organizations receive the backfill only for roles named
  `Administrator`; custom roles that previously relied on `users.manage` for
  mutations are intentionally not widened.
