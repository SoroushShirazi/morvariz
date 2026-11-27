# Phase 36 — Database

## Migration

`M114_CustomerAccounts` (`20261109182409`), additive only.

### `crm.CustomerAccounts`

| Column | Type | Notes |
|---|---|---|
| AccountId | uniqueidentifier PK | |
| OrgId | uniqueidentifier | tenant |
| ClinicId | uniqueidentifier | authoritative clinic reference |
| AccountType | nvarchar(24) | Clinic / ClinicGroup |
| CustomerCode | nvarchar(40), null | unique per org when set |
| Status | nvarchar(24) | lifecycle |
| VerificationState | nvarchar(24) | Unverified / Verified |
| OwnerMembershipId | uniqueidentifier, null | active-member check in service |
| ActivatedAtUtc | datetimeoffset, null | set on first activation |
| CreatedByMembershipId | uniqueidentifier, null | null only for legacy backfill |
| CreatedAtUtc / UpdatedAtUtc | datetimeoffset | |
| RowVersion | rowversion | concurrency |

Indexes:

- `UX_CustomerAccount_Org_Clinic` unique `(OrgId, ClinicId)`.
- `UX_CustomerAccount_Org_Code` unique filtered `(OrgId, CustomerCode) WHERE CustomerCode IS NOT NULL`.
- `IX_CustomerAccount_Org_Status`.
- `IX_CustomerAccount_Org_Owner`.

### `crm.CustomerAccountEvents`

Append-only: `EventId`, `OrgId`, `AccountId`, `EventType`, `FromValue`,
`ToValue`, `Note`, `ActorMembershipId`, `CreatedAtUtc`. Index
`IX_CustomerAccountEvent_Org_Account_Time`.

## Legacy backfill

Existing `crm.Clinics` rows receive exactly one profile:

- Status `Active` if `IsActive = 1`, otherwise `Closed`.
- Type `Clinic`, verification `Unverified`.
- `CreatedByMembershipId = null`, `ActivatedAtUtc = null`, owner null.
- Created/updated times use the clinic's createdAt. No verification, activation
  or owner is invented.

New clinics create the profile in the same transaction (`Onboarding`).

## Applied targets

- `DentalLabOs_Test_Mp26`: `20261109182409_M114_CustomerAccounts`.
- `DentalLabOs_Test_Mp33_E2E`: `20261109182409_M114_CustomerAccounts`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.
- `dotnet ef migrations has-pending-model-changes` reports no pending model
  changes after the migration.

## Preservation

- No existing table/column was dropped or rewritten.
- Backfill is idempotent (`WHERE NOT EXISTS`).
- Account events are never updated/deleted by the application.
- Case, clinic, contact, note, agreement, ticket, document, financial and
  quality rows are untouched.
