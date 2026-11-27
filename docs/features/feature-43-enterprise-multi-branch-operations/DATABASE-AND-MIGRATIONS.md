# Feature 43 — Database & Migrations

## Migration M120 (`20261111141222_M120_BranchTransferAcceptance`)

Additive only, on `cases.CaseBranchTransfers`:

| Column | Type | Null | Purpose |
|---|---|---|---|
| `Status` | nvarchar(16) | no (default `Pending` at app level; migration adds with `Pending`) | Acceptance lifecycle |
| `DecidedByMembershipId` | uniqueidentifier | yes | Decider |
| `DecidedAtUtc` | datetimeoffset | yes | Decision time |
| `DecisionReason` | nvarchar(1000) | yes | Decline reason |

Rollback = drop the four columns. No table drops, no data rewrites.

## Existing branch schema (reused, unchanged)

`org.Branches` (M04/M81), `Membership.BranchId`, `Cases.BranchId`,
`Workcells.BranchId`, `Equipment.BranchId`, `StockLocations.BranchId`,
`PurchaseRequests.BranchId`, `SchedulePlans.BranchId`, plus the branch-filtered
indexes already present.

## Verification (actual commands)

```
dotnet ef migrations add M120_BranchTransferAcceptance …   # additive 4 columns
DENTALLAB_DESIGN_CONNECTION=DentalLabOs_Test_Mp26  dotnet ef database update 20261111141222_M120_BranchTransferAcceptance  → Done
DENTALLAB_DESIGN_CONNECTION=DentalLabOs_Test_E2E   dotnet ef database update 20261111141222_M120_BranchTransferAcceptance  → Done
dotnet ef migrations has-pending-model-changes → "No changes have been made to the model since the last migration."
```

- Applied to both test databases only. `DentalLabOs_Dev` and production were
  never targeted.
- Existing rows default to `Pending` (they predate the lifecycle; the direct
  assignment path writes `Accepted` going forward). No historical meaning is
  rewritten — the old `assign-branch` audit/events remain intact.
- No backfill required: transfer rows keep their existing From/To/Reason; the
  new status defaults are additive.
