# Phase 35 — Database and migrations

## Migration created

`M112_QualityReleaseAndReview` (timestamp `20261109154048`) and
`M113_CapaEffectiveness` (timestamp `20261109172443`).

### `quality.CorrectiveActions` additions (M113)

| Column | Type | Rule |
|---|---|---|
| `EffectivenessResult` | nvarchar(24), null | Latest result: Effective, PartiallyEffective, Ineffective, Inconclusive |
| `EffectivenessReviewId` | uniqueidentifier, null | Latest review row |
| `EffectivenessReviewedAtUtc` | datetimeoffset, null | Latest review time |

### `quality.CapaEffectivenessReviews` new table (M113)

Append-only history: `ReviewId`, `OrgId`, `ActionId`, `Method`, `WindowStart`,
`WindowEnd`, `Result`, `EvidenceAssetId`, `Note`, `ReviewerMembershipId`,
`ReviewedAtUtc`, `RowVersion`. Index `IX_CapaEffectiveness_Org_Action_Time`
covers `(OrgId, ActionId, ReviewedAtUtc)`.

### `cases.QualityInspections` additions

| Column | Type | Rule |
|---|---|---|
| `ReviewStatus` | nvarchar(24) | NOT NULL, default `PendingReview` for existing rows |
| `ReviewedByMembershipId` | uniqueidentifier | nullable |
| `ReviewedAtUtc` | datetimeoffset | nullable |
| `ReviewNote` | nvarchar(1000) | nullable |
| `RowVersion` | rowversion | optimistic concurrency |

Index: `IX_QualityInspection_Org_Review_Time` on
`(OrgId, ReviewStatus, CreatedAtUtc)`.

Existing inspection rows are not approved retroactively. They become
`PendingReview` and require review before being used as final release evidence.

### `quality.QualityReleases` new table

Key fields: `ReleaseId`, `OrgId`, `BranchId`, `CaseId`, `Status`,
`FinalInspectionId`, `TemplateId`, `TemplateRevisionNumber`,
`RequestedByMembershipId`, `RequestedAtUtc`, `RequestNote`,
`RequestSnapshotJson`, `DecidedByMembershipId`, `DecidedAtUtc`, `DecisionNote`,
`DecisionSnapshotJson`, `RestrictedByMembershipId`, `RestrictedAtUtc`,
`RestrictionReason`, `RowVersion`.

Indexes:
- `(OrgId, CaseId, Status)`
- `(OrgId, CaseId, RequestedAtUtc)`

No foreign keys cross schemas, consistent with the existing platform reference
model. The application validates case/branch/inspection ownership.

## Applied targets

- `DentalLabOs_Test_Mp26`: `M113_CapaEffectiveness`.
- `DentalLabOs_Test_Mp33_E2E`: `M113_CapaEffectiveness`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production database access.
- Applied through an explicit `dotnet ef database update` with
  `DENTALLAB_DESIGN_CONNECTION` pointed at each isolated test database.
- `dotnet ef migrations has-pending-model-changes` reports no pending model
  changes after the migration.

## Criteria storage

Typed inspection criteria are stored in the existing
`quality.QualityTemplateRevisions.ItemsJson` column. No schema change was needed
for `resultType`, unit, min/max, allowed values, method, source or required.
This keeps revisions immutable and pinned inspections historically stable.

## Historical compatibility

- Additive columns/table only; no inspection/NCR/action/hold rows were deleted
  or rewritten.
- Existing corrective actions keep their status/history; their latest
  effectiveness is simply unreviewed until an independent review is recorded.
- Existing inspection verdict/reason/template revision fields are unchanged.
- Legacy inspections remain visible; they are simply pending review.
- Migration was generated with a design-time context factory
  (`OperationsDbContextDesignFactory`) so the locked API output directory did
  not block schema verification.
- Release records are additive; restriction preserves the original approval.

## Verification

- `dotnet ef migrations has-pending-model-changes` should be run after final
  build; migration SQL was reviewed before applying to isolated databases.
- Full test suite resets only test data; schema remains at M113.
