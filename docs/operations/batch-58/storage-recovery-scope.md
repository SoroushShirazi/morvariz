# Storage Recovery Scope

Classification: VERIFIED (implementation inspected; no provider invented)

## Architecture (from source)

- Files live OUTSIDE SQL Server: `LocalFileStore` rooted at `FileStorage:RootPath` (default relative `filestore`; test harness overrides per-run temp dirs; production path is an install param).
- SQL persists metadata only: `DigitalAsset{FileName,ContentType,SizeBytes,Sha256,StorageKey,Version,SupersedesAssetId,IsDeleted}` + `CaseAssetLink`; bytes addressable by tenant-prefixed `StorageKey` (`{tenant:N}/{yyyyMM}/{guid:N}{ext}`), traversal-proof resolution, atomic temp-then-move writes.
- Asset versions are separate physical files (no deltas); design/annotations/comparisons/QC reference exact `AssetId+Version` (metadata-level, verified in Batch 57).
- No provider-specific storage exists (no S3/Azure/blob SDKs in tree — grep-verified in prior batches). No backup integration for files exists in-repo (no file-backup job/table).

## Coverage conclusion

SQL backup covers: all metadata, version chains, links, audit, outbox/job rows. It does NOT cover file bytes. A complete application backup = SQL artifact + file-tree copy (with per-file SHA record). This drill verifies BOTH (DB via scripts §§7–10; files §§11: synthetic asset in scratch filestore → copied with verification → restored to a separate scratch dir → existence/size/SHA/version-reference checks). Full application disaster recovery is NOT claimed beyond what was executed (single synthetic asset + metadata pair; no production volume, no scheduler, no key management beyond Windows-auth paths).
