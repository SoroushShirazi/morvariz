# Batch82 — Database & Migration Review

- New migration `M76_DesignHandoffs` (model-only generation, no DB
  contact): `cases.DesignHandoffs` table — PK `HandoffId`, all fields per
  domain design, `Status` string(16), `Note` ≤2000, `RowVersion`
  rowversion; indexes `IX_DesignHandoff_Org_Case`,
  `IX_DesignHandoff_Org_Task`, filtered unique
  `UX_DesignHandoff_Active_Version (OrgId, CaseId, AssetId, AssetVersion)`
  WHERE `Status='Active'`. Down: drop table.
- Snapshot consistent: `dotnet ef migrations add` regenerated
  `OperationsDbContextModelSnapshot` (verified in diff).
- EF config `DesignHandoffConfiguration` matches migration exactly
  (table/schema/keys/lengths/RowVersion/indexes/filter).
- Query filter `DesignHandoffs.OrgId == CurrentTenantId` added alongside
  all other case tables; stores use `IgnoreQueryFilters + explicit OrgId`
  (established pattern).
- Targets: migration auto-applied to `DentalLabOs_Test` by
  `TestDatabaseSetup` (MigrateAsync) during the 7/7 run; will apply to
  `DentalLabOs_Test_E2E` on next isolated-stack boot (migrations run at
  startup). Dev/Production never contacted: no connection string change,
  no manual `dotnet ef database update` executed anywhere.
- No other model changes; zero changes to existing entities/tables.
