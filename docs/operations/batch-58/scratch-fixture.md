# Scratch Fixture (Source DB Seeded via Application Services)

Classification: VERIFIED (seeded in-batch, Test-harness code path) | ASSUMPTION (synthetic only)

## Environment

- Source DB: `DentalLabOs_BD58_Src_20261103_01` (created by `TestDatabaseSetup.EnsureReadyAsync` + `Respawn` reset, then seeded by `Drill58Tests.Seed_Scratch_Source_With_Sentinel_Fixture` with `DentalLab_TestConnection` override + `FileRoot=<TEMP>\bd58\20261103-01\src`). Migrations applied: 38 (M03→M43), compat 150.
- No Dev/Test writes during seeding (connection string verified scratch-only before execution).

## Seeded records (synthetic, clearly labeled BD58)

- Organization: `BD58 Source Lab` (OrgId `00c2f352-844b-459b-7c43-08df39ba2e40`, `Active`).
- Owner membership: `bd58owner` (+ confirmed email, owner perms).
- Clinic: `BD58 Drill Clinic`; catalog item `BD58-DRILL`; Case `BD58-SENTINEL-01` (`Accepted`, note `BD58 sentinel case`).
- Workflow: submitted → accepted; case note `BD58 sentinel note`; ProductionTask `BD58 drill job` (Open); QualityInspection `Pass` (`BD58 drill check.`).
- Asset: `bd58-drill.stl` (model/stl, 184 bytes), SHA-256 `23e079e5fae4bf25af427cee32d86e991ddf2a7c078084864119223a09bc2a40`, linked to case, v1.
- Counts (post-seed): orgs=1, cases=1, events=6, tasks=1, inspections=1, assets=1, migrations=38.
- Sentinel identity: case PatientRef `BD58-SENTINEL-01` (unique), asset SHA above. File bytes live ONLY in scratch filestore (not copied anywhere else).

## Test-DB superset observation (recorded, not drill-blocking)

`DentalLabOs_Test.dbo.__EFMigrationsHistory` holds M03→M59 (54 rows) while the repo ends at M43 (38). Test DB additionally contains 16 orphan tables (`automation.*`, `notify.Notifications`, `cases.Manufacturing*`, `cases.ModelAnnotation*`, `cases.Qc*`, `files.AssetMetadata`, `subscription.SubscriptionPlans`) from the removed chain. Current code never maps them (no entity references; Respawn schemas exclude `automation/notify/subscription`), so runtime/tests are unaffected (full suite green). No cleanup performed (destructive action needs approval) — recorded as follow-up hygiene, not a defect.
