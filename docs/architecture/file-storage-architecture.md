# File Storage Architecture (derives from ADR-0009 + INV-008/018/019)

Split: SQL (`assets` schema: Asset/AssetVersion/ScanResult/DownloadGrant/RetentionRecord) vs bytes in
`IFileStore` (dev: local rooted volume outside web root; prod: S3-compatible/Azure Blob/host volume —
owner decision). Key = random + tenant prefix; NEVER user filename as path. Upload → `Stored` → scan queue
→ `ScanPassed/Failed`; download ONLY `Available` via ≤15-min signed grants re-checking permission at fetch.
New version = new row + new key (no overwrite); SHA-256 dedupe; MIME sniffed; CAD/3D untrusted; quarantine
on fail; retention purge after ref-check + hold gate (ADR-0018). Thumbnails <256KB MAY live in SQL only if
documented per use. Backup: DB + store snapshotted together; restore = DB-first + orphan reconcile
(ADR-0016). Delivery of exports (C18/C20) reuses grants. Validation: M07 attack + gate + immutability suites.
