# Feature 44 — Database and Migrations

## 1. Migration

| Field | Value |
|---|---|
| Migration | `20261111154502_M121_AdvancedBusinessIntelligence` |
| Project | `src/DentalLab.Infrastructure/Persistence/Migrations` |
| Schema | `analytics` (same tenant boundary as Batch 94) |
| Change kind | additive only (one column + two tables + three indexes) |
| Backfill | none required (`IsShared` defaults to `false`; new tables start empty) |
| Applied to | `DentalLabOs_Test_Mp26`, `DentalLabOs_Test_E2E` |
| Not applied to | `DentalLabOs_Dev`, production |

No historical migration was edited or removed. `dotnet ef migrations
has-pending-model-changes` reports "No changes have been made to the model since the
last migration."

## 2. Schema

### `analytics.SavedReports` (existing) — added column

| Column | Type | Null | Notes |
|---|---|---|---|
| `IsShared` | `bit` | no | default `false`; organization visibility |

### `analytics.ReportRuns` (new)

| Column | Type | Null | Notes |
|---|---|---|---|
| `RunId` | `uniqueidentifier` | no | PK |
| `OrgId` | `uniqueidentifier` | no | tenant scope, query filter |
| `ReportId` | `uniqueidentifier` | no | definition reference |
| `TriggeredByMembershipId` | `uniqueidentifier` | no | audit attribution / idempotency |
| `ScheduledRun` | `bit` | no | manual vs scheduled |
| `Status` | `nvarchar(16)` | no | Queued/Running/Succeeded/Failed |
| `ResultJson` | `nvarchar(max)` | yes | `ExecutedReport` snapshot (null until success) |
| `Error` | `nvarchar(2000)` | yes | `code: message` |
| `CreatedAtUtc` | `datetimeoffset` | no | run start (UTC) |
| `CompletedAtUtc` | `datetimeoffset` | yes | completion (UTC) |
| `RowVersion` | `rowversion` | no | concurrency token |

### `analytics.ReportSchedules` (new)

| Column | Type | Null | Notes |
|---|---|---|---|
| `ScheduleId` | `uniqueidentifier` | no | PK |
| `OrgId` | `uniqueidentifier` | no | tenant scope, query filter |
| `ReportId` | `uniqueidentifier` | no | definition reference |
| `OwnerMembershipId` | `uniqueidentifier` | no | one schedule per owner/report |
| `Frequency` | `nvarchar(16)` | no | Daily / Weekly |
| `Enabled` | `bit` | no | monitor skips disabled rows |
| `NextRunAtUtc` | `datetimeoffset` | no | due instant (UTC) |
| `CreatedAtUtc` | `datetimeoffset` | no | |
| `UpdatedAtUtc` | `datetimeoffset` | no | |
| `RowVersion` | `rowversion` | no | |

### Indexes and why they exist

| Index | Columns | Workload |
|---|---|---|
| `IX_ReportRun_Org_Report_Time` | `(OrgId, ReportId, CreatedAtUtc)` DESC | history page + pruning (latest 50 per report) |
| `IX_ReportSchedule_Enabled_NextRun` | `(Enabled, NextRunAtUtc)` | monitor due-scan every interval |
| `IX_ReportSchedule_Org_Report` | `(OrgId, ReportId)` | schedule list per report |

The existing `IX_SavedReport_Org_Owner` still serves the owner list; the visibility list
adds `IsShared` to the predicate, which remains a bounded scan inside the organization.

## 3. Relationships

There are **no foreign keys** between `ReportRuns`/`ReportSchedules` and
`SavedReports`. This is deliberate:

- Artifacts must remain readable/recoverable even if a definition is being removed.
- Report deletion is a single service operation that removes schedules and runs in the
  same unit of work (`ReportService.DeleteAsync`), so no orphan can be created through
  the API.

The absence of a cascade is documented as a known limitation: a manual SQL delete of a
`SavedReports` row would leave orphans, exactly like other Batch 94 child-less tables.

## 4. Retention and growth

- **Runs:** hard cap of 50 per report, pruned on every write (newest kept). The JSON
  snapshot is the largest column; capacity is therefore bounded by
  `reports × 50 × snapshot size`.
- **Schedules:** one per `(report, owner)`; removed with the report.
- **Notifications:** one `report-ready` row per scheduled run, deduped by run id; they
  follow the existing notification retention policy.

## 5. Consistency and failure behaviour

| Scenario | Behaviour |
|---|---|
| Worker crashes after enqueue | schedule still due; next pass re-enqueues the same idempotency key → same job |
| Job retried (at-least-once) | handler finds an existing succeeded run for the due instant → no duplicate artifact |
| Execution fails | `Failed` artifact with error code; job retries per `JobRunner` policy; final attempt dead-letters |
| Report deleted while a job is queued | handler cannot load the definition → `not-found`; job fails without writing an artifact |
| Member revoked before a run | live membership check returns `conflict`; no execution with stale rights |
| Organization suspended | scheduled runs blocked (`conflict`); manual reads still subject to middleware |

## 6. Recovery

- **Rollback:** the migration's `Down` drops both tables and the `IsShared` column
  (destructive for generated artifacts only; no transactional business data is stored
  in these tables).
- **Rebuild:** artifacts are reproducible by executing the saved definitions again; there
  is no reconstructed history to migrate.
- **Concurrent migration:** standard EF migration lock applies; both test databases were
  updated sequentially.

## 7. Verification commands

```powershell
$env:DENTALLAB_DESIGN_CONNECTION="Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False"
dotnet ef migrations has-pending-model-changes --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api --no-build
dotnet ef database update --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api --no-build
```
