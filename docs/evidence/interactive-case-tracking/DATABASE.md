# Feature 37 — DATABASE.md

## Reused tables (no duplicates created)

`cases.Cases`, `cases.CaseEvents`, `cases.CaseNotes`, `cases.CaseLines`,
`cases.CaseRevisions`, `cases.ProductionTasks`, `cases.QualityInspections`,
`cases.ProductionOperations`, `quality.QualityHolds`, `dispatch.Shipments`,
`scheduling.SchedulePlans/versions/Allocations`, `files.DigitalAssets`/
`CaseAssetLinks`, `identity.DentistPortalScopes`, in-app `Notifications`,
intake clarifications. Tracking stores no status, milestone, ETA or timeline
projection rows.

## Added schema

Migration **`20261110075115_M115_CaseAssetPortalVisibility`** (additive):

- `files.CaseAssetLinks.PortalVisible bit NOT NULL DEFAULT 0`.
- Backfill `UPDATE ... SET PortalVisible = 1` for pre-existing links
  (preserves the Feature 36 portal file surface; new laboratory uploads are
  internal by default).
- Index `IX_CaseAssetLink_Org_Case_Portal (OrgId, CaseId, PortalVisible)`.
- Reversible `Down` (drops column + index).

## Delay episode persistence

Delay episodes are materialized as recipient in-app notification rows
(`tracking-delay` / `tracking-delay-resolved`) whose `DedupeKey` encodes the
episode fingerprint. No new delay table was added.

## Indexes

No new indexes beyond the one above; lookups follow existing
`OrgId+CaseId` indexes.

## Target databases

- `DentalLabOs_Test_Mp26` — migrated to M115 (integration suite, 738 passed).
- `DentalLabOs_Test_Mp33_E2E` — migrated to M115 (browser evidence + E2E).
- `DentalLabOs_Test` — advanced M111→M115 by an earlier EF design-time
  `database update` (non-destructive, shared test DB only).
- `DentalLabOs_Dev` — untouched (M103), never modified.
- No production database was touched.
