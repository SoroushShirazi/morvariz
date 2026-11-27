# Feature 46 — Database and Migrations

Migration: `src/DentalLab.Infrastructure/Persistence/Migrations/
20261114120145_M126_PartnerIntegrationHub.cs` (+ `.Designer.cs`, model
snapshot). Schema `integration`. **Additive only** — no column dropped or
altered, no historical migration touched.

## M126 contents

Two new tables:

- `IntegrationActivities` — `ActivityId` PK; `OrgId`, `PartnerId?`,
  `CredentialId?`; `Kind` (32), `Endpoint` (200), `Method` (8), `Outcome`
  (16), `HttpStatus?`, `DurationMs`, `ErrorCategory` (32),
  `CorrelationId` (64), `CreatedAtUtc`.
- `WebhookDeliveryAttempts` — `AttemptId` PK; `DeliveryId`, `OrgId`,
  `AttemptNumber`, `Outcome` (16), `HttpStatus?`, `DurationMs`,
  `FailureCategory` (32), `Error` (500), `StartedAtUtc`, `FinishedAtUtc?`,
  `RowVersion` (concurrency token).

Two new columns on existing `WebhookSubscriptions`:

- `SecretVersion` (`int`, non-null, default 0) — HMAC key version.
- `SecretCreatedAtUtc` (`datetimeoffset`, nullable) — rotation timestamp.

## Indexes

- `IX_IntegrationActivity_Org_Partner_Time (OrgId, PartnerId, CreatedAtUtc)` —
  partner-scoped activity reads.
- `IX_IntegrationActivity_Org_Time (OrgId, CreatedAtUtc)` — org feed + prune.
- `IX_DeliveryAttempt_Org_Delivery (OrgId, DeliveryId)` — tenant-pinned
  attempt timeline.
- `UX_DeliveryAttempt_Delivery_Number (DeliveryId, AttemptNumber)` unique —
  append-only numbering enforced by the database.

## Tenant isolation

Every new row carries `OrgId`; stores filter by `(OrgId, …)` and services
return blind 404 across orgs (tested in `CrossOrg_Partner_Data_Is_Blind_404`
and the activity cross-org test).

## Apply and verify

Apply to isolated test databases only (`DentalLabOs_Test_Mp26`,
`DentalLabOs_Test_E2E`) via the approved `setup-*.ps1` + `dotnet ef
database update` path with explicit connection strings. Never Dev/Prod.
After applying, `dotnet ef migrations has-pending-model-changes` must
report clean (snapshot already includes `SecretVersion`). `Down` drops the
two tables and two columns for local rollback of test DBs.
