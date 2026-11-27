# Restored Database Integrity (Independent Verification)

Classification: VERIFIED (sqlcmd + in-process service reads; separate from script checks)

- Existence/state: `DentalLabOs_BD58_Rst_20261103_01` ONLINE, compat 150 (queried `sys.databases`).
- Schema: migration count 38 = source 38; latest `20261029161459_M43_TaskCommentAttachment` both sides; script `DBCC CHECKDB ... WITH NO_INFOMSGS` passed (no output = clean; script would have thrown otherwise).
- Row counts source vs restore (all match): Organizations 1/1, Cases 1/1, CaseEvents 6/6, CaseNotes 1/1, ProductionTasks 1/1, QualityInspections 1/1, DigitalAssets 1/1, AuditEvents 0/0, OutboxMessages 12/12.
- Sentinel: Case `BD58-SENTINEL-01` (`C-2026-0001`, Accepted, notes intact); note body exact; task title exact; inspection `Pass`; asset `bd58-drill.stl` v1, not deleted, StorageKey tenant-prefixed; `CaseAssetLink` row present with matching OrgId.
- Tenant ownership: all rows carry the scratch org ID; no foreign rows (single-org fixture by design).
- In-process service verification (`Drill58Tests.Verify_Restored_Scratch_Matches_Restore`): `SearchAsync` finds the sentinel (total 1); `GetAsync` metadata OK; `DownloadAsync` bytes SHA-256 `23e079e5...` == seed bytes (independently recomputed). PASS.
