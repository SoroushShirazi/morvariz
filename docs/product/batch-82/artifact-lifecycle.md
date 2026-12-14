# Batch82 — Artifact Lifecycle

No new file handling. Handoffs reference; they never store bytes:

- Originals, derived files, exports, screenshots, annotation data: existing
  `DigitalAsset` rows + `LocalFileStore` bytes (tenant-prefixed keys,
  allowlist + magic-byte sniffing, traversal rejection) — unchanged.
- Handoff integrity metadata: `AssetId + AssetVersion` + the asset's
  existing `Sha256`/`SizeBytes`/`FileName` (read at display time from the
  linked asset row). No hash is computed or claimed by the handoff; stale
  display is impossible because the version pin resolves to the exact row.
- Manifests: existing client-side export builders include org/case context
  (Batch80); handoff note is operator text, not manifest truth.
- Authorization: downloads/exports still go through `assets.download`
  per-asset endpoints; the handoff adds no file route and no enumeration
  surface (per-case lists only). No malware-scanning claims (no scanner
  exists — not claimed).
