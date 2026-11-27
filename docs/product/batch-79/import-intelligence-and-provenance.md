# Batch79 — Import Intelligence & Model Provenance (Group A, 3D-01–05)

## 3D-01 Import queue (new)

- **Before:** drop/multi-select fired parallel `loadLocal` calls; one global
  spinner; last error won; reselected files re-parsed silently.
- **Now:** sequential queue (`ImportJob` queued/active/done/error) with
  per-file status, error text, retry, cancel (pending removed; in-flight
  parse runs to completion but its result is discarded — documented, since
  three.js parsers are synchronous), and name+size dedupe with an explicit
  "already queued or loaded" notice. Scene survives any single failure.
- Files: Studio.tsx (importFileData/finishLocalImport/dropFiles/processor
  effect, Sources panel queue UI).

## 3D-02 Preflight diagnostics (new)

- After parse: format label, tri/vertex counts (`analyzeMesh`), bounding
  dims (measured, never estimated), degenerate count, boundary count.
  Warnings (`empty`, `degenerate:N`, `open:N`) vs fatal (parse throw →
  per-file error). No "full validation" claim.
- Surfaced in Model info + provenance panel.

## 3D-03 Scale wizard (new)

- Explicit unit context per model: unknown/mm/cm + custom reference factor.
  Original dims shown; factor applied as non-destructive scene `scale`
  (ModelViewport `target.scale`, source buffer untouched); calibration
  state (`scaleConfirmed`) labeled everywhere measurements print units.
  Never assumes STL = mm; never silently scales.
- Files: Studio scale panel; ViewportModel.scale; `target.scale.setScalar`.

## 3D-04 Provenance panel (new)

- Per model: source kind, assetId + version (case), caseId, filename,
  format, size, import timestamp, SHA-256 (locally computed, labeled) or
  "Unavailable" (hashing unsupported). No log/secret leakage.

## 3D-05 Duplicate detection (new)

- SHA-256 of imported buffers (`crypto.subtle`, graceful null); exact-hash
  match → "Exact duplicate of X" warning; same name + different hash →
  "same filename" warning; same asset reload replaces by id (not a dup).
  Nothing auto-deleted; scene intact. Filenames never claimed as identity.

## Verification

- Unit: import-adjacent math covered in geometry.test.ts (counts/areas).
- Mocked: batch79.spec.ts queue test (2 files → Imported ×2, provenance
  SHA-256 visible, repeat refused).
- i18n: importQueue/queued/importing/imported/importFailed/duplicateQueued/
  dismiss/provenance/contentHash/hashUnavailable/exactDuplicate/
  sameFilename/preflight* (×4).
