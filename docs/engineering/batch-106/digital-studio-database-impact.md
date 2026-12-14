# Digital Studio Database Impact (Batch106)

M89 (`M89_CaseAssetLinkScanRole`): one nullable `Role nvarchar(32)` on `files.CaseAssetLinks` — additive, no backfill (null = unassigned), fully reversible (DropColumn Down). Verified: scaffold review + `dotnet build` clean + integration 562/562. No cross-schema FK (rule kept); unique index untouched; no data migration (nothing to migrate — new column only). Dev/Prod untouched; Test via harness migrate; Test_E2E via approved setup script.
