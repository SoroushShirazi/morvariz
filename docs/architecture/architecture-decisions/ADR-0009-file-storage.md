# ADR-0009 — File Storage: CAD/CAM, Scans & Large 3D Files

- **Status:** Accepted (scoped: `IFileStore` port, local-FS dev implementation, validation/naming/access/traversal rules) · **Date:** 2026-10-19 · **Approved:** owner A6 (M03 gate). Still Proposed: production backend, scanner product, thumbnail-in-SQL allowance.
- **Context/Problem:** STL/OBJ/PLY + photos + docs must satisfy INV-008/018/019 (scan gate, hostile filenames,
  retention refs) without stuffing multi-GB blobs into SQL Server. Assumption "everything in SQL" is forbidden.

## Options
1. Storage abstraction (`IFileStore`) — metadata in SQL, bytes in pluggable store; dev = local filesystem
   (rooted outside web root, random keys), prod = S3-compatible or Azure Blob (proposal).
2. `varbinary(max)` / FILESTREAM in SQL for everything. 3. Local disk paths stored in DB without abstraction.

## Pros/Cons
- Opt1: + provider swap, + backup story per tier, + short-lived grant URLs natural; − two systems to back up (runbook covers).
- Opt2: + single backup; − DB bloat, buffer-pool pressure, restore bloat, FILESTREAM ops complexity on 2019.
- Opt3: + trivial; − path traversal/leak risk, untestable, unportable.

## Decision (proposal)
Opt1. Rules: random storage keys (never user filenames), content sniffing (not extension trust), SHA-256 dedupe,
new row per version (never overwrite), scan-state gate before ANY grant (scanner = integration point, product
to be selected in M07), ≤15-min grants (OQ-06), per-tenant key prefixing, retention purge only after ref-check (INV-019).
Small derivatives (thumbnails/previews <256KB) MAY live in SQL — and only then, documented per use.

## Rationale
Only design meeting scan-gate + retention + scale needs on current + future hosts; dev stays offline-capable.

## Consequences
+ Safe large uploads; + testable via fake `IFileStore`. − Backup/restore must cover DB + store atomically-ish
(runbook: DB-first restore + orphan reconcile, ADR-0016).

## Impact on contexts & M01
Implements C6 model (Asset/AssetVersion/DownloadGrant); no M01 change. Export delivery (C18/C20) reuses grants.

## Risks & mitigations
Scanner unavailable → uploads land `ScanQueued`, downloads blocked (fail-closed), visible backlog metric.
Store/DB drift → reconcile job + `asset.deleted` only after both sides confirm.

## Validation
M07: premature-download 403 tests, traversal/polyglot quarantine tests, version-immutability tests, backup/restore
of both tiers.

## Needs owner approval
Prod store backend (S3-compatible vs Azure Blob vs on-host volume); scanner product/ICAP endpoint; thumbnail-in-SQL allowance.
