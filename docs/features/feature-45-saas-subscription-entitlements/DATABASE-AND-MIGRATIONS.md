# Feature 45 — Database and Migrations

## Migrations

| Migration | Contents | Applied to test DBs |
|---|---|---|
| `20261111173626_M122_SaasBillingEntitlements` | 5 SaaS tables + subscription snapshot columns + indexes | `DentalLabOs_Test_Mp26`, `DentalLabOs_Test_E2E` |
| `20261112085402_M123_ModelSync` | Billing-intent commercial snapshot columns (`PriceId`, `TrialDays`, `GraceDays`, limits); `PriceAmount decimal(18,4)`; `Currency(3)`/`BillingInterval(16)` lengths; `(Status, OrgId, Revision)` + billing-event `ReceivedAtUtc` indexes | both test DBs |
| `20261113071726_M124_WorkflowEngineAndOrgStructure` | Concurrent Workflow/OrgStructure work (untracked WIP, same tree): new `workflow`/`org` tables, `MemberHomeLayouts.ActiveRoleId`. Additive only. Not authored by Feature 45; applied to keep DB ↔ model consistent | both test DBs |
| `20261114105231_M125_SaasBillingHardening` | Feature 45: filtered `IX_SaasSubscription_ExternalRef`, `IX_SaasPayment_OccurredAt`. **Note:** the scaffold initially also contained the concurrent Workflow/OrgStructure delta (their Designer was stale); the `Up`/`Down` were trimmed to the two SaaS indexes only. Designer + snapshot cover the full current model | both test DBs |

`dotnet ef migrations has-pending-model-changes` → “No changes have been made to the
model since the last migration.” (Verified after rebuilding the Release API so the
design-time check uses current assemblies.)

Not applied anywhere: `DentalLabOs_Dev`, production.

> Environment note: the Debug output folder is locked by a stale `DentalLab.Api.exe`
> (PID 3600, Nov 12 E2E stack, cannot be stopped from this session). All builds,
> migrations and tests in this pass used **Release** configuration. `dotnet run` for E2E
> must be `dotnet run --no-build -c Release` (content root = project dir, so
> appsettings resolve; launching the DLL directly from the repo root leaves
> `Jwt` unconfigured and every authenticated request fails audience validation).

## Tables

### `saas.PlanPrices` (global price book)

`PriceId` PK; `PlanCode` (64), `Interval` (16), `Currency` (3), `Amount decimal(18,4)`,
`TrialDays`, `GraceDays`, `MemberLimit?`, `BranchLimit?`, `StorageLimitBytes?`,
`EffectiveFromUtc`, `EffectiveToUtc?`, `CreatedAtUtc`, `CreatedByUserId`, `RowVersion`.
Index `(PlanCode, Interval, Currency, EffectiveFromUtc)`. Rows are immutable in practice;
a newer effective row supersedes older ones.

### `saas.BillingIntents`

`CheckoutId` PK; `OrgId`, `MembershipId`, plan/interval/currency/amount, `Status`,
`Provider`, `ProviderSessionRef?`, timestamps, `FailureReason?`, `RowVersion`.
Index `(OrgId, CreatedAtUtc)`. Tenant query filter.

### `saas.Payments`

`PaymentId` PK; `OrgId`, `SubscriptionId?`, `CheckoutId?`, `Provider` (32),
`ProviderPaymentId?` (200), `Kind`, `Amount decimal(18,4)`, `Currency` (3), `Status`,
`OccurredAtUtc`, `CreatedAtUtc`, `RowVersion`.
Indexes `(OrgId, OccurredAtUtc)` and filtered unique `(Provider, ProviderPaymentId)`.
Tenant query filter. No card data.

### `saas.BillingEvents` (provider inbox, global)

`EventId` PK; `Provider`, `ProviderEventId` (unique with provider), `EventType`,
`PayloadHash` (SHA-256 hex), `Status` (Processed/Ignored/Failed), `Error?`,
`ReceivedAtUtc`, `ProcessedAtUtc?`, `RowVersion`. No tenant data, no raw payload.

### `saas.PlanChangeRequests`

`RequestId` PK; `OrgId`, requester membership, from/to plan, `EffectiveMode`, `Status`,
`Reason` (500), timestamps, `DecidedByUserId?`, `DecisionNote?`, `AppliedRevision?`,
`RowVersion`. Indexes `(OrgId, RequestedAtUtc)`, `(Status)`. Tenant query filter.

### `saas.SaasSubscriptions` (existing) — new snapshot columns

`PriceAmount decimal(18,4)`, `Currency(3)`, `BillingInterval(16)`,
`TrialEndsAtUtc?`, `CurrentPeriodStartUtc?`, `CurrentPeriodEndUtc?`,
`CancelAtPeriodEnd`, `GraceEndsAtUtc?`, `GraceDays`, `DunningAttempts`,
`MemberLimit?`, `BranchLimit?`, `StorageLimitBytes?`, `ProviderRef(200)?`,
`ExternalRef(200)?` (idempotency marker, filtered index).
Indexes: `ProviderRef`, filtered `ExternalRef`, `(Status, OrgId, Revision)`.
Existing unique `(OrgId, Revision)` preserved.

## Integrity and history

- No cross-schema foreign keys (repo rule); `OrgId` references the authoritative
  Organization logically. Every read is org-pinned in the service; tenant query filters
  are fail-closed.
- Historical revisions are append-only. Prices are snapshotted on the revision, so
  editing the price book never rewrites an existing contract. Publishing a new effective
  row automatically closes the previous open window for the same
  (plan, interval, currency), so at most one row is effective at any instant.
- Checkout intents snapshot the accepted commercial terms (`PriceId`, trial/grace days,
  limits); activation uses the snapshot, and the webhook amount/currency must match the
  intent. A retired price cannot strand a paid checkout.
- Subscriptions carry `ExternalRef` markers (`checkout:`, `fail:`, `pay:`, `ren:`,
  `plan-change:`) with a filtered index; redelivered events converge instead of
  duplicating revisions or payments.
- Provider event ids and provider payment ids have unique backstops against replay and
  duplicate settlement.
- Payments are `decimal(18,4)`; no floating-point money columns.

## Retention / recovery

- Billing intents and payments are not pruned in this implementation; cap-protected reads
  (100 org, 2000 platform) protect the API. A production retention policy is outstanding.
- Rollback (`Down`) drops the five tables and the snapshot columns. Generated commercial
  artifacts are reproducible only through providers; treat rollback as destructive.
- No production data was read or modified.
